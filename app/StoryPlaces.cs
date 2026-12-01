using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NimaHelper
{
    internal static class StoryPlaces
    {
        private static readonly Dictionary<string, string> Chapters = MakeChapters();
        private static Dictionary<string, string> MakeChapters()
        {
            var chapters = new Dictionary<string, string>(StringComparer.Ordinal);
            void Group(string chapter, string knots)
            {
                foreach (var knot in knots.Split(' ')) chapters.Add(knot, chapter);
            }
            Group("第1章", "intro second third pain_passout");
            Group("第2章", "CHAPTER2 CHAPTER2Continue MEMORY1 MEMORY2 MEMORY3 NeutralEnd EyeSpikeEnd HungryEnd DayEnd");
            Group("第3章", "CHAPTER3 CHAPTER3Continue DrawEmotion1 DrawHome2 DrawBestFriend3 DrawUnbidden4 UnbiddenQuestion DayEnd3 NeutralDay3EOD AbyssDay3EOD");
            Group("第4章", "CHAPTER4 Day4Start RatCageInteractions RatFeelingsIntro BoilerIntro exploreBoil boilerGates monitorGates RatCageGateEntry ratCageGates doorGates holeGates nailGates MoralTestFail MoralTestFreedom MoralTestPass DyingWhiskers ThiefTest Eruption DayEnd4 exploreBedroomNight exploreLockerDark explorePaperNotesDark exploreLockerOpenDark exploreBathroomNight startExploreHoleNight startExploreCornerNight exploreCornerNight exploreChapter4 Closet ReturnCloset Toys Rug OpenRug OpenTrapdoorRug Shelf Desk Washer ChristmasTree Billboard MomChair MomSideQuestions SnackDrawer NimaChair NimaSideQuestions FishTankView FishTankInside StairsTunnel BoilerDoor Bunker BunkerDesk Jars Tools Can BunkerBed Curtain Fridge Fridge_Open Cabinet CabinetClose CabinetBottom CabinetTop Coolers");
            Group("第5章", "Act4Metempsychosis Act4AbyssEOD CHAPTER5 LetsBegin Act5Guilty Act5Innocent InnocentToGuilty TheVerdict TheFinalQuestion LoyaltyEndingInnocent LoyaltyEndingGuilty AssimilationEnding AssimilationLow MonsterEnding MartyrEnding FuneralPyreEnding ParasiteBranchLite AbyssIntro MetempsychosisDream BathtimePrelude Bathtime Layer1Ego Layer2Relationships Layer3Humanity FissureEnding CarnageEnding MetempsychosisDreamTheater Metempsychosis FutureHypothesis exploreBedroomAct5 exploreShelf5 exploreDrawer5 exploreDesk5 StudyPaperNotes5 exploreLocker5 exploreLockerOpen5 exploreBathroomAct5 exploreCornerAct5 ExploreMirror5");
            Group("第2、3章", "exploreBedroom exploreShelf exploreDrawer exploreDesk StudyPaperNotes exploreLocker exploreLockerOpen exploreBathroom exploreToilet exploreLaundry exploreMirror exploreBathtub exploreCorner");
            return chapters;
        }

        public static string Chapter(string knot)
        {
            if (Chapters.TryGetValue(knot, out var chapter)) return chapter;
            return knot.EndsWith("Memory", StringComparison.Ordinal) ? "跨章节" : "章节待确认";
        }

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["intro"]="醒来", ["second"]="第二段问答", ["third"]="第三段问答", ["CHAPTER2Continue"]="第二章考验开始前",
            ["MEMORY1"]="记忆考验 · 鲨鱼玩偶", ["MEMORY2"]="记忆考验 · 化石", ["MEMORY3"]="第三次记忆考验",
            ["DrawEmotion1"]="画出情绪", ["DrawHome2"]="画出家", ["DrawBestFriend3"]="画出最好的朋友",
            ["DrawUnbidden4"]="第四幅画", ["UnbiddenQuestion"]="第四幅画后的问答", ["TheFinalQuestion"]="最后的问题",
            ["RatCageInteractions"]="鼠笼", ["RatFeelingsIntro"]="关于老鼠的问答", ["BoilerIntro"]="锅炉房",
            ["boilerGates"]="锅炉", ["monitorGates"]="监视器", ["ratCageGates"]="鼠笼", ["doorGates"]="门",
            ["holeGates"]="洞口", ["nailGates"]="钉子", ["DyingWhiskers"]="垂死的老鼠", ["ThiefTest"]="小偷考验",
            ["Eruption"]="爆发", ["Act5Guilty"]="有罪分支", ["Act5Innocent"]="无罪分支",
            ["Layer1Ego"]="第一层 · 自我", ["Layer2Relationships"]="第二层 · 关系", ["Layer3Humanity"]="第三层 · 人性",
            ["Day4Start"]="第四章开始", ["DayEnd4"]="第四章结尾", ["CHAPTER5"]="第五章开始", ["LetsBegin"]="最终考验开始",
            ["HungryEnd"]="饥饿分支", ["AbyssDay3EOD"]="第三章深渊分支", ["AbyssIntro"]="深渊分支开场",
            ["Bathtime"]="洗澡事件", ["Act4Metempsychosis"]="转生分支开场", ["Metempsychosis"]="转生分支",
            ["FutureHypothesis"]="未来假设", ["LoyaltyEndingGuilty"]="忠诚结局 · 有罪分支", ["CarnageEnding"]="屠杀结局",
            ["ParasiteBranchLite"]="怪物结局 · 寄生分支", ["MomSideQuestions"]="妈妈座位旁的问答", ["NimaSideQuestions"]="妮玛座位旁的问答",
            ["Bedroom"]="卧室", ["Drawer"]="抽屉", ["Shelf"]="架子", ["Desk"]="书桌", ["Washer"]="洗衣机",
            ["Washroom"]="浴室", ["Bathroom"]="浴室", ["InnerMirror"]="镜柜内", ["Mirror"]="镜子", ["Laundry"]="衣物",
            ["Bathtub"]="浴缸", ["Corner"]="角落", ["Toilet"]="马桶", ["Locker"]="储物柜", ["LockerOpen"]="打开的储物柜",
            ["Closet"]="壁橱", ["Toys"]="玩具箱", ["Rug"]="地毯", ["OpenTrapdoorRug"]="地毯下的暗门",
            ["ChristmasTree"]="圣诞树", ["Billboard"]="布告板", ["FishTankView"]="鱼缸旁", ["FishTankInside"]="鱼缸内",
            ["BunkerDesk"]="地堡书桌", ["BunkerBed"]="地堡床边", ["Coolers"]="地堡冷藏区", ["Cooler"]="冷藏箱",
            ["Fridge_Open"]="打开的冰箱", ["CabinetTop"]="柜子上层", ["Desk.pillow"]="枕头", ["PhilosophyBook"]="哲学书",
            ["sandals"]="指压拖鞋", ["stickStar"]="树上的星星", ["MicroscopeInspect"]="显微镜",
            ["fishingRod"]="钓竿", ["AC"]="空调", ["Window"]="窗户", ["Bed"]="床", ["Calendar"]="日历",
            ["PencilsInCup"]="笔筒", ["Dead Bug"]="死虫", ["OldBug"]="虫子", ["Drawing on Door"]="门上的画",
            ["DrawingOnDoor"]="门上的画", ["SwimTrophy"]="游泳奖杯", ["PetRock"]="宠物石头", ["rock"]="石头",
            ["Paper"]="纸片", ["Scrap"]="口袋里的纸片", ["Overalls"]="背带裤", ["DinoJoke"]="恐龙笑话",
            ["BeyondBook"]="书籍 Beyond", ["Birthday Card"]="生日贺卡", ["BirthdayCard"]="生日贺卡", ["Polaroid"]="拍立得照片",
            ["FishLamp"]="鱼灯", ["Towel"]="毛巾", ["BathMat"]="浴垫", ["Scale"]="体重秤", ["Tap"]="水龙头",
            ["Boil"]="锅炉房", ["Screen"]="屏幕", ["Bunny"]="兔子", ["Lamp"]="灯", ["PictureFrame"]="相框",
            ["Brocs"]="洞洞鞋", ["BathroomDoor"]="浴室门", ["TestDoor"]="测试室的门", ["Door"]="门", ["snowman"]="雪人",
            ["tree"]="圣诞树", ["puzzle"]="拼图", ["bills"]="账单", ["canoePhoto"]="独木舟照片", ["dadPhoto"]="爸爸的照片",
            ["cigaretteTray"]="烟灰缸", ["fan"]="风扇", ["light"]="灯", ["lightOff"]="熄灭的灯", ["PsychologyBook"]="心理学书",
            ["MedicalBook"]="医学书", ["PersonalityBook"]="性格研究书", ["washingmachine"]="洗衣机", ["emptybottles"]="空瓶子",
            ["roomDoor"]="房门", ["doorlock"]="门锁", ["garbage"]="垃圾", ["WhalePoster"]="鲸鱼海报",
            ["GlassOfWater"]="水杯", ["PenguinPoster"]="企鹅海报", ["DiggingDeeperBook"]="《Digging Deeper》",
            ["FictionBook"]="小说", ["ChineseBook"]="中文书", ["PaleobiologyBook"]="古生物学书", ["FieldBook"]="野外手册",
            ["KoiDrawing"]="锦鲤画", ["StudyPaper"]="研究论文", ["MonkeyCharm"]="猴子挂饰", ["TomatoBoy"]="番茄男孩",
            ["DollHouse"]="玩偶屋", ["Medal"]="奖牌", ["PorpoisePoster"]="鼠海豚海报", ["JarOfStars"]="星星罐",
            ["StickyNote1"]="第一张便条", ["StickyNote2"]="第二张便条", ["StickyNote3"]="第三张便条",
            ["SaveWhalesPoster"]="保护鲸鱼海报", ["Cockroach"]="蟑螂", ["Diary"]="日记", ["Idol"]="偶像",
            ["MoldTub"]="发霉的浴缸", ["Chimes"]="风铃", ["DryerHanger"]="晾衣架", ["Painting"]="画",
            ["Plant"]="盆栽", ["Plunger"]="马桶搋子", ["Trash"]="垃圾桶", ["ToiletPaper"]="卫生纸",
            ["OpticalIllusionBook"]="视觉错觉书", ["CleaningSupplies"]="清洁用品", ["Hairdryer"]="吹风机",
            ["Pajamas"]="睡衣", ["SwimHoodie"]="游泳连帽衫", ["TieDieShirt"]="扎染上衣", ["TomatoBoyShorts"]="番茄男孩短裤",
            ["CargoPants"]="工装裤", ["FriendshipNecklace"]="友谊项链", ["Comb"]="梳子", ["MirrorSoap"]="镜旁肥皂",
            ["Painkillers"]="止痛药", ["Bandages"]="绷带", ["Chapstick"]="润唇膏", ["Mouthwash"]="漱口水",
            ["Pads"]="卫生巾", ["PetroleumJelly"]="凡士林", ["Deodorant"]="除臭剂", ["Glove"]="手套",
            ["Wiper"]="刮水器", ["Bucket"]="水桶", ["Bottles"]="瓶子", ["Soap"]="肥皂", ["Faucet"]="水龙头",
            ["Drain"]="排水口", ["Sink"]="洗手池", ["Handprint"]="手印", ["tv"]="电视", ["tacklebox"]="渔具箱",
            ["scooter"]="滑板车", ["toyBox"]="玩具箱", ["momTools"]="妈妈的工具", ["BoxCutter"]="美工刀",
            ["BloodSamples"]="血液样本", ["CookieTin"]="饼干盒", ["Castle"]="城堡", ["Mermaid"]="美人鱼", ["Coral"]="珊瑚"
        };

        public static string Name(string key)
        {
            if (Names.TryGetValue(key, out var name)) return name;
            return Regex.Replace(key.Replace('_', ' '), "(?<=[a-z])(?=[A-Z0-9])", " ");
        }

        public static bool IsExploration(string knot) => knot.StartsWith("explore", StringComparison.OrdinalIgnoreCase) ||
            " Closet Toys Rug OpenTrapdoorRug Shelf Desk Washer ChristmasTree Billboard FishTankView FishTankInside BunkerDesk BunkerBed Fridge_Open CabinetTop Coolers ".Contains(" " + knot + " ");

        public static string Scene(string knot)
        {
            if (knot.EndsWith("Memory", StringComparison.Ordinal)) return "记忆录像 · " + Name(knot.Substring(0, knot.Length - 6));
            if (" Desk Washer ChristmasTree Toys Closet Rug Billboard Shelf ".Contains(" " + knot + " ")) return "地下室 · " + Name(knot);
            if (knot.StartsWith("explore", StringComparison.OrdinalIgnoreCase))
                return Name(Regex.Replace(knot.Substring(7), "(Act5|5|Night|Dark)$", ""));
            return Name(knot);
        }

        public static string ObjectName(string knot, string branch) =>
            Names.TryGetValue(knot + "." + branch, out var name) ? name : Name(branch);
    }
}
