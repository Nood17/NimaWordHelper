using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NimaHelper
{
    // Some localized conversation entries contain non-JSON escape sequences.
    // Read only the top-level properties we need and leave every save untouched.
    public static class Es3Reader
    {
        public static JToken Property(string text, string wanted)
        {
            int i = 0; White(text, ref i);
            if (i >= text.Length || text[i++] != '{') throw new JsonReaderException("Invalid ES3 root");
            while (i < text.Length)
            {
                White(text, ref i);
                if (i >= text.Length || text[i] == '}') return null;
                int keyStart = i; SkipString(text, ref i);
                string key = JsonConvert.DeserializeObject<string>(text.Substring(keyStart, i - keyStart));
                White(text, ref i);
                if (i >= text.Length || text[i++] != ':') throw new JsonReaderException("Missing ES3 property separator");
                White(text, ref i); int valueStart = i; SkipValue(text, ref i);
                if (key == wanted) return JToken.Parse(text.Substring(valueStart, i - valueStart));
                White(text, ref i);
                if (i < text.Length && text[i] == ',') i++;
                else if (i >= text.Length || text[i] == '}') return null;
                else throw new JsonReaderException("Invalid ES3 property delimiter");
            }
            throw new JsonReaderException("Truncated ES3 file");
        }
        private static void White(string text, ref int i) { while (i < text.Length && (char.IsWhiteSpace(text[i]) || text[i] == '\ufeff')) i++; }
        private static void SkipString(string text, ref int i)
        {
            if (i >= text.Length || text[i++] != '"') throw new JsonReaderException("Expected ES3 string");
            while (i < text.Length)
            {
                char c = text[i++];
                if (c == '"') return;
                if (c == '\\') i++;
            }
            throw new JsonReaderException("Truncated ES3 string");
        }
        private static void SkipValue(string text, ref int i)
        {
            if (i >= text.Length) throw new JsonReaderException("Truncated ES3 value");
            if (text[i] == '"') { SkipString(text, ref i); return; }
            if (text[i] == '{' || text[i] == '[')
            {
                int depth = 0;
                while (i < text.Length)
                {
                    char c = text[i];
                    if (c == '"') { SkipString(text, ref i); continue; }
                    i++;
                    if (c == '{' || c == '[') depth++;
                    if (c == '}' || c == ']') { if (--depth == 0) return; }
                }
                throw new JsonReaderException("Truncated ES3 collection");
            }
            while (i < text.Length && text[i] != ',' && text[i] != '}') i++;
        }
    }
}
