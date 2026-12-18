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
            ["needName"] = ("Give him a name first.", "请先给他起个名字。"),
            ["saveFailed"] = ("He could not be kept.", "无法保存这名战士。"),
            ["saveRed"] = ("Keep, fights for red", "保存，加入红方"),
            ["saveBlue"] = ("Keep, fights for blue", "保存，加入蓝方"),
        };

        public static string Of(Strings strings, string key)
        {
            if (!Table.TryGetValue(key, out (string En, string Zh) words)) return key;
            return strings.Lang == Lang.En ? words.En : words.Zh;
        }
    }
}
