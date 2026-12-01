using System;
using System.Drawing;
using System.Windows.Forms;

namespace NimaHelper
{
    public sealed partial class MainForm
    {
        private enum QueryMode { Discovery, Combination, Source }
        private QueryMode mode;
        private Label searchCaption;
        private readonly Label secondCaption = new Label();
        private readonly TextBox secondSearch = new TextBox();

        private Control BuildModeSelector()
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            AddMode(bar, QueryMode.Discovery, "待发现搭配");
            AddMode(bar, QueryMode.Combination, "合成查询");
            AddMode(bar, QueryMode.Source, "来源查询");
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
                mode = value;
                grid.DataSource = null;
                ConfigureColumns();
                bool discovery = mode == QueryMode.Discovery;
                ownedOnly.Visible = reveal.Visible = discovery;
                secondCaption.Visible = secondSearch.Visible = mode == QueryMode.Combination;
                searchCaption.Text = discovery ? "搜索中文 / English" :
                    mode == QueryMode.Source ? "目标词（中文 / English）" : "第一个词（中文 / English）";
                BindWords();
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
        }

        private void ConfigureColumns()
        {
            grid.Columns.Clear();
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
            bool source = mode == QueryMode.Source;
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
            bool source = mode == QueryMode.Source;
            var rows = source ? QueryEngine.Sources(progress, selected) :
                QueryEngine.Combinations(progress, selected, secondSearch.Text);
            grid.DataSource = rows;
            string name = RecipeQueryRow.DisplayName(progress.Database, selected);
            heading.Text = name + "   ·   " + rows.Count + (source ? " 组来源" : " 条配方结果");
            if (rows.Count > 0)
                footer.Text = source ? "材料齐全的配方优先显示。点击材料词名复制英文。" : "点击搭配词或合成结果可复制对应的英文词名。";
            else if (source)
                footer.Text = "游戏组合表中没有这个词的合成来源。";
            else
                footer.Text = string.IsNullOrWhiteSpace(secondSearch.Text) ? "游戏组合表中没有以这个词为材料的配方。" : "没有匹配这两个词的配方。清空第二个词可查看全部搭配。";
        }
    }
}
