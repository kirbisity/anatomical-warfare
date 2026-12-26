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

        private readonly OrderedMap<string, double[]> _rows = new OrderedMap<string, double[]>(StringComparer.Ordinal);

        private HelmetHeights(DataNode root)
        {
            foreach (KeyValuePair<string, DataNode> row in root["rows"].Members) // js-for-of
            {
                // (the bowl, the crest; then its room as two eggs, five numbers each, where measured: Sim/Core/Body/HeadPiece.cs)
                bool egg = row.Value.Has("egg"), bulge = egg && row.Value.Has("bulge");
                double[] made = new double[egg ? bulge ? 12 : 7 : 2];
                made[0] = row.Value["bowl"].Number(); made[1] = row.Value["crest"].Number();
                for (int i = 0; egg && i < 5; i++) made[2 + i] = row.Value["egg"][i].Number();
                for (int i = 0; bulge && i < 5; i++) made[7 + i] = row.Value["bulge"][i].Number();
                _rows[row.Key] = made;
            }
        }

        /// <summary>Every row, by its outfit ("kind/design"), as <see cref="Of"/> gives it.</summary>
        public IEnumerable<KeyValuePair<string, double[]>> Rows => _rows;

        public static HelmetHeights Load() => new HelmetHeights(DataFolder.Content().Parse(File));

        /// <summary>The helmet's bowl and the highest thing on it over his crown, then its room (each egg: before, behind, beside, over and under the head's middle), in shares of his height; null: nothing measured for what he wears.</summary>
        public double[] Of(BodyInputs inputs)
        {
            BodyOutfit outfit = inputs?.Outfit;
            if (outfit?.Kind == null) return null;
            return _rows.TryGetValue(outfit.Kind + "/" + (int)(outfit.Design ?? 0), out double[] own) || _rows.TryGetValue(outfit.Kind + "/*", out own) ? own : null;
        }
    }
}
