using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NimaHelper
{
    public sealed class Recipe
    {
        public string A { get; set; }
        public string B { get; set; }
        public string[] Results { get; set; }
        public string Id => string.CompareOrdinal(A, B) <= 0 ? A + "\u001f" + B : B + "\u001f" + A;
        public string Partner(string word) => A == word ? B : A;
    }

    public sealed class StorySource
    {
        public string Chapter { get; set; }
        public string Location { get; set; }
        public string Condition { get; set; }
    }

    public sealed class GameDatabase
    {
        public int Schema { get; set; } = 1;
        public List<Recipe> Rules { get; set; } = new List<Recipe>();
        public Dictionary<string, string> Labels { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, List<StorySource>> StorySources { get; set; } = new Dictionary<string, List<StorySource>>();
        public IEnumerable<string> Words => Rules.SelectMany(r => new[] { r.A, r.B }.Concat(r.Results))
            .Union(Labels.Keys, StringComparer.Ordinal).Union(StorySources.Keys, StringComparer.Ordinal);
        public void AddSource(string word, StorySource source)
        {
            if (string.IsNullOrWhiteSpace(word)) return;
            word = word.Trim();
            if (!StorySources.TryGetValue(word, out var rows)) StorySources[word] = rows = new List<StorySource>();
            if (!rows.Any(r => r.Chapter == source.Chapter && r.Location == source.Location && r.Condition == source.Condition))
                rows.Add(source);
        }
        public string Label(string word) => Labels.TryGetValue(word, out string label) && !string.IsNullOrEmpty(label) ? label : word;

        public static List<Recipe> ParseSource(string source)
        {
            var rules = new List<Recipe>();
            var lines = source.Split('\n');
            var header = lines[0].Split(',');
            for (int i = 1; i < lines.Length; i++)
            {
                var cells = lines[i].Split(',');
                for (int j = i; j < Math.Min(cells.Length, header.Length); j++)
                    if (!string.IsNullOrWhiteSpace(cells[j]) && !string.IsNullOrWhiteSpace(header[j]))
                        rules.Add(new Recipe { A = cells[0].Replace("*", ""), B = header[j].Replace("*", ""), Results = cells[j].Replace("/", ",").Replace("*", "").Split(',') });
            }
            rules.Add(new Recipe { A = "Nima", B = "StrangerMetempsychosis", Results = new[] { "You" } });
            string[] partners = { "Freedom", "Repression", "Judgement", "Acceptance" };
            string[] results = { "Exodus", "Rebellion", "Vengeance", "Symbiosis" };
            for (int i = 0; i < partners.Length; i++) rules.Add(new Recipe { A = "SQUIGGLE", B = partners[i], Results = new[] { results[i] } });
            return rules;
        }
    }

    public sealed class LiveState
    {
        public int Schema { get; set; } = 1;
        public int ProcessId { get; set; }
        public long ProcessStartedUtcTicks { get; set; }
        public long UtcTicks { get; set; }
        public bool Ready { get; set; }
        public string Revision { get; set; }
        public string[] Owned { get; set; } = Array.Empty<string>();
        public string[] EligibleIds { get; set; } = Array.Empty<string>();
        public GameDatabase Database { get; set; }
    }

    public sealed class LiveHeartbeat
    {
        public int ProcessId { get; set; }
        public long ProcessStartedUtcTicks { get; set; }
        public long UtcTicks { get; set; }
    }

    public static class SharedPaths
    {
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NimaWordHelper");
        public static string LiveFile => Path.Combine(Folder, "live.json");
        public static string HeartbeatFile => Path.Combine(Folder, "heartbeat.json");
        public static string DefaultGameDir => string.Empty;
        public static string SaveDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\HO! Games\Am I Nima");
    }
}
