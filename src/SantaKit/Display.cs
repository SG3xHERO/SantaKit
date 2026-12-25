using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Graphics settings. They replace the window Unity shows before the game starts.</summary>
    public static class Display
    {
        public static Setting Monitor, Mode, Resolution, VSync, FpsCap, Preset, AntiAliasing, Shadows, ShadowDistance, Textures, Bloom, EffectsLevel,
            FieldOfView, Shake;

        public static readonly List<Setting> Page = new List<Setting>();
        static readonly List<Vector2> sizes = new List<Vector2>();
        static readonly int[] caps = { 0, 30, 60, 75, 90, 120, 144, 165, 240 };
        static float applyWindowAt = -1;
        static bool presetting;
        public static int Effects { get { return EffectsLevel == null ? 2 : EffectsLevel.Index; } }

        internal static void Init()
        {
            var s = Kit.Settings;
            var names = new List<string>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2(r.width, r.height);
                if (r.height >= 600 && !sizes.Contains(v)) sizes.Add(v);
            }
            if (sizes.Count == 0) sizes.Add(new Vector2(Screen.width, Screen.height));
            int pick = sizes.Count - 1;
            foreach (var v in sizes) names.Add(v.x + " x " + v.y);
            int saved = names.IndexOf(s["resolution"]);
            if (saved >= 0) pick = saved;
            Mode = s.Choice("screen", "Window", 0, new[] { "Borderless", "Full screen", "Window" }, "Borderless always uses your desktop's size");
            Resolution = new Setting(pick) { Key = "", Label = "Resolution", Type = Setting.Kind.Choice, Choices = names.ToArray(), owner = s };
            VSync = s.Toggle("vsync", "VSync", true, "Stops tearing");
            FpsCap = s.Choice("fps", "Frame rate limit", 0, new[] { "None", "30", "60", "75", "90", "120", "144", "165", "240" },
                "Only used while VSync is off");
            Preset = s.Choice("preset", "Quality", 2, new[] { "Low", "Medium", "High", "Ultra", "Custom" });
            AntiAliasing = s.Choice("aa", "Anti-aliasing", 2, new[] { "Off", "2x", "4x", "8x" });
            Shadows = s.Choice("shadows", "Shadows", 2, new[] { "Off", "Hard", "Soft" });
            ShadowDistance = s.Slider("shadowdistance", "Shadow distance", 90, 20, 150, 10);
            Textures = s.Choice("textures", "Textures", 2, new[] { "Quarter", "Half", "Full" });
            EffectsLevel = s.Choice("effects", "Particles", 2, new[] { "Off", "Fewer", "All" }, "Smoke, sparks and trails from mods");
            Bloom = s.Toggle("bloom", "Bloom", false, "Lights glow. Needs a faster graphics card");
            FieldOfView = s.Slider("fov", "Field of view", 60, 50, 100, 1);
            Shake = s.Toggle("shake", "Camera shake", true);
            int screens = Mathf.Max(1, UnityEngine.Display.displays.Length);
            var monitors = new string[screens];
            for (int n = 0; n < screens; n++) monitors[n] = (n + 1).ToString();
            // Unity itself reads this one when the game starts.
            Monitor = new Setting(Mathf.Clamp(PlayerPrefs.GetInt("UnitySelectMonitor", 0), 0, screens - 1)) { Key = "", Label = "Monitor",
                Help = "Used the next time the game starts", Type = Setting.Kind.Choice, Choices = monitors, owner = s };
            Monitor.Changed = () =>
            {
                if (Dev.Active) return;
                PlayerPrefs.SetInt("UnitySelectMonitor", Monitor.Index);
                PlayerPrefs.Save();
            };
            if (screens > 1) Page.Add(Monitor);
            Page.AddRange(new[] { Mode, Resolution, VSync, FpsCap, Preset, AntiAliasing, Shadows, ShadowDistance, Textures, EffectsLevel, Bloom,
                FieldOfView, Shake });
            Mode.Changed = () => applyWindowAt = Time.realtimeSinceStartup + .7f;
            Resolution.Changed = () => { s["resolution"] = Resolution.Shown; Mode.Changed(); };
            VSync.Changed = FpsCap.Changed = Bloom.Changed = FieldOfView.Changed = Shake.Changed = Apply;
            foreach (var x in new[] { AntiAliasing, Shadows, ShadowDistance, Textures, EffectsLevel })
                x.Changed = () => { if (presetting) return; Preset.Index = 4; Apply(); };
            Preset.Changed = () =>
            {
                int p = Preset.Index;
                if (p < 4)
                {
                    presetting = true;
                    AntiAliasing.Index = p;
                    Shadows.Index = Mathf.Min(p, 2);
                    ShadowDistance.Value = new[] { 20, 50, 90, 130 } [p];
                    Textures.Index = Mathf.Min(p + 1, 2);
                    EffectsLevel.Index = Mathf.Min(p, 2);
                    if (p == 0) Bloom.On = false;
                    if (p == 3) Bloom.On = true;
                    presetting = false;
                }
                Apply();
            };
        }

        public static void Apply()
        {
            QualitySettings.vSyncCount = VSync.On ? 1 : 0;
            Application.targetFrameRate = VSync.On || FpsCap.Index == 0 ? -1 : caps[FpsCap.Index];
            QualitySettings.antiAliasing = new[] { 0, 2, 4, 8 } [AntiAliasing.Index];
            QualitySettings.shadows = (ShadowQuality)Shadows.Index;
            QualitySettings.shadowDistance = ShadowDistance.Value;
            QualitySettings.shadowResolution = Preset.Index == 0 ? ShadowResolution.Medium : Preset.Index == 3 ? ShadowResolution.VeryHigh
                : ShadowResolution.High;
            QualitySettings.shadowCascades = ShadowDistance.Value > 60 ? 4 : 2;
            QualitySettings.masterTextureLimit = 2 - Textures.Index;
            QualitySettings.pixelLightCount = Mathf.Max(2, Mathf.Min(Preset.Index, 3) * 3);
            QualitySettings.anisotropicFiltering = Textures.Index == 2 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            ApplyLights();
            foreach (var c in Camera.allCameras)
            {
                if (c.GetComponentInParent<SantaCharacterController>()) c.fieldOfView = FieldOfView.Value;
            }
        }

        internal static void ApplyLights()
        {
            if (Shadows == null) return;
            foreach (var l in Sky.Suns()) l.shadows = (LightShadows)Shadows.Index;
        }

        internal static void ApplyCamera(Camera c) { c.fieldOfView = FieldOfView.Value; }

        internal static void Tick()
        {
            if (applyWindowAt > 0 && Time.realtimeSinceStartup > applyWindowAt)
            {
                applyWindowAt = -1;
                ApplyWindow();
            }
            if (!Session.InLevel) return;
            foreach (var c in Camera.allCameras)
                if (!c.targetTexture && !c.GetComponent<ScreenFx>() && (Bloom.On || Fx.ShakeAmount > 0))
                {
                    c.allowHDR = false;
                    c.gameObject.AddComponent<ScreenFx>();
                }
        }

        static bool busy;

        internal static void ApplyWindow()
        {
            if (!busy) Kit.Me.StartCoroutine(SetWindow());
            else applyWindowAt = Time.realtimeSinceStartup + .3f;
        }

        // ---- the window itself ----
        [StructLayout(LayoutKind.Sequential)]
        struct Box
        {
            public int l, t, r, b;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo
        {
            public int size;
            public Box all, work;
            public int flags;
        }

        delegate bool Each(IntPtr h, IntPtr p);

        [DllImport("user32.dll")]
        static extern bool EnumThreadWindows(uint thread, Each f, IntPtr p);

        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr h, StringBuilder s, int n);

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr h, int i);

        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr h, int i, int v);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr h, int f);

        [DllImport("user32.dll")]
        static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);

        const int Style = -16, Frame = 0x00CF0000, Popup = unchecked((int)0x80000000);
        const uint FrameChanged = 0x0064, NoActivate = 0x0010;
        static uint Changed { get { return Dev.Active ? FrameChanged | NoActivate : FrameChanged; } }

        static IntPtr Window()
        {
            var found = IntPtr.Zero;
            EnumThreadWindows(GetCurrentThreadId(), (h, p) =>
            {
                var s = new StringBuilder(64);
                GetClassName(h, s, 64);
                if (s.ToString() != "UnityWndClass") return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        static IEnumerator SetWindow()
        {
            busy = true;
            var h = Window();
            int mode = Mode.Index;
            var size = sizes[Resolution.Index];
            if (h == IntPtr.Zero)
            {
                busy = false;
                yield break;
            }
            var m = new MonitorInfo { size = Marshal.SizeOf(typeof(MonitorInfo)) };
            GetMonitorInfo(MonitorFromWindow(h, 2), ref m);
            int mw = m.all.r - m.all.l, mh = m.all.b - m.all.t;
            if (mode == 1)
            {
                SetWindowLong(h, Style, (GetWindowLong(h, Style) & ~Popup) | 0x00CA0000);
                Screen.SetResolution((int)size.x, (int)size.y, true);
            }
            else
            {
                int w = mode == 0 ? mw : Mathf.Min((int)size.x, mw), ht = mode == 0 ? mh : Mathf.Min((int)size.y, mh);
                if (mode == 2 && w == mw && ht == mh)
                {
                    w = mw * 3 / 4;
                    ht = mh * 3 / 4;
                }
                Screen.SetResolution(w, ht, false);
                for (int i = 0; i < 20 && Screen.fullScreen; i++) yield return null;
                yield return null;
                yield return null;
                for (int k = 0; k < 3; k++)
                {
                    if (mode == 0)
                    {
                        SetWindowLong(h, Style, (GetWindowLong(h, Style) & ~Frame) | Popup);
                        SetWindowPos(h, IntPtr.Zero, m.all.l, m.all.t, w, ht, Changed);
                    }
                    else
                    {
                        SetWindowLong(h, Style, (GetWindowLong(h, Style) & ~Popup) | 0x00CA0000);
                        SetWindowPos(h, IntPtr.Zero, m.all.l + (mw - w) / 2, m.all.t + Mathf.Max(0, (mh - ht) / 2 - 20), w + 16, ht + 39, Changed);
                    }
                    yield return new WaitForSecondsRealtime(.15f);
                }
            }
            busy = false;
            Kit.Log.LogInfo("Window: " + Mode.Shown + " " + Screen.width + "x" + Screen.height);
        }

        // ---- bloom ----
        static Material add, multiply;

        static readonly RenderTexture[] chain = new RenderTexture[7];

        static void Quad(Texture t, RenderTexture to, Material m, Color c)
        {
            Graphics.SetRenderTarget(to);
            m.mainTexture = t;
            GL.PushMatrix();
            GL.LoadOrtho();
            m.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(c);
            GL.TexCoord2(0, 0);
            GL.Vertex3(0, 0, 0);
            GL.TexCoord2(0, 1);
            GL.Vertex3(0, 1, 0);
            GL.TexCoord2(1, 1);
            GL.Vertex3(1, 1, 0);
            GL.TexCoord2(1, 0);
            GL.Vertex3(1, 0, 0);
            GL.End();
            GL.PopMatrix();
        }

        // Only shaders the game already has. Squaring the picture four times leaves just the brightest parts, which are then blurred and added back.
        internal static void Glow(RenderTexture src, RenderTexture dst)
        {
            if (!add)
            {
                add = Shapes.Glow(new Color(.5f, .5f, .5f, .5f));
                multiply = new Material(Shader.Find("Particles/Multiply (Double)"));
            }
            const RenderTextureFormat F = RenderTextureFormat.RGB111110Float;
            int w = src.width / 2, h = src.height / 2;
            var full = RenderTexture.GetTemporary(src.width, src.height, 0, F);
            Graphics.Blit(src, full);
            var a = RenderTexture.GetTemporary(w, h, 0, F);
            chain[0] = RenderTexture.GetTemporary(w, h, 0, F);
            a.filterMode = chain[0].filterMode = FilterMode.Bilinear;
            Graphics.Blit(full, a);
            for (int i = 0; i < 4; i++)
            {
                Graphics.Blit(a, chain[0]);
                Quad(a, chain[0], multiply, new Color(.25f, .25f, .25f, 1));
                Graphics.Blit(chain[0], a);
            }
            for (int i = 1; i < 7; i++)
            {
                w = Mathf.Max(2, w / 2);
                h = Mathf.Max(2, h / 2);
                chain[i] = RenderTexture.GetTemporary(w, h, 0, F);
                chain[i].filterMode = FilterMode.Bilinear;
                Graphics.Blit(chain[i - 1], chain[i]);
            }
            for (int i = 6; i > 1; i--) Quad(chain[i], chain[i - 1], add, new Color(.58f, .58f, .58f, 1));
            Graphics.Blit(full, dst);
            Quad(chain[1], dst, add, new Color(.34f, .34f, .36f, 1));
            foreach (var c in chain) RenderTexture.ReleaseTemporary(c);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(full);
        }
    }

    class ScreenFx : MonoBehaviour
    {
        Vector3 off;
        bool moved;

        void OnPreCull()
        {
            moved = false;
            if (Fx.ShakeAmount > 0 && Display.Shake.On)
            {
                off = UnityEngine.Random.insideUnitSphere * Fx.ShakeAmount * Fx.ShakeAmount * .8f;
                transform.localPosition += off;
                moved = true;
            }
        }

        void OnPostRender()
        {
            if (moved)
            {
                transform.localPosition -= off;
                moved = false;
            }
        }

        void Update()
        {
            if (!Display.Bloom.On && Fx.ShakeAmount <= 0) Destroy(this);
        }

        void OnRenderImage(RenderTexture s, RenderTexture d)
        {
            if (Display.Bloom.On) Display.Glow(s, d);
            else Graphics.Blit(s, d);
        }
    }
}
