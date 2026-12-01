using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace NimaHelper
{
    public static class InkWordSources
    {
        private sealed class Block
        {
            public Block Parent;
            public string Key, Path, Guard;
            public JArray Code;
        }

        public static void Read(GameDatabase db, string json)
        {
            var root = JObject.Parse(json.TrimStart('\uFEFF'))["root"] as JArray;
            if (!(root?.Last is JObject knots)) return;
            var blocks = new Dictionary<string, Block>(StringComparer.Ordinal);
            foreach (var knot in knots.Properties())
                if (knot.Value is JArray code && knot.Name != "global decl" && knot.Name != "Reset" && knot.Name != "addToBrain")
                    Collect(blocks, null, knot.Name, code, null, db);

            var entries = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var b in blocks.Values)
                for (int i = 0; i < b.Code.Count; i++)
                {
                    string target = Property(b.Code[i], "*");
                    if (target == null || !blocks.TryGetValue(Resolve(b, target), out var body)) continue;
                    int start = i - 1;
                    while (start >= 0 && Text(b.Code[start]) != "ev") start--;
                    int captionStart = start + 2;
                    string caption = captionStart < i && Text(b.Code[start+1]) == "str" ? Literal(b.Code[captionStart]) : null;
                    int endString = captionStart;
                    while (endString < i && Text(b.Code[endString]) != "/str") endString++;
                    string gate = endString < i ? Expression(b.Code, endString + 1, i - 1, db) : null;
                    string step = Join(gate, string.IsNullOrWhiteSpace(caption) ? null : "选择" + Quote(Clean(caption)));
                    if (string.IsNullOrEmpty(step)) continue;
                    AddEntry(entries, body.Path, step);
                    // A compiled choice frequently consists only of a divert to a named branch.
                    string jump = Property(body.Code.First, "->");
                    if (jump != null && Property(body.Code.First, "c") == null)
                        AddEntry(entries, Resolve(body, jump), step);
                }
            // Conditional diverts may enter named siblings whose bodies no longer contain the test.
            foreach (var b in blocks.Values.Where(block => block.Key == "b" && block.Parent?.Guard != null))
            {
                var first = b.Code.FirstOrDefault(t => Text(t) != "\n" && Literal(t) != "");
                string jump = Property(first, "->");
                if (jump == null || Property(first, "c") != null) continue;
                string target = Resolve(b, jump);
                if (blocks.TryGetValue(target, out var dest) && dest.Parent == b.Parent.Parent && char.IsLetter(dest.Key[0]))
                    AddEntry(entries, target, b.Parent.Guard);
            }

            foreach (var b in blocks.Values)
            {
                for (int i = 0; i < b.Code.Count; i++)
                {
                    string call = Property(b.Code[i], "f()"), variable = Property(b.Code[i], "VAR=");
                    if (call != "addToBrain" && call != "addEvent" && variable != "create" && variable != "event" && variable != "addScrap") continue;
                    int end = i - 1;
                    if (end >= 0 && Text(b.Code[end]) == "/ev") end--;
                    string literal = end >= 2 && Text(b.Code[end]) == "/str" && Text(b.Code[end-2]) == "str" ? Literal(b.Code[end-1]) : null;
                    IEnumerable<string> words;
                    bool scrap = variable == "addScrap";
                    if (scrap && end >= 0 && b.Code[end].Type == JTokenType.Integer && (int)b.Code[end] >= 0 && (int)b.Code[end] < 4)
                        words = new[] { "Desolation" };
                    else if (literal == null) continue;
                    else if (call == "addToBrain" || variable == "create") words = literal.Split(',');
                    else if (call == "addEvent" || variable == "event")
                        words = literal.Split(';').Select(e => e.Trim().Split(','))
                            .Where(parts => parts.Length == 3 && parts[0] == "AddToBrainDelay" && int.TryParse(parts[2], out _)).Select(parts => parts[1]);
                    else continue;
                    var rewards = words.Where(w => !string.IsNullOrWhiteSpace(w)).Distinct().ToArray();
                    if (rewards.Length == 0) continue;
                    foreach (var source in Describe(b, i, scrap, entries))
                        foreach (var word in rewards) db.AddSource(word, source);
                }
            }
        }

        private static void Collect(Dictionary<string, Block> blocks, Block parent, string key, JArray code, string guard, GameDatabase db)
        {
            var b = new Block { Parent = parent, Key = key, Code = code, Guard = guard, Path = parent == null ? key : parent.Path + "." + key };
            blocks.Add(b.Path, b);
            var choices = new HashSet<string>(code.OfType<JObject>().Select(t => (string)t["*"]).Where(t => t != null)
                .Select(t => t.Split('.').Last()), StringComparer.Ordinal);
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i] is JArray child)
                {
                    string test = null;
                    if (i > 0 && Text(code[i-1]) == "/ev" && Property(child.First, "c") == "True")
                    {
                        int start = i - 2;
                        while (start >= 0 && Text(code[start]) != "ev") start--;
                        test = Expression(code, start + 1, i - 1, db);
                    }
                    else if (i > 0 && code[i-1] is JArray prior && Property(prior.First, "c") == "True" &&
                        Property(child.First, "->") == ".^.b" && Property(child.First, "c") == null &&
                        blocks.TryGetValue(b.Path + "." + (i-1), out var previous) && previous.Guard != null)
                        test = "未满足条件「" + previous.Guard + "」";
                    Collect(blocks, b, i.ToString(), child, test, db);
                }
                else if (code[i] is JObject named)
                    foreach (var p in named.Properties())
                    {
                        if (!(p.Value is JArray nested)) continue;
                        // Ink keeps unreferenced choice bodies, including development shortcuts.
                        if (p.Name.StartsWith("c-", StringComparison.Ordinal) && !choices.Contains(p.Name)) continue;
                        Collect(blocks, b, p.Name, nested, null, db);
                    }
            }
        }

        private static string Resolve(Block b, string path)
        {
            if (!path.StartsWith(".", StringComparison.Ordinal)) return path;
            var parts = b.Path.Split('.').ToList();
            parts.Add(""); // Ink resolves relative paths from the instruction.
            foreach (var part in path.Substring(1).Split('.'))
                if (part == "^") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); }
                else parts.Add(part);
            return string.Join(".", parts);
        }

        private static void AddEntry(Dictionary<string, List<string>> entries, string path, string step)
        {
            if (!entries.TryGetValue(path, out var list)) entries[path] = list = new List<string>();
            if (!list.Contains(step)) list.Add(step);
        }

        private static IEnumerable<StorySource> Describe(Block b, int i, bool scrap, Dictionary<string, List<string>> entries)
        {
            var chain = new List<Block>();
            for (var n = b; n != null; n = n.Parent) chain.Add(n);
            chain.Reverse();
            string knot = chain[0].Key, chapter = StoryPlaces.Chapter(knot), scene = StoryPlaces.Scene(knot);
            string branch = chain.Skip(1).Select(n => n.Key).FirstOrDefault(k => char.IsLetter(k[0]) && k != "b" && !k.StartsWith("c-"));
            var guards = chain.Where(n => !string.IsNullOrEmpty(n.Guard)).Select(n => n.Guard).ToList();
            string action = null;
            if (branch != null && StoryPlaces.IsExploration(knot))
                action = "检查" + StoryPlaces.ObjectName(knot, branch);
            else if (knot.EndsWith("Memory", StringComparison.Ordinal))
                action = "播放对应的记忆录像";
            else if (knot == "ParasiteBranchLite")
                action = "解锁地堡后进入怪物结局，推进寄生分支";
            if (scrap) action = "在" + (branch == "Scrap" ? "衣物口袋" : scene) + "拾取报纸碎片";

            var alternatives = chain.AsEnumerable().Reverse().Select(n => entries.TryGetValue(n.Path, out var options) ? options : null).FirstOrDefault(x => x != null);
            string cue = null;
            if (alternatives == null && (action == null || knot == "ParasiteBranchLite"))
                cue = Narrative(b.Code, i);
            if (alternatives == null && action == null && branch != null)
                scene += " · " + StoryPlaces.Name(branch);
            foreach (var choice in alternatives ?? new List<string> { null })
            {
                string step = Join(action, choice, string.Join("，", guards));
                if (cue != null) step = Join(step, "推进剧情至" + Quote(cue));
                yield return new StorySource { Chapter = chapter, Location = scene, Condition = string.IsNullOrEmpty(step) ? "推进本段剧情时自动获得" : step };
            }
        }

        private static string Narrative(JArray code, int position)
        {
            // Only visible Ink text outside evaluation and tag blocks can be a narrative cue.
            bool evaluation = false, tag = false;
            string before = null, after = null;
            for (int i = 0; i < code.Count; i++)
            {
                string token = Text(code[i]);
                if (token == "ev") evaluation = true;
                if (token == "/ev") evaluation = false;
                if (token == "#") tag = true;
                if (token == "/#") tag = false;
                if (evaluation || tag || Literal(code[i]) == null) continue;
                string line = Clean(Literal(code[i]));
                if (line.Length < 2 || !line.Any(char.IsLetter)) continue;
                if (i < position) before = line;
                else { after = line; break; }
            }
            string cue = before ?? after;
            return cue?.Length > 75 ? cue.Substring(0, 74) + "…" : cue;
        }

        // Decode the postfix predicates used by conditional Ink choices and subcontainers.
        private static string Expression(JArray code, int start, int end, GameDatabase db)
        {
            var stack = new Stack<string>();
            for (int i = start; i < end; i++)
            {
                var t = code[i];
                string op = Text(t);
                if (op == "str" && i + 2 < end && Text(code[i+2]) == "/str")
                {
                    string value = Literal(code[i+1]);
                    if (value == null) return null;
                    stack.Push(db.Label(value)); i += 2;
                }
                else if (Property(t, "VAR?") is string variable) stack.Push(variable);
                else if (Property(t, "CNT?") != null) stack.Push("访问次数");
                else if (t.Type == JTokenType.Integer || t.Type == JTokenType.Boolean) stack.Push(t.ToString());
                else if (op == "!" && stack.Count >= 1) stack.Push("非（" + stack.Pop() + "）");
                else if (stack.Count >= 2 && new[] { "?", "!?", "==", "!=", ">=", "<=", ">", "<", "||", "&&", "+", "-" }.Contains(op))
                {
                    string rhs = stack.Pop(), lhs = stack.Pop();
                    if (lhs == "brainspace" && (op == "?" || op == "==")) stack.Push("输入「" + rhs + "」");
                    else if (lhs == "WordLocks" && op == "?")
                        stack.Push("已解锁「" + string.Join("／", rhs.Trim('-', ',').Split('/').Select(db.Label)) + "」选项组");
                    else if (lhs == "NewsScraps" && op == "!?") stack.Push("尚未收集此碎片");
                    else if (lhs == "trustSum" && op == ">=") stack.Push("信任总分达到 " + rhs);
                    else if (lhs == "访问次数" && rhs == "2" && op == "<") stack.Push("首次检查");
                    else if (op == "==" && (rhs == "True" || rhs == "False")) stack.Push((rhs == "False" ? "非（" : "") + Flag(lhs) + (rhs == "False" ? "）" : ""));
                    else if (lhs == "day") stack.Push("章节 " + op + " " + rhs);
                    else
                    {
                        string symbol = op == "||" ? " 或 " : op == "&&" ? " 且 " : op == "?" ? " 包含 " : op == "!?" ? " 未包含 " : " " + op + " ";
                        if (op == "&&" && lhs.Contains(" 或 ")) lhs = "（" + lhs + "）";
                        if (op == "&&" && rhs.Contains(" 或 ")) rhs = "（" + rhs + "）";
                        stack.Push(lhs + symbol + rhs);
                    }
                }
                else return null;
            }
            if (stack.Count != 1) return null;
            string condition = stack.Pop();
            if (condition == "True") return null;
            if (condition.EndsWith("Watched", StringComparison.Ordinal)) return "已观看 " + condition.Substring(0, condition.Length - 7) + " 录像";
            return Flag(condition);
        }

        private static string Flag(string value) => value == "roachDead" ? "蟑螂已死" : value == "bunkerUnlocked" ? "已解锁地堡" : value;
        private static string Quote(string text) => text.StartsWith("「") && text.EndsWith("」") ? text : "「" + text + "」";
        private static string Property(JToken token, string name) => (token as JObject)?[name]?.ToString();
        private static string Text(JToken token) => token?.Type == JTokenType.String ? (string)token : null;
        private static string Literal(JToken token) => Text(token)?.StartsWith("^", StringComparison.Ordinal) == true ? Text(token).Substring(1).Trim() : null;
        private static string Clean(string text) => Regex.Replace(text, "<[^>]*>", "").Trim();
        private static string Join(params string[] parts) => string.Join("，", parts.Where(s => !string.IsNullOrWhiteSpace(s)));
    }
}
