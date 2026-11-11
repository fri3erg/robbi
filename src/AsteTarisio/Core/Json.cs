using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AsteTarisio.Core
{
    /// <summary>
    /// Minimal JSON reader. Objects become Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;,
    /// numbers double, plus string, bool and null.
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            var value = ParseAt(text, 0, out int end);
            end = SkipWhitespace(text, end);
            if (end != text.Length) throw new FormatException("Unexpected text after JSON value at " + end);
            return value;
        }

        public static object ParseAt(string text, int start, out int end)
        {
            int pos = start;
            var value = ReadValue(text, ref pos);
            end = pos;
            return value;
        }

        private static int SkipWhitespace(string s, int pos)
        {
            while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
            return pos;
        }

        private static object ReadValue(string s, ref int pos)
        {
            pos = SkipWhitespace(s, pos);
            if (pos >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[pos];
            switch (c)
            {
                case '{': return ReadObject(s, ref pos);
                case '[': return ReadArray(s, ref pos);
                case '"': return ReadString(s, ref pos);
                case 't': Expect(s, ref pos, "true"); return true;
                case 'f': Expect(s, ref pos, "false"); return false;
                case 'n': Expect(s, ref pos, "null"); return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber(s, ref pos);
                    throw new FormatException("Unexpected character '" + c + "' at " + pos);
            }
        }

        private static void Expect(string s, ref int pos, string word)
        {
            if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0)
                throw new FormatException("Expected " + word + " at " + pos);
            pos += word.Length;
        }

        private static Dictionary<string, object> ReadObject(string s, ref int pos)
        {
            var result = new Dictionary<string, object>();
            pos++; // {
            pos = SkipWhitespace(s, pos);
            if (pos < s.Length && s[pos] == '}') { pos++; return result; }
            while (true)
            {
                pos = SkipWhitespace(s, pos);
                if (pos >= s.Length || s[pos] != '"') throw new FormatException("Expected property name at " + pos);
                string key = ReadString(s, ref pos);
                pos = SkipWhitespace(s, pos);
                if (pos >= s.Length || s[pos] != ':') throw new FormatException("Expected ':' at " + pos);
                pos++;
                result[key] = ReadValue(s, ref pos);
                pos = SkipWhitespace(s, pos);
                if (pos >= s.Length) throw new FormatException("Unexpected end of object");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == '}') { pos++; return result; }
                throw new FormatException("Expected ',' or '}' at " + pos);
            }
        }

        private static List<object> ReadArray(string s, ref int pos)
        {
            var result = new List<object>();
            pos++; // [
            pos = SkipWhitespace(s, pos);
            if (pos < s.Length && s[pos] == ']') { pos++; return result; }
            while (true)
            {
                result.Add(ReadValue(s, ref pos));
                pos = SkipWhitespace(s, pos);
                if (pos >= s.Length) throw new FormatException("Unexpected end of array");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == ']') { pos++; return result; }
                throw new FormatException("Expected ',' or ']' at " + pos);
            }
        }

        private static string ReadString(string s, ref int pos)
        {
            pos++; // opening quote
            var sb = new StringBuilder();
            while (pos < s.Length)
            {
                char c = s[pos++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) break;
                char e = s[pos++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (pos + 4 > s.Length) throw new FormatException("Bad unicode escape at " + pos);
                        sb.Append((char)int.Parse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        pos += 4;
                        break;
                    default: throw new FormatException("Bad escape at " + pos);
                }
            }
            throw new FormatException("Unterminated string");
        }

        private static double ReadNumber(string s, ref int pos)
        {
            int start = pos;
            while (pos < s.Length && "+-0123456789.eE".IndexOf(s[pos]) >= 0) pos++;
            return double.Parse(s.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Null-safe accessors over parsed JSON.</summary>
    public static class JsonExt
    {
        private static object Get(object o, string key)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) return null;
            d.TryGetValue(key, out object v);
            return v;
        }

        public static Dictionary<string, object> Obj(this object o, string key) => Get(o, key) as Dictionary<string, object>;

        public static List<object> Arr(this object o, string key) => Get(o, key) as List<object> ?? new List<object>();

        public static string Str(this object o, string key)
        {
            var v = Get(o, key);
            if (v == null) return null;
            if (v is double d) return d.ToString(CultureInfo.InvariantCulture);
            return v as string ?? v.ToString();
        }

        public static double? Dbl(this object o, string key)
        {
            var v = Get(o, key);
            if (v is double d) return d;
            if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)) return p;
            return null;
        }

        public static int? Int(this object o, string key)
        {
            var d = o.Dbl(key);
            return d.HasValue ? (int?)Convert.ToInt32(Math.Truncate(d.Value)) : null;
        }

        public static long? Long(this object o, string key)
        {
            var d = o.Dbl(key);
            return d.HasValue ? (long?)Convert.ToInt64(Math.Truncate(d.Value)) : null;
        }

        public static bool Bool(this object o, string key) => Get(o, key) is bool b && b;
    }
}
