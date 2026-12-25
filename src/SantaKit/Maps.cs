using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SantaKit
{
    /// <summary>A place to play. It takes the place of the original level, with its middle at 0, 0, 0. Inherit from this, or write a JSON map.</summary>
    public abstract class Map
    {
        /// <summary>Unique, for example "frozen-harbour". Mods with one map use the mod's id.</summary>
        public string Id;

        public string Name;
        public string Description = "";
        public SantaMod Mod { get; internal set; }

        /// <summary>Santas below this height die.</summary>
        public float KillHeight = -25;

        public Sky Sky;
        public abstract void Build(MapBuilder b);

        /// <summary>Every frame while the map is in use, for moving parts. Runs for everyone, so only use Time.time or BoltNetwork.serverTime for movement.</summary>
        public virtual void Tick(float dt) { }
    }

    /// <summary>Puts solid things, lights, spawn points and presents into a map. Sizes are in metres; a Santa is about 4 tall and jumps about 4 high.</summary>
    public class MapBuilder
    {
        public readonly Transform Root;
        internal readonly List<Vector3> spawns = new List<Vector3>(), drops = new List<Vector3>();
        internal Vector3? centre;
        internal int parts;
        internal MapBuilder(Transform root) { Root = root; }
        static int layer = -1;

        static int Layer
        {
            get
            {
                if (layer < 0) layer = LayerMask.NameToLayer("Environment");
                return layer;
            }
        }

        /// <summary>Turn something you made yourself into solid ground. It needs a collider.</summary>
        public T Solid<T>(T thing, GroundType ground = GroundType.Snow) where T : UnityEngine.Object
        {
            var g = thing is Component ? (thing as Component).gameObject : thing as GameObject;
            foreach (var c in g.GetComponentsInChildren<Collider>())
            {
                c.gameObject.layer = Layer;
                var x = c.GetComponent<Ground>();
                if (!x) x = c.gameObject.AddComponent<Ground>();
                x.GroundType = ground;
            }
            return thing;
        }

        GameObject Prim(PrimitiveType type, Vector3 at, Vector3 size, Color c, Vector3 turn, GroundType ground)
        {
            parts++;
            var g = GameObject.CreatePrimitive(type);
            if (type == PrimitiveType.Cylinder)
            {
                UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
                g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
            }
            g.transform.SetParent(Root, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            g.transform.localEulerAngles = turn;
            g.GetComponent<Renderer>().sharedMaterial = Shapes.Paint(c);
            return Solid(g, ground);
        }

        /// <summary>A solid box. at is its middle.</summary>
        public GameObject Box(Vector3 at, Vector3 size, Color c, Vector3 turn = default(Vector3), GroundType ground = GroundType.Snow)
        {
            return Prim(PrimitiveType.Cube, at, size, c, turn, ground);
        }

        /// <summary>A floor whose top is at a height, so you do not have to work out the middle.</summary>
        public GameObject Floor(float x, float top, float z, float width, float depth, Color c, GroundType ground = GroundType.Snow,
            float thickness = 2)
        {
            return Box(new Vector3(x, top - thickness / 2, z), new Vector3(width, thickness, depth), c, Vector3.zero, ground);
        }

        public GameObject Cylinder(Vector3 at, float width, float height, Color c, Vector3 turn = default(Vector3),
            GroundType ground = GroundType.Snow)
        {
            return Prim(PrimitiveType.Cylinder, at, new Vector3(width, height / 2, width), c, turn, ground);
        }

        public GameObject Ball(Vector3 at, float size, Color c, GroundType ground = GroundType.Snow)
        {
            return Prim(PrimitiveType.Sphere, at, Vector3.one * size, c, Vector3.zero, ground);
        }

        /// <summary>A slope you can walk or ride up. at is the middle of its low edge; it rises in the direction of yaw (0 = +z, 90 = +x).</summary>
        public GameObject Ramp(Vector3 at, float width, float length, float height, float yaw, Color c, GroundType ground = GroundType.Snow)
        {
            parts++;
            float w = width / 2;
            var p = new[] { new Vector3(-w, 0, 0), new Vector3(w, 0, 0), new Vector3(-w, 0, length), new Vector3(w, 0, length),
                new Vector3(-w, height, length), new Vector3(w, height, length) };
            int[] t = { 0, 4, 5, 0, 5, 1, 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4, 0, 2, 4, 1, 5, 3 };
            var v = new Vector3[t.Length];
            var tri = new int[t.Length];
            for (int i = 0; i < t.Length; i++)
            {
                v[i] = p[t[i]];
                tri[i] = i;
            }
            var g = Mesh(v, tri, c, ground);
            g.transform.localPosition = at;
            g.transform.localEulerAngles = new Vector3(0, yaw, 0);
            return g;
        }

        /// <summary>Your own mesh, solid.</summary>
        public GameObject Mesh(Vector3[] vertices, int[] triangles, Color c, GroundType ground = GroundType.Snow)
        {
            var m = new Mesh { vertices = vertices, triangles = triangles };
            m.RecalculateNormals();
            m.RecalculateBounds();
            var g = new GameObject("Mesh");
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = Shapes.Paint(c);
            g.AddComponent<MeshCollider>().sharedMesh = m;
            return Solid(g, ground);
        }

        /// <summary>
        /// Hills and bowls from a formula. height(x, z) gives the height, paint(x, z) the colour. Covers -half..half in both directions, one square per step metres.
        /// </summary>
        public void Terrain(float half, float step, Func<float, float, float> height, Func<float, float, Color> paint,
            GroundType ground = GroundType.Snow)
        {
            int n = Mathf.CeilToInt(half * 2 / step);
            const int Chunk = 30;
            for (int cx = 0; cx < n; cx += Chunk)
                for (int cz = 0; cz < n; cz += Chunk)
                {
                    var v = new List<Vector3>();
                    var by = new Dictionary<Color, List<int>>();
                    for (int i = cx; i < Mathf.Min(n, cx + Chunk); i++)
                        for (int k = cz; k < Mathf.Min(n, cz + Chunk); k++)
                        {
                            float x = -half + i * step, z = -half + k * step;
                            var a = new Vector3(x, height(x, z), z);
                            var b = new Vector3(x, height(x, z + step), z + step);
                            var c = new Vector3(x + step, height(x + step, z + step), z + step);
                            var d = new Vector3(x + step, height(x + step, z), z);
                            var col = paint(x + step / 2, z + step / 2);
                            List<int> t;
                            if (!by.TryGetValue(col, out t)) by[col] = t = new List<int>();
                            int s = v.Count;
                            v.Add(a);
                            v.Add(b);
                            v.Add(c);
                            v.Add(a);
                            v.Add(c);
                            v.Add(d);
                            for (int q = 0; q < 6; q++) t.Add(s + q);
                        }
                    var m = new Mesh();
                    m.SetVertices(v);
                    m.subMeshCount = by.Count;
                    var mats = new List<Material>();
                    int sub = 0;
                    foreach (var e in by)
                    {
                        m.SetTriangles(e.Value, sub++);
                        mats.Add(Shapes.Paint(e.Key));
                    }
                    m.RecalculateNormals();
                    m.RecalculateBounds();
                    var g = new GameObject("Terrain");
                    g.transform.SetParent(Root, false);
                    g.AddComponent<MeshFilter>().sharedMesh = m;
                    g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
                    g.AddComponent<MeshCollider>().sharedMesh = m;
                    Solid(g, ground);
                    parts++;
                }
        }

        /// <summary>A model file. Solid unless told otherwise.</summary>
        public GameObject Obj(string path, Vector3 at, float scale = 1, float yaw = 0, bool solid = true, GroundType ground = GroundType.Snow)
        {
            parts++;
            var g = ObjFile.Load(path).Build(Root, solid);
            g.transform.localPosition = at;
            g.transform.localEulerAngles = new Vector3(0, yaw, 0);
            g.transform.localScale = Vector3.one * scale;
            return Solid(g, ground);
        }

        /// <summary>An empty holder for things that are only for show. Fill it with Shapes.</summary>
        public Transform Decor(Vector3 at, float yaw = 0, float scale = 1)
        {
            var t = Shapes.Group(Root, "Decor", at.x, at.y, at.z);
            t.localEulerAngles = new Vector3(0, yaw, 0);
            t.localScale = Vector3.one * scale;
            return t;
        }

        public Light Light(Vector3 at, Color c, float range = 30, float strength = 1) { return Fx.Lamp(Root, at, c, range, strength); }

        /// <summary>Where Santas appear, on the ground. Spread out at least 8 (20 is best). They face the middle.</summary>
        public void Spawn(Vector3 at) { spawns.Add(at); }

        /// <summary>Where presents land, on the ground. One must be the centre: the first present of a round lands there.</summary>
        public void Present(Vector3 at, bool isCentre = false)
        {
            if (isCentre) centre = at;
            else drops.Add(at);
        }

        /// <summary>Evenly spaced spawn points in a circle, dropped onto the ground below.</summary>
        public void SpawnCircle(int count, float radius, float from = 60)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count;
                Spawn(OnGround(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, from));
            }
        }

        public void PresentCircle(int count, float radius, float from = 60, float offset = .4f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count + offset;
                Present(OnGround(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, from));
            }
        }

        /// <summary>The highest solid point at x, z. Only sees what has been built so far.</summary>
        public Vector3 OnGround(float x, float z, float from = 60)
        {
            RaycastHit h;
            var o = Root.TransformPoint(new Vector3(x, from, z));
            return Physics.Raycast(o, Vector3.down, out h, from + 200, 1 << Layer) ? Root.InverseTransformPoint(h.point) : new Vector3(x, 0, z);
        }

        // Ready-made scenery.
        public void Tree(Vector3 at, float height = 12)
        {
            float k = height / 18f;
            Box(at + Vector3.up * 1.5f * k, new Vector3(2, 3, 2) * k, Palette.Brown, Vector3.zero, GroundType.Wood);
            var t = Decor(at, 0, k);
            Color[] lamp = { Palette.Red, Palette.Gold, Palette.Pink, Palette.Ice };
            for (int i = 0; i < 6; i++)
            {
                float w = 9 - i * 1.4f, y = 4 + i * 2.4f;
                Shapes.Box(t, 0, y, 0, w, 1.6f, w, Palette.Green);
                Shapes.Box(t, 0, y + 1, 0, w * .92f, .5f, w * .92f, Palette.White);
                for (int s = 0; s < 4; s++)
                    Shapes.Box(t, s < 2 ? (s * 2 - 1) * w / 2 : 0, y, s > 1 ? (s * 2 - 5) * w / 2 : 0, .6f, .6f, .6f, lamp[(i + s) % 4]);
            }
            Shapes.Box(t, 0, 19, 0, 1.6f, 1.6f, .5f, Palette.Gold, 0, 0, 45);
        }

        public void Gift(Vector3 at, float size, Color paper, Color ribbon)
        {
            Box(at + Vector3.up * size / 2, Vector3.one * size, paper, Vector3.zero, GroundType.Wood);
            var t = Decor(at);
            Shapes.Box(t, 0, size / 2, 0, size * 1.02f, size * 1.02f, size * .2f, ribbon);
            Shapes.Box(t, 0, size / 2, 0, size * .2f, size * 1.02f, size * 1.02f, ribbon);
            Shapes.Box(t, -size * .14f, size + .3f, 0, size * .36f, .35f, .35f, ribbon, 0, 0, 25);
            Shapes.Box(t, size * .14f, size + .3f, 0, size * .36f, .35f, .35f, ribbon, 0, 0, -25);
        }

        public void CandyCane(Vector3 at, float height = 20, float yaw = 0)
        {
            float k = height / 22f;
            Box(at + Vector3.up * height * .42f, new Vector3(2.2f * k, height * .84f, 2.2f * k), Palette.White, new Vector3(0, yaw, 0),
                GroundType.Wood);
            var t = Decor(at, yaw, k);
            for (int i = 0; i < 12; i++)
                Shapes.Box(t, 0, .8f + i * 1.6f, 0, 2.4f, 1.6f, 2.4f, i % 2 == 0 ? Palette.Red : Palette.White, 0, i * 7);
            for (int i = 0; i < 4; i++)
                Shapes.Box(t, (i + .5f) * 1.6f, 19.8f + (i == 1 || i == 2 ? .7f : 0), 0, 1.7f, 2.2f, 2.2f, i % 2 == 0 ? Palette.White : Palette.Red);
        }
    }

    /// <summary>Which map is being played, and swapping the level for it.</summary>
    public static class Maps
    {
        public const string Original = "";
        public static readonly List<Map> All = new List<Map>();
        static GameObject root;
        static readonly List<GameObject> hidden = new List<GameObject>();
        static readonly List<GameObject> points = new List<GameObject>();

        /// <summary>The map in use, or null for the original level.</summary>
        public static Map Current { get; private set; }

        /// <summary>Id of the map wanted for this match. Empty is the original.</summary>
        public static string Wanted { get; private set; }

        internal static float LoadedIn;
        static Maps() { Wanted = ""; }
        public static Map Find(string id) { return All.Find(m => m.Id == id); }

        public static string NameOf(string id)
        {
            var m = Find(id);
            return id == Original ? "Original map" : m != null ? m.Name : id;
        }

        /// <summary>Santas below this height die.</summary>
        public static float KillHeight { get { return Current != null ? Current.KillHeight : -12; } }

        internal static void Add(Map m)
        {
            if (string.IsNullOrEmpty(m.Id)) m.Id = m.Mod.Info.Id;
            if (string.IsNullOrEmpty(m.Name)) m.Name = m.Id;
            if (Find(m.Id) != null) throw new Exception("there is already a map called \"" + m.Id + "\"");
            All.Add(m);
            if (Session.InMatch && Wanted == m.Id) Refresh();
        }

        internal static void Remove(Map m)
        {
            All.Remove(m);
            if (Current == m) Refresh();
        }

        internal static void Want(string id) { Wanted = id ?? ""; }

        /// <summary>Host: move everyone to another map now.</summary>
        public static void Change(string id)
        {
            if (!BoltNetwork.isServer || (id != Original && Find(id) == null)) return;
            Net.Send("map", id, 1);
        }

        internal static void Received(string id, bool move)
        {
            if (id == Wanted && (Current != null || id == Original)) return;
            Wanted = id;
            Apply();
            if (move)
            {
                Kit.Toast(NameOf(id).ToUpper(), "", 3);
                if (BoltNetwork.isServer) MoveEveryone();
            }
        }

        internal static void Refresh()
        {
            if (!Session.InLevel) return;
            Apply();
            if (BoltNetwork.isServer) MoveEveryone();
        }

        static void MoveEveryone()
        {
            var p = UnityEngine.Object.FindObjectsOfType<SpawnPoint>();
            int i = 0;
            if (p.Length > 0)
                foreach (var s in Santa.Living())
                {
                    s.Body.FallHeightToKillPlayer = KillHeight;
                    s.transform.position = p[i++ % p.Length].transform.position;
                    s.Velocity = Vector3.zero;
                }
        }

        // Everything the level brought with it, except what the match itself needs. Noted when the level loads, so nothing that appears later is touched.
        static List<GameObject> level;

        static void NoteLevel()
        {
            if (level != null) return;
            level = new List<GameObject>();
            foreach (var g in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (g == root || points.Contains(g) || g.name.StartsWith("SantaKit")) continue;
                if (g.GetComponentInChildren<Canvas>(true) || g.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true)
                    || g.GetComponentInChildren<BoltEntity>(true) || g.GetComponentInChildren<GameplaySceneManager>(true))
                    continue;
                if (g.GetComponentInChildren<Renderer>(true) || g.GetComponentInChildren<Light>(true) || g.GetComponentInChildren<Collider>(true))
                    level.Add(g);
            }
        }

        internal static void Forget()
        {
            level = null;
            root = null;
            hidden.Clear();
            points.Clear();
            Current = null;
        }

        static void Clear()
        {
            foreach (var p in points)
                if (p) UnityEngine.Object.DestroyImmediate(p);
            points.Clear();
            if (root) UnityEngine.Object.DestroyImmediate(root);
            root = null;
            Current = null;
            foreach (var g in hidden)
                if (g) g.SetActive(true);
            hidden.Clear();
        }

        /// <summary>Build the wanted map, or bring back the original.</summary>
        internal static void Apply()
        {
            float t = Time.realtimeSinceStartup;
            NoteLevel();
            Clear();
            var m = Find(Wanted);
            if (Wanted != Original && m == null)
                Kit.Log.LogWarning("The map \"" + Wanted + "\" is not there. Using the original.");
            if (m != null)
            {
                foreach (var g in level)
                    if (g && g.activeSelf)
                    {
                        hidden.Add(g);
                        g.SetActive(false);
                    }
                root = new GameObject("Map " + m.Id);
                var b = new MapBuilder(root.transform);
                try
                {
                    m.Build(b);
                    Check(b);
                    foreach (var p in b.spawns) Point<SpawnPoint>(p + Vector3.up * .6f);
                    Point<WeaponDropPoint>(b.centre.Value).IsStartAreaDropPoint = true;
                    foreach (var p in b.drops) Point<WeaponDropPoint>(p);
                    Current = m;
                }
                catch (Exception e)
                {
                    Mods.Fault(m.Mod.Info, "map " + m.Id, e);
                    Kit.Toast("MAP PROBLEM", e.Message, 6);
                    Clear();
                }
            }
            // The game remembers these lists, so give it the new ones.
            if (ServerCharacterManager.Instance)
                AccessTools.Field(typeof(ServerCharacterManager), "_spawnPoints").SetValue(ServerCharacterManager.Instance, null);
            if (WeaponDropManager.Instance)
                AccessTools.Field(typeof(WeaponDropManager), "_dropPoints").SetValue(WeaponDropManager.Instance,
                    new List<WeaponDropPoint>(UnityEngine.Object.FindObjectsOfType<WeaponDropPoint>()));
            Sky.Refresh();
            LoadedIn = Time.realtimeSinceStartup - t;
            Kit.Log.LogInfo("Map: " + NameOf(Current != null ? Current.Id : Original) + " in " + LoadedIn.ToString("0.00") + " s");
        }

        static T Point<T>(Vector3 at) where T : Component
        {
            var g = new GameObject(typeof(T).Name);
            g.AddComponent<MeshRenderer>();
            g.transform.position = at;
            points.Add(g);
            return g.AddComponent<T>();
        }

        static void Check(MapBuilder b)
        {
            if (b.parts == 0) throw new Exception("the map is empty");
            if (b.spawns.Count < 2) throw new Exception("the map needs at least 2 spawns, better 20");
            if (!b.centre.HasValue) throw new Exception("one present has to be the centre");
            if (b.drops.Count < 3) throw new Exception("the map needs at least 3 more presents, better 9");
            foreach (var p in b.spawns)
            {
                float d;
                if (!Santa.GroundBelow(p + Vector3.up * 2, out d) || d > 8)
                    Kit.Log.LogWarning("Map: there is no ground under the spawn at " + p);
            }
        }

        internal static void Tick(float dt)
        {
            if (Current != null)
                try { Current.Tick(dt); }
            catch (Exception e) { Mods.Fault(Current.Mod.Info, "map", e); }
        }
    }
}
