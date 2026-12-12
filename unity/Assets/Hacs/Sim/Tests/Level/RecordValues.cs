// A probe record by value (unity/Tools~/probes-b3-s.mjs valueHash, the same): each row's text with every reference `{"r":N}` replaced by
// `{"h":"<row N's hash>"}`, hashed (sha256), from the row asked for down. Keys in their order, numbers as written, `{"u":1}` and every row
// below compared; only which places share one object is not (a record writes a shared object once and refers to it after). PARITY D16:
// a reload separates gear's memo sub-objects (NO_PROTECTION, NO_HELMET ...) from the memo, so a body built after a load shares none of
// them with the loaded bodies, where the live run's do; and a call's inputs, loaded from a record of their own, share nothing with the
// world they came from. Neither moves a value, and the record's sha256 shows both.
//
// Sharing is held apart (Aliases): walking the rows depth first from the root, a reference to a row met before is an alias, `<its path> ->
// <the row's first path>`. The test holds the sorted list to the JS's (the probe's `afterShared`), letting go only D16's named constants
// below and the call's inputs' objects the JS run shares with its world (the probe's `inputsShared`, found there by identity).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    internal sealed class RecordValues
    {
        private static readonly Regex Reference = new Regex("\\{\"r\":(\\d+)\\}", RegexOptions.CultureInvariant);

        /// <summary>
        /// The sharing allowed to differ (PARITY D16: a reload separates a module's constant objects, handed out by reference, from the
        /// module; a body or horse made after a load holds the module's, the loaded ones their own copy): an alias whose path and whose
        /// row's path both end so, the row the constant's literal (where given). unity/Tools~/probes-b3-s.mjs D16 is the same list.
        /// </summary>
        internal static readonly (string Suffix, string Text)[] D16 =
        {
            ("/o/protection/o/bullet", "{\"o\":{\"head\":0,\"torso\":0,\"limb\":0}}"), // outfits.js:38 NO_PROTECTION's bullet (gearTraits' spread)
            ("/o/gear/o/helmet", "{\"o\":{\"mass\":0,\"padding\":0,\"curve\":0}}"), // outfits.js:4308 NO_HELMET
            ("/o/mount/o/gaits", null), // physics/mounted.js:67 GAITS, createHorse :136 `breed.gaits ?? GAITS`
        };

        private readonly List<string> rows;
        private readonly string[] hashes;
        private readonly bool[] hashing;

        internal RecordValues(string text)
        {
            rows = RowTexts(text);
            hashes = new string[rows.Count];
            hashing = new bool[rows.Count];
        }

        internal static string ValueHash(string text) => new RecordValues(text).Hash(0);

        /// <summary>Row <paramref name="row"/>'s hash by value, the rows below it unfolded.</summary>
        internal string Hash(int row)
        {
            if (hashing[row]) throw new System.FormatException("RecordValues: row " + row + " refers to itself through its rows (a cycle)");
            if (hashes[row] == null)
            {
                hashing[row] = true;
                hashes[row] = ReviveGoldenTests.Sha256(Reference.Replace(rows[row], m => "{\"h\":\"" + Hash(int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)) + "\"}"));
                hashing[row] = false;
            }
            return hashes[row];
        }

        /// <summary>
        /// The record's aliases, sorted (ordinal: the JS's sort by UTF-16 code unit), D16's and those whose either path is at or under one
        /// of <paramref name="exempt"/> let go (probes-b3-s.mjs aliasesOf, the same).
        /// </summary>
        internal List<string> Aliases(ICollection<string> exempt)
        {
            var paths = new string[rows.Count];
            var found = new List<string>();
            Visit(0, "", paths, found, exempt);
            found.Sort(System.StringComparer.Ordinal);
            return found;
        }

        private void Visit(int index, string path, string[] paths, List<string> found, ICollection<string> exempt)
        {
            paths[index] = path;
            // (A value inside a row is a reference where it is `{"r":N}`; the row's own body, `{"o":{...}}`'s object, never is.)
            DataNode row = Data.ParseJson(rows[index], "row " + index);
            foreach (KeyValuePair<string, DataNode> tag in row.Members) // js-for-of
            {
                DataNode body = tag.Value;
                if (body.IsArray || body.IsSet)
                    for (int i = 0; i < body.Count; i++) Walk(body[i], path + "/" + tag.Key + "/" + i, paths, found, exempt);
                else if (body.IsObject)
                    foreach (KeyValuePair<string, DataNode> member in body.Members) Walk(member.Value, path + "/" + tag.Key + "/" + member.Key, paths, found, exempt); // js-for-of
            }
        }

        private void Walk(DataNode value, string at, string[] paths, List<string> found, ICollection<string> exempt)
        {
            if (value.IsArray || value.IsSet)
            {
                for (int i = 0; i < value.Count; i++) Walk(value[i], at + "/" + i, paths, found, exempt);
                return;
            }
            if (!value.IsObject) return;
            if (value.Count == 1 && value.Has("r") && value["r"].IsNumber)
            {
                int target = (int)value["r"].Number();
                if (paths[target] == null)
                {
                    Visit(target, at, paths, found, exempt);
                    return;
                }
                string to = paths[target];
                bool known = false;
                for (int d = 0; d < D16.Length; d++)
                    if (at.EndsWith(D16[d].Suffix, System.StringComparison.Ordinal) && to.EndsWith(D16[d].Suffix, System.StringComparison.Ordinal)
                        && (D16[d].Text == null || rows[target] == D16[d].Text)) known = true;
                if (!known && !Under(at, exempt) && !Under(to, exempt)) found.Add(at + " -> " + to);
                return;
            }
            foreach (KeyValuePair<string, DataNode> member in value.Members) Walk(member.Value, at + "/" + member.Key, paths, found, exempt); // js-for-of
        }

        /// <summary>Whether <paramref name="path"/> is one of <paramref name="exempt"/> or under one (the objects below it come with it).</summary>
        private static bool Under(string path, ICollection<string> exempt)
        {
            foreach (string top in exempt) // js-for-of
                if (path == top || path.StartsWith(top + "/", System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>The row an object row's <paramref name="key"/> refers to.</summary>
        internal int At(int row, string key) => (int)Data.ParseJson(rows[row], "row " + row)["o"][key]["r"].Number();

        /// <summary>The row an array row's element <paramref name="index"/> refers to.</summary>
        internal int At(int row, int index) => (int)Data.ParseJson(rows[row], "row " + row)["a"][index]["r"].Number();

        /// <summary>The rows of a record's text (`{"version":1,"root":0,"rows":[...]}`), each as written.</summary>
        private static List<string> RowTexts(string text)
        {
            int start = text.IndexOf("\"rows\":[", System.StringComparison.Ordinal);
            if (start < 0) throw new System.FormatException("RecordValues: a record with no rows");
            var found = new List<string>();
            int from = start + 8;
            int depth = 0;
            bool inString = false;
            for (int at = from; at < text.Length; at++)
            {
                char c = text[at];
                if (inString)
                {
                    if (c == '\\') at++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']')
                {
                    if (depth == 0)
                    {
                        found.Add(text.Substring(from, at - from));
                        break;
                    }
                    depth--;
                }
                else if (c == ',' && depth == 0)
                {
                    found.Add(text.Substring(from, at - from));
                    from = at + 1;
                }
            }
            return found;
        }
    }
}
