using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>Where a man's picture lies in one of the portrait sheets, in cells (portraits.js portraitFor, the cell not yet in pixels).</summary>
    public readonly struct PortraitCell
    {
        public PortraitCell(bool large, int column, int row, int columns, int rows, int width, int height, bool sets = false, bool weapons = false)
        {
            Weapons = weapons;
            Large = large;
            Sets = sets;
            Column = column;
            Row = row;
            Columns = columns;
            Rows = rows;
            Width = width;
            Height = height;
        }

        /// <summary>A card-size cell (300x380: the `card` sheet's or the `sets` sheet's) rather than the `small` sheet's (64x80).</summary>
        public bool Large { get; }
        /// <summary>The cell is in the `sets` sheet (the armour sets drawn at card size).</summary>
        public bool Sets { get; }
        /// <summary>The cell is in the `weapons` sheet (the weapon roster's pictures).</summary>
        public bool Weapons { get; }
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
    /// `standIns` (Unity's own, by hand): a man, a set or a rank the sheets were never drawn with, to the key whose picture he is shown by until they are.
    /// A fourth, `weapons` (weapons.png and weapons.json), is drawn by this port from the weapons' own meshes (Viewer/Editor/WeaponPictures.cs).
    /// A third sheet, `sets` (GameAssets/portraits/sets.png and sets.json: every armour set's model at card size, drawn by the page's own drawPortrait as
    /// tools/portraits.mjs draws the card sheet), stands between the two: an armour set's pop-up showed the small sheet's 64x80 cell blown up, soft.
    /// </summary>
    public sealed class PortraitIndex
    {
        private readonly Dictionary<string, int> _small, _card, _sets, _weapons;
        private readonly Dictionary<string, string> _standIns = new Dictionary<string, string>();
        private readonly int _smallW, _smallH, _smallColumns, _smallRows, _cardW, _cardH, _cardColumns, _cardRows, _setsW, _setsH, _setsColumns, _setsRows, _weaponsW, _weaponsH, _weaponsColumns, _weaponsRows;

        private PortraitIndex(Dictionary<string, object> small, Dictionary<string, object> card, Dictionary<string, object> sets, Dictionary<string, object> weapons)
        {
            if (weapons != null) Read(weapons, out _weapons, out _weaponsW, out _weaponsH, out _weaponsColumns, out _weaponsRows);
            else _weapons = new Dictionary<string, int>();
            Read(small, out _small, out _smallW, out _smallH, out _smallColumns, out _smallRows);
            Read(card, out _card, out _cardW, out _cardH, out _cardColumns, out _cardRows);
            if (sets != null) Read(sets, out _sets, out _setsW, out _setsH, out _setsColumns, out _setsRows);
            else _sets = new Dictionary<string, int>();
        }

        /// <summary>The index (index.json) and, where given, the card-size armour sets' sheet's (sets.json: one sheet's fields, as index.json's `card`).</summary>
        public static PortraitIndex FromJson(string json, string setsJson = null, string weaponsJson = null)
        {
            Dictionary<string, object> root = Json.Object(Json.Parse(json), "portraits index");
            Dictionary<string, object> sets = string.IsNullOrEmpty(setsJson) ? null : Json.Object(Json.Parse(setsJson), "portraits sets");
            var index = new PortraitIndex(Json.Object(root["small"], "portraits.small"), Json.Object(root["card"], "portraits.card"), sets,
                string.IsNullOrEmpty(weaponsJson) ? null : Json.Object(Json.Parse(weaponsJson), "portraits weapons"));
            if (root.TryGetValue("standIns", out object standIns)) foreach (KeyValuePair<string, object> one in Json.Object(standIns, "portraits.standIns")) index._standIns[one.Key] = (string)one.Value;
            return index;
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

        /// <summary>The cells in the card-size armour sets' sheet (0 without it).</summary>
        public int SetsCount => _sets.Count;

        /// <summary>
        /// The man's cell (the card sheet's where he has one, then the sets sheet's, else the small sheet's); false for a man in none. <paramref name="sets"/> false
        /// passes the sets sheet by: a set's picture drawn small (a roster's list) keeps the small sheet's cell, drawn at its own size.
        /// </summary>
        public bool TryCell(string key, out PortraitCell cell, bool sets = true)
        {
            cell = default;
            if (key == null) return false;
            if (_standIns.TryGetValue(key, out string other)) key = other;
            if (_card.TryGetValue(key, out int at)) { cell = new PortraitCell(true, at % _cardColumns, at / _cardColumns, _cardColumns, _cardRows, _cardW, _cardH); return true; }
            if (sets && _sets.TryGetValue(key, out at)) { cell = new PortraitCell(true, at % _setsColumns, at / _setsColumns, _setsColumns, _setsRows, _setsW, _setsH, true); return true; }
            if (_weapons.TryGetValue(key, out at)) { cell = new PortraitCell(true, at % _weaponsColumns, at / _weaponsColumns, _weaponsColumns, _weaponsRows, _weaponsW, _weaponsH, false, true); return true; }
            if (_small.TryGetValue(key, out at)) { cell = new PortraitCell(false, at % _smallColumns, at / _smallColumns, _smallColumns, _smallRows, _smallW, _smallH); return true; }
            return false;
        }

        /// <summary>The key of a weapon's picture: `weapon:` and its roster id (a shield's `weapon:shield/key`).</summary>
        public static string WeaponKey(string id) => "weapon:" + id;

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
