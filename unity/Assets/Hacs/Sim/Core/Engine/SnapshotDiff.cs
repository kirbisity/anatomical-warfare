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

        /// <summary>Null, undefined and an absent key are one (design 5.3); false tells them apart (the codec's own tests).</summary>
        public bool NullishEqual = true;

        /// <summary>The first `limit` differences, walking both from the root in the expected snapshot's order.</summary>
        public List<SnapshotDifference> Compare(SnapshotDoc expected, SnapshotDoc actual, int limit = 20)
        {
            var walk = new Walk(this, expected, actual, limit);
            walk.Value(SnapshotValue.Ref(expected.Root), SnapshotValue.Ref(actual.Root), "");
            return walk.Found;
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

            public void Value(SnapshotValue e, SnapshotValue a, string path)
            {
                if (Full) return;
                if (e.Kind == SnapshotValueKind.Ref && a.Kind == SnapshotValueKind.Ref)
                {
                    Rows(e.Row, a.Row, path);
                    return;
                }
                if (_diff.NullishEqual && Nullish(e) && Nullish(a)) return;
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
                return System.Math.Abs(e - a) <= _diff.Relative * scale;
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
                    if (actualAt.TryGetValue(key, out int j))
                    {
                        if (j < lastCommon) ordered = false;
                        lastCommon = j;
                        Value(x.Values[i], y.Values[j], Join(path, key));
                    }
                    else if (!(_diff.NullishEqual && Nullish(x.Values[i]))) Add(Join(path, key), Show(x.Values[i]), "no key");
                }
                for (int j = 0; j < y.Keys.Count && !Full; j++)
                    if (!expectedKeys.Contains(y.Keys[j]) && !(_diff.NullishEqual && Nullish(y.Values[j]))) Add(Join(path, y.Keys[j]), "no key", Show(y.Values[j]));
                if (!ordered) Add(path + " (key order)", string.Join(",", x.Keys), string.Join(",", y.Keys));
            }
        }
    }
}
