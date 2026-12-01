using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json;
using NimaHelper;

internal static class Tests
{
    [STAThread]
    private static int Main(string[] args)
    {
        string work = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(Path.GetTempPath(), "nima-public-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var checks = new List<string>();
        Action<bool, string> check = (ok, label) => { if (!ok) throw new Exception(label); checks.Add(label); };
        try
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var db = new GameDatabase {
                Rules = new List<Recipe> {
                    new Recipe { A = "Water", B = "Fire", Results = new[] { "Steam" } },
                    new Recipe { A = "Water", B = "Earth", Results = new[] { "Mud", "Life" } },
                    new Recipe { A = "Water", B = "Water", Results = new[] { "Lake" } },
                    new Recipe { A = "Wind", B = "Earth", Results = new[] { "Dust" } }
                }, Labels = new Dictionary<string,string> { ["Water"]="水",["Fire"]="火",["Steam"]="蒸汽",["Earth"]="土",["Mud"]="泥",["Life"]="生命",["Lake"]="湖",["Wind"]="风",["Dust"]="尘" }
            };
            string saves = Path.Combine(work, "synthetic-saves"); Directory.CreateDirectory(saves);
            Action<string, string[], long> writeSave = (name, owned, ticks) => File.WriteAllText(Path.Combine(saves, name), "{\"ConversationLog\":{\"value\":\"synthetic \\“ dialogue\"},\"HeaderData\":{\"value\":{\"SaveDateTime\":{\"ticks\":" + ticks + "}}},\"WordBank\":{\"value\":" + JsonConvert.SerializeObject(owned.Select(w => new { word=w })) + "}}");
            writeSave("save_1.es3", new[] { "Water", "Fire" }, 100);
            writeSave("save_2.es3", new[] { "Water", "Fire", "Earth", "Steam" }, 200);
            var monitor = new ProgressMonitor(db, false) { SaveDirectory = saves };
            var state = monitor.Poll(Path.Combine(saves, "save_2.es3"));
            check(state.Owned.Count == 4, "Read only the synthetic fixture, including malformed unrelated dialogue");
            check(WordSearch.Match(db.Words, " 水 ", db.Label).SequenceEqual(new[] { "Water" }), "Chinese query");
            check(WordSearch.Match(db.Words, "ｗＡｔｅｒ", db.Label).SequenceEqual(new[] { "Water" }), "Case and width independent query");
            var names = new GameDatabase { Rules = db.Rules, Labels = new Dictionary<string,string> {
                ["Water"]="水", ["WATER"]="水", ["Beacon"]="灯标", ["???"]="？？？", ["Riddle"]="◇"
            }};
            check(WordSearch.Match(names.Words,"灯标",names.Label).SequenceEqual(new[]{"Beacon"}), "Search a translated keyword absent from recipes and inventory");
            check(QueryEngine.Find(names,state,"Beacon",false).Count==0, "Catalogue-only keywords add no synthetic recipes");
            check(WordSearch.Match(names.Words,"？？？",names.Label).Single()=="???" && WordSearch.Match(names.Words,"◇",names.Label).Single()=="Riddle", "Punctuation-only identifiers and labels");
            check(WordSearch.Match(names.Words,"WATER",names.Label).Single()=="WATER", "Exact case distinguishes similar English IDs");
            check(WordSearch.Match(names.Words,"水",names.Label).Count==2, "Shared translated names retain both English IDs");
            check(WordSearch.SourceWords(",Known,Quiet\r\nKnown,,\r\nQuiet,,").Distinct().SequenceEqual(new[]{"Known","Quiet"}), "Matrix headings with empty recipe cells remain catalogue candidates");
            var rows = QueryEngine.Find(db, state, "Water", true);
            check(rows.Any(r=>r.English=="Earth") && rows.Any(r=>r.English=="Water"), "Available and self combinations");
            check(rows.All(r=>r.English!="Fire"), "Collected result excludes its pair");
            state.Owned.Add("Mud");
            check(QueryEngine.Find(db,state,"Water",true).Any(r=>r.English=="Earth"), "Multi-result pair remains until all results are collected");
            state.Owned.Add("Life");
            check(QueryEngine.Find(db,state,"Water",true).All(r=>r.English!="Earth"), "All collected results remove the pair");
            state.EligibleIds = new HashSet<string> { db.Rules[0].Id };
            check(QueryEngine.Find(db,state,"Water",false).Single().English=="Fire", "Native eligibility takes precedence");
            state.EligibleIds.Clear(); check(QueryEngine.Find(db,state,"Water",false).Count==0, "Empty native eligibility stays empty");
            var lookup = new ProgressState { Database = db, Owned = state.Owned, EligibleIds = state.EligibleIds };
            // Miniature compiled Ink story. Includes unreachable test content, an input guard,
            // a direct grant, a delayed grant and a collectible, all independent of game data.
            InkWordSources.Read(db, @"{'root':[{ 'MEMORY2':[
                'ev','str','^Ask about clouds','/str',{'VAR?':'brainspace'},'str','^Water','/str','?','/ev',{'*':'.^.c-0'},
                {'c-0':[{'->':'MEMORY2.Cloud'}], 'c-7':['ev','str','^DebugOnly','/str',{'f()':'addToBrain'}],
                 'Cloud':['^Just talking about MentionOnly','ev','str','^Beacon,Steam, Beacon','/str',{'f()':'addToBrain'},
                 'ev','str','^ClearBrain; AddToBrainDelay,Delayed,2','/str','/ev',{'VAR=':'event'}]}],
                'exploreMirror': [{'Paper':['ev',0,'/ev',{'VAR=':'addScrap'}]}],
                'intro':['ev','str','^Initial','/str','/ev',{'VAR=':'create'}],
                'global decl':['ev','str','^Unused','/str','/ev',{'VAR=':'create'}] }]}");
            var beacon=db.StorySources["Beacon"].Single();
            check(beacon.Chapter=="第2章" && beacon.Condition.Contains("输入「水」") && beacon.Condition.Contains("Ask about clouds"),
                "Resolve a compiled choice to its reward branch, including its input predicate");
            check(db.StorySources["Delayed"].Single().Location==beacon.Location && db.StorySources["Initial"].Single().Chapter=="第1章",
                "Read delayed events and direct word grants");
            check(db.StorySources["Desolation"].Single().Condition.Contains("碎片") && !db.Words.Contains("MentionOnly") &&
                !db.Words.Contains("DebugOnly") && !db.Words.Contains("Unused"), "Only playable acquisition sites enter the search catalogue");
            check(QueryEngine.Sources(lookup,"Beacon").Count==0 && WordSearch.Match(db.Words,"Beacon",db.Label).Single()=="Beacon",
                "Search a story-only word with no translation, recipe, or inventory entry");
            var oldBridge=JsonConvert.DeserializeObject<GameDatabase>("{\"Rules\":[],\"Labels\":{}}");
            var fromLive=typeof(ProgressMonitor).GetMethod("FromLive",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var liveSources=(ProgressState)fromLive.Invoke(monitor,new object[]{new LiveState{Database=oldBridge}});
            check(liveSources.Database.StorySources["Beacon"].Single().Condition==beacon.Condition,"Older live bridges retain local story sources");
            check(QueryEngine.Combinations(lookup,"Fire","水").Single().SecondId=="Steam", "A collected result is listed with reversed bilingual inputs");
            var twoResults = QueryEngine.Combinations(lookup,"Water","Earth");
            check(twoResults.Select(x=>x.SecondId).SequenceEqual(new[]{"Mud","Life"}), "A pair exposes every output");
            check(QueryEngine.Combinations(lookup,"Water","").Count==4 && QueryEngine.Combinations(lookup,"Water","无此词").Count==0, "Optional partner or unmatched partner");
            check(QueryEngine.Combinations(lookup,"Water","Water").Single().SecondId=="Lake", "Same word in both slots");
            check(QueryEngine.Sources(lookup,"Life").Single().SecondId=="Earth" && QueryEngine.Sources(lookup,"Lake").Single().FirstId=="Water", "Reverse lookup includes secondary outputs and self pairs");
            check(QueryEngine.Sources(lookup,"Earth").Count==0,"Keyword with no recipe source");
            var repeated = new GameDatabase { Rules = new List<Recipe>(db.Rules) {
                new Recipe { A="Earth", B="Water", Results=new[]{"Life"} },
                new Recipe { A="Wind", B="Fire", Results=new[]{"Life"} }
            }, Labels=db.Labels };
            var recipeState = new ProgressState { Database=repeated, Owned=new HashSet<string>{"Water","Earth"} };
            var routes=QueryEngine.Sources(recipeState,"Life");
            check(routes.Count==2 && routes[0].FirstId=="Water" && routes[0].SecondStatus=="已拥有", "Distinct sources rank owned ingredients first");
            check(QueryEngine.Combinations(recipeState,"Water","Earth").Count==2, "Mirrored rows do not duplicate outputs");
            recipeState.HasInventory=false;
            check(QueryEngine.Sources(recipeState,"Life")[0].FirstStatus=="未知","Catalogue works without an inventory");
            var craftState = new ProgressState { Database = repeated, Owned = new HashSet<string> { "Water", "Fire", "Earth", "Steam", "Mud" } };
            var ready = QueryEngine.CraftableNewWords(craftState);
            check(ready.Keys.OrderBy(w => w, StringComparer.Ordinal).SequenceEqual(new[] { "Lake", "Life" }) && ready["Life"].Count == 1,
                "Craftable list includes same-word and multi-output recipes, excludes owned results, missing ingredients and mirrored duplicates");
            craftState.Owned.Add("Wind");
            check(QueryEngine.CraftableNewWords(craftState)["Life"].Count == 2, "Each new word lists all available ingredient pairs");
            craftState.EligibleIds = new HashSet<string> { repeated.Rules[1].Id };
            check(QueryEngine.CraftableNewWords(craftState).Single().Key == "Life", "Craftable list respects live eligibility");
            craftState.HasInventory = false;
            check(QueryEngine.CraftableNewWords(craftState).Count == 0, "Craftable list requires progress data");
            var remainingDb = new GameDatabase { Rules = new List<Recipe> {
                new Recipe { A = "A", B = "B", Results = new[] { "Second" } },
                new Recipe { A = "Seed", B = "Seed", Results = new[] { "A", "B", " " } },
                new Recipe { A = "Missing", B = "Seed", Results = new[] { "Blocked" } },
                new Recipe { A = "Cycle", B = "Seed", Results = new[] { "Cycle" } }
            }};
            remainingDb.AddSource("Seed", new StorySource { Chapter = "Day 1", Location = "Room", Condition = "Open a box" });
            var remainingState = new ProgressState { Database = remainingDb, EligibleIds = new HashSet<string>() };
            check(QueryEngine.KnownUncollectedWords(remainingState).SetEquals(new[] { "Seed", "A", "B", "Second" }),
                "Undiscovered list follows multi-step recipes and story grants without admitting cycles with missing ingredients");
            remainingState.HasInventory = false;
            check(QueryEngine.KnownUncollectedWords(remainingState).Count == 0, "Unknown progress is not an empty collection");
            DateTime now=DateTime.UtcNow; var live=new LiveState { ProcessId=7,ProcessStartedUtcTicks=100 }; var hb=new LiveHeartbeat { ProcessId=7,ProcessStartedUtcTicks=100,UtcTicks=now.Ticks };
            check(ProgressMonitor.IsFresh(live,hb,now,(_,__)=>true), "Fresh session");
            check(!ProgressMonitor.IsFresh(live,hb,now.AddSeconds(8),(_,__)=>true), "Stale session");
            check(!ProgressMonitor.IsFresh(live,hb,now,(_,__)=>false), "Exited process");
            hb.ProcessStartedUtcTicks=200; check(!ProgressMonitor.IsFresh(live,hb,now,(_,__)=>true), "Reused process identifier");
            writeSave("save_2.es3", new[] { "Water","Fire","Earth","Steam","Mud","Life","Lake" }, 201);
            File.SetLastWriteTimeUtc(Path.Combine(saves,"save_2.es3"), DateTime.UtcNow.AddSeconds(1));
            check(monitor.Poll(Path.Combine(saves,"save_2.es3")).Owned.Count==7, "File changes refresh progress");
            check(monitor.Poll(Path.Combine(saves,"save_1.es3")).Owned.Count==2, "Explicit save selection");
            string steam=Path.Combine(work,"steam"), library=Path.Combine(work,"library"); string game=Path.Combine(library,@"steamapps\common\Am I Nima"); Directory.CreateDirectory(Path.Combine(game,"Am I Nima_Data")); File.WriteAllBytes(Path.Combine(game,"Am I Nima.exe"),new byte[0]); Directory.CreateDirectory(Path.Combine(steam,"steamapps"));
            File.WriteAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf"), "\"libraryfolders\" { \"1\" { \"path\" \"" + library.Replace("\\","\\\\") + "\" } }");
            check(GameDiscovery.FindInSteamRoots(new[]{steam})==game, "Steam multiple-library discovery");
            File.WriteAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf"), "\"libraryfolders\" { \"1\" \"" + library.Replace("\\","\\\\") + "\" }");
            check(GameDiscovery.FindInSteamRoots(new[]{steam})==game, "Legacy Steam library discovery");
            string redacted=Privacy.SafeError(new IOException("Cannot read " + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "private-example", "file.es3")));
            check(!redacted.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), "User profile path redaction");
            check(!Privacy.SafeError(new IOException("Failure at Z:\\SampleSecret\\file.dat")).Contains("SampleSecret"), "Arbitrary drive path redaction");
            check(!Privacy.SafeError(new IOException(@"Failure at \\example-host\share\file.dat")).Contains("example-host"), "Network path redaction");
            var uiMonitor=new ProgressMonitor(db,false){SaveDirectory=saves}; string copied=null;
            using(var form=new MainForm(true,uiMonitor,text=>copied=text))
            {
                form.SearchForTest("水",true); check(form.CurrentWord=="Water","Desktop Chinese selection");
                // The first fixture still has an uncollected Fire result.
                var first=uiMonitor.Poll(Path.Combine(saves,"save_1.es3"));
                writeSave("save_2.es3",new[]{"Water","Fire"},300); File.SetLastWriteTimeUtc(Path.Combine(saves,"save_2.es3"),DateTime.UtcNow.AddSeconds(2));
                // A fresh form reads the modified fixture without any local saves.
            }
            using(var form=new MainForm(true,new ProgressMonitor(db,false){SaveDirectory=saves},text=>copied=text))
            {
                form.SearchForTest("土",false);
                check(form.CurrentWord=="Earth","Chinese search finds an unowned word with the owned-partner filter on");
                form.CopyFirstForTest();
                check(form.CurrentPartnerCount==1 && copied=="Water","Filtered results for an unowned word contain its owned partner");
                form.SearchForTest("Earth",true);
                check(form.CurrentWord=="Earth" && form.CurrentPartnerCount==2,"Removing the filter also shows the unowned partner");
                form.SearchForTest("水",true); form.CopyFirstForTest();
                check(copied=="Earth", "Copy handler returns the English partner identifier");
                var combine=(RadioButton)form.Controls.Find("modeCombination",true).Single();
                var source=(RadioButton)form.Controls.Find("modeSource",true).Single();
                var discover=(RadioButton)form.Controls.Find("modeDiscovery",true).Single();
                var second=(TextBox)form.Controls.Find("secondWord",true).Single();
                var first=(TextBox)form.Controls.Find("wordSearch",true).Single();
                var results=(DataGridView)form.Controls.Find("queryResults",true).Single();
                combine.Checked=true; second.Text="土";
                check(results.Rows.Count==2 && ((RecipeQueryRow)results.Rows[0].DataBoundItem).SecondId=="Mud", "Forward tab accepts Chinese input and displays both outputs");
                source.Checked=true; first.Text="蒸汽";
                check(results.Rows.Count==1 && ((RecipeQueryRow)results.Rows[0].DataBoundItem).SecondId=="Fire", "Source tab uses the target field only");
                source.Checked=false; discover.Checked=true;
                form.SearchForTest("水",true); form.CopyFirstForTest();
                check(copied=="Earth" && results.Columns.Contains("Chinese"),"Returning to discovery restores its table and copy action");
                form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);form.Opacity=0;form.ShowInTaskbar=false;form.Show();form.PerformLayout();Application.DoEvents();
                source.Checked=true; first.Text="Beacon";
                check(results.Rows.Count==1 && ((StorySource)results.Rows[0].DataBoundItem).Chapter=="第2章","Story-only targets automatically show their chapter and trigger");
                first.Text="Steam";
                var storyButton=(Button)form.Controls.Find("storySources",true).Single();
                var recipeButton=(Button)form.Controls.Find("recipeSources",true).Single();
                storyButton.PerformClick();
                check(results.Rows.Count==1 && results.Columns.Contains("Condition"),"A word with both kinds of source can show the event");
                recipeButton.PerformClick();
                check(results.Rows.Count==1 && results.Rows[0].DataBoundItem is RecipeQueryRow,"Return to the recipe for the same target");
                first.Text="not-in-fixture"; check(results.Rows.Count==0 && !storyButton.Enabled && !recipeButton.Enabled,"Unknown search clears both source counts");
                discover.Checked=true; form.SearchForTest("水",true);
                using(var image=new Bitmap(form.Width,form.Height)) { form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size)); image.Save(Path.Combine(work,"synthetic-preview.png")); }
                check(form.StatusText.Contains("2 个词"),"Preview displays synthetic progress only");
                var craftable = (RadioButton)form.Controls.Find("modeCraftable", true).Single();
                var wordList = (ListBox)form.Controls.Find("wordList", true).Single();
                craftable.Checked = true;
                check(first.Text == "" && wordList.Items.Cast<WordItem>().Select(w => w.Word).SequenceEqual(new[] { "Lake", "Steam" }),
                    "Craftable tab opens with all new words and a separate search");
                first.Text = "蒸汽";
                form.CopyFirstForTest();
                check(form.CurrentWord == "Steam" && results.Rows.Count == 1 && copied == "Water",
                    "Find a craftable word in Chinese and copy an ingredient in English");
                writeSave("save_2.es3", new[] { "Water", "Fire", "Steam" }, 301);
                File.SetLastWriteTimeUtc(Path.Combine(saves, "save_2.es3"), DateTime.UtcNow.AddSeconds(3));
                typeof(MainForm).GetMethod("RefreshProgress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(form, new object[] { false });
                check(wordList.Items.Count == 0 && results.Rows.Count == 0, "Acquired word disappears on the next progress poll");
                first.Clear();
                check(form.CurrentWord == "Lake" && results.Rows.Count == 1, "Other craftable words remain after refresh");
                discover.Checked = true;
                check(first.Text == "水" && form.CurrentWord == "Water", "Switching back restores the previous search");
                db.AddSource("Earth", new StorySource { Chapter = "Day 1", Location = "Shelf", Condition = "Inspect a pot" });
                db.Labels["Beacon"] = "灯标";
                var undiscovered = (RadioButton)form.Controls.Find("modeUndiscovered", true).Single();
                var unconfirmed = (CheckBox)form.Controls.Find("includeUnconfirmed", true).Single();
                undiscovered.Checked = true;
                check(first.Text == "" && wordList.Items.Cast<WordItem>().Any(w => w.Word == "Life") &&
                    wordList.Items.Cast<WordItem>().All(w => w.Word != "Steam" && w.Word != "Dust"),
                    "Undiscovered tab shows future recipes, excludes owned words and hides unconfirmed paths by default");
                first.Text = "灯标";
                check(form.CurrentWord == "Beacon" && results.Rows[0].DataBoundItem is StorySource,
                    "Story-only word opens its story source directly in the undiscovered tab");
                first.Text = "尘";
                check(wordList.Items.Count == 0, "An unconfirmed word is hidden by default");
                unconfirmed.Checked = true;
                check(form.CurrentWord == "Dust" && results.Rows[0].DataBoundItem is RecipeQueryRow,
                    "Optional unconfirmed words can be found in Chinese and reveal their known recipes");
                first.Text = "泥";
                check(form.CurrentWord == "Mud" && ((RecipeQueryRow)results.Rows[0].DataBoundItem).SecondStatus == "未拥有",
                    "Undiscovered recipes show missing materials");
                writeSave("save_2.es3", new[] { "Water", "Fire", "Steam", "Mud" }, 302);
                File.SetLastWriteTimeUtc(Path.Combine(saves, "save_2.es3"), DateTime.UtcNow.AddSeconds(4));
                typeof(MainForm).GetMethod("RefreshProgress", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(form, new object[] { false });
                check(wordList.Items.Count == 0 && results.Rows.Count == 0, "A collected word leaves the undiscovered list on the next refresh");
            }
            var resources=typeof(GameDataImporter).Assembly.GetManifestResourceNames();
            check(resources.Contains("deps.Newtonsoft.Json.dll") && resources.Contains("deps.AssetsTools.NET.dll"), "Single EXE embeds official runtime dependencies");
            check(!resources.Contains("bridge-files.zip"),"Native loader is not packed into the EXE");
            check(!resources.Any(r=>r.Contains("database.json")),"No embedded game database");
            check(!resources.Any(r=>r.Contains("Assembly-CSharp")||r.Contains("UnityEngine")),"No embedded game assemblies");
            File.WriteAllText(Path.Combine(work,"results.json"),JsonConvert.SerializeObject(new { Success=true, Passed=checks.Count, Checks=checks },Formatting.Indented));
            Console.WriteLine("PASS: " + checks.Count + " public-release checks.");return 0;
        }
        catch(Exception error)
        {
            File.WriteAllText(Path.Combine(work,"results.json"),JsonConvert.SerializeObject(new {Success=false,Passed=checks,Error=Privacy.SafeError(error)},Formatting.Indented));Console.WriteLine(Privacy.SafeError(error));return 1;
        }
    }
}
