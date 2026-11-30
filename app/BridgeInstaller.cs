using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace NimaHelper
{
    public static class BridgeInstaller
    {
        public static bool IsInstalled(string gameDir)
        {
            try { return AssemblyName.GetAssemblyName(Path.Combine(gameDir, @"BepInEx\plugins\NimaWordHelper\NimaWordHelper.dll")).Version >= new Version(2, 1); }
            catch { return false; }
        }
        private static byte[] Resource(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var memory = new MemoryStream()) { stream.CopyTo(memory); return memory.ToArray(); }
        }
        private static string Hash(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""); }
        private static string Under(string root, string relative)
        {
            string target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("组件路径无效。");
            return target;
        }
        public static void Install(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) throw new InvalidOperationException("请先选择游戏文件夹。");
            string root = Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar);
            if (!File.Exists(Path.Combine(root, "Am I Nima.exe"))) throw new InvalidOperationException("所选文件夹中没有 Am I Nima.exe。");
            if (Process.GetProcessesByName("Am I Nima").Length != 0) throw new InvalidOperationException("请先关闭游戏，再启用实时同步。独立程序可以保持打开。");
            var manifest = JsonConvert.DeserializeObject<Dictionary<string, string>>(Encoding.UTF8.GetString(Resource("loader-manifest.json")));
            string components = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "实时组件");
            var copies = new List<Tuple<string, string>>();
            foreach (var item in manifest)
            {
                string target = Under(root, item.Key);
                if (File.Exists(target))
                {
                    if (!string.Equals(Hash(File.ReadAllBytes(target)), item.Value, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("现有加载器文件与附带版本不同，已保留原文件：" + item.Key);
                    continue;
                }
                string source = Under(components, item.Key);
                if (!File.Exists(source)) throw new InvalidOperationException("首次启用实时同步需要完整版 ZIP。请解压完整版并在其文件夹中运行助手；单个 EXE 可以直接用于查询。");
                if (!string.Equals(Hash(File.ReadAllBytes(source)), item.Value, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("实时组件校验失败，请重新下载完整版。");
                copies.Add(Tuple.Create(source, target));
            }
            // Copy separate official files; never unpack native code from EXE resources.
            foreach (var file in copies.OrderBy(f => Path.GetFileName(f.Item2).Equals("winhttp.dll", StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Item2));
                File.Copy(file.Item1, file.Item2, false);
            }
            string plugin = Under(root, @"BepInEx\plugins\NimaWordHelper\NimaWordHelper.dll");
            byte[] bridge = Resource("sync-bridge.dll");
            if (!File.Exists(plugin) || Hash(File.ReadAllBytes(plugin)) != Hash(bridge))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(plugin));
                string backup = plugin + ".before-desktop";
                if (File.Exists(plugin) && !File.Exists(backup)) File.Copy(plugin, backup);
                File.WriteAllBytes(plugin, bridge);
            }
            string configPath = Path.Combine(root, @"BepInEx\config\BepInEx.cfg");
            Directory.CreateDirectory(Path.GetDirectoryName(configPath));
            string text = File.Exists(configPath) ? File.ReadAllText(configPath) : "";
            string configBackup = configPath + ".before-desktop";
            if (File.Exists(configPath) && !File.Exists(configBackup)) File.Copy(configPath, configBackup);
            string section = "[Preloader.Entrypoint]\r\nAssembly = Assembly-CSharp.dll\r\nType = GameSceneManager\r\nMethod = Start\r\n";
            const string pattern = @"(?ms)^\[Preloader\.Entrypoint\].*?(?=^\[|\z)";
            text = Regex.IsMatch(text, pattern) ? Regex.Replace(text, pattern, section) : text + "\r\n" + section;
            File.WriteAllText(configPath, text, new UTF8Encoding(false));
        }
    }
}
