using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NimaHelper
{
    public sealed class SaveInfo
    {
        public string Path { get; set; }
        public DateTime ModifiedUtc { get; set; }
        public long SavedTicks { get; set; }
        public HashSet<string> Owned { get; set; }
        public override string ToString() => System.IO.Path.GetFileNameWithoutExtension(Path).Replace("autosave_", "自动 ").Replace("save_", "手动 ") + "  ·  " + Owned.Count + " 词";
    }
    public sealed class ProgressState
    {
        public string Revision { get; set; }
        public string Description { get; set; }
        public bool IsLive { get; set; }
        public bool HasInventory { get; set; } = true;
        public HashSet<string> Owned { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> EligibleIds { get; set; }
        public GameDatabase Database { get; set; }
    }
    public sealed class PartnerRow
    {
        public string Chinese { get; set; }
        public string English { get; set; }
        public string Availability { get; set; }
        public string Result { get; set; }
        public string CopyText => English;
    }

    public static class QueryEngine
    {
        public static HashSet<string> KnownUncollectedWords(ProgressState state)
        {
            var reachable = new HashSet<string>(StringComparer.Ordinal);
            if (!state.HasInventory) return reachable;

            reachable.UnionWith(state.Owned);
            reachable.UnionWith(state.Database.StorySources.Where(entry => entry.Value.Count > 0).Select(entry => entry.Key));
            int previousCount;
            do
            {
                previousCount = reachable.Count;
                foreach (var rule in state.Database.Rules)
                    if (reachable.Contains(rule.A) && reachable.Contains(rule.B))
                        foreach (string result in rule.Results)
                            if (!string.IsNullOrWhiteSpace(result)) reachable.Add(result);
            } while (reachable.Count > previousCount);

            reachable.ExceptWith(state.Owned);
            return reachable;
        }

        public static Dictionary<string, List<RecipeQueryRow>> CraftableNewWords(ProgressState state)
        {
            if (!state.HasInventory) return new Dictionary<string, List<RecipeQueryRow>>(StringComparer.Ordinal);

            return (from rule in state.Database.Rules
                    where state.Owned.Contains(rule.A) && state.Owned.Contains(rule.B)
                    where state.EligibleIds == null || state.EligibleIds.Contains(rule.Id)
                    from result in rule.Results
                    where !string.IsNullOrWhiteSpace(result) && !state.Owned.Contains(result)
                    group rule by result)
                .ToDictionary(g => g.Key, g => g.GroupBy(r => r.Id, StringComparer.Ordinal)
                    .Select(pair => pair.First())
                    .OrderBy(r => r.A, StringComparer.Ordinal).ThenBy(r => r.B, StringComparer.Ordinal)
                    .Select(r => new RecipeQueryRow(state, r.A, r.B)).ToList(), StringComparer.Ordinal);
        }

        public static List<RecipeQueryRow> Combinations(ProgressState state, string first, string secondQuery)
        {
            var db = state.Database;
            var recipes = db.Rules.Where(r => r.A == first || r.B == first);
            if (!string.IsNullOrWhiteSpace(secondQuery))
            {
                var matches = WordSearch.Match(db.Words.Concat(state.Owned), secondQuery, db.Label);
                var partners = new HashSet<string>(matches, StringComparer.Ordinal);
                recipes = recipes.Where(r => partners.Contains(r.Partner(first)));
            }
            return recipes.GroupBy(r => r.Partner(first), StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .SelectMany(g => g.SelectMany(r => r.Results).Distinct(StringComparer.Ordinal)
                    .Select(result => new RecipeQueryRow(state, g.Key, result))).ToList();
        }

        public static List<RecipeQueryRow> Sources(ProgressState state, string target)
        {
            return state.Database.Rules.Where(r => r.Results.Contains(target, StringComparer.Ordinal))
                .GroupBy(r => r.Id, StringComparer.Ordinal).Select(g => g.First())
                .OrderByDescending(r => state.Owned.Contains(r.A) && state.Owned.Contains(r.B))
                .ThenBy(r => r.A, StringComparer.Ordinal).ThenBy(r => r.B, StringComparer.Ordinal)
                .Select(r => new RecipeQueryRow(state, r.A, r.B)).ToList();
        }

        public static List<PartnerRow> Find(GameDatabase db, ProgressState state, string word, bool ownedOnly)
        {
            return db.Rules.Where(r => r.A == word || r.B == word)
                .Where(r => (!ownedOnly || state.Owned.Contains(r.Partner(word))) &&
                    (state.EligibleIds != null ? state.EligibleIds.Contains(r.Id) : r.Results.Any(result => !state.Owned.Contains(result))))
                .GroupBy(r => r.Partner(word), StringComparer.Ordinal)
                .Select(g => new PartnerRow {
                    English = g.Key, Chinese = db.Label(g.Key), Availability = state.Owned.Contains(g.Key) ? "已拥有" : "未拥有",
                    Result = string.Join("、", g.SelectMany(r => r.Results).Distinct().Select(w => db.Label(w) + (state.Owned.Contains(w) ? "" : " [新]")))
                }).OrderBy(row => row.English, StringComparer.Ordinal).ToList();
        }
    }

    public sealed class ProgressMonitor
    {
        public GameDatabase BundledDatabase { get; private set; }
        public List<SaveInfo> Saves { get; } = new List<SaveInfo>();
        public string SaveDirectory { get; set; } = SharedPaths.SaveDir;
        private readonly Dictionary<string, SaveInfo> cache = new Dictionary<string, SaveInfo>(StringComparer.OrdinalIgnoreCase);
        private LiveState cachedLive;
        private DateTime liveModified;
        private readonly bool enableLive;
        public ProgressMonitor(GameDatabase database = null, bool enableLive = true)
        {
            BundledDatabase = database ?? new GameDatabase();
            this.enableLive = enableLive;
        }
        public void SetDatabase(GameDatabase database) { BundledDatabase = database; }
        public static string ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }
        public static SaveInfo ReadSave(string path)
        {
            // ES3 permits unquoted numeric dictionary keys; Json.NET accepts these.
            string text = ReadShared(path);
            var bank = Es3Reader.Property(text, "WordBank")?["value"] as JArray;
            if (bank == null) throw new InvalidDataException("存档没有词库数据");
            long ticks = (long?)Es3Reader.Property(text, "HeaderData")?["value"]?["SaveDateTime"]?["ticks"] ?? File.GetLastWriteTimeUtc(path).Ticks;
            return new SaveInfo { Path = path, ModifiedUtc = File.GetLastWriteTimeUtc(path), SavedTicks = ticks, Owned = new HashSet<string>(bank.Select(w => (string)w["word"]).Where(w => !string.IsNullOrEmpty(w)), StringComparer.Ordinal) };
        }
        private void RefreshSaves()
        {
            Saves.Clear();
            if (!Directory.Exists(SaveDirectory)) return;
            foreach (string path in Directory.EnumerateFiles(SaveDirectory, "*.es3").Where(p => System.IO.Path.GetFileName(p).StartsWith("save_", StringComparison.Ordinal) || System.IO.Path.GetFileName(p).StartsWith("autosave_", StringComparison.Ordinal)))
            {
                try
                {
                    if (!cache.TryGetValue(path, out var save) || save.ModifiedUtc != File.GetLastWriteTimeUtc(path)) cache[path] = save = ReadSave(path);
                    Saves.Add(save);
                }
                catch (IOException) { if (cache.TryGetValue(path, out var old)) Saves.Add(old); }
                catch (JsonException) { if (cache.TryGetValue(path, out var old)) Saves.Add(old); }
                catch (InvalidDataException) { }
            }
            Saves.Sort((a, b) => b.SavedTicks.CompareTo(a.SavedTicks));
        }
        public static bool IsFresh(LiveState live, LiveHeartbeat heartbeat, DateTime utcNow, Func<int, long, bool> processMatches)
        {
            return live != null && heartbeat != null && live.Schema == 1 && live.ProcessId == heartbeat.ProcessId && live.ProcessStartedUtcTicks == heartbeat.ProcessStartedUtcTicks &&
                heartbeat.UtcTicks <= utcNow.AddSeconds(2).Ticks && heartbeat.UtcTicks >= utcNow.AddSeconds(-6).Ticks && processMatches(live.ProcessId, live.ProcessStartedUtcTicks);
        }
        private LiveState TryLive()
        {
            try
            {
                if (!File.Exists(SharedPaths.LiveFile) || !File.Exists(SharedPaths.HeartbeatFile)) return null;
                var heartbeat = JsonConvert.DeserializeObject<LiveHeartbeat>(ReadShared(SharedPaths.HeartbeatFile));
                DateTime modified = File.GetLastWriteTimeUtc(SharedPaths.LiveFile);
                if (cachedLive == null || modified != liveModified)
                {
                    var next = JsonConvert.DeserializeObject<LiveState>(ReadShared(SharedPaths.LiveFile));
                    cachedLive = next; liveModified = modified;
                }
                if (!IsFresh(cachedLive, heartbeat, DateTime.UtcNow, (id, started) =>
                {
                    try { using (var p = Process.GetProcessById(id)) return !p.HasExited && p.ProcessName == "Am I Nima" && Math.Abs(p.StartTime.ToUniversalTime().Ticks - started) < TimeSpan.TicksPerSecond * 2; }
                    catch { return false; }
                })) return null;
                return cachedLive;
            }
            catch (IOException) { return null; }
            catch (JsonException) { return null; }
        }
        internal ProgressState FromLive(LiveState live)
        {
            // Older bridges only send names found in recipes. Keep the local catalogue searchable.
            var labels = live.Database.Labels;
            if (BundledDatabase.StorySources.Count > 0)
                live.Database.StorySources = BundledDatabase.StorySources;
            foreach (var pair in BundledDatabase.Labels)
                if (!labels.TryGetValue(pair.Key, out string current) || string.IsNullOrEmpty(current) || current == pair.Key)
                    labels[pair.Key] = pair.Value;
            return new ProgressState { Revision = live.Revision, Description = "实时连接  ·  " + live.Owned.Length + " 个词  ·  自动同步中", IsLive = true, Owned = new HashSet<string>(live.Owned, StringComparer.Ordinal), EligibleIds = new HashSet<string>(live.EligibleIds, StringComparer.Ordinal), Database = live.Database };
        }
        public ProgressState Poll(string selectedSave = null)
        {
            RefreshSaves();
            var live = enableLive && string.IsNullOrEmpty(selectedSave) ? TryLive() : null;
            if (live?.Ready == true && live.Database?.Rules.Count > 0)
                return FromLive(live);
            var save = string.IsNullOrEmpty(selectedSave) ? Saves.FirstOrDefault() : Saves.FirstOrDefault(s => string.Equals(s.Path, selectedSave, StringComparison.OrdinalIgnoreCase));
            if (save == null) return new ProgressState { Revision = "none:" + selectedSave, Description = "尚未找到存档，可选择存档文件夹或查看全部搭配", HasInventory = false, Database = BundledDatabase };
            return new ProgressState { Revision = save.Path + ":" + save.ModifiedUtc.Ticks + (live != null ? ":menu" : ""), Description = "存档模式  ·  " + System.IO.Path.GetFileName(save.Path) + "  ·  " + save.Owned.Count + " 个词  ·  " + (live != null ? "游戏未进入存档" : "等待游戏实时连接"), Owned = save.Owned, Database = BundledDatabase };
        }
    }
}
