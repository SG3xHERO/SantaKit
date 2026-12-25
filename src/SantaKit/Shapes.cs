using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Builds models out of simple coloured shapes, in the game's own toon look. None of these have collision; see MapBuilder for solid ones.</summary>
    public static class Shapes
    {
        static Material toon;
        static Shader additive;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        public static Material Paint(Color c)
        {
            Material m;
            if (cache.TryGetValue(c, out m) && m) return m;
            m = NewPaint();
            m.color = c;
            cache[c] = m;
            return m;
        }

        internal static Material NewPaint()
        {
            if (!toon)
                foreach (var x in Resources.FindObjectsOfTypeAll<Material>())
                    if (x.shader && x.shader.name == "Toon/Lit" && x.HasProperty("_Color"))
                    {
                        toon = x;
                        break;
                    }
            var m = toon ? new Material(toon) : new Material(Shader.Find("Diffuse"));
            m.mainTexture = Texture2D.whiteTexture;
            m.name = "SantaKit";
            return m;
        }

        /// <summary>A plain colour that ignores light and shadow, like a neon tube.</summary>
        public static Material Bright(Color c)
        {
            var s = Shader.Find("Particles/Alpha Blended");
            if (!s) return Paint(c);
            var m = new Material(s);
            m.SetColor("_TintColor", new Color(c.r * .5f, c.g * .5f, c.b * .5f, .5f)); // the shader doubles it
            m.mainTexture = Texture2D.whiteTexture;
            return m;
        }

        /// <summary>A see-through, glowing material. Each call makes a new one.</summary>
        public static Material Glow(Color c)
        {
            if (!additive) additive = Shader.Find("Particles/Additive");
            var m = new Material(additive);
            m.SetColor("_TintColor", c);
            m.mainTexture = Texture2D.whiteTexture;
            return m;
        }

        public static Transform Group(Transform parent, string name, float x = 0, float y = 0, float z = 0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, z);
            return t;
        }

        public static GameObject Make(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Color c, Vector3 turn)
        {
            var g = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.transform.localEulerAngles = turn;
            g.GetComponent<Renderer>().sharedMaterial = Paint(c);
            return g;
        }

        public static GameObject Box(Transform p, float x, float y, float z, float sx, float sy, float sz, Color c, float rx = 0, float ry = 0,
            float rz = 0)
        {
            return Make(PrimitiveType.Cube, p, new Vector3(x, y, z), new Vector3(sx, sy, sz), c, new Vector3(rx, ry, rz));
        }

        public static GameObject Ball(Transform p, float x, float y, float z, float size, Color c)
        {
            return Make(PrimitiveType.Sphere, p, new Vector3(x, y, z), Vector3.one * size, c, Vector3.zero);
        }

        /// <summary>Height is the full height. Stands along y unless turned.</summary>
        public static GameObject Cylinder(Transform p, float x, float y, float z, float width, float height, Color c, float rx = 0, float ry = 0,
            float rz = 0)
        {
            return Make(PrimitiveType.Cylinder, p, new Vector3(x, y, z), new Vector3(width, height / 2, width), c, new Vector3(rx, ry, rz));
        }

        /// <summary>Red and white bar along z.</summary>
        public static void Candy(Transform p, float x, float y, float z, float length, float width, float stripe)
        {
            int n = Mathf.RoundToInt(length / stripe);
            for (int i = 0; i < n; i++)
                Box(p, x, y, z + stripe * (i + .5f), width, width, stripe, i % 2 == 0 ? Palette.Red : Palette.White);
        }
    }

    /// <summary>A model described in JSON: a list of shapes, or an .obj file.</summary>
    public class Model
    {
        readonly List<Action<Transform>> parts = new List<Action<Transform>>();
        public int Count { get { return parts.Count; } }

        public static Model Read(JsonObject j, string folder, string where)
        {
            var m = new Model();
            if (j == null) throw new FormatException(where + " needs a \"model\"");
            float scale = j.Number("scale", 1);
            Vector3 move = j.Vector("offset", Vector3.zero), turn = j.Vector("turn", Vector3.zero);
            var inner = new List<Action<Transform>>();
            string obj = j.Text("obj", null);
            if (obj != null)
            {
                var mesh = ObjFile.Load(SafePath(folder, obj));
                inner.Add(t => mesh.Build(t, false));
            }
            foreach (var p in j.Objects("parts"))
            {
                string shape = p.Text("shape", "box");
                PrimitiveType type = Shape(shape);
                Vector3 at = p.Vector("at", Vector3.zero), size = p.Vector("size", Vector3.one), rot = p.Vector("turn", Vector3.zero);
                var c = p.Color("color", Palette.White);
                bool glow = p.Flag("glow", false);
                if (type == PrimitiveType.Cylinder) size.y /= 2;
                Content.Leftovers(p, where + " part");
                inner.Add(t =>
                {
                    var g = Shapes.Make(type, t, at, size, c, rot);
                    if (glow) g.GetComponent<Renderer>().sharedMaterial = Shapes.Glow(Palette.Alpha(c, .8f));
                });
            }
            if (inner.Count == 0) throw new FormatException(where + ": the model has no \"parts\" and no \"obj\"");
            Content.Leftovers(j, where + " model");
            m.parts.Add(t =>
            {
                var g = Shapes.Group(t, "Model");
                g.localPosition = move;
                g.localEulerAngles = turn;
                g.localScale = Vector3.one * scale;
                foreach (var a in inner) a(g);
            });
            return m;
        }

        public static PrimitiveType Shape(string s)
        {
            switch (s)
            {
                case "box":
                    return PrimitiveType.Cube;
                case "ball":
                    return PrimitiveType.Sphere;
                case "cylinder":
                    return PrimitiveType.Cylinder;
                case "capsule":
                    return PrimitiveType.Capsule;
            }
            throw new FormatException("\"shape\" should be box, ball, cylinder or capsule, not \"" + s + "\"");
        }

        internal static string SafePath(string folder, string rel)
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar, p = Path.GetFullPath(Path.Combine(folder, rel));
            if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("\"" + rel + "\" is outside the mod's folder");
            if (!File.Exists(p)) throw new FormatException("\"" + rel + "\" does not exist");
            return p;
        }

        public void Build(Transform parent)
        {
            foreach (var p in parts) p(parent);
        }
    }

    /// <summary>Loads .obj models, for example from Blender or Blockbench, with the colours and pictures from the .mtl.</summary>
    public class ObjFile
    {
        class Part
        {
            public Mesh mesh;
            public Material material;
        }

        readonly List<Part> parts = new List<Part>();
        static readonly Dictionary<string, ObjFile> cache = new Dictionary<string, ObjFile>();

        public static ObjFile Load(string path)
        {
            string key = path + File.GetLastWriteTimeUtc(path).Ticks;
            ObjFile o;
            if (!cache.TryGetValue(key, out o)) cache[key] = o = new ObjFile(path);
            return o;
        }

        ObjFile(string path)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var vn = new List<Vector3>();
            var mats = new Dictionary<string, Material>();
            string use = "";
            var groups = new Dictionary<string, List<int[]>>();
            int line = 0;
            string dir = Path.GetDirectoryName(path);
            foreach (var raw in File.ReadAllLines(path))
            {
                line++;
                var p = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;
                try
                {
                    if (p[0] == "v") v.Add(new Vector3(-F(p[1]), F(p[2]), F(p[3])));
                    else if (p[0] == "vt") uv.Add(new Vector2(F(p[1]), F(p[2])));
                    else if (p[0] == "vn") vn.Add(new Vector3(-F(p[1]), F(p[2]), F(p[3])));
                    else if (p[0] == "mtllib")
                    {
                        string m = Path.Combine(dir, Path.GetFileName(raw.Trim().Substring(6).Trim()));
                        if (File.Exists(m)) ReadMaterials(m, mats);
                    }
                    else if (p[0] == "usemtl") use = raw.Trim().Substring(6).Trim();
                    else if (p[0] == "f")
                    {
                        List<int[]> g;
                        if (!groups.TryGetValue(use, out g)) groups[use] = g = new List<int[]>();
                        var c = new int[p.Length - 1][];
                        for (int i = 1; i < p.Length; i++)
                        {
                            var q = p[i].Split('/');
                            c[i - 1] = new[] { At(q[0], v.Count), q.Length > 1 && q[1] != "" ? At(q[1], uv.Count) : -1,
                                q.Length > 2 && q[2] != "" ? At(q[2], vn.Count) : -1 };
                        }
                        for (int i = 2; i < c.Length; i++)
                        {
                            g.Add(c[0]);
                            g.Add(c[i]);
                            g.Add(c[i - 1]);
                        }
                    }
                }
                catch (Exception e) { throw new FormatException(Path.GetFileName(path) + " line " + line + ": " + e.Message); }
            }
            foreach (var g in groups)
                for (int from = 0; from < g.Value.Count; from += 64998)
                {
                    int n = Math.Min(64998, g.Value.Count - from);
                    var a = new Vector3[n];
                    var b = new Vector2[n];
                    var d = new Vector3[n];
                    var tri = new int[n];
                    bool normals = true;
                    for (int i = 0; i < n; i++)
                    {
                        var c = g.Value[from + i];
                        a[i] = v[c[0]];
                        if (c[1] >= 0) b[i] = uv[c[1]];
                        if (c[2] >= 0) d[i] = vn[c[2]];
                        else normals = false;
                        tri[i] = i;
                    }
                    var m = new Mesh { name = Path.GetFileName(path), vertices = a, uv = b };
                    if (normals) m.normals = d;
                    m.triangles = tri;
                    if (!normals) m.RecalculateNormals();
                    m.RecalculateBounds();
                    Material mt;
                    if (!mats.TryGetValue(g.Key, out mt)) mt = Shapes.Paint(Palette.White);
                    parts.Add(new Part { mesh = m, material = mt });
                }
            if (parts.Count == 0) throw new FormatException(Path.GetFileName(path) + " has no faces");
        }

        static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        static int At(string s, int count)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture);
            i = i < 0 ? count + i : i - 1;
            if (i < 0 || i >= count) throw new FormatException("point " + s + " does not exist");
            return i;
        }

        static void ReadMaterials(string file, Dictionary<string, Material> into)
        {
            Material m = null;
            foreach (var raw in File.ReadAllLines(file))
            {
                var l = raw.Trim();
                if (l.StartsWith("newmtl "))
                {
                    m = Shapes.NewPaint();
                    into[l.Substring(7).Trim()] = m;
                }
                else if (m != null && l.StartsWith("Kd "))
                {
                    var p = l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    m.color = new Color(F(p[1]), F(p[2]), F(p[3]));
                }
                else if (m != null && l.StartsWith("map_Kd "))
                {
                    string t = Path.Combine(Path.GetDirectoryName(file), Path.GetFileName(l.Substring(7).Trim()));
                    if (File.Exists(t))
                    {
                        var x = new Texture2D(2, 2);
                        x.LoadImage(File.ReadAllBytes(t));
                        x.filterMode = x.width <= 128 ? FilterMode.Point : FilterMode.Bilinear;
                        m.mainTexture = x;
                        m.color = Color.white;
                    }
                }
            }
        }

        /// <summary>Put the model into the scene, with collision if solid is true.</summary>
        public GameObject Build(Transform parent, bool solid)
        {
            var g = new GameObject("Obj");
            g.transform.SetParent(parent, false);
            foreach (var p in parts)
            {
                var o = new GameObject(p.mesh.name);
                o.transform.SetParent(g.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                o.AddComponent<MeshRenderer>().sharedMaterial = p.material;
                if (solid) o.AddComponent<MeshCollider>().sharedMesh = p.mesh;
            }
            return g;
        }
    }

    /// <summary>Turns something around all the time.</summary>
    public class Spin : MonoBehaviour
    {
        public Vector3 Rate;
        void Update() { transform.Rotate(Rate * Time.deltaTime, Space.Self); }
    }

    /// <summary>Always faces the camera.</summary>
    public class Billboard : MonoBehaviour
    {
        void OnWillRenderObject()
        {
            var c = Camera.current;
            if (c) transform.rotation = c.transform.rotation;
        }
    }
}
