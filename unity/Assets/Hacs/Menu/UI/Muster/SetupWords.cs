using System.Collections.Generic;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The words of the battle setup and the custom battle picker, English and Chinese (the first pass of these two screens keeps its own few, beside
    /// the shared ui-strings, so the shared table is not touched; a proper name goes through Strings.Name as everywhere).
    /// </summary>
    public static class SetupWords
    {
        private static readonly Dictionary<string, (string En, string Zh)> Table = new Dictionary<string, (string, string)>
        {
            ["back"] = ("Back", "返回"),
            ["red"] = ("Red", "红方"),
            ["blue"] = ("Blue", "蓝方"),
            ["men"] = ("men", "人"),
            ["cost"] = ("Cost", "造价"),
            ["units"] = ("Units", "兵种"),
            ["erase"] = ("Erase", "移除"),
            ["formation"] = ("Formation", "阵型"),
            ["clear"] = ("Clear", "清空"),
            ["reset"] = ("Reset", "重置"),
            ["play"] = ("You play", "你操控"),
            ["fight"] = ("Fight", "开战"),
            ["hint"] = ("Pick a unit, then click the floor to place a man; drag a box to fill it. Erase takes men away.", "选一个兵种，点击地面放一名士兵；拖出方框可成片放置；“移除”可撤走士兵。"),
            ["needBoth"] = ("Both sides need men to fight.", "双方都需要士兵才能开战。"),
            ["noRoom"] = ("No more room on this side.", "这一方已满员。"),
            ["outside"] = ("Place men inside the shaded zone of the side picked.", "请把士兵放在所选一方的阴影区内。"),
            ["custom"] = ("Custom battle", "自定义战斗"),
            ["customNote"] = ("Pick the ground and the two factions, then set the armies up.", "选好战场和两个阵营，然后布阵。"),
            ["ground"] = ("Ground", "战场"),
            ["redFaction"] = ("Red side", "红方阵营"),
            ["blueFaction"] = ("Blue side", "蓝方阵营"),
            ["next"] = ("Set up the armies", "布阵"),
            ["failed"] = ("This battle could not be set up", "无法布置这场战斗"),
            ["setup"] = ("Set up", "布阵"),
        };

        /// <summary>The word <paramref name="key"/> in the language in force (the key itself where there is none).</summary>
        public static string Of(Strings strings, string key) =>
            Table.TryGetValue(key, out var word) ? (strings.Lang == Lang.Zh ? word.Zh : word.En) : key;
    }
}
