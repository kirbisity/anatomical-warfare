using System;
using System.Collections.Generic;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The landscape round a battlefield (owner, 2026-12-21: "more terrain variation, hills, slopes, rivers, trees, rocks, buildings, anything that makes the field not a
    /// fenced flat ground"): one shared layer every staged place takes, by its family and its own seed. Pure (no Unity): Unity's frame about the floor's middle
    /// (x east, z north; the source's z turned over), metres.
    /// <list type="bullet">
    /// <item><b>Relief</b> (<see cref="Plan.Extra"/>): hills, ridges and a rise away from the field, added to the ground beyond the locked floor. It is exactly 0 over the floor
    /// and the margin the sim reads and over a quiet band beyond them, then rises smoothly: the floor lock's stamp (PlaceFloorLock) still wins there.</item>
    /// <item><b>Water</b> (<see cref="PlaceWater"/>): a river or stream in its valley, ponds and paddies, carved into the heights outside the kept rectangle; the water is a natural edge.</item>
    /// <item><b>Trees and rocks</b> (<see cref="PlaceScatter"/>): woods, lone trees and rock clusters, by family, slope and clumping, off the floor, the water and the pads.</item>
    /// <item><b>Buildings</b> (<see cref="Site"/>): the web's own per place (Canton's hill forts and its grey village row), else a hamlet or two by family, each on a
    /// flattened pad (<see cref="Pad"/>).</item>
    /// </list>
    /// Each piece is behind a per-place switch (<see cref="On"/>), off until the Unity session has judged it for that place. Decoration only: the sim never reads any of it.
    /// </summary>
    public static class PlaceLandscape
    {
        [Flags]
        public enum Piece { None = 0, Relief = 1, Water = 2, Trees = 4, Rocks = 8, Buildings = 16, All = Relief | Water | Trees | Rocks | Buildings }

        // ---- the switches

        private static readonly Dictionary<string, Piece> Switches = new Dictionary<string, Piece>();

        /// <summary>Pieces on for every place (the Unity session's quick look); a place's own switch adds to it.</summary>
        public static Piece Everywhere = Piece.None;

        /// <summary>Whether <paramref name="piece"/> is on for <paramref name="key"/>.</summary>
        public static bool On(string key, Piece piece) =>
            ((Everywhere | (key != null && Switches.TryGetValue(key, out Piece p) ? p : Piece.None)) & piece) != 0;

        /// <summary>What is on for <paramref name="key"/>.</summary>
        public static Piece For(string key) => Everywhere | (key != null && Switches.TryGetValue(key, out Piece p) ? p : Piece.None);

        /// <summary>Turn <paramref name="pieces"/> on or off for <paramref name="key"/> ("*" for every place).</summary>
        public static void Turn(string key, Piece pieces, bool on = true)
        {
            if (key == "*") { Everywhere = on ? Everywhere | pieces : Everywhere & ~pieces; return; }
            Switches.TryGetValue(key, out Piece had);
            Switches[key] = on ? had | pieces : had & ~pieces;
        }

        /// <summary>Whether the place's old sea (PlaceDress.SeaSide) gives way to the landscape's water: Canton's flat paddy sheet behind the camera, where the web's own paddies
        /// (PlannedSites) are laid as terraces with the water piece on.</summary>
        public static bool SeaGivesWay(string key) => key == "pearlRiver" && On(key, Piece.Water);

        /// <summary>Every switch off.</summary>
        public static void Reset() { Switches.Clear(); Everywhere = Piece.None; }

        /// <summary>
        /// Switches from a spec: "meadow:relief+water,pearlRiver:all,*:trees" (a key, or * for all, then the pieces joined by '+'; a key alone is all). Unknown pieces are
        /// ignored. The command line's -hacsLandscape takes the same.
        /// </summary>
        public static void Parse(string spec)
        {
            if (string.IsNullOrEmpty(spec)) return;
            foreach (string entry in spec.Split(','))
            {
                string[] kv = entry.Trim().Split(':');
                if (kv[0].Length == 0) continue;
                Piece pieces = kv.Length < 2 ? Piece.All : Piece.None;
                if (kv.Length > 1)
                    foreach (string name in kv[1].Split('+'))
                        if (Enum.TryParse(name.Trim(), true, out Piece p)) pieces |= p;
                Turn(kv[0], pieces);
            }
        }

        // ---- the family's recipe

        /// <summary>A family's landscape: its relief, its water, its cover and its buildings' style.</summary>
        public sealed class Recipe
        {
            /// <summary>Hills (m, about the peak) and their wavelength (m), the share ridged; how far beyond the locked floor the land stays as it is (m), then over how many metres it rises to full.</summary>
            public double Hills, HillLength, Ridge, Quiet, Rise;
            /// <summary>(next18) The page's own land (config.js PLACE_ENV terrain: its fall and its far rolls and ridges) where the place has one and <see cref="WebRelief"/> is on:
            /// the relief is the page's broad rolling hills, not the family's five octaves of noise down to 10 m (crumpled ground from every high view).</summary>
            public Hacs.Viewer.Land.LandPlace Web;
            /// <summary>The hills grow this many times over by <see cref="GrowTo"/> m out (the far hills higher than the near ones).</summary>
            public double Grow, GrowTo;
            /// <summary>A general rise of the land away from the field (m by <see cref="BowlTo"/> m out): a camera behind the general sees land climbing to a skyline, not a plain.</summary>
            public double Bowl, BowlTo;
            /// <summary>The river: none, flowing, frozen or a dry wash; its half width and depth (m), how far past the kept rectangle its near bank lies (m, the least), and its valley's half width (m: the hills fade into a floor there).</summary>
            public PlaceWater.Kind River;
            public double RiverHalf, RiverDepth, RiverFrom, Valley;
            /// <summary>Ponds to place (0 or more).</summary>
            public int Ponds;
            /// <summary>The woods: their share of the land (0..1), their clump size (m), trees per hectare inside them and lone trees per hectare outside; rocks per hectare on the steep.</summary>
            public double Woods, WoodScale, WoodDensity, LoneDensity, RockDensity;
            /// <summary>The trees' kinds' weights: pine, fir, broadleaf, young, shrub, dead.</summary>
            public double[] Kinds = { 1, 1, 0, 0.4, 0.6, 0.05 };
            /// <summary>(final) The far woods: the kind that stands for a far grove (PlaceScatter.Kind: 2 a broadleaf), and the steepest ground one stands on.</summary>
            public int FarKind = 2;
            public double FarSlope = 0.9;
            /// <summary>The hamlets' house style (PlaceDressing.House), null: none; how many hamlets, houses each.</summary>
            public string Style;
            public int Hamlets, Houses;
            /// <summary>(next17) The source kind (PlantTables.KindNames) whose colours a broadleaf and a shrub take, and the broadleaf's heights (m, least and most; null: PlaceScatter's):
            /// the place's own planting's where the web has one (<see cref="FromWeb"/>).</summary>
            public int BroadSource = 0, ShrubSource = 2;
            public double[] BroadHeights;
            /// <summary>(the meadow's variants) A wood of several broad-leaved kinds (an autumn wood's: PlaceAutumn), each tree one of them by its place, in the shares
            /// <see cref="BroadShares"/> gives (an index into the mix a slot); and the underwood's own kind. Null: the one <see cref="BroadSource"/> and <see cref="ShrubSource"/>.</summary>
            public TreeKind[] BroadMix;
            public int[] BroadShares;
            public TreeKind Shrub;
            /// <summary>(the meadow's variants) The far woods' canopy painted on the far land (sRGB hex; 0: PlaceGround's green).</summary>
            public int Canopy;
        }

        /// <summary>The recipe of a family (PlaceFamilies' ids), with the place's own touches (its style).</summary>
        public static Recipe RecipeFor(string key, string family)
        {
            Recipe r;
            switch (family)
            {
                case PlaceFamilies.Mist:
                    r = new Recipe { Hills = 24, HillLength = 150, Ridge = 0.6, Quiet = 10, Rise = 90, Grow = 2.5, GrowTo = 700, Bowl = 30, BowlTo = 600,
                        River = PlaceWater.Kind.Flowing, RiverHalf = 5, RiverDepth = 1.4, RiverFrom = 70, Valley = 60, Ponds = 0,
                        Woods = 0.65, WoodScale = 220, WoodDensity = 180, LoneDensity = 6, RockDensity = 22, Kinds = new double[] { 1, 1.2, 0, 0.6, 0.6, 0.08 }, Style = "edo", Hamlets = 1, Houses = 4 };
                    break;
                case PlaceFamilies.Dust:
                    r = new Recipe { Hills = 9, HillLength = 230, Ridge = 0.5, Quiet = 12, Rise = 110, Grow = 3, GrowTo = 900, Bowl = 6, BowlTo = 700,
                        River = PlaceWater.Kind.Dry, RiverHalf = 4, RiverDepth = 1.2, RiverFrom = 90, Valley = 70, Ponds = 0,
                        Woods = 0.05, WoodScale = 300, WoodDensity = 40, LoneDensity = 0.6, RockDensity = 30, Kinds = new double[] { 0, 0, 0.3, 0, 1.5, 0.3 }, Style = "mud", Hamlets = 1, Houses = 5 };
                    break;
                case PlaceFamilies.Snow:
                    r = new Recipe { Hills = 14, HillLength = 190, Ridge = 0.35, Quiet = 10, Rise = 90, Grow = 2.5, GrowTo = 800, Bowl = 14, BowlTo = 600,
                        River = PlaceWater.Kind.Frozen, RiverHalf = 4, RiverDepth = 0.9, RiverFrom = 80, Valley = 60, Ponds = 0,
                        Woods = 0.4, WoodScale = 240, WoodDensity = 140, LoneDensity = 3, RockDensity = 14, Kinds = new double[] { 1.4, 1, 0, 0.3, 0.05, 0.6 }, Style = "hanok", Hamlets = 1, Houses = 4 };
                    // (next17: the web's snow towns plant pines and bare trees, half and half (places/pyongyang.js: 'pine' : 'bare'): the bare as the dead, few saplings and no shrubs)
                    break;
                case PlaceFamilies.Town:
                    r = new Recipe { Hills = 6, HillLength = 220, Ridge = 0.2, Quiet = 40, Rise = 120, Grow = 3, GrowTo = 900, Bowl = 10, BowlTo = 800,
                        River = PlaceWater.Kind.None, Woods = 0.25, WoodScale = 260, WoodDensity = 90, LoneDensity = 2, RockDensity = 4, Kinds = new double[] { 0.6, 0.6, 0, 0.5, 0.8, 0.05 } };
                    break;
                case PlaceFamilies.Coast:
                    r = new Recipe { Hills = 10, HillLength = 200, Ridge = 0.35, Quiet = 14, Rise = 100, Grow = 2.5, GrowTo = 800, Bowl = 12, BowlTo = 600,
                        River = PlaceWater.Kind.None, Woods = 0.2, WoodScale = 240, WoodDensity = 70, LoneDensity = 1.5, RockDensity = 18, Kinds = new double[] { 1, 0.4, 0, 0.4, 1.2, 0.1 } };
                    break;
                case PlaceFamilies.Night:
                    r = new Recipe { Hills = 4, HillLength = 220, Ridge = 0.2, Quiet = 40, Rise = 120, Grow = 2, GrowTo = 900, Bowl = 6, BowlTo = 800, River = PlaceWater.Kind.None,
                        Woods = 0.1, WoodScale = 260, WoodDensity = 60, LoneDensity = 0.5, RockDensity = 4 };
                    break;
                default:
                    r = new Recipe { Hills = 12, HillLength = 170, Ridge = 0.3, Quiet = 8, Rise = 80, Grow = 2.5, GrowTo = 700, Bowl = 12, BowlTo = 600,
                        River = PlaceWater.Kind.Flowing, RiverHalf = 4, RiverDepth = 1.2, RiverFrom = 60, Valley = 55, Ponds = 1,
                        Woods = 0.4, WoodScale = 200, WoodDensity = 150, LoneDensity = 4, RockDensity = 10, Kinds = new double[] { 0.35, 0.25, 1.3, 0.4, 0.6, 0.05 }, Style = "tudor", Hamlets = 2, Houses = 5 };
                    break;
            }
            // (the place's own style where it has one: the period's houses)
            switch (key)
            {
                case "cerignola": r.Style = "masseria"; r.Kinds = new double[] { 0.2, 0, 1, 0.3, 1, 0.05 }; break;
                // (desert 5: Carrhae's battlefield is open plain: Plutarch has no tree, water or hillock in sight, and Harran's beehive houses are of the last two
                // centuries. No hamlet, no trees; the Balissus a poor stream, here the family's dry wash)
                case "carrhae": r.Style = null; r.Hamlets = 0; r.Woods = 0; r.LoneDensity = 0; break;
                // (live4: a down's oaks and their young, no pines or firs: thinned far, the conifers stood as bare pale skeletons among the oaks, and the owner's reference has none)
                case "meadow": r.Ponds = 0; r.Kinds = new double[] { 0, 0, 1.6, 0.4, 0.6, 0.05 }; break;   // (live3: the brow's pond on the slope read as a dark hole from the wide views; a village green on a down has none)
                case "mobei": r.Style = null; r.Hamlets = 0; r.Woods = 0.03; r.WoodDensity = 30; r.LoneDensity = 0.15; r.RockDensity = 16; r.River = PlaceWater.Kind.Dry; r.RiverDepth = 0.6; r.RiverHalf = 6; r.Ponds = 0;   // (final: the wash a shallow swale; 1.2 m deep it was a black trench under the low sun)
                    r.Kinds = new double[] { 0, 0, 0.3, 0, 1.6, 0.2 }; break;   // (the Gobi's steppe: shrubs and a rare elm, stones and a dry wash, no wood)                     // (the steppe's people live in gers: PlaceDressing.Gers stands them)
                case "sarhu": r.Style = "hanok"; break;
                // (the meadow's variants: Agincourt, late October in Artois: oak, beech and hornbeam woods turning, an ash or two bare, hazel and bramble under them,
                // no conifers (their thinned saplings stood as pale skeletons in the middle distance, as on the meadow); no river or pond lay on the field; Azincourt
                // and its castle stand beyond it (PlannedSites), one hamlet more by the family's rule)
                case "agincourt": r.River = PlaceWater.Kind.None; r.Ponds = 0; r.Hamlets = 1; r.Kinds = new double[] { 0, 0, 1.5, 0.5, 1.1, 0.1 };
                    r.BroadMix = PlaceAutumn.Wood; r.BroadShares = PlaceAutumn.Shares; r.Shrub = PlaceAutumn.Underwood; r.Canopy = PlaceAutumn.Canopy; break;
                case "pyongyang": case "pyongyangtown": r.Hamlets = 0;
                    // (final: the lower slopes dark with pine under their snow, as the web's and the references'; the far groves pines too, kept off the crags, where a
                    // grove's great crowns stood as giant trees on the ridges)
                    r.Woods = 0.55; r.WoodDensity = 190; r.Kinds = new double[] { 2, 1.4, 0, 0.2, 0.05, 0.4 }; r.FarKind = 0; r.FarSlope = 0.32; break;   // (12-22: the town itself stands, and its far streets: KoreaTown)
                case "canaltown": r.Hamlets = 0; r.River = PlaceWater.Kind.None; r.Ponds = 0; r.Kinds = new double[] { 0, 0, 1.4, 0.8, 0.8, 0.02 }; r.Woods = 0.12; r.Hills = 2; break;   // (12-22: its own rows run out both ways along its own canal: CanalTown)
                case "sengoku": case "lastgate": case "edoMansion": r.Style = "edo"; break;
                case "pearlRiver": r.Style = "lingnan"; r.Hamlets = 0; r.River = PlaceWater.Kind.None; r.Ponds = 0; r.Kinds = new double[] { 0.6, 0, 1.2, 0.5, 1, 0.02 }; break;  // (the web's own: PlannedSites)
                case "dunnottar": r.Style = null; r.Hamlets = 0; r.River = PlaceWater.Kind.None; break;   // (a sea stack's headland: the sea is its water)
                // (12-22: the coasts: their sea is their water and their own buildings stand; low dry scrub, a few trees)
                case "hospitallerFort": r.Style = null; r.Hamlets = 0; r.Woods = 0.04; r.LoneDensity = 1; r.Kinds = new double[] { 0, 0, 0.35, 0, 2.2, 0.03 }; break;
                case "coastFort": case "coastVillage": r.Hamlets = 0; break;
                case "colosseum": case "ring": case "stadium": case "subway": case "port": r.Style = null; r.Hamlets = 0; r.River = PlaceWater.Kind.None; r.Ponds = 0; break;
            }
            // (a place that has the sea or a canal already (PlaceDress.SeaSide) takes no river of its own: its water is that)
            if (PlaceDress.For(key).SeaSide != 0) { r.River = PlaceWater.Kind.None; r.Ponds = 0; }
            FromWeb(key, family, r);
            // (desert 5: the level's own touches last, over the place's)
            PlaceVariants.Own(key, PlaceVariants.Level)?.Recipe?.Invoke(r);
            return r;
        }

        /// <summary>The source's kinds that stand as trees taller than a man (PlantTables.KindNames), and of those the broad-leaved.</summary>
        private static readonly string[] TallKinds = { "broadleaf", "pine", "olive", "banyan", "camphor", "bamboo", "autumn" }, BroadKinds = { "broadleaf", "banyan", "camphor", "autumn" };
        // (the olive is not one the landscape's broadleaf takes: the island tree at an olive's 4 to 7 m in its grey-green leaf drew Cerignola's groves as bare grey
        // twigs; its olives stay the family's broadleaf, by eye nearer the page's dark round crowns)

        /// <summary>The band (m from the middle) the web's tree density is read over: past the near planting, out to where the far woods are the land's paint.</summary>
        public const double WebFrom = 120, WebTo = 800;

        /// <summary>
        /// The web's planting's trees a hectare of <paramref name="kinds"/> over <see cref="WebFrom"/> to <see cref="WebTo"/> m (config.js PLACE_ENV trees: each stand's count spread
        /// evenly over its ring), or NaN where the web plants no open-air place of that key.
        /// </summary>
        public static double WebDensity(string key, string[] kinds)
        {
            PlantPlace place = Array.Find(PlantTables.Places, p => p.Name == key);
            if (place == null) return double.NaN;
            double trees = 0;
            foreach (TreeStand stand in place.Trees)
            {
                if (Array.IndexOf(kinds, PlantTables.KindNames[stand.Kind]) < 0) continue;
                double lo = Math.Max(stand.From, WebFrom), hi = Math.Min(stand.To, WebTo);
                if (hi > lo) trees += stand.Count * (hi * hi - lo * lo) / (stand.To * stand.To - stand.From * stand.From);
            }
            return trees / (Math.PI * (WebTo * WebTo - WebFrom * WebFrom) / 10000);
        }

        /// <summary>
        /// (next17) A family's recipe moved to the place's own planting where the web has one (PlantTables, config.js PLACE_ENV): the owner's "a solid wall of trees" behind the
        /// plain, where the page has a few lone trees and clumps on open grassland. The woods' share is at most the family's times the place's woods cover over its root's
        /// (LandPlace.WoodsCover: the plain's 0.12 against the field's 0.4), the trees a hectare at most the family's times the place's tall trees over its root's over the same
        /// band (<see cref="WebDensity"/>: the plain's 0.2 against the field's 2.0); never more than the family's, which its root was judged with (the meadow and Canton's wood,
        /// denser on the page than the field's, stay as they are). A place the web plants no tree on (Carrhae, the Gobi) stands none taller than a shrub. The broadleaf takes the
        /// place's own broad-leaved kind (Canton's camphor: its colours and heights), the shrubs its own low cover (Carrhae's grey camelthorn).
        /// </summary>
        private static void FromWeb(string key, string family, Recipe r)
        {
            PlantPlace place = key == null ? null : Array.Find(PlantTables.Places, p => p.Name == key);
            if (place == null) return;
            string root = PlaceFamilies.RootOf(family);
            double mine = WebDensity(key, TallKinds), roots = root == null ? double.NaN : WebDensity(root, TallKinds);
            if (mine <= 0) { r.Kinds = (double[])r.Kinds.Clone(); r.Kinds[0] = r.Kinds[1] = r.Kinds[2] = r.Kinds[3] = 0; }
            else if (roots > 0)
            {
                double share = Math.Min(1, Math.Max(MinWebShare, mine / roots));
                r.WoodDensity *= share;
                r.LoneDensity *= share;
            }
            LandPlace land = LandPlaces.Find(key), rootLand = root == null ? null : LandPlaces.Find(root);
            if (WebRelief && land != null && land.Layers != null && land.Layers.Length > 0) r.Web = land;
            if (land != null && rootLand != null && rootLand.WoodsCover > 0) r.Woods = Math.Min(r.Woods, r.Woods * land.WoodsCover / rootLand.WoodsCover);
            // (the broadleaf: the web's broad-leaved kind most planted over the band)
            int broad = -1; double most = 0;
            foreach (string kind in BroadKinds)
            {
                double d = WebDensity(key, new[] { kind });
                if (d > most) { most = d; broad = Array.IndexOf(PlantTables.KindNames, kind); }
            }
            // (the source's own broadleaf keeps the family's heights its woods were judged with; another kind brings its own)
            if (broad > 0)
            {
                r.BroadSource = broad;
                TreeKind k = PlantTables.Kinds[broad];
                r.BroadHeights = new[] { k.HeightLo, k.HeightHi };
                // (final: the meadow's oaks from saplings to old trees: of one family's height they stood along the brow as a row of equal crowns)
                if (key == "meadow") r.BroadHeights = new[] { k.HeightLo * 0.5, k.HeightHi * 1.2 };
            }
            // (the shrubs: the web's own shrub where it plants one, else its camelthorn)
            bool Has(string kind) => Array.Exists(place.Trees, t => PlantTables.KindNames[t.Kind] == kind);
            r.ShrubSource = Array.IndexOf(PlantTables.KindNames, Has("shrub") || !Has("thorn") ? "shrub" : "thorn");
        }

        /// <summary>The least share of its family's trees a place with trees of its own on the page keeps (the plain's 0.1).</summary>
        public const double MinWebShare = 0.1;

        // ---- the plan

        /// <summary>A flattened pad (a house's or a fort's): a rectangle about (X, Z), half sizes, turned <see cref="Yaw"/> degrees; levelled to <see cref="Level"/> m, the land blending back over <see cref="Skirt"/> m.</summary>
        public sealed class Pad
        {
            public double X, Z, HalfW, HalfD, Yaw, Skirt = 6, Level;
        }

        /// <summary>A hill raised for a fort: <see cref="Rise"/> m over the land, flat-topped out to <see cref="Radius"/> m, down to the land by <see cref="Radius"/> * <see cref="Foot"/>.</summary>
        public sealed class Mound
        {
            public double X, Z, Radius, Rise, Foot = 2.6;
        }

        /// <summary>A building to stand: a house in a style, or a hill fort (Style "fort"); its middle, width along its front and depth (m), storeys, and yaw (degrees, its front facing local +z turned so).</summary>
        public sealed class Site
        {
            public string Style;
            public double X, Z, Width, Depth, Yaw, Radius;
            public int Storeys = 1;
        }

        /// <summary>The whole landscape of one place round one floor.</summary>
        public sealed class Plan
        {
            public string Key, Family;
            public double HalfX, HalfZ;
            public Recipe Recipe;
            public Piece Pieces;
            public int Seed;
            public readonly List<PlaceWater.River> Rivers = new List<PlaceWater.River>();
            public readonly List<PlaceWater.Pond> Ponds = new List<PlaceWater.Pond>();
            public readonly List<PlaceWater.Paddy> Paddies = new List<PlaceWater.Paddy>();
            public readonly List<Mound> Mounds = new List<Mound>();
            public readonly List<Pad> Pads = new List<Pad>();
            public readonly List<Site> Sites = new List<Site>();
            /// <summary>The ground as given (the sim's lie and the source's land, or level) and the shaped one (with <see cref="Extra"/>).</summary>
            public Func<double, double, double> Ground, Shaped;
            /// <summary>The area the floor lock holds (the floor and the margin the sim reads).</summary>
            public PlaceFloorLock.Area Locked;
            /// <summary>(next19) Whether <see cref="Ground"/> is the source's own land already (PlaceStage's LandView height field: its fall, rolls and far ridges): then the
            /// page's land (<see cref="WebLand"/>) is not added again. Added twice it stood every horizon at twice the page's height (the plain's 400 m far ridges as an 800 m
            /// pale wall, 9 degrees up where the page's are 4.4).</summary>
            public bool GroundHasWeb;
            /// <summary>(round 2) The place's swells (PlaceDress.Swell, SwellLength): rolls a few metres high over the land beyond the floor.</summary>
            public double Swell, SwellLength = 90;
            /// <summary>(desert 4) The place's own land (PlaceDress.Land), added to the hills under the same rise from the floor.</summary>
            public Func<double, double, double> Own;

            /// <summary>(12-22) Where the place's own ground and buildings stand and the landscape gives way (1: wholly, 0: not at all; Unity x, z): no hills, water, trees or rocks of its
            /// own there. Null: nowhere past the kept rectangle.</summary>
            public Func<double, double, double> Held;
            /// <summary>(12-22) The place's own trees, stood with the landscape's in the same models.</summary>
            public readonly List<PlaceScatter.Thing> Planted = new List<PlaceScatter.Thing>();

            /// <summary>Whether a piece is on in this plan.</summary>
            public bool Has(Piece p) => (Pieces & p) != 0;

            /// <summary>The distance (m) from (x, z) out to the locked area (0 inside).</summary>
            public double OutOfLock(double x, double z)
            {
                double dx = Math.Max(0, Math.Abs(x) - Locked.HalfX), dz = Math.Max(0, Math.Abs(z) - Locked.HalfZ);
                return Math.Sqrt(dx * dx + dz * dz);
            }

            /// <summary>
            /// What the landscape adds to the ground at (x, z): the family's hills (growing outward) and the rise away from the field, faded into each river's valley floor,
            /// plus the forts' mounds. Exactly 0 within <see cref="Recipe.Quiet"/> m of the locked area, and so over the floor and its margin.
            /// </summary>
            public double Extra(double x, double z)
            {
                double extra = 0;
                if (Has(Piece.Relief))
                {
                    double d = OutOfLock(x, z);
                    if (d > Recipe.Quiet)
                    {
                        double w = Smooth((d - Recipe.Quiet) / Math.Max(1, Recipe.Rise));
                        double grow = 1 + (Recipe.Grow - 1) * Smooth(d / Math.Max(1, Recipe.GrowTo));
                        // (next18: the family's hills in HillOctaves broad octaves, not five down to 10 m (crumpled ground from every high view), over the page's own land
                        // where the place has one (its fall off the brow, its far rolls and ridges), in place of the general rise)
                        var hills = new PlaceRelief.Recipe { Amplitude = Recipe.Hills, Wavelength = Recipe.HillLength, Ridge = Recipe.Ridge, Octaves = HillOctaves, Seed = Seed };
                        // (next19: over the source's own land the family's hills only at WebHills of their height: the page's land is the place's relief, its near rolls
                        // and far ridges; the family's 30 m domes over it stood a hill before the meadow's wide view where the page's opens on its valley)
                        double land = PlaceRelief.Relief(x, z, hills) * grow * (GroundHasWeb ? WebHills : 1);
                        land += Recipe.Web != null ? (GroundHasWeb ? 0 : WebLand(Recipe.Web, x, z, d - Recipe.Quiet)) : Recipe.Bowl * Smooth(d / Math.Max(1, Recipe.BowlTo));
                        // (the valleys: the hills fade to the river's floor, which stays a little above the river's own ground)
                        double valley = 1;
                        foreach (PlaceWater.River r in Rivers) valley = Math.Min(valley, Smooth((r.Across(x, z) - r.Half) / Math.Max(1, Recipe.Valley)));
                        // (round 2: the place's swells, a few metres over tens: the land beyond the floor rolls, its slopes lit and shaded by a low sun)
                        if (Swell > 0)
                            land += Swell * PlaceRelief.Relief(x, z, new PlaceRelief.Recipe { Amplitude = 1, Wavelength = SwellLength, Ridge = 0, Octaves = 4, Seed = Seed + 7 })
                                * Smooth((d - Recipe.Quiet) / 40.0);
                        extra = w * land * (0.15 + 0.85 * valley);
                        // (the place's own land whole: its scarps and gullies are not the river valley's to flatten)
                        if (Own != null) extra += w * Smooth((d - Recipe.Quiet) / 40.0) * Own(x, z);
                        if (Held != null) extra *= 1 - Held(x, z);
                    }
                }
                foreach (Mound m in Mounds)
                {
                    double r = Math.Sqrt((x - m.X) * (x - m.X) + (z - m.Z) * (z - m.Z));
                    double t = (r - m.Radius) / Math.Max(1, m.Radius * (m.Foot - 1));
                    if (t < 1) extra += m.Rise * (1 - Smooth(t));
                }
                return extra;
            }

            /// <summary>
            /// The water, the paddies and the pads laid into a grid's heights (m, [j * n + i], Unity's frame) outside the kept rectangle (PlaceDress.Keep), and for the far grid
            /// outside the near square and its edge (<paramref name="inside"/> m of the middle: the near Terrain's own there). Rivers and ponds only lower the land; paddies
            /// and pads level it (terraces); none touches the locked floor.
            /// </summary>
            public void Apply(double[] heights, PlaceRelief.Grid grid, double inside = 0)
            {
                Func<double, double, bool> skip = (x, z) => PlaceDress.Kept(x, z, HalfX, HalfZ) || (inside > 0 && Math.Abs(x) <= inside && Math.Abs(z) <= inside);
                if (Has(Piece.Water))
                {
                    foreach (PlaceWater.River r in Rivers) PlaceWater.Carve(heights, grid, r, skip);
                    foreach (PlaceWater.Pond p in Ponds) PlaceWater.Carve(heights, grid, p, skip);
                    foreach (PlaceWater.Paddy p in Paddies) PlaceWater.Carve(heights, grid, p, skip);
                }
                if (Has(Piece.Buildings)) foreach (Pad p in Pads) Level(heights, grid, p, skip);
            }

            /// <summary>Whether (x, z) is no ground of the landscape's: held by the place's own (<see cref="Held"/>), or under water (a river's channel, a pond, a paddy) with <paramref name="clear"/> m to spare.</summary>
            public bool Wet(double x, double z, double clear = 0)
            {
                if (Held != null && Held(x, z) > 0.5) return true;
                if (!Has(Piece.Water)) return false;
                foreach (PlaceWater.River r in Rivers) if (r.Across(x, z) < r.Half + clear) return true;
                foreach (PlaceWater.Pond p in Ponds) if (p.Inside(x, z, clear)) return true;
                foreach (PlaceWater.Paddy p in Paddies) if (Math.Abs(x - p.X) < p.HalfW + clear && Math.Abs(z - p.Z) < p.HalfD + clear) return true;
                return false;
            }

            /// <summary>Whether (x, z) is on a pad with <paramref name="clear"/> m to spare.</summary>
            public bool OnPad(double x, double z, double clear = 0)
            {
                if (!Has(Piece.Buildings)) return false;
                foreach (Pad p in Pads) if (Inside(p, x, z, clear)) return true;
                return false;
            }
        }

        private static bool Inside(Pad p, double x, double z, double clear)
        {
            // (the pad's own axes: along, Unity's right turned by the yaw (cos, -sin); its front, forward turned (sin, cos))
            double a = p.Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            double dx = x - p.X, dz = z - p.Z, u = dx * c - dz * s, v = dx * s + dz * c;
            return Math.Abs(u) <= p.HalfW + clear && Math.Abs(v) <= p.HalfD + clear;
        }

        private static void Level(double[] heights, PlaceRelief.Grid grid, Pad p, Func<double, double, bool> skip)
        {
            int n = grid.Samples;
            double reach = Math.Sqrt(p.HalfW * p.HalfW + p.HalfD * p.HalfD) + p.Skirt + grid.Step;
            int i0 = Math.Max(0, (int)Math.Floor((p.X - reach + grid.Half) / grid.Step)), i1 = Math.Min(n - 1, (int)Math.Ceiling((p.X + reach + grid.Half) / grid.Step));
            int j0 = Math.Max(0, (int)Math.Floor((p.Z - reach + grid.Half) / grid.Step)), j1 = Math.Min(n - 1, (int)Math.Ceiling((p.Z + reach + grid.Half) / grid.Step));
            double a = p.Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    double x = grid.X(i), z = grid.X(j);
                    if (skip(x, z)) continue;
                    double dx = x - p.X, dz = z - p.Z, u = Math.Abs(dx * c - dz * s) - p.HalfW, v = Math.Abs(dx * s + dz * c) - p.HalfD;
                    double out_ = Math.Sqrt(Math.Max(0, u) * Math.Max(0, u) + Math.Max(0, v) * Math.Max(0, v));
                    double t = 1 - Smooth(out_ / Math.Max(1e-6, p.Skirt));
                    if (t <= 0) continue;
                    int k = j * n + i;
                    heights[k] += (p.Level - heights[k]) * t;
                }
        }

        /// <summary>(next18) Whether a place with the page's own land takes the page's relief (<see cref="Recipe.Web"/>).</summary>
        public static bool WebRelief = true;

        /// <summary>(next19) The share of the family's hills kept over a ground that is the source's own land (<see cref="Plan.GroundHasWeb"/>).</summary>
        public static double WebHills = 0;

        /// <summary>(next18) The octaves of the family's hills (each twice as fine and half as high): 2, broad rolling hills; it was 5, down to some 10 m.</summary>
        public static int HillOctaves = 2;

        /// <summary>
        /// (next18) The page's land beyond the fought ground (terrain.js envHeightField): its fall over <paramref name="out_"/> m out (a brow's land falling away), then each
        /// roll and ridge (lie.js envLieRoll) grown in from its From to its Full, in the page's frame (Unity's z is the page's -z).
        /// </summary>
        public static double WebLand(Hacs.Viewer.Land.LandPlace land, double x, double z, double out_)
        {
            if (out_ <= 0) return 0;
            double y = 0;
            if (land.HasFall) y -= land.FallDrop * Smooth((out_ - land.FallFrom) / Math.Max(1, land.FallTo - land.FallFrom));
            for (int i = 0; i < land.Layers.Length; i++)
            {
                Hacs.Viewer.Land.LandLayer layer = land.Layers[i];
                double share = Smooth((out_ - layer.From) / Math.Max(1, layer.Full - layer.From));
                if (share > 0) y += share * Hacs.Viewer.Land.EnvLie.Roll(land, layer, i, x, -z);
            }
            return y;
        }

        /// <summary>A smoothstep of t clamped to 0..1.</summary>
        public static double Smooth(double t) { t = Math.Min(1, Math.Max(0, t)); return t * t * (3 - 2 * t); }

        /// <summary>A stable hash of a key (the same on every machine).</summary>
        public static int Hash(string s) { unchecked { int h = 17; foreach (char c in s ?? "") h = h * 31 + c; return h & 0x7fffffff; } }

        /// <summary>
        /// The plan of <paramref name="key"/> (its family <paramref name="family"/>) round a floor of half sizes on <paramref name="ground"/> (the land as the stage lays it,
        /// Unity's frame), with <paramref name="pieces"/> on (default: the place's switches). The margin is the sim's (EnvLie.Margin).
        /// </summary>
        public static Plan Make(string key, string family, double halfX, double halfZ, Func<double, double, double> ground, Piece? pieces = null, bool groundHasWeb = false)
        {
            Recipe r = RecipeFor(key, family);
            var plan = new Plan
            {
                Key = key, Family = family, HalfX = halfX, HalfZ = halfZ, Recipe = r, Pieces = pieces ?? For(key), Seed = 1000 + Hash(key) % 9000,
                Ground = ground ?? ((x, z) => 0), GroundHasWeb = groundHasWeb && ground != null, Locked = new PlaceFloorLock.Area(halfX, halfZ, EnvLie.Margin),
            };
            var random = new Random(plan.Seed);
            PlaceDress dress = PlaceDress.For(key);
            plan.Swell = dress.Swell; plan.SwellLength = dress.SwellLength; plan.Own = dress.Land;   // (a level on a shared place may not keep its land: PlaceVariants)
            // (the river first: the hills make its valley)
            if (plan.Has(Piece.Water) && r.River != PlaceWater.Kind.None)
            {
                // (behind the fight (+z) or off one end, never on the sea's side; its near bank RiverFrom to twice that past the kept rectangle)
                int pick = random.Next(3);
                int axis = pick == 0 ? 0 : 1, side = pick == 2 ? -1 : 1;
                if (axis == 0 && dress.SeaSide == 1) side = -1;
                double from = r.RiverFrom * (1 + random.NextDouble());
                double half = axis == 0 ? halfZ : halfX;
                if (!dress.NoRiver) plan.Rivers.Add(PlaceWater.River.Meander(r.River, axis, side * (half + PlaceDress.Keep + from + r.RiverHalf), r.RiverHalf, r.RiverDepth,
                    2600, half + PlaceDress.Keep + r.RiverHalf + 12, plan.Seed));
            }
            PlannedSites(plan, random);
            plan.Shaped = (x, z) => plan.Ground(x, z) + plan.Extra(x, z);
            foreach (PlaceWater.River river in plan.Rivers) { river.Settle(plan.Shaped); river.Trim(plan.Shaped, 4, 60); }
            // (the web's own ponds, placed by PlannedSites)
            foreach (PlaceWater.Pond pond in plan.Ponds) pond.Settle(plan.Shaped);
            if (plan.Has(Piece.Water))
            {
                for (int k = 0; k < r.Ponds; k++)
                {
                    for (int tries = 0; tries < 24; tries++)
                    {
                        double ang = random.NextDouble() * 2 * Math.PI, dist = 70 + random.NextDouble() * 160;
                        double x = Math.Cos(ang) * (halfX + dist), z = Math.Sin(ang) * (halfZ + dist);
                        double rx = 9 + random.NextDouble() * 10, rz = rx * (0.55 + random.NextDouble() * 0.35);
                        var pond = new PlaceWater.Pond { X = x, Z = z, Rx = rx, Rz = rz, Turn = random.NextDouble() * 180, Depth = 1.2 };
                        if (PlaceDress.Kept(x, z, halfX, halfZ, Math.Max(rx, rz) + pond.Bank + 4) || plan.Wet(x, z, Math.Max(rx, rz) + PlaceWater.BankReach + 6) || plan.OnPad(x, z, Math.Max(rx, rz) + 10)) continue;
                        if (Slope(plan.Shaped, x, z, rx) > 0.12) continue;
                        pond.Settle(plan.Shaped);
                        plan.Ponds.Add(pond);
                        break;
                    }
                }
                foreach (PlaceWater.Paddy p in plan.Paddies) p.Settle(plan.Shaped);
            }
            Hamlets(plan, random);
            foreach (Pad p in plan.Pads) p.Level = PadLevel(plan.Shaped, p);
            return plan;
        }

        /// <summary>The land's slope (rise over run) at (x, z) over <paramref name="span"/> m each way.</summary>
        public static double Slope(Func<double, double, double> h, double x, double z, double span = 2)
        {
            double gx = (h(x + span, z) - h(x - span, z)) / (2 * span), gz = (h(x, z + span) - h(x, z - span)) / (2 * span);
            return Math.Sqrt(gx * gx + gz * gz);
        }

        // (a pad's level: the mean of the land under it, so it cuts as much as it fills)
        private static double PadLevel(Func<double, double, double> h, Pad p)
        {
            double sum = 0; int count = 0;
            double a = p.Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    double u = i / 2.0 * p.HalfW, v = j / 2.0 * p.HalfD;
                    sum += h(p.X + u * c + v * s, p.Z - u * s + v * c);
                    count++;
                }
            return sum / count;
        }

        /// <summary>
        /// The web's own buildings and water per place (its props), in Unity's frame (the web's z turned over). Canton and Sanyuanli (pearlRiver, props/pearlriver.js):
        /// the paddies along the near side and, for Sanyuanli, round the far side and the ends; the long grey row of Lingnan houses beyond the floor's +x end; the
        /// village's fengshui pond; and the two hill forts north of the city on their hills beyond the far side.
        /// </summary>
        private static void PlannedSites(Plan plan, Random random)
        {
            double hx = plan.HalfX, hz = plan.HalfZ;
            switch (plan.Key)
            {
                case "pearlRiver":
                {
                    var web = new Random(141);
                    if (plan.Has(Piece.Buildings))
                    {
                        // (the village's edge: six houses along the field's +x end, every other set back 2 m, the last two 14 m back; then a second row of four behind)
                        double front = hx + 26;
                        for (int k = 0; k < 6; k++)
                        {
                            double zWeb = -30 + k * 14 + (web.NextDouble() - 0.5) * 1.5;
                            double x = front + (k % 2) * 2 + (k > 3 ? 14 : 0), length = 11 + web.NextDouble() * 2, width = 8.5 + web.NextDouble();
                            AddHouse(plan, "lingnan", x, -zWeb, length, width, -90 + (web.NextDouble() - 0.5) * 0.06 * 180 / Math.PI);
                        }
                        for (int k = 0; k < 4; k++) AddHouse(plan, "lingnan", front + 17 + (web.NextDouble() - 0.5) * 3, -(-23 + k * 14), 11, 9, -90);
                        // (the hill forts north of the city, the web's -(halfZ + 92) and -(halfZ + 118): Unity's +z, behind the fight)
                        AddFort(plan, -34, hz + 92, 13, 16);
                        AddFort(plan, 58, hz + 118, 11, 21);
                    }
                    if (plan.Has(Piece.Water))
                    {
                        // (the paddies: the web's band along its +z side (Unity's -z) 2 to 26 m out, and Sanyuanli's far side and ends; and the fengshui pond at the village's end)
                        foreach (double[] c in PaddyGrid(new Random(77), hx, hz, 'z', 2, 26)) if (-c[1] < 0) plan.Paddies.Add(PlaceWater.Paddy.Of(c[0], -c[1], c[2], c[3]));
                        foreach (double[] c in PaddyGrid(new Random(78), hx, hz, 'z', 2, 22)) if (-c[1] > 0) plan.Paddies.Add(PlaceWater.Paddy.Of(c[0], -c[1], c[2], c[3]));
                        foreach (double[] c in PaddyGrid(new Random(79), hx, hz, 'x', 2, 20)) plan.Paddies.Add(PlaceWater.Paddy.Of(c[0], -c[1], c[2], c[3]));
                        plan.Paddies.RemoveAll(p => Overlaps(p, hx, hz));
                        plan.Ponds.Add(new PlaceWater.Pond { X = hx + 26, Z = 48, Rx = 7, Rz = 4.5, Depth = 1.0 });
                    }
                    break;
                }
                case "canaltown": TownFields(plan); break;
                case "agincourt": if (plan.Has(Piece.Buildings)) Azincourt(plan); break;
            }
        }

        /// <summary>
        /// (the meadow's variants) Azincourt beyond the field's north-west corner (Unity -x is north, where the French came from; -z is west): the village's houses round
        /// its church, and the castle the battle was named for at the wood's end nearer the field, where the view down the field from the English line finds its tower
        /// over the trees. Far enough to stand low in the haze.
        /// </summary>
        private static void Azincourt(Plan plan)
        {
            double hx = plan.HalfX, hz = plan.HalfZ;
            var random = new Random(1415);
            double cx = -(hx + 250), cz = -(hz + 95);
            plan.Sites.Add(new Site { Style = "castle", X = -(hx + 185), Z = -(hz + 52), Radius = 15, Width = 34, Depth = 34, Yaw = 60 });
            plan.Pads.Add(new Pad { X = -(hx + 185), Z = -(hz + 52), HalfW = 20, HalfD = 20, Skirt = 12 });
            plan.Sites.Add(new Site { Style = "church", X = cx, Z = cz, Width = 12, Depth = 30, Yaw = 90 });
            plan.Pads.Add(new Pad { X = cx, Z = cz - 8, HalfW = 8, HalfD = 18, Skirt = 8 });
            int stood = 0;
            for (int k = 0; k < 60 && stood < 9; k++)
            {
                double a = random.NextDouble() * 2 * Math.PI, d = 18 + random.NextDouble() * 38;
                double x = cx + Math.Cos(a) * d, z = cz + Math.Sin(a) * d, width = 7 + random.NextDouble() * 3, depth = 5.5 + random.NextDouble() * 2;
                if (plan.OnPad(x, z, Math.Max(width, depth) / 2 + 3)) continue;
                AddHouse(plan, "tudor", x, z, width, depth, Math.Round(Math.Atan2(cx - x, cz - z) * 180 / Math.PI / 15) * 15, random.NextDouble() < 0.2 ? 2 : 1);
                stood++;
            }
        }

        /// <summary>
        /// (12-22) What a Jiangnan town stands in, past its last rows: flooded paddies in strips between bunds, rows of mulberries on the banks, hamlets of lime-walled houses beyond, trees
        /// about them. Seen from high up the town was an island on a bare green plain.
        /// </summary>
        private static void TownFields(Plan plan)
        {
            var random = new Random(1561);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            var hamlets = new[] { new double[] { -205, 92 }, new double[] { 60, 178 }, new double[] { 214, 60 }, new double[] { -70, -196 }, new double[] { 178, -150 }, new double[] { -232, -108 } };
            if (plan.Has(Piece.Buildings))
                foreach (double[] h in hamlets)
                    for (int k = 0; k < 6; k++)
                        AddHouse(plan, "jiangnan", h[0] + (k % 3 - 1) * 12 + R(-1, 1), h[1] + (k < 3 ? -8 : 8) + R(-1, 1), R(7, 9), 7.5, k < 3 ? 0 : 180, k % 2 == 0 ? 2 : 1);
            // (final, canal pass 2: lone farmsteads among the fields, each a house or two under a few trees)
            var steads = new List<double[]>();
            for (int k = 0; k < 14; k++)
            {
                double x = R(-225, 225), z = R(-225, 225);
                bool free = !(Math.Abs(x) < 150 && z > -90 && z < 92) && Math.Abs(Math.Abs(x) - 129) > 24 && !(z < 4 && z > -34);
                foreach (double[] h in hamlets) free &= Math.Abs(x - h[0]) > 48 || Math.Abs(z - h[1]) > 40;
                foreach (double[] s in steads) free &= Math.Abs(x - s[0]) > 60 || Math.Abs(z - s[1]) > 50;
                if (free) steads.Add(new[] { x, z });
            }
            foreach (double[] s in steads)
            {
                if (plan.Has(Piece.Buildings))
                {
                    AddHouse(plan, "jiangnan", s[0], s[1], R(8, 10), 7, 0, 1);
                    if (R(0, 1) < 0.5) AddHouse(plan, "jiangnan", s[0] + 9.5, s[1] - 5, 6.5, 6, 90, 1);
                }
                for (int k = 0; k < 5; k++) plan.Planted.Add(new PlaceScatter.Thing { Kind = k < 2 ? PlaceScatter.Kind.Broad : PlaceScatter.Kind.Young, X = s[0] + R(-13, 15), Z = s[1] + (k % 2 == 0 ? 1 : -1) * R(7, 11), Height = k < 2 ? R(7, 10) : R(3, 5), Turn = R(0, 360) });
            }
            bool Clear(double x, double z, double w, double d)
            {
                foreach (double[] s in steads) if (Math.Abs(x - s[0]) < 19 + w / 2 && Math.Abs(z - s[1]) < 14 + d / 2) return false;
                if (Math.Abs(x) < 120 + w / 2 && z + d / 2 > -68 && z - d / 2 < 70) return false;                                // (the town)
                if (Math.Abs(Math.Abs(x) - 129) < w / 2 + 8 || z - d / 2 < -5 && z + d / 2 > -25) return false;                    // (the canals and their banks)
                foreach (double[] h in hamlets) if (Math.Abs(x - h[0]) < 25 + w / 2 && Math.Abs(z - h[1]) < 19 + d / 2) return false;
                return Math.Abs(x) + w / 2 < 250 && Math.Abs(z) + d / 2 < 250;
            }
            // (final, canal pass 2: the fields laid block by block between the canals and up to the town's last rows, each block filled to its edges: laid over
            // the whole map and dropped where they crossed a canal or the town, they left a lawn sixty metres wide along every bank)
            var blocks = new List<double[]>();
            foreach (double[] zs in new[] { new double[] { -244, -27 }, new double[] { -3, 244 } })
                foreach (double[] xs in new[] { new double[] { -246, -139 }, new double[] { 139, 246 } }) blocks.Add(new[] { xs[0], xs[1], zs[0], zs[1] });
            blocks.Add(new double[] { -119, 119, -244, -70 });
            blocks.Add(new double[] { -119, 119, 72, 244 });
            foreach (double[] b in blocks)
            for (double z = b[2]; z < b[3] - 8;)
            {
                double depth = Math.Min(R(15, 24), b[3] - z);
                if (b[3] - z - depth < 9) depth = b[3] - z;
                for (double x = b[0]; x < b[1] - 12;)
                {
                    double width = Math.Min(R(24, 44), b[1] - x);
                    if (b[1] - x - width < 14) width = b[1] - x;
                    double mx = x + width / 2, mz = z + depth / 2;
                    x += width + 1.6;
                    if (!Clear(mx, mz, width - 1.7, depth - 1.7)) continue;
                    double kind = random.NextDouble();
                    if (kind < 0.62 && plan.Has(Piece.Water))
                    {
                        PlaceWater.Paddy p = PlaceWater.Paddy.Of(mx, mz, width - 1.4, depth - 1.4);
                        p.Rice = false;   // (new-flooded: a clump every 0.6 m over these would be a million corners)
                        plan.Paddies.Add(p);
                    }
                    else if (kind < 0.85)
                        // (mulberries, pollarded low, in rows)
                        for (double u = 2; u < width - 1; u += 4.5)
                            for (double v = 2; v < depth - 1; v += 6) plan.Planted.Add(new PlaceScatter.Thing { Kind = PlaceScatter.Kind.Young, X = mx - width / 2 + u + R(-0.3, 0.3), Z = mz - depth / 2 + v + R(-0.3, 0.3), Height = R(2.6, 3.8), Turn = R(0, 360) });
                }
                z += depth + 1.6;
            }
            foreach (double[] h in hamlets)
                for (int k = 0; k < 9; k++) plan.Planted.Add(new PlaceScatter.Thing { Kind = k < 4 ? PlaceScatter.Kind.Broad : PlaceScatter.Kind.Shrub, X = h[0] + (k % 2 == 0 ? -1 : 1) * R(20, 25), Z = h[1] + R(-18, 18), Height = k < 4 ? R(7, 12) : R(1.2, 2.2), Turn = R(0, 360) });
        }

        // (a paddy overlapping the kept rectangle)
        private static bool Overlaps(PlaceWater.Paddy p, double hx, double hz) =>
            Math.Abs(p.X) - p.HalfW < hx + PlaceDress.Keep && Math.Abs(p.Z) - p.HalfD < hz + PlaceDress.Keep;

        /// <summary>
        /// The web's paddy grid (props/pearlriver.js paddyGrid): [x, z, width, depth] of each paddy in the band from <paramref name="near"/> to <paramref name="far"/> m beyond the
        /// floor on a side, in the web's frame. Paddies 5 to 8.5 m along, 4.5 to 7.5 m deep; none on the corners where the other side's band has them.
        /// </summary>
        public static List<double[]> PaddyGrid(Random random, double halfX, double halfZ, char side, double near, double far)
        {
            var cells = new List<double[]>();
            double along = side == 'z' ? halfX + far : halfZ + far;
            for (double o = near; o < far;)
            {
                double depth = 4.5 + random.NextDouble() * 3;
                for (double at = -along; at < along;)
                {
                    double width = 5 + random.NextDouble() * 3.5;
                    foreach (int sign in new[] { -1, 1 })
                    {
                        double x = side == 'z' ? at + width / 2 : sign * (halfX + o + depth / 2), z = side == 'z' ? sign * (halfZ + o + depth / 2) : at + width / 2;
                        double w = side == 'z' ? width : depth, d = side == 'z' ? depth : width;
                        if (side == 'x' && Math.Abs(z) > halfZ + near) continue;
                        if (Math.Abs(x) - w / 2 < halfX + 1.5 && Math.Abs(z) - d / 2 < halfZ + 1.5) continue;
                        cells.Add(new[] { x, z, w, d });
                    }
                    at += width;
                }
                o += depth;
            }
            return cells;
        }

        private static void AddHouse(Plan plan, string style, double x, double z, double width, double depth, double yaw, int storeys = 1)
        {
            plan.Sites.Add(new Site { Style = style, X = x, Z = z, Width = width, Depth = depth, Yaw = yaw, Storeys = storeys });
            plan.Pads.Add(new Pad { X = x, Z = z, HalfW = width / 2 + 1, HalfD = depth / 2 + 1, Yaw = yaw, Skirt = 6 });
        }

        private static void AddFort(Plan plan, double x, double z, double radius, double rise)
        {
            plan.Mounds.Add(new Mound { X = x, Z = z, Radius = radius * 1.2, Rise = rise, Foot = 4.5 });   // (12-21: a broad green hill as the web's, under the splat's rock slope; at 2.6 it was a bare red cone)
            plan.Sites.Add(new Site { Style = "fort", X = x, Z = z, Radius = radius, Width = 2 * radius, Depth = 2 * radius, Yaw = 180 });
            plan.Pads.Add(new Pad { X = x, Z = z, HalfW = radius * 1.1, HalfD = radius * 1.1, Skirt = radius * 0.6 });
        }

        /// <summary>
        /// The generic rule where the web leaves the land bare: the family's hamlets, each a cluster of houses round a middle 140 to 420 m out, on gentle ground, off the water
        /// and each other; the houses facing the middle, on their pads.
        /// </summary>
        private static void Hamlets(Plan plan, Random random)
        {
            Recipe r = plan.Recipe;
            if (!plan.Has(Piece.Buildings) || r.Style == null || r.Hamlets <= 0) return;
            var middles = new List<double[]>();
            for (int h = 0; h < r.Hamlets; h++)
            {
                for (int tries = 0; tries < 40; tries++)
                {
                    // (behind the fight or off its ends, where a battle's cameras look: the near side kept open for the chase camera)
                    double ang = Math.PI * (0.1 + 0.8 * random.NextDouble()), dist = 140 + random.NextDouble() * 280;
                    double cx = Math.Cos(ang) * (plan.HalfX + dist), cz = Math.Sin(ang) * (plan.HalfZ + dist);
                    if (plan.Wet(cx, cz, 40) || Slope(plan.Shaped, cx, cz, 12) > 0.14) continue;
                    if (middles.Exists(m => Math.Abs(m[0] - cx) + Math.Abs(m[1] - cz) < 160)) continue;
                    if (plan.Sites.Exists(s => Math.Abs(s.X - cx) + Math.Abs(s.Z - cz) < 80)) continue;
                    middles.Add(new[] { cx, cz });
                    int stood = 0;
                    for (int k = 0; k < r.Houses * 4 && stood < r.Houses; k++)
                    {
                        double a = random.NextDouble() * 2 * Math.PI, d = 9 + random.NextDouble() * 22;
                        double x = cx + Math.Cos(a) * d, z = cz + Math.Sin(a) * d;
                        double width = 7 + random.NextDouble() * 3, depth = 5.5 + random.NextDouble() * 2;
                        double clear = Math.Max(width, depth) / 2 + 2;
                        if (PlaceDress.Kept(x, z, plan.HalfX, plan.HalfZ, clear + 20) || plan.Wet(x, z, clear + 6) || plan.OnPad(x, z, clear + 3)) continue;
                        if (Slope(plan.Shaped, x, z, 6) > 0.2) continue;
                        // (the front, local +z, toward the hamlet's middle)
                        double yaw = Math.Atan2(cx - x, cz - z) * 180 / Math.PI;
                        AddHouse(plan, r.Style, x, z, width, depth, Math.Round(yaw / 15) * 15, random.NextDouble() < 0.25 ? 2 : 1);
                        stood++;
                    }
                    break;
                }
            }
        }
    }
}
