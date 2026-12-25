using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// What a staged place is dressed with (lane 4, flagship places): its ground's colours and grain where it has no land of its own, how much ground cover grows and where
    /// the ground is bare (a square, a street, a yard), where the sea or a canal lies, and whether it is indoors or a tournament ground (no cover). Pure data and
    /// arithmetic, in Unity's frame about the floor's middle (x, z; the source's z turned over). Nothing here touches the fought floor or its margin: the bare mask,
    /// the carving and every piece keep out of <see cref="Keep"/>.
    /// </summary>
    public sealed class PlaceDress
    {
        public string Key;
        /// <summary>Lane 4's dressing on (the game) or off (the captures' "before": the stage as slice L0 left it).</summary>
        public static bool Enabled = true;
        /// <summary>The ground's four colours (sRGB hex: grass, straw, bare soil, rock) over the land the place takes; 0 keeps the land's own.</summary>
        public int Grass, Dry, Soil, Rock;
        /// <summary>(final) The slopes (rise over run) between which the ground is soil, then bare rock: the land's own (LandTune) unless a place has crags that show through its snow.</summary>
        public double RockFrom = Hacs.Viewer.Land.LandTune.TerrainRockFrom, RockTo = Hacs.Viewer.Land.LandTune.TerrainRockTo;
        /// <summary>The soil role's scan (a PlaceKit-style id: Poly Haven or ambientCG), null for the family's; and the grass role's (snow, sand), null for the family's.</summary>
        public string SoilMap, GrassMap;
        /// <summary>(final) What feet and falls kick up off the ground (colour and thickness in the alpha); clear: the field's soil dust. Snow throws white powder, thin.</summary>
        /// <summary>How deep the ground keeps the marks of feet and fallen men (0: none; 1: fresh snow): Fx.GroundTracks draws them.</summary>
        public float Tracks;
        public float[] Kicked;   // (red, green, blue, thickness; null: the soil's dust)
        /// <summary>(final) A dry ground's fine stuff (sand) lying in drifts through its worn, stony ground: the share of it (0: none; PlaceGround.Splat), drawn by the
        /// grass and straw roles (their scan the place's <see cref="GrassMap"/>); and a track across it (0..1 at the source's x, z), worn to the fine ground.</summary>
        public double Drift;
        /// <summary>(final) The strength of the grass and straw roles' normal map (1: the ground's own; a rippled sand laid quieter).</summary>
        public float GrassRelief = 1f;
        /// <summary>(final) The straw role's own tile (0: the grass role's): two sizes of one scan mixed do not show either's tile.</summary>
        public float DryTile;
        public Func<double, double, double> Track;
        public float SoilTile = 5f, GrassTile = 6f;
        /// <summary>The ground cover's blades (m, low and high) and its straw share where the place has no land of its own; NaN keeps the land's.</summary>
        public double BladeLow = double.NaN, BladeHigh = double.NaN, DryShare = double.NaN;
        /// <summary>(desert 4) The place's grass tufts are stood from the straw scan alone, none from the fresh green one (PlacePlants.TuftSpecs).</summary>
        public bool StrawTufts;
        /// <summary>The share of the wood's tufts sown (0: none: a tournament ground, a hall, a paved port).</summary>
        public float Cover = 1f;
        /// <summary>(next17) The share of the page's blades drawn (config.js PLACE_ENV grass.share, left out 1), each widened to cover the same ground, so their cover goes as
        /// its square root (env/grass.js envGrassQuality): Agincourt's plough 0.5, the deserts' few tufts less. The terrain's worn earth is hidden by that much less sward.</summary>
        public double BladeShare = 1;
        /// <summary>
        /// Whitewashed houses under the open sky outside the Town family (round 11, Pearl River's village): the director keeps only part of the sky fill's
        /// colour, as on a Town place, or the walls and the soil read lavender under the blue fill.
        /// </summary>
        public bool PaleWalls;
        /// <summary>
        /// The open air's haze over the place's own (its extinction times this; 1 as its data has it). Round 12: the Last Gate's 150 m mist lit by a 9-degree sun drew
        /// the Wide shot one white veil, the gate and the men lost in it; at 0.35 the mist still closes the distance and the gate stands in it.
        /// </summary>
        public float HazeGain = 1f;
        /// <summary>(final) Every place's haze gain times this (a knob for a built player: 1 in the game).</summary>
        public static float HazeKnob = 1f;
        /// <summary>
        /// Paved ground that the weather's wet darkens (PlaceGround.Wetten: the soil and the rock by EnvConfig.Terrain.WetDarken at a soaking), as the open air's
        /// tone has it: the canal town's flags after rain. Off elsewhere: the lands' wet soils (Agincourt's plough) are coloured wet already.
        /// </summary>
        public bool WetDark;

        /// <summary>(final, canal pass 2) The paving's smoothness at a soaking, where a place's worn flags shine more than wet earth does (0: PlaceGround.WetSmooth).</summary>
        public float WetSheen;

        /// <summary>
        /// The share of a night's moon that reaches the ground the men fight on (1: open ground). The exposure is keyed on the light on level ground, the moon's
        /// counted whole; at Agincourt the two woods shade the field from a moon 34 degrees up, so a clear night was keyed two stops down for a light that never
        /// arrived and the men stood as black shapes (in rain, with little moon to count, the same field read well). Seen live at 0.3: the men and their coats
        /// read, the woods' moonlit side stands over them, still a night.
        /// </summary>
        public float NightFloorMoon = 1f;
        /// <summary>The sky's fill at night times this (1: the finish's), where a place's men stand in shade of the moon. TO TUNE LIVE.</summary>
        public float NightFill = 1f;

        /// <summary>A knob for a built player: the canal town's <see cref="WetSheen"/> (negative: the table's).</summary>
        public static float SheenKnob = -1f;
        /// <summary>Indoors: no cover, the hall stands round the floor.</summary>
        public bool Indoor;
        /// <summary>(round 2) The landscape lays no river here (its draws still made: the rest of the plan stands as it did).</summary>
        public bool NoRiver;
        /// <summary>(round 2) Swells (m) laid over the land beyond the locked floor, SwellLength (m) across, in three octaves: the ground's rolls and swales that catch
        /// a low sun (0: none). The fought ground stays the sim's.</summary>
        public double Swell, SwellLength = 90;
        /// <summary>The bare ground (0..1) at Unity (x, z): a square, a street, a beach; null: none beyond the land's own wear.</summary>
        public Func<double, double, double> Bare;
        /// <summary>The sea (or a river, a lake): the side it lies on (+1 the +z side, -1 the -z side, 0 none), how far past the floor's edge its shore is (m), and its level (m).</summary>
        public int SeaSide;
        public double SeaFrom = 30, SeaLevel = -0.8;
        /// <summary>A band of water (a canal, a river) this many metres wide past the shore; 0: the sea, all the way out.</summary>
        public double SeaWidth;
        public string SeaSurface = "sea";
        /// <summary>
        /// A canal leading off the band of water (<see cref="SeaWidth"/> &gt; 0) straight out away from the floor, <see cref="BranchWidth"/> m wide about x = <see cref="BranchX"/>,
        /// <see cref="BranchReach"/> m past the band's far bank (0 wide: none). The water town's canal running away between its houses, the view of the Jiangnan towns (a canal
        /// between two rows of houses, a bridge across it), where the band alone lay along the back of the square, mostly under its quay's lip from a lens on the square.
        /// </summary>
        public double BranchX, BranchWidth, BranchReach = 150;
        /// <summary>
        /// A quay lane this many metres wide along the branch's -x bank, its houses stood back behind it (0: houses on both banks at the water). Nanxun's and
        /// Zhouzhuang's "a street on one bank, houses on the water on the other": from a lens off the square's -x corner the near bank's row stood on the water and hid it.
        /// </summary>
        public double BranchLane;
        /// <summary>The side (Unity z) what is worth seeing stands on behind a battle: 1 beyond the fight (every place's), -1 the near side (the canal town's water): its side shots look that way.</summary>
        public int Backdrop = 1;

        /// <summary>The fought floor and the margin the sim reads, plus a clearance: nothing is dressed or carved inside (|x| &lt;= halfX + Keep, |z| &lt;= halfZ + Keep).</summary>
        public const double Keep = EnvLie.Margin + 1.0;

        /// <summary>Whether (x, z) is inside the kept rectangle round a floor of half sizes.</summary>
        public static bool Kept(double x, double z, double halfX, double halfZ, double extra = 0) =>
            Math.Abs(x) <= halfX + Keep + extra && Math.Abs(z) <= halfZ + Keep + extra;

        /// <summary>The distance (m) from (x, z) out to the kept rectangle (0 inside).</summary>
        public static double Out(double x, double z, double halfX, double halfZ)
        {
            double dx = Math.Max(0, Math.Abs(x) - (halfX + Keep)), dz = Math.Max(0, Math.Abs(z) - (halfZ + Keep));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        private static double Smooth(double a, double b, double t) { t = Math.Min(1, Math.Max(0, (t - a) / (b - a))); return t * t * (3 - 2 * t); }

        /// <summary>A rectangle's bare mask: 1 inside half sizes (hx, hz) about the middle, fading over <paramref name="soft"/> m, broken by the noise picture.</summary>
        public static Func<double, double, double> Square(double hx, double hz, double soft, double share = 1)
        {
            return (x, z) =>
            {
                double dx = Math.Abs(x) - hx, dz = Math.Abs(z) - hz;
                double d = Math.Max(dx, dz);
                double n = EnvNoise.At(x / 9.0 + 3.1, z / 9.0 + 1.7, 2) - 0.5;
                return share * (1 - Smooth(-soft, soft, d + n * soft * 1.2));
            };
        }

        /// <summary>A street's bare mask along x at z = <paramref name="z"/>, <paramref name="width"/> m wide.</summary>
        public static Func<double, double, double> StreetX(double z0, double width, double soft = 1.5) =>
            (x, z) => 1 - Smooth(width / 2 - soft, width / 2 + soft, Math.Abs(z - z0) + (EnvNoise.At(x / 7.0, z / 7.0, 2) - 0.5) * soft);

        public static Func<double, double, double> StreetZ(double x0, double width, double soft = 1.5) =>
            (x, z) => 1 - Smooth(width / 2 - soft, width / 2 + soft, Math.Abs(x - x0) + (EnvNoise.At(x / 7.0, z / 7.0, 2) - 0.5) * soft);

        /// <summary>The larger of several masks.</summary>
        public static Func<double, double, double> Any(params Func<double, double, double>[] masks) =>
            (x, z) => { double most = 0; foreach (var m in masks) most = Math.Max(most, m(x, z)); return most; };

        /// <summary>
        /// The sea's depth below the land at (x, z) for a floor of half sizes (m, 0 on land): past the shore (SeaFrom m beyond the kept rectangle's edge on SeaSide) the land
        /// is pulled down toward SeaLevel - 3 over a 25 m beach; never inside the kept rectangle (the shore starts past it by SeaFrom &gt;= 0).
        /// </summary>
        public double SeaPull(double x, double z, double halfX, double halfZ)
        {
            if (SeaSide == 0) return 0;
            double shore = halfZ + Keep + Math.Max(0, SeaFrom);
            double wobble = Math.Min(10, SeaFrom) * (SeaWidth > 0 ? 0.2 : 1);
            double past = SeaSide * z - shore + (EnvNoise.At(x / 60.0 + 0.3, 0.7, 2) - 0.5) * wobble;
            if (SeaWidth > 0) return Math.Max(Smooth(-1, 2, past) * (1 - Smooth(SeaWidth - 2, SeaWidth + 1, past)), BranchPull(x, past));
            return Smooth(0, 25, past);
        }

        /// <summary>The branch canal's pull at x, <paramref name="past"/> m beyond the band's near shore: its banks as the band's (a 3 m fall from each), from inside the band out to its reach.</summary>
        private double BranchPull(double x, double past)
        {
            if (BranchWidth <= 0) return 0;
            double along = past - (SeaWidth - 1);
            return Smooth(-1, 2, BranchWidth / 2 - Math.Abs(x - BranchX)) * Smooth(-1, 0, along) * (1 - Smooth(BranchReach - 2, BranchReach + 1, along));
        }

        /// <summary>The height <paramref name="h"/> at (x, z) with the sea carved in (outside the kept rectangle only).</summary>
        public double Carve(double h, double x, double z, double halfX, double halfZ)
        {
            if (Kept(x, z, halfX, halfZ)) return h;
            double t = SeaPull(x, z, halfX, halfZ);
            return t <= 0 ? h : h + (Math.Min(h, SeaLevel - 3) - h) * t;
        }

        // ---- the table

        private static readonly Dictionary<string, PlaceDress> Table = Build();

        /// <summary>(desert 5) The lands a level can name in place of its scene's (PlaceVariants.Variant.LandName): metres over the landscape's swells at x, z.</summary>
        public static readonly Dictionary<string, Func<double, double, double>> Lands = new Dictionary<string, Func<double, double, double>>
        {
            ["steppe scarp"] = SteppeLand,
        };

        /// <summary>A dress in place of a key's own while something else is played there (a story's ground); null, or null returned: the key's own.</summary>
        public static Func<string, PlaceDress> Over;

        private static readonly Dictionary<string, PlaceDress> Levelled = new Dictionary<string, PlaceDress>();

        /// <summary>
        /// The place's dressing data as the level now stood has it (PlaceVariants.Level): the place's own (<see cref="Base"/>), and where the level has a variant of
        /// its own, a copy with the level's land (its named one, or none) and its own ground (Variant.Dress) over it. One copy a place, level and base, kept.
        /// </summary>
        public static PlaceDress For(string key)
        {
            // (12-25: a story played on a shared place's key brings its own ground's colours: StoryHost, Dunnottar's dark turf and red pudding stone on the coastal fort's key)
            if (Over != null && Over(key) is PlaceDress over) return over;
            PlaceDress d = Base(key);
            PlaceVariants.Variant v = Enabled ? PlaceVariants.Own(key, PlaceVariants.Level) : null;
            if (v == null || (v.Land && v.LandName == null && v.Dress == null)) return d;
            string name = key + ":" + PlaceVariants.Level + (ReferenceEquals(d, Table.TryGetValue(key, out PlaceDress own) ? own : null) ? "" : ":thawed");
            if (Levelled.TryGetValue(name, out PlaceDress kept)) return kept;
            var copy = (PlaceDress)d.MemberwiseClone();
            if (v.LandName != null) copy.Land = Lands.TryGetValue(v.LandName, out Func<double, double, double> land) ? land : throw new InvalidOperationException("no land " + v.LandName + " for " + name);
            else if (!v.Land) copy.Land = null;
            v.Dress?.Invoke(copy);
            return Levelled[name] = copy;
        }

        /// <summary>
        /// (desert 5) What the level now stood changes in the ground's colours and blades over its place's own (0 and NaN where it changes nothing), or null where
        /// it changes none: a place with a land of its own (LandPlaces) colours its cover from that land, and takes only the level's changes over it.
        /// </summary>
        public static PlaceDress LevelGround(string key)
        {
            PlaceDress b = Base(key), d = For(key);
            if (ReferenceEquals(b, d)) return null;
            var g = new PlaceDress { Key = key, Grass = d.Grass != b.Grass ? d.Grass : 0, Dry = d.Dry != b.Dry ? d.Dry : 0, Soil = d.Soil != b.Soil ? d.Soil : 0, Rock = d.Rock != b.Rock ? d.Rock : 0 };
            bool Same(double x, double y) => x == y || (double.IsNaN(x) && double.IsNaN(y));
            if (!Same(d.BladeLow, b.BladeLow)) g.BladeLow = d.BladeLow;
            if (!Same(d.BladeHigh, b.BladeHigh)) g.BladeHigh = d.BladeHigh;
            if (!Same(d.DryShare, b.DryShare)) g.DryShare = d.DryShare;
            return g.Grass == 0 && g.Dry == 0 && g.Soil == 0 && g.Rock == 0 && double.IsNaN(g.BladeLow) && double.IsNaN(g.BladeHigh) && double.IsNaN(g.DryShare) ? null : g;
        }

        /// <summary>The place's own dressing data, whatever level is stood (a place not in the table: an empty one, its land's own cover).</summary>
        public static PlaceDress Base(string key) =>
            !Enabled || key == null ? new PlaceDress { Key = key } : Thaws.TryGetValue(key, out PlaceDress thaw) && Thawed != null && Thawed(key) ? thaw : Table.TryGetValue(key, out PlaceDress d) ? d : new PlaceDress { Key = key };

        /// <summary>(12-22) Whether a snowed-in place now lies bare (PlaceLookApplier: its weather lays no snow); null: never. A place in <see cref="Thaws"/> then has its winter ground without the snow.</summary>
        public static Func<string, bool> Thawed;

        /// <summary>The snow places' ground without snow: straw-coloured winter grass, frozen earth.</summary>
        private static readonly Dictionary<string, PlaceDress> Thaws = new Dictionary<string, PlaceDress>
        {
            ["pyongyang"] = Thaw("pyongyang"), ["pyongyangtown"] = Thaw("pyongyangtown"),
        };

        /// <summary>Pyongyang's streets: snow trodden grey, with earth in it (12-22, first seen in Unity: the earth's own scan under its strong relief read as dark rippled sand).</summary>
        private const int TroddenSnow = 0xb9b7b5;   // (final: 0xb4b3b1 was the snow's own white in the day's light: no street was seen in it)
        // (PLACE_ENV.mobei ground.paths: the page's track, its points (x, z in the source's sense))
        /// <summary>(desert 4) The place's own land beyond the locked floor (m over the landscape's, at Unity x, z; null: none): its scarps, terraces, gullies and far
        /// ranges, which noise alone does not make. Faded in from the floor with the landscape's own rise (PlaceLandscape.Plan.Extra), so the sim's ground is untouched.</summary>
        public Func<double, double, double> Land;

        // ---- the steppe's edge (Tumu, by the Great Wall: not a table)

        /// <summary>The scarp's line: the way across it (radians from Unity +z toward +x), and how far out its foot lies (m).</summary>
        public const double ScarpTurn = 0.3, ScarpFrom = 330;

        /// <summary>(x, z) as (across the scarp, along it): across grows toward the terraces and the range behind them.</summary>
        public static void ScarpFrame(double x, double z, out double across, out double along)
        {
            double c = Math.Cos(ScarpTurn), s = Math.Sin(ScarpTurn);
            across = z * c + x * s; along = x * c - z * s;
        }

        /// <summary>The scarp's foot at a place along it: wandering, and cut back in ravines (the loess's gullies, which the low sun fills with shade).</summary>
        public static double ScarpEdge(double along)
        {
            double ridge = 1 - Math.Abs(EnvNoise.Value(along / 150.0, 3.7, 211) * 2 - 1);
            return ScarpFrom + 140 * (EnvNoise.Value(along / 460.0, 0.5, 205) - 0.5) + 36 * (EnvNoise.Value(along / 95.0, 1.5, 207) - 0.5) + 95 * ridge * ridge * ridge;
        }

        /// <summary>(desert 4) The scarp's cut face (PlaceDressing.ScarpFace): how far (m) it is cut back at a place along it (the gullies that notch the brow).</summary>
        public static double ScarpNotch(double along) => 8 * Smooth(0.6, 0.8, EnvNoise.Value(along / 37.0, 9.1, 251)) + 3 * Smooth(0.5, 0.9, EnvNoise.Value(along / 13.0, 4.3, 257));

        /// <summary>(desert 4) The face's flutes: each band's own wander in and out (m, about 0) at a place along it.</summary>
        public static double ScarpFlute(double along, int band) => 2.4 * (EnvNoise.Value(along / 11.0, band * 3.1, 253) - 0.5);

        private static readonly double[][] SteppeGully = { new double[] { 168, 330 }, new double[] { 140, 225 }, new double[] { 118, 150 }, new double[] { 128, 78 }, new double[] { 146, 0 }, new double[] { 150, -95 }, new double[] { 118, -210 }, new double[] { 60, -380 } };

        /// <summary>
        /// (desert 4) Tumu's land over the landscape's swells: a loess scarp 24 m high across the far side with a second terrace 16 m over it, both cut by ravines; the
        /// range behind them (the Yan mountains' foothills, ridged, from 1.4 km out); a low terrace on the near side so no skyline is a ruled line; and a gully 3 m
        /// deep that runs down from a ravine past the field's end to the wash. Judged where the low sun lights one face of each and shades the other.
        /// </summary>
        public static double SteppeLand(double x, double z)
        {
            ScarpFrame(x, z, out double across, out double along);
            double edge = ScarpEdge(along);
            double h = 24 * Smooth(0, 28, across - edge);
            double ridge2 = 1 - Math.Abs(EnvNoise.Value(along / 180.0 + 5, 8.1, 223) * 2 - 1);
            double edge2 = edge + 170 + 110 * (EnvNoise.Value(along / 330.0 + 9, 2.5, 219) - 0.5) + 80 * ridge2 * ridge2 * ridge2;
            h += 16 * Smooth(0, 48, across - edge2);
            // (the range: ridged, higher the further back; its first spurs at 1.4 km)
            double far = Smooth(1400, 4200, across);
            // (the high range only where the level keeps it (PlaceVariants.Far): the Yan mountains stand behind Tumu, not over the Gobi, and under dust they draw as a pale wall)
            if (far > 0 && PlaceVariants.KeepsFar("mobei", PlaceVariants.Level))
            {
                double r1 = 1 - Math.Abs(EnvNoise.Value(x / 1500.0, z / 1500.0, 231) * 2 - 1), r2 = 1 - Math.Abs(EnvNoise.Value(x / 620.0 + 3, z / 620.0 - 7, 233) * 2 - 1);
                h += far * (140 + 520 * r1 * r1 + 150 * r2 * r2);
            }
            // (the near side: a low rise at 450 m, broken)
            double edge3 = 450 + 120 * (EnvNoise.Value(along / 380.0 + 3, 6.5, 237) - 0.5);
            h += 9 * Smooth(0, 70, -across - edge3);
            // (the gully)
            double best = double.MaxValue;
            for (int k = 0; k + 1 < SteppeGully.Length; k++)
            {
                double ax = SteppeGully[k][0], az = SteppeGully[k][1], ux = SteppeGully[k + 1][0] - ax, uz = SteppeGully[k + 1][1] - az;
                double t = Math.Max(0, Math.Min(1, ((x - ax) * ux + (z - az) * uz) / (ux * ux + uz * uz)));
                double dx = x - ax - ux * t, dz = z - az - uz * t;
                best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
            }
            if (best < 30)
            {
                double wander = 7 * (EnvNoise.Value(x / 38.0, z / 38.0, 241) - 0.5);
                double d = Math.Abs(best + wander);
                // (a flat bed 3 m across under steep cut banks, a lip of spoil either side)
                h -= 3.0 * (1 - Smooth(1.5, 8, d)) - 0.35 * Math.Max(0, 1 - Math.Abs(d - 10) / 4);
            }
            return h;
        }

        /// <summary>(desert 4) The Ming camp's trodden ground inside its ring of wagons (PlaceDressing.WagonLaager's, 26 m about (0, halfZ + 56)) and the churned way from it
        /// to the field: bare to the silt (1), ragged at its edge.</summary>
        public static double SteppeYard(double x, double z)
        {
            double dx = x, dz = z - 76, d = Math.Sqrt(dx * dx + dz * dz);
            double n = EnvNoise.Value(x / 6.0, z / 6.0, 251);
            double yard = 0.85 * (1 - Smooth(18, 34, d + (n - 0.5) * 14));
            // (the way down to the fight: 16 m wide, hoof-churned in patches)
            double way = Math.Abs(x + 6 * (EnvNoise.Value(z / 20.0, 0.5, 253) - 0.5)) < 22 && z > 22 && z < 60 ? 0.6 * (1 - Smooth(5, 11, Math.Abs(x))) * Smooth(0.35, 0.6, n) : 0;
            return Math.Max(yard, way);
        }

        private static readonly double[][] SteppePath = { new double[] { -400, 30 }, new double[] { -160, 9 }, new double[] { -50, 2 }, new double[] { 0, -3 }, new double[] { 60, -5 }, new double[] { 170, -16 }, new double[] { 420, -60 } };

        /// <summary>(final) The steppe's cart track at the source's (x, z): two ruts worn to the sand 1.5 m apart, the crown between them left stony (1 in a rut).</summary>
        public static double SteppeTrack(double x, double z)
        {
            double best = double.MaxValue;
            for (int k = 0; k + 1 < SteppePath.Length; k++)
            {
                double ax = SteppePath[k][0], az = SteppePath[k][1], bx = SteppePath[k + 1][0], bz = SteppePath[k + 1][1];
                double ux = bx - ax, uz = bz - az, t = Math.Max(0, Math.Min(1, ((x - ax) * ux + (z - az) * uz) / (ux * ux + uz * uz)));
                double dx = x - ax - ux * t, dz = z - az - uz * t;
                best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
            }
            if (best > 3) return 0;
            double wander = (EnvNoise.Value(x / 9.0, z / 9.0, 91) - 0.5) * 0.5;
            double rut = Math.Abs(best + wander - 0.0);
            // (a band 2.4 m wide, its two ruts its strongest, its crown and its edges half worn)
            double band = 1 - Smooth(0.9, 1.5, rut);
            double ruts = 1 - Smooth(0.2, 0.55, Math.Abs(rut - 0.75));
            return Math.Min(1, band * (0.55 + 0.45 * ruts));
        }

        /// <summary>(final) Kicked-up snow: white powder, thin and low (ShowcaseDust.Colour).</summary>
        public static readonly float[] SnowPowder = { 0.9f, 0.93f, 0.97f, 0.22f };

        private static PlaceDress Thaw(string key) => new PlaceDress
        {
            Key = key, Grass = 0x8a8058, Dry = 0x9c8b5e, Soil = 0x6e5f4b, SoilMap = "Ground054", Rock = 0x77777a, Cover = 0.4f, BladeLow = 0.1, BladeHigh = 0.45, DryShare = 0.95,
            Bare = (x, z) => KoreaTown.For(key).Trodden(x, z), NoRiver = true,
        };

        /// <summary>The keys the table dresses by name.</summary>
        public static IEnumerable<string> Keys => Table.Keys;

        /// <summary>Tournament grounds and halls: no ground cover through the fight (the owner's rule's exception).</summary>
        public static bool Tournament(string key) => key == "ring" || key == "stadium" || key == "colosseum" || key == "subway" || key == "port";

        private static Dictionary<string, PlaceDress> Build()
        {
            var t = new Dictionary<string, PlaceDress>();
            void Add(PlaceDress d) => t[d.Key] = d;
            // the towns: trodden earth or paving in the square and the streets, weeds at the edges
            Add(new PlaceDress { Key = "town", Grass = 0x56703a, Dry = 0x8d8452, Soil = 0x7a6a52, SoilMap = "Ground054", Cover = 0.55f, BladeLow = 0.08, BladeHigh = 0.3, DryShare = 0.3,
                Bare = Any(Square(14, 11, 3, 0.85), StreetX(0, 5), StreetZ(-6, 4)) });
            // (12-22: the canal is the town's own ground (CanalTown), on its plan's side, Unity's -z; so the battle's side shots stand on the square's town side and look over the
            // fight to the water)
            Add(new PlaceDress { Key = "canaltown", Grass = 0x44502e, Dry = 0x5c5c3c, Soil = 0x4e4c47, Rock = 0x444340, SoilMap = GiwaKit.FlagsMap, WetSheen = 0.5f, Cover = 0.06f, BladeLow = 0.04, BladeHigh = 0.15, DryShare = 0.3,
                Bare = CanalTown.Paved, NoRiver = true, Backdrop = -1, WetDark = true, HazeGain = 0.3f });   // (the haze: 3.5 on a town the open air did not light, then 1.5, a fog wall under the cards' own mist (226 m); at 0.45 of either the houses at 60 m read)
            Add(new PlaceDress { Key = "cajamarca", Grass = 0x6b7442, Dry = 0x9a8a58, Soil = 0x8a7458, SoilMap = "Ground054", Cover = 0.5f, BladeLow = 0.1, BladeHigh = 0.35, DryShare = 0.55,
                Bare = Square(22, 16, 4, 0.7) });
            // snow: the grass role laid in white, the soil a trodden slush
            Add(new PlaceDress { Key = "edoMansion", Grass = 0xe4e8ee, Dry = 0xcfd3d8, Soil = 0x8c8a86, Rock = 0x7a7a7c, GrassMap = "painted_plaster_wall", GrassTile = 8f, Cover = 0.12f, BladeLow = 0.1, BladeHigh = 0.35, DryShare = 1,
                Bare = Square(19, 11, 3, 0.35) });
            Add(new PlaceDress { Key = "pyongyang", Grass = 0xd4d8dc, Dry = 0xcacfd4, Soil = TroddenSnow, SoilMap = "snow_03", SoilTile = 9f, Rock = 0x5a5b60, RockFrom = 0.36, RockTo = 0.62, GrassMap = "snow_02", GrassTile = 9f, DryTile = 3.5f, Cover = 0.05f, BladeLow = 0.1, BladeHigh = 0.4, DryShare = 1, Kicked = SnowPowder, Tracks = 1f,
                Bare = (x, z) => KoreaTown.For("pyongyang").Trodden(x, z), NoRiver = true });   // (12-22: the frozen Taedong is in the town's own ground (KoreaGround), at the place's south)
            Add(new PlaceDress { Key = "pyongyangtown", Grass = 0xd4d8dc, Dry = 0xcacfd4, Soil = TroddenSnow, SoilMap = "snow_03", SoilTile = 9f, Rock = 0x5a5b60, RockFrom = 0.36, RockTo = 0.62, GrassMap = "snow_02", GrassTile = 9f, DryTile = 3.5f, Cover = 0.05f, BladeLow = 0.1, BladeHigh = 0.4, DryShare = 1, Kicked = SnowPowder, Tracks = 1f,
                Bare = (x, z) => KoreaTown.For("pyongyangtown").Trodden(x, z), NoRiver = true });
            // the coasts (12-22: their shores, their sea and what stands on them are CoastPlace's; the shore's slope is bare rock or sand)
            Add(new PlaceDress { Key = "coastFort", Grass = 0x7d8248, Dry = 0xb6a876, Soil = 0xc2a674, SoilMap = "sand_01", Rock = 0x8a8070, Cover = 0.45f, BladeLow = 0.15, BladeHigh = 0.55, DryShare = 0.6,
                Bare = CoastPlace.For("coastFort", null).Bare, NoRiver = true });
            // (pass 3: salt grass, grey-green, little of the dry role (a forest floor's scan: it drew the cracked olive ground))
            // (seen: sand_01 itself is the cracked olive ground, a wet rippled sand dark in its hollows: a dry beach's scan, laid large)
            Add(new PlaceDress { Key = "coastVillage", Grass = 0x8a9264, Dry = 0xc0b07c, Soil = 0xd8c6a0, SoilMap = "aerial_beach_01", SoilTile = 6f, Rock = 0x8a8070, Cover = 0.5f, BladeLow = 0.15, BladeHigh = 0.5, DryShare = 0.2,
                Bare = CoastPlace.For("coastVillage", null).Bare, NoRiver = true });
            // (round 10: the soil Malta's terra rossa, a warm brown at the wall's foot, not the same pale sand as the wall)
            // (final: trodden to a pale dust before the wall: 0x946644 read rust red under the fair day's white sun, the men's faces lost on it)
            // (pass 3, seen: at 0.45 the soil showed through everywhere and the trodden ways were soil on soil: more of the thin grass and straw off them)
            Add(new PlaceDress { Key = "hospitallerFort", Grass = 0x6a6a3c, Dry = 0xa88a5e, Soil = 0xb49a78, SoilMap = "gravelly_sand", Rock = 0xb8ac94, Cover = 0.75f, BladeLow = 0.1, BladeHigh = 0.4, DryShare = 0.75,
                Bare = CoastPlace.For("hospitallerFort", null).Bare, NoRiver = true });
            Add(new PlaceDress { Key = "port", Grass = 0x50583a, Dry = 0x6a684e, Soil = 0x5a5a58, SoilMap = "Ground054", Rock = 0x606060, Cover = 0f,
                Bare = (x, z) => 1, SeaSide = 1, SeaFrom = 22, SeaLevel = -2.5 });
            // halls: no cover; the floor's own
            Add(new PlaceDress { Key = "subway", Soil = 0x6c6a66, SoilMap = "Ground054", Cover = 0f, Indoor = true, Bare = (x, z) => 1 });
            Add(new PlaceDress { Key = "stadium", Soil = 0x46464b, SoilMap = "Ground054", Cover = 0f, Indoor = true, Bare = (x, z) => 1 });
            Add(new PlaceDress { Key = "stage", Grass = 0x56703a, Cover = 0.8f, Bare = Square(6, 6, 3, 0.4) });
            Add(new PlaceDress { Key = "dunnottar", Grass = 0x4c6436, Dry = 0x7c7a52, Cover = 0.9f, BladeLow = 0.1, BladeHigh = 0.4, Bare = CoastPlace.For("dunnottar", null).Bare, NoRiver = true });
            // the lands with their own colours and planting: only what they add (bare yards, water)
            // (round 10 laid a paddy-bank brown, 0x7a6040, over the land's laterite, which read as maroon patches through the grass. 12-20: the land's own red earth
            // (PLACE_ENV.pearlRiver: "red earth (laterite) where the grass is worn through"), as the page draws Canton's and Sanyuanli's worn ground from the same poses,
            // red-brown paths through the green, darkened by Sanyuanli's rain (PlaceGround.WetShare))
            Add(new PlaceDress { Key = "pearlRiver", Grass = 0x586a38, Dry = 0x8e8852, DryShare = 0.45, PaleWalls = true, SeaSide = -1, SeaFrom = 60, SeaLevel = -0.6, SeaSurface = "rice" });   // (12-21: rice standing in the paddies, as the web's; the smooth "paddy" sheet threw the white sky back)
            // (round 2: no river: the landscape's trimmed stream stood in the wide view as a grey pole on the field, where the page's meadow has none)
            Add(new PlaceDress { Key = "meadow", NoRiver = true, Swell = 18, SwellLength = 220 });
            // (round 13: a cart track across the plain behind the fight, bending, to the farmyard)
            Add(new PlaceDress { Key = "plain", BladeShare = 0.7, Bare = (x, z) => 1 - Smooth(1.2, 3.2, Math.Abs(z - (34 + 9 * Math.Sin(x / 38.0))) + (EnvNoise.At(x / 7.0, z / 7.0, 2) - 0.5) * 1.5) });
            // Mobei, 119 BC: the Gobi's northern steppe, thin dry grass on gravelly loess. (12-21: its ground the land's own, PLACE_ENV.mobei's grey-brown gravel (grass
            // 0x8a8658, straw 0xa39a66, soil 0xa8967c); the photo index's darker ochre steppe, 0x86745a soil and 0x9c8a5a straw, drew Tumu's grey steppe sepia beside the page's)
            // (next19: its bare ground the steppe's gravel, pebbles over sand (Poly Haven's gravelly_sand), as the owner's steppe references: the arena's raked sand_01 read
            // as a smooth beige sheet)
            // (final: not one sheet of gravel. Pale fine sand (the same scan finer and laid flat, the grass and straw roles: no green lies on this ground, and a second scan showed its tile as a grid from the wide views; the wash's banks the gravel's own stone, not a dark band) in drifts, the gravel in spreads
            // between, as the owner's steppe references; the page's own cart track across the field (PLACE_ENV.mobei ground.paths) worn to the sand; low swells
            // beyond the fought floor)
            Add(new PlaceDress { Key = "mobei", StrawTufts = true, BladeShare = 0.15, SoilMap = "gravelly_sand", SoilTile = 2.6f, GrassMap = "gravelly_sand", GrassTile = 1.5f, DryTile = 2.2f, GrassRelief = 0.3f, Grass = 0xc8b896, Dry = 0x988262, Rock = 0x94846c, Drift = 0.42,
                Track = (x, z) => PlaceVariants.Has("mobei", PlaceVariants.Level, "ming camp") ? Math.Max(SteppeTrack(x, z), SteppeYard(x, z)) : SteppeTrack(x, z), Swell = 10, SwellLength = 230, Land = SteppeLand });
            // Carrhae, 53 BC: the Harran plain in early summer, a dry steppe of short burnt grass on tan loess (not a salt flat)
            Add(new PlaceDress { Key = "carrhae", BladeShare = 0.08, SoilMap = "gravelly_sand", SoilTile = 4f, Grass = 0x8a8452, Dry = 0xa89466, Soil = 0x9c8462, Rock = 0x7a6c5a, BladeLow = 0.06, BladeHigh = 0.22, DryShare = 0.85 });
            Add(new PlaceDress { Key = "catalaunian" });
            // Agincourt, 25 October 1415: fresh plough soaked by the night's rain (PLACE_ENV.agincourt's "dark wet earth over most of it"): the bare ground the wood's wet
            // mud scan (Poly Haven mud_forest), its colour the place's own soil, in place of the field's dry earth. The straw is last summer's stubble in what the
            // plough missed: short stalks over the same mud, so the ground under the straw blades is the mud and the straw between (half of each, 0x5e5238), not the
            // straw's own colour laid flat over the grass scan (a flat pale patch three times the mud's light; the blades stood on it are the stubble)
            // (the meadow's variants: the wood's mud scan read as a forest floor, dead leaves and twigs on it. The bare ground is a plough's: Poly Haven's farm_furrows
            // made to tile along its furrows (Tools~/textures/furrows.py), seven furrows to a 3 m tile, running along the field (the map's u is x); the card's own
            // mud over the fought floor is the same scan in relief (PlaceWorks.LayPlough))
            // (the second pass: the furrows over the whole far land drew as moire stripes from the wide views: the wood's mud scan again for the Terrain's own
            // bare ground; the furrows are the fought field's alone (PlaceWorks.LayPlough). More of the blades, so the plough ends in grass)
            Add(new PlaceDress { Key = "agincourt", NightFloorMoon = 0.3f, NightFill = 2.5f, BladeShare = 0.8, SoilMap = "mud_forest", SoilTile = 4f, Dry = 0x5e5238 });
            Add(new PlaceDress { Key = "cerignola" });
            Add(new PlaceDress { Key = "lastgate", BladeShare = 0.6, HazeGain = 0.35f });
            // (the wood's mist, 200 m (the env's own weather), drew a battle's wide and tracking frames, 30 to 80 m deep, a pale veil (nagashino, shiroyama: half the
            // light of men 40 m off the mist's); at 0.4 (about 500 m) it is a morning mist, the far trees soft and the men clear)
            Add(new PlaceDress { Key = "sengoku", HazeGain = 0.4f });
            return t;
        }
    }
}
