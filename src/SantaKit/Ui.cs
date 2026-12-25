using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// Simple drawing for mods and menus, in one consistent style. Call from OnGui. Text sizes are in Ui.U, so everything fits every screen size.
    /// </summary>
    public static class Ui
    {
        /// <summary>One unit: 1/45 of the screen's height, times the player's menu size.</summary>
        public static float U { get { return Screen.height / 45f * Mathf.Min(1, Screen.width / (Screen.height * 1.45f)); } }

        public static readonly Color Accent = new Color(.84f, .1f, .16f), Dark = new Color(.045f, .06f, .115f, .96f),
            Card = new Color(1, 1, 1, .055f), CardHot = new Color(1, 1, 1, .1f), Dim = new Color(1, 1, 1, .6f), Faint = new Color(1, 1, 1, .35f),
            Good = new Color(.2f, .72f, .42f), Gold = new Color(1f, .78f, .3f), Glass = new Color(.025f, .04f, .085f, .78f), Cream = new Color(1f, .95f, .87f);

        static Font font, titleFont;
        static GUIStyle text, title;
        static Texture2D stripes, band, shade;
        static readonly GUIStyle[] round = new GUIStyle[4];
        static readonly int[] radii = { 3, 6, 12, 20 };
        static Texture2D disc;
        static Rect clip;
        static bool clipped;

        static Texture2D Rounded(int r)
        {
            int n = r * 2 + 2;
            var t = new Texture2D(n, n, TextureFormat.ARGB32, false) { hideFlags = HideFlags.DontUnloadUnusedAsset,
                wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + .5f - n / 2f) - 1), dy = Mathf.Max(0, Mathf.Abs(y + .5f - n / 2f) - 1);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + .5f)));
                }
            t.Apply();
            return t;
        }

        static void Ready()
        {
            if (text != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial" }, 16);
            text = new GUIStyle { font = font, richText = false, clipping = TextClipping.Overflow };
            titleFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI Black", "Segoe UI", "Arial" }, 32);
            title = new GUIStyle { font = titleFont, fontStyle = FontStyle.Bold, richText = false, clipping = TextClipping.Overflow };
            // One candy cane stripe, which repeats.
            stripes = Fx.Tex(32, 32, (x, y) => Color.Lerp(new Color(.86f, .1f, .16f), new Color(1f, .97f, .93f),
                Mathf.Clamp01((Mathf.Abs(Mathf.Repeat((x + y) / 2, 1) - .5f) - .25f) * 18 + .5f)));
            stripes.wrapMode = TextureWrapMode.Repeat;
            band = Fx.Tex(64, 1, (x, y) => new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - Mathf.Abs(x)) * 1.6f))));
            shade = Fx.Tex(1, 64, (x, y) => new Color(1, 1, 1, (y + 1) / 2));
            for (int i = 0; i < radii.Length; i++)
            {
                var s = new GUIStyle();
                s.normal.background = Rounded(radii[i]);
                int b = radii[i];
                s.border = new RectOffset(b, b, b, b);
                round[i] = s;
            }
            disc = Rounded(64);
        }

        /// <summary>A filled rectangle. corner: 0 square, 1 to 4 rounder and rounder.</summary>
        public static void Fill(Rect r, Color c, int corner = 0)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0 || r.height <= 0) return;
            Ready();
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * old.a);
            if (corner > 0)
                while (corner > 1 && radii[corner - 1] * 2 > Mathf.Min(r.width, r.height)) corner--;
            if (corner <= 0 || radii[0] * 2 > Mathf.Min(r.width, r.height)) GUI.DrawTexture(r, Texture2D.whiteTexture);
            else round[corner - 1].Draw(r, false, false, false, false);
            GUI.color = old;
        }

        public static void Disc(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            Ready();
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, disc);
            GUI.color = old;
        }

        /// <summary>A see-through dark plate, good behind text during a match.</summary>
        public static void Plate(Rect r, Color edge)
        {
            Fill(r, Glass, 2);
            Fill(new Rect(r.x + U * .35f, r.yMax - U * .14f, r.width - U * .7f, U * .14f), edge);
        }

        public static void Text(Rect r, string s, float size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false, bool shadow = true)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            Ready();
            text.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * U));
            text.alignment = a;
            text.wordWrap = wrap;
            if (shadow)
            {
                text.normal.textColor = new Color(0, 0, 0, .55f * c.a);
                text.Draw(new Rect(r.x + 1, r.y + 1.5f, r.width, r.height), s, false, false, false, false);
            }
            text.normal.textColor = c;
            text.Draw(r, s, false, false, false, false);
        }

        /// <summary>Heavy letters for titles, numbers and names.</summary>
        public static void Big(Rect r, string s, float size, Color c, TextAnchor a = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            Ready();
            title.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * U));
            title.alignment = a;
            float d = Mathf.Max(1.5f, size * U * .06f);
            title.normal.textColor = new Color(0, 0, 0, .5f * c.a);
            title.Draw(new Rect(r.x, r.y + d, r.width, r.height), s, false, false, false, false);
            title.normal.textColor = c;
            title.Draw(r, s, false, false, false, false);
        }

        public static float BigWidth(string s, float size)
        {
            Ready();
            title.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * U));
            return title.CalcSize(new GUIContent(s)).x;
        }

        /// <summary>The text, cut short with dots when it is too wide.</summary>
        public static string Fit(string s, float size, float width)
        {
            if (TextWidth(s, size) <= width) return s;
            while (s.Length > 1 && TextWidth(s + "...", size) > width) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "...";
        }

        /// <summary>Candy cane stripes. style 1 is dimmer, for the side of a panel.</summary>
        public static void Stripes(Rect r, int style = 0)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0) return;
            Ready();
            var o = GUI.color;
            if (style == 1) GUI.color = new Color(1, 1, 1, .9f * o.a);
            float t = U * 1.6f;
            GUI.DrawTextureWithTexCoords(r, stripes, new Rect(0, 0, r.width / t, r.height / t));
            GUI.color = o;
        }

        /// <summary>A strip that fades out to the left and right.</summary>
        public static void Band(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            Ready();
            var o = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * o.a);
            GUI.DrawTexture(r, band);
            GUI.color = o;
        }

        /// <summary>Fades from nothing to a colour, towards the top or the bottom.</summary>
        public static void Shade(Rect r, Color c, bool up)
        {
            if (Event.current.type != EventType.Repaint) return;
            Ready();
            var o = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * o.a);
            GUI.DrawTextureWithTexCoords(r, shade, new Rect(0, up ? 0 : 1, 1, up ? 1 : -1));
            GUI.color = o;
        }

        public static float TextHeight(string s, float size, float width)
        {
            Ready();
            text.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * U));
            text.wordWrap = true;
            return text.CalcHeight(new GUIContent(s), width);
        }

        public static float TextWidth(string s, float size)
        {
            Ready();
            text.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * U));
            text.wordWrap = false;
            return text.CalcSize(new GUIContent(s)).x;
        }

        // ---- things to click ----
        public static bool Hover(Rect r)
        {
            return GUI.enabled && r.Contains(Event.current.mousePosition) && (!clipped || clip.Contains(Event.current.mousePosition));
        }

        public static bool Click(Rect r)
        {
            if (Dev.Active && GUI.enabled && Dev.Clicked(r)) return true;
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !Hover(r)) return false;
            Event.current.Use();
            GUIUtility.keyboardControl = 0;
            Sound();
            return true;
        }

        static void Sound()
        {
            if (Camera.main || Camera.allCamerasCount > 0)
            {
                var c = Camera.main ? Camera.main : Camera.allCameras[0];
                Fx.Play("tick", c.transform.position, .25f);
            }
        }

        public static bool Button(Rect r, string s, Color c, float size = 1)
        {
            bool h = Hover(r);
            Fill(r, h ? Color.Lerp(c, Palette.Alpha(Color.white, Mathf.Max(c.a, .25f)), .18f) : c, 2);
            Text(r, s, size, GUI.enabled ? Color.white : Faint, TextAnchor.MiddleCenter);
            return Click(r);
        }

        public static bool Button(Rect r, string s, float size = 1) { return Button(r, s, new Color(1, 1, 1, .12f), size); }

        public static bool Switch(Rect r, bool on)
        {
            float h = U * 1.35f, w = h * 1.85f;
            var b = new Rect(r.xMax - w, r.y + (r.height - h) / 2, w, h);
            Fill(b, on ? Good : new Color(1, 1, 1, .2f), 3);
            Disc(new Rect(on ? b.xMax - h * .88f : b.x + h * .12f, b.y + h * .12f, h * .76f, h * .76f), Color.white);
            return Click(b) ? !on : on;
        }

        static int dragging;

        public static float Slider(Rect r, float v, float min, float max)
        {
            int id = GUIUtility.GetControlID(77123, FocusType.Passive);
            var e = Event.current;
            float k = Mathf.InverseLerp(min, max, v), h = U * .4f, d = U * 1.1f;
            if (e.type == EventType.MouseDown && e.button == 0 && Hover(new Rect(r.x - d, r.y, r.width + 2 * d, r.height)))
            {
                GUIUtility.hotControl = dragging = id;
                e.Use();
                v = Mathf.Lerp(min, max, (e.mousePosition.x - r.x) / r.width);
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id && dragging == id)
            {
                v = Mathf.Lerp(min, max, (e.mousePosition.x - r.x) / r.width);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                dragging = 0;
            }
            var t = new Rect(r.x, r.y + (r.height - h) / 2, r.width, h);
            Fill(t, new Color(1, 1, 1, .15f), 1);
            Fill(new Rect(t.x, t.y, t.width * k, h), Accent, 1);
            Disc(new Rect(r.x + r.width * k - d / 2, r.y + (r.height - d) / 2, d, d), Color.white);
            return v;
        }

        /// <summary>Left arrow, value, right arrow. Returns -1, 0 or 1.</summary>
        public static int Stepper(Rect r, string value)
        {
            float b = r.height;
            Fill(r, new Color(1, 1, 1, .07f), 2);
            int d = 0;
            if (Button(new Rect(r.x, r.y, b, b), "‹", 1.4f)) d = -1;
            Text(new Rect(r.x + b, r.y, r.width - 2 * b, b), value, .95f, Color.white, TextAnchor.MiddleCenter);
            if (Button(new Rect(r.xMax - b, r.y, b, b), "›", 1.4f)) d = 1;
            return d;
        }

        static GUIStyle field;

        public static string Field(Rect r, string s, int max, string empty)
        {
            Ready();
            if (field == null)
            {
                field = new GUIStyle(text);
                field.clipping = TextClipping.Clip;
                field.normal.textColor = Color.white;
                field.alignment = TextAnchor.MiddleLeft;
            }
            Fill(r, new Color(0, 0, 0, .35f), 2);
            field.fontSize = Mathf.RoundToInt(U);
            field.padding = new RectOffset((int)(U * .7f), (int)(U * .4f), 0, 0);
            GUI.skin.settings.cursorColor = Color.white;
            if (string.IsNullOrEmpty(s)) Text(new Rect(r.x + U * .7f, r.y, r.width, r.height), empty, 1, Faint);
            return GUI.TextField(r, s ?? "", max, field);
        }

        /// <summary>Everything between BeginScroll and EndScroll is drawn relative to 0, 0 and moves with the mouse wheel.</summary>
        public static float BeginScroll(Rect r, float height, ref float pos)
        {
            float max = Mathf.Max(0, height - r.height);
            if (Event.current.type == EventType.ScrollWheel && r.Contains(Event.current.mousePosition))
            {
                pos += Event.current.delta.y * U * 1.3f;
                Event.current.Use();
            }
            pos = Mathf.Clamp(pos, 0, max);
            if (max > 0)
            {
                float k = r.height / height;
                Fill(new Rect(r.xMax - U * .3f, r.y + r.height * (pos / height), U * .3f, r.height * k), new Color(1, 1, 1, .25f), 1);
            }
            GUI.BeginGroup(r);
            clip = new Rect(0, 0, r.width, r.height);
            clipped = true;
            GUI.BeginGroup(new Rect(0, -pos, r.width, Mathf.Max(height, r.height) + pos));
            clip.y = pos;
            return r.width - (max > 0 ? U * .8f : 0);
        }

        public static void EndScroll()
        {
            GUI.EndGroup();
            GUI.EndGroup();
            clipped = false;
        }

        static Setting listening;

        /// <summary>One line of a settings page. Returns the height it used.</summary>
        public static float Row(Rect r, Setting s)
        {
            bool help = !string.IsNullOrEmpty(s.Help);
            float h = U * (help ? 3.3f : 2.5f);
            r.height = h;
            Fill(r, Hover(r) ? CardHot : Card, 2);
            float x = r.x + U * .9f, w = r.width - U * 1.8f, cw = Mathf.Min(U * 15, w * .46f);
            Text(new Rect(x, r.y + (help ? U * .3f : 0), w - cw, help ? U * 1.6f : h), s.Label, .98f, Color.white);
            if (help) Text(new Rect(x, r.y + U * 1.75f, w - cw - U * .5f, U * 1.2f), s.Help, .72f, Dim);
            var c = new Rect(x + w - cw, r.y + (h - U * 1.8f) / 2, cw, U * 1.8f);
            Control(c, s);
            return h + U * .35f;
        }

        /// <summary>Just the switch, slider, arrows or key of a setting.</summary>
        public static void Control(Rect c, Setting s)
        {
            if (s.Type == Setting.Kind.Toggle)
            {
                bool n = Switch(c, s.On);
                if (n != s.On) s.On = n;
            }
            else if (s.Type == Setting.Kind.Choice)
            {
                int d = Stepper(c, s.Shown);
                if (d != 0) s.Index = (s.Index + d + s.Choices.Length) % s.Choices.Length;
            }
            else if (s.Type == Setting.Kind.Slider)
            {
                Text(new Rect(c.xMax - U * 2.6f, c.y, U * 2.6f, c.height), s.Shown, .9f, Color.white, TextAnchor.MiddleRight);
                s.Value = Slider(new Rect(c.x, c.y, c.width - U * 3.4f, c.height), s.Value, s.Min, s.Max);
            }
            else
            {
                if (Button(c, listening == s ? "Press a key..." : s.Shown, listening == s ? Accent : new Color(1, 1, 1, .12f), .95f))
                    listening = listening == s ? null : s;
                if (listening == s && Event.current.type == EventType.KeyDown && Event.current.keyCode != KeyCode.None)
                {
                    if (Event.current.keyCode != KeyCode.Escape) s.Value = (int)Event.current.keyCode;
                    listening = null;
                    Event.current.Use();
                }
            }
        }

        public static bool Listening { get { return listening != null; } }
        internal static void StopListening() { listening = null; }
    }
}
