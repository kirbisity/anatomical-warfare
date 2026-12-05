// The phase and step parity comparison (CORE-SEAMS "One-step parity"; unity/ENGINE-DESIGN.md 4.4, 5.3): two snapshots walked
// together from their roots, in the expected one's order, so row numbering does not matter but sharing does.
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed class SnapshotDiff
    {
        /// <summary>
        /// Relative tolerance for float64 values that are not both integers (CORE-SEAMS: 1e-9); 0 is exact. Integers (ids, counts,
        /// `rng.state`), strings, booleans, kinds, lengths, key order and sharing are always exact.
        /// </summary>
        public double Relative = 1e-9;

        /// <summary>
        /// Absolute floor for the same numbers near 0, where no relative tolerance accepts anything: 1e-12. A quantity that should
        /// cancel to 0 keeps rounding noise of a few ulps of its operands, and the world's quantities run to ~1e3 (m, kg, N; ulp ~1e-13).
        /// 0 is none; not used when Relative is 0 (exact).
        /// </summary>
        public double Absolute = 1e-12;

        /// <summary>
        /// The fields where null, undefined and an absent key are one (design 5.3), by census label (`world.fighters[].mount`: indices
        /// as [], {}, &lt;&gt;; a probe record's root keys world, engine, memo). Empty by default: strict everywhere.
        /// </summary>
        public readonly OrderedSet<string> NullishEqual = new OrderedSet<string>();

        /// <summary>A path's census label: [3] to [], {3} to {}, &lt;3&gt; to &lt;&gt;, &lt;key 3&gt; to &lt;key&gt;.</summary>
        public static string Label(string path)
        {
            var sink = new TextSink(path.Length);
            for (int i = 0; i < path.Length; i++)
            {
                char c = path[i];
                sink.Append(c);
                if (c != '[' && c != '{' && c != '<') continue;
                int end = path.IndexOf(c == '[' ? ']' : c == '{' ? '}' : '>', i);
                if (end < 0) continue;
                if (c == '<' && string.CompareOrdinal(path, i + 1, "key", 0, 3) == 0) sink.Append("key");
                i = end - 1;
            }
            return sink.Text();
        }

        /// <summary>The first `limit` differences, walking both from the root in the expected snapshot's order.</summary>
        public List<SnapshotDifference> Compare(SnapshotDoc expected, SnapshotDoc actual, int limit = 20)
        {
            var walk = new Walk(this, expected, actual, limit);
            walk.Value(SnapshotValue.Ref(expected.Root), SnapshotValue.Ref(actual.Root), "");
            walk.TableLists();
            return walk.Found;
        }

        /// <summary>A probe record's `tables` (SnapshotTables.cs): row -> table path; empty for a record without one.</summary>
        private static OrderedMap<int, string> TableList(SnapshotDoc doc)
        {
            var list = new OrderedMap<int, string>();
            SnapshotRow root = doc.Rows[doc.Root];
            int at = root.Kind == SnapshotRowKind.Object ? root.Keys.IndexOf("tables") : -1;
            if (at < 0 || root.Values[at].Kind != SnapshotValueKind.Ref) return list;
            List<SnapshotValue> values = doc.Rows[root.Values[at].Row].Values;
            for (int i = 0; i + 1 < values.Count; i += 2)
                if (values[i].Kind == SnapshotValueKind.Ref) list[values[i].Row] = values[i + 1].Text;
            return list;
        }

        private sealed class Walk
        {
            private readonly SnapshotDiff _diff;
            private readonly SnapshotDoc _expected;
            private readonly SnapshotDoc _actual;
            private readonly int _limit;
            private readonly int[] _pairOfExpected;
            private readonly int[] _pairOfActual;
            public readonly List<SnapshotDifference> Found = new List<SnapshotDifference>();

            public Walk(SnapshotDiff diff, SnapshotDoc expected, SnapshotDoc actual, int limit)
            {
                _diff = diff;
                _expected = expected;
                _actual = actual;
                _limit = limit;
                _pairOfExpected = Filled(expected.Rows.Count);
                _pairOfActual = Filled(actual.Rows.Count);
                _pathOfExpected = new string[expected.Rows.Count];
            }

            /// <summary>The path each expected row was first paired at.</summary>
            private readonly string[] _pathOfExpected;

            /// <summary>
            /// The probe records' `tables` lists, by the rows the walk paired (row numbers differ where the records do): a row is the same
            /// table object in both, or a table object in neither. A row the walk never reached is reported where the walk left it.
            /// </summary>
            public void TableLists()
            {
                OrderedMap<int, string> expected = TableList(_expected);
                OrderedMap<int, string> actual = TableList(_actual);
                foreach (KeyValuePair<int, string> entry in expected) // js-for-of
                {
                    if (Full) return;
                    int a = _pairOfExpected[entry.Key];
                    if (a < 0) continue;
                    string theirs = actual.TryGetValue(a, out string path) ? path : null;
                    if (theirs != entry.Value) Add("tables(" + _pathOfExpected[entry.Key] + ")", entry.Value, theirs ?? "not listed");
                }
                foreach (KeyValuePair<int, string> entry in actual) // js-for-of
                {
                    if (Full) return;
                    int e = _pairOfActual[entry.Key];
                    if (e >= 0 && !expected.ContainsKey(e)) Add("tables(" + _pathOfExpected[e] + ")", "not listed", entry.Value);
                }
            }

            private static int[] Filled(int count)
            {
                var pairs = new int[count];
                for (int i = 0; i < count; i++) pairs[i] = -1;
                return pairs;
            }

            private bool Full => Found.Count >= _limit;

            private void Add(string path, string expected, string actual)
            {
                if (!Full) Found.Add(new SnapshotDifference(path.Length == 0 ? "(root)" : path, expected, actual));
            }

            private static string Join(string path, string key) => path.Length == 0 ? key : path + "." + key;

            private static string Show(SnapshotValue v)
            {
                switch (v.Kind)
                {
                    case SnapshotValueKind.Null: return "null";
                    case SnapshotValueKind.Undefined: return "undefined";
                    case SnapshotValueKind.Function: return "a function";
                    case SnapshotValueKind.Bool: return v.Row != 0 ? "true" : "false";
                    case SnapshotValueKind.String: return "\"" + v.Text + "\"";
                    case SnapshotValueKind.Number: return v.Number == 0 && double.IsNegative(v.Number) ? "-0" : Js.NumberToString(v.Number);
                    default: return "row " + v.Row;
                }
            }

            private bool Nullish(SnapshotValue v) => v.IsNullish;

            private bool Loose(string path) => _diff.NullishEqual.Count > 0 && _diff.NullishEqual.Contains(Label(path));

            public void Value(SnapshotValue e, SnapshotValue a, string path)
            {
                if (Full) return;
                if (e.Kind == SnapshotValueKind.Ref && a.Kind == SnapshotValueKind.Ref)
                {
                    Rows(e.Row, a.Row, path);
                    return;
                }
                if (Nullish(e) && Nullish(a) && Loose(path)) return;
                if (e.Kind != a.Kind)
                {
                    Add(path, Show(e), Show(a));
                    return;
                }
                switch (e.Kind)
                {
                    case SnapshotValueKind.Number:
                        if (!SameNumber(e.Number, a.Number)) Add(path, Show(e), Show(a));
                        return;
                    case SnapshotValueKind.String:
                        if (e.Text != a.Text) Add(path, Show(e), Show(a));
                        return;
                    case SnapshotValueKind.Bool:
                        if (e.Row != a.Row) Add(path, Show(e), Show(a));
                        return;
                }
            }

            private bool SameNumber(double e, double a)
            {
                if (double.IsNaN(e) || double.IsNaN(a)) return double.IsNaN(e) && double.IsNaN(a);
                if (e == a) return e != 0 || double.IsNegative(e) == double.IsNegative(a);
                bool integers = e == System.Math.Floor(e) && a == System.Math.Floor(a);
                if (integers || _diff.Relative <= 0 || double.IsInfinity(e) || double.IsInfinity(a)) return false;
                double scale = Js.Max(System.Math.Abs(e), System.Math.Abs(a));
                double off = System.Math.Abs(e - a);
                return off <= _diff.Relative * scale || off <= _diff.Absolute;
            }

            private void Rows(int e, int a, string path)
            {
                if (_pairOfExpected[e] == a && _pairOfActual[a] == e) return;
                if (_pairOfExpected[e] >= 0 || _pairOfActual[a] >= 0)
                {
                    Add(path, "row " + e + " (paired with " + _pairOfExpected[e] + ")", "row " + a + " (paired with " + _pairOfActual[a] + "): sharing differs");
                    return;
                }
                _pairOfExpected[e] = a;
                _pairOfActual[a] = e;
                _pathOfExpected[e] = path;
                SnapshotRow x = _expected.Rows[e];
                SnapshotRow y = _actual.Rows[a];
                if (x.Kind != y.Kind || x.TypedName != y.TypedName)
                {
                    Add(path, x.Kind + (x.TypedName != null ? " " + x.TypedName : ""), y.Kind + (y.TypedName != null ? " " + y.TypedName : ""));
                    return;
                }
                if (x.Kind == SnapshotRowKind.Object)
                {
                    Object(x, y, path);
                    return;
                }
                if (x.Values.Count != y.Values.Count) Add(path + ".length", Js.NumberToString(x.Kind == SnapshotRowKind.Map ? x.Values.Count / 2 : x.Values.Count), Js.NumberToString(y.Kind == SnapshotRowKind.Map ? y.Values.Count / 2 : y.Values.Count));
                int count = x.Values.Count < y.Values.Count ? x.Values.Count : y.Values.Count;
                for (int i = 0; i < count && !Full; i++)
                {
                    string at = x.Kind == SnapshotRowKind.Map ? path + (i % 2 == 0 ? "<key " : "<") + Js.NumberToString(i / 2) + ">" : x.Kind == SnapshotRowKind.Set ? path + "{" + Js.NumberToString(i) + "}" : path + "[" + Js.NumberToString(i) + "]";
                    Value(x.Values[i], y.Values[i], at);
                }
            }

            private void Object(SnapshotRow x, SnapshotRow y, string path)
            {
                var actualAt = new OrderedMap<string, int>();
                for (int i = 0; i < y.Keys.Count; i++) actualAt[y.Keys[i]] = i;
                var expectedKeys = new OrderedSet<string>();
                int lastCommon = -1;
                bool ordered = true;
                for (int i = 0; i < x.Keys.Count && !Full; i++)
                {
                    string key = x.Keys[i];
                    expectedKeys.Add(key);
                    // The probe root's `tables` is compared by the rows paired (TableLists), not by position.
                    if (path.Length == 0 && key == "tables" && actualAt.ContainsKey(key)) continue;
                    if (actualAt.TryGetValue(key, out int j))
                    {
                        if (j < lastCommon) ordered = false;
                        lastCommon = j;
                        Value(x.Values[i], y.Values[j], Join(path, key));
                    }
                    else if (!(Nullish(x.Values[i]) && Loose(Join(path, key)))) Add(Join(path, key), Show(x.Values[i]), "no key");
                }
                for (int j = 0; j < y.Keys.Count && !Full; j++)
                    if (!expectedKeys.Contains(y.Keys[j]) && !(Nullish(y.Values[j]) && Loose(Join(path, y.Keys[j])))) Add(Join(path, y.Keys[j]), "no key", Show(y.Values[j]));
                if (!ordered) Add(path + " (key order)", string.Join(",", x.Keys), string.Join(",", y.Keys));
            }
        }
    }
}
