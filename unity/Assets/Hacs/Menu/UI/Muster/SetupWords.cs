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
            ["watch"] = ("Watch", "观战"),
            ["enemyStands"] = ("Enemy stands still", "敌军按兵不动"),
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
            ["saved"] = ("Saved sides (the side picked above)", "已存阵容（上方所选一方）"),
            ["sideName"] = ("Name for this side", "阵容名称"),
            ["sideCode"] = ("A side as a code, to share or to paste", "阵容代码：可分享或粘贴"),
            ["saveSide"] = ("Save", "保存"),
            ["load"] = ("Load", "载入"),
            ["delete"] = ("Delete", "删除"),
            ["copyCode"] = ("Copy code", "复制代码"),
            ["pasteCode"] = ("Paste code", "粘贴代码"),
            ["savedOk"] = ("Saved.", "已保存。"),
            ["saveFailed"] = ("Give it a name, and put men on the side first.", "请先给它起名，并在这一方放置士兵。"),
            ["pickSaved"] = ("Pick a saved side from the list first.", "请先从列表中选择一个已存阵容。"),
            ["loaded"] = ("Loaded:", "已载入："),
            ["copied"] = ("Code copied.", "代码已复制。"),
            ["noCode"] = ("There is no code here. Copy one first, or paste it into the field above.", "没有找到代码。请先复制一段代码，或把它粘贴到上方输入框。"),
            ["notCode"] = ("This is not a side's code, or part of it is missing. Copy the whole code and try again.", "这不是阵容代码，或代码不完整。请复制完整的代码再试。"),
            ["codeNoMen"] = ("The code is good, but none of its men can stand on this side: its units are another people's.", "代码有效，但其中的兵种不属于这一方，没有士兵可以布置。"),
            ["codeIsFighter"] = ("This is one fighter's code. Use it in Deadliest Warrior, under My fighters.", "这是单个战士的代码。请在“史上最强战士”的“我的战士”中使用。"),

            ["myFighters"] = ("My fighters", "我的战士"),
            ["saveFighter"] = ("Save this fighter", "保存此战士"),
            ["useCode"] = ("Use code", "使用代码"),
            ["fighterSaved"] = ("Fighter saved.", "战士已保存。"),
            ["notFighter"] = ("This is not a fighter's code, or part of it is missing. Copy the whole code and try again.", "这不是战士代码，或代码不完整。请复制完整的代码再试。"),
            ["codeTaken"] = ("The fighter is in this corner.", "战士已就位。"),
            ["myFighter"] = ("A saved fighter", "已存战士"),
            ["general"] = ("General", "主帅"),
            ["generalHint"] = ("Click a man of the side picked to make him its general; he is the man played where it is your side.", "点击所选一方的一名士兵，让他成为主帅；若是你操控的一方，你就操控他。"),
            ["choose"] = ("Choose men", "选人"),
            ["chooseHint"] = ("Click men of the side picked, or drag a box over them, then press Edit chosen.", "点击所选一方的士兵，或拖出方框圈选，然后点“调整所选”。"),
            ["editChosen"] = ("Edit chosen", "调整所选"),
            ["edit"] = ("Edit", "调整"),
            ["editTool"] = ("Edit unit", "调整兵种"),
            ["chooseNone"] = ("Choose none", "取消选择"),
            ["more"] = ("More", "更多"),
            ["editHim"] = ("Edit him", "调整此人"),
            ["editUnit"] = ("Edit his whole unit", "调整整个兵种"),
            ["foodWomen"] = ("Food and women", "伙食与男女"),
            ["edited"] = ("Changed for this battle only.", "仅在本场战斗中更改。"),
            ["restored"] = ("Back to the original.", "已恢复原样。"),
            ["addMany"] = ("Put more of this unit on open ground", "在空地上增加此兵种"),
            ["noRoomHere"] = ("No open ground left for more.", "阵地上已没有空位。"),
            ["move"] = ("Move map", "移图"),
            ["randomFighter"] = ("Random fighter", "随机战士"),
            ["lastCustom"] = ("Continue the last custom battle", "继续上次的自定义战斗"),
        };

        /// <summary>The word <paramref name="key"/> in the language in force (the key itself where there is none).</summary>
        public static string Of(Strings strings, string key) =>
            Table.TryGetValue(key, out var word) ? (strings.Lang == Lang.Zh ? word.Zh : word.En) : key;
    }
}
