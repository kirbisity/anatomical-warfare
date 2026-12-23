using System.Collections.Generic;
using Hacs.Viewer.Env.Plants;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (the meadow's variants: Agincourt) An autumn wood of northern France in late October, as the landscape's kinds (pure): oaks turning from green to a yellow olive,
    /// beech copper, hornbeam and field maple gold and already thinning, an ash here and there bare to its twigs; hazel and bramble under them, rust and dull green.
    /// Each is the source's broadleaf in other leaves (PlantTables.Kinds[0]: its heights and crown), so the woods keep the shapes they were judged with.
    /// FIRST VALUES, written without Unity and not yet judged in a still.
    /// </summary>
    public static class PlaceAutumn
    {
        private static TreeKind Of(string name, int leaf, int leaf2, int bark, double wide = 1, double tall = 1)
        {
            TreeKind b = PlantTables.Kinds[0];
            return new TreeKind
            {
                Name = name, HeightLo = b.HeightLo, HeightHi = b.HeightHi, CrownWide = b.CrownWide * wide, CrownTall = b.CrownTall * tall, CrownAt = b.CrownAt, Fork = b.Fork, Card = b.Card, Trunk = b.Trunk,
                Boughs = b.Boughs, Tuft = b.Tuft, Limbs = b.Limbs, Cards = b.Cards, Bark = bark, Picture = b.Picture, Leaf = new[] { leaf, leaf2, leaf }, Vary = b.Vary,
            };
        }

        /// <summary>The wood's kinds: a turning oak, a copper beech, a gold hornbeam, a bare ash. A tree's two leaf colours are the ends each plant picks between.</summary>
        public static readonly TreeKind[] Wood =
        {
            Of("autumn oak", 0x4c5c2a, 0x8a7c30, 0x4b3d2c, 1.05, 1),
            Of("autumn beech", 0x8a4e24, 0xb27a2c, 0x5a5348, 0.95, 1.08),
            Of("autumn hornbeam", 0x9c8230, 0xc4a23c, 0x4e463a, 0.9, 0.95),
            Of("autumn ash", 0x705638, 0x8a6a3c, 0x5c574c, 0.85, 1.1),
        };

        /// <summary>The kinds' shares, a slot each (an index into <see cref="Wood"/>): three oaks, two beeches and two hornbeams to a bare ash.</summary>
        public static readonly int[] Shares = { 0, 1, 2, 0, 3, 1, 0, 2 };

        /// <summary>The underwood: hazel and bramble, dull green to rust.</summary>
        public static readonly TreeKind Underwood = Shrub();

        private static TreeKind Shrub()
        {
            TreeKind b = PlantTables.Kinds[2];
            return new TreeKind
            {
                Name = "autumn underwood", HeightLo = b.HeightLo, HeightHi = b.HeightHi, CrownWide = b.CrownWide, CrownTall = b.CrownTall, CrownAt = b.CrownAt, Fork = b.Fork, Card = b.Card, Trunk = b.Trunk,
                Boughs = b.Boughs, Tuft = b.Tuft, Limbs = b.Limbs, Cards = b.Cards, Bark = b.Bark, Picture = b.Picture, Leaf = new[] { 0x56592a, 0x8a6a2c, 0x56592a }, Vary = b.Vary,
            };
        }

        /// <summary>The far woods' canopy on the far land (sRGB hex): olive and brown, where a summer wood's is green.</summary>
        public const int Canopy = 0x5a5230;

        /// <summary>
        /// The leaves left on a kind (a share of a full crown's) and the bare twigs a mass that show for the fallen ones, by the kind's name (PlaceRoundTree.Build; a
        /// bush's and a sapling's are their kind's). A kind not named keeps every leaf and shows no twig.
        /// </summary>
        public static readonly Dictionary<string, (float Leaves, int Twigs)> Thinned = new Dictionary<string, (float Leaves, int Twigs)>
        {
            ["autumn oak"] = (0.9f, 0), ["autumn beech"] = (0.8f, 1), ["autumn hornbeam"] = (0.65f, 2), ["autumn ash"] = (0.12f, 9), ["autumn underwood"] = (0.75f, 1),
        };
    }
}
