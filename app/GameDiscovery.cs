using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NimaHelper
{
    public static class GameDiscovery
    {
        public static bool IsGame(string path)
        {
            try { return !string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, "Am I Nima.exe")) && Directory.Exists(Path.Combine(path, "Am I Nima_Data")); }
            catch { return false; }
        }
        public static IEnumerable<string> LibraryRoots(string steamRoot)
        {
            var roots = new List<string> { steamRoot };
            try
            {
                string file = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (File.Exists(file))
                    foreach (Match match in Regex.Matches(File.ReadAllText(file), "\"(?:path|[0-9]+)\"\\s+\"(?<value>(?:\\\\.|[^\"])*)\""))
                    {
                        string path = match.Groups["value"].Value.Replace("\\\\", "\\");
                        if (Path.IsPathRooted(path)) roots.Add(path);
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return roots.Distinct(StringComparer.OrdinalIgnoreCase);
        }
        public static string FindInSteamRoots(IEnumerable<string> steamRoots)
        {
            foreach (string root in steamRoots.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (string library in LibraryRoots(root))
                {
                    string path = Path.Combine(library, "steamapps", "common", "Am I Nima");
                    if (IsGame(path)) return Path.GetFullPath(path);
                }
            return string.Empty;
        }
        public static string Find()
        {
            string configured = Environment.GetEnvironmentVariable("NIMA_GAME_DIR");
            if (IsGame(configured)) return Path.GetFullPath(configured);
            if (IsGame(AppDomain.CurrentDomain.BaseDirectory)) return AppDomain.CurrentDomain.BaseDirectory;
            foreach (var process in Process.GetProcessesByName("Am I Nima"))
                using (process) try { string folder = Path.GetDirectoryName(process.MainModule.FileName); if (IsGame(folder)) return folder; } catch { }
            var roots = new List<string>();
            foreach (var source in new[] { Tuple.Create(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"), Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"), Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath") })
                try { using (var key = source.Item1.OpenSubKey(source.Item2)) { var path = key?.GetValue(source.Item3) as string; if (path != null) roots.Add(path); } } catch { }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"));
            return FindInSteamRoots(roots);
        }
    }
}
