// src/tutorial.js (lane E-MODES): the training yard's tutorial as plain data and functions, one control at a time. A card says what to do, in
// the words of the hand in use (a finger, or a mouse and keys); the step is done when the player has done it, and the next comes. The steps
// and their progress (TutorialRun), and what the yard makes of the knight's end (KnightWatch). The card itself (installTutorial) is the menu's;
// the yard's staging (main.js) is YardStage.cs.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Tutorial
{
    /// <summary>tutorial.js:16 TUTORIAL: the yard's figures.</summary>
    public static class TutorialSpec
    {
        /// <summary>px between the card and the buttons it drops under (keepClear).</summary>
        public const double ClearGap = 8;
        /// <summary>s a step's card shows as a box before only its words stay over the fight.</summary>
        public const double FadeAfter = 4;
        /// <summary>rad of view turned to finish looking about.</summary>
        public const double LookFor = 1.6;
        /// <summary>m walked, and within how far of the partner (m), to finish moving.</summary>
        public const double WalkFor = 1;
        public const double NearFrom = 2.6;
        /// <summary>Different attacks made to finish striking.</summary>
        public const int Strikes = 3;
        /// <summary>s with the guard held (if no blow has been met on it).</summary>
        public const double GuardFor = 4;
        /// <summary>s a done step's card shows its tick before the next.</summary>
        public const double DoneSeconds = 0.9;
        /// <summary>s the closing card stays before the menu.</summary>
        public const double FinishSeconds = 7;
        /// <summary>s between the partner's swings at the guard step.</summary>
        public const double SwingEvery = 2.2;
        /// <summary>m run (the run held, on his feet) to finish the jump and run.</summary>
        public const double RunFor = 3;
        /// <summary>Arrows loosed, if none has gone into Edric, to finish shooting (six, so three wild shots do not pass for it).</summary>
        public const int Arrows = 6;
        /// <summary>Blows landed bare-handed (or a hold taken) to finish the brawl.</summary>
        public const int BrawlHits = 2;
        /// <summary>The step the yard starts again from when the player dies (or the knight dies other than by the execution): the knight's first.</summary>
        public const string RestartFrom = "deflect";
        /// <summary>s of world time an execution's blow and his going out may lie apart and still be one thing; the wait on a death before calling it something else.</summary>
        public const double ExecutionGrace = 0.25;
        /// <summary>Where a visitor's having been through the yard is kept (the JS's storage key; the menu's prefs map it: D59).</summary>
        public const string StorageKey = "gladiator.tutorialDone";
    }

    /// <summary>A step of the yard (tutorial.js TUTORIAL_STEPS' entry): its words in English and Chinese, what the yard stages as it begins, whether it is the finale.</summary>
    public sealed class TutorialStep
    {
        public readonly string Key, Title, Touch, Mouse;
        /// <summary>tutorial.js:226 TUTORIAL_STEPS_ZH[key].</summary>
        public readonly string ZhTitle, ZhTouch, ZhMouse;
        /// <summary>What the yard does as the step begins (main.js yardStage), or null.</summary>
        public readonly string Stage;
        public readonly bool Finale;

        public TutorialStep(string key, string title, string touch, string mouse, string zhTitle, string zhTouch, string zhMouse, string stage = null, bool finale = false)
        {
            Key = key; Title = title; Touch = touch; Mouse = mouse; ZhTitle = zhTitle; ZhTouch = zhTouch; ZhMouse = zhMouse; Stage = stage; Finale = finale;
        }

        /// <summary>tutorial.js:327 tutorialWords(step, field): the step's words in the language asked for ('zh', else English; a Chinese word missing is the English).</summary>
        public string Words(string field, string lang)
        {
            bool zh = lang == "zh";
            switch (field)
            {
                case "title": return zh && !string.IsNullOrEmpty(ZhTitle) ? ZhTitle : Title;
                case "touch": return zh && !string.IsNullOrEmpty(ZhTouch) ? ZhTouch : Touch;
                case "mouse": return zh && !string.IsNullOrEmpty(ZhMouse) ? ZhMouse : Mouse;
                default: throw new ArgumentException("a step's words are title, touch or mouse, not " + field);
            }
        }

        /// <summary>The step's done rule (tutorial.js TUTORIAL_STEPS' `done`), from its progress.</summary>
        public bool Done(TutorialProgress p)
        {
            switch (Key)
            {
                case "look": return p.Look >= TutorialSpec.LookFor;
                case "move": return p.Walked >= TutorialSpec.WalkFor && p.Near;
                case "lock": return p.Locked;
                case "strike": return p.Kinds.Count >= TutorialSpec.Strikes;
                case "combo": return p.Combos >= 1;
                case "shove": return p.Holds >= 1;
                case "guard": return p.Blocked >= 1 || p.Guarded >= TutorialSpec.GuardFor;
                case "evade": return p.Evaded >= 1 && p.Rolled >= 1;
                case "pickUp": return p.Armed;
                case "unlock": return p.LockRead && !p.Locked;
                case "jumpRun": return p.Ran >= TutorialSpec.RunFor && p.Landed >= 1;
                case "bow": return p.Bow;
                case "shoot": return p.ArrowHits >= 1 || p.Loosed >= TutorialSpec.Arrows;
                case "sidearm": return p.Sidearm;
                case "brawl": return p.Unarmed && p.Hits >= TutorialSpec.BrawlHits;
                case "armour": return p.Armoured;
                case "deflect": return p.Deflected >= 1;
                case "bigDeflect": return p.BigDeflected >= 1;
                // Only his death by the execution ends it: a knight who lives through it fights on, and the step stays.
                case "execute": return p.Executed && p.FoeOut;
                default: return false;
            }
        }
    }

    public static class TutorialSteps
    {
        /// <summary>Where the yard is cut in two: the basics up to here (look, move, lock, strike, combo, shove, guard, evade), the second lesson from it on.</summary>
        public const string SecondFrom = "pickUp";

        /// <summary>
        /// A lesson's steps, in the yard's order: "basics" its first eight, "arms" the rest (the sword taken up again, jump and run, the bow, wrestling, armour, the knight and the
        /// deflect); any other key the whole yard, as the web has it.
        /// </summary>
        public static IReadOnlyList<TutorialStep> Of(string lesson)
        {
            IReadOnlyList<TutorialStep> all = All;
            if (lesson != TutorialGuide.Basics && lesson != TutorialGuide.Arms) return all;
            int cut = IndexOf(all, SecondFrom);
            var steps = new List<TutorialStep>();
            for (int i = lesson == TutorialGuide.Basics ? 0 : cut; i < (lesson == TutorialGuide.Basics ? cut : all.Count); i++) steps.Add(all[i]);
            return steps;
        }

        /// <summary>tutorial.js:93 TUTORIAL_STEPS with :226 TUTORIAL_STEPS_ZH: the steps, in order.</summary>
        public static IReadOnlyList<TutorialStep> All => new List<TutorialStep>
        {
            new TutorialStep("look", "Look around",
                "Drag <b>anywhere</b> off the stick and the buttons to turn the view. Pinch with two fingers to zoom.",
                "Drag with the <b>right mouse button</b> (or the left, anywhere off the stick) to turn the view. The wheel zooms.",
                "看看四周",
                "在摇杆和按键以外的<b>任意位置</b>拖动，转动视角。双指捏合缩放。",
                "按住<b>鼠标右键</b>拖动（或左键，在摇杆以外的任意位置）转动视角。滚轮缩放。",
                stage: null, finale: false),
            new TutorialStep("move", "Move",
                "Drag the <b>stick</b> at the bottom left. Push it to the edge to run while you hold it there (weapon down, no guard). Walk up to Edric.",
                "<b>W A S D</b> or the <b>arrow keys</b> walk the way the camera looks; <b>Shift</b> runs while held (weapon down, no guard). Walk up to Edric.",
                "移动",
                "拖动左下角的<b>摇杆</b>。推到边上并按住就是奔跑（兵器放低，没有格挡）。走到埃德里克跟前。",
                "<b>W A S D</b> 或<b>方向键</b>朝镜头方向走；按住 <b>Shift</b> 奔跑（兵器放低，没有格挡）。走到埃德里克跟前。",
                stage: null, finale: false),
            new TutorialStep("lock", "Lock on",
                "Tap <b>Lock</b> (the target sight, left of Crawl). You face Edric as you move, and the camera keeps you both in view.",
                "Press <b>Tab</b> to lock on. You face Edric as you move, and the camera keeps you both in view.",
                "锁定",
                "点<b>锁定</b>（准星图标，在“爬行”左边）。移动时你会一直面朝埃德里克，镜头把你们俩都框在画面里。",
                "按 <b>Tab</b> 锁定。移动时你会一直面朝埃德里克，镜头把你们俩都框在画面里。",
                stage: null, finale: false),
            new TutorialStep("strike", "Strike",
                "<b>Tap Edric where to cut</b>: head, body or legs, left or right (with the Buttons controls, a coloured button). Each colour is a kind of blow. Make <b>three different</b> cuts.",
                "<b>Click Edric where to cut</b>: head, body or legs, left or right (with the Buttons controls, a coloured button or keys 1–6). Make <b>three different</b> cuts.",
                "出招",
                "<b>在埃德里克身上点你要砍的地方</b>：头、身子或腿，左边或右边（用“按键”操作时，点彩色按键）。每种颜色是一种招式。砍出<b>三种不同</b>的招。",
                "<b>在埃德里克身上点你要砍的地方</b>：头、身子或腿，左边或右边（用“按键”操作时，点彩色按键或按 1–6）。砍出<b>三种不同</b>的招。",
                stage: "teachPad", finale: false),
            new TutorialStep("combo", "Combination",
                "<b>Tap the same place twice, quickly</b>: the cut, then the next one after it, a combination.",
                "<b>Click the same place twice, quickly</b>: the cut, then the next one after it, a combination.",
                "连招",
                "<b>在同一个地方快速连点两下</b>：一刀下去，紧跟着下一刀，这就是连招。",
                "<b>在同一个地方快速连点两下</b>：一刀下去，紧跟着下一刀，这就是连招。",
                stage: null, finale: false),
            new TutorialStep("shove", "Shove",
                "<b>Press and hold</b> anywhere to shove him back. On a man who is down, it holds him down.",
                "<b>Press and hold</b> the mouse button to shove him back. On a man who is down, it holds him down.",
                "推搡",
                "在任意位置<b>按住不放</b>，把他推开。对方倒地时，这一下能把他按住。",
                "<b>按住</b>鼠标键不放，把他推开。对方倒地时，这一下能把他按住。",
                stage: null, finale: false),
            new TutorialStep("guard", "Guard",
                "Edric swings at you now. <b>Hold Guard {icon:shield}</b>: your sword blocks every blow as long as you hold it.",
                "Edric swings at you now. <b>Hold T</b>: your sword blocks every blow as long as you hold it.",
                "格挡",
                "埃德里克要朝你挥过来了。<b>按住格挡 {icon:shield}</b>：只要按着，你的剑就会架住每一击。",
                "埃德里克要朝你挥过来了。<b>按住 T</b>：只要按着，你的剑就会架住每一击。",
                stage: "swing", finale: false),
            new TutorialStep("evade", "Evade",
                "Edric swings again. Tap <b>Step out</b> (right edge) as the blow comes: your whole body goes out of its way. Then <b>run at him</b> (the stick to its edge) and tap Step out: going forward that fast, you <b>dive into a roll</b>.",
                "Edric swings again. Press <b>E</b> (Step out) as the blow comes: your whole body goes out of its way. Then <b>run at him</b> (Shift and W) and press E: going forward that fast, you <b>dive into a roll</b>.",
                "闪避",
                "埃德里克又挥过来了。趁那一下打来时点<b>闪身</b>（右侧）：整个人让开这一击。然后<b>朝他跑过去</b>（摇杆推到边）再点闪身：冲得这么快，你会<b>扑地前滚</b>。",
                "埃德里克又挥过来了。趁那一下打来时按 <b>E</b>（闪身）：整个人让开这一击。然后<b>朝他跑过去</b>（Shift 加 W）再按 E：冲得这么快，你会<b>扑地前滚</b>。",
                stage: "swing", finale: false),
            new TutorialStep("pickUp", "The special button",
                "Your sword is knocked from your hands. The <b>special button</b> (top of the right edge) changes with the moment: now it says <b>Pick up {icon:hand}</b>. Tap it.",
                "Your sword is knocked from your hands. The <b>special action</b> changes with the moment: now it is <b>Pick up {icon:hand}</b>. Press <b>F</b>.",
                "特殊键",
                "你的剑被打飞了。<b>特殊键</b>（右侧最上方）会随情况变化：现在它写着<b>捡起 {icon:hand}</b>。点它。",
                "你的剑被打飞了。<b>特殊动作</b>会随情况变化：现在是<b>捡起 {icon:hand}</b>。按 <b>F</b>。",
                stage: "disarm", finale: false),
            new TutorialStep("unlock", "Let go",
                "Tap the lit <b>Lock</b> again to let go of Edric. The camera follows behind you again.",
                "Press <b>Tab</b> again to let go of Edric. The camera follows behind you again.",
                "解除锁定",
                "再点一下亮着的<b>锁定</b>，放开埃德里克。镜头又回到你身后。",
                "再按一下 <b>Tab</b>，放开埃德里克。镜头又回到你身后。",
                stage: null, finale: false),
            new TutorialStep("jumpRun", "Jump and run",
                "Push the <b>stick</b> to its edge and hold it there to <b>run</b> a few strides, and tap <b>Jump</b> (right edge, over Guard). How high you go is your body: legs, weight, armour, how tired.",
                "Hold <b>Shift</b> as you walk to <b>run</b> a few strides, and press <b>Space</b> to jump. How high you go is your body: legs, weight, armour, how tired.",
                "跑与跳",
                "把<b>摇杆</b>推到边上按住，<b>跑</b>上几步，再点<b>跳跃</b>（右侧，格挡上方）。跳多高全看你这副身子：腿力、体重、盔甲、累不累。",
                "走的时候按住 <b>Shift</b>，<b>跑</b>上几步，再按<b>空格</b>跳跃。跳多高全看你这副身子：腿力、体重、盔甲、累不累。",
                stage: null, finale: false),
            new TutorialStep("bow", "The bow",
                "A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special button says <b>Pick up {icon:hand}</b>. Tap it (your sword is left on the sand).",
                "A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special action is <b>Pick up {icon:hand}</b>. Press <b>F</b> (your sword is left on the sand).",
                "弓",
                "沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊键写着<b>捡起 {icon:hand}</b>。点它（你的刀就留在沙地上）。",
                "沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊动作是<b>捡起 {icon:hand}</b>。按 <b>F</b>（你的刀就留在沙地上）。",
                stage: "bow", finale: false),
            new TutorialStep("shoot", "Shoot",
                "Face Edric (Lock helps) and tap the special button, now <b>Fire {icon:target}</b>: you draw and loose. Put an arrow into him, or loose six.",
                "Face Edric (Tab helps) and press <b>F</b>, now <b>Fire {icon:target}</b>: you draw and loose. Put an arrow into him, or loose six.",
                "射箭",
                "面朝埃德里克（锁定更方便），点特殊键，现在是<b>开火 {icon:target}</b>：开弓放箭。射中他一箭，或者射出六箭。",
                "面朝埃德里克（按 Tab 更方便），按 <b>F</b>，现在是<b>开火 {icon:target}</b>：开弓放箭。射中他一箭，或者射出六箭。",
                stage: null, finale: false),
            new TutorialStep("sidearm", "The sidearm",
                "Up close a bow is no use. Tap <b>Sidearm {icon:blade}</b> (by the special button): the bow goes over your back and the short sword comes out. Tap it again later to take the bow up.",
                "Up close a bow is no use. Press <b>.</b> (Sidearm): the bow goes over your back and the short sword comes out. Press it again later to take the bow up.",
                "副武器",
                "贴身了，弓就没用了。点<b>副武器 {icon:blade}</b>（特殊键旁边）：弓背到身后，拔出短刀。以后再点一下，又把弓拿起来。",
                "贴身了，弓就没用了。按 <b>.</b>（副武器）：弓背到身后，拔出短刀。以后再按一下，又把弓拿起来。",
                stage: null, finale: false),
            new TutorialStep("brawl", "Brawl",
                "Edric lets his staff fall and comes at you with his fists. Up close, the special button says <b>Wrestle {icon:hold}</b>: tap it to let your blade fall too, then <b>land two blows</b> on him, or take hold of him.",
                "Edric lets his staff fall and comes at you with his fists. Up close, the special action is <b>Wrestle {icon:hold}</b>: press <b>F</b> to let your blade fall too, then <b>land two blows</b> on him, or take hold of him.",
                "徒手搏斗",
                "埃德里克扔下棍子，挥拳朝你过来。贴近了，特殊键写着<b>弃械角力 {icon:hold}</b>：点它，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。",
                "埃德里克扔下棍子，挥拳朝你过来。贴近了，特殊动作是<b>弃械角力 {icon:hold}</b>：按 <b>F</b>，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。",
                stage: "brawl", finale: false),
            new TutorialStep("armour", "Armour",
                "A samurai's <b>armour</b> stands on its frame in the yard, lit in gold: a tōsei gusoku, helmet and all. Walk to it and tap the special button, <b>Put on {icon:armour}</b>. Your swords come with it.",
                "A samurai's <b>armour</b> stands on its frame in the yard, lit in gold: a tōsei gusoku, helmet and all. Walk to it and press <b>F</b>, <b>Put on {icon:armour}</b>. Your swords come with it.",
                "披甲",
                "院子里的甲架上立着一副武士的<b>铠甲</b>，金光闪闪：当世具足，连头盔在内。走过去点特殊键，<b>穿上 {icon:armour}</b>。两口刀也一并佩上。",
                "院子里的甲架上立着一副武士的<b>铠甲</b>，金光闪闪：当世具足，连头盔在内。走过去按 <b>F</b>，<b>穿上 {icon:armour}</b>。两口刀也一并佩上。",
                stage: "armour", finale: false),
            new TutorialStep("deflect", "Deflect",
                "A knight comes at you with a sword, for real. As his blow comes, <b>tap Deflect {icon:shield}</b> (the Guard button, with a blade in hand): your blade turns it aside, and he stands open for your answer. Held, the guard only blocks. <b>Deflect one blow.</b>",
                "A knight comes at you with a sword, for real. As his blow comes, <b>tap T</b>: your blade turns it aside, and he stands open for your answer. Held, the guard only blocks. <b>Deflect one blow.</b>",
                "弹刀",
                "一名骑士提剑朝你杀来，动真格的。他那一剑打来时，<b>轻点弹反 {icon:shield}</b>（手里有刀时，格挡键就是弹反）：你的刀把它拨开，他便露出破绽，任你还击。按住不放只能格挡。<b>弹开一剑。</b>",
                "一名骑士提剑朝你杀来，动真格的。他那一剑打来时，<b>轻点 T</b>：你的刀把它拨开，他便露出破绽，任你还击。按住不放只能格挡。<b>弹开一剑。</b>",
                stage: "knight", finale: false),
            new TutorialStep("bigDeflect", "The big deflect",
                "Now wait for it: tap Deflect <b>at the very last moment</b>, just as his blow is about to land. Timed that late, the deflect throws him wide open: his guard gone, a red point on his helm.",
                "Now wait for it: tap <b>T at the very last moment</b>, just as his blow is about to land. Timed that late, the deflect throws him wide open: his guard gone, a red point on his helm.",
                "大弹刀",
                "这回要沉住气：在他那一剑<b>就要落下的最后一刻</b>才点弹反。时机卡得这么晚，弹刀会把他整个人震开：门户大开，头盔上亮起一个红点。",
                "这回要沉住气：在他那一剑<b>就要落下的最后一刻</b>才按 <b>T</b>。时机卡得这么晚，弹刀会把他整个人震开：门户大开，头盔上亮起一个红点。",
                stage: null, finale: false),
            new TutorialStep("execute", "Execute",
                "While the <b>red point</b> shows on him, <b>tap him</b> (or the special button, <b>Finish him {icon:knife}</b>): your point goes in through the sights of his helm. If the moment passes, big-deflect him again.",
                "While the <b>red point</b> shows on him, <b>click him</b> (or press <b>F</b>, <b>Finish him</b>): your point goes in through the sights of his helm. If the moment passes, big-deflect him again.",
                "处决",
                "他身上亮着<b>红点</b>时，<b>点他</b>（或点特殊键，<b>补刀 {icon:knife}</b>）：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。",
                "他身上亮着<b>红点</b>时，<b>点他</b>（或按 <b>F</b>，<b>补刀</b>）：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。",
                stage: null, finale: true),
        };

        /// <summary>The index of the step of `key` in `steps`, or -1.</summary>
        public static int IndexOf(IReadOnlyList<TutorialStep> steps, string key)
        {
            for (int i = 0; i < steps.Count; i++) if (steps[i].Key == key) return i;
            return -1;
        }
    }

    /// <summary>tutorial.js:330 freshProgress(): a step's progress, from nothing.</summary>
    public sealed class TutorialProgress
    {
        public double Look, Walked;
        public bool Near, Locked;
        /// <summary>The lock has been read in this step: before, "not locked" is only the empty progress, and a turn of the view passed the step.</summary>
        public bool LockRead;
        public OrderedSet<string> Kinds = new OrderedSet<string>();
        public double Combos, Holds, Blocked, Guarded;
        public bool Armed;
        public double Landed, Evaded, Rolled, Ran;
        public bool Bow;
        public double Loosed, ArrowHits;
        public bool Sidearm, Unarmed;
        public double Hits;
        public bool Armoured;
        public double Deflected, BigDeflected;
        public bool Executed, FoeOut;
    }

    /// <summary>
    /// What the yard reports each frame (tutorial.js observe's `state`): walked (m this frame), near, locked, guarding, blocked (blows met this
    /// frame), armed, landed (jumps landed), evaded and rolled, ran (m run), bow, loosed and arrowHits, sidearm, unarmed, hits (bare-handed blows
    /// landed or holds taken), armoured, deflected and bigDeflected, executed, foeOut. A count absent is 0, a flag absent false.
    /// </summary>
    public sealed class YardSeen
    {
        public double Walked, Blocked, Landed, Evaded, Rolled, Ran, Loosed, ArrowHits, Hits, Deflected, BigDeflected;
        public bool Near, Locked, Guarding, Armed, Bow, Sidearm, Unarmed, Armoured, Executed, FoeOut;
    }

    /// <summary>
    /// tutorial.js:347 createTutorialRun(steps): one run through the steps. `Signal(kind, detail)` takes what the controls report ('look' rad,
    /// 'strike' move, 'combo', 'hold', 'lock', 'unlock'); `Observe(seen, dt)` the yard each frame.
    /// </summary>
    public sealed class TutorialRun
    {
        private readonly IReadOnlyList<TutorialStep> _steps;

        public TutorialRun(IReadOnlyList<TutorialStep> steps = null)
        {
            _steps = steps ?? TutorialSteps.All;
            Progress = new TutorialProgress();
        }

        public int Index { get; private set; }
        public TutorialStep Step => Index >= 0 && Index < _steps.Count ? _steps[Index] : null;
        public bool Finished { get; private set; }
        /// <summary>Done, and waiting for the next step to be called up.</summary>
        public bool Done { get; private set; }
        public TutorialProgress Progress { get; private set; }

        private void Check()
        {
            if (!Done && Step != null && Step.Done(Progress)) Done = true;
        }

        /// <summary>What the controls report: 'look' (detail: rad turned), 'strike' (detail: the move), 'combo', 'hold', 'lock', 'unlock'.</summary>
        public void Signal(string kind, object detail = null)
        {
            if (Finished || Done) return;
            TutorialProgress progress = Progress;
            if (kind == "look") progress.Look += detail is double rad ? rad : 0;
            else if (kind == "strike") progress.Kinds.Add(detail as string);
            else if (kind == "combo") progress.Combos += 1;
            else if (kind == "hold") progress.Holds += 1;
            else if (kind == "lock" || kind == "unlock")
            {
                progress.Locked = kind == "lock";
                progress.LockRead = true;
            }
            Check();
        }

        public void Observe(YardSeen state, double dt)
        {
            if (Finished || Done) return;
            TutorialProgress progress = Progress;
            progress.Walked += state.Walked;
            progress.Near = state.Near;
            progress.Locked = state.Locked;
            progress.LockRead = true;
            progress.Armed = state.Armed;
            progress.Blocked += state.Blocked;
            progress.Landed += state.Landed;
            progress.Evaded += state.Evaded;
            progress.Rolled += state.Rolled;
            progress.Ran += state.Ran;
            progress.Bow = state.Bow;
            progress.Loosed += state.Loosed;
            progress.ArrowHits += state.ArrowHits;
            progress.Sidearm = state.Sidearm;
            progress.Unarmed = state.Unarmed;
            // (Blows count once his hands are empty: a cut with the short sword is not the brawl.)
            if (state.Unarmed) progress.Hits += state.Hits;
            progress.Armoured = state.Armoured;
            progress.Deflected += state.Deflected;
            progress.BigDeflected += state.BigDeflected;
            progress.Executed = state.Executed;
            progress.FoeOut = state.FoeOut;
            // The knight dead of the execution before his last step: on to it (its progress kept, so it is done at once).
            int finale = -1;
            for (int i = 0; i < _steps.Count && finale < 0; i++) if (_steps[i].Finale) finale = i;
            int from = TutorialSteps.IndexOf(_steps, TutorialSpec.RestartFrom);
            if (progress.Executed && progress.FoeOut && finale > Index && from >= 0 && Index >= from) Index = finale;
            if (state.Guarding) progress.Guarded += dt;
            Check();
        }

        /// <summary>On to the next step (done or skipped): its progress from nothing. Returns the new step, or null at the end.</summary>
        public TutorialStep Next()
        {
            if (Finished) return null;
            Index += 1;
            Progress = new TutorialProgress();
            Done = false;
            if (Index >= _steps.Count) Finished = true;
            return Step;
        }

        /// <summary>Back (or on) to the step of `key`, its progress from nothing (the player died in the knight's steps). Returns it, or null if none.</summary>
        public TutorialStep RestartAt(string key)
        {
            int at = TutorialSteps.IndexOf(_steps, key);
            if (at < 0) return null;
            Index = at;
            Progress = new TutorialProgress();
            Done = false;
            Finished = false;
            return Step;
        }
    }

    /// <summary>
    /// tutorial.js:428 createKnightWatch(grace): what the yard makes of the knight's end, frame by frame. `See(time, blows, foeOut, foeUp, playerOut)`
    /// (world time s; the times of execution blows by the player on him seen this frame) returns 'executed' (he went out after an execution's
    /// blow without standing again in between, or within the grace before it was counted), 'restart' (the player out; or the knight out with no
    /// such blow, once the grace has passed with none) or null. A blow he lives through (seen standing after the grace) is forgotten.
    /// </summary>
    public sealed class KnightWatch
    {
        private readonly double _grace;
        private double? _blowAt;
        private double? _outAt;

        public KnightWatch(double grace = TutorialSpec.ExecutionGrace) { _grace = grace; }

        public string See(double time, IReadOnlyList<double> blows = null, bool foeOut = false, bool foeUp = false, bool playerOut = false)
        {
            if (playerOut) return "restart";
            for (int i = 0; blows != null && i < blows.Count; i++) _blowAt = blows[i];
            if (_blowAt != null && foeUp && !foeOut && time - _blowAt.Value > _grace) _blowAt = null;
            if (!foeOut)
            {
                _outAt = null;
                return null;
            }
            _outAt ??= time;
            // (Out after the blow without having stood again since, or out a moment before it was counted home.)
            if (_blowAt != null && _outAt.Value >= _blowAt.Value - _grace) return "executed";
            return time - _outAt.Value > _grace ? "restart" : null;
        }
    }
}
