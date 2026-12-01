using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Newtonsoft.Json;

namespace NimaHelper
{
    public static class GameDataImporter
    {
        private sealed class Cache
        {
            public string Signature { get; set; }
            public GameDatabase Database { get; set; }
        }
        public static GameDatabase Load(string gameDir)
        {
            string data = Path.Combine(gameDir, "Am I Nima_Data");
            var files = new List<string> { Path.Combine(data, "data.unity3d") };
            string bundles = Path.Combine(data, @"StreamingAssets\aa\StandaloneWindows64");
            if (Directory.Exists(bundles)) files.AddRange(Directory.GetFiles(bundles, "localization-*.bundle").Where(f => Path.GetFileName(f).StartsWith("localization-string-tables-") || Path.GetFileName(f).StartsWith("localization-assets-shared_")));
            string identity = "catalog-v3|" + Path.GetFullPath(gameDir) + "|" + string.Join("|", files.OrderBy(f => f, StringComparer.Ordinal).Select(f => { var info = new FileInfo(f); return info.Name + ":" + info.Length + ":" + info.LastWriteTimeUtc.Ticks; }));
            string signature;
            using (var sha = SHA256.Create()) signature = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(identity)));
            string path = Path.Combine(SharedPaths.Folder, "game-data-cache.json");
            try { if (File.Exists(path)) { var cache = JsonConvert.DeserializeObject<Cache>(File.ReadAllText(path)); if (cache?.Signature == signature && cache.Database?.Rules.Count > 0) return cache.Database; } } catch (IOException) { } catch (JsonException) { }
            var db = Read(gameDir);
            try { Directory.CreateDirectory(SharedPaths.Folder); File.WriteAllText(path, JsonConvert.SerializeObject(new Cache { Signature = signature, Database = db })); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return db;
        }
        public static GameDatabase Read(string gameDir)
        {
            string data = Path.Combine(gameDir, "Am I Nima_Data");
            var db = new GameDatabase();
            var manager = new AssetsManager();
            try
            {
                string source = null, ink = null;
                foreach (var file in Assets(manager, Path.Combine(data, "data.unity3d")))
                    foreach (var info in file.file.GetAssetsOfType(AssetClassID.TextAsset))
                    {
                        // Player assets may omit type trees. TextAsset consists of
                        // a length-prefixed UTF-8 name, alignment, and script bytes.
                        var reader = file.file.Reader;
                        reader.Position = info.GetAbsoluteByteOffset(file.file);
                        string name = reader.ReadCountStringInt32();
                        reader.Align();
                        if (name == "Elements") source = reader.ReadCountStringInt32();
                        if (name == "AmINimaAlvin") ink = reader.ReadCountStringInt32();
                    }
                if (source == null) throw new InvalidDataException("没有找到游戏组合表，请选择完整的游戏安装目录。");
                db.Rules = GameDatabase.ParseSource(source);
                var keys = new Dictionary<long, string>();
                string bundles = Path.Combine(data, @"StreamingAssets\aa\StandaloneWindows64");
                if (Directory.Exists(bundles))
                {
                    foreach (string bundle in Directory.GetFiles(bundles, "localization-assets-shared_*.bundle"))
                        foreach (var file in Assets(manager, bundle))
                            foreach (var info in file.file.GetAssetsOfType(AssetClassID.MonoBehaviour))
                            {
                                var field = manager.GetBaseField(file, info);
                                if (field["m_Name"].AsString != "Keywords Shared Data") continue;
                                foreach (var entry in field["m_Entries.Array"].Children) keys[entry["m_Id"].AsLong] = entry["m_Key"].AsString;
                            }
                    var tables = Directory.GetFiles(bundles, "localization-string-tables-*.bundle").OrderBy(f => Path.GetFileName(f).IndexOf("(zh", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : Path.GetFileName(f).IndexOf("english", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 2);
                    foreach (string bundle in tables)
                        foreach (var file in Assets(manager, bundle))
                            foreach (var info in file.file.GetAssetsOfType(AssetClassID.MonoBehaviour))
                            {
                                var field = manager.GetBaseField(file, info);
                                if (!field["m_Name"].AsString.StartsWith("Keywords_", StringComparison.Ordinal)) continue;
                                foreach (var entry in field["m_TableData.Array"].Children)
                                    if (keys.TryGetValue(entry["m_Id"].AsLong, out string key) && !db.Labels.ContainsKey(key)) db.Labels[key] = Regex.Replace(entry["m_Localized"].AsString, "<[^>]*>", "");
                            }
                }
                // A named word may have neither a translated value nor a populated recipe cell.
                foreach (string word in keys.Values.Concat(WordSearch.SourceWords(source)))
                    if (!string.IsNullOrWhiteSpace(word) && !db.Labels.ContainsKey(word)) db.Labels.Add(word, word);
                if (ink != null) InkWordSources.Read(db, ink);
                return db;
            }
            finally { manager.UnloadAll(true); }
        }
        private static IEnumerable<AssetsFileInstance> Assets(AssetsManager manager, string path)
        {
            var bundle = manager.LoadBundleFile(path, true);
            var names = bundle.file.GetAllFileNames();
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i].EndsWith(".resource", StringComparison.OrdinalIgnoreCase) || names[i].EndsWith(".resS", StringComparison.OrdinalIgnoreCase)) continue;
                AssetsFileInstance file;
                try { file = manager.LoadAssetsFileFromBundle(bundle, i, false); } catch (InvalidDataException) { continue; }
                if (file != null) yield return file;
            }
        }
    }
}
