using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// The tutorial's steps said for a pad (the page says them for a finger and for a mouse and keys): by the step's key, with the player's own buttons named in them
    /// (<see cref="PadGlyphs.Fill"/>). A step with no button in its words keeps the ones it has.
    /// </summary>
    public static class PadLessons
    {
        private static readonly Dictionary<string, (string En, string Zh)> Table = new Dictionary<string, (string, string)>
        {
            ["look"] = ("Push the <b>right stick</b> to turn the view.", "推动<b>右摇杆</b>转动视角。"),
            ["move"] = ("The <b>left stick</b> walks the way the camera looks; hold <b>{run}</b> with it to run (weapon down, no guard). Walk up to Edric.",
                "<b>左摇杆</b>朝镜头方向走；同时按住 <b>{run}</b> 奔跑（兵器放低，没有格挡）。走到埃德里克跟前。"),
            ["lock"] = ("Press <b>{lock}</b> to lock on. You face Edric as you move, and the camera keeps you both in view.",
                "按 <b>{lock}</b> 锁定。移动时你会一直面朝埃德里克，镜头把你们俩都框在画面里。"),
            ["strike"] = ("Each button cuts at a place: <b>{head}</b> the head, <b>{fromLeft}</b> and <b>{fromRight}</b> his sides, <b>{body}</b> straight at the body, <b>{legs}</b> the legs. Make <b>three different</b> cuts.",
                "每个键砍一个地方：<b>{head}</b> 头，<b>{fromLeft}</b> 和 <b>{fromRight}</b> 左右两侧，<b>{body}</b> 正中身子，<b>{legs}</b> 腿。砍出<b>三种不同</b>的招。"),
            ["combo"] = ("<b>Press the same button twice, quickly</b>: the cut, then the next one after it, a combination.", "<b>快速连按两下同一个键</b>：一刀下去，紧跟着下一刀，这就是连招。"),
            ["shove"] = ("<b>Hold {special}</b> to shove him back. On a man who is down, it holds him down.", "<b>按住 {special}</b>，把他推开。对方倒地时，这一下能把他按住。"),
            ["guard"] = ("Edric swings at you now. <b>Hold {guard}</b> to block with your sword. A quick tap of it dodges instead.",
                "埃德里克要朝你挥过来了。<b>按住 {guard}</b>，用剑架住。轻点一下则是闪避。"),
            ["evade"] = ("Edric swings again. Press <b>{stepOut}</b> (Step out) as the blow comes: your whole body goes out of its way. Then <b>run at him</b> (the left stick with {run}) and press {stepOut}: going forward that fast, you <b>dive into a roll</b>.",
                "埃德里克又挥过来了。趁那一下打来时按 <b>{stepOut}</b>（闪身）：整个人让开这一击。然后<b>朝他跑过去</b>（左摇杆加 {run}）再按 {stepOut}：冲得这么快，你会<b>扑地前滚</b>。"),
            ["pickUp"] = ("Your sword is knocked from your hands. The <b>special action</b> changes with the moment: now it is <b>Pick up</b>. Press <b>{special}</b>.",
                "你的剑被打飞了。<b>特殊动作</b>会随情况变化：现在是<b>捡起</b>。按 <b>{special}</b>。"),
            ["unlock"] = ("Press <b>{lock}</b> again to let go of Edric. The camera follows behind you again.", "再按一下 <b>{lock}</b>，放开埃德里克。镜头又回到你身后。"),
            ["jumpRun"] = ("Hold <b>{run}</b> as you walk to <b>run</b> a few strides, and press <b>{jump}</b> to jump. How high you go is your body: legs, weight, armour, how tired.",
                "走的时候按住 <b>{run}</b>，<b>跑</b>上几步，再按 <b>{jump}</b> 跳跃。跳多高全看你这副身子：腿力、体重、盔甲、累不累。"),
            ["bow"] = ("A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special action is <b>Pick up</b>. Press <b>{special}</b> (your sword is left on the sand).",
                "沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊动作是<b>捡起</b>。按 <b>{special}</b>（你的刀就留在沙地上）。"),
            ["shoot"] = ("Face Edric ({lock} helps) and press <b>{special}</b>, now <b>Fire</b>: you draw and loose. Put an arrow into him, or loose six.",
                "面朝埃德里克（{lock} 更方便），按 <b>{special}</b>，现在是<b>开火</b>：开弓放箭。射中他一箭，或者射出六箭。"),
            ["sidearm"] = ("Up close a bow is no use. Press <b>{sidearm}</b> (Sidearm): the bow goes over your back and the short sword comes out. Press it again later to take the bow up.",
                "贴身了，弓就没用了。按 <b>{sidearm}</b>（副武器）：弓背到身后，拔出短刀。以后再按一下，又把弓拿起来。"),
            ["brawl"] = ("Edric lets his staff fall and comes at you with his fists. Up close, the special action is <b>Wrestle</b>: press <b>{special}</b> to let your blade fall too, then <b>land two blows</b> on him, or take hold of him.",
                "埃德里克扔下棍子，挥拳朝你过来。贴近了，特殊动作是<b>弃械角力</b>：按 <b>{special}</b>，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。"),
            ["armour"] = ("A samurai's <b>armour</b> stands on its frame in the yard, lit in gold: a tōsei gusoku, helmet and all. Walk to it and press <b>{special}</b>, <b>Put on</b>. Your swords come with it.",
                "院子里的甲架上立着一副武士的<b>铠甲</b>，金光闪闪：当世具足，连头盔在内。走过去按 <b>{special}</b>，<b>穿上</b>。两口刀也一并佩上。"),
            ["deflect"] = ("A knight comes at you with a sword, for real. As his blow comes, <b>tap {guard}</b>: your blade meets it in the guard's first moment and turns it aside. <b>Deflect one blow.</b>",
                "一名骑士提剑朝你杀来，动真格的。他那一剑打来时，<b>轻点 {guard}</b>：你的刀在架起的头一刹那迎上去，把它拨开。<b>弹开一剑。</b>"),
            ["bigDeflect"] = ("Now wait for it: tap <b>{guard} at the very last moment</b>, just as his blow is about to land. Timed that late, the deflect throws him wide open: his guard gone, a red point on his helm.",
                "这回要沉住气：在他那一剑<b>就要落下的最后一刻</b>才按 <b>{guard}</b>。时机卡得这么晚，弹刀会把他整个人震开：门户大开，头盔上亮起一个红点。"),
            ["execute"] = ("While the <b>red point</b> shows on him, press <b>{special}</b>, <b>Finish him</b>: your point goes in through the sights of his helm. If the moment passes, big-deflect him again.",
                "他身上亮着<b>红点</b>时，按 <b>{special}</b>，<b>补刀</b>：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。"),
            ["line"] = ("Your matchlock men stand scattered. <b>Hold {wheel}</b> for the order wheel, push the right stick to <b>Formation</b>, choose <b>Line</b> with the D-pad and let go: they draw up in ranks before you, the guns in front. Wait till they are in their places.",
                "你的铁炮足轻散乱站着。<b>按住 {wheel}</b> 打开号令轮，右摇杆推向<b>阵形</b>，用方向键选<b>横队</b>，松开：他们在你面前排成几列，铁炮在最前。等他们各就各位。"),
            ["toggle"] = ("Try another shape: hold <b>{wheel}</b>, point at <b>Formation</b> and choose with the D-pad a <b>Wedge</b>, a <b>Square</b>, a <b>Crescent</b> or the <b>Original</b>. Then back into <b>Line</b>, and let them dress their ranks.",
                "换一个阵形：按住 <b>{wheel}</b>，指向<b>阵形</b>，用方向键选<b>锥形</b>、<b>方阵</b>或<b>原阵</b>。然后再变回<b>横队</b>，等他们把队列站齐。"),
            ["march"] = ("Hold <b>{wheel}</b> and point at <b>Advance</b>: the line walks toward the spearmen as one body. Then <b>Fall back</b> (slower, still facing them), then <b>Hold</b> to halt.",
                "按住 <b>{wheel}</b>，指向<b>前进</b>：整条横队一齐朝枪兵走去。再选<b>后撤</b>（更慢，仍面朝敌人），然后选<b>坚守</b>停下。"),
            ["fire"] = ("The spearmen come on. Your men <b>hold their fire</b>. A matchlock is no use far off: let them come, and give <b>Fire at will</b> on the wheel (hold <b>{wheel}</b>) when they are <b>about fourteen paces</b> away. Close in, even the balls that miss make them flinch. Too soon wastes the volley; too late and they are on you.",
                "枪兵压上来了。你的人<b>不许开火</b>。铁炮离远了没用：放他们过来，等到<b>大约十四步</b>远时在号令轮上（按住 <b>{wheel}</b>）选<b>自由开火</b>。离得近了，连打偏的弹丸都能吓得他们一缩。开早了白费一轮齐射，开晚了他们就冲到眼前了。"),
        };

        /// <summary>The step's words for a pad, its buttons still marked; null where the step has none of its own.</summary>
        public static string Of(string step, Lang lang) => step != null && Table.TryGetValue(step, out var words) ? lang == Lang.Zh ? words.Zh : words.En : null;

        public static IEnumerable<string> Steps => Table.Keys;
    }
}
