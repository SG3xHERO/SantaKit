using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaKit
{
    /// <summary>Sounds, flashes, flying cubes, sparks, fire, rings, trails and camera shake. Safe to call anywhere; the player's "Effects" setting decides how much is drawn.</summary>
    public static class Fx
    {
        class Bit
        {
            public Transform t;
            public Vector3 v, spin;
            public float life, max, size, grav;
            public bool grow;
            public Material mat;
            public Color c;
        }

        static List<Bit> bits = new List<Bit>();
        static AudioClip shot, pop, boom, wind, sparkle, roll;
        static float vol = 1f;
        public static int Count { get { return bits.Count; } }

        static AudioClip Synth(string n, float len, System.Func<float, float> f)
        {
            int r = 22050, c = (int)(len * r);
            var d = new float[c];
            for (int i = 0; i < c; i++) d[i] = Mathf.Clamp(f(i / (float)r), -1, 1);
            var a = AudioClip.Create(n, c, 1, r, false);
            a.SetData(d, 0);
            return a;
        }

        static void Init()
        {
            if (shot) return;
            float lp = 0, lp2 = 0;
            System.Func<float> N = () => Random.value * 2 - 1;
            shot = Synth("shot", .18f, t => N() * Mathf.Exp(-t * 28) * .8f + Mathf.Sin(t * 900 * Mathf.Exp(-t * 18)) * Mathf.Exp(-t * 22) * .6f);
            pop = Synth("pop", .2f, t => N() * Mathf.Exp(-t * 40) * .5f + Mathf.Sin(t * 2600 * Mathf.Exp(-t * 14)) * Mathf.Exp(-t * 18) * .6f);
            boom = Synth("boom", 1.3f, t =>
            {
                lp += (N() - lp) * .12f;
                return (lp * 3f + Mathf.Sin(t * 330 * Mathf.Exp(-t * 2.5f)) * .8f) * Mathf.Exp(-t * 3.2f);
            });
            wind = Synth("wind", 1.4f, t =>
            {
                lp2 += (N() - lp2) * Mathf.Lerp(.5f, .05f, t / 1.4f);
                return lp2 * 2.6f * Mathf.Exp(-t * 2.2f) + Mathf.Sin(t * 260) * Mathf.Exp(-t * 5) * .7f;
            });
            float[] notes = { 523, 659, 784, 1047, 1319, 1568, 2093, 1568, 2093 };
            sparkle = Synth("sparkle", 1.6f, t =>
            {
                int i = Mathf.Min((int)(t / .14f), notes.Length - 1);
                float u = t - i * .14f;
                return (Mathf.Sin(t * notes[i] * 6.283f) + .4f * Mathf.Sin(t * notes[i] * 12.566f)) * .35f * Mathf.Exp(-u * 5);
            });
            roll = Synth("land", .25f, t => N() * Mathf.Exp(-t * 25) * .5f + Mathf.Sin(t * 520) * Mathf.Exp(-t * 20) * .5f);
        }

        /// <summary>Built-in sounds: shot, pop, boom, wind, sparkle, land. Or the full path of a .wav.</summary>
        public static void Play(string n, Vector3 p, float v)
        {
            if (n.EndsWith(".wav"))
            {
                PlayFile(n, p, v);
                return;
            }
            Init();
            vol = GameSettingsManger.Instance ? GameSettingsManger.Instance.GetSoundVolume() : 1f;
            var a = n == "shot" ? shot : n == "pop" ? pop : n == "boom" ? boom : n == "wind" ? wind : n == "sparkle" ? sparkle : roll;
            var g = new GameObject("SantaKitSound");
            g.transform.position = p;
            var s = g.AddComponent<AudioSource>();
            s.clip = a;
            s.volume = v * vol;
            s.spatialBlend = 1f;
            s.minDistance = 12;
            s.maxDistance = 160;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            Object.Destroy(g, a.length + .1f);
        }

        static readonly Dictionary<string, AudioClip> files = new Dictionary<string, AudioClip>();

        /// <summary>Play a 16-bit .wav from a mod: Fx.PlayFile(Asset("sounds/bang.wav"), position, 1).</summary>
        public static void PlayFile(string path, Vector3 p, float v)
        {
            AudioClip a;
            if (!files.TryGetValue(path, out a) || !a) files[path] = a = Wav.Load(path);
            var g = new GameObject("SantaKitSound");
            g.transform.position = p;
            var s = g.AddComponent<AudioSource>();
            s.clip = a;
            s.volume = v * (GameSettingsManger.Instance ? GameSettingsManger.Instance.GetSoundVolume() : 1f);
            s.spatialBlend = 1f;
            s.minDistance = 12;
            s.maxDistance = 160;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            Object.Destroy(g, a.length + .1f);
        }

        static void Keep(Bit b)
        {
            if (bits.Count > 500)
            {
                if (bits[0].t) Object.Destroy(bits[0].t.gameObject);
                if (bits[0].mat) Object.Destroy(bits[0].mat);
                bits.RemoveAt(0);
            }
            bits.Add(b);
        }

        public static void Burst(Vector3 p, int n, float speed, float size, float life, System.Func<int, Color> col)
        {
            for (int i = 0; i < n; i++)
            {
                var g = Shapes.Make(PrimitiveType.Cube, null, p, Vector3.one * size, col(i), Vector3.zero);
                var v = Random.onUnitSphere;
                v.y = Mathf.Abs(v.y);
                Keep(new Bit { t = g.transform, v = v * speed * Random.Range(.4f, 1f), spin = Random.insideUnitSphere * 700, life = life, max = life,
                    size = size * Random.Range(.6f, 1.3f), grav = 28 });
            }
        }

        public static void Flash(Vector3 p, float size, float life, Color c)
        {
            var g = Shapes.Make(PrimitiveType.Sphere, null, p, Vector3.one * .1f, Color.white, Vector3.zero);
            var m = Shapes.Glow(c);
            g.GetComponent<Renderer>().sharedMaterial = m;
            Keep(new Bit { t = g.transform, life = life, max = life, size = size, grow = true, mat = m, c = c });
        }

        public static void Muzzle(Vector3 a, Vector3 dir, Color c, float k)
        {
            Pulse(a, c, 11 * k, 2.6f, .09f);
            Jet(a, dir * 22 * k, (int)(6 * k), .13f * k, .22f, c);
            Glow(a, dir * 2, 1.5f * k, .09f, c);
        }

        public static void Beam(Vector3 a, Vector3 b, float w, float life, Color c)
        {
            var g = Shapes.Make(PrimitiveType.Cube, null, (a + b) / 2, Vector3.one, Color.white, Vector3.zero);
            var m = Shapes.Glow(c);
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.transform.rotation = (b - a).sqrMagnitude > .001f ? Quaternion.LookRotation(b - a) : Quaternion.identity;
            g.transform.localScale = new Vector3(w, w, (b - a).magnitude);
            Keep(new Bit { t = g.transform, life = life, max = life, mat = m, c = c });
        }

        static Color[] xmas = { Palette.Red, Palette.White, Palette.Green, Palette.Gold };

        public static void Boom(Vector3 p, float r, bool rainbow)
        {
            Fire(p, r * .6f, rainbow ? 34 : 44, rainbow ? new Color(1f, .45f, .9f) : new Color(1f, .75f, .4f));
            Spark(p, rainbow ? 120 : 80, rainbow ? 34 : 27, .3f, 1.1f,
                i => rainbow ? Palette.Hue(i * .037f) : Color.Lerp(Palette.Gold, Palette.Red, (i % 5) / 5f));
            Ring(p, r * 3.4f, .5f, rainbow ? new Color(1f, .4f, .9f, .6f) : new Color(1f, .7f, .35f, .6f), Flat);
            Pulse(p + Vector3.up, rainbow ? Palette.Pink : new Color(1f, .6f, .25f), r * 5, 5f, .5f);
            Shake(p, r > 3 ? 1.1f : .4f);
            Flash(p, r * 2f, .35f, rainbow ? new Color(1f, .3f, .8f, .5f) : new Color(1f, .55f, .15f, .5f));
            if (rainbow)
                for (int i = 0; i < 6; i++)
                {
                    var c = Palette.Hue(i / 6f);
                    c.a = .25f;
                    Flash(p + Vector3.up * (i * .5f), r * (1.2f + .35f * i), .4f + .1f * i, c);
                }
            Burst(p, rainbow ? 50 : 32, rainbow ? 28 : 22, .5f, 1.3f, i => rainbow ? Palette.Hue(i / 12f) : xmas[i % 4]);
            Play("boom", p, 1f);
            if (rainbow) Play("sparkle", p, 1f);
        }

        internal static void Tick(float dt)
        {
            TickRings(dt);
            TickLights(dt);
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.life -= dt;
                if (b.life <= 0 || !b.t)
                {
                    if (b.t) Object.Destroy(b.t.gameObject);
                    if (b.mat) Object.Destroy(b.mat);
                    bits.RemoveAt(i);
                    continue;
                }
                float k = b.life / b.max;
                if (b.mat)
                {
                    var c = b.c;
                    c.a *= k;
                    b.mat.SetColor("_TintColor", c);
                    if (b.grow) b.t.localScale = Vector3.one * b.size * (1 - k * k);
                }
                else
                {
                    b.v.y -= b.grav * dt;
                    b.t.position += b.v * dt;
                    b.t.Rotate(b.spin * dt);
                    b.t.localScale = Vector3.one * b.size * Mathf.Min(1, k * 2);
                }
            }
        }

        // ---- particles ----
        static ParticleSystem fire, smoke, sparkP, glow;

        class Shock
        {
            public Transform t;
            public Material m;
            public Color c;
            public float life, max, size;
        }

        static List<Shock> rings = new List<Shock>();

        internal static void Reset()
        {
            fire = smoke = sparkP = glow = null;
            rings.Clear();
        }

        static ParticleSystem Make(string n, string shader, int max, float grav, bool stretch, AnimationCurve size, Gradient col)
        {
            var p = new GameObject("SantaKit" + n).AddComponent<ParticleSystem>();
            p.Stop();
            var m = p.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = max;
            m.gravityModifier = grav;
            m.playOnAwake = false;
            var e = p.emission;
            e.enabled = false;
            var s = p.shape;
            s.enabled = false;
            var sz = p.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1, size);
            var c = p.colorOverLifetime;
            c.enabled = true;
            c.color = new ParticleSystem.MinMaxGradient(col);
            var lv = p.limitVelocityOverLifetime;
            lv.enabled = !stretch;
            lv.limit = 2;
            lv.dampen = .12f;
            var r = p.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find(shader));
            mat.mainTexture = SoftDot;
            r.sharedMaterial = mat;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = .05f;
                r.lengthScale = 1.2f;
            }
            p.Play();
            return p;
        }

        static Gradient Fade(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            return g;
        }

        static void Ready()
        {
            if (fire) return;
            var grow = new AnimationCurve(new Keyframe(0, .3f), new Keyframe(.25f, .85f), new Keyframe(1, 1));
            var shrink = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, .1f));
            smoke = Make("Smoke", "Particles/Alpha Blended", 500, -.03f, false, grow, Fade(Color.white, new Color(.6f, .6f, .7f)));
            fire = Make("Fire", "Particles/Additive", 900, -.05f, false, grow, Fade(Color.white, new Color(1f, .35f, .1f)));
            sparkP = Make("Spark", "Particles/Additive", 1600, 2.2f, true, shrink, Fade(Color.white, Color.white));
            glow = Make("Glow", "Particles/Additive", 1200, -.02f, false, shrink, Fade(Color.white, Color.white));
        }

        static void Emit(ParticleSystem p, Vector3 pos, Vector3 v, Color c, float size, float life)
        {
            var e = new ParticleSystem.EmitParams();
            e.position = pos;
            e.velocity = v;
            e.startColor = c;
            e.startSize = size;
            e.startLifetime = life;
            e.rotation = Random.Range(0f, 360f);
            p.Emit(e, 1);
        }

        static int Scale(int n) { return Level == 2 ? n : Level == 1 ? n / 3 : 0; }

        public static void Spark(Vector3 p, int n, float speed, float size, float life, System.Func<int, Color> c)
        {
            if (Level == 0) return;
            Ready();
            n = Scale(n);
            for (int i = 0; i < n; i++)
                Emit(sparkP, p, (Random.onUnitSphere + Vector3.up * .35f) * speed * Random.Range(.35f, 1f), c(i), size * Random.Range(.6f, 1.3f),
                    life * Random.Range(.5f, 1f));
        }

        public static void Jet(Vector3 p, Vector3 v, int n, float size, float life, Color c)
        {
            if (Level == 0) return;
            Ready();
            for (int i = 0; i < n; i++)
                Emit(sparkP, p, v + Random.insideUnitSphere * v.magnitude * .3f, c, size, life * Random.Range(.5f, 1f));
        }

        public static void Glow(Vector3 p, Vector3 v, float size, float life, Color c)
        {
            if (Level == 0) return;
            Ready();
            Emit(glow, p, v, c, size, life);
        }

        public static void Fire(Vector3 p, float r, int n, Color tint)
        {
            if (Level == 0) return;
            Ready();
            n = Scale(n);
            for (int i = 0; i < n; i++)
                Emit(fire, p + Random.insideUnitSphere * r * .3f, Random.onUnitSphere * r * Random.Range(.8f, 2.6f) + Vector3.up * 2, tint,
                    r * Random.Range(.35f, .8f), Random.Range(.25f, .65f));
            for (int i = 0; i < n / 3; i++)
            {
                float g = Random.Range(.18f, .4f);
                Emit(smoke, p + Random.insideUnitSphere * r * .5f, Random.onUnitSphere * r * .7f + Vector3.up * 3, new Color(g, g, g * 1.15f, .4f),
                    r * Random.Range(.5f, .9f), Random.Range(.8f, 1.9f));
            }
        }

        public static void Ring(Vector3 p, float size, float life, Color c, Quaternion q)
        {
            if (Level == 0) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.position = p;
            g.transform.rotation = q;
            var m = Add(RingTexture, c);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            rings.Add(new Shock { t = g.transform, m = m, c = c, life = life, max = life, size = size });
        }

        public static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        internal static void TickRings(float dt)
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var s = rings[i];
                s.life -= dt;
                if (s.life <= 0 || !s.t)
                {
                    if (s.t) Object.Destroy(s.t.gameObject);
                    Object.Destroy(s.m);
                    rings.RemoveAt(i);
                    continue;
                }
                float k = s.life / s.max;
                var c = s.c;
                c.a *= k;
                s.m.SetColor("_TintColor", c);
                s.t.localScale = Vector3.one * s.size * (1 - k * k);
            }
        }

        /// <summary>Shake the camera, less the further away it is.</summary>
        public static void Shake(Vector3 p, float power)
        {
            var c = Camera.main;
            foreach (var x in Camera.allCameras) c = x;
            if (!c) return;
            float d = (c.transform.position - p).magnitude;
            ShakeAmount = Mathf.Min(1.3f, Mathf.Max(ShakeAmount, power * Mathf.Clamp01(1 - d / 70)));
        }

        public static TrailRenderer Trail(Transform p, Vector3 pos, float width, float time, Color a, Color b)
        {
            var g = new GameObject("trail");
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            var t = g.AddComponent<TrailRenderer>();
            t.time = time;
            t.startWidth = width;
            t.endWidth = 0;
            t.minVertexDistance = .25f;
            t.sharedMaterial = Add(Texture2D.whiteTexture, new Color(.5f, .5f, .5f, .5f));
            t.startColor = a;
            b.a = 0;
            t.endColor = b;
            t.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        // ---- lights and camera ----
        /// <summary>0 = off, 1 = fewer, 2 = all.</summary>
        public static int Level { get { return Display.Effects; } }

        public static float ShakeAmount;

        class Flicker
        {
            public Light l;
            public float t, max, i;
        }

        static readonly List<Flicker> flickers = new List<Flicker>();

        internal static Texture2D Tex(int w, int h, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.ARGB32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var p = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) p[y * w + x] = f((x + .5f) / w * 2 - 1, (y + .5f) / h * 2 - 1);
            t.SetPixels(p);
            t.Apply();
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return t;
        }

        static Color White(float a) { return new Color(1, 1, 1, Mathf.Clamp01(a)); }
        static Texture2D soft, ringT, beamT;

        public static Texture2D SoftDot
        {
            get
            {
                if (!soft)
                    soft = Tex(64, 64, (x, y) =>
                    {
                        float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
                        return White(d * d * (3 - 2 * d));
                    });
                return soft;
            }
        }

        static Texture2D RingTexture
        {
            get
            {
                if (!ringT)
                    ringT = Tex(128, 128, (x, y) =>
                    {
                        float d = Mathf.Sqrt(x * x + y * y);
                        return White(Mathf.Exp(-Mathf.Pow((d - .8f) / .09f, 2)));
                    });
                return ringT;
            }
        }

        static Texture2D BeamTexture
        {
            get
            {
                if (!beamT)
                    beamT = Tex(32, 64, (x, y) => White((1 - x * x) * (1 - x * x) * Mathf.Pow(Mathf.Clamp01(.5f - y * .5f), 1.4f)));
                return beamT;
            }
        }

        static Material Add(Texture t, Color c)
        {
            var m = Shapes.Glow(c);
            m.mainTexture = t;
            return m;
        }

        public static Light Lamp(Transform p, Vector3 pos, Color c, float range, float strength)
        {
            var g = new GameObject("SantaKitLight");
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = strength;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>A soft glow that always faces the camera.</summary>
        public static void Halo(Transform p, Vector3 pos, float size, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(g.GetComponent<Collider>());
            g.name = "halo";
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            g.transform.localScale = Vector3.one * size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Add(SoftDot, c);
            r.shadowCastingMode = ShadowCastingMode.Off;
            g.AddComponent<Billboard>();
        }

        /// <summary>A glowing bar along z.</summary>
        public static GameObject Neon(Transform p, Vector3 pos, Vector3 size, Color c, float yaw = 0)
        {
            var g = Shapes.Make(PrimitiveType.Cube, p, pos, size, Color.white, new Vector3(0, yaw, 0));
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Shapes.Bright(c);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        /// <summary>A column of light standing on a spot.</summary>
        public static Transform Beacon(Transform p, float width, float height, Color c)
        {
            var t = Shapes.Group(p, "Beacon");
            for (int i = 0; i < 2; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(t, false);
                g.transform.localPosition = Vector3.up * height / 2;
                g.transform.localEulerAngles = new Vector3(0, i * 90, 0);
                g.transform.localScale = new Vector3(width, height, 1);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = Add(BeamTexture, Palette.Alpha(c, .24f));
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            t.gameObject.AddComponent<Spin>().Rate = new Vector3(0, 40, 0);
            return t;
        }

        /// <summary>A short burst of light.</summary>
        public static void Pulse(Vector3 p, Color c, float range, float i, float life)
        {
            if (Level == 0) return;
            Flicker f = null;
            flickers.RemoveAll(x => !x.l);
            foreach (var x in flickers)
                if (x.t <= 0)
                {
                    f = x;
                    break;
                }
            if (f == null)
            {
                if (flickers.Count >= 12) return;
                f = new Flicker { l = Lamp(null, p, c, range, i) };
                flickers.Add(f);
            }
            f.l.enabled = true;
            f.l.transform.position = p;
            f.l.color = c;
            f.l.range = range;
            f.t = f.max = life;
            f.i = i *= .42f;
            f.l.intensity = i;
        }

        internal static void TickLights(float dt)
        {
            ShakeAmount = Mathf.MoveTowards(ShakeAmount, 0, dt * 2.6f);
            foreach (var f in flickers)
                if (f.t > 0 && f.l)
                {
                    f.t -= dt;
                    f.l.intensity = f.i * Mathf.Clamp01(f.t / f.max);
                    if (f.t <= 0) f.l.enabled = false;
                }
        }
    }

    static class Wav
    {
        public static AudioClip Load(string path)
        {
            var b = System.IO.File.ReadAllBytes(path);
            string n = System.IO.Path.GetFileName(path);
            if (b.Length < 44 || b[0] != 'R' || b[8] != 'W')
                throw new System.FormatException(n + " is not a .wav file");
            int at = 12, channels = 0, rate = 0, bits = 0;
            while (at + 8 <= b.Length)
            {
                int size = System.BitConverter.ToInt32(b, at + 4);
                if (size < 0 || at + 8 + size > b.Length) size = b.Length - at - 8;
                if (b[at] == 'f' && b[at + 1] == 'm')
                {
                    if (System.BitConverter.ToInt16(b, at + 8) != 1) break;
                    channels = System.BitConverter.ToInt16(b, at + 10);
                    rate = System.BitConverter.ToInt32(b, at + 12);
                    bits = System.BitConverter.ToInt16(b, at + 22);
                }
                else if (b[at] == 'd' && b[at + 1] == 'a' && channels > 0 && bits == 16)
                {
                    var d = new float[size / 2];
                    for (int i = 0; i < d.Length; i++) d[i] = System.BitConverter.ToInt16(b, at + 8 + i * 2) / 32768f;
                    var a = AudioClip.Create(n, d.Length / channels, channels, rate, false);
                    a.SetData(d, 0);
                    return a;
                }
                at += 8 + size + (size & 1);
            }
            throw new System.FormatException(n + " should be a 16-bit PCM .wav");
        }
    }
}
