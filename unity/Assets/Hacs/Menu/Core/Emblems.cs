using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// The factions' emblems (src/emblems.js) as emblems.json has them: one sheet of square cells, and for each emblem key a war names
    /// its cell. A key whose emblem the source draws as a plain shield (no cell) has none here: it is not ported.
    /// </summary>
    public sealed class Emblems
    {
        private readonly Dictionary<string, int> _cellOfName = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _cellNameOfKey = new Dictionary<string, string>();

        private Emblems(int cell, int columns, int width, int height)
        {
            CellSize = cell;
            Columns = columns;
            SheetWidth = width;
            SheetHeight = height;
        }

        /// <summary>The side of a cell in the sheet's pixels.</summary>
        public int CellSize { get; }
        public int Columns { get; }
        public int SheetWidth { get; }
        public int SheetHeight { get; }

        /// <summary>
        /// The cell of an emblem key (a faction's, or "region:key"): its top-left pixel in the sheet, counted from the sheet's top. False when
        /// the key has none.
        /// </summary>
        public bool TryCell(string key, out int x, out int y)
        {
            x = y = 0;
            if (key == null || !_cellNameOfKey.TryGetValue(key, out string name) || !_cellOfName.TryGetValue(name, out int at)) return false;
            x = at % Columns * CellSize;
            y = at / Columns * CellSize;
            return true;
        }

        /// <summary>
        /// The cell of a key as a texture's uv rectangle (fractions from the texture's bottom left, as UI Toolkit's Image wants it; the sheet's cells count from its top).
        /// False when the key has no cell.
        /// </summary>
        public bool TryUv(string key, out float u, out float v, out float width, out float height)
        {
            u = v = width = height = 0f;
            if (!TryCell(key, out int x, out int y) || SheetWidth <= 0 || SheetHeight <= 0) return false;
            u = (float)x / SheetWidth;
            v = 1f - (float)(y + CellSize) / SheetHeight;
            width = (float)CellSize / SheetWidth;
            height = (float)CellSize / SheetHeight;
            return true;
        }

        public static Emblems FromJson(string emblemsJson)
        {
            var root = Json.Object(Json.Parse(emblemsJson), "emblems.json");
            var sheet = Json.Object(Get(root, "sheet"), "emblems.sheet");
            var emblems = new Emblems(Int(sheet, "cell"), Int(sheet, "columns"), Int(sheet, "width"), Int(sheet, "height"));
            if (emblems.CellSize <= 0 || emblems.Columns <= 0) throw new FormatException("emblems.sheet: cell and columns must be above zero");

            var names = Json.Array(Get(sheet, "keys"), "emblems.sheet.keys");
            for (int i = 0; i < names.Count; i++) emblems._cellOfName[Json.String(names[i], "sheet key")] = i;

            foreach (var pair in Json.Object(Get(root, "emblems"), "emblems.emblems"))
            {
                var entry = Json.Object(pair.Value, "emblem " + pair.Key);
                if (entry.TryGetValue("cell", out object cell) && cell is string name) emblems._cellNameOfKey[pair.Key] = name;
            }
            return emblems;
        }

        private static object Get(Dictionary<string, object> map, string key) =>
            map.TryGetValue(key, out object value) ? value : throw new FormatException("emblems: missing '" + key + "'");

        private static int Int(Dictionary<string, object> map, string key) =>
            Get(map, key) is double d ? (int)d : throw new FormatException("emblems.sheet." + key + " is not a number");
    }
}
