using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Sim.Armour;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The armour a blow meets, swept (REVIEW-2's F3; Golden/arms-guard.json, written by unity/Tools~/golden/arms-guard.mjs): protectionAt,
    /// armourPieceAt and wornProtection (physics.js :969, :1016, :1086; TA8's Arms.Guard.cs, called as it is) over every kit of the pack, every
    /// capsule key, `along` absent, 0.1, 0.5 and 0.95, and wornProtection with each state of wear (whole, 0.95 and 0.5 left, gone), each kit
    /// made by gearTraits from the golden's inputs (Outfits.GearTraits: OutfitsFnsGoldenTests proves its figures bit-identical) and every call
    /// made on it in the golden's order. Each result is the source's by bits and by key order (GuardOver's keys as the source's object made
    /// them; an armour piece's { from, to, material, slot }); an object of the kit's own the source hands out by reference (its protection's
    /// `bullet` and `regions`) must be the C# kit's own object, and wornProtection's argument handed back must be the argument itself.
    /// A case is a kit; SweepByFunctionAndExit runs the whole sweep and writes the rows by function and by kitGuardAt's exit.
    /// A row that differs from the source is a defect of the port: Known lists it, by its row name, with the defect's id and its difference.
    /// A kit whose only differing rows are Known ends Inconclusive and says the id; a Known row that is exact now fails until its entry is
    /// taken out.
    /// </summary>
    public class ArmsGuardSweepTests
    {
        private static readonly Lazy<DataNode> GoldenFile = new Lazy<DataNode>(() => SimFiles.Golden("arms-guard"));

        private static DataNode Golden => GoldenFile.Value;

        private static Tables T => WeaponsFixture.T;

        /// <summary>The rows that differ from the source, by row name (see RowName), each with its defect's id and its difference, whole.</summary>
        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        {
        };

        private static readonly Regex F64 = new Regex("^\\S+ [0-9a-f]{16}$");

        private static readonly string[] PieceKeys = { "from", "to", "material", "slot" };

        public static IEnumerable<TestCaseData> Kits()
        {
            IReadOnlyList<DataNode> kits = Golden["kits"].Items;
            for (int i = 0; i < kits.Count; i++) yield return new TestCaseData(i).SetName("ArmsGuardSweep " + kits[i]["name"].Text());
        }

        [TestCaseSource(nameof(Kits))]
        public void EachKitIsTheSources(int index)
        {
            var tally = new Tally();
            List<string> differences = Sweep(Golden["kits"][index], tally);
            Settle(differences, Golden["kits"][index]["name"].Text());
        }

        [Test]
        public void SweepByFunctionAndExit()
        {
            DataNode golden = Golden;
            var tally = new Tally();
            var differences = new List<string>();
            IReadOnlyList<DataNode> kits = golden["kits"].Items;
            for (int i = 0; i < kits.Count; i++) differences.AddRange(Sweep(kits[i], tally));
            int places = kits.Count * golden["keys"].Count * golden["alongs"].Count;
            Assert.That(tally.Rows["protectionAt"], Is.EqualTo(places));
            Assert.That(tally.Rows["armourPieceAt"], Is.EqualTo(places));
            Assert.That(tally.Rows["wornProtection"], Is.EqualTo(places * golden["worn"].Count));
            var text = new StringBuilder();
            text.AppendLine("arms-guard: " + kits.Count + " kits, " + places + " places, " + golden["results"].Count + " distinct results");
            foreach (string fn in new[] { "protectionAt", "armourPieceAt", "wornProtection" })
                text.AppendLine(fn + ": " + tally.Rows[fn] + " rows, " + (tally.Rows[fn] - tally.Differ(fn)) + " exact, " + tally.Differ(fn) + " differ");
            IReadOnlyList<DataNode> exits = golden["exits"].Items;
            DataNode counted = golden["counts"]["protectionAt"];
            for (int e = 0; e < exits.Count; e++)
            {
                string exit = exits[e].Text();
                int rows = tally.ByExit.TryGetValue(exit, out int n) ? n : 0;
                int differ = tally.ByExitDiffer.TryGetValue(exit, out int d) ? d : 0;
                text.AppendLine("  kitGuardAt exit " + exit + ": " + rows + " rows, " + (rows - differ) + " exact" + (rows == 0 ? " (no row reaches it)" : ""));
                Assert.That(rows, Is.EqualTo(counted[exit].Int()), "the golden's own count of exit " + exit);
            }
            var unreached = new List<string>();
            for (int e = 0; e < exits.Count; e++) if (!tally.ByExit.ContainsKey(exits[e].Text())) unreached.Add(exits[e].Text());
            var listed = new List<string>();
            foreach (DataNode name in golden["counts"]["unreached"].Items) listed.Add(name.Text());
            Assert.That(string.Join(",", unreached), Is.EqualTo(string.Join(",", listed)), "the exits no row reaches");
            TestContext.Out.WriteLine(text.ToString());
            Settle(differences, "the sweep");
        }

        [Test]
        public void EachKnownRowIsARowOfTheGolden()
        {
            var names = new HashSet<string>();
            DataNode golden = Golden;
            IReadOnlyList<DataNode> kits = golden["kits"].Items;
            IReadOnlyList<DataNode> keys = golden["keys"].Items;
            IReadOnlyList<DataNode> alongs = golden["alongs"].Items;
            for (int i = 0; i < kits.Count; i++)
                for (int k = 0; k < keys.Count; k++)
                    for (int a = 0; a < alongs.Count; a++)
                    {
                        string place = kits[i]["name"].Text() + " " + keys[k].Text() + " " + AlongText(Along(alongs[a]));
                        names.Add(RowName("protectionAt", place));
                        names.Add(RowName("armourPieceAt", place));
                        for (int w = 0; w < golden["worn"].Count; w++) names.Add(RowName("wornProtection" + w, place));
                    }
            foreach (string name in Known.Keys) Assert.That(names.Contains(name), Is.True, "Known names no row of arms-guard.json: " + name);
        }

        // ---- the sweep of one kit ------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public readonly Dictionary<string, int> Rows = new Dictionary<string, int> { { "protectionAt", 0 }, { "armourPieceAt", 0 }, { "wornProtection", 0 } };
            public readonly Dictionary<string, int> Differing = new Dictionary<string, int>();
            public readonly Dictionary<string, int> ByExit = new Dictionary<string, int>();
            public readonly Dictionary<string, int> ByExitDiffer = new Dictionary<string, int>();

            public int Differ(string fn) => Differing.TryGetValue(fn, out int n) ? n : 0;

            public static void Add(Dictionary<string, int> map, string key) => map[key] = (map.TryGetValue(key, out int n) ? n : 0) + 1;
        }

        /// <summary>A row's name: "fn kit key along" (wornProtection's fn with the index of its state of wear, wornProtection0 .. 3).</summary>
        private static string RowName(string fn, string place) => fn + " " + place;

        private static double? Along(DataNode node) => node.IsObject ? (double?)null : SimFiles.Double(node);

        private static string AlongText(double? along) => along == null ? "whole" : along.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        private static ArmourLeft Worn(DataNode node)
        {
            var worn = new ArmourLeft();
            foreach (KeyValuePair<string, DataNode> pair in node["o"].Members) // js-for-of
            {
                if (pair.Key == "keep") worn.Keep = SimFiles.Double(pair.Value);
                else if (pair.Key == "gape") worn.Gape = SimFiles.Double(pair.Value);
                else if (pair.Key == "gone") worn.Gone = pair.Value.Bool();
                else throw new InvalidOperationException("armourWornAt's result has a key " + pair.Key);
            }
            return worn;
        }

        /// <summary>Every call of one kit, in the golden's order, each against its result; the differing rows, each "row name [exit]: what differs".</summary>
        private static List<string> Sweep(DataNode kit, Tally tally)
        {
            DataNode golden = Golden;
            DataNode results = golden["results"];
            IReadOnlyList<DataNode> keys = golden["keys"].Items;
            IReadOnlyList<DataNode> alongs = golden["alongs"].Items;
            IReadOnlyList<DataNode> worn = golden["worn"].Items;
            IReadOnlyList<DataNode> exits = golden["exits"].Items;
            string name = kit["name"].Text();
            GearTraits gear = Outfits.GearTraits(T, WeaponsFixture.M, new MemoTables(), OutfitInputs.From(kit["inputs"]));
            var differences = new List<string>();
            for (int k = 0; k < keys.Count; k++)
            {
                string key = keys[k].Text();
                for (int a = 0; a < alongs.Count; a++)
                {
                    int cell = k * alongs.Count + a;
                    double? along = Along(alongs[a]);
                    string place = name + " " + key + " " + AlongText(along);
                    string exit = exits[kit["exit"][cell].Int()].Text();
                    var found = new List<string>();

                    GuardOver protection = Arms.ProtectionAt(T, gear, key, along);
                    MatchGuard(results[kit["protectionAt"][cell].Int()], protection, gear, null, "", found);
                    Count(tally, "protectionAt", RowName("protectionAt", place), exit, found, differences);
                    tally.Rows["protectionAt"]++;
                    Tally.Add(tally.ByExit, exit);
                    if (found.Count > 0) Tally.Add(tally.ByExitDiffer, exit);

                    found = new List<string>();
                    CoverPiece piece = Arms.ArmourPieceAt(T, gear, key, along);
                    MatchPiece(results[kit["armourPieceAt"][cell].Int()], piece, found);
                    Count(tally, "armourPieceAt", RowName("armourPieceAt", place), exit, found, differences);
                    tally.Rows["armourPieceAt"]++;

                    for (int w = 0; w < worn.Count; w++)
                    {
                        found = new List<string>();
                        GuardOver left = Arms.WornProtection(T, gear, key, protection, Worn(worn[w]));
                        MatchGuard(results[kit["worn" + w][cell].Int()], left, gear, protection, "", found);
                        Count(tally, "wornProtection", RowName("wornProtection" + w, place), exit, found, differences);
                        tally.Rows["wornProtection"]++;
                    }
                }
            }
            return differences;
        }

        private static void Count(Tally tally, string fn, string row, string exit, List<string> found, List<string> differences)
        {
            if (found.Count == 0)
            {
                if (Known.ContainsKey(row)) differences.Add("KNOWN-EXACT " + row + ": exact now; take its Known entry out");
                return;
            }
            Tally.Add(tally.Differing, fn);
            string difference = string.Join("; ", found);
            if (Known.TryGetValue(row, out string known))
            {
                if (!known.EndsWith(difference, StringComparison.Ordinal)) differences.Add(row + " [" + exit + "]: " + difference + " (Known says: " + known + ")");
                else differences.Add("KNOWN " + row + ": " + known);
                return;
            }
            differences.Add(row + " [" + exit + "]: " + difference);
        }

        /// <summary>No differences passes; only Known rows, still as Known says, is Inconclusive with their ids; anything else fails, naming the rows.</summary>
        private static void Settle(List<string> differences, string what)
        {
            if (differences.Count == 0) return;
            var open = differences.FindAll(each => !each.StartsWith("KNOWN ", StringComparison.Ordinal));
            if (open.Count == 0)
            {
                Assert.Inconclusive(what + ": " + differences.Count + " Known rows differ from the source: " + string.Join(" | ", differences.GetRange(0, Math.Min(6, differences.Count))));
                return;
            }
            Assert.Fail(what + ": " + open.Count + " rows differ from the source (and " + (differences.Count - open.Count) + " Known):\n  " + string.Join("\n  ", open.GetRange(0, Math.Min(24, open.Count))));
        }

        // ---- a result against the golden's ---------------------------------------------------------------------------------------------------

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u") && node.Count == 1;

        private static bool IsReference(DataNode node) => node.IsObject && node.Has("=") && node.Count == 1;

        /// <summary>The kit's own object at a path of gearTraits's result ("protection/bullet").</summary>
        private static object Resolve(GearTraits gear, string path)
        {
            string[] parts = path.Split('/');
            object at;
            switch (parts[0])
            {
                case "protection": at = gear.Protection; break;
                case "under": at = gear.Under; break;
                case "handCover": at = gear.HandCover; break;
                case "footCover": at = gear.FootCover; break;
                default: throw new InvalidOperationException("arms-guard: a reference into the kit's " + parts[0] + ", which this test does not resolve");
            }
            for (int i = 1; i < parts.Length; i++)
            {
                if (!(at is TableRecord record)) throw new InvalidOperationException("arms-guard: " + path + " goes through a " + (at == null ? "null" : at.GetType().Name));
                at = record.Get(parts[i]);
            }
            return at;
        }

        private static string Show(object x)
        {
            switch (x)
            {
                case null: return "undefined";
                case double d: return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + BitConverter.DoubleToInt64Bits(d).ToString("x16");
                case bool b: return b ? "true" : "false";
                case string s: return "'" + s + "'";
                case GuardOver g:
                {
                    var keys = new List<string>();
                    for (int i = 0; i < g.Count; i++) keys.Add(g.KeyAt(i));
                    return "{" + string.Join(",", keys) + "}";
                }
                case TableRecord r: return r.GetType().Name + "{" + string.Join(",", r.Keys) + "}";
                default: return x.GetType().Name;
            }
        }

        private static string ShowWant(DataNode node)
        {
            if (node.IsNull) return "null";
            if (node.IsBool) return node.Bool() ? "true" : "false";
            if (node.IsString) return F64.IsMatch(node.Text()) ? node.Text() : "'" + node.Text() + "'";
            if (IsUndefined(node)) return "undefined";
            if (IsReference(node)) return "=" + node["="].Text();
            if (node.IsObject && node.Has("o"))
            {
                var keys = new List<string>();
                foreach (KeyValuePair<string, DataNode> member in node["o"].Members) keys.Add(member.Key); // js-for-of
                return "{" + string.Join(",", keys) + "}";
            }
            return node.Path;
        }

        /// <summary>A guard (protectionAt's, wornProtection's) against the golden's: a fresh object key by key in order, or a reference.</summary>
        private static void MatchGuard(DataNode want, GuardOver have, GearTraits gear, GuardOver argument, string path, List<string> found)
        {
            if (IsReference(want))
            {
                string name = want["="].Text();
                object same = name == "argument" ? argument : Resolve(gear, name);
                if (!ReferenceEquals(have, same)) found.Add("the source hands back " + name + " itself, not " + Show(have));
                return;
            }
            if (want.IsNull || !want.IsObject || !want.Has("o"))
            {
                found.Add("want " + ShowWant(want) + ", got " + Show(have));
                return;
            }
            if (have == null)
            {
                found.Add("want " + ShowWant(want) + ", got null");
                return;
            }
            if (argument != null && ReferenceEquals(have, argument)) found.Add("the source makes a new object, the C# hands back its argument");
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in want["o"].Members) keys.Add(member.Key); // js-for-of
            var own = new List<string>();
            for (int i = 0; i < have.Count; i++) own.Add(have.KeyAt(i));
            if (string.Join(",", own) != string.Join(",", keys))
            {
                found.Add("keys {" + string.Join(",", keys) + "}, got {" + string.Join(",", own) + "}");
                return;
            }
            for (int i = 0; i < keys.Count; i++) MatchValue(want["o"][keys[i]], have.ValueAt(i), gear, keys[i], found);
        }

        /// <summary>A value of a guard: a number by its bits, a flag, a stuff, undefined (null in a GuardOver), or the kit's own record by reference.</summary>
        private static void MatchValue(DataNode want, object have, GearTraits gear, string key, List<string> found)
        {
            if (IsUndefined(want))
            {
                if (have != null) found.Add(key + ": want undefined, got " + Show(have));
                return;
            }
            if (IsReference(want))
            {
                object same = Resolve(gear, want["="].Text());
                if (same == null || !ReferenceEquals(have, same)) found.Add(key + ": want the kit's own " + want["="].Text() + ", got " + Show(have));
                return;
            }
            if (want.IsBool)
            {
                if (!(have is bool flag) || flag != want.Bool()) found.Add(key + ": want " + ShowWant(want) + ", got " + Show(have));
                return;
            }
            if (want.IsString && F64.IsMatch(want.Text()))
            {
                if (!(have is double number) || BitConverter.DoubleToInt64Bits(number) != SimFiles.Bits(want)) found.Add(key + ": want " + want.Text() + ", got " + Show(have));
                return;
            }
            if (want.IsString)
            {
                if (!(have is string text) || text != want.Text()) found.Add(key + ": want " + ShowWant(want) + ", got " + Show(have));
                return;
            }
            // (null, a fresh object: the source's guards hold neither; a C# GuardOver cannot tell null from undefined.)
            found.Add(key + ": want " + ShowWant(want) + ", which a guard does not hold; got " + Show(have));
        }

        /// <summary>armourPieceAt's result: null, or the piece { from, to, material, slot } in the source's key order.</summary>
        private static void MatchPiece(DataNode want, CoverPiece have, List<string> found)
        {
            if (want.IsNull)
            {
                if (have != null) found.Add("want null, got a piece " + have.Slot + " " + have.Material);
                return;
            }
            if (!want.IsObject || !want.Has("o"))
            {
                found.Add("want " + ShowWant(want) + ", got " + (have == null ? "null" : "a piece"));
                return;
            }
            if (have == null)
            {
                found.Add("want a piece " + ShowWant(want) + ", got null");
                return;
            }
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in want["o"].Members) keys.Add(member.Key); // js-for-of
            if (string.Join(",", keys) != string.Join(",", PieceKeys))
            {
                found.Add("keys {" + string.Join(",", keys) + "}, got {" + string.Join(",", PieceKeys) + "}");
                return;
            }
            DataNode o = want["o"];
            if (BitConverter.DoubleToInt64Bits(have.From) != SimFiles.Bits(o["from"])) found.Add("from: want " + o["from"].Text() + ", got " + Show(have.From));
            if (BitConverter.DoubleToInt64Bits(have.To) != SimFiles.Bits(o["to"])) found.Add("to: want " + o["to"].Text() + ", got " + Show(have.To));
            if (have.Material != o["material"].Text()) found.Add("material: want '" + o["material"].Text() + "', got " + Show(have.Material));
            if (have.Slot != o["slot"].Text()) found.Add("slot: want '" + o["slot"].Text() + "', got " + Show(have.Slot));
        }
    }
}
