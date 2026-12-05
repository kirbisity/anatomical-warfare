// src/outfits.js's tables (slice C6a): the generated part is OutfitsTables.g.cs (unity/Tools~/gen-outfits.mjs); this is the one derived table
// the module computes by code at import.
using System.Collections.Generic;

namespace Hacs.Sim
{
    public sealed partial class OutfitsTables
    {
        /// <summary>
        /// outfits.js:3594 PICKABLE_OUTFIT_KEYS: `OUTFIT_KEYS.filter((key) => !OUTFITS[key].levelOnly &amp;&amp; !OUTFITS[key].bolted)` (the builders' outfits:
        /// not Level Mode's own, nor a robot dog's chassis).
        /// </summary>
        private static string[] PickableKeys(TableMap<OutfitSpec> outfits, string[] keys)
        {
            var pickable = new List<string>(keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                OutfitSpec spec = outfits[keys[i]];
                if (spec.LevelOnly != true && spec.Bolted != true) pickable.Add(keys[i]);
            }
            return pickable.ToArray();
        }
    }
}
