using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The coastal fort and its variants (pure: no Unity; 12-22): Malta 1565 (the base: Senglea's land front across its spur, harbour on both sides), Rhodes 1522, Fort Zeelandia 1661, a
    /// Zhejiang fishing village and Dunnottar. Each is a coast (CoastGround), a style (FortStyle) and a plan of the kit's pieces (FortKit); the merging and the details are TownPlan's. The
    /// sim's floor and its margin are kept level and clear; a breach is the card's own (PlaceWorks), and the curtain comes down to its stubs.
    /// </summary>
    public sealed class CoastPlace : TownPlan
    {
        public enum Plan { Malta, Rhodes, Zeelandia, Village, Dunnottar }

        public readonly Plan What;
        public readonly CoastGround Coast;
        /// <summary>The ditch before the curtain (Unity x from, to; |z| from which it is dug; depth), or null.</summary>
        private readonly double[] _ditch;

        private static readonly Dictionary<Plan, CoastPlace> Made = new Dictionary<Plan, CoastPlace>();

        /// <summary>Whether <paramref name="key"/>'s stage is one of these coasts.</summary>
        public static bool Has(string key) => key == "hospitallerFort" || key == "coastFort" || key == "coastVillage" || key == "dunnottar";

        /// <summary>The coast of a stage's key under a battle card (Rhodes and Malta are fought on the one key; no card: Malta), made once; null for any other place.</summary>
        public static CoastPlace For(string key, string card)
        {
            if (!Has(key)) return null;
            // (12-25: a story played at Dunnottar brings its own coast, the rock its ground stands on, and none of the battle's ruins)
            // (the story is played under a coastal fort's key, whose hours, weathers and sea are the shared ones: the battle's Dunnottar is a stage of its own look, with no night)
            if (StoryCoast != null)
            {
                if (_own == null || _own.Coast != StoryCoast) _own = new CoastPlace(key, Plan.Dunnottar, StoryCoast);
                return _own;
            }
            Plan plan = key == "coastFort" ? Plan.Zeelandia : key == "coastVillage" ? Plan.Village : key == "dunnottar" ? Plan.Dunnottar : card == "rhodes" ? Plan.Rhodes : Plan.Malta;
            if (!Made.TryGetValue(plan, out CoastPlace made)) Made[plan] = made = new CoastPlace(key, plan);
            return made;
        }

        /// <summary>
        /// A story's own coast (Unity's frame), set by the story's host while its night is played and null otherwise, whichever coast's key it is played under: the land
        /// its ground stands on in place of the battle's clifftop, with nothing of the battle's built on it (the story draws its own castle).
        /// </summary>
        public static CoastGround StoryCoast;
        private static CoastPlace _own;
        private readonly bool _bare;

        public CoastPlace(string key, Plan plan, CoastGround own = null) : base(key)
        {
            What = plan;
            _bare = own != null;
            Coast = own ?? Shape(plan);
            if (plan == Plan.Malta || plan == Plan.Rhodes) _ditch = new double[] { Face - 0.2, Face + 11, 14, 2.4 };
            FocusX = 0;
            FocusHalfX = plan == Plan.Dunnottar ? 40 : 15;
            FocusHalfZ = plan == Plan.Dunnottar ? 40 : 10;
        }

        /// <summary>The curtain's face and thickness (web hospitaller.js HOSPITALLER_PLAN line, thick), where the breach's stubs stand to (the floor's margin, a metre past the sim's own: PlaceWorks draws them on to here), and the wall's whole height (rise).</summary>
        public const double Face = -3.5, Deep = 3.6, Open = 12, Rise = 8.5;

        private static double[] V(double x, double z) => new double[] { x, z };

        /// <summary>Malta's low wall along the north water, its <paramref name="k"/>th length of four (its face, side 2, to the water).</summary>
        private static double[][] LowWall(int k) => new double[][] { V(-28 - 12 * k, 39.6), V(-16 - 12 * k, 39.6), V(-16 - 12 * k, 42), V(-28 - 12 * k, 42) };

        /// <summary>The coasts. Rings go round with the water on their right (Unity x to the right, z up the page).</summary>
        private static CoastGround Shape(Plan plan)
        {
            if (plan == Plan.Malta || plan == Plan.Rhodes)
            {
                // (the spur: 41 m to the north water, 60 to the south, bending away south to the mainland, so that who looks out from the breach along the fight has the harbour's mouth
                // before him past the enemy's guns; across the north harbour a long bare ridge, across the south one a town under its castle)
                return new CoastGround(CoastGround.Kind.Rock, -3)
                    .Add(new double[][] { V(6000, -900), V(1200, -430), V(520, -210), V(300, -120), V(190, -56), V(132, -14), V(102, 16), V(72, 34), V(42, 42), V(20, 41), V(0, 41), V(-20, 43), V(-44, 47), V(-66, 45), V(-86, 34), V(-98, 14), V(-99, -10),
                        V(-91, -32), V(-72, -50), V(-46, -60), V(-20, -61), V(6, -60), V(40, -65), V(90, -88), V(150, -146), V(240, -240), V(420, -430), V(900, -900), V(6000, -2600) }, 0, 0, 0.42, 7)
                    .Add(new double[][] { V(-900, 300), V(-420, 270), V(-160, 300), V(60, 326), V(190, 340), V(262, 420), V(230, 620), V(100, 1000), V(-900, 1000) }, 34, 190, 0.35, 11)
                    .Add(new double[][] { V(-700, -1000), V(60, -1000), V(50, -520), V(30, -340), V(-40, -262), V(-150, -296), V(-340, -380) }, 24, 150, 0.35, 13);
            }
            if (plan == Plan.Zeelandia)
                // (the sand spit between the open sea and the lagoon, the fort at its west end)
                return new CoastGround(CoastGround.Kind.Sand, -1.7)
                    .Add(new double[][] { V(6000, -500), V(700, -190), V(420, -150), V(260, -84), V(180, -32), V(130, 6), V(90, 34), V(48, 46), V(0, 43), V(-50, 46), V(-100, 50), V(-150, 40), V(-178, 10), V(-166, -28), V(-110, -48), V(-50, -47), V(0, -46), V(60, -52),
                        V(140, -84), V(240, -150), V(420, -260), V(700, -420), V(6000, -1400) }, 0, 0, 0.16, 17)
                    .Add(new double[][] { V(-900, -900), V(500, -900), V(300, -520), V(-100, -430), V(-500, -470) }, 6, 120, 0.2, 19);
            if (plan == Plan.Village)
                return new CoastGround(CoastGround.Kind.Sand, -1.6)
                    .Add(new double[][] { V(3000, -700), V(700, -330), V(330, -190), V(210, -90), V(150, -18), V(104, 26), V(56, 44), V(0, 41), V(-60, 45), V(-130, 66), V(-260, 60), V(-520, 130), V(-3000, 420), V(-3000, -3000), V(3000, -3000) }, 0, 0, 0.18, 23)
                    .Add(new double[][] { V(120, 330), V(210, 316), V(300, 350), V(280, 420), V(170, 430) }, 46, 60, 0.4, 29)
                    .Add(new double[][] { V(-330, 520), V(-190, 480), V(-60, 520), V(-120, 640), V(-300, 640) }, 74, 90, 0.4, 31)
                    .Add(new double[][] { V(-46, 214), V(-28, 208), V(-18, 226), V(-36, 238) }, 11, 14, 0.5, 37);
            // (Dunnottar: the mainland's clifftop, the castle's rock across its cleft, a low saddle between, two stacks)
            return new CoastGround(CoastGround.Kind.Cliff, -30)
                .Add(new double[][] { V(3000, 520), V(500, 176), V(200, 116), V(90, 88), V(30, 74), V(-30, 76), V(-90, 86), V(-200, 136), V(-600, 310), V(-3000, 900), V(-3000, -3000), V(3000, -3000) }, 0, 0, 0.4, 41)
                .Add(new double[][] { V(-34, 146), V(0, 138), V(44, 140), V(80, 152), V(94, 182), V(90, 220), V(60, 246), V(14, 252), V(-30, 240), V(-52, 212), V(-54, 176) }, -2, 9, 0.35, 43)
                .Add(new double[][] { V(-16, 78), V(12, 78), V(16, 140), V(-22, 144) }, -19, 9, 0.3, 47)
                .Add(new double[][] { V(116, 160), V(130, 158), V(136, 172), V(122, 178) }, -9, 5, 0.3, 53)
                .Add(new double[][] { V(-92, 160), V(-80, 156), V(-74, 170), V(-88, 176) }, -14, 5, 0.3, 59);
        }

        public override double GroundAt(double x, double z)
        {
            double h = Coast.At(x, z);
            if (_ditch == null || Math.Abs(z) < _ditch[2] || z > 34 || z < -34 || x < _ditch[0] - 1 || x > _ditch[1] + 1) return h;
            // (dug square on the wall's side, its ends sloping up to the fought ground and to the shore)
            double across = Math.Min(1, Math.Min(x - _ditch[0] + 1, _ditch[1] + 1 - x)), along = Math.Min(1, Math.Min(Math.Abs(z) - _ditch[2], 34 - Math.Abs(z)) / 4);
            // (never down to the water: a dry ditch)
            return Math.Min(h, Math.Max(Coast.Sea + 0.7, h - _ditch[3] * across * along));
        }

        /// <summary>Where the landscape's hills, woods and rocks give way (1: wholly).</summary>
        public double Held(double x, double z) => Coast.Held(x, z, What == Plan.Village ? 95 : What == Plan.Dunnottar ? 90 : 230, What == Plan.Village ? 60 : 160);

        /// <summary>How bare (0..1) the ground is: the shore, and the trodden earth of the breach and the works before it.</summary>
        public double Bare(double x, double z)
        {
            double shore = Coast.Bare(x, z, What == Plan.Dunnottar ? 6 : What == Plan.Village || What == Plan.Zeelandia ? 40 : 14);
            double fought = What == Plan.Dunnottar ? 0 : 0.75 * (1 - PlaceLandscape.Smooth((Math.Sqrt(x * x / 9 + z * z) - 12) / 9));
            if (What == Plan.Village)
            {
                // (pass 3: the village stood on the dry role's cracked olive floor, the beach a pale band along a straight line. It stands on sand: bare to 70 m in from
                // the water and thinning over the next 90, the salt grass in islands on it from a few metres above the tide, ragged where they meet the beach)
                double s = CoastGround.Inland(Coast.Lands[0], x, z), sand = 1 - PlaceLandscape.Smooth((s - 70) / 90);
                double islands = PlaceLandscape.Smooth((PlaceRelief.Noise(x / 14, z / 14, 61) + 0.35 * PlaceRelief.Noise(x / 4.5, z / 4.5, 63) - 0.12) / 0.3);
                double above = PlaceLandscape.Smooth((s - 9 - 7 * PlaceRelief.Noise(x / 8, z / 8, 65)) / 10);
                return Math.Max(shore * (1 - above), Math.Max(fought, sand * (1 - 0.85 * islands * above)));
            }
            double town = (What == Plan.Malta || What == Plan.Rhodes) && x < Face ? 0.9 : 0;
            if (What == Plan.Malta || What == Plan.Rhodes)
            {
                // (pass 3: the ground before the wall was one tone. The fought earth worn in patches, thin grass and straw between them; the trodden ways from the
                // besiegers' side to the breach and along the ditch's lip bare to the soil)
                double patch = PlaceLandscape.Smooth(0.5 + 0.9 * PlaceRelief.Noise(x / 16, z / 16, 71) + 0.35 * PlaceRelief.Noise(x / 4, z / 4, 73));
                fought *= 0.5 + 0.5 * patch;
                if (x > Face) fought = Math.Max(fought, Math.Max(Trodden(x, z), 0.35 * patch * (1 - PlaceLandscape.Smooth((Math.Sqrt(x * x + z * z) - 60) / 40))));
            }
            return Math.Max(shore, Math.Max(fought, town * (1 - PlaceLandscape.Smooth((-x - 80) / 12))));
        }

        // (the ways men and carts have worn before the wall: from the camp's side to the breach, two of them, and along the ditch's outer lip)
        private static readonly double[][][] Ways =
        {
            new[] { new double[] { 110, -16 }, new double[] { 70, -4 }, new double[] { 42, 5 }, new double[] { 24, 1 }, new double[] { 9, 0 } },
            new[] { new double[] { 84, 52 }, new double[] { 52, 30 }, new double[] { 30, 12 }, new double[] { 24, 1 } },
            new[] { new double[] { 14, -46 }, new double[] { 12.5, -20 }, new double[] { 13, 0 }, new double[] { 12, 22 }, new double[] { 14.5, 46 } },
        };

        /// <summary>How trodden (0..1) the ground is at (x, z) by the ways before the wall: bare for a pace each side of the line, which wanders, worn out to three.</summary>
        public static double Trodden(double x, double z)
        {
            double best = double.MaxValue;
            foreach (double[][] way in Ways)
                for (int k = 0; k + 1 < way.Length; k++)
                {
                    double ax = way[k][0], az = way[k][1], ux = way[k + 1][0] - ax, uz = way[k + 1][1] - az;
                    double t = Math.Max(0, Math.Min(1, ((x - ax) * ux + (z - az) * uz) / (ux * ux + uz * uz))), dx = x - ax - ux * t, dz = z - az - uz * t;
                    best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
                }
            if (best > 5) return 0;
            best += 0.9 * PlaceRelief.Noise(x / 7, z / 7, 75);
            return 1 - PlaceLandscape.Smooth((Math.Abs(best) - 0.8) / 2.2);
        }

        /// <summary>Where the few real lamps of a night hang (Unity x, y over the ground, z).</summary>
        public double[][] Lamps() =>
            What == Plan.Dunnottar ? new double[0][] : What == Plan.Village ? new double[][] { new double[] { -24, 2.2, -4 }, new double[] { 27, 2.2, 6 }, new double[] { -22, 2.2, 12 } }
            : What == Plan.Zeelandia ? new double[][] { new double[] { -32, 3, 4 }, new double[] { 26, 2, -16 }, new double[] { 22, 2, 16 } }
            : new double[][] { new double[] { -21, 3, 8 }, new double[] { -21, 3, -8 }, new double[] { 24, 2, 0 } };

        // ---- the drawing

        /// <summary>The style a plan is built in.</summary>
        public static FortStyle StyleOf(Plan plan) =>
            plan == Plan.Rhodes ? FortStyle.Rhodes() : plan == Plan.Zeelandia ? FortStyle.Zeelandia() : plan == Plan.Dunnottar ? FortStyle.Dunnottar() : FortStyle.Malta();

        public static Settings Own(double lit = 0) => new Settings { Snow = 0, Lit = lit, Full = 34, Middle = 95, Shadows = 110, Near = 20, Block = 40, Far = 120 };

        private Merge _merge;
        private FortStyle _style;

        private TownMesh Mesh(double x, double z, bool far = false) => _merge.On(x, z, far).Mesh;
        /// <summary>(final) The mesh of the small low things about the fight (rocks, rubble, scrub, the siege's gear): the town's 40 m blocks even where the street's 20 m ones are, a third of the pieces to draw.</summary>
        private TownMesh Coarse(double x, double z) => _merge.On(x, z, false, true).Mesh;
        /// <summary>(final) Where the batteries stand (x0, x1, z0, z1), so nothing is strewn through their gabions and guns.</summary>
        private readonly List<double[]> _batteries = new List<double[]>();
        private bool Gunned(double x, double z) { foreach (double[] b in _batteries) if (x > b[0] && x < b[1] && z > b[2] && z < b[3]) return true; return false; }
        private int Detail(double x, double z) => _merge.Detail(x, z, true);
        /// <summary>The detail of a small thing (a bush, a block of rubble): a house's, not a landmark's.</summary>
        private int Small(double x, double z) => _merge.Detail(x, z);
        private TownFrame Stand(double x, double z, double yaw) => new TownFrame(new P3(x, GroundAt(x, z), z), yaw);

        public override List<Block> Build(Settings set = null, Item only = null)
        {
            set = set ?? Own();
            _merge = new Merge(this, set);
            _batteries.Clear(); _bodies.Clear(); _bodyMeshes.Clear();
            _style = StyleOf(What).Copy();
            _style.Lit = set.Lit;
            if (!_bare) Shoreline();   // (a story brings its own rock down into the sea: ScotsCrag)
            if (What == Plan.Malta) Malta();
            else if (What == Plan.Rhodes) Rhodes();
            else if (What == Plan.Zeelandia) Zeelandia();
            else if (What == Plan.Village) Village();
            else if (!_bare) Dunnottar();
            List<Block> made = _merge.Blocks();
            _merge = null;
            return made;
        }

        // ---- the walls

        private void Body(double[][] ring, double top, int bare = 0, bool far = false)
        {
            double x = 0, z = 0;
            for (int k = 0; k < ring.Length; k++) { x += ring[k][0] / ring.Length; z += ring[k][1] / ring.Length; }
            TownMesh m = Mesh(x, z, far);
            FortKit.Body(m, ring, top, GroundAt, _style, far ? 0 : Detail(x, z), bare, true, Coast.Sea + 0.9);
            if (!far) { Skirt(ring, top, bare); _bodies.Add(ring); _bodyMeshes.Add(m); }
        }

        private readonly List<double[][]> _bodies = new List<double[][]>();
        private readonly List<TownMesh> _bodyMeshes = new List<TownMesh>();

        /// <summary>
        /// (final) The block of the body a thing at (x, z) stands on (a sentry box at a bastion's corner, a gun on its platform, a flag), else the ground's own there:
        /// when the view hides a bastion what stands on it goes with it (PlaceKit.ClearView), and a box whose block was the town's coarse one hung in the air.
        /// </summary>
        private TownMesh Atop(double x, double z)
        {
            for (int b = _bodies.Count - 1; b >= 0; b--)
            {
                double[][] ring = _bodies[b];
                bool inside = false;
                double nearest = 1e9;
                for (int k = 0, j = ring.Length - 1; k < ring.Length; j = k++)
                {
                    if ((ring[k][1] > z) != (ring[j][1] > z) && x < (ring[j][0] - ring[k][0]) * (z - ring[k][1]) / (ring[j][1] - ring[k][1]) + ring[k][0]) inside = !inside;
                    double ex = ring[j][0] - ring[k][0], ez = ring[j][1] - ring[k][1], t = Math.Max(0, Math.Min(1, ((x - ring[k][0]) * ex + (z - ring[k][1]) * ez) / Math.Max(1e-9, ex * ex + ez * ez)));
                    double px = ring[k][0] + ex * t - x, pz = ring[k][1] + ez * t - z;
                    nearest = Math.Min(nearest, Math.Sqrt(px * px + pz * pz));
                }
                if (inside || nearest < 2.5) return _bodyMeshes[b];
            }
            return Mesh(x, z);
        }

        /// <summary>
        /// Where a wall stands at the water (12-23, the owner's sunny fort over its rocks): the rock it is built on, rounded lumps along its foot and on down into the sea, black-green with
        /// weed where the sea works and dark and wet over that, so the wall grows out of rock and not out of a slope's edge. Only the dressed sides whose water is within 12 m; rock shores only.
        /// </summary>
        private void Skirt(double[][] ring, double top, int bare)
        {
            if (Coast.Shore != CoastGround.Kind.Rock) return;
            int n = ring.Length;
            double low = 1e9, sea = Coast.Sea;
            for (int k = 0; k < n; k++) low = Math.Min(low, GroundAt(ring[k][0], ring[k][1]));
            // (the battered foot's reach past the head's outline, as FortKit.Body leans it)
            double reach = _style.Batter * (top - low + 0.8) + _style.FootOut;
            for (int k = 0; k < n; k++)
            {
                if ((bare >> k & 1) != 0) continue;
                int j = (k + 1) % n;
                double ax = ring[k][0], az = ring[k][1], dx = ring[j][0] - ax, dz = ring[j][1] - az, length = Math.Sqrt(dx * dx + dz * dz);
                if (length < 1) continue;
                double nx = dz / length, nz = -dx / length, ux = dx / length, uz = dz / length;
                int steps = (int)Math.Ceiling(length / 2.6);
                for (int i = 0; i < steps; i++)
                {
                    double t = (i + 0.15 + 0.7 * TownMesh.Hash(k, i, 161)) / steps, px = ax + dx * t + nx * reach, pz = az + dz * t + nz * reach;
                    if (GroundAt(px, pz) > sea + 0.2 && GroundAt(px + nx * 12, pz + nz * 12) > sea + 0.2) continue;
                    TownMesh m = Coarse(px, pz);
                    int detail = Small(px, pz);
                    double o = -0.4;
                    for (int s = 0; s < 4; s++)
                    {
                        // (the shore's own bedded rock (FortKit.ShoreRock), its notch and weed where the sea reaches)
                        double side = 0.8 * (TownMesh.Hash(k * 31 + i, s, 162) - 0.5), x = px + nx * o + ux * side, z = pz + nz * o + uz * side, g = GroundAt(x, z);
                        if (g < sea - 1.4) break;
                        double size = (0.8 + 0.6 * TownMesh.Hash(k * 31 + i, s, 163)) * (s == 0 ? 1.2 : 1);
                        FortKit.ShoreRock(m, x, Math.Max(g, sea - 0.55) + size * 0.05, z, size, sea, "shorerock", detail, k * 131 + i * 7 + s);
                        o += 2.0 + 1.0 * TownMesh.Hash(k * 31 + i, s, 165);
                    }
                }
            }
        }

        /// <summary>The curtain between two z's, its face to the ditch (+x), its parapet on that side only; in lengths, so a length between the lens and the fight can be hidden alone.</summary>
        private void Curtain(double z0, double z1, double top)
        {
            int n = Math.Max(1, (int)Math.Round((z1 - z0) / 12));
            for (int k = 0; k < n; k++)
            {
                double a = z0 + (z1 - z0) * k / n, b = z0 + (z1 - z0) * (k + 1) / n;
                Body(new double[][] { V(Face - Deep, a), V(Face, a), V(Face, b), V(Face - Deep, b) }, top, 13);
            }
        }

        /// <summary>Both ends of the curtain broken down to the breach's stubs, and the counterscarp's revetment across the ditch.</summary>
        private void BrokenFront(double north, double south)
        {
            FortKit.BrokenEnd(Mesh(Face, Open + 2), Face, Deep, Open, Open + 4.5, 4.5, Rise, GroundAt, _style, 2, 3);
            FortKit.BrokenEnd(Mesh(Face, -Open - 2), Face, Deep, -Open, -Open - 4.5, 4.5, Rise, GroundAt, _style, 2, 5);
            Curtain(Open + 4.5, north, Rise);
            Curtain(south, -Open - 4.5, Rise);
            double x = _ditch[1] + 0.6;
            Body(new double[][] { V(x, 33), V(x, 17.5), V(x + 0.7, 17.5), V(x + 0.7, 33) }, 0.35, 15);
            Body(new double[][] { V(x, -17.5), V(x, -33), V(x + 0.7, -33), V(x + 0.7, -17.5) }, 0.35, 15);
        }

        /// <summary>A round tower: a drum on a wider foot, a second cordon round its waist, its crown on corbels.</summary>
        private void Drum(double x, double z, double radius, double top)
        {
            int detail = Detail(x, z);
            double[][] ring = FortKit.Round(x, z, radius, detail >= 2 ? 16 : 10, 0.2);
            TownMesh m = Mesh(x, z);
            FortKit.Body(m, ring, top, GroundAt, _style, detail, 65535, true, Coast.Sea + 0.9);
            FortKit.Machicolation(m, ring, top, _style, detail);
            Skirt(ring, top, 0);
        }

        // ---- the towns behind them

        /// <summary>Stone houses in rows over a rectangle, fronts to the lanes between them, leaving out what <paramref name="keep"/> (rectangles x0, x1, z0, z1) holds and all within 9 m of the water.</summary>
        private void Rows(double x0, double x1, double z0, double z1, double[][] keep, int seed)
        {
            int row = 0;
            for (double z = z0; z < z1; z += row % 2 == 0 ? 9.5 : 13, row++)
            {
                double x = x0 + 4 * TownMesh.Hash(row, 1, seed);
                for (int k = 0; x < x1; k++)
                {
                    double w = 6.5 + 4 * TownMesh.Hash(k, row, seed), d = 8 + 1.2 * TownMesh.Hash(k, row, seed + 1), at = x + w / 2;
                    x += w + (TownMesh.Hash(k, row, seed + 2) < 0.2 ? 2.4 : 0.02);
                    bool free = CoastGround.Inland(Coast.Lands[0], at, z) > 11;
                    for (int q = 0; q < keep.Length && free; q++) free = at + w / 2 < keep[q][0] || at - w / 2 > keep[q][1] || z + d / 2 < keep[q][2] || z - d / 2 > keep[q][3];
                    if (!free) continue;
                    FortKit.House(Mesh(at, z), Stand(at, z, row % 2 == 0 ? 180 : 0), w, d, 2 + (TownMesh.Hash(k, row, seed + 3) < 0.4 ? 1 : 0), _style, Detail(at, z), seed + row * 31 + k, 1.6);
                }
            }
        }

        /// <summary>
        /// A town across the water in tiers (12-23, the owner's harbour and far-fort pictures) on land <paramref name="land"/>, whose shore faces +z, over Unity x from <paramref name="x0"/>
        /// to <paramref name="x1"/>: a low wall on a rock foot along the water, then <paramref name="rows"/> rows of pale flat-roofed houses stepping up the slope behind it, each row behind
        /// a terrace wall of its own, their fronts to the water, some with a room on the roof; two modest churches among them, windmills on the ridge. Leaves <paramref name="keep"/> (x, z,
        /// radius; null: nothing) clear. Far blocks at a skyline's detail; doors and windows on the two nearer rows only.
        /// </summary>
        private void Tiers(int land, double x0, double x1, int rows, double[] keep, int seed, int way = 1)
        {
            // (pass 2, way: 1 a shore that faces +z, -1 one that faces -z (the land north of the harbour, a bare dune in every view across the water); s: a step up the slope is -s in z)
            double s = way, face = way > 0 ? 0 : 180, edge = way > 0 ? l0(land).Z1 + 1 : l0(land).Z0 - 1;
            var l = Coast.Lands[land];
            double sea = Coast.Sea;
            // (the churches first, so the houses leave their ground)
            var kept = new List<double[]>();
            if (keep != null) kept.Add(keep);
            for (int c = 0; c < 2; c++)
            {
                double cx = x0 + (x1 - x0) * (c == 0 ? 0.3 : 0.7) + 8 * TownMesh.Hash(c, 1, seed), cz = Inward(land, cx, edge, c == 0 ? 24 : 15, way);
                if (cz > 1e8 || Inside(kept, cx, cz, 4)) continue;
                double g = GroundAt(cx, cz);
                FortKit.Chapel(Mesh(cx, cz, true), new TownFrame(new P3(cx, g, cz), face + 6 * (TownMesh.Hash(c, 2, seed) - 0.5)), 9, 15, 8, c == 0, _style, 0);
                kept.Add(new double[] { cx, cz - s * 8, 12 });
            }
            int column = 0;
            for (double x = x0; x < x1; column++)
            {
                double w = 5.5 + 6 * TownMesh.Hash(column, 1, seed), start = x, at = x + w / 2;
                x += w + (TownMesh.Hash(column, 3, seed) < 0.22 ? 2 + 5 * TownMesh.Hash(column, 4, seed) : 0.5);
                // the wall along the water, on its rock
                double shore = Inward(land, at, edge, 2.5, way);
                if (shore > 1e8) continue;
                double gw = GroundAt(at, shore);
                TownMesh m = Mesh(at, shore, true);
                if (!Inside(kept, at, shore, 0))
                {
                    m.Box(_style.Wall, new TownFrame(new P3((start + x) / 2, 0, shore), 0), -(x - start) / 2, (x - start) / 2, sea - 1.2, Math.Max(gw, sea + 0.8) + 1.4, -0.7, 0.7, 0.7);
                    FortKit.Slab(m, "shorerock", at, shore + s * 1.8, sea - 1.6, sea + 0.25, (x - start) * 0.6, 1.7, 0, 5, seed + column, 0.5, FortKit.WeedTone);
                    FortKit.Slab(m, "shorerock", at + 0.6, shore + s * 1.4, sea + 0.2, sea + 0.75, (x - start) * 0.62, 1.6, 5, 5, seed + column + 1, 0.6);
                }
                // the rows up the slope
                double front = shore;
                for (int r = 0; r < rows; r++)
                {
                    double d = 6 + 3 * TownMesh.Hash(column, r + 20, seed), fz = Inward(land, at, front, 6 + r * (8 + 2.5 * TownMesh.Hash(column, r + 10, seed)), way);
                    if (fz > 1e8) break;
                    front = fz - s * d;
                    double g0 = GroundAt(at, fz);
                    if (g0 < sea + 0.6 || Inside(kept, at, fz - s * d / 2, w / 2)) continue;
                    m = Mesh(at, fz, true);
                    var f = new TownFrame(new P3(at, g0, fz - s * d / 2), face + 6 * (TownMesh.Hash(column, r + 50, seed) - 0.5));
                    int floors = 1 + (TownMesh.Hash(column, r + 30, seed) < 0.6 ? 1 : 0) + (TownMesh.Hash(column, r + 40, seed) < 0.15 ? 1 : 0);
                    double high = 3.1 * floors + 0.4, hw = w / 2 - 0.2;
                    string wall = TownMesh.Hash(column, r + 60, seed) < 0.3 ? _style.Trim : _style.Wall;
                    m.Box(wall, f, -hw, hw, -1.5, high, -d / 2, d / 2, 0.7);
                    m.Box(_style.Trim, f, -hw - 0.08, hw + 0.08, high, high + 0.45, -d / 2 - 0.08, d / 2 + 0.08, 0.9);
                    if (TownMesh.Hash(column, r + 70, seed) < 0.3) m.Box(wall, f, -hw * 0.6, hw * 0.1, high + 0.45, high + 2.8, -d * 0.4, -d * 0.05, 0.85);
                    if (r > 0) m.Box(_style.Wall, f, -hw - 0.3, hw + 0.3, -2.6, 0.9, d / 2 + 0.9, d / 2 + 1.5, 0.7);
                    if (r >= 2) continue;
                    // (the nearer rows' door and windows, dark in the pale fronts)
                    double door = (TownMesh.Hash(column, r + 80, seed) - 0.5) * (hw - 1);
                    m.Quad("dark", f.P(door - 0.55, 0, d / 2 + 0.03), f.P(door + 0.55, 0, d / 2 + 0.03), f.P(door + 0.55, 2.2, d / 2 + 0.03), f.P(door - 0.55, 2.2, d / 2 + 0.03), f.Way(0, 0, 1));
                    for (int k = 1; k <= floors; k++)
                        foreach (double wx in new double[] { -hw * 0.5, hw * 0.5 })
                        {
                            double y = 3.1 * (k - 1) + (k == 1 ? 1.2 : 0.8);
                            if (k == 1 && Math.Abs(wx - door) < 1.4) continue;
                            m.Quad("dark", f.P(wx - 0.4, y, d / 2 + 0.03), f.P(wx + 0.4, y, d / 2 + 0.03), f.P(wx + 0.4, y + 1.3, d / 2 + 0.03), f.P(wx - 0.4, y + 1.3, d / 2 + 0.03), f.Way(0, 0, 1));
                        }
                }
                // (pass 2: over the town the hill in terraces: dry-stone walls along the slope, a field's strip behind each, a carob here and there)
                for (int t = 0; t < 5; t++)
                {
                    double tz = Inward(land, at, front, 6 + rows * 9 + t * (11 + 5 * TownMesh.Hash(column / 3, t + 90, seed)), way);
                    if (tz > 1e8) break;
                    double gt = GroundAt(at, tz);
                    if (gt < sea + 2 || Inside(kept, at, tz, 3)) continue;
                    m = Mesh(at, tz, true);
                    m.Box(_style.Foot, new TownFrame(new P3((start + x) / 2, 0, tz), 0), -(x - start) / 2 - 0.3, (x - start) / 2 + 0.3, gt - 2.2, gt + 0.7, -0.5, 0.5, 0.75);
                    if (TownMesh.Hash(column, t + 95, seed) < 0.16) FortKit.FieldTree(m, at, GroundAt(at, tz - s * 4), tz - s * 4, 3.5 + 2 * TownMesh.Hash(column, t + 96, seed), 0, seed + column * 7 + t);
                }
            }
            // (the windmills on the ridge, their sails to the sea wind)
            for (int k = 0; k < 3; k++)
            {
                double mx = x0 + (x1 - x0) * (0.15 + 0.34 * k) + 10 * TownMesh.Hash(k, 5, seed), mz = Inward(land, mx, edge, 72 + 26 * TownMesh.Hash(k, 6, seed), way);
                if (mz > 1e8 || Inside(kept, mx, mz, 4)) continue;
                double g = GroundAt(mx, mz);
                if (g < sea + 6) continue;
                FortKit.Windmill(Mesh(mx, mz, true), new TownFrame(new P3(mx, g, mz), 30 * (TownMesh.Hash(k, 7, seed) - 0.5)), 8.5, _style, 0);
            }
        }

        /// <summary>The first z (stepping -z from <paramref name="z"/>; <paramref name="way"/> -1: +z) at which (x, z) lies <paramref name="want"/> m inside land <paramref name="land"/>'s shore; past 1e8 if none before its far side.</summary>
        private double Inward(int land, double x, double z, double want, int way = 1)
        {
            var l = Coast.Lands[land];
            if (way < 0) { for (double at = z; at < l.Z1; at += 1.5) if (CoastGround.Inland(l, x, at) >= want) return at; return 1e9; }
            for (double at = z; at > l.Z0; at -= 1.5) if (CoastGround.Inland(l, x, at) >= want) return at;
            return 1e9;
        }

        private CoastGround.Land l0(int land) => Coast.Lands[land];

        /// <summary>Whether (x, z) lies within <paramref name="spare"/> m of one of the circles (x, z, radius) <paramref name="kept"/>.</summary>
        private static bool Inside(List<double[]> kept, double x, double z, double spare)
        {
            foreach (double[] c in kept) if ((x - c[0]) * (x - c[0]) + (z - c[1]) * (z - c[1]) < (c[2] + spare) * (c[2] + spare)) return true;
            return false;
        }

        /// <summary>The besiegers' battery on the neck: gabions in a line with guns run out between them, more in a second line behind.</summary>
        private void Battery(double x, double z0, double z1, double yaw)
        {
            int k = 0;
            _batteries.Add(new double[] { x - 2.6, x + 3.4, z0 - 1.2, z1 + 1.5 });
            for (double z = z0; z <= z1; z += 1.25, k++)
            {
                double at = x + 0.6 * Math.Sin(z * 0.35), y = GroundAt(at, z);
                if (k % 7 == 3) { FortKit.Cannon(Mesh(at, z), new TownFrame(new P3(at + 0.8 * Math.Sign(-yaw), GroundAt(at, z), z), yaw), 2.8, Detail(at, z)); continue; }
                FortKit.Gabion(Coarse(at, z), at, y, z, 1.1, Detail(at, z));
                if (k % 7 != 2 && k % 7 != 4) FortKit.Gabion(Coarse(at, z), at + 1.15, y, z + 0.3, 1.0, Detail(at, z));
            }
        }

        // ---- the country before the walls and behind them (12-23)

        /// <summary>Whether (x, z) lies on the floor, its margin (2 m: EnvLie.Margin) or within <paramref name="spare"/> m of them.</summary>
        private bool OnFloor(double x, double z, double spare) => Math.Abs(x - FocusX) < FocusHalfX + 2 + spare && Math.Abs(z) < FocusHalfZ + 2 + spare;

        /// <summary>Whether the plan's own walls, houses and town stand at (x, z), so nothing is strewn there (the ditch before the curtain is open ground).</summary>
        private bool Built(double x, double z)
        {
            if (What == Plan.Zeelandia) return x < -28 || (x > 18 && z < -20);
            bool ditch = x > -3 && x < 7.5 && Math.Abs(z) > 14 && Math.Abs(z) < 31;
            return x < 17 && !ditch;
        }

        /// <summary>
        /// The ground before the land front (12-23): never a bare sheet, all of it at least 3 m outside the floor and its margin, and low where the cameras look over it at the fight. Rubble
        /// and fallen blocks thickest by the breach and in the ditch, dry scrub and thistles toward both shores; and where the besiegers have <paramref name="works"/> (Malta, Rhodes): gabions in
        /// a broken line, a sap zigzagging up from the camp with its spoil bank thrown up toward the walls and fascines on it, mantlets and stacked shot by the guns, stakes on the flanks, and
        /// the camp's plain conical tents far back.
        /// </summary>
        private void Siege(bool works, int seed)
        {
            var land = Coast.Lands[0];
            // the rubble
            int blocks = works ? 170 : 60;
            for (int i = 0; i < blocks; i++)
            {
                double h = TownMesh.Hash(i, 1, seed), u = TownMesh.Hash(i, 2, seed), v = TownMesh.Hash(i, 3, seed), x, z, size;
                if (works && h < 0.45) { x = 20 + 14 * Math.Pow(u, 1.5); z = (2 * v - 1) * 15; size = 0.3 + 0.6 * TownMesh.Hash(i, 4, seed); }
                else if (works && h < 0.75) { x = -2.6 + 9.6 * u; z = (TownMesh.Hash(i, 5, seed) < 0.5 ? -1 : 1) * (15 + 15 * v); size = 0.3 + 0.7 * TownMesh.Hash(i, 4, seed); }
                else { x = -40 + 100 * u; z = (2 * v - 1) * 40; size = 0.25 + 0.4 * TownMesh.Hash(i, 4, seed); }
                if (OnFloor(x, z, 3.8) || Built(x, z) || Gunned(x, z) || CoastGround.Inland(land, x, z) < 2) continue;
                FortKit.Block(Coarse(x, z), x, GroundAt(x, z), z, size, _style.Wall, seed * 7 + i);
            }
            // (pass 2: small stones strewn over the open ground before the wall, in drifts: the sheet between the rubble and the works lay bare)
            for (int i = 0; i < (works ? 150 : 60); i++)
            {
                double cx = -30 + 90 * TownMesh.Hash(i / 5, 21, seed), cz = -44 + 88 * TownMesh.Hash(i / 5, 22, seed);
                double x = cx + 7 * (TownMesh.Hash(i, 23, seed) - 0.5), z = cz + 7 * (TownMesh.Hash(i, 24, seed) - 0.5);
                if (OnFloor(x, z, 3.8) || Built(x, z) || Gunned(x, z) || CoastGround.Inland(land, x, z) < 2) continue;
                FortKit.Block(Coarse(x, z), x, GroundAt(x, z), z, 0.1 + 0.22 * TownMesh.Hash(i, 25, seed), _style.Foot, seed * 11 + i);
            }
            // the scrub and the thistles, thickest toward the shores
            int bushes = works ? 170 : 90;
            for (int i = 0; i < bushes; i++)
            {
                double x = (works ? 18 : -30) + (works ? 92 : 100) * TownMesh.Hash(i, 11, seed), z = -90 + 135 * TownMesh.Hash(i, 12, seed), s = CoastGround.Inland(land, x, z);
                if (s < 2.5 || (s > 24 && TownMesh.Hash(i, 13, seed) > 0.12) || OnFloor(x, z, 3.8) || Built(x, z) || Gunned(x, z)) continue;
                double g = GroundAt(x, z), size = 0.3 + 0.55 * TownMesh.Hash(i, 14, seed);
                // (past the near ground in the far town's big blocks: a bush throws no shadow worth a renderer of its own)
                TownMesh m = Out(x, z) > 34 ? Mesh(x, z, true) : Coarse(x, z);
                int detail = Small(x, z);
                FortKit.Bush(m, x, g, z, size, TownMesh.Hash(i, 15, seed) < 0.6 ? "scrub" : "dryscrub", detail, seed + i);
                if (detail < 2) continue;
                for (int k = 0; k < 2; k++)
                {
                    double a = 2 * Math.PI * TownMesh.Hash(i, k + 16, seed), r = size + 0.3 + 0.5 * TownMesh.Hash(i, k + 18, seed);
                    if (OnFloor(x + Math.Cos(a) * r, z + Math.Sin(a) * r, 3.6)) continue;
                    FortKit.Tuft(m, x + Math.Cos(a) * r, GroundAt(x + Math.Cos(a) * r, z + Math.Sin(a) * r), z + Math.Sin(a) * r, 0, 0, 0.5 + 0.4 * TownMesh.Hash(i, k + 20, seed), "dryscrub", seed + i * 3 + k);
                }
            }
            if (!works) return;
            // the gabions of the second parallel, in a broken line
            int n = 0;
            for (double z = -26; z <= 22; z += 1.3, n++)
            {
                if (TownMesh.Hash((int)Math.Floor((z + 30) / 6), 1, seed + 1) < 0.3 || TownMesh.Hash(n, 2, seed + 1) < 0.12) continue;
                double x = 45 + 0.5 * Math.Sin(z * 0.4);
                FortKit.Gabion(Coarse(x, z), x, GroundAt(x, z), z, 1.05, Small(x, z));
            }
            // the sap: its trodden floor, its spoil bank to the walls' side with fascines on it, gabions at each turn
            double[][] sap = new double[][] { V(48, -2), V(57, 10), V(67, -3), V(77, 9), V(88, -4), V(100, 7) };
            for (int s = 0; s + 1 < sap.Length; s++)
            {
                double ax = sap[s][0], az = sap[s][1], dx = sap[s + 1][0] - ax, dz = sap[s + 1][1] - az, length = Math.Sqrt(dx * dx + dz * dz), ux = dx / length, uz = dz / length;
                double nx = uz, nz = -ux;
                if (nx > 0) { nx = -nx; nz = -nz; }
                double yaw = Math.Atan2(ux, uz) * 180 / Math.PI, mx = ax + dx / 2, mz = az + dz / 2;
                TownMesh m = Coarse(mx, mz);
                int detail = Small(mx, mz);
                double bx = ax - nx * 0.6, bz = az - nz * 0.6, cx = ax + nx * 0.6, cz = az + nz * 0.6;
                m.Quad("spoil", new P3(bx, GroundAt(bx, bz) + 0.04, bz), new P3(bx + dx, GroundAt(bx + dx, bz + dz) + 0.04, bz + dz), new P3(cx + dx, GroundAt(cx + dx, cz + dz) + 0.04, cz + dz), new P3(cx, GroundAt(cx, cz) + 0.04, cz), P3.Up, 0.8, 0.8, ax, az);
                int lumps = (int)Math.Ceiling(length / 2.1);
                for (int i = 0; i < lumps; i++)
                {
                    double t = (i + 0.5) / lumps, px = ax + dx * t + nx * 1.7, pz = az + dz * t + nz * 1.7;
                    m.Lump("spoil", new P3(px, GroundAt(px, pz) + 0.05, pz), new P3(1.0 + 0.2 * TownMesh.Hash(s, i, seed + 2), 0.62, 1.45), yaw, 0.25, 2, s * 17 + i, 0.6, detail >= 2 ? 7 : 5, detail >= 2 ? 3 : 2);
                }
                for (int i = 0; i < 3; i++)
                {
                    double t0 = 0.1 + 0.3 * i, t1 = t0 + 2.8 / length, px = ax + nx * 1.55, pz = az + nz * 1.55;
                    if (t1 > 0.95) break;
                    FortKit.Fascine(m, new P3(px + dx * t0, GroundAt(px + dx * t0, pz + dz * t0) + 0.62, pz + dz * t0), new P3(px + dx * t1, GroundAt(px + dx * t1, pz + dz * t1) + 0.62, pz + dz * t1), detail);
                }
                FortKit.Gabion(m, ax + nx * 1.1 - ux * 0.8, GroundAt(ax + nx * 1.1, az + nz * 1.1), az + nz * 1.1 - uz * 0.8, 1.0, detail);
            }
            // the mantlets before the guns, the shot by them, the stakes on the flanks
            foreach (double z in new double[] { -12.5, -4.5, 3.5, 11.5 })
            {
                double x = 24.5 + 0.4 * Math.Sin(z);
                FortKit.Mantlet(Coarse(x, z), new TownFrame(new P3(x, GroundAt(x, z), z), -90 + 8 * Math.Sin(z * 3)), 2.2, 1.9, Small(x, z));
            }
            foreach (double[] p in new double[][] { V(30.2, -12), V(30.2, -3.3), V(30.2, 5.5), V(36, -21), V(36, -12.3) })
                FortKit.ShotPile(Coarse(p[0], p[1]), p[0], GroundAt(p[0], p[1]), p[1], 0.11, Small(p[0], p[1]));
            for (int i = 0; i < 18; i++)
            {
                double x = 50 + 0.95 * (i % 9) + 0.3 * TownMesh.Hash(i, 1, seed + 3), z = i < 9 ? 24 + 0.6 * TownMesh.Hash(i, 2, seed + 3) : -30 + 0.6 * TownMesh.Hash(i, 2, seed + 3);
                if (CoastGround.Inland(land, x, z) < 3) continue;
                FortKit.Stake(Coarse(x, z), x, GroundAt(x, z), z, -0.6, 0.15 * (TownMesh.Hash(i, 3, seed + 3) - 0.5), 1.6 + 0.4 * TownMesh.Hash(i, 4, seed + 3));
            }
            // the camp, far back: plain conical tents and an awning or two
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 4; r++)
                {
                    double x = 77 + 8.5 * c + 3 * TownMesh.Hash(c, r, seed + 4), z = -58 + 10 * r + 3 * TownMesh.Hash(c, r, seed + 5);
                    if (TownMesh.Hash(c, r, seed + 6) < 0.18 || CoastGround.Inland(land, x, z) < 8) continue;
                    bool pasha = c == 1 && r == 2;
                    FortKit.Tent(Coarse(x, z), x, GroundAt(x, z), z, pasha ? 4.2 : 2.3 + 0.9 * TownMesh.Hash(c, r, seed + 7), pasha ? 6.2 : 4.2 + TownMesh.Hash(c, r, seed + 8), Small(x, z));
                }
            foreach (double[] p in new double[][] { V(84, -15), V(104, -40) })
                if (CoastGround.Inland(land, p[0], p[1]) > 6) FortKit.Awning(Coarse(p[0], p[1]), new TownFrame(new P3(p[0], GroundAt(p[0], p[1]), p[1]), -80), 5, 4, 2.6);
        }

        /// <summary>
        /// The farmland on the landward side (12-23, the owner's rampart picture): small fields in brown and green behind rubble walls on terraces stepping up eastward, an olive or a carob
        /// here and there, a farmhouse or two. Only where the coast's own ground is level and true: the mainland past its shore's slope (CoastGround: 0 there), within the circle where the
        /// landscape's hills give way wholly (CoastPlace.Held: 230 m), and 100 m and more from the floor.
        /// </summary>
        private void Farmland(int seed)
        {
            for (int i = 0; i < 8; i++)
            {
                double xa = 112 + 15 * i, xb = xa + 15, h = 0.05 + 0.5 * i, z0 = 1e9, z1 = -1e9;
                // (the terrace's run along z where its both edges stand on level ground: the mainland's neck is narrow here)
                for (double at = -220; at <= 20; at += 1) if (Level(xa, at) && Level(xb, at)) { z0 = Math.Min(z0, at); z1 = Math.Max(z1, at); }
                double z = z0;
                for (int k = 0; z1 - z > 6; k++)
                {
                    double length = Math.Min(z1 - z, 10 + 9 * TownMesh.Hash(i, k, seed)), za = z, zb = z + length;
                    if (z1 - zb < 6) { zb = z1; length = zb - za; }
                    z = zb;
                    if (!Level(xa, za) || !Level(xb, za) || !Level(xa, zb) || !Level(xb, zb)) continue;
                    double cx = (xa + xb) / 2, cz = (za + zb) / 2, hw = (xb - xa) / 2, hl = length / 2, tone = 0.78 + 0.22 * TownMesh.Hash(i, k, seed + 1);
                    TownMesh m = Mesh(cx, cz, true);
                    var f = new TownFrame(new P3(cx, 0, cz), 0);
                    m.Box("rubble", f, -hw, hw, -0.6, h, -hl, hl, 0.75, false, false);
                    m.Quad(TownMesh.Hash(i, k, seed + 2) < 0.45 ? "fieldbrown" : "fieldgreen", new P3(xa, h, za), new P3(xb, h, za), new P3(xb, h, zb), new P3(xa, h, zb), P3.Up, tone, tone * 0.94, xa, za);
                    // (the rubble walls: along the terrace's lip, and between this field and the next)
                    m.Box("rubble", f, -hw - 0.04, -hw + 0.5, h - 0.2, h + 0.75, -hl, hl, 0.8);
                    m.Box("rubble", f, -hw + 0.5, hw, h - 0.2, h + 0.6, -hl - 0.04, -hl + 0.45, 0.8);
                    if (TownMesh.Hash(i, k, seed + 3) < 0.4) FortKit.FieldTree(m, xa + 2.5 + (xb - xa - 5) * TownMesh.Hash(i, k, seed + 4), h, za + 2, 4 + 2.5 * TownMesh.Hash(i, k, seed + 5), 0, i * 41 + k);
                    else if (TownMesh.Hash(i, k, seed + 6) < 0.07) FortKit.House(m, new TownFrame(new P3(cx, h, cz + 1), 270), 8, 6, 1, _style, 0, i * 43 + k, 0.5);
                }
            }
        }

        /// <summary>Whether the coast's own ground is level (0) and true at (x, z): the mainland past its shore's slope, within the landscape's held circle.</summary>
        private bool Level(double x, double z) => Math.Sqrt(x * x + z * z) < 222 && CoastGround.Inland(Coast.Lands[0], x, z) > 22;

        // ---- the shore

        /// <summary>
        /// The water's edge along every shore within 260 m: rock wet and dark to above the reach of the swell (or wet sand), the line of foam where it breaks, a second broken one farther out, and
        /// the shore's own rocks.
        /// </summary>
        private void Shoreline()
        {
            bool sand = Coast.Shore == CoastGround.Kind.Sand;
            string wet = sand ? "wetsand" : Coast.Shore == CoastGround.Kind.Cliff ? "cliffwet" : "shorerock", rock = Coast.Shore == CoastGround.Kind.Cliff ? "cliff" : sand ? "boulder" : "shorerock";
            for (int q = 0; q < Coast.Lands.Count; q++)
            {
                double[][] ring = Coast.Lands[q].Shore;
                double wide = sand ? 6 : 2.6;
                double[][] r0 = FortKit.Outset(ring, 0.7), r1 = FortKit.Outset(ring, -wide * 0.5), r2 = FortKit.Outset(ring, -wide), o0 = FortKit.Outset(ring, 0.1), o1 = FortKit.Outset(ring, 1.1), o2 = FortKit.Outset(ring, sand ? 7 : 3.4), o3 = FortKit.Outset(ring, sand ? 8.2 : 4.2);
                for (int k = 0; k < ring.Length; k++)
                {
                    int j = (k + 1) % ring.Length;
                    double mx = (ring[k][0] + ring[j][0]) / 2, mz = (ring[k][1] + ring[j][1]) / 2, dx = ring[j][0] - ring[k][0], dz = ring[j][1] - ring[k][1], length = Math.Sqrt(dx * dx + dz * dz), out_ = Out(mx, mz);
                    if (out_ > 260 || length < 0.2) continue;
                    bool far = out_ > 140;
                    TownMesh m = far ? Mesh(mx, mz, true) : Coarse(mx, mz);
                    // (seen in the slot: even so the band read as a grey kerb along the beach. Off: the sea's own lace and its thin water wet the sand)
                    if (q == 0 && !far && sand && WetBand)
                    {
                        // (pass 3: the wet sand lay 6 m wide to a ruled line, another colour than the beach. In short lengths, each as far up the beach as the last
                        // wave ran there (1 to 3.6 m), in the beach's own sand, darker)
                        int runs = Math.Max(1, (int)Math.Round(length / 2.5));
                        for (int b = 0; b < runs; b++)
                        {
                            double t0 = b / (double)runs, t1 = (b + 1) / (double)runs;
                            double[] a0 = Mix(r0[k], r0[j], t0), a1 = Mix(r0[k], r0[j], t1), c0 = Mix(r2[k], r2[j], t0), c1 = Mix(r2[k], r2[j], t1);
                            double w0 = (2.3 + 1.3 * PlaceRelief.Noise(a0[0] / 6, a0[1] / 6, 113)) / (wide + 0.7), w1 = (2.3 + 1.3 * PlaceRelief.Noise(a1[0] / 6, a1[1] / 6, 113)) / (wide + 0.7);
                            Laid(m, wet, a0, a1, Mix(a1, c1, w1), Mix(a0, c0, w0), 0.05, 0.7, 0.96);
                        }
                    }
                    else if (q == 0 && !far && !sand && Coast.Shore != CoastGround.Kind.Cliff)
                    {
                        Laid(m, wet, r0[k], r0[j], r1[j], r1[k], 0.06, 0.62, 0.72);
                        Laid(m, wet, r1[k], r1[j], r2[j], r2[k], 0.06, 0.72, 1);
                    }
                    // (the foam in lengths, each its own width, some missing)
                    int bits = Math.Max(1, (int)Math.Round(length / (far ? 9 : 2.2)));
                    for (int b = 0; b < bits; b++)
                    {
                        double t0 = b / (double)bits, t1 = (b + 1) / (double)bits, h0 = TownMesh.Hash(k, b, 101 + q), h1 = TownMesh.Hash(k, b + 1, 101 + q);
                        if (FoamQuads && h0 < 0.86) Foam(m, o0, o1, k, j, t0, t1, 0.35 + 1.1 * h0, 0.35 + 1.1 * h1);
                        if (FoamQuads && h1 < 0.42) Foam(m, o2, o3, k, j, t0, t1, 0.3 + h1, 0.2 + h0 * 0.8);
                    }
                    int rocks = sand ? (TownMesh.Hash(k, 1, 103) < 0.12 ? 2 : 0) : Math.Max(1, (int)Math.Round(length / (far ? 9 : 2.6)));
                    for (int i = 0; i < rocks; i++)
                    {
                        double t = TownMesh.Hash(k, i, 104 + q), off = (TownMesh.Hash(k, i, 105 + q) - 0.3) * 7, size = (sand ? 0.5 : 0.6) + 2.6 * Math.Pow(TownMesh.Hash(k, i, 106 + q), 3) * (0.6 + 0.8 * PlaceRelief.Noise(mx / 14, mz / 14, 108));
                        double x = ring[k][0] + dx * t - dz / length * off, z = ring[k][1] + dz * t + dx / length * off, y = Math.Max(GroundAt(x, z), Coast.Sea - 0.6);
                        if (Coast.Shore == CoastGround.Kind.Cliff) { Crag(m, x, z, dx, dz, size, far, k * 13 + i + q); continue; }
                        FortKit.ShoreRock(m, x, y + size * 0.05, z, size, Coast.Sea, rock, far ? 0 : Detail(x, z), k * 13 + i + q);
                    }
                }
            }
        }

        /// <summary>A strip of the shore laid on the ground as it lies.</summary>
        private void Laid(TownMesh m, string surface, double[] a, double[] b, double[] c, double[] d, double over, double low, double high)
        {
            m.Quad(surface, new P3(a[0], Lie(a) + over, a[1]), new P3(b[0], Lie(b) + over, b[1]), new P3(c[0], Lie(c) + over, c[1]), new P3(d[0], Lie(d) + over, d[1]), P3.Up, low, high, a[0], a[1]);
        }

        public static bool WetBand = false;
        private double Lie(double[] p) => GroundAt(p[0], p[1]);
        private static double[] Mix(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t };

        /// <summary>(final) The shore's foam as laid white strips, as it was before the sea drew its own lace over the thin water (Water.shader _SEA): off.</summary>
        public static bool FoamQuads = false;

        private void Foam(TownMesh m, double[][] inner, double[][] outer, int k, int j, double t0, double t1, double w0, double w1)
        {
            double y = Coast.Sea + 0.07;
            double ax = inner[k][0] + (inner[j][0] - inner[k][0]) * t0, az = inner[k][1] + (inner[j][1] - inner[k][1]) * t0, bx = inner[k][0] + (inner[j][0] - inner[k][0]) * t1, bz = inner[k][1] + (inner[j][1] - inner[k][1]) * t1;
            double cx = outer[k][0] + (outer[j][0] - outer[k][0]) * t1, cz = outer[k][1] + (outer[j][1] - outer[k][1]) * t1, dx = outer[k][0] + (outer[j][0] - outer[k][0]) * t0, dz = outer[k][1] + (outer[j][1] - outer[k][1]) * t0;
            m.Quad("foam", new P3(ax, y, az), new P3(bx, y, bz), new P3(bx + (cx - bx) * w1, y, bz + (cz - bz) * w1), new P3(ax + (dx - ax) * w0, y, az + (dz - az) * w0), P3.Up, 1, 0.85);
        }

        /// <summary>A buttress of a cliff: a tall broken rock standing against its face, from the sea most of the way up.</summary>
        private void Crag(TownMesh m, double x, double z, double dx, double dz, double size, bool far, int seed)
        {
            double top = Math.Max(GroundAt(x + 3, z), Math.Max(GroundAt(x - 3, z), Math.Max(GroundAt(x, z + 3), GroundAt(x, z - 3)))), tall = (top - Coast.Sea) * (0.45 + 0.5 * TownMesh.Hash(seed, 1, 107));
            if (tall < 3) { FortKit.ShoreRock(m, x, Coast.Sea, z, 1 + size, Coast.Sea, "cliff", 0, seed); return; }
            double wide = 2.6 + 2.2 * size;
            m.Lump("cliff", new P3(x, Coast.Sea + tall * 0.3, z), new P3(wide, tall * 0.7, wide * 0.7), Math.Atan2(-dz, dx) * 180 / Math.PI, 0.16, 6, seed, 0.6, far ? 6 : 9, far ? 4 : 6);
        }

        // ---- the plans

        private void Malta()
        {
            TownMesh m;
            BrokenFront(30, -32);
            // the north point's work over the harbour's mouth, the land front's great bastion at the south, the low wall along the north water
            Body(new double[][] { V(-16, 29), V(Face, 29), V(2, 32), V(2.5, 41), V(-6, 47), V(-16, 45) }, Rise, 1);
            Body(new double[][] { V(-12, -54), V(4, -55), V(15, -44), V(6, -32), V(Face, -32), V(-12, -32) }, Rise + 0.6, 16);
            for (int k = 0; k < 4; k++) Body(LowWall(k), 3.6, 11);
            // (12-23: blind arches along its middle, the owner's sunny fort over its rocks)
            for (int k = 1; k < 3; k++) FortKit.Arcade(Mesh(-22 - 12 * k, 41), LowWall(k), 2, 3.6, GroundAt, _style, Detail(-22 - 12 * k, 41), 3);
            FortKit.Gardjola(Atop(2, 40.6), new TownFrame(new P3(2.2, Rise + 1.6, 40.6), 60), _style, 2);
            FortKit.Gardjola(Atop(14, -44), new TownFrame(new P3(14.6, Rise + 2.2, -44), 90), _style, 2);
            FortKit.Gardjola(Atop(-5, 46), new TownFrame(new P3(-6, Rise + 1.6, 46.4), 0), _style, 1);
            FortKit.Gate(Mesh(-2, -22), new TownFrame(new P3(Face, GroundAt(Face - 4, -22), -22), 90), 3, 5.6, 0.9, _style, 2);
            // the guns on the bastions, the cavalier behind, the Order's red with its white cross
            foreach (double[] g in new double[][] { new double[] { 0.2, 36, 75 }, new double[] { 8.5, -36, 62 }, new double[] { 10, -49, 118 }, new double[] { -7, 43.5, 10 } })
                FortKit.Cannon(Atop(g[0], g[1]), new TownFrame(new P3(g[0], g[1] > 0 ? Rise : Rise + 0.6, g[1]), g[2]), 2.8, 1);
            Body(FortKit.Square(-42, 14, 17, 17, 8), 14, 0);
            FortKit.Flag(Atop(-42, 14), new TownFrame(new P3(-42, 14, 14), -30), 11, 4.2, 2.8, "ordercloth", "linen");
            FortKit.Flag(Atop(4, -42), new TownFrame(new P3(4, Rise + 0.6, -42), -30), 8, 3.3, 2.2, "ordercloth", "linen");
            // (12-23: Senglea's church of 1565, before the domes and twin towers that came after the siege: a plain nave and a low bell tower)
            FortKit.Chapel(Mesh(-46, -14), Stand(-34, -14, 90), 10, 20, 9, true, _style, Detail(-40, -14));
            Rows(-84, -9, -52, 34, new double[][] { new double[] { -30, 40, -13, 13 }, new double[] { -58, -30, -24, 27 }, new double[] { -14, 10, -60, -30 }, new double[] { -18, 10, 26, 60 } }, 5);
            Battery(27, -17, 17, -90);
            Battery(33, -26, -8, -90);
            Siege(true, 31);
            Harbour(1);
            FarFort(196, 384, 24);
            Tiers(2, -300, 40, 6, new double[] { -44, -290, 46 }, 9);
            // (pass 2: and the land north of the harbour, the far side of the wide, harbour and shore views: the tiered town about its fort)
            Tiers(1, -330, 170, 6, new double[] { 196, 384, 50 }, 23, -1);
            FarFort(-44, -290, 26);
            Farmland(37);
            for (int k = 0; k < 9; k++) FortKit.Cypress(Mesh(-70 + k * 5.5, 36), -70 + k * 5.5, GroundAt(-70 + k * 5.5, 31), 31, 6 + 3 * TownMesh.Hash(k, 1, 111), 1, k);
        }

        private void Rhodes()
        {
            BrokenFront(28, -30);
            // the older walls: a drum over the harbour, a square tower on the land front, the Grand Master's palace high behind
            Drum(-5.5, 33, 5.6, 14);
            Square(-5.5, -35, 9.5, 17);
            Curtain(-58, -40, Rise);
            for (int k = 0; k < 5; k++) Body(new double[][] { V(-24 - 12 * k, 39.6), V(-12 - 12 * k, 39.6), V(-12 - 12 * k, 41.4), V(-24 - 12 * k, 41.4) }, 6, 11);
            FortKit.Gate(Mesh(-2, -23), new TownFrame(new P3(Face, GroundAt(Face - 4, -23), -23), 90), 2.8, 5.2, 0.6, _style, 2);
            Body(FortKit.Square(-62, 10, 34, 26, 4), 16, 0);
            Square(-48, 22, 9, 25);
            Square(-48, -2, 8, 22);
            Drum(-78, 22, 5, 22);
            FortKit.Flag(Atop(-48, 22), new TownFrame(new P3(-48, 25.5, 22), -30), 9, 4.2, 2.8, "ordercloth", "linen");
            Rows(-84, -9, -52, 34, new double[][] { new double[] { -30, 40, -13, 13 }, new double[] { -84, -42, -7, 30 }, new double[] { -14, 10, -42, -28 }, new double[] { -14, 10, 24, 60 } }, 15);
            Battery(27, -17, 17, -90);
            Siege(true, 33);
            Harbour(1);
            Tiers(2, -300, 40, 5, null, 19);
            FarFort(196, 384, 24);
            Farmland(39);
            for (int k = 0; k < 11; k++)
            {
                double x = k < 6 ? 24 + 7 * k : -30 - 8 * (k - 6), z = k < 6 ? 27 + 3 * TownMesh.Hash(k, 1, 113) : -20 + 14 * TownMesh.Hash(k, 1, 113);
                if (CoastGround.Inland(Coast.Lands[0], x, z) < 9) continue;
                FortKit.Palm(Mesh(x, z), x, GroundAt(x, z), z, 7 + 4 * TownMesh.Hash(k, 2, 113), Detail(x, z), k);
            }
            for (int k = 0; k < 8; k++) FortKit.Cypress(Mesh(40 + k * 9, -30), 40 + k * 9, GroundAt(40 + k * 9, -34 - k), -34 - k, 7 + 4 * TownMesh.Hash(k, 1, 114), 1, k);
        }

        /// <summary>A square tower, its crown out on corbels, slits in its faces.</summary>
        private void Square(double x, double z, double size, double top)
        {
            int detail = Detail(x, z);
            double[][] ring = FortKit.Square(x, z, size, size, 0);
            TownMesh m = Mesh(x, z);
            FortKit.Body(m, ring, top, GroundAt, _style, detail, 15, true, Coast.Sea + 0.9);
            FortKit.Machicolation(m, ring, top, _style, detail);
            Skirt(ring, top, 0);
            for (int side = 0; side < 4 && detail > 0; side++)
                foreach (double y in new double[] { 0.45, 0.72 }) m.Box("dark", new TownFrame(new P3(x, 0, z), 90 * side), -0.15, 0.15, top * y, top * y + 1.3, size / 2 + 0.2, size / 2 + 0.62 - 0.5 * y, 1, false, false);
        }

        /// <summary>The Order's galleys and the town's boats at their moorings, a landing on the north water.</summary>
        private void Harbour(int detail)
        {
            double sea = Coast.Sea;
            FortKit.Ship(Mesh(44, 84), new TownFrame(new P3(44, sea, 84), 78), 40, 5.6, 1.9, 2, false, 18, detail);
            FortKit.Ship(Mesh(-6, 104), new TownFrame(new P3(-6, sea, 104), 96), 40, 5.6, 1.9, 2, false, 18, detail);
            FortKit.Ship(Mesh(196, 62), new TownFrame(new P3(196, sea, 62), -20), 34, 9, 3.6, 3, true, 0, detail);
            FortKit.Ship(Mesh(52, -112), new TownFrame(new P3(52, sea, -112), 100), 40, 5.6, 1.9, 2, false, 18, detail);
            FortKit.Ship(Mesh(-30, -100), new TownFrame(new P3(-30, sea, -100), 70), 30, 5, 1.8, 2, false, 14, detail);
            // (12-23: one coming in under sail across the north water)
            FortKit.Ship(Mesh(118, 152), new TownFrame(new P3(118, sea, 152), -96), 40, 5.6, 1.9, 2, false, 18, detail, true);
            for (int k = 0; k < 9; k++)
            {
                double x = -50 + 17 * k + 7 * TownMesh.Hash(k, 1, 115), z = 54 + 16 * TownMesh.Hash(k, 2, 115) + Math.Max(0, x - 40) * 0.3;
                if (Coast.At(x, z) > sea - 0.5) continue;
                FortKit.Skiff(Mesh(x, z), new TownFrame(new P3(x, sea - 0.12, z), 360 * TownMesh.Hash(k, 3, 115)), 5.5, k % 2 == 0 ? "shutter-green" : "redcloth", detail);
            }
            FortKit.Pier(Mesh(36, 46), new TownFrame(new P3(36, -1.7, 40), 0), 17, 3, 6, detail);
        }

        /// <summary>A low fort with its tower on the land across the water.</summary>
        private void FarFort(double x, double z, double size)
        {
            double g = GroundAt(x, z), sea = Coast.Sea;
            // (12-23: a lower tier of wall round its foot, on its rock at the water, as the owner's far fort has)
            Body(FortKit.Round(x, z, size + 9, 7, 0.1), g + 4.5, 0, true);
            TownMesh m = Mesh(x, z, true);
            for (int k = 0; k < 14; k++)
            {
                double a = 2 * Math.PI * (k + 0.5) / 14, px = x + Math.Cos(a) * (size + 12), pz = z + Math.Sin(a) * (size + 12);
                if (GroundAt(px, pz) > sea + 1.5) continue;
                FortKit.Slab(m, "shorerock", px, pz, sea - 1.8, sea + 0.3, 5.2, 3.2, a * 180 / Math.PI, 5, k + 7, 0.5, FortKit.WeedTone);
                FortKit.Slab(m, "shorerock", px - Math.Cos(a) * 0.8, pz - Math.Sin(a) * 0.8, sea + 0.25, sea + 1.1, 5.4, 3.4, a * 180 / Math.PI + 8, 5, k + 9, 0.6);
            }
            Body(FortKit.Round(x, z, size, 6, 0.4), g + 9, 63, true);
            Body(FortKit.Square(x - size * 0.2, z, size * 0.7, size * 0.6, 12), g + 17, 15, true);
        }

        private void Zeelandia()
        {
            const double cx = -64, cz = 3, half = 23, top = 7.6;
            Body(new double[][] { V(cx - half, cz - half), V(cx + half, cz - half), V(cx + half, cz + half), V(cx - half, cz + half) }, top);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    // (an arrowhead on each corner: two flanks, two faces, its gorge on the square)
                    double x = cx + sx * half, z = cz + sz * half;
                    double[][] ring = { V(x - sx * 9, z - sz * 1), V(x - sx * 8, z + sz * 6), V(x + sx * 9, z + sz * 9), V(x + sx * 6, z - sz * 8), V(x - sx * 1, z - sz * 9) };
                    if (sx * sz > 0) Array.Reverse(ring);
                    Body(ring, top + 1);
                    FortKit.Cannon(Atop(x + sx * 5, z + sz * 5), new TownFrame(new P3(x + sx * 5, top + 1, z + sz * 5), Math.Atan2(sx, sz) * 180 / Math.PI), 3, 1);
                }
            FortKit.Gate(Mesh(cx + half, cz), new TownFrame(new P3(cx + half + 0.8, GroundAt(cx + half + 3, cz), cz), 90), 2.6, 5, 0.8, _style, 2);
            FortKit.DutchHouse(Mesh(cx - 4, cz + 8), new TownFrame(new P3(cx - 4, top, cz + 9), 180), 15, 7.5, 5.4, _style, 1);
            FortKit.DutchHouse(Mesh(cx - 4, cz - 9), new TownFrame(new P3(cx - 6, top, cz - 9), 0), 11, 6.5, 4.4, _style, 1);
            var staff = new TownFrame(new P3(cx + 12, top, cz + 2), -30);
            // (the Prince's flag: orange, white and blue)
            FortKit.Flag(Atop(cx + 12, cz + 2), staff, 12, 4.5, 1, "orangecloth", null);
            FortKit.Flag(Atop(cx + 12, cz + 2), staff, 11, 4.5, 1, "linen", null);
            FortKit.Flag(Atop(cx + 12, cz + 2), staff, 10, 4.5, 1, "bluecloth", null);
            // the town by the lagoon, brick and tile
            for (int k = 0; k < 9; k++)
            {
                double x = 26 + 13 * k, z = -27 - 1.5 * k + 3 * TownMesh.Hash(k, 1, 121);
                FortKit.DutchHouse(Mesh(x, z), Stand(x, z, 180 * (k % 2)), 9 + 3 * TownMesh.Hash(k, 2, 121), 6.5, 3.4 + 2 * TownMesh.Hash(k, 3, 121), _style, Detail(x, z));
            }
            Battery(-24, -14, -4, 90);
            Battery(-24, 6, 16, 90);
            Siege(false, 41);
            for (int k = 0; k < 17; k++)
            {
                double x = k < 9 ? 20 + 8.5 * k : -30 - 10 * (k - 9) * 0.9, z = k < 9 ? -20 - 16 * TownMesh.Hash(k, 1, 122) : (k % 2 == 0 ? 33 : -33) + 3 * TownMesh.Hash(k, 1, 122);
                if (CoastGround.Inland(Coast.Lands[0], x, z) < 8) continue;
                FortKit.Palm(Mesh(x, z), x, GroundAt(x, z), z, 7 + 5 * TownMesh.Hash(k, 2, 122), Detail(x, z), k + 40);
            }
            double sea = Coast.Sea;
            FortKit.Ship(Mesh(-40, 130), new TownFrame(new P3(-40, sea, 130), 80), 38, 9.5, 4.2, 3, true, 0, 1, false, "orangecloth");
            FortKit.Ship(Mesh(20, 190), new TownFrame(new P3(20, sea, 190), 95), 38, 9.5, 4.2, 3, true, 0, 1, false, "orangecloth");
            // (pass 3: Koxinga's fleet: war junks, where two-masted square ships stood)
            for (int k = 0; k < 9; k++) FortKit.Junk(Mesh(120 + 34 * k, 90, k > 2), new TownFrame(new P3(120 + 34 * k, sea, 96 - 14 * k + 60 * TownMesh.Hash(k, 1, 123)), 200 + 30 * TownMesh.Hash(k, 2, 123)), 24, 6.5, 2.8, k % 3 == 0 ? 3 : 2, k < 3 ? 1 : 0, 0.8, k);
            for (int k = 0; k < 6; k++) FortKit.Skiff(Mesh(24 + 9 * k, 34), Stand(24 + 9 * k, 33 + 3 * TownMesh.Hash(k, 1, 124), 20 * TownMesh.Hash(k, 2, 124) - 10), 6, k % 2 == 0 ? "bluecloth" : "redcloth", Detail(24 + 9 * k, 34));
        }

        private void Village()
        {
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 4; row++)
                    for (int k = 0; k < 6; k++)
                    {
                        double x = side * (25 + 10.5 * k + 3 * TownMesh.Hash(k, row, 131 + side)), z = 10 - 12 * row + 4 * TownMesh.Hash(k, row, 133 + side);
                        if (TownMesh.Hash(k, row, 135 + side) < 0.15) continue;
                        FortKit.Hut(Mesh(x, z), Stand(x, z, 180 * (row % 2) + 24 * (TownMesh.Hash(k, row, 137 + side) - 0.5)), 6 + 2.5 * TownMesh.Hash(k, row, 139), 4.4, TownMesh.Hash(k, row, 141) < 0.45, _style, Detail(x, z), k * 5 + row * 41 + side);
                    }
            for (int k = 0; k < 7; k++)
            {
                double x = (k % 2 == 0 ? -1 : 1) * (19 + 6 * k);
                FortKit.Nets(Mesh(x, 19), Stand(x, 18.5 + 2 * TownMesh.Hash(k, 1, 143), 16 * TownMesh.Hash(k, 2, 143) - 8), 5 + 3 * TownMesh.Hash(k, 3, 143), Detail(x, 19));
            }
            for (int k = 0; k < 11; k++)
            {
                double x = -58 + 12 * k + 4 * TownMesh.Hash(k, 1, 145), z = 28 + 6 * TownMesh.Hash(k, 2, 145);
                FortKit.Skiff(Mesh(x, z), Stand(x, z, 40 * TownMesh.Hash(k, 3, 145) - 20), 5 + 2 * TownMesh.Hash(k, 4, 145), k % 3 == 0 ? "bluecloth" : k % 3 == 1 ? "shutter-green" : "redcloth", Detail(x, z));
            }
            double sea = Coast.Sea;
            FortKit.Pier(Mesh(30, 48), new TownFrame(new P3(30, -0.5, 36), 4), 30, 2.6, 5, 2);
            FortKit.Pier(Mesh(-38, 50), new TownFrame(new P3(-38, -0.5, 38), -6), 22, 2.2, 5, 1);
            for (int k = 0; k < 6; k++) FortKit.Ship(Mesh(-90 + 40 * k, 80), new TownFrame(new P3(-90 + 40 * k, sea, 76 + 60 * TownMesh.Hash(k, 1, 147)), 360 * TownMesh.Hash(k, 2, 147)), 16, 4.6, 1.8, 2, true, 0, 1);
        }

        private void Dunnottar()
        {
            // the tower house at the landward edge, the palace round its quadrangle on the seaward side, the chapel, the gate's lodgings, the curtain along the cliff
            Fallen(-34, 172, 12, 11, 15, 1.8, 4, true, 2, 1);
            double qx = 46, qz = 212;
            Fallen(qx, qz - 17, 46, 8, 9.5, 1.2, -8, true, 2, 2);
            Fallen(qx, qz + 17, 46, 8, 8.5, 1.2, -8, false, 2, 3);
            Fallen(qx - 19, qz, 8, 26, 9, 1.2, -8, false, 2, 4);
            Fallen(qx + 19, qz, 8, 26, 10, 1.2, -8, false, 2, 5);
            Fallen(0, 226, 20, 8, 5, 1, -8, true, 1, 6);
            Fallen(-42, 196, 9, 7, 12, 1.2, 20, true, 3, 7);
            Fallen(10, 178, 16, 7, 6, 1, -20, true, 1, 8);
            for (int k = 0; k < 13; k++)
            {
                double x = -28 + 9 * k, z = 146 + 0.09 * Math.Abs(x - 20) * Math.Abs(x - 20) / 8;
                if (TownMesh.Hash(k, 1, 151) < 0.3 || GroundAt(x, z) < -6) continue;
                Mesh(x, z).Box(_style.Wall, Stand(x, z, -4), -4.6, 4.6, -3, 1.4 + 2.6 * TownMesh.Hash(k, 2, 151), -0.7, 0.7, 0.7);
            }
        }

        private void Fallen(double x, double z, double w, double d, double high, double thick, double yaw, bool gables, int floors, int seed)
        {
            double low = Math.Min(GroundAt(x - w / 3, z), Math.Min(GroundAt(x + w / 3, z), Math.Min(GroundAt(x, z - d / 3), GroundAt(x, z + d / 3))));
            FortKit.Ruin(Mesh(x, z), new TownFrame(new P3(x, low, z), yaw), w, d, high, thick, floors, gables, _style, Math.Max(1, Detail(x, z)), seed * 17);
        }
    }
}
