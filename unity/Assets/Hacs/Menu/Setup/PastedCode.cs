using System.Linq;
using Hacs.Content;

namespace Hacs.Menu.Setup
{
    /// <summary>What a pasted text is.</summary>
    public enum CodeKind { Empty, NotCode, Side, Fighter }

    /// <summary>Tells a side's code from a fighter's (a fighter's is a side of one man under a unit of its own: SavedSetups.FighterCode), so a code pasted in the wrong place can be told where it belongs.</summary>
    public static class PastedCode
    {
        public static CodeKind KindOf(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return CodeKind.Empty;
            SetupSide side = SavedSetups.SetupFromCode(code.Trim());
            if (side == null || side.Men.Count == 0) return CodeKind.NotCode;
            return side.Men.Count == 1 && side.Men.All(man => man.Unit == SavedSetups.FighterUnit) ? CodeKind.Fighter : CodeKind.Side;
        }
    }
}
