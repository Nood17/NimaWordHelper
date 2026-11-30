using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace NimaHelper
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("deps." + name + ".dll"))
                {
                if (stream == null) return null;
                using (var memory = new MemoryStream()) { stream.CopyTo(memory); return Assembly.Load(memory.ToArray()); }
                }
            };
            try { return Run(args); }
            catch (Exception ex)
            {
                string output = Path.Combine(Path.GetTempPath(), "NimaWordHelper-error.txt");
                File.WriteAllText(output, Privacy.SafeError(ex));
                if (args.Any(arg => arg.StartsWith("--", StringComparison.Ordinal))) return 1;
                MessageBox.Show("程序启动失败。脱敏错误报告位于系统临时目录的 NimaWordHelper-error.txt。\n\n" + Privacy.SafeError(ex), "单词组合助手", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length >= 3 && args[0] == "--verify-game")
            {
                var db = GameDataImporter.Read(args[1]);
                File.WriteAllText(args[2], "{\"success\":true,\"rules\":" + db.Rules.Count + ",\"labels\":" + db.Labels.Count + "}");
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--install-sync")
            {
                BridgeInstaller.Install(args[1]);
                if (args.Length >= 3) File.WriteAllText(args[2], "Desktop sync 2.1.0 installed. Game assemblies and save files were not modified.");
                return 0;
            }
            Application.Run(new MainForm());
            return 0;
        }
    }
}
