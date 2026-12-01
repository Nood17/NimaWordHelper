using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace NimaHelper
{
    public sealed partial class MainForm
    {
        private enum QueryMode { Discovery, Combination, Source, Craftable, Undiscovered }
        private QueryMode mode;
        private Label searchCaption;
        private readonly Label secondCaption = new Label();
        private readonly TextBox secondSearch = new TextBox();
        private readonly Button recipeSources = new Button { Name = "recipeSources" };
        private readonly Button storySources = new Button { Name = "storySources" };
        private readonly CheckBox includeUnconfirmed = new CheckBox { Name = "includeUnconfirmed" };
        private bool storyView;
        private string sourceWord;
        private Dictionary<string, List<RecipeQueryRow>> craftableWords;
        private HashSet<string> knownUncollected;
        private readonly Dictionary<QueryMode, string> searchHistory = new Dictionary<QueryMode, string>();
        private bool ShowsSources => mode == QueryMode.Source || mode == QueryMode.Undiscovered;

        private static QueryMode SearchGroup(QueryMode value) =>
            value == QueryMode.Craftable || value == QueryMode.Undiscovered ? value : QueryMode.Discovery;

        private Control BuildModeSelector()
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            AddMode(bar, QueryMode.Discovery, "待发现搭配");
            AddMode(bar, QueryMode.Combination, "合成查询");
            AddMode(bar, QueryMode.Source, "来源查询");
            AddMode(bar, QueryMode.Craftable, "可合成新词");
            AddMode(bar, QueryMode.Undiscovered, "未发现新词");
            return bar;
        }

        private void AddMode(FlowLayoutPanel bar, QueryMode value, string caption)
        {
            var tab = new RadioButton {
                Name = "mode" + value, Text = caption, Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(124, 34), Margin = new Padding(0, 3, 6, 0),
                BackColor = card, ForeColor = foreground, Checked = value == mode
            };
            tab.FlatAppearance.CheckedBackColor = Color.FromArgb(42, 78, 76);
            tab.FlatAppearance.BorderColor = Color.FromArgb(57, 82, 85);
            tab.CheckedChanged += (_, __) =>
            {
                if (!tab.Checked) return;
                searchHistory[SearchGroup(mode)] = search.Text;
                mode = value;
                grid.DataSource = null;
                ConfigureColumns();
                bool discovery = mode == QueryMode.Discovery;
                ownedOnly.Visible = reveal.Visible = discovery;
                secondCaption.Visible = secondSearch.Visible = mode == QueryMode.Combination;
                recipeSources.Visible = storySources.Visible = ShowsSources;
                includeUnconfirmed.Visible = mode == QueryMode.Undiscovered;
                searchCaption.Text = mode switch
                {
                    QueryMode.Craftable => "搜索可合成的新词",
                    QueryMode.Undiscovered => "搜索未发现的新词",
                    QueryMode.Combination => "第一个词（中文 / English）",
                    QueryMode.Source => "目标词（中文 / English）",
                    _ => "搜索中文 / English"
                };
                string query = searchHistory.TryGetValue(SearchGroup(mode), out var previousQuery) ? previousQuery : "";
                if (search.Text == query) BindWords();
                else search.Text = query;
            };
            bar.Controls.Add(tab);
        }

        private void AddRecipeSearchControls(FlowLayoutPanel options)
        {
            secondCaption.Text = "第二个词（可留空）";
            secondCaption.AutoSize = true;
            secondCaption.Margin = new Padding(0, 5, 8, 0);
            secondCaption.ForeColor = muted;
            secondSearch.Name = "secondWord";
            secondSearch.AccessibleName = "第二个词（中文或英文）";
            secondSearch.Width = 220;
            secondSearch.BorderStyle = BorderStyle.FixedSingle;
            secondSearch.BackColor = card;
            secondSearch.ForeColor = foreground;
            secondSearch.TextChanged += (_, __) => { if (mode == QueryMode.Combination) BindResults(); };
            secondCaption.Visible = secondSearch.Visible = false;
            options.Controls.Add(secondCaption);
            options.Controls.Add(secondSearch);
            foreach (var button in new[] { recipeSources, storySources })
            {
                button.AutoSize = true;
                button.Margin = new Padding(0, 0, 8, 0);
                button.FlatStyle = FlatStyle.Flat;
                button.ForeColor = foreground;
                button.FlatAppearance.BorderColor = muted;
                button.Visible = false;
                button.Click += (_, __) => { storyView = button == storySources; BindResults(); };
                options.Controls.Add(button);
            }
            includeUnconfirmed.Text = "包含来源未确认的词";
            includeUnconfirmed.AutoSize = true;
            includeUnconfirmed.ForeColor = muted;
            includeUnconfirmed.Margin = new Padding(8, 5, 0, 0);
            includeUnconfirmed.Visible = false;
            includeUnconfirmed.CheckedChanged += (_, __) => BindWords();
            options.Controls.Add(includeUnconfirmed);
            SetSourceCounts(0, 0);
        }

        private void SetSourceCounts(int recipes, int stories)
        {
            recipeSources.Text = "合成配方 (" + recipes + ")";
            storySources.Text = "剧情与事件 (" + stories + ")";
            recipeSources.Enabled = recipes > 0;
            storySources.Enabled = stories > 0;
            recipeSources.BackColor = storyView ? card : Color.FromArgb(42, 78, 76);
            storySources.BackColor = storyView ? Color.FromArgb(42, 78, 76) : card;
        }

        private void ConfigureColumns()
        {
            grid.Columns.Clear();
            bool story = ShowsSources && storyView;
            grid.DefaultCellStyle.WrapMode = story ? DataGridViewTriState.True : DataGridViewTriState.False;
            grid.AutoSizeRowsMode = story ? DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders : DataGridViewAutoSizeRowsMode.None;
            if (story)
            {
                grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
                AddColumn(nameof(StorySource.Chapter), "章节", 16);
                AddColumn(nameof(StorySource.Location), "场景", 23);
                AddColumn(nameof(StorySource.Condition), "获取条件", 61);
                return;
            }
            if (mode == QueryMode.Discovery)
            {
                grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                AddColumn(nameof(PartnerRow.Chinese), "搭配词", 32);
                AddColumn(nameof(PartnerRow.English), "英文（点击复制）", 46);
                AddColumn(nameof(PartnerRow.Availability), "状态", 22);
                AddColumn(nameof(PartnerRow.Result), "合成结果", 70);
                grid.Columns[nameof(PartnerRow.Result)].Visible = reveal.Checked;
                return;
            }
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            if (mode == QueryMode.Craftable)
            {
                AddColumn(nameof(RecipeQueryRow.FirstName), "材料一（点击复制英文）", 50);
                AddColumn(nameof(RecipeQueryRow.SecondName), "材料二（点击复制英文）", 50);
                return;
            }
            bool source = ShowsSources;
            AddColumn(nameof(RecipeQueryRow.FirstName), source ? "材料一" : "搭配词", 35);
            AddColumn(nameof(RecipeQueryRow.FirstStatus), "状态", 15);
            AddColumn(nameof(RecipeQueryRow.SecondName), source ? "材料二" : "合成结果", 35);
            AddColumn(nameof(RecipeQueryRow.SecondStatus), "状态", 15);
        }

        private void AddColumn(string property, string caption, int weight)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn {
                Name = property, DataPropertyName = property, HeaderText = caption,
                FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }

        private void BindRecipes(string selected)
        {
            footer.ForeColor = muted;
            bool source = ShowsSources;
            var rows = source ? QueryEngine.Sources(progress, selected) :
                QueryEngine.Combinations(progress, selected, secondSearch.Text);
            string name = RecipeQueryRow.DisplayName(progress.Database, selected);
            if (source)
            {
                if (!progress.Database.StorySources.TryGetValue(selected, out var stories)) stories = new List<StorySource>();
                if (sourceWord != selected || (storyView ? stories.Count == 0 : rows.Count == 0))
                    storyView = rows.Count == 0 && stories.Count > 0;
                sourceWord = selected;
                SetSourceCounts(rows.Count, stories.Count);
                if (grid.Columns.Contains(nameof(StorySource.Chapter)) != storyView) ConfigureColumns();
                if (storyView)
                {
                    grid.DataSource = stories.OrderBy(r => r.Chapter, StringComparer.Ordinal).ThenBy(r => r.Location, StringComparer.Ordinal).ToList();
                    heading.Text = name + "   ·   " + stories.Count + " 条剧情与事件来源";
                    footer.Text = "同一个词可能有多种获取途径。每行是一条独立记录。";
                    return;
                }
            }
            grid.DataSource = rows;
            heading.Text = name + "   ·   " + rows.Count + (source ? " 组来源" : " 条配方结果");
            if (mode == QueryMode.Undiscovered && !knownUncollected.Contains(selected))
                footer.Text = "目前尚未确认这个词的完整获取途径。";
            else if (rows.Count > 0)
                footer.Text = source ? "材料齐全的配方优先显示。点击材料词名复制英文。" : "点击搭配词或合成结果可复制对应的英文词名。";
            else if (source)
                footer.Text = "当前游戏数据中未找到这个词的配方或可确认的剧情、事件获取记录。";
            else
                footer.Text = string.IsNullOrWhiteSpace(secondSearch.Text) ? "游戏组合表中没有以这个词为材料的配方。" : "没有匹配这两个词的配方。清空第二个词可查看全部搭配。";
        }

        private void BindCraftable(string selected)
        {
            footer.ForeColor = muted;
            if (selected != null && craftableWords.TryGetValue(selected, out var recipes))
            {
                grid.DataSource = recipes;
                heading.Text = RecipeQueryRow.DisplayName(progress.Database, selected) + "   ·   " + recipes.Count + " 组可用配方";
                footer.Text = progress.IsLive ? "词库变化时自动刷新。" : "当前存档更新后自动刷新。";
                return;
            }

            if (progress.Database.Rules.Count == 0)
                heading.Text = "请先选择游戏文件夹以载入词库";
            else if (!progress.HasInventory)
                heading.Text = "选取存档或连接游戏后查看";
            else
                heading.Text = craftableWords.Count == 0 ? "当前材料合不出未收集的词" : "没有匹配的新词";
            footer.Text = "";
        }
    }
}
