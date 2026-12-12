// A probe record by value (unity/Tools~/probes-b3-s.mjs valueHash, the same): each row's text with every reference `{"r":N}` replaced by
// `{"h":"<row N's hash>"}`, hashed (sha256), from the row asked for down. Keys in their order, numbers as written, `{"u":1}` and every row
// below compared; only which places share one object is not (a record writes a shared object once and refers to it after). PARITY D16:
// a reload separates gear's memo sub-objects (NO_PROTECTION, NO_HELMET ...) from the memo, so a body built after a load shares none of
// them with the loaded bodies, where the live run's do; and a call's inputs, loaded from a record of their own, share nothing with the
// world they came from. Neither moves a value, and the record's sha256 shows both.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    internal sealed class RecordValues
    {
        private static readonly Regex Reference = new Regex("\\{\"r\":(\\d+)\\}", RegexOptions.CultureInvariant);

        private readonly List<string> rows;
        private readonly string[] hashes;

        internal RecordValues(string text)
        {
            rows = RowTexts(text);
            hashes = new string[rows.Count];
        }

        internal static string ValueHash(string text) => new RecordValues(text).Hash(0);

        /// <summary>Row <paramref name="row"/>'s hash by value, the rows below it unfolded.</summary>
        internal string Hash(int row)
        {
            if (hashes[row] == null)
                hashes[row] = ReviveGoldenTests.Sha256(Reference.Replace(rows[row], m => "{\"h\":\"" + Hash(int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)) + "\"}"));
            return hashes[row];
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
