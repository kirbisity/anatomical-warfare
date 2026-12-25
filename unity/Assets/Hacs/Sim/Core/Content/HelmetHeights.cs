// How high what a man wears on his head stands over his crown (the content pack's tables/helmetheights.json, measured on the armour kits he is drawn in: Tools~/armour/helmet_heights.py).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class HelmetHeights
    {
        public const string File = "tables/helmetheights.json";

        private readonly Dictionary<string, double[]> _rows = new Dictionary<string, double[]>(StringComparer.Ordinal);

        private HelmetHeights(DataNode root)
        {
            foreach (KeyValuePair<string, DataNode> row in root["rows"].Members) _rows[row.Key] = new[] { row.Value["bowl"].Number(), row.Value["crest"].Number() };
        }

        public static HelmetHeights Load() => new HelmetHeights(DataFolder.Content().Parse(File));

        /// <summary>The helmet's bowl and the highest thing on it over his crown, in shares of his height; null: nothing measured for what he wears.</summary>
        public double[] Of(BodyInputs inputs)
        {
            BodyOutfit outfit = inputs?.Outfit;
            if (outfit?.Kind == null) return null;
            return _rows.TryGetValue(outfit.Kind + "/" + (int)(outfit.Design ?? 0), out double[] own) || _rows.TryGetValue(outfit.Kind + "/*", out own) ? own : null;
        }
    }
}
