using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;

namespace NimaHelper
{
    public sealed class DesktopSettings
    {
        public string GameDir { get; set; } = SharedPaths.DefaultGameDir;
        public string SaveDir { get; set; } = SharedPaths.SaveDir;
        public bool TopMost { get; set; }
    }
    public sealed class WordItem
    {
        public string Word { get; set; }
        public string Text { get; set; }
        public override string ToString() => Text;
    }

    public sealed partial class MainForm : Form
    {
        private readonly Color background = Color.FromArgb(17, 24, 32), card = Color.FromArgb(26, 36, 47), foreground = Color.FromArgb(229, 237, 244), muted = Color.FromArgb(157, 176, 191), accent = Color.FromArgb(105, 226, 185);
        private readonly ProgressMonitor monitor;
        private readonly DesktopSettings settings;
        private readonly Action<string> copy;
        private readonly bool testMode;
        private readonly Timer timer = new Timer { Interval = 500 };
        private readonly ComboBox sources = new ComboBox();
        private readonly TextBox search = new TextBox();
        private readonly ListBox words = new ListBox();
        private readonly DataGridView grid = new DataGridView();
        private readonly Label status = new Label(), heading = new Label(), footer = new Label(), wordCount = new Label();
        private readonly CheckBox ownedOnly = new CheckBox(), reveal = new CheckBox();
        private ProgressState progress;
        private string selectedSave, saveListSignature, revision;
        private bool binding;
        private bool loadingData;
        public int CurrentPartnerCount => grid.Rows.Count;
        public string CurrentWord => (words.SelectedItem as WordItem)?.Word;
        public string StatusText => status.Text;
        protected override bool ShowWithoutActivation => testMode;
        public MainForm(bool testMode = false, ProgressMonitor monitor = null, Action<string> copy = null)
        {
            this.testMode = testMode; this.monitor = monitor ?? new ProgressMonitor(); this.copy = copy ?? (text => Clipboard.SetText(text));
            settings = LoadSettings(testMode);
            if (monitor == null) this.monitor.SaveDirectory = settings.SaveDir;
            if (!testMode && !GameDiscovery.IsGame(settings.GameDir)) settings.GameDir = GameDiscovery.Find();
            Text = "Am I Nima · 单词组合助手"; MinimumSize = new Size(920, 630); ClientSize = new Size(1060, 740); StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.Dpi; BackColor = background; ForeColor = foreground; Font = new Font("Microsoft YaHei UI", 10); TopMost = settings.TopMost;
            BuildUi(); RefreshProgress(true);
            timer.Tick += (_, __) => { if (loadingData) return; try { RefreshProgress(false); } catch (Exception ex) { status.Text = "暂时无法读取进度：" + Privacy.SafeError(ex); status.ForeColor = Color.Salmon; } };
            if (!testMode) timer.Start();
            if (!testMode) Shown += async (_, __) => await LoadGameData();
            FormClosed += (_, __) => { timer.Stop(); timer.Dispose(); SaveSettings(); };
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 16), ColumnCount = 1, RowCount = 6, BackColor = background };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); Controls.Add(root);
            var titleRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 }; titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
            var title = new Label { Text = "单词组合助手", Font = new Font(Font.FontFamily, 23, FontStyle.Bold), ForeColor = foreground, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            var top = new CheckBox { Text = "窗口置顶", Checked = settings.TopMost, ForeColor = muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }; top.CheckedChanged += (_, __) => { TopMost = top.Checked; settings.TopMost = top.Checked; SaveSettings(); }; titleRow.Controls.Add(title, 0, 0); titleRow.Controls.Add(top, 1, 0); root.Controls.Add(titleRow, 0, 0);
            status.Dock = DockStyle.Fill; status.ForeColor = accent; status.TextAlign = ContentAlignment.MiddleLeft; root.Controls.Add(status, 0, 1);
            var toolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4 }; toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130)); toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120)); toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            sources.Dock = DockStyle.Fill; sources.DropDownStyle = ComboBoxStyle.DropDownList; sources.BackColor = card; sources.ForeColor = foreground; sources.FlatStyle = FlatStyle.Flat; sources.Margin = new Padding(0, 5, 12, 5); sources.SelectedIndexChanged += (_, __) => { if (binding) return; selectedSave = (sources.SelectedItem as SaveInfo)?.Path; RefreshProgress(true); };
            toolbar.Controls.Add(sources, 0, 0); toolbar.Controls.Add(Button("启用实时同步", InstallBridge), 1, 0); toolbar.Controls.Add(Button("游戏文件夹", ChooseGameFolder), 2, 0); toolbar.Controls.Add(Button("存档文件夹", ChooseSaveFolder), 3, 0); root.Controls.Add(toolbar, 0, 2);
            root.Controls.Add(BuildModeSelector(), 0, 3);
            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 12, 0, 0) }; columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 275)); columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); root.Controls.Add(columns, 0, 4);
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, Padding = new Padding(0, 0, 16, 0) }; left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); left.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); left.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            searchCaption = Label("搜索中文 / English", muted);
            left.Controls.Add(searchCaption, 0, 0); search.Name = "wordSearch"; search.Dock = DockStyle.Fill; search.BackColor = card; search.ForeColor = foreground; search.BorderStyle = BorderStyle.FixedSingle; search.Font = new Font(Font.FontFamily, 14); search.Margin = new Padding(0, 2, 0, 2); search.TextChanged += (_, __) => BindWords(); left.Controls.Add(search, 0, 1);
            wordCount.Dock = DockStyle.Fill; wordCount.TextAlign = ContentAlignment.MiddleLeft; wordCount.ForeColor = muted; left.Controls.Add(wordCount, 0, 2);
            words.Name = "wordList"; words.Dock = DockStyle.Fill; words.BorderStyle = BorderStyle.None; words.BackColor = card; words.ForeColor = foreground; words.Font = new Font(Font.FontFamily, 10); words.ItemHeight = 27; words.IntegralHeight = false; words.SelectedIndexChanged += (_, __) => { if (!binding) BindResults(); }; left.Controls.Add(words, 0, 3); columns.Controls.Add(left, 0, 0);
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 }; right.RowStyles.Add(new RowStyle(SizeType.Absolute, 50)); right.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); heading.Dock = DockStyle.Fill; heading.Font = new Font(Font.FontFamily, 15, FontStyle.Bold); heading.TextAlign = ContentAlignment.MiddleLeft; right.Controls.Add(heading, 0, 0);
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty }; ownedOnly.Text = "仅已拥有的搭配"; ownedOnly.Checked = true; ownedOnly.AutoSize = true; ownedOnly.ForeColor = muted; ownedOnly.Margin = new Padding(0, 4, 24, 0); ownedOnly.CheckedChanged += (_, __) => BindWords(); reveal.Text = "显示合成结果"; reveal.AutoSize = true; reveal.ForeColor = muted; reveal.Margin = new Padding(0, 4, 0, 0); reveal.CheckedChanged += (_, __) => { if (mode == QueryMode.Discovery) grid.Columns["Result"].Visible = reveal.Checked; }; options.Controls.Add(ownedOnly); options.Controls.Add(reveal); AddRecipeSearchControls(options); right.Controls.Add(options, 0, 1);
            grid.Dock = DockStyle.Fill; grid.BackgroundColor = card; grid.BorderStyle = BorderStyle.None; grid.GridColor = Color.FromArgb(46, 59, 71); grid.EnableHeadersVisualStyles = false; grid.AutoGenerateColumns = false; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToResizeRows = false; grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.RowTemplate.Height = 43; grid.ColumnHeadersHeight = 38; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.DefaultCellStyle.BackColor = card; grid.DefaultCellStyle.ForeColor = foreground; grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(42, 78, 76); grid.DefaultCellStyle.SelectionForeColor = foreground; grid.DefaultCellStyle.Padding = new Padding(8, 0, 4, 0); grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(34, 48, 61); grid.ColumnHeadersDefaultCellStyle.ForeColor = muted; grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 0, 0); grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
            grid.Name = "queryResults";
            ConfigureColumns();
            grid.CellClick += (_, e) => CopyRow(e.RowIndex, e.ColumnIndex);
            grid.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.C && grid.CurrentCell != null)
                {
                    e.Handled = true; e.SuppressKeyPress = true;
                    CopyRow(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex);
                }
            };
            right.Controls.Add(grid, 0, 2); columns.Controls.Add(right, 1, 0);
            footer.Dock = DockStyle.Fill; footer.ForeColor = muted; footer.TextAlign = ContentAlignment.BottomLeft; footer.Text = "点击搭配行复制英文词名  ·  仅列出能产生未收集词条的组合"; root.Controls.Add(footer, 0, 5);
        }
        private Label Label(string text, Color color) => new Label { Text = text, ForeColor = color, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private Button Button(string text, Action action)
        {
            var b = new Button { Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = card, ForeColor = foreground, Cursor = Cursors.Hand, Margin = new Padding(4, 2, 0, 5) }; b.FlatAppearance.BorderColor = Color.FromArgb(46, 64, 76); b.Click += (_, __) => action(); return b;
        }
        private void RefreshProgress(bool force)
        {
            var next = monitor.Poll(selectedSave); status.Text = next.Description; status.ForeColor = next.IsLive ? accent : muted;
            string signature = string.Join("|", monitor.Saves.Select(s => s.Path + ":" + s.Owned.Count));
            if (signature != saveListSignature)
            {
                saveListSignature = signature; binding = true; sources.Items.Clear(); sources.Items.Add("自动选择（实时优先 / 最新存档）"); foreach (var item in monitor.Saves) sources.Items.Add(item); sources.SelectedIndex = 0;
                if (selectedSave != null) for (int i = 1; i < sources.Items.Count; i++) if (((SaveInfo)sources.Items[i]).Path == selectedSave) sources.SelectedIndex = i;
                binding = false;
            }
            if (force || revision != next.Revision) { progress = next; revision = next.Revision; BindWords(); }
        }
        private void BindWords()
        {
            if (progress == null) return;
            string previous = CurrentWord;
            var db = progress.Database;
            bool craftable = mode == QueryMode.Craftable;
            bool undiscovered = mode == QueryMode.Undiscovered;
            if (craftable) craftableWords = QueryEngine.CraftableNewWords(progress);
            IEnumerable<string> allWords = db.Words.Concat(progress.Owned).Distinct(StringComparer.Ordinal);
            if (craftable) allWords = craftableWords.Keys;
            if (undiscovered)
            {
                knownUncollected = QueryEngine.KnownUncollectedWords(progress);
                allWords = progress.HasInventory && includeUnconfirmed.Checked
                    ? db.Words.Where(w => !string.IsNullOrWhiteSpace(w) && !progress.Owned.Contains(w))
                    : knownUncollected;
            }
            var list = string.IsNullOrWhiteSpace(search.Text)
                ? (mode == QueryMode.Discovery && ownedOnly.Checked ? progress.Owned : allWords).OrderBy(w => w, StringComparer.Ordinal).ToList()
                : WordSearch.Match(allWords, search.Text, db.Label);
            binding = true; words.BeginUpdate(); words.Items.Clear(); foreach (string w in list) words.Items.Add(new WordItem { Word = w, Text = RecipeQueryRow.DisplayName(db, w) }); words.EndUpdate();
            int index = list.IndexOf(previous); if (list.Count > 0) words.SelectedIndex = index >= 0 ? index : 0; binding = false;
            if (craftable)
                wordCount.Text = search.TextLength == 0 ? list.Count + " 个可合成新词" : list.Count + " / " + craftableWords.Count + " 个可合成新词";
            else if (undiscovered)
                wordCount.Text = list.Count + " 个未发现词";
            else
                wordCount.Text = list.Count + " 个匹配词";
            BindResults();
        }
        private void BindResults()
        {
            string selected = CurrentWord; grid.DataSource = null;
            if (mode == QueryMode.Craftable && progress != null) { BindCraftable(selected); return; }
            if (progress == null || selected == null)
            {
                if (ShowsSources) SetSourceCounts(0, 0);
                if (progress?.Database.Rules.Count == 0 && progress.Database.StorySources.Count == 0)
                    heading.Text = "请先选择游戏文件夹以载入词库";
                else if (mode == QueryMode.Undiscovered && progress?.HasInventory != true)
                    heading.Text = "选取存档或连接游戏后查看";
                else if (mode == QueryMode.Undiscovered && search.TextLength == 0)
                    heading.Text = includeUnconfirmed.Checked ? "已收集所有已索引词" : "已收集所有已确认来源的词";
                else
                    heading.Text = "没有匹配词";
                footer.Text = "";
                return;
            }
            if (mode != QueryMode.Discovery) { BindRecipes(selected); return; }
            var rows = QueryEngine.Find(progress.Database, progress, selected, ownedOnly.Checked); grid.DataSource = rows;
            string ownership = progress.Owned.Contains(selected) ? "" : "（未拥有）";
            heading.Text = progress.Database.Label(selected) + " / " + selected + ownership + "   ·   " + rows.Count + " 个待发现搭配";
            if (rows.Count == 0) footer.Text = ownedOnly.Checked ? "已拥有的搭配词中没有待发现搭配。取消筛选可查看其他搭配词。" : "这个词在当前进度下没有待发现搭配。";
            else footer.Text = "点击任意搭配行复制英文词名  ·  " + (progress.IsLive ? "随游玩自动刷新" : "存档保存后自动刷新");
        }
        private void CopyRow(int index, int column = 0)
        {
            if (index < 0 || index >= grid.Rows.Count || column < 0 || column >= grid.Columns.Count) return;
            var item = grid.Rows[index].DataBoundItem;
            string english;
            if (item is PartnerRow partner) english = partner.CopyText;
            else if (item is RecipeQueryRow recipe)
            {
                string property = grid.Columns[column].DataPropertyName;
                if (property == nameof(RecipeQueryRow.FirstName)) english = recipe.FirstId;
                else if (property == nameof(RecipeQueryRow.SecondName)) english = recipe.SecondId;
                else return;
            }
            else return;
            try { copy(english); footer.Text = "已复制英文：" + english; footer.ForeColor = accent; }
            catch (System.Runtime.InteropServices.ExternalException) { footer.Text = "剪贴板暂时被占用，请再点击一次。"; }
        }
        public void SearchForTest(string query, bool allWords) { ownedOnly.Checked = !allWords; search.Text = query; BindWords(); }
        public void CopyFirstForTest() => CopyRow(0);
        private void ChooseGameFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = "选择包含 Am I Nima.exe 的游戏文件夹", SelectedPath = settings.GameDir })
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    if (!GameDiscovery.IsGame(dialog.SelectedPath)) { MessageBox.Show(this, "请选择同时包含 Am I Nima.exe 和 Am I Nima_Data 的文件夹。"); return; }
                    settings.GameDir = dialog.SelectedPath; SaveSettings(); _ = LoadGameData();
                }
        }
        private void ChooseSaveFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = "选择包含 save_*.es3 的存档文件夹", SelectedPath = settings.SaveDir })
                if (dialog.ShowDialog(this) == DialogResult.OK) { settings.SaveDir = dialog.SelectedPath; monitor.SaveDirectory = settings.SaveDir; selectedSave = null; SaveSettings(); RefreshProgress(true); }
        }
        private void InstallBridge()
        {
            try { BridgeInstaller.Install(settings.GameDir); footer.ForeColor = accent; footer.Text = "实时同步已启用，下次从 Steam 启动游戏并读档后自动连接。"; }
            catch (UnauthorizedAccessException) { MessageBox.Show(this, "系统拒绝写入实时组件。请关闭游戏，将完整版发布包的“实时组件”目录内容复制到游戏目录，然后再点击“启用实时同步”。", "实时同步", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception ex) { MessageBox.Show(this, Privacy.SafeError(ex), "实时同步", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }
        private async Task LoadGameData()
        {
            if (loadingData) return;
            if (!GameDiscovery.IsGame(settings.GameDir)) { status.Text = "未找到游戏，请点击“游戏文件夹”。不需要安装 Python 或下载词库。"; return; }
            loadingData = true; status.Text = "正在读取本地游戏词库，首次读取可能需要几秒…";
            try
            {
                string gameDir = settings.GameDir;
                var database = await Task.Run(() => GameDataImporter.Load(gameDir));
                if (IsDisposed) return;
                monitor.SetDatabase(database); SaveSettings(); RefreshProgress(true);
                if (progress.Owned.Count == 0) ownedOnly.Checked = false;
                if (mode == QueryMode.Discovery && CurrentWord != null && grid.Rows.Count > 0)
                    footer.Text = "本地词库已载入 · " + database.Rules.Count + " 条规则 · 点击搭配行复制英文";
            }
            catch (Exception ex) { if (!IsDisposed) { status.Text = "无法读取词库：" + Privacy.SafeError(ex); status.ForeColor = Color.Salmon; } }
            finally { loadingData = false; }
        }
        private static DesktopSettings LoadSettings(bool testMode)
        {
            if (!testMode) try { string file = Path.Combine(SharedPaths.Folder, "settings.json"); if (File.Exists(file)) return JsonConvert.DeserializeObject<DesktopSettings>(File.ReadAllText(file)) ?? new DesktopSettings(); } catch { }
            return new DesktopSettings();
        }
        private void SaveSettings()
        {
            if (testMode) return;
            try { Directory.CreateDirectory(SharedPaths.Folder); File.WriteAllText(Path.Combine(SharedPaths.Folder, "settings.json"), JsonConvert.SerializeObject(settings)); } catch (IOException) { }
        }
    }
}
