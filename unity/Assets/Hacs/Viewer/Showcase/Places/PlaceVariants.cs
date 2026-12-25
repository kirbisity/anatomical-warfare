using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (desert 4) What a level stands on the place it shares (pure): several battles are fought on one scene (PlaceLevels: Mobei 119 BC, Ain Jalut 1260 and Tumu
    /// 1449 all on "mobei"), and each has its own set dressing over the scene's base: a Ming post fort is right at Tumu only. A place's dressing is a list of named
    /// pieces (PlaceDressing stands each by its name, in the list's order); a level's variant names its own list, and says whether it keeps the place's own land
    /// (PlaceDress.Land). A level with no variant, a custom battle and the editor's authoring get the place's base. Add a shared place's base and its levels here.
    /// </summary>
    public static class PlaceVariants
    {
        public sealed class Variant
        {
            /// <summary>The dressing's pieces, in the order they are stood.</summary>
            public string[] Pieces = new string[0];
            /// <summary>Whether the place's own land (PlaceDress.Land: its scarps, gullies and ranges) lies under this level.</summary>
            public bool Land = true;
            /// <summary>Whether the land's far high ground (a mountain range behind the place) stands at this level; the place's land reads it where it has one.</summary>
            public bool Far = true;
            /// <summary>(desert 5) The level's own land by its name in <see cref="PlaceDress.Lands"/>, in place of the place's (null: the place's, or none where
            /// <see cref="Land"/> is off): Hattin's Horns over the Carrhae scene's plain.</summary>
            public string LandName;
            /// <summary>(desert 5) The level's own ground over the place's dressing: its colours, scans, tiles, cover, tracks (any of PlaceDress's fields), set on a
            /// copy that <see cref="PlaceDress.For"/> hands out while the level is stood; the place's own entry is untouched.</summary>
            public Action<PlaceDress> Dress;
            /// <summary>(desert 5) The level's own touches to the landscape's recipe (PlaceLandscape.RecipeFor: its water, woods, rocks, hamlets).</summary>
            public Action<PlaceLandscape.Recipe> Recipe;
        }

        /// <summary>The level now stood (PlaceStage.Stand sets it from the look's: PlaceLookApplier.Level); null: none, the base.</summary>
        public static string Level;

        /// <summary>The places with named pieces: their base.</summary>
        public static readonly Dictionary<string, Variant> Bases = new Dictionary<string, Variant>
        {
            // (the steppe: felt gers in camps, a ring of wagons beyond the far side, dead trunks)
            ["mobei"] = new Variant { Pieces = new[] { "gers", "wagon ring", "trunks", "scarp face" } },
            // (the canal town: its houses, its square's life and its water, the same at every level fought there)
            // (round 4: and the market in its square: stalls pushed to the walls, drying racks, a handcart; drawn in the town's own mesh, CanalTown.Square)
            ["canaltown"] = new Variant { Pieces = new[] { "town", "market" } },
            // (desert 5: Carrhae, 53 BC: open plain, the Romans' baggage behind their square; no village, no beehive houses, no tree)
            ["carrhae"] = new Variant { Pieces = new[] { "baggage" } },
        };

        /// <summary>The levels that differ from their place's base, by "place:level".</summary>
        public static readonly Dictionary<string, Variant> Levels = new Dictionary<string, Variant>
        {
            // (Mobei, 119 BC: the base's pieces (Wei Qing's ring of wu-gang wagons, the camps) and the land, without the high range: open Gobi to the horizon)
            ["mobei:mobei"] = new Variant { Pieces = new[] { "gers", "wagon ring", "trunks", "scarp face" }, Far = false },
            // (Tumu, 1449: the Ming camp inside the wagon ring (tents, standards, the dry well and its jars) and the frontier's post fort and beacon towers)
            ["mobei:tumu"] = new Variant { Pieces = new[] { "gers", "wagon ring", "trunks", "ming camp", "post fort", "scarp face" } },
            // (Ain Jalut, 1260, Galilee: the Mongols' gers only; no wagon ring, no loess scarp)
            // (Qi Jiguang, Taizhou 1561: the army drawn up behind the earth walls it had time to raise: no market beside it. The wokou raid of 1554 surprises the base's)
            ["canaltown:qiJiguang"] = new Variant { Pieces = new[] { "town" } },
            ["mobei:ainJalut"] = new Variant { Pieces = new[] { "gers", "trunks" }, Land = false },
        };

        /// <summary>The variant of <paramref name="place"/> at <paramref name="level"/> (null: the base), or null where the place has no named pieces.</summary>
        public static Variant Of(string place, string level)
        {
            if (place == null) return null;
            if (level != null && Levels.TryGetValue(place + ":" + level, out Variant own)) return own;
            return Bases.TryGetValue(place, out Variant b) ? b : null;
        }

        /// <summary>Whether <paramref name="place"/> at <paramref name="level"/> stands the piece.</summary>
        public static bool Has(string place, string level, string piece)
        {
            Variant v = Of(place, level);
            return v != null && Array.IndexOf(v.Pieces, piece) >= 0;
        }

        /// <summary>The level's own variant of <paramref name="place"/> (not its base), or null.</summary>
        public static Variant Own(string place, string level) =>
            place != null && level != null && Levels.TryGetValue(place + ":" + level, out Variant own) ? own : null;

        /// <summary>Whether the place's own land lies under <paramref name="level"/> (true where the place has no variants).</summary>
        public static bool KeepsLand(string place, string level) => Of(place, level)?.Land ?? true;

        /// <summary>Whether the land's far range stands at <paramref name="level"/> (true where the place has no variants).</summary>
        public static bool KeepsFar(string place, string level) => Of(place, level)?.Far ?? true;
    }
}
