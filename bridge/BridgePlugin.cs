using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace NimaHelper
{
    [BepInPlugin("local.nima.wordhelper", "Nima Desktop Sync", "2.1.0")]
    public sealed class BridgePlugin : BaseUnityPlugin
    {
        private readonly Process process = Process.GetCurrentProcess();
        private LiveState state;
        private string lastFingerprint;
        private FusionManager lastFusion;
        private bool labelsPending;
        private bool oldRunInBackground;
        private float nextCheck, nextWrite;
        private bool reportedError;

        private void Awake()
        {
            oldRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Directory.CreateDirectory(SharedPaths.Folder);
            Logger.LogInfo("Desktop sync ready. State is stored locally in the current user's app data.");
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .35f;
            try
            {
                var bank = WordBank.Instance;
                var fusion = FusionManager.instance;
                bool ready = bank != null && fusion != null && fusion.source != null;
                string locale = LocalizationSettings.SelectedLocale == null ? "" : LocalizationSettings.SelectedLocale.Identifier.Code;
                string fingerprint = (ready ? string.Join("\n", bank.bank.Select(w => w.word).OrderBy(w => w, StringComparer.Ordinal)) : "<menu>") + "\nlocale:" + locale;
                if (fingerprint != lastFingerprint || fusion != lastFusion || labelsPending)
                {
                    labelsPending = false; lastFingerprint = fingerprint; lastFusion = fusion;
                    state = new LiveState { ProcessId = process.Id, ProcessStartedUtcTicks = process.StartTime.ToUniversalTime().Ticks, Ready = ready, Revision = process.Id + ":" + Guid.NewGuid().ToString("N") };
                    if (ready)
                    {
                        state.Owned = bank.bank.Select(w => w.word).ToArray();
                        state.Database = new GameDatabase { Rules = GameDatabase.ParseSource(fusion.source.text) };
                        state.EligibleIds = state.Database.Rules.Where(r => FusionManager.isNewFuse(r.A, r.B)).Select(r => r.Id).ToArray();
                        if (LocalizationSettings.InitializationOperation.IsDone)
                        {
                            var tableHandle = LocalizationSettings.StringDatabase.GetTableAsync("Keywords");
                            if (tableHandle.IsDone && tableHandle.Result != null)
                            {
                                foreach (string word in state.Database.Words)
                                {
                                    var entry = tableHandle.Result.GetEntry(word);
                                    if (entry != null && !string.IsNullOrEmpty(entry.LocalizedValue)) state.Database.Labels[word] = Regex.Replace(entry.LocalizedValue, "<[^>]*>", "");
                                }
                            }
                            else labelsPending = true;
                        }
                        else labelsPending = true;
                    }
                    nextWrite = 0;
                    state.UtcTicks = DateTime.UtcNow.Ticks;
                    WriteAtomic(SharedPaths.LiveFile, state);
                }
                if (state != null && Time.unscaledTime >= nextWrite)
                {
                    nextWrite = Time.unscaledTime + .7f;
                    WriteAtomic(SharedPaths.HeartbeatFile, new LiveHeartbeat { ProcessId = process.Id, ProcessStartedUtcTicks = process.StartTime.ToUniversalTime().Ticks, UtcTicks = DateTime.UtcNow.Ticks });
                    reportedError = false;
                }
            }
            catch (Exception ex) { lastFingerprint = null; if (!reportedError) { Logger.LogWarning("Desktop sync temporarily unavailable: " + ex.GetType().Name); reportedError = true; } }
        }
        private static void WriteAtomic(string path, object value)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonConvert.SerializeObject(value));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        private void OnDestroy()
        {
            Application.runInBackground = oldRunInBackground;
        }
    }
}
