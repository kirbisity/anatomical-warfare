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
            ["guard"] = ("Edric swings at you now. <b>Hold {guard}</b>: your sword blocks every blow as long as you hold it.",
                "埃德里克要朝你挥过来了。<b>按住 {guard}</b>：只要按着，你的剑就会架住每一击。"),
            ["evade"] = ("Press <b>{stepOut}</b> as his blow comes: you step out of its way. Then <b>run at him</b> ({run}) and press {stepOut}: you <b>dive into a roll</b>.",
                "他打来时按 <b>{stepOut}</b>：整个人让开。然后<b>朝他跑过去</b>（{run}）再按 {stepOut}：<b>扑地前滚</b>。"),
            ["pickUp"] = ("Your sword is knocked from your hands. The <b>special action</b> changes with the moment: now it is <b>Pick up</b>. Press <b>{special}</b>.",
                "你的剑被打飞了。<b>特殊动作</b>会随情况变化：现在是<b>捡起</b>。按 <b>{special}</b>。"),
            ["unlock"] = ("Press <b>{lock}</b> again to let go of Edric. The camera follows behind you again.", "再按一下 <b>{lock}</b>，放开埃德里克。镜头又回到你身后。"),
            ["jumpRun"] = ("Hold <b>{run}</b> to <b>run</b> a few strides, then press <b>{jump}</b> to jump.",
                "按住 <b>{run}</b> <b>跑</b>上几步，再按 <b>{jump}</b> 跳跃。"),
            ["bow"] = ("A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special action is <b>Pick up</b>. Press <b>{special}</b> (your sword is left on the sand).",
                "沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊动作是<b>捡起</b>。按 <b>{special}</b>（你的刀就留在沙地上）。"),
            ["shoot"] = ("Face Edric ({lock} helps) and press <b>{special}</b>, now <b>Fire</b>: you draw and loose. Put an arrow into him, or loose six.",
                "面朝埃德里克（{lock} 更方便），按 <b>{special}</b>，现在是<b>开火</b>：开弓放箭。射中他一箭，或者射出六箭。"),
            ["sidearm"] = ("Up close a bow is no use. Press <b>{sidearm}</b>: the bow goes over your back and the short sword comes out.",
                "贴身了，弓就没用了。按 <b>{sidearm}</b>：弓背到身后，拔出短刀。"),
            ["brawl"] = ("Edric drops his staff and comes at you with his fists. Press <b>{special}</b> to drop your blade too, then <b>land two blows</b>, or take hold of him.",
                "埃德里克扔下棍子，挥拳过来。按 <b>{special}</b>，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。"),
            ["armour"] = ("A samurai's <b>armour</b> stands in the yard, lit in gold. Walk to it and press <b>{special}</b>: <b>Put on</b>.",
                "院子里立着一副武士的<b>铠甲</b>，金光闪闪。走过去按 <b>{special}</b>：<b>穿上</b>。"),
            ["deflect"] = ("A knight comes at you, for real. As his blow comes, <b>tap {guard}</b>: your blade turns it aside, and he stands open for your answer. Held, the guard only blocks. <b>Deflect one blow.</b>",
                "一名骑士提剑杀来，动真格的。他打来时<b>轻点 {guard}</b>：你的刀把它拨开，他便露出破绽，任你还击。按住不放只能格挡。<b>弹开一剑。</b>"),
            ["bigDeflect"] = ("Now wait for it: tap <b>{guard} at the very last moment</b>. Timed that late, the deflect throws him wide open, with a red point on his helm.",
                "沉住气：在那一剑<b>就要落下的最后一刻</b>才按 <b>{guard}</b>。卡得这么晚，会把他震得门户大开，头盔上亮起一个红点。"),
            ["execute"] = ("While the <b>red point</b> shows on him, press <b>{special}</b>, <b>Finish him</b>: your point goes in through the sights of his helm. If the moment passes, big-deflect him again.",
                "他身上亮着<b>红点</b>时，按 <b>{special}</b>，<b>补刀</b>：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。"),
            ["line"] = ("Your men stand scattered. <b>Hold {wheel}</b>, push the right stick to <b>Formation</b>, choose <b>Line</b> with the D-pad and let go. Wait till they are in their places.",
                "你的人散乱站着。<b>按住 {wheel}</b>，右摇杆推向<b>阵形</b>，用方向键选<b>横队</b>，松开。等他们各就各位。"),
            ["toggle"] = ("Try another shape: hold <b>{wheel}</b>, point at <b>Formation</b>, choose any with the D-pad. Then back into <b>Line</b>.",
                "换一个阵形：按住 <b>{wheel}</b>，指向<b>阵形</b>，用方向键任选一个。然后再变回<b>横队</b>。"),
            ["march"] = ("Hold <b>{wheel}</b> and point at <b>Advance</b>: the line walks toward the spearmen as one body. Then <b>Fall back</b> (slower, still facing them), then <b>Hold</b> to halt.",
                "按住 <b>{wheel}</b>，指向<b>前进</b>：整条横队一齐朝枪兵走去。再选<b>后撤</b>（更慢，仍面朝敌人），然后选<b>坚守</b>停下。"),
            ["fire"] = ("The spearmen come on. Hold your fire till they are <b>about fourteen paces</b> away, then hold <b>{wheel}</b> and give <b>Fire at will</b>. Too soon wastes the volley; too late and they are on you.",
                "枪兵压上来了。先别开火，等到<b>大约十四步</b>远时按住 <b>{wheel}</b>，选<b>自由开火</b>。开早了白费一轮齐射，开晚了他们就到眼前了。"),
        };

        /// <summary>The step's words for a pad, its buttons still marked; null where the step has none of its own.</summary>
        public static string Of(string step, Lang lang) => step != null && Table.TryGetValue(step, out var words) ? lang == Lang.Zh ? words.Zh : words.En : null;

        public static IEnumerable<string> Steps => Table.Keys;
    }
}
