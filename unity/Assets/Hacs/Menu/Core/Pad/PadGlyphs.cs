using System;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>Whose pad it is: the pictures and names of its buttons.</summary>
    public enum PadFamily { Xbox, PlayStation }

    /// <summary>What a button's picture is drawn as.</summary>
    public enum PadShape { Round, Shoulder, Trigger, Small, Stick, Cross }

    /// <summary>A button's picture: its outline, the letter or mark on it, its colour (0xRRGGBB).</summary>
    public readonly struct PadPicture
    {
        public PadPicture(PadShape shape, string mark, int colour, PadWay way = PadWay.None) { Shape = shape; Mark = mark; Colour = colour; Way = way; }
        public PadShape Shape { get; }
        /// <summary>A letter or two; or "cross", "circle", "square", "triangle", "menu", "view", drawn as marks.</summary>
        public string Mark { get; }
        public int Colour { get; }
        /// <summary>The arm of the cross that is meant (None: the whole of it).</summary>
        public PadWay Way { get; }
    }

    /// <summary>The buttons' pictures and names on an Xbox pad and a PlayStation one.</summary>
    public static class PadGlyphs
    {
        private const int Ink = 0xece5d3;

        /// <summary>The make by what the device says of itself.</summary>
        public static PadFamily FamilyOf(string device)
        {
            string d = (device ?? "").ToLowerInvariant();
            foreach (string sony in new[] { "dualshock", "dualsense", "playstation", "sony", "ps4", "ps5" }) if (d.Contains(sony)) return PadFamily.PlayStation;
            return PadFamily.Xbox;
        }

        private static PadPicture Face(bool ps, string mark, int colour, string sony, int theirs) => new PadPicture(PadShape.Round, ps ? sony : mark, ps ? theirs : colour);

        public static PadPicture Of(PadKey key, PadFamily family)
        {
            bool ps = family == PadFamily.PlayStation;
            switch (key)
            {
                case PadKey.A: return Face(ps, "A", 0x6cc04a, "cross", 0x7fa8e8);
                case PadKey.B: return Face(ps, "B", 0xe5544b, "circle", 0xe86a6a);
                case PadKey.X: return Face(ps, "X", 0x4a90e2, "square", 0xd48ac8);
                case PadKey.Y: return Face(ps, "Y", 0xf0c040, "triangle", 0x5cc2a0);
                case PadKey.LB: return new PadPicture(PadShape.Shoulder, ps ? "L1" : "LB", Ink);
                case PadKey.RB: return new PadPicture(PadShape.Shoulder, ps ? "R1" : "RB", Ink);
                case PadKey.LT: return new PadPicture(PadShape.Trigger, ps ? "L2" : "LT", Ink);
                case PadKey.RT: return new PadPicture(PadShape.Trigger, ps ? "R2" : "RT", Ink);
                case PadKey.View: return new PadPicture(PadShape.Small, "view", Ink);
                case PadKey.Menu: return new PadPicture(PadShape.Small, "menu", Ink);
                case PadKey.L3: return new PadPicture(PadShape.Stick, "L", Ink);
                case PadKey.R3: return new PadPicture(PadShape.Stick, "R", Ink);
                case PadKey.Up: return new PadPicture(PadShape.Cross, "", Ink, PadWay.Up);
                case PadKey.Down: return new PadPicture(PadShape.Cross, "", Ink, PadWay.Down);
                case PadKey.Left: return new PadPicture(PadShape.Cross, "", Ink, PadWay.Left);
                case PadKey.Right: return new PadPicture(PadShape.Cross, "", Ink, PadWay.Right);
                default: return new PadPicture(PadShape.Cross, "", Ink);
            }
        }

        /// <summary>What a button is called in a sentence.</summary>
        public static string Name(PadKey key, PadFamily family, Lang lang)
        {
            bool ps = family == PadFamily.PlayStation, zh = lang == Lang.Zh;
            switch (key)
            {
                case PadKey.A: return !ps ? "A" : zh ? "叉键" : "Cross";
                case PadKey.B: return !ps ? "B" : zh ? "圆圈键" : "Circle";
                case PadKey.X: return !ps ? "X" : zh ? "方块键" : "Square";
                case PadKey.Y: return !ps ? "Y" : zh ? "三角键" : "Triangle";
                case PadKey.LB: return ps ? "L1" : "LB";
                case PadKey.RB: return ps ? "R1" : "RB";
                case PadKey.LT: return ps ? "L2" : "LT";
                case PadKey.RT: return ps ? "R2" : "RT";
                case PadKey.View: return ps ? zh ? "创建键" : "Create" : zh ? "视图键" : "View";
                case PadKey.Menu: return ps ? zh ? "选项键" : "Options" : zh ? "菜单键" : "Menu";
                case PadKey.L3: return ps ? "L3" : zh ? "按下左摇杆" : "Left stick (press)";
                case PadKey.R3: return ps ? "R3" : zh ? "按下右摇杆" : "Right stick (press)";
                case PadKey.Up: return zh ? "方向键上" : "D-pad Up";
                case PadKey.Down: return zh ? "方向键下" : "D-pad Down";
                case PadKey.Left: return zh ? "方向键左" : "D-pad Left";
                case PadKey.Right: return zh ? "方向键右" : "D-pad Right";
                default: return "";
            }
        }

        /// <summary>A sentence with its buttons named: "{guard}" the button the player's own book gives an action, "{=A}" that button itself; any other mark is left.</summary>
        public static string Fill(string text, PadBook book, PadFamily family, Lang lang)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text ?? "";
            var made = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int end = text[i] == '{' ? text.IndexOf('}', i) : -1;
                if (end < 0) { made.Append(text[i]); continue; }
                string id = text.Substring(i + 1, end - i - 1);
                PadKey key = PadKey.None;
                if (!id.StartsWith("=", StringComparison.Ordinal)) key = book.KeyOf(id);
                else if (Enum.TryParse(id.Substring(1), out PadKey plain)) key = plain;
                made.Append(key == PadKey.None ? text.Substring(i, end - i + 1) : Name(key, family, lang));
                i = end;
            }
            return made.ToString();
        }
    }
}
