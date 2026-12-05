using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Viewer.Tests
{
    // The lofted armour's golden (Tests/Golden/loftarmour.json, unity/Tools~/golden/loftarmour.mjs), the parts the build's test reads, as
    // JsonUtility (and System.Text.Json, with fields) fill them.
    [Serializable] internal class LoftArmourGolden { public int version; public string[] roles; public LoftArmourBody[] bodies; }
    [Serializable] internal class LoftArmourBody
    {
        public string key, source, sex, inputs, look;
        public LoftArmourRecord record;
        public LoftArmourBase @base;
        public LoftArmourStages stages;
        public LoftArmourBuild build;
    }
    [Serializable] internal class LoftArmourRecord { public int flags, template; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
    [Serializable] internal class LoftArmourBase { public string scalars, rings; }
    [Serializable] internal class LoftArmourStages { public LoftArmourPre pre; }
    [Serializable] internal class LoftArmourPre
    {
        public int vertices;
        public string positions, weightPositions, indices, colors, bones, stiff, ringT, ringA, uvs;
        public int[] boneLists, stiffKinds;
        public string[] stiffKindNames;
    }
    // (mailGapsJson: the census's, outfitOf(inputs).spec.gaps.mail as the JS holds it, an array, a name ('all') or null; loftarmour.json has mailGaps alone.)
    [Serializable] internal class LoftArmourBuild { public string muscleKg, statureM, exercise, faction, outfit, mailGapsJson; public string[] mailGaps; }

    /// <summary>Reading the golden: its numbers and buffers, the man's record and dress, and the build's mesh set against the `pre` stage.</summary>
    internal static class LoftBuildGolden
    {
        public static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        public static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        public static int[] U16s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }

        /// <summary>The man's body record and its BASE block, as BaseBodyTests reads them.</summary>
        public static BodyRecord RecordOf(LoftArmourBody g)
        {
            LoftArmourRecord r = g.record;
            var record = new BodyRecord { Flags = r.flags, HeightM = F64(r.heightM), NeckIndex = F64(r.neckIndex), BreastplateFrom = F64(r.breastplate[0]), BreastplateTo = F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = F64(r.segments[i]);
            var b = new BaseRecord();
            b.SetScalars(F64s(g.@base.scalars));
            double[] rings = F64s(g.@base.rings);
            Array.Copy(rings, b.Rings, rings.Length);
            record.Base = b;
            return record;
        }

        /// <summary>What the build reads of the man's outfit: the look (outfitOf(inputs).look) and the golden's `build` block.</summary>
        public static ArmourDress DressOf(LoftArmourBody g)
        {
            LoftArmourBuild b = g.build;
            var gaps = new DressValue(DressKind.Array) { Items = new DressValue[b.mailGaps.Length] };
            for (int i = 0; i < b.mailGaps.Length; i++) gaps.Items[i] = new DressValue(DressKind.String) { Text = b.mailGaps[i] };
            if (!string.IsNullOrEmpty(b.mailGapsJson)) gaps = Json(b.mailGapsJson);
            return new ArmourDress
            {
                Look = Json(g.look), Outfit = b.outfit, Faction = b.faction, MailGaps = gaps,
                MuscleKg = F64(b.muscleKg), StatureM = F64(b.statureM), Exercise = F64(b.exercise),
            };
        }

        /// <summary>A JSON text as a <see cref="DressValue"/> tree, key order kept (the golden writes the JS's values so).</summary>
        public static DressValue Json(string text)
        {
            int at = 0;
            DressValue value = JsonValue(text, ref at);
            Space(text, ref at);
            if (at != text.Length) throw new FormatException("JSON: text after the value at " + at);
            return value;
        }

        private static void Space(string s, ref int at) { while (at < s.Length && char.IsWhiteSpace(s[at])) at++; }

        private static DressValue JsonValue(string s, ref int at)
        {
            Space(s, ref at);
            char c = s[at];
            if (c == '{')
            {
                at++;
                var keys = new List<string>();
                var items = new List<DressValue>();
                Space(s, ref at);
                if (s[at] == '}') { at++; return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() }; }
                while (true)
                {
                    Space(s, ref at);
                    keys.Add(JsonString(s, ref at));
                    Space(s, ref at);
                    if (s[at++] != ':') throw new FormatException("JSON: ':' expected at " + (at - 1));
                    items.Add(JsonValue(s, ref at));
                    Space(s, ref at);
                    char next = s[at++];
                    if (next == '}') break;
                    if (next != ',') throw new FormatException("JSON: ',' or '}' expected at " + (at - 1));
                }
                return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
            }
            if (c == '[')
            {
                at++;
                var items = new List<DressValue>();
                Space(s, ref at);
                if (s[at] == ']') { at++; return new DressValue(DressKind.Array) { Items = items.ToArray() }; }
                while (true)
                {
                    items.Add(JsonValue(s, ref at));
                    Space(s, ref at);
                    char next = s[at++];
                    if (next == ']') break;
                    if (next != ',') throw new FormatException("JSON: ',' or ']' expected at " + (at - 1));
                }
                return new DressValue(DressKind.Array) { Items = items.ToArray() };
            }
            if (c == '"') return new DressValue(DressKind.String) { Text = JsonString(s, ref at) };
            if (string.CompareOrdinal(s, at, "true", 0, 4) == 0) { at += 4; return new DressValue(DressKind.True); }
            if (string.CompareOrdinal(s, at, "false", 0, 5) == 0) { at += 5; return new DressValue(DressKind.False); }
            if (string.CompareOrdinal(s, at, "null", 0, 4) == 0) { at += 4; return DressValue.Null; }
            int from = at;
            while (at < s.Length && "+-0123456789.eE".IndexOf(s[at]) >= 0) at++;
            if (at == from) throw new FormatException("JSON: a value expected at " + at);
            return new DressValue(DressKind.Number) { Number = double.Parse(s.Substring(from, at - from), NumberStyles.Float, CultureInfo.InvariantCulture) };
        }

        private static string JsonString(string s, ref int at)
        {
            if (s[at++] != '"') throw new FormatException("JSON: a string expected at " + (at - 1));
            var text = new StringBuilder();
            while (true)
            {
                char c = s[at++];
                if (c == '"') return text.ToString();
                if (c != '\\') { text.Append(c); continue; }
                char e = s[at++];
                switch (e)
                {
                    case 'n': text.Append('\n'); break;
                    case 't': text.Append('\t'); break;
                    case 'r': text.Append('\r'); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'u': text.Append((char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber)); at += 4; break;
                    default: text.Append(e); break;
                }
            }
        }

        /// <summary>
        /// The build's mesh set against the golden's `pre` stage. Counts, triangles, roles, bone lists (by identity, first met, and their
        /// bones), stiff bodies and their kinds must match exactly (each mismatch is added to <paramref name="failures"/>); the doubles
        /// (positions, weight positions, ring t and angle, uvs; NaN where the JS has none) are compared bit for bit and their worst gap
        /// returned in <paramref name="report"/> (the caller holds them to its bar).
        /// </summary>
        public static double Compare(LoftArmourPre want, string[] roles, ArmourMesh got, List<string> failures, StringBuilder report)
        {
            int count = got.Count;
            if (count != want.vertices) failures.Add($"vertices: want {want.vertices}, got {count}");
            Exact("indices", U16s(want.indices), got.Indices.ToArray(), failures);
            var colors = new int[got.Colors.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = Array.IndexOf(roles, got.Colors[i]);
            Exact("colors (role index)", U16s(want.colors), colors, failures);
            // bone lists by identity, in the order first met (0: none)
            var lists = new List<int[]>();
            var bones = new int[got.Bones.Count];
            for (int i = 0; i < bones.Length; i++)
            {
                int[] list = got.Bones[i];
                if (list == null) continue;
                int at = lists.FindIndex(l => ReferenceEquals(l, list));
                if (at < 0) { lists.Add(list); at = lists.Count - 1; }
                bones[i] = at + 1;
            }
            Exact("bones (list identity)", U16s(want.bones), bones, failures);
            var masks = new int[lists.Count];
            for (int i = 0; i < masks.Length; i++) foreach (int bone in lists[i]) masks[i] |= 1 << bone;
            Exact("bone lists (masks)", want.boneLists, masks, failures);
            Exact("stiff", U16s(want.stiff), got.Stiff.ToArray(), failures);
            var kinds = new List<int>();
            var kindNames = new List<string>();
            foreach (KeyValuePair<int, string> pair in got.Kinds) { kinds.Add(pair.Key); kindNames.Add(pair.Value); }
            Exact("stiff kinds (bodies)", want.stiffKinds, kinds.ToArray(), failures);
            if (string.Join(",", want.stiffKindNames) != string.Join(",", kindNames)) failures.Add($"stiff kinds (names): want {string.Join(",", want.stiffKindNames)}, got {string.Join(",", kindNames)}");
            var ringT = new double[count];
            var ringA = new double[count];
            var uvs = new double[count * 2];
            for (int v = 0; v < count; v++)
            {
                ringT[v] = got.RingT.TryGetValue(v, out double t) ? t : double.NaN;
                ringA[v] = got.RingA.TryGetValue(v, out double a) ? a : double.NaN;
                bool has = got.Uvs.TryGetValue(v, out double[] uv);
                uvs[v * 2] = has ? uv[0] : double.NaN;
                uvs[v * 2 + 1] = has ? uv[1] : double.NaN;
            }
            double worst = 0;
            worst = Math.Max(worst, Near("positions", F64s(want.positions), got.Positions.ToArray(), failures, report));
            worst = Math.Max(worst, Near("weightPositions", F64s(want.weightPositions), got.WeightPositions.ToArray(), failures, report));
            worst = Math.Max(worst, Near("ringT", F64s(want.ringT), ringT, failures, report));
            worst = Math.Max(worst, Near("ringA", F64s(want.ringA), ringA, failures, report));
            worst = Math.Max(worst, Near("uvs", F64s(want.uvs), uvs, failures, report));
            return worst;
        }

        private static void Exact(string what, int[] want, int[] got, List<string> failures)
        {
            if (want.Length != got.Length) failures.Add($"{what}: want {want.Length} values, got {got.Length}");
            int n = Math.Min(want.Length, got.Length);
            for (int i = 0; i < n; i++)
                if (want[i] != got[i])
                {
                    failures.Add($"{what}: first differs at {i}: want {want[i]}, got {got[i]}");
                    return;
                }
        }

        /// <summary>The worst gap between two lists of doubles (NaN only against NaN); a NaN against a number is a failure.</summary>
        private static double Near(string what, double[] want, double[] got, List<string> failures, StringBuilder report)
        {
            if (want.Length != got.Length) failures.Add($"{what}: want {want.Length} values, got {got.Length}");
            int n = Math.Min(want.Length, got.Length);
            double most = 0;
            int exact = 0, worstAt = -1, nanAt = -1;
            for (int i = 0; i < n; i++)
            {
                bool wantNaN = double.IsNaN(want[i]), gotNaN = double.IsNaN(got[i]);
                if (wantNaN || gotNaN)
                {
                    if (wantNaN && gotNaN) exact++;
                    else if (nanAt < 0) nanAt = i;
                    continue;
                }
                if (BitConverter.DoubleToInt64Bits(want[i]) == BitConverter.DoubleToInt64Bits(got[i])) { exact++; continue; }
                double d = Math.Abs(want[i] - got[i]);
                if (d > most || worstAt < 0) { most = Math.Max(most, d); worstAt = i; }
            }
            if (nanAt >= 0) failures.Add($"{what}: one side has none at {nanAt}: want {want[nanAt]:R}, got {got[nanAt]:R}");
            report.Append($"  {what}: {n} values, {exact} bit-exact, max diff {most:E3}");
            if (worstAt >= 0) report.Append($" (at {worstAt}: want {want[worstAt]:R}, got {got[worstAt]:R})");
            report.AppendLine();
            return most;
        }
    }
}
