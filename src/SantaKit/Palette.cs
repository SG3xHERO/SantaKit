using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SantaKit
{
    /// <summary>The colours used across the game's mods. JSON files can use these names or "#rrggbb".</summary>
    public static class Palette
    {
        public static readonly Color Red = new Color(.86f, .04f, .08f), White = new Color(.96f, .95f, .95f), Green = new Color(.1f, .5f, .2f),
            Gold = new Color(1f, .78f, .15f), Brown = new Color(.4f, .22f, .1f), Ginger = new Color(.72f, .42f, .17f),
            Black = new Color(.09f, .09f, .1f), Grey = new Color(.45f, .47f, .5f), Skin = new Color(1f, .78f, .66f),
            Ice = new Color(.66f, .86f, .97f), Pink = new Color(1f, .45f, .7f), Blue = new Color(.15f, .4f, .9f), Purple = new Color(.5f, .2f, .8f),
            Orange = new Color(1f, .5f, .1f), Snow = new Color(.84f, .88f, .93f), Cyan = new Color(.1f, .9f, 1f);

        static readonly Dictionary<string, Color> names = new Dictionary<string,
            Color> { { "red", Red }, { "white", White }, { "green", Green }, { "gold", Gold }, { "brown", Brown }, { "ginger", Ginger },
            { "black", Black }, { "grey", Grey }, { "gray", Grey }, { "skin", Skin }, { "ice", Ice }, { "pink", Pink }, { "blue", Blue },
            { "purple", Purple }, { "orange", Orange }, { "snow", Snow }, { "cyan", Cyan } };

        public static Color Parse(string s, string where)
        {
            Color c;
            if (names.TryGetValue(s, out c)) return c;
            int n;
            if (s.Length == 7 && s[0] == '#' && int.TryParse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n))
                return new Color((n >> 16 & 255) / 255f, (n >> 8 & 255) / 255f, (n & 255) / 255f);
            var l = new List<string>(names.Keys);
            throw new FormatException("\"" + where + "\": \"" + s + "\" is not a colour. Use \"#rrggbb\" or: " + string.Join(", ", l.ToArray()));
        }

        public static Color Hue(float h) { return Color.HSVToRGB(Mathf.Repeat(h, 1f), .85f, 1f); }

        public static Color Alpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
