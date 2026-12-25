// src/battletutorial.js (lane E-MODES): the battle tutorial, the second part after the yard. The player is a general on horseback with two
// mounted samurai retainers (his guards, battlegeneral.js), leading a company of matchlock ashigaru who start scattered; across the plain
// stands a body of ashigaru spearmen. Hold fire is on from the start. He forms a line, tries another formation and comes back to the line,
// advances and falls back and halts, holds his fire as the spearmen come on and opens it at the matchlock's effective range, then rides round
// and charges them from behind. Nothing is scripted: the volleys, the spearmen's charge and his own charge are the sim's. This file holds the
// battle itself (a custom battle, custombattle.js), the steps and their done rules, the mistiming detector, and what each frame of the world
// means for them (BattleWatch). The staging and the guides on the field are main.js's (the page's): the card and the guides are the menu's
// and the viewer's.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Tutorial
{
    /// <summary>battletutorial.js:16 BATTLE_TUTORIAL: the battle's figures.</summary>
    public static class BattleTutorialSpec
    {
        /// <summary>The plain: room to ride round a line, not so much that the spearmen take a minute to come on.</summary>
        public const string Map = "plain";
        public const string Faction = "japanese";
        /// <summary>The man played, his men, and theirs (custombattle.js customUnitsOf ids).</summary>
        public const string GeneralUnit = "east.horse.katana";
        public const string ShotUnit = "east.ashigaru.matchlock";
        public const string SpearUnit = "west.ashigaru.yari";
        public const int Shot = 12;
        public const int Spears = 12;
        /// <summary>His mounted retainers: two, whatever the side's size; the spearmen's leader none.</summary>
        public const int Guards = 2;
        /// <summary>Where he sits his horse ([x, z] m).</summary>
        public static double[] GeneralAt() => new double[] { -17, 0 };
        /// <summary>The box his men stand about in (x, z ranges), no two nearer than `apart` m, the same each time (its seed).</summary>
        public static double[] ScatterX => new double[] { -22, -10 };
        public static double[] ScatterZ => new double[] { -8, 8 };
        public const double ScatterApart = 1.6;
        public const double ScatterSeed = 7;
        /// <summary>The spearmen: two ranks, `perRank` abreast, `spacing` m apart, their front at `spearsAt` m.</summary>
        public const double SpearsAt = 15;
        public const int PerRank = 6;
        public const double Spacing = 1.2;
        public const double RankSpacing = 1.4;
        /// <summary>A shape is formed when this share of its men stand within `formedWithin` m of their places.</summary>
        public const double FormedWithin = 1.2;
        public const double FormedShare = 0.8;
        /// <summary>The advance counts once it has carried the line this far (m).</summary>
        public const double AdvanceFor = 1;
        /// <summary>The fire: opened beyond the effective range plus `earlySlack` m is too early; held inside `lateShare` of it, too late.</summary>
        public const double EarlySlack = 0.5;
        public const double LateShare = 0.55;
        /// <summary>The spearmen's line is broken once no more than this share of them still stand.</summary>
        public const double BreakShare = 0.75;
        /// <summary>s after the last of them has stopped fighting till the charge step is done without a blow from behind (this port's: it waited for ever for a man who crawled).</summary>
        public const double BeatenFor = 10;
        /// <summary>s after a guide is put away before another mistake stops the fight again.</summary>
        public const double MistakeGrace = 6;
        /// <summary>Defeat starts the part again at the step it was on, or here for the last two.</summary>
        public const string RestartFrom = "fire";

        /// <summary>battletutorial.js:66 OTHER_SHAPES: the shapes the Formation menu offers that are not the line (command.js ORDER_SHAPES).</summary>
        public static string[] OtherShapes => new string[] { "wedge", "square", "crescent", "original" };
    }

    /// <summary>A step of the battle (battletutorial.js BATTLE_STEPS' entry, with :128 BATTLE_STEPS_ZH's words).</summary>
    public sealed class BattleStep
    {
        public readonly string Key, Title, Touch, Mouse, ZhTitle, ZhTouch, ZhMouse;
        /// <summary>What the battle does as the step begins (main.js battleStage), or null.</summary>
        public readonly string Stage;
        /// <summary>Where a defeat in it starts the part again, or null (the step itself).</summary>
        public readonly string RestartFrom;
        public readonly bool Finale;

        public BattleStep(string key, string title, string touch, string mouse, string zhTitle, string zhTouch, string zhMouse, string stage = null, string restartFrom = null, bool finale = false)
        {
            Key = key; Title = title; Touch = touch; Mouse = mouse; ZhTitle = zhTitle; ZhTouch = zhTouch; ZhMouse = zhMouse; Stage = stage; RestartFrom = restartFrom; Finale = finale;
        }

        /// <summary>The step's done rule (BATTLE_STEPS' `done`), from its progress.</summary>
        public bool Done(BattleProgress p)
        {
            switch (Key)
            {
                case "line": return p.LineFormed;
                case "toggle": return p.OtherShape && p.LineFormed;
                // (this port's: the orders count as they are given; the web asked the line to have gone a metre first, and three keys pressed quickly passed nothing, without a word)
                case "march": return p.AdvanceGiven && p.FellBack && p.Halted;
                case "fire": return p.Fire == "good";
                // He and his retainers both strike them from behind; or none of them is left in the fight (out, or fled the field).
                case "charge": return (p.GeneralRear >= 1 && p.GuardRear >= 1) || p.Won;
                default: return false;
            }
        }
    }

    /// <summary>A mistake's words (battletutorial.js BATTLE_MISTAKES' entry) and the guide it draws ('range': the ring; 'flank': the way round).</summary>
    public sealed class BattleMistake
    {
        public readonly string Guide, Title, ZhTitle, Text, ZhText;

        public BattleMistake(string guide, string title, string zhTitle, string text, string zhText)
        {
            Guide = guide; Title = title; ZhTitle = zhTitle; Text = text; ZhText = zhText;
        }
    }

    public static class BattleSteps
    {
        /// <summary>battletutorial.js:74 BATTLE_STEPS (with :128 BATTLE_STEPS_ZH): the steps, in order.</summary>
        public static IReadOnlyList<BattleStep> All => new List<BattleStep>
        {
            new BattleStep("line", "Form a line",
                "Your matchlock men stand scattered. On the order bar tap <b>Formation</b>, then <b>Line</b>: they draw up in ranks before you, the guns in front. Wait till they are in their places.",
                "Your matchlock men stand scattered. Press <b>G</b> (Formation), then <b>Z</b> (Line): they draw up in ranks before you, the guns in front. Wait till they are in their places.",
                "列阵",
                "你的铁炮足轻散乱站着。在号令栏点<b>阵形</b>，再点<b>横队</b>：他们在你面前排成几列，铁炮在最前。等他们各就各位。",
                "你的铁炮足轻散乱站着。按 <b>G</b>（阵形），再按 <b>Z</b>（横队）：他们在你面前排成几列，铁炮在最前。等他们各就各位。",
                stage: null, restartFrom: null, finale: false),
            new BattleStep("toggle", "Change formation",
                "Try another shape from <b>Formation</b>: a <b>Wedge</b>, a <b>Square</b>, a <b>Crescent</b> or the <b>Original</b>. Then back into <b>Line</b>, and let them dress their ranks.",
                "Try another shape: <b>X</b> (Wedge), <b>B</b> (Square), <b>;</b> (Crescent) or <b>=</b> (Original). Then back into <b>Z</b> (Line), and let them dress their ranks.",
                "变阵",
                "在<b>阵形</b>里换一个：<b>锥形</b>、<b>方阵</b>、<b>月牙阵</b>或<b>原阵</b>。然后再变回<b>横队</b>，等他们把队列站齐。",
                "换一个阵形：<b>X</b>（锥形）、<b>B</b>（方阵）、<b>;</b>（月牙阵）或 <b>=</b>（原阵）。然后按 <b>Z</b> 变回横队，等他们把队列站齐。",
                stage: "line", restartFrom: null, finale: false),
            new BattleStep("march", "Advance and fall back",
                "Tap <b>Advance</b>: the line walks toward the spearmen as one body. Then <b>Fall back</b> (slower, still facing them), then <b>Hold</b> to halt.",
                "Press <b>6</b> (Advance): the line walks toward the spearmen as one body. Then <b>5</b> (Fall back: slower, still facing them), then <b>9</b> (Hold) to halt.",
                "前进与后撤",
                "点<b>前进</b>：整条横队一齐朝枪兵走去。再点<b>后撤</b>（更慢，仍面朝敌人），然后点<b>坚守</b>停下。",
                "按 <b>6</b>（前进）：整条横队一齐朝枪兵走去。再按 <b>5</b>（后撤，更慢，仍面朝敌人），然后按 <b>9</b>（坚守）停下。",
                stage: "line", restartFrom: null, finale: false),
            new BattleStep("fire", "Hold your fire",
                "The spearmen come on. Your men <b>hold their fire</b> (the fire button is lit). A matchlock is no use far off: let them come, and tap <b>Fire at will</b> when they are <b>about fourteen paces</b> away. Close in, even the balls that miss make them flinch. Too soon wastes the volley; too late and they are on you.",
                "The spearmen come on. Your men <b>hold their fire</b> (H is lit). A matchlock is no use far off: let them come, and press <b>H</b> (Fire at will) when they are <b>about fourteen paces</b> away. Close in, even the balls that miss make them flinch. Too soon wastes the volley; too late and they are on you.",
                "压住火力",
                "枪兵压上来了。你的人<b>不许开火</b>（开火键亮着）。铁炮离远了没用：放他们过来，等到<b>大约十四步</b>远时点<b>自由开火</b>。离得近了，连打偏的弹丸都能吓得他们一缩。开早了白费一轮齐射，开晚了他们就冲到眼前了。",
                "枪兵压上来了。你的人<b>不许开火</b>（H 亮着）。铁炮离远了没用：放他们过来，等到<b>大约十四步</b>远时按 <b>H</b>（自由开火）。离得近了，连打偏的弹丸都能吓得他们一缩。开早了白费一轮齐射，开晚了他们就冲到眼前了。",
                stage: "enemyAdvance", restartFrom: "fire", finale: false),
            new BattleStep("charge", "Charge from behind",
                "Your volley has torn their line (sometimes it breaks them outright). Now ride <b>round the end of your line</b>, get <b>behind the spearmen</b>, and charge into their backs: your two retainers ride with you; men who run are ridden down from behind. Wait till their line is broken; never ride into its face.",
                "Your volley has torn their line (sometimes it breaks them outright). Now ride <b>round the end of your line</b>, get <b>behind the spearmen</b>, and charge into their backs: your two retainers ride with you; men who run are ridden down from behind. Wait till their line is broken; never ride into its face.",
                "背后突击",
                "这一轮齐射撕开了他们的阵线（有时直接打得他们溃逃）。现在<b>绕过你横队的一端</b>，骑到<b>枪兵背后</b>，从背后冲进去：两名旗本骑马跟着你；逃跑的就从背后追杀。等他们的阵线崩了再冲，千万别正面撞上去。",
                "这一轮齐射撕开了他们的阵线（有时直接打得他们溃逃）。现在<b>绕过你横队的一端</b>，骑到<b>枪兵背后</b>，从背后冲进去：两名旗本骑马跟着你；逃跑的就从背后追杀。等他们的阵线崩了再冲，千万别正面撞上去。",
                stage: null, restartFrom: "fire", finale: true),
        };

        /// <summary>battletutorial.js:160 BATTLE_MISTAKES: what each mistake says (English and Chinese), and which guide it draws.</summary>
        public static OrderedMap<string, BattleMistake> Mistakes => new OrderedMap<string, BattleMistake>
        {
            ["earlyFire"] = new BattleMistake("range", "Too soon", "开火太早",
                "They were still out of range: most of the volley went into the grass, and now the guns must load again. Fire when the spearmen reach the <b>gold ring</b>. Hold fire is back on; try again.",
                "他们还在射程之外：这一轮齐射大半打进了草里，现在还得重新装填。等枪兵踏进<b>金色的圈</b>再开火。已重新下令压住火力，再试一次。"),
            ["lateFire"] = new BattleMistake("range", "Too late", "开火太晚",
                "They are already breaking into their charge: one ragged volley, and the spears are among your guns. Fire as they cross the <b>gold ring</b>. The spearmen will come on again.",
                "他们已经开始冲锋了：只来得及乱放一轮，长枪就扎进你的铁炮队里。等他们跨过<b>金色的圈</b>就开火。枪兵会重新压上来。"),
            ["earlyCharge"] = new BattleMistake("flank", "Not yet", "还不是时候",
                "Their line still stands whole: a horseman among unbroken spears is a dead man. Let the guns thin them first, then go the way the <b>gold arrow</b> shows: round the end of your line and into their backs.",
                "他们的阵线还完整：一骑冲进没乱的枪阵，必死无疑。先让铁炮把他们打薄，再照<b>金色箭头</b>走：绕过你横队的一端，冲他们后背。"),
            ["frontCharge"] = new BattleMistake("flank", "Not from the front", "别从正面冲",
                "That was into their faces, where the spear points are. Ride the way the <b>gold arrow</b> shows: round the end of your line and in from behind them.",
                "这是正面撞上枪尖。照<b>金色箭头</b>骑：绕过你横队的一端，从他们背后冲进去。"),
        };

        /// <summary>The index of the step of `key`, or -1.</summary>
        public static int IndexOf(IReadOnlyList<BattleStep> steps, string key)
        {
            for (int i = 0; i < steps.Count; i++) if (steps[i].Key == key) return i;
            return -1;
        }

        /// <summary>battletutorial.js:190 mistakeWords(kind, lang): a mistake's words in the language asked for ('zh' or English); null for no such mistake.</summary>
        public static (string Title, string Text)? MistakeWords(string kind, string lang = "en")
        {
            if (kind == null || !Mistakes.TryGetValue(kind, out BattleMistake mistake)) return null;
            return lang == "zh" ? (mistake.ZhTitle, mistake.ZhText) : (mistake.Title, mistake.Text);
        }

        /// <summary>battletutorial.js:369 restartStepFor(key, steps): where a defeat in the step of `key` starts the part again (its own restartFrom, else itself).</summary>
        public static string RestartStepFor(string key, IReadOnlyList<BattleStep> steps = null)
        {
            steps ??= All;
            int at = IndexOf(steps, key);
            return at >= 0 ? steps[at].RestartFrom ?? steps[at].Key : steps[0].Key;
        }
    }

    /// <summary>A blow in the charge step, as the watcher reads it: by the general or a retainer, from the rear half or not.</summary>
    public sealed class BattleStrike
    {
        public bool ByGeneral, ByGuard, Rear;
    }

    /// <summary>His side's newest order as the watcher reads it: its kind and serial.</summary>
    public sealed class BattleOrderSeen
    {
        public string Kind;
        public double Serial;
    }

    /// <summary>
    /// One frame of the battle for the run (battletutorial.js createBattleRun's `seen`): the newest order (or null), its shape's formed share, how
    /// far the standing advance has carried (m), whether his shot holds fire (now and last frame), the nearest spearman up to a gunner (m), the
    /// matchlock's effective range, the share of the spearmen still up, this frame's strikes, the spearmen still in the fight; and the general out,
    /// the gunners left (for the page's defeat).
    /// </summary>
    public sealed class BattleSeen
    {
        public BattleOrderSeen Order;
        public double Formed, Advanced, Nearest = double.PositiveInfinity, Range, Standing = 1, EnemyLeft;
        public bool Holding, WasHolding, GeneralOut;
        public int ShotLeft;
        public List<BattleStrike> Strikes = new List<BattleStrike>();
    }

    /// <summary>battletutorial.js:292 battleProgress(): a step's progress, from nothing.</summary>
    public sealed class BattleProgress
    {
        public bool LineFormed, OtherShape, AdvanceGiven, FellBack, Halted, Won;
        public double Advanced;
        /// <summary>The fire step's verdict once good ('good'), else null.</summary>
        public string Fire;
        public double GeneralRear, GuardRear;
        /// <summary>s with none of the enemy still fighting (this port's).</summary>
        public double Beaten;
        public double? LastSerial;
    }

    public static class BattleTutorialFns
    {
        /// <summary>battletutorial.js:198 scatteredPlaces(count, spec, avoid): his men's places, scattered in the box, no two nearer than `apart`, the same each time.</summary>
        public static List<double[]> ScatteredPlaces(int count = BattleTutorialSpec.Shot, IReadOnlyList<double[]> avoid = null)
        {
            avoid ??= new List<double[]> { BattleTutorialSpec.GeneralAt() };
            double[] xs = BattleTutorialSpec.ScatterX, zs = BattleTutorialSpec.ScatterZ;
            Rng random = Rng.Seeded(BattleTutorialSpec.ScatterSeed);
            var places = new List<double[]>();
            for (int tries = 0; places.Count < count && tries < 4000; tries += 1)
            {
                double[] place = { xs[0] + random.Next() * (xs[1] - xs[0]), zs[0] + random.Next() * (zs[1] - zs[0]) };
                bool clear = true;
                for (int i = 0; i < avoid.Count && clear; i++) clear = JsMath.Hypot(avoid[i][0] - place[0], avoid[i][1] - place[1]) >= BattleTutorialSpec.ScatterApart;
                for (int i = 0; i < places.Count && clear; i++) clear = JsMath.Hypot(places[i][0] - place[0], places[i][1] - place[1]) >= BattleTutorialSpec.ScatterApart;
                if (clear) places.Add(place);
            }
            return places;
        }

        private static LevelPlain Man(string unit, double x, double z) =>
            LevelPlain.Object(("unit", LevelPlain.Of(unit)), ("at", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(x), LevelPlain.Of(z) })));

        /// <summary>
        /// battletutorial.js:214 tutorialBattle(): the battle as the custom battle's setup screen would hand one over: on the plain, the general (red's
        /// first man, played) on horse with BATTLE_TUTORIAL.guards retainers added, his gunners scattered round him; the spearmen in two ranks.
        /// </summary>
        public static LevelPlain TutorialBattle(CustomBattles custom)
        {
            double[] generalAt = BattleTutorialSpec.GeneralAt();
            var red = new List<LevelPlain> { Man(BattleTutorialSpec.GeneralUnit, generalAt[0], generalAt[1]) };
            List<double[]> places = ScatteredPlaces();
            for (int i = 0; i < places.Count; i++) red.Add(Man(BattleTutorialSpec.ShotUnit, places[i][0], places[i][1]));
            var blue = new List<LevelPlain>();
            for (int index = 0; index < BattleTutorialSpec.Spears; index++)
            {
                double rank = Math.Floor((double)index / BattleTutorialSpec.PerRank);
                double file = index % BattleTutorialSpec.PerRank;
                blue.Add(Man(BattleTutorialSpec.SpearUnit, BattleTutorialSpec.SpearsAt + rank * BattleTutorialSpec.RankSpacing, (file - (BattleTutorialSpec.PerRank - 1) / 2.0) * BattleTutorialSpec.Spacing));
            }
            LevelPlain battle = custom.SettleBattle(LevelPlain.Object(
                ("map", LevelPlain.Of(BattleTutorialSpec.Map)),
                ("factions", LevelPlain.Object(("red", LevelPlain.Of(BattleTutorialSpec.Faction)), ("blue", LevelPlain.Of(BattleTutorialSpec.Faction)))),
                ("sides", LevelPlain.Object(
                    ("red", LevelPlain.Object(("men", LevelPlain.Array(red)), ("formation", LevelPlain.Of("hand")))),
                    ("blue", LevelPlain.Object(("men", LevelPlain.Array(blue)), ("formation", LevelPlain.Of("hand")))))),
                ("lead", LevelPlain.Object(("corner", LevelPlain.Of("red")), ("index", LevelPlain.Of(0))))));
            // (Kept past settleBattle, which knows nothing of it: the level reads it, custombattle.js customLevel.)
            return LevelPlain.Spread(battle, LevelPlain.Object(("guards", LevelPlain.Object(("red", LevelPlain.Of(BattleTutorialSpec.Guards)), ("blue", LevelPlain.Of(0))))));
        }

        /// <summary>battletutorial.js:229 formedShare(places, at, within): the share of a shape's men within `within` m of their places (`at(id)`: null for a man gone).</summary>
        public static double FormedShare(OrderedMap<string, double[]> places, Func<int, double[]> at, double within = BattleTutorialSpec.FormedWithin)
        {
            double counted = 0;
            double formed = 0;
            if (places == null) return 0;
            foreach (KeyValuePair<string, double[]> entry in places) // js-for-of (Object.entries)
            {
                double[] spot = at((int)Js.ToNumber(entry.Key));
                if (spot == null) continue;
                counted += 1;
                if (JsMath.Hypot(spot[0] - entry.Value[0], spot[1] - entry.Value[1]) <= within) formed += 1;
            }
            return counted != 0 ? formed / counted : 0;
        }

        /// <summary>battletutorial.js:243 nearestApart(ours, theirs): the nearest two men of two lists apart (m), or Infinity if either is empty.</summary>
        public static double NearestApart(IReadOnlyList<double[]> ours, IReadOnlyList<double[]> theirs)
        {
            double least = double.PositiveInfinity;
            for (int i = 0; i < ours.Count; i++)
                for (int j = 0; j < theirs.Count; j++) least = Js.Min(least, JsMath.Hypot(ours[i][0] - theirs[j][0], ours[i][1] - theirs[j][1]));
            return least;
        }

        /// <summary>battletutorial.js:254 fromRear(at, from, facing): the striker further back than the man struck along the way their line faces.</summary>
        public static bool FromRear(double[] at, double[] from, double[] facing) => (from[0] - at[0]) * facing[0] + (from[1] - at[1]) * facing[1] < 0;

        /// <summary>battletutorial.js:263 judgeFire: opened beyond the range plus slack 'early', within it 'good'; held inside lateShare of it 'late'; else null.</summary>
        public static string JudgeFire(bool wasHolding, bool holding, double nearest, double range, double earlySlack = BattleTutorialSpec.EarlySlack, double lateShare = BattleTutorialSpec.LateShare)
        {
            if (wasHolding && !holding) return nearest > range + earlySlack ? "early" : "good";
            if (holding && nearest < range * lateShare) return "late";
            return null;
        }

        /// <summary>battletutorial.js:274 judgeStrike: by the general into an unbroken line 'early'; from the rear half 'rear'; by him from the front 'front'; else null.</summary>
        public static string JudgeStrike(bool byGeneral, bool rear, double standing, double breakShare = BattleTutorialSpec.BreakShare)
        {
            if (byGeneral && standing > breakShare) return "early";
            if (rear) return "rear";
            if (byGeneral) return "front";
            return null;
        }

        /// <summary>[x, z] of a man's hips.</summary>
        public static double[] Spot(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>Up and fighting: on his feet (or his horse), not fled, not broken and running.</summary>
        public static bool StandingUp(Fighter fighter) => fighter.State == "up" && fighter.Fled != true && fighter.Panicked != true && fighter.Crawling != true;

        /// <summary>
        /// battletutorial.js:384 struckFromBehind(victim, striker, facing), on the two men's hips ([x, z]): a man running (broken: `panicked`, his
        /// `rootVelocity` past 0.8 m/s) by the way he runs, his back the side he runs from; any other by their line's frame.
        /// </summary>
        public static bool StruckFromBehind(double[] at, bool panicked, double[] rootVelocity, double[] from, double[] facing)
        {
            double[] running = panicked ? rootVelocity ?? new double[] { 0, 0 } : new double[] { 0, 0 };
            double speed = JsMath.Hypot(running[0], running[1]);
            if (speed > 0.8) return FromRear(at, from, new[] { running[0] / speed, running[1] / speed });
            return FromRear(at, from, facing);
        }

        /// <summary>battletutorial.js:384 struckFromBehind(victim, striker, facing).</summary>
        public static bool StruckFromBehind(Fighter victim, Fighter striker, double[] facing) =>
            StruckFromBehind(Spot(victim), victim.Panicked == true, victim.RootVelocity, Spot(striker), facing);

        /// <summary>battletutorial.js:394 newestOrder(world, corner): his side's newest order, to all or to an arm, or null.</summary>
        public static Command NewestOrder(World world, string corner)
        {
            var candidates = new List<Command>(4);
            if (world.Commands != null && world.Commands.TryGetValue(corner, out Command all) && all != null) candidates.Add(all);
            if (world.GroupCommands != null && world.GroupCommands.TryGetValue(corner, out GroupCommand arms) && arms != null)
            {
                if (arms.Foot != null) candidates.Add(arms.Foot);
                if (arms.Shot != null) candidates.Add(arms.Shot);
                if (arms.Horse != null) candidates.Add(arms.Horse);
            }
            Command best = null;
            for (int i = 0; i < candidates.Count; i++) if (best == null || candidates[i].Serial > best.Serial) best = candidates[i];
            return best;
        }

        /// <summary>The middle ([x, z]) of some men, or null.</summary>
        public static double[] MiddleOf(IReadOnlyList<Fighter> men)
        {
            if (men.Count == 0) return null;
            double x = 0, z = 0;
            for (int i = 0; i < men.Count; i++)
            {
                double[] at = Spot(men[i]);
                x += at[0];
                z += at[1];
            }
            return new[] { x / men.Count, z / men.Count };
        }
    }

    /// <summary>
    /// battletutorial.js:298 createBattleRun(steps): one run through the battle's steps. `Observe(seen, dt)` takes the world each frame (BattleWatch's
    /// `See`). A mistake (BATTLE_MISTAKES' key) is held in `Mistake` till `ClearMistake()`, and no step goes on while one is.
    /// </summary>
    public sealed class BattleRun
    {
        private readonly IReadOnlyList<BattleStep> _steps;
        private double _graceUntil = double.NegativeInfinity;
        private double _time;

        public BattleRun(IReadOnlyList<BattleStep> steps = null)
        {
            _steps = steps ?? BattleSteps.All;
            Progress = new BattleProgress();
        }

        public int Index { get; private set; }
        public BattleStep Step => Index >= 0 && Index < _steps.Count ? _steps[Index] : null;
        public bool Finished { get; private set; }
        public bool Done { get; private set; }
        public string Mistake { get; private set; }
        public BattleProgress Progress { get; private set; }

        private void Fault(string kind)
        {
            if (_time < _graceUntil) return;
            Mistake = kind;
        }

        public void Observe(BattleSeen seen, double dt = 0)
        {
            _time += dt;
            if (Finished || Done || Mistake != null) return;
            string key = Step?.Key;
            BattleProgress progress = Progress;
            // A new order seen: the shapes and the march, in the order given.
            BattleOrderSeen order = seen.Order;
            bool fresh = order != null && order.Serial != progress.LastSerial;
            if (fresh) progress.LastSerial = order.Serial;
            if (key == "line") progress.LineFormed = order?.Kind == "line" && seen.Formed >= BattleTutorialSpec.FormedShare;
            else if (key == "toggle")
            {
                // (Another shape first; the line again after it, and its ranks dressed.)
                if (fresh && Array.IndexOf(BattleTutorialSpec.OtherShapes, order.Kind) >= 0) progress.OtherShape = true;
                progress.LineFormed = progress.OtherShape && order?.Kind == "line" && seen.Formed >= BattleTutorialSpec.FormedShare;
            }
            else if (key == "march")
            {
                if (order?.Kind == "advance") progress.Advanced = Js.Max(progress.Advanced, seen.Advanced);
                if (order?.Kind == "advance") progress.AdvanceGiven = true;
                if (fresh && order.Kind == "fallback" && progress.AdvanceGiven) progress.FellBack = true;
                // (Halted: Hold given once he has fallen back.)
                if (fresh && order.Kind == "hold" && progress.FellBack) progress.Halted = true;
            }
            else if (key == "fire")
            {
                string verdict = BattleTutorialFns.JudgeFire(seen.WasHolding, seen.Holding, seen.Nearest, seen.Range);
                if (verdict == "good") progress.Fire = "good";
                else if (verdict == "early") Fault("earlyFire");
                else if (verdict == "late") Fault("lateFire");
            }
            else if (key == "charge")
            {
                for (int i = 0; i < seen.Strikes.Count; i++)
                {
                    BattleStrike strike = seen.Strikes[i];
                    string verdict = BattleTutorialFns.JudgeStrike(strike.ByGeneral, strike.Rear, seen.Standing);
                    if (verdict == "early") Fault("earlyCharge");
                    // (Into their face is his mistake only before he has gone in from behind: once among them, blows fall every way.)
                    else if (verdict == "front" && progress.GeneralRear == 0) Fault("frontCharge");
                    else if (verdict == "rear" && strike.ByGeneral) progress.GeneralRear += 1;
                    else if (verdict == "rear" && strike.ByGuard) progress.GuardRear += 1;
                    if (Mistake != null) break;
                }
                // (Nobody of theirs fights on: a man crawling or running about the field is not waited for beyond the time to ride him down.)
                progress.Beaten = seen.Standing <= 0 ? progress.Beaten + dt : 0;
                if (Mistake == null && (seen.EnemyLeft == 0 || progress.Beaten >= BattleTutorialSpec.BeatenFor)) progress.Won = true;
            }
            if (Mistake == null && Step != null && Step.Done(progress)) Done = true;
        }

        /// <summary>The mistake shown and its guide put away: the step goes on, no other stopping it for BATTLE_TUTORIAL.mistakeGrace s.</summary>
        public void ClearMistake()
        {
            Mistake = null;
            _graceUntil = _time + BattleTutorialSpec.MistakeGrace;
        }

        public BattleStep Next()
        {
            if (Finished) return null;
            Index += 1;
            Progress = new BattleProgress();
            Done = false;
            Mistake = null;
            if (Index >= _steps.Count) Finished = true;
            return Step;
        }

        public BattleStep RestartAt(string key)
        {
            int at = BattleSteps.IndexOf(_steps, key);
            if (at < 0) return null;
            Index = at;
            Progress = new BattleProgress();
            Done = false;
            Finished = false;
            Mistake = null;
            return Step;
        }
    }

    /// <summary>
    /// battletutorial.js:410 createBattleWatch(world, { generalId, corner, enemy }): the battle's watcher. `See()` each frame reads the world for the
    /// run, the world's events from where it last read them. Also ShotCentre, EnemyCentre and EnemyFacing for the guides.
    /// </summary>
    public sealed class BattleWatch
    {
        private readonly World _world;
        private readonly int _generalId;
        private readonly string _corner, _enemy;
        private readonly Fighter _general;
        private int _cursor;
        private bool _wasHolding;

        public readonly int EnemyStart;
        /// <summary>The matchlock's effective range (ai.js effectiveRange), read once from a gun in a gunner's hands; 0 with none.</summary>
        public readonly double Range;

        public BattleWatch(AiData d, World world, int generalId, string corner = "red", string enemy = "blue")
        {
            _world = world;
            _generalId = generalId;
            _corner = corner;
            _enemy = enemy;
            _cursor = world.Events.Count;
            _wasHolding = CommandFns.HoldingFire(world, corner);
            int enemies = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == enemy) enemies++;
            EnemyStart = enemies != 0 ? enemies : 1;
            _general = generalId >= 0 && generalId < world.Fighters.Count ? world.Fighters[generalId] : null;
            // (One who has drawn his sword since still has it: the gun put by, `stowed.weapon`.)
            Weapon gun = null;
            for (int i = 0; i < world.Fighters.Count && gun == null; i++)
            {
                Fighter fighter = world.Fighters[i];
                Weapon[] held = { fighter.Weapon, fighter.OffWeapon, (fighter.Stowed.Object as Keep)?.Weapon };
                for (int w = 0; w < held.Length && gun == null; w++) if (held[w]?.Spec?.Shot != null && held[w].Kind == "matchlock") gun = held[w];
            }
            for (int i = 0; i < world.Fighters.Count && gun == null; i++) if (world.Fighters[i].Weapon?.Spec?.Shot != null) gun = world.Fighters[i].Weapon;
            Range = gun != null ? AiFns.EffectiveRange(d, world.Tables, gun) : 0;
        }

        /// <summary>`fighter.guardOf === undefined`: never one of a general's guard (a guard let go holds null, where the key log tells it).</summary>
        private static bool NoGuardOf(Fighter fighter) => fighter.GuardOf == null && ((IJsKeyLogged)fighter).KeyLog?.Has("guardOf") != true;

        /// <summary>His gunners: his side's men on foot, not him, no guard, not out.</summary>
        private List<Fighter> ShotMen()
        {
            var men = new List<Fighter>();
            for (int i = 0; i < _world.Fighters.Count; i++)
            {
                Fighter fighter = _world.Fighters[i];
                if (fighter.Corner == _corner && fighter.Id != _generalId && fighter.Mount == null && NoGuardOf(fighter) && fighter.State != "out") men.Add(fighter);
            }
            return men;
        }

        private List<Fighter> Foes() => _world.Fighters.FindAll(fighter => fighter.Corner == _enemy && BattleTutorialFns.StandingUp(fighter));

        public double[] ShotCentre() => BattleTutorialFns.MiddleOf(ShotMen());
        public double[] EnemyCentre() => BattleTutorialFns.MiddleOf(Foes());

        /// <summary>The way the spearmen's line faces: from their middle toward his gunners' (or toward him, with none left).</summary>
        public double[] EnemyFacing()
        {
            double[] from = BattleTutorialFns.MiddleOf(Foes());
            double[] to = BattleTutorialFns.MiddleOf(ShotMen()) ?? BattleTutorialFns.Spot(_general);
            if (from == null) return new double[] { -1, 0 };
            double length = Js.Or(JsMath.Hypot(to[0] - from[0], to[1] - from[1]), 1);
            return new[] { (to[0] - from[0]) / length, (to[1] - from[1]) / length };
        }

        /// <summary>Forget the events till now (the part begun again, or a guide put away).</summary>
        public void Skip()
        {
            _cursor = _world.Events.Count;
            _wasHolding = CommandFns.HoldingFire(_world, _corner);
        }

        public BattleSeen See()
        {
            World world = _world;
            Command order = BattleTutorialFns.NewestOrder(world, _corner);
            List<Fighter> standing = Foes();
            List<Fighter> gunners = ShotMen();
            double[] facing = EnemyFacing();
            var strikes = new List<BattleStrike>();
            for (; _cursor < world.Events.Count; _cursor += 1)
            {
                SimEvent e = world.Events[_cursor];
                // A blow landed or a man ridden down, by the general or one of his retainers, on a spearman.
                double? struck = e.Kind == "landed" ? e.Defender : e.Kind == "trampled" ? e.Fighter : null;
                if (struck == null || e.Attacker == null) continue;
                Fighter victim = struck.Value >= 0 && struck.Value < world.Fighters.Count ? world.Fighters[(int)struck.Value] : null;
                Fighter striker = e.Attacker.Value >= 0 && e.Attacker.Value < world.Fighters.Count ? world.Fighters[(int)e.Attacker.Value] : null;
                if (victim == null || striker == null || victim.Corner != _enemy) continue;
                bool byGeneral = striker.Id == _generalId;
                bool byGuard = striker.GuardOf == _generalId;
                if (!byGeneral && !byGuard) continue;
                strikes.Add(new BattleStrike { ByGeneral = byGeneral, ByGuard = byGuard, Rear = BattleTutorialFns.StruckFromBehind(victim, striker, facing) });
            }
            bool holding = CommandFns.HoldingFire(world, _corner);
            var ours = gunners.ConvertAll(BattleTutorialFns.Spot);
            var theirs = standing.ConvertAll(BattleTutorialFns.Spot);
            int left = 0;
            // (Still in the fight: up, down or running, not out or fled. Broken men running are still there to be ridden down.)
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == _enemy && world.Fighters[i].State != "out" && world.Fighters[i].Fled != true) left++;
            var seen = new BattleSeen
            {
                Order = order != null ? new BattleOrderSeen { Kind = order.Kind, Serial = order.Serial } : null,
                Formed = order?.Places != null ? BattleTutorialFns.FormedShare(order.Places, id => id >= 0 && id < world.Fighters.Count && world.Fighters[id].State != "out" ? BattleTutorialFns.Spot(world.Fighters[id]) : null) : 0,
                Advanced = order?.Kind == "advance" && order.Offset != null ? JsMath.Hypot(order.Offset[0], order.Offset[1]) : 0,
                Holding = holding,
                WasHolding = _wasHolding,
                Nearest = BattleTutorialFns.NearestApart(ours, theirs),
                Range = Range,
                Standing = (double)standing.Count / EnemyStart,
                EnemyLeft = left,
                Strikes = strikes,
                GeneralOut = _general == null || _general.State == "out" || _general.Fled == true,
                ShotLeft = gunners.Count,
            };
            _wasHolding = holding;
            return seen;
        }
    }
}
