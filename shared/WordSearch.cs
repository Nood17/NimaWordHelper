using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NimaHelper
{
    // Search is independent of the game. Eligibility is supplied by the game's
    // native isNewFuse function, never inferred from the fusion log.
    public static class WordSearch
    {
        public static string Normalize(string value)
        {
            var result = new StringBuilder();
            foreach (char c in (value ?? "").Normalize(NormalizationForm.FormKC))
                if (char.IsLetterOrDigit(c)) result.Append(char.ToUpperInvariant(c));
            return result.ToString();
        }

        public static List<string> Match(IEnumerable<string> words, string query, Func<string, string> label)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<string>();
            string literal = query.Trim().Normalize(NormalizationForm.FormKC);
            var all = words.Distinct(StringComparer.Ordinal).ToList();
            var ids = all.Where(w => w.Trim().Normalize(NormalizationForm.FormKC) == literal).ToList();
            if (ids.Count > 0) return ids;
            string key = Normalize(literal);
            if (key.Length == 0)
                return all.Where(w => (label(w) ?? "").Trim().Normalize(NormalizationForm.FormKC) == literal).ToList();
            var exact = all.Where(w => Normalize(w) == key || Normalize(label(w)) == key).ToList();
            return exact.Count > 0 ? exact : all.Where(w => Normalize(w).Contains(key) || Normalize(label(w)).Contains(key)).ToList();
        }

        public static List<string> Partners(string word, IEnumerable<string> candidates,
            ISet<string> owned, bool ownedOnly, Func<string, string, bool> isNewFuse)
        {
            return candidates.Distinct(StringComparer.Ordinal)
                .Where(w => (!ownedOnly || owned.Contains(w)) && isNewFuse(word, w))
                .OrderBy(w => w, StringComparer.Ordinal).ToList();
        }

        public static IEnumerable<string> SourceWords(string csv)
        {
            string[] lines = (csv ?? "").Split('\n');
            if (lines.Length == 0) yield break;
            foreach (string word in lines[0].Split(','))
            {
                string actual = word.TrimEnd('\r').Replace("*", "");
                if (!string.IsNullOrWhiteSpace(actual)) yield return actual;
            }
            for (int i = 1; i < lines.Length; i++)
            {
                string actual = lines[i].Split(',')[0].TrimEnd('\r').Replace("*", "");
                if (!string.IsNullOrWhiteSpace(actual)) yield return actual;
            }
        }
    }
}
