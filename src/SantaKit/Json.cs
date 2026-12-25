using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SantaKit
{
    /// <summary>A JSON object with forgiving getters. Every getter remembers which keys were read, so typos can be reported.</summary>
    public class JsonObject
    {
        readonly Dictionary<string, object> values = new Dictionary<string, object>();
        readonly HashSet<string> read = new HashSet<string>();
        public IEnumerable<string> Keys { get { return values.Keys; } }
        public bool Has(string key) { return values.ContainsKey(key); }

        public object Raw(string key)
        {
            read.Add(key);
            object v;
            return values.TryGetValue(key, out v) ? v : null;
        }

        public void Set(string key, object value) { values[key] = value; }

        public string Text(string key, string fallback)
        {
            var v = Raw(key);
            if (v == null) return fallback;
            if (v is string) return (string)v;
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            throw new FormatException("\"" + key + "\" should be text");
        }

        public float Number(string key, float fallback)
        {
            var v = Raw(key);
            if (v == null) return fallback;
            if (v is double) return (float)(double) v;
            throw new FormatException("\"" + key + "\" should be a number");
        }

        public int Whole(string key, int fallback) { return Mathf.RoundToInt(Number(key, fallback)); }

        public bool Flag(string key, bool fallback)
        {
            var v = Raw(key);
            if (v == null) return fallback;
            if (v is bool) return (bool)v;
            throw new FormatException("\"" + key + "\" should be true or false");
        }

        public JsonObject Object(string key)
        {
            var v = Raw(key);
            if (v == null) return null;
            var o = v as JsonObject;
            if (o == null) throw new FormatException("\"" + key + "\" should be { ... }");
            return o;
        }

        public List<object> List(string key)
        {
            var v = Raw(key);
            if (v == null) return new List<object>();
            var l = v as List<object>;
            if (l == null) throw new FormatException("\"" + key + "\" should be [ ... ]");
            return l;
        }

        public List<JsonObject> Objects(string key)
        {
            var r = new List<JsonObject>();
            foreach (var x in List(key))
            {
                var o = x as JsonObject;
                if (o == null) throw new FormatException("everything in \"" + key + "\" should be { ... }");
                r.Add(o);
            }
            return r;
        }

        public List<string> Texts(string key)
        {
            var r = new List<string>();
            foreach (var x in List(key))
            {
                var s = x as string;
                if (s == null) throw new FormatException("everything in \"" + key + "\" should be text");
                r.Add(s);
            }
            return r;
        }

        /// <summary>[x, y, z], or one number for all three.</summary>
        public Vector3 Vector(string key, Vector3 fallback)
        {
            var v = Raw(key);
            if (v == null) return fallback;
            if (v is double)
            {
                float f = (float)(double) v;
                return new Vector3(f, f, f);
            }
            return ToVector(v, key);
        }

        public static Vector3 ToVector(object v, string key)
        {
            var l = v as List<object>;
            if (l == null || l.Count != 3 || !(l[0] is double) || !(l[1] is double) || !(l[2] is double))
                throw new FormatException("\"" + key + "\" should be [x, y, z]");
            return new Vector3((float)(double) l[0], (float)(double) l[1], (float)(double) l[2]);
        }

        /// <summary>A name such as "red", or "#rrggbb".</summary>
        public Color Color(string key, Color fallback)
        {
            var s = Text(key, null);
            return s == null ? fallback : Palette.Parse(s, key);
        }

        /// <summary>Keys nobody asked for, usually a spelling mistake.</summary>
        public List<string> Unread()
        {
            var l = new List<string>();
            foreach (var k in values.Keys)
                if (!read.Contains(k) && k != "$schema" && k != "comment") l.Add(k);
            return l;
        }
    }

    /// <summary>Small JSON reader and writer. Errors name the line, because people and AI agents edit these files by hand.</summary>
    public static class Json
    {
        public static JsonObject Parse(string text, string file)
        {
            var p = new Reader { s = text.TrimStart('\uFEFF'), file = file };
            var v = p.Value();
            p.Space();
            if (p.i < p.s.Length) p.Fail("unexpected text after the end");
            var o = v as JsonObject;
            if (o == null) p.Fail("the file should be one { ... } object");
            return o;
        }

        class Reader
        {
            public string s, file;
            public int i;

            public void Fail(string why)
            {
                int line = 1;
                for (int k = 0; k < i && k < s.Length; k++)
                    if (s[k] == '\n') line++;
                throw new FormatException(file + " line " + line + ": " + why);
            }

            public void Space()
            {
                while (i < s.Length)
                {
                    if (char.IsWhiteSpace(s[i])) i++;
                    else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/')
                    {
                        while (i < s.Length && s[i] != '\n') i++;
                    }
                    else break;
                }
            }

            bool Take(char c)
            {
                Space();
                if (i < s.Length && s[i] == c)
                {
                    i++;
                    return true;
                }
                return false;
            }

            int depth;

            public object Value()
            {
                Space();
                if (i >= s.Length) Fail("the file ends too early");
                if (++depth > 64) Fail("nested too deeply");
                try
                {
                    char c = s[i];
                    if (c == '{')
                    {
                        i++;
                        var o = new JsonObject();
                        if (Take('}')) return o;
                        do
                        {
                            Space();
                            if (i < s.Length && s[i] == '}') break;
                            if (i >= s.Length || s[i] != '"') Fail("expected a \"name\"");
                            string k = Str();
                            if (!Take(':')) Fail("expected : after \"" + k + "\"");
                            if (o.Has(k)) Fail("\"" + k + "\" is there twice");
                            o.Set(k, Value());
                        }
                        while (Take(','));
                        if (!Take('}')) Fail("expected , or }");
                        return o;
                    }
                    if (c == '[')
                    {
                        i++;
                        var l = new List<object>();
                        if (Take(']')) return l;
                        do
                        {
                            Space();
                            if (i < s.Length && s[i] == ']') break;
                            l.Add(Value());
                        }
                        while (Take(','));
                        if (!Take(']')) Fail("expected , or ]");
                        return l;
                    }
                    if (c == '"') return Str();
                    if (Word("true")) return true;
                    if (Word("false")) return false;
                    if (Word("null")) return null;
                    int a = i;
                    while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                    double d;
                    if (a == i || !double.TryParse(s.Substring(a, i - a), NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsNaN(d)
                        || double.IsInfinity(d))
                    {
                        i = a;
                        Fail("did not understand '" + s[i] + "'");
                        return null;
                    }
                    return d;
                }
                finally { depth--; }
            }

            bool Word(string w)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
                i += w.Length;
                return true;
            }

            string Str()
            {
                var b = new StringBuilder();
                i++;
                while (true)
                {
                    if (i >= s.Length || s[i] == '\n') Fail("a \" is missing");
                    char c = s[i++];
                    if (c == '"') return b.ToString();
                    if (c != '\\')
                    {
                        b.Append(c);
                        continue;
                    }
                    if (i >= s.Length) Fail("a \" is missing");
                    c = s[i++];
                    if (c == 'n') b.Append('\n');
                    else if (c == 't') b.Append('\t');
                    else if (c == 'r') b.Append('\r');
                    else if (c == 'u')
                    {
                        int n = 0;
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n))
                            Fail("bad \\u code");
                        b.Append((char)n);
                        i += 4;
                    }
                    else if ("\"\\/bf".IndexOf(c) >= 0) b.Append(c);
                    else Fail("bad escape \\" + c);
                }
            }
        }

        public static string Write(object v)
        {
            var b = new StringBuilder();
            Write(b, v, 0);
            return b.ToString();
        }

        static void Write(StringBuilder b, object v, int depth)
        {
            string pad = new string(' ', depth * 2 + 2), end = new string(' ', depth * 2);
            if (v == null) b.Append("null");
            else if (v is bool) b.Append((bool)v ? "true" : "false");
            else if (v is JsonObject)
            {
                var o = (JsonObject)v;
                b.Append("{");
                bool first = true;
                foreach (var k in o.Keys)
                {
                    b.Append(first ? "\n" : ",\n").Append(pad);
                    first = false;
                    Write(b, k, 0);
                    b.Append(": ");
                    Write(b, o.Raw(k), depth + 1);
                }
                b.Append(first ? "}" : "\n" + end + "}");
            }
            else if (v is System.Collections.IList)
            {
                var l = (System.Collections.IList)v;
                b.Append("[");
                bool first = true;
                foreach (var x in l)
                {
                    b.Append(first ? "\n" : ",\n").Append(pad);
                    first = false;
                    Write(b, x, depth + 1);
                }
                b.Append(first ? "]" : "\n" + end + "]");
            }
            else if (v is string || v is char || v is Enum)
            {
                b.Append('"');
                foreach (char c in v.ToString())
                {
                    if (c == '"' || c == '\\') b.Append('\\').Append(c);
                    else if (c == '\n') b.Append("\\n");
                    else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                    else b.Append(c);
                }
                b.Append('"');
            }
            else b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
        }
    }
}
