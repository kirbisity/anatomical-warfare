using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>Where a man's picture lies in one of the portrait sheets, in cells (portraits.js portraitFor, the cell not yet in pixels).</summary>
    public readonly struct PortraitCell
    {
        public PortraitCell(bool large, int column, int row, int columns, int rows, int width, int height)
        {
            Large = large;
            Column = column;
            Row = row;
            Columns = columns;
            Rows = rows;
            Width = width;
            Height = height;
        }

        /// <summary>The `card` sheet (300x380 cells) rather than the `small` one (64x80).</summary>
        public bool Large { get; }
        public int Column { get; }
        public int Row { get; }
        public int Columns { get; }
        public int Rows { get; }
        /// <summary>The cell's size in the sheet's own pixels.</summary>
        public int Width { get; }
        public int Height { get; }
    }

    /// <summary>
    /// The pre-drawn portraits' index (GameAssets/portraits/index.json, src/portraits-data.js PORTRAIT_INDEX): two sheets, each with its cell size, the cells across and
    /// the men in cell order. A man in the `card` sheet is shown from it, else from the `small` one (portraits.js sheetPortrait); a man in neither has no picture.
    /// The index's `prints` (the check that a man is still the one drawn) are not read: the sheets are the game's own.
    /// </summary>
    public sealed class PortraitIndex
    {
        private readonly Dictionary<string, int> _small, _card;
        private readonly int _smallW, _smallH, _smallColumns, _smallRows, _cardW, _cardH, _cardColumns, _cardRows;

        private PortraitIndex(Dictionary<string, object> small, Dictionary<string, object> card)
        {
            Read(small, out _small, out _smallW, out _smallH, out _smallColumns, out _smallRows);
            Read(card, out _card, out _cardW, out _cardH, out _cardColumns, out _cardRows);
        }

        public static PortraitIndex FromJson(string json)
        {
            Dictionary<string, object> root = Json.Object(Json.Parse(json), "portraits index");
            return new PortraitIndex(Json.Object(root["small"], "portraits.small"), Json.Object(root["card"], "portraits.card"));
        }

        private static void Read(Dictionary<string, object> sheet, out Dictionary<string, int> cells, out int w, out int h, out int columns, out int rows)
        {
            w = (int)(double)sheet["w"];
            h = (int)(double)sheet["h"];
            columns = (int)(double)sheet["columns"];
            int height = (int)(double)sheet["height"];
            rows = height / h;
            cells = new Dictionary<string, int>();
            List<object> keys = Json.Array(sheet["keys"], "portraits keys");
            for (int i = 0; i < keys.Count; i++) cells[(string)keys[i]] = i;
        }

        /// <summary>The cells in the two sheets: (small, card).</summary>
        public (int Small, int Card) Counts => (_small.Count, _card.Count);

        /// <summary>The man's cell (the card sheet's where he has one, else the small sheet's); false for a man in neither.</summary>
        public bool TryCell(string key, out PortraitCell cell)
        {
            cell = default;
            if (key == null) return false;
            if (_card.TryGetValue(key, out int at)) { cell = new PortraitCell(true, at % _cardColumns, at / _cardColumns, _cardColumns, _cardRows, _cardW, _cardH); return true; }
            if (_small.TryGetValue(key, out at)) { cell = new PortraitCell(false, at % _smallColumns, at / _smallColumns, _smallColumns, _smallRows, _smallW, _smallH); return true; }
            return false;
        }

        /// <summary>The key of an armour set's portrait: `set:kind/key` (main.js setPortrait).</summary>
        public static string SetKey(string kind, string key) => "set:" + kind + "/" + key;

        /// <summary>The key of an army rank's portrait: `rank:army/rank` (tools/portraits.mjs); a unit id is 'army.rank' with its style after.</summary>
        public static string RankKey(string unitId)
        {
            if (unitId == null) throw new ArgumentNullException(nameof(unitId));
            string[] parts = unitId.Split('.');
            return parts.Length >= 2 ? "rank:" + parts[0] + "/" + parts[1] : null;
        }
    }
}
