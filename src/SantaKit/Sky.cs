using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaKit
{
    /// <summary>Sky, sun and fog. A map can bring one, and a mod can add one that wins over the map's.</summary>
    public class Sky
    {
        public Color Top = new Color(.02f, .03f, .14f), Middle = new Color(.12f, .11f, .38f), Horizon = new Color(.45f, .16f, .5f),
            Below = new Color(.09f, .07f, .24f);

        public Color Ambient = new Color(.22f, .23f, .36f), Sun = new Color(.66f, .76f, 1f), Fog = new Color(.13f, .11f, .3f);
        public float SunStrength = .55f, FogAmount = .0042f;
        public Vector3 SunAngle = new Vector3(42, -35, 0);
        public bool Stars = true, Moon = true, Aurora, Snow;

        /// <summary>For skies added by a mod: leave custom maps alone.</summary>
        public bool OnlyOriginalMap;

        public SantaMod Mod { get; internal set; }
        public static Sky Night() { return new Sky(); }

        public static Sky Day()
        {
            return new Sky { Top = new Color(.2f, .45f, .85f), Middle = new Color(.42f, .68f, .95f), Horizon = new Color(.82f, .91f, 1f),
                Below = new Color(.75f, .82f, .9f), Ambient = new Color(.4f, .45f, .55f), Sun = new Color(1f, .96f, .86f), SunStrength = .5f,
                Fog = new Color(.8f, .88f, .97f), FogAmount = .0025f, SunAngle = new Vector3(50, -30, 0), Stars = false, Moon = false };
        }

        public static Sky Sunset()
        {
            return new Sky { Top = new Color(.14f, .13f, .38f), Middle = new Color(.62f, .28f, .46f), Horizon = new Color(1f, .56f, .28f),
                Below = new Color(.5f, .25f, .3f), Ambient = new Color(.42f, .32f, .42f), Sun = new Color(1f, .66f, .4f), SunStrength = .8f,
                Fog = new Color(.72f, .38f, .38f), FogAmount = .003f, SunAngle = new Vector3(18, -60, 0), Moon = false };
        }

        static readonly List<Sky> added = new List<Sky>();

        internal static void Add(Sky s)
        {
            added.Add(s);
            Refresh();
        }

        internal static void Remove(Sky s)
        {
            added.Remove(s);
            Refresh();
        }

        /// <summary>The sky in use, or null for the game's own.</summary>
        public static Sky Current { get; private set; }

        class Lamp
        {
            public Light l;
            public Color c;
            public float i, strength;
            public LightShadows s;
            public Quaternion r;
        }

        static readonly List<Lamp> lamps = new List<Lamp>();
        static bool kept;
        static Color amb, fogC;
        static AmbientMode ambM;
        static bool fog;
        static float fogD;
        static FogMode fogM;
        static Material box;
        static GameObject root;
        static Light sun;
        static Transform dome;
        static ParticleSystem snow;
        static Mesh[] ribbon;
        static Material[] stars;

        internal static void Forget()
        {
            kept = false;
            lamps.Clear();
            root = null;
            sun = null;
            dome = null;
            snow = null;
            ribbon = null;
            stars = null;
            Current = null;
        }

        static void Keep()
        {
            if (kept) return;
            kept = true;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
                if (l.type == LightType.Directional)
                    lamps.Add(new Lamp { l = l, c = l.color, i = l.intensity, s = l.shadows, r = l.transform.rotation, strength = l.shadowStrength });
            amb = RenderSettings.ambientLight;
            ambM = RenderSettings.ambientMode;
            fog = RenderSettings.fog;
            fogC = RenderSettings.fogColor;
            fogD = RenderSettings.fogDensity;
            fogM = RenderSettings.fogMode;
            box = RenderSettings.skybox;
        }

        /// <summary>Apply again after changing a Sky's values.</summary>
        public static void Refresh()
        {
            if (!Session.InLevel) return;
            Keep();
            if (root) UnityEngine.Object.Destroy(root);
            root = null;
            dome = null;
            snow = null;
            ribbon = null;
            stars = null;
            sun = null;
            var s = added.FindLast(x => !x.OnlyOriginalMap || Maps.Current == null) ?? (Maps.Current != null ? Maps.Current.Sky ?? Night() : null);
            Current = s;
            if (s == null)
            {
                foreach (var o in lamps)
                    if (o.l) { o.l.enabled = true; }
                RenderSettings.ambientMode = ambM;
                RenderSettings.ambientLight = amb;
                RenderSettings.fog = fog;
                RenderSettings.fogColor = fogC;
                RenderSettings.fogDensity = fogD;
                RenderSettings.fogMode = fogM;
                RenderSettings.skybox = box;
                Display.ApplyLights();
                return;
            }
            foreach (var o in lamps)
                if (o.l) o.l.enabled = false;
            root = new GameObject("SantaKit Sky");
            var g = new GameObject("Sun");
            g.transform.SetParent(root.transform, false);
            g.transform.rotation = Quaternion.Euler(s.SunAngle);
            sun = g.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = s.Sun;
            sun.intensity = s.SunStrength;
            sun.shadowStrength = .75f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = s.Ambient;
            RenderSettings.fog = s.FogAmount > 0;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.Fog;
            RenderSettings.fogDensity = s.FogAmount;
            RenderSettings.skybox = null;
            dome = Shapes.Group(root.transform, "Dome");
            Dome(s);
            if (s.Snow) Snowfall();
            Display.ApplyLights();
        }

        internal static IEnumerable<Light> Suns()
        {
            if (sun) yield return sun;
            else
                foreach (var o in lamps)
                    if (o.l) yield return o.l;
        }

        static Material Sprite(Texture t, Color c, int queue)
        {
            var m = new Material(Shader.Find("Sprites/Default"));
            m.mainTexture = t;
            m.color = c;
            m.renderQueue = queue;
            return m;
        }

        static readonly Bounds everywhere = new Bounds(Vector3.zero, Vector3.one * 5000);

        static void Part(string n, Mesh mesh, Material m)
        {
            mesh.bounds = everywhere;
            var g = new GameObject(n);
            g.transform.SetParent(dome, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Texture2D streak, moon;

        static void Dome(Sky s)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            const int N = 40;
            float[] el = { -90, -12, -2, 5, 14, 30, 55, 90 };
            Color[] cc = { s.Below * .5f, s.Below, s.Horizon, Color.Lerp(s.Horizon, s.Middle, .45f), s.Middle, Color.Lerp(s.Middle, s.Top, .6f),
                s.Top, s.Top * .8f };
            for (int j = 0; j < el.Length; j++)
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2 / N, e = el[j] * Mathf.Deg2Rad;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * 900);
                    c.Add(Palette.Alpha(cc[j], 1));
                    if (j < el.Length - 1 && i < N)
                    {
                        int q = j * (N + 1) + i;
                        t.AddRange(new[] { q, q + 1, q + N + 1, q + 1, q + N + 2, q + N + 1 });
                    }
                }
            var d = new Mesh();
            d.SetVertices(v);
            d.SetColors(c);
            d.SetTriangles(t, 0);
            Part("Air", d, Sprite(Texture2D.whiteTexture, Color.white, 1000));
            if (s.Stars)
            {
                stars = new Material[3];
                var old = UnityEngine.Random.state;
                UnityEngine.Random.InitState(7);
                for (int l = 0; l < 3; l++)
                {
                    v.Clear();
                    c.Clear();
                    t.Clear();
                    var uv = new List<Vector2>();
                    for (int i = 0; i < 420; i++)
                    {
                        var p = UnityEngine.Random.onUnitSphere;
                        p.y = Mathf.Abs(p.y) * .95f + .05f;
                        p = p.normalized * 860;
                        var q = Quaternion.LookRotation(p);
                        float z = UnityEngine.Random.Range(1.2f, 3.2f) * (i % 40 == 0 ? 2.4f : 1);
                        int n = v.Count;
                        for (int k = 0; k < 4; k++)
                        {
                            v.Add(p + q * new Vector3(k == 0 || k == 3 ? -z : z, k < 2 ? -z : z, 0));
                            uv.Add(new Vector2(k == 0 || k == 3 ? 0 : 1, k < 2 ? 0 : 1));
                            c.Add(Color.Lerp(new Color(.7f, .8f, 1f), new Color(1f, .85f, .7f), UnityEngine.Random.value));
                        }
                        t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                    }
                    var m = new Mesh();
                    m.SetVertices(v);
                    m.SetColors(c);
                    m.SetUVs(0, uv);
                    m.SetTriangles(t, 0);
                    stars[l] = Sprite(Fx.SoftDot, Color.white, 1001);
                    Part("Stars", m, stars[l]);
                }
                UnityEngine.Random.state = old;
            }
            if (s.Moon)
            {
                if (!moon)
                    moon = Fx.Tex(128, 128, (x, y) =>
                    {
                        float r = Mathf.Sqrt(x * x + y * y), k = .82f + .18f * Mathf.PerlinNoise(x * 3 + 9, y * 3 + 4);
                        return new Color(k, k, k, Mathf.Clamp01((.92f - r) * 30));
                    });
                var mp = new Vector3(-.45f, .5f, .75f).normalized * 840;
                foreach (var z in new[] { new Vector2(75, .95f), new Vector2(75, .95f), new Vector2(330, .25f) })
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(dome, false);
                    g.transform.localPosition = mp;
                    g.transform.localRotation = Quaternion.LookRotation(mp);
                    g.transform.localScale = Vector3.one * z.x;
                    g.GetComponent<Renderer>().sharedMaterial = Sprite(z.x < 100 ? moon : Fx.SoftDot, new Color(.8f, .88f, 1f, z.y), 1002);
                }
            }
            if (s.Aurora)
            {
                if (!streak)
                {
                    streak = Fx.Tex(256, 64, (x, y) =>
                    {
                        float n = .35f + .65f * Mathf.PerlinNoise(x * 22 + 40, .5f) * Mathf.PerlinNoise(x * 7 + 4, 2.5f) * 2, h = (y + 1) / 2;
                        return new Color(1, 1, 1, Mathf.Clamp01(n * Mathf.Pow(1 - h, 1.6f) * Mathf.Clamp01(h * 9)));
                    });
                    streak.wrapMode = TextureWrapMode.Repeat;
                }
                ribbon = new Mesh[3];
                for (int r = 0; r < 3; r++)
                {
                    const int M = 90;
                    v = new List<Vector3>();
                    var uv = new List<Vector2>();
                    c = new List<Color>();
                    t = new List<int>();
                    for (int i = 0; i <= M; i++)
                        for (int j = 0; j < 2; j++)
                        {
                            v.Add(Vector3.zero);
                            uv.Add(new Vector2(i * 3f / M + r * .3f, j));
                            var col = j == 0 ? Color.Lerp(new Color(.1f, 1f, .5f), new Color(.1f, .85f, 1f), (float)i / M) : new Color(.75f, .2f, 1f);
                            col.a = Mathf.Sin(Mathf.PI * i / M);
                            c.Add(col);
                            if (j == 0 && i < M)
                            {
                                int q = i * 2;
                                t.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 });
                            }
                        }
                    var m = new Mesh();
                    m.MarkDynamic();
                    m.SetVertices(v);
                    m.SetUVs(0, uv);
                    m.SetColors(c);
                    m.SetTriangles(t, 0);
                    ribbon[r] = m;
                    Part("Aurora", m, Sprite(streak, new Color(1, 1, 1, .85f - .15f * r), 1003));
                }
                Wave(0);
            }
        }

        static readonly Vector3[] wave = new Vector3[182];

        static void Wave(float t)
        {
            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i <= 90; i++)
                {
                    float u = i / 90f, a = Mathf.Lerp(-.5f, 2.4f, u) + r * 1.9f,
                        rad = 560 + 80 * Mathf.Sin(u * 9 + t * .22f + r) + 36 * Mathf.Sin(u * 23 - t * .4f),
                        y = 130 + r * 45 + 34 * Mathf.Sin(u * 6 + t * .3f + r * 2);
                    var p = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    wave[i * 2] = p;
                    wave[i * 2 + 1] = p + new Vector3(0, 190 + 55 * Mathf.Sin(u * 14 + t * .55f), 0);
                }
                ribbon[r].vertices = wave;
            }
        }

        static void Snowfall()
        {
            snow = new GameObject("Snowfall").AddComponent<ParticleSystem>();
            snow.transform.SetParent(root.transform, false);
            snow.Stop();
            var m = snow.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 2600;
            m.startLifetime = 7;
            m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(.08f, .3f);
            m.startColor = new Color(.85f, .92f, 1f, .8f);
            m.gravityModifier = 0;
            var e = snow.emission;
            e.rateOverTime = 340;
            var sh = snow.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.box = new Vector3(80, 1, 80);
            var v = snow.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-2.5f, .5f);
            v.y = new ParticleSystem.MinMaxCurve(-5.5f, -3f);
            v.z = new ParticleSystem.MinMaxCurve(-1f, 1.5f);
            var b = new Material(Shader.Find("Particles/Alpha Blended"));
            b.mainTexture = Fx.SoftDot;
            snow.GetComponent<Renderer>().sharedMaterial = b;
            snow.Play();
        }

        internal static void Tick()
        {
            if (!root) return;
            float t = Time.time;
            if (stars != null)
                for (int i = 0; i < 3; i++)
                    stars[i].color = new Color(1, 1, 1, .65f + .35f * Mathf.Sin(t * (1.1f + i * .7f) + i * 2));
            if (ribbon != null) Wave(t);
            foreach (var c in Camera.allCameras)
            {
                if (c.targetTexture) continue;
                dome.position = c.transform.position;
                if (snow) snow.transform.position = c.transform.position + Vector3.up * 18 + c.transform.forward * 18;
            }
        }
    }
}
