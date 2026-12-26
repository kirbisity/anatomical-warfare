using System.Collections.Generic;

namespace Hacs.Menu.UI
{
    /// <summary>The words of the character creator that the web's `wizard.*` strings do not have (English and Chinese), by key; an unknown key comes back as itself.</summary>
    public static class CreatorWords
    {
        private static readonly Dictionary<string, (string En, string Zh)> Table = new Dictionary<string, (string, string)>
        {
            ["create"] = ("Make a fighter", "捏战士"),
            ["next"] = ("Next →", "下一步 →"),
            ["made"] = ("Fighters you made", "你捏的战士"),
            ["madeNone"] = ("None yet.", "还没有。"),
            ["edit"] = ("Edit", "修改"),
            ["delete"] = ("Delete", "删除"),
            ["ride"] = ("Ride a horse", "骑马"),
            ["onFoot"] = ("On a horse (press for on foot)", "骑马中（点击改为步战）"),
            ["asMade"] = ("Back to the original", "恢复原样"),
            ["useMade"] = ("Use him", "用他"),
            ["needName"] = ("Give him a name first.", "请先给他起个名字。"),
            ["saveFailed"] = ("He could not be kept.", "无法保存这名战士。"),
            ["saveRed"] = ("Keep, fights for red", "保存，加入红方"),
            ["saveBlue"] = ("Keep, fights for blue", "保存，加入蓝方"),
            ["faceId"] = ("Face", "面孔"),
            ["faceShape"] = ("Proportions", "比例"),
            ["faceSkin"] = ("Skin details", "皮肤细节"),
            ["startFrom"] = ("Start from a fighter", "从一名战士开始"),
            ["useFrom"] = ("Start from {name}", "从{name}开始"),
            ["copied"] = ("Code copied.", "代码已复制。"),
            ["copiedBy"] = ("Copy this code by hand:", "请手动复制这段代码："),
            ["pickUnit"] = ("Pick a unit", "选一个兵种"),
            ["pickWeapon"] = ("Pick a weapon", "选一件兵器"),
            ["pickArmour"] = ("Pick an armour", "选一套护甲"),
            ["kg"] = ("{n} kg", "{n} 公斤"),
            ["wornBy"] = ("worn now", "当前穿着"),
            ["randomise"] = ("Deal another man", "再发一个人"),
            ["noFace"] = ("His people's own face", "本族原本的面孔"),
            ["bodyHint"] = ("Eating and training come next.", "接下来是饮食与训练。"),
            ["tier.none"] = ("No armour", "无甲"),
            ["peak"] = ("peak {n} kg", "峰值 {n} 公斤"),
            ["opt.cleanShort"] = ("clean short", "利落短发"),
            ["opt.fade"] = ("fade", "渐变"),
            ["opt.buzz"] = ("buzz", "寸头"),
            ["opt.spiky"] = ("spiky", "刺头"),
            ["opt.cornrows"] = ("cornrows", "脏辫"),
            ["opt.midLong"] = ("mid long", "中长发"),
            ["opt.long"] = ("long", "长发"),
            ["opt.dreads"] = ("dreads", "雷鬼辫"),
            ["opt.topknot"] = ("topknot", "发髻"),
            ["opt.sakayaki"] = ("sakayaki", "月代头"),
            ["opt.bald"] = ("bald", "光头"),
            ["opt.bun"] = ("bun", "盘发"),
            ["opt.ponytail"] = ("ponytail", "马尾"),
            ["opt.none"] = ("none", "无"),
            ["opt.stubble"] = ("stubble", "胡茬"),
            ["opt.mustache"] = ("mustache", "八字胡"),
            ["opt.beard"] = ("beard", "络腮胡"),
            ["opt.brown"] = ("brown", "棕"),
            ["opt.hazel"] = ("hazel", "榛色"),
            ["opt.blue"] = ("blue", "蓝"),
            ["opt.green"] = ("green", "绿"),
            ["opt.grey"] = ("grey", "灰"),
            ["opt.amber"] = ("amber", "琥珀"),
            ["opt.black"] = ("black", "黑"),
            ["opt.dark brown"] = ("dark brown", "深棕"),
            ["opt.blond"] = ("blond", "金"),
            ["opt.red"] = ("red", "红"),
            ["opt.porcelain"] = ("porcelain", "瓷白"),
            ["opt.light"] = ("light", "白皙"),
            ["opt.lightTan"] = ("light tan", "浅麦色"),
            ["opt.medium"] = ("medium", "中等"),
            ["opt.tan"] = ("tan", "小麦色"),
            ["opt.deep"] = ("deep", "深色"),
            ["opt.kit's own"] = ("kit's own", "套装原色"),
            ["opt.navy"] = ("navy", "藏青"),
            ["opt.maroon"] = ("maroon", "栗红"),
            ["opt.charcoal"] = ("charcoal", "炭灰"),
            ["opt.white"] = ("white", "白"),
            ["opt.olive"] = ("olive", "橄榄绿"),
            ["opt.denim"] = ("denim", "牛仔蓝"),
            ["opt.sand"] = ("sand", "沙色"),
            ["opt.sky"] = ("sky", "天蓝"),
            ["opt.forest"] = ("forest", "墨绿"),
            ["opt.yellow"] = ("yellow", "黄"),
            ["opt.ochre"] = ("ochre", "赭黄"),
            ["opt.orange"] = ("orange", "橙"),
            ["opt.rust"] = ("rust", "铁锈红"),
            ["opt.wine"] = ("wine", "酒红"),
            ["opt.purple"] = ("purple", "紫"),
            ["opt.slate"] = ("slate", "石板灰"),
            ["opt.linen"] = ("linen", "亚麻"),
            ["opt.undyed"] = ("undyed", "本色"),
            ["opt.cream"] = ("cream", "米白"),
            ["opt.plate"] = ("plate", "板甲"),
            ["opt.lamellar"] = ("lamellar", "札甲"),
            ["opt.brigandine"] = ("brigandine", "布面甲"),
            ["opt.mingFront"] = ("front barding", "马面帘与胸甲"),
            ["opt.chanfron"] = ("chanfron and trapper", "马面甲与马衣"),
            ["opt.peytral"] = ("chanfron and leather peytral", "马面甲与皮当胸"),
            ["opt.robotShell"] = ("robot shell", "机甲外壳"),
            ["opt.mail"] = ("mail", "锁子甲"),
            ["opt.leather"] = ("leather", "皮甲"),
            ["opt.scale"] = ("scale", "鳞甲"),
            ["opt.felt"] = ("felt", "毡甲"),
        };

        public static string Of(Strings strings, string key)
        {
            if (!Table.TryGetValue(key, out (string En, string Zh) words)) return key;
            return strings.Lang == Lang.En ? words.En : words.Zh;
        }

        /// <summary>The words of an option (a hair style's cut apart: `builder.hair.*` has those; an eye, a skin tone, a cloth colour, a facial hair): the web's, else the key spelt out.</summary>
        public static string Option(Strings strings, string key)
        {
            if (Table.TryGetValue("opt." + key, out (string En, string Zh) words)) return strings.Lang == Lang.En ? words.En : words.Zh;
            var spelt = new System.Text.StringBuilder();
            foreach (char c in key) spelt.Append(char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString());
            return spelt.ToString();
        }

        /// <summary>The words with {name} holes filled.</summary>
        public static string Of(Strings strings, string key, string hole, string value) => Of(strings, key).Replace("{" + hole + "}", value);
    }
}
