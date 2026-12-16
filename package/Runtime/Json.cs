using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Devkit
{
    /// <summary>Small JSON writer/reader for debug output: dictionaries, lists, primitives and plain objects (public fields/properties).</summary>
    public static class Json
    {
        public static string Write(object o, int maxDepth = 6)
        {
            var sb = new StringBuilder();
            WriteValue(sb, o, maxDepth);
            return sb.ToString();
        }

        static void WriteValue(StringBuilder sb, object o, int depth)
        {
            switch (o)
            {
                case null: sb.Append("null"); return;
                case string s: WriteString(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case float f: WriteNum(sb, f); return;
                case double d: WriteNum(sb, d); return;
                case int or long or short or byte or uint or ulong or ushort or sbyte:
                    sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return;
                case decimal m: sb.Append(m.ToString(CultureInfo.InvariantCulture)); return;
                case Enum e: WriteString(sb, e.ToString()); return;
                case UnityEngine.Vector2 v2: sb.Append('['); WriteNum(sb, v2.x); sb.Append(','); WriteNum(sb, v2.y); sb.Append(']'); return;
                case UnityEngine.Vector3 v3: sb.Append('['); WriteNum(sb, v3.x); sb.Append(','); WriteNum(sb, v3.y); sb.Append(','); WriteNum(sb, v3.z); sb.Append(']'); return;
                case UnityEngine.Color c: WriteString(sb, "#" + UnityEngine.ColorUtility.ToHtmlStringRGBA(c)); return;
            }
            if (depth <= 0) { WriteString(sb, o.ToString()); return; }
            if (o is IDictionary dict)
            {
                sb.Append('{'); bool first = true;
                foreach (DictionaryEntry kv in dict)
                {
                    if (!first) sb.Append(','); first = false;
                    WriteString(sb, Convert.ToString(kv.Key, CultureInfo.InvariantCulture)); sb.Append(':'); WriteValue(sb, kv.Value, depth - 1);
                }
                sb.Append('}'); return;
            }
            if (o is IEnumerable en)
            {
                sb.Append('['); bool first = true;
                foreach (var x in en) { if (!first) sb.Append(','); first = false; WriteValue(sb, x, depth - 1); }
                sb.Append(']'); return;
            }
            var t = o.GetType();
            if (t.IsPrimitive) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
            sb.Append('{'); bool f1 = true;
            foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!f1) sb.Append(','); f1 = false;
                WriteString(sb, fi.Name); sb.Append(':'); WriteValue(sb, fi.GetValue(o), depth - 1);
            }
            foreach (var pi in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!pi.CanRead || pi.GetIndexParameters().Length > 0) continue;
                object v; try { v = pi.GetValue(o); } catch { continue; }
                if (!f1) sb.Append(','); f1 = false;
                WriteString(sb, pi.Name); sb.Append(':'); WriteValue(sb, v, depth - 1);
            }
            sb.Append('}');
        }

        static void WriteNum(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4")); else sb.Append(ch);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------- reader: returns Dictionary<string,object> / List<object> / double / string / bool / null ----------
        public static object Parse(string s)
        {
            int i = 0; var v = ParseValue(s, ref i); return v;
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object ParseValue(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                i++; var d = new Dictionary<string, object>();
                Ws(s, ref i); if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); var k = ParseString(s, ref i); Ws(s, ref i); i++; // ':'
                    d[k] = ParseValue(s, ref i); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return d;
                }
            }
            if (c == '[')
            {
                i++; var l = new List<object>();
                Ws(s, ref i); if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(ParseValue(s, ref i)); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return l;
                }
            }
            if (c == '"') return ParseString(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c == '\\')
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            i++;
            return sb.ToString();
        }
    }
}
