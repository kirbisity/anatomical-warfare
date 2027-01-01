// src/savedsetups.js: a side as the player set it up, kept under a name, and copied as a short text code (spec goals 10 and 14). The code is a
// versioned text, "HS1." + URL-safe base64 of the packed JSON of the setup (LZW over its UTF-8); it is the web's format, but that is not held to: the
// first pass needs only that a code reads back here (Menu/Setup/Tests/SavedSetupsTests.cs). A setup is plain data: each man's inputs stay JSON
// (SetupValue), not a body, so a setup plays the same after the game's units change and a code of an older game still reads (the screen that loads
// it makes the bodies). A code that will not read back is null, never an error.
//
// Not here: the store (SetupShelf is its text in and out; Menu/Setup/SavedSetupStore keeps it in Prefs).
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>One man of a saved side: his unit's id, his full inputs as edited (a JSON object), where he stands as his side sees it, whether he leads.</summary>
    public sealed class SetupMan
    {
        public string Unit;
        public SetupValue Inputs;
        /// <summary>His place as his side sees it ([back, across], m).</summary>
        public double AtBack, AtAcross;
        public bool Leads;
        /// <summary>What the player changed of him (ManBuild), a JSON object, or null.</summary>
        public SetupValue Build;
    }

    /// <summary>A side as saved: `{ faction, allies, men, edits }`.</summary>
    public sealed class SetupSide
    {
        public string Faction;
        /// <summary>The other factions the side holds (none in a code made before sides held several).</summary>
        public List<string> Allies = new List<string>();
        public List<SetupMan> Men = new List<SetupMan>();
        /// <summary>Each unit's unit editor settings, a JSON object (null: none).</summary>
        public SetupValue Edits;
    }

    /// <summary>One fighter as his code holds him: `{ inputs, title, faction, mounted }`.</summary>
    public sealed class SavedFighter
    {
        public SetupValue Inputs;
        public string Title;
        public string Faction;
        public bool Mounted;
    }

    /// <summary>savedsetups.js's codes: a side's (setupCode/setupFromCode) and a lone fighter's (fighterCode/fighterFromCode).</summary>
    public static class SavedSetups
    {
        public const string Mark = "HS1.";
        /// <summary>SAVED_SETUPS.placeStep: places are kept to the nearest 5 cm.</summary>
        public const double PlaceStep = 0.05;
        /// <summary>SAVED_SETUPS.tableMost: the packer's table stops growing at this many entries.</summary>
        public const int TableMost = 1 << 16;
        /// <summary>The unit id a lone fighter's code gives him.</summary>
        public const string FighterUnit = "fighter";

        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

        // ---- the packer (packBytes, unpackBytes) ----

        private static int Width(int at)
        {
            int n = 256 + at < TableMost ? 256 + at : TableMost;
            int bits = 0;
            while (n > 0) { bits++; n >>= 1; }
            return bits;
        }

        /// <summary>packBytes: bytes packed by LZW into URL-safe base64, each code as wide as the table could then be.</summary>
        public static string PackBytes(byte[] bytes)
        {
            var table = new OrderedMap<string, int>();
            for (int b = 0; b < 256; b++) table[new string((char)b, 1)] = b;
            var codes = new List<int>();
            string word = "";
            for (int i = 0; i < bytes.Length; i++)
            {
                string joined = word + (char)bytes[i];
                if (table.ContainsKey(joined)) { word = joined; continue; }
                codes.Add(table[word]);
                if (table.Count < TableMost) table[joined] = table.Count;
                word = new string((char)bytes[i], 1);
            }
            if (word.Length > 0) codes.Add(table[word]);
            var outText = new List<char>();
            int held = 0;
            int bitCount = 0;
            for (int at = 0; at < codes.Count; at++)
            {
                int width = Width(at);
                long wide = ((long)held << width) + codes[at];
                bitCount += width;
                while (bitCount >= 6)
                {
                    bitCount -= 6;
                    outText.Add(Alphabet[(int)((wide >> bitCount) & 63)]);
                    wide &= (1L << bitCount) - 1;
                }
                held = (int)wide;
            }
            if (bitCount > 0) outText.Add(Alphabet[(held << (6 - bitCount)) & 63]);
            return new string(outText.ToArray());
        }

        /// <summary>unpackBytes: PackBytes undone, or null where the text is not a packing.</summary>
        public static byte[] UnpackBytes(string text)
        {
            var values = new int[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                values[i] = Alphabet.IndexOf(text[i]);
                if (values[i] < 0) return null;
            }
            var table = new List<byte[]>();
            for (int b = 0; b < 256; b++) table.Add(new[] { (byte)b });
            var outBytes = new List<byte>();
            long held = 0;
            int bits = 0;
            int next = 0;
            byte[] previous = null;
            for (int at = 0; ; at++)
            {
                int width = Width(at);
                while (bits < width && next < values.Length)
                {
                    held = (held << 6) + values[next];
                    bits += 6;
                    next++;
                }
                // (What is left is the last character's padding, fewer bits than a code.)
                if (bits < width) break;
                bits -= width;
                int code = (int)(held >> bits);
                held &= (1L << bits) - 1;
                byte[] entry;
                if (code < table.Count) entry = table[code];
                else if (code == table.Count && previous != null)
                {
                    entry = new byte[previous.Length + 1];
                    Array.Copy(previous, entry, previous.Length);
                    entry[previous.Length] = previous[0];
                }
                else return null;
                outBytes.AddRange(entry);
                if (previous != null && table.Count < TableMost)
                {
                    var added = new byte[previous.Length + 1];
                    Array.Copy(previous, added, previous.Length);
                    added[previous.Length] = entry[0];
                    table.Add(added);
                }
                previous = entry;
            }
            return outBytes.ToArray();
        }

        // ---- a side's code ----

        private static double RoundPlace(double value) => Js.Round(value / PlaceStep) * PlaceStep;

        /// <summary>`+roundPlace(v).toFixed(2)`: the place to the nearest 5 cm, as the code prints it.</summary>
        private static double PlaceOf(double value) => double.IsNaN(value) || double.IsInfinity(value) ? double.NaN : Js.ParseNumber(Js.ToFixed(RoundPlace(value), 2));

        /// <summary>setupCode(side): the short text that SetupFromCode reads back.</summary>
        public static string SetupCode(SetupSide side)
        {
            if (side == null) throw new ArgumentNullException(nameof(side));
            var units = SetupValue.NewArray();
            var firsts = new OrderedMap<string, int>();
            var men = SetupValue.NewArray();
            for (int m = 0; m < side.Men.Count; m++)
            {
                SetupMan man = side.Men[m];
                if (!firsts.ContainsKey(man.Unit))
                {
                    firsts[man.Unit] = units.Items.Count;
                    units.Add(SetupValue.NewArray().Add(SetupValue.Of(man.Unit)).Add(man.Inputs));
                }
                int index = firsts[man.Unit];
                SetupValue first = units.Items[index].Items[1];
                // Only what differs from his unit's first man (and what that man has that he lacks, by name, under `-`).
                SetupValue own = SetupValue.NewObject();
                foreach (KeyValuePair<string, SetupValue> entry in man.Inputs.Members) // js-for-of
                {
                    SetupValue there = first.Get(entry.Key);
                    if (there == null || entry.Value.Stringify() != there.Stringify()) own.Members[entry.Key] = entry.Value;
                }
                var lacks = SetupValue.NewArray();
                foreach (KeyValuePair<string, SetupValue> entry in first.Members) // js-for-of
                    if (!man.Inputs.Members.ContainsKey(entry.Key)) lacks.Add(SetupValue.Of(entry.Key));
                if (lacks.Items.Count > 0) own.Members["-"] = lacks;
                SetupValue row = SetupValue.NewArray().Add(SetupValue.Of(index)).Add(SetupValue.Of(PlaceOf(man.AtBack))).Add(SetupValue.Of(PlaceOf(man.AtAcross)))
                    .Add(own.Members.Count > 0 ? own : SetupValue.Of(0)).Add(SetupValue.Of(man.Leads ? 1 : 0));
                if (man.Build != null) row.Add(man.Build);
                men.Add(row);
            }
            var allies = SetupValue.NewArray();
            if (side.Allies != null) for (int i = 0; i < side.Allies.Count; i++) if (side.Allies[i] != null) allies.Add(SetupValue.Of(side.Allies[i]));
            SetupValue data = SetupValue.NewObject().Set("v", 1).Set("f", SetupValue.Of(side.Faction));
            if (allies.Items.Count > 0) data.Set("a", allies);
            data.Set("e", side.Edits != null && side.Edits.IsPlain ? side.Edits : SetupValue.NewObject()).Set("u", units).Set("m", men);
            return Mark + PackBytes(new UTF8Encoding(false).GetBytes(data.Stringify()));
        }

        // JS's /\s/: what a pasted code may carry between its characters.
        private static bool IsJsSpace(char c) =>
            (c >= 9 && c <= 13) || c == 32 || c == 0xA0 || c == 0x1680 || (c >= 0x2000 && c <= 0x200A) || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000 || c == 0xFEFF;

        private static string WithoutSpace(string text)
        {
            var kept = new List<char>(text.Length);
            for (int i = 0; i < text.Length; i++) if (!IsJsSpace(text[i])) kept.Add(text[i]);
            return new string(kept.ToArray());
        }

        /// <summary>
        /// setupFromCode(code): the setup a code holds (places to the nearest 5 cm), or null for a code that is not one. `polityKey` is factions.js polityKey
        /// (a code made before the factions were split by region names an old faction: the one it stands for now; null for no change).
        /// </summary>
        public static SetupSide SetupFromCode(string code, Func<string, string> polityKey = null)
        {
            try
            {
                string text = WithoutSpace(code ?? "");
                if (!text.StartsWith(Mark, StringComparison.Ordinal)) return null;
                byte[] bytes = UnpackBytes(text.Substring(Mark.Length));
                if (bytes == null) return null;
                int from = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0; // (TextDecoder drops a leading byte-order mark)
                SetupValue data = SetupValue.Parse(new UTF8Encoding(false, true).GetString(bytes, from, bytes.Length - from));
                SetupValue v = data.Get("v");
                SetupValue u = data.Get("u");
                SetupValue m = data.Get("m");
                if (v == null || !v.IsNumber || v.Num != 1 || u == null || !u.IsArray || m == null || !m.IsArray) return null;
                for (int i = 0; i < u.Items.Count; i++)
                {
                    SetupValue unit = u.Items[i];
                    if (!unit.IsArray || unit.Items.Count < 2 || !unit.Items[0].IsText || !unit.Items[1].IsPlain) return null;
                }
                var side = new SetupSide();
                for (int i = 0; i < m.Items.Count; i++)
                {
                    SetupValue man = m.Items[i];
                    if (!man.IsArray || man.Items.Count < 3) return null;
                    int at = UnitIndex(man.Items[0], u.Items.Count);
                    if (at < 0 || !man.Items[1].IsNumber || !man.Items[2].IsNumber || double.IsNaN(man.Items[1].Num) || double.IsInfinity(man.Items[1].Num) || double.IsNaN(man.Items[2].Num) || double.IsInfinity(man.Items[2].Num)) return null;
                    SetupValue own = man.Items.Count > 3 && man.Items[3].IsPlain ? man.Items[3] : SetupValue.NewObject();
                    SetupValue inputs = u.Items[at].Items[1].Clone();
                    foreach (KeyValuePair<string, SetupValue> entry in own.Members) inputs.Members[entry.Key] = entry.Value.Clone(); // js-for-of
                    inputs.Members.Remove("-");
                    SetupValue lacks = own.Get("-");
                    if (lacks != null && lacks.IsArray)
                        for (int k = 0; k < lacks.Items.Count; k++) if (lacks.Items[k].IsText) inputs.Members.Remove(lacks.Items[k].Str);
                    side.Men.Add(new SetupMan
                    {
                        Unit = u.Items[at].Items[0].Str, Inputs = inputs, AtBack = man.Items[1].Num, AtAcross = man.Items[2].Num,
                        Leads = man.Items.Count > 4 && man.Items[4].Truthy,
                        Build = man.Items.Count > 5 && man.Items[5].IsPlain ? man.Items[5] : null,
                    });
                }
                SetupValue a = data.Get("a");
                if (a != null && a.IsArray)
                    for (int i = 0; i < a.Items.Count; i++) if (a.Items[i].IsText) side.Allies.Add(Polity(polityKey, a.Items[i].Str));
                SetupValue f = data.Get("f");
                side.Faction = f != null && f.IsText ? Polity(polityKey, f.Str) : null;
                SetupValue e = data.Get("e");
                side.Edits = e != null && e.IsPlain ? e : SetupValue.NewObject();
                return side;
            }
            catch (FormatException)
            {
                // (A code cut short or mistyped: not a setup.)
                return null;
            }
            catch (ArgumentException)
            {
                // (Bytes that are no UTF-8.)
                return null;
            }
        }

        private static string Polity(Func<string, string> polityKey, string key) => polityKey == null ? key : polityKey(key) ?? key;

        // data.u[man[0]]: a whole number in range (or the same as the text of one).
        private static int UnitIndex(SetupValue value, int count)
        {
            double n;
            if (value.IsNumber) n = value.Num;
            else if (value.IsText && value.Str.Length > 0 && value.Str.Length < 10 && value.Str.Trim() == value.Str) n = Js.ToNumber(value.Str);
            else return -1;
            return n >= 0 && n < count && n == Math.Floor(n) ? (int)n : -1;
        }

        // ---- one fighter's code ----

        /// <summary>fighterCode(fighter): a lone fighter's code, the same format as a side of one man, so a code copied from either screen reads on the other.</summary>
        public static string FighterCode(SavedFighter fighter)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            SetupValue own = SetupValue.NewObject();
            foreach (KeyValuePair<string, SetupValue> entry in fighter.Inputs.Members) // js-for-of
                if (entry.Key != "leads" && entry.Key != "saved") own.Members[entry.Key] = entry.Value;
            string name = own.TextOf("name");
            SetupValue about = SetupValue.NewObject().Set("title", fighter.Title ?? name ?? "").Set("mounted", fighter.Mounted);
            var side = new SetupSide { Faction = fighter.Faction, Edits = SetupValue.NewObject().Set(FighterUnit, about) };
            side.Men.Add(new SetupMan { Unit = FighterUnit, Inputs = own, AtBack = 0, AtAcross = 0, Leads = true });
            return SetupCode(side);
        }

        /// <summary>
        /// fighterFromCode(code): the fighter a code holds, or null for a code that is not one. A whole side's code gives its general, else its first man; a
        /// man with no style the game knows (`isStyle`: a key of moves.js STYLES) is no fighter (a forged or old code).
        /// </summary>
        public static SavedFighter FighterFromCode(string code, Func<string, bool> isStyle, Func<string, string> polityKey = null)
        {
            SetupSide setup = SetupFromCode(code, polityKey);
            if (setup == null || setup.Men.Count == 0) return null;
            SetupMan man = setup.Men[0];
            for (int i = 0; i < setup.Men.Count; i++) if (setup.Men[i].Leads) { man = setup.Men[i]; break; }
            string style = man.Inputs.TextOf("style");
            if (style == null || isStyle == null || !isStyle(style)) return null;
            SetupValue about = man.Unit == FighterUnit ? setup.Edits.Get(FighterUnit) : null;
            string title = about != null && about.IsPlain ? about.TextOf("title") : null;
            if (string.IsNullOrEmpty(title)) title = man.Inputs.TextOf("name") ?? "";
            return new SavedFighter
            {
                Inputs = man.Inputs, Title = title, Faction = setup.Faction,
                Mounted = about != null && about.IsPlain && about.Get("mounted") != null && about.Get("mounted").Kind == SetupKind.Bool && about.Get("mounted").Flag,
            };
        }
    }
}
