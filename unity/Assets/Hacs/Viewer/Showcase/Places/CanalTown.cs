using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The Jiangnan canal town (places/canaltown.js) drawn from its plan's own solids (12-22; pure: no Unity): the row houses, the walls and the lane's gate, the quays, the hump bridge
    /// and the slab one, the water steps, the boats, the willows. The sim has no table of them, so they come from the live plan (CanalTownPlan, unity/Tools~/gen-canal-town.mjs). The plan's
    /// side is kept: its canal lies at its +z, Unity's -z. The custom ground's court (18 by 9 m, half sizes) and both cards' floors (14 by 9) lie on the square, clear of everything.
    /// </summary>
    public sealed class CanalTown : TownPlan
    {
        // canaltown.js CANAL_TOWN: the canal's banks (the plan's z), its water and bed, the quay lane, the court
        public const double Bank = 11.5, FarBank = 18.5, Water = -1.25, Bed = -2.2, CourtX = 18, CourtZ = 9;
        /// <summary>How deep the Terrain is let down under the canal (m; past the plan's bed, so that a metre a sample is under the water at the quay's face), and how far it runs each way (x).</summary>
        public const double Dug = 3.2, Reach = 230;

        private static CanalTown _made;

        public static bool Has(string key) => key == "canaltown";

        /// <summary>The town of a stage's key, made once; null for any other place.</summary>
        public static CanalTown For(string key) => Has(key) ? _made ??= new CanalTown() : null;

        public CanalTown() : base("canaltown", 0, Read(CanalTownPlan.Solids), CanalTownPlan.Rows, CanalTownPlan.Count, "gen-canal-town.mjs")
        {
            FocusX = 0; FocusHalfX = CourtX; FocusHalfZ = CourtZ;
        }

        /// <summary>The generated table's solids: a line each, kind, at x z, size u v, yaw, top, bottom, from, to, steps, rise (_: none).</summary>
        private static List<TownSolid> Read(string table)
        {
            var solids = new List<TownSolid>();
            foreach (string line in table.Split('\n'))
            {
                string[] p = line.Trim().Split(' ');
                if (p.Length < 12) continue;
                double N(int k) => double.Parse(p[k], CultureInfo.InvariantCulture);
                double? Or(int k) => p[k] == "_" ? (double?)null : N(k);
                solids.Add(new TownSolid { Kind = p[0], At = new[] { N(1), N(2) }, Size = new[] { N(3), N(4) }, Yaw = N(5), Top = Or(6), Bottom = Or(7), From = Or(8), To = Or(9), Steps = Or(10), Rise = Or(11) });
            }
            return solids;
        }

        /// <summary>The kinds of solid that are ground, not things: the two banks and the canal's bed.</summary>
        public static bool Unseen(string kind) => kind == "bank" || kind == "bed";

        /// <summary>The ground's height at Unity's (x, z): level, but for the canal, whose sides the quays' stone faces hide.</summary>
        public override double GroundAt(double x, double z) =>
            Math.Max(Math.Abs(x), Math.Abs(z)) > Reach ? 0 : -Dug * Math.Max(0, Math.Min(1, Math.Max(Math.Min(-z - (Bank - 0.5), FarBank + 0.5 + z), SideHalf - Math.Abs(Math.Abs(x) - SideCanals[1]))));

        /// <summary>The two canals crossing the town's own past its last houses and out through the fields (Unity x; they are the viewer's, past the plan's reach), and their half width (m).</summary>
        public static readonly double[] SideCanals = { -129, 129 };
        public const double SideHalf = 4;
        // (a length of quay across a side canal's mouth is left out)
        private static bool Mouth(double x) => Math.Abs(Math.Abs(x) - SideCanals[1]) < 8.5;

        /// <summary>Where the landscape's hills, trees and rocks give way to the town and its canal (1: wholly), fading over <paramref name="fade"/> m past them.</summary>
        public static double Held(double x, double z, double fade = 45)
        {
            double town = Math.Max(Math.Abs(x) - 128, Math.Max(-62 - z, z - 68)), canal = Math.Min(Math.Max(Math.Abs(x) - Reach, Math.Max(-24 - z, z + 6)), Math.Max(Math.Abs(Math.Abs(x) - SideCanals[1]) - 8, Math.Abs(z) - Reach));
            return 1 - PlaceLandscape.Smooth(Math.Max(0, Math.Min(town, canal)) / Math.Max(1e-6, fade));
        }

        // the plan's paved ways (Unity x0, x1, z0, z1): the square, the quay lane, the two cross lanes, the back street, the lane north, the south street
        private static readonly double[][] Ways =
        {
            new double[] { -26, 22, -11.5, 11 }, new double[] { -70, 70, -11.5, -6.5 }, new double[] { -48, -44, -11.5, 30 }, new double[] { 44, 48, -11.5, 30 },
            new double[] { -52, 52, 26, 30 }, new double[] { 4, 7.5, 11, 62 }, new double[] { -48, 48, -31, -27 }, new double[] { LaneWest, LaneEast, -27, -FarBank },
        };

        /// <summary>How far (0..1) the ground is stone and trodden earth at Unity's (x, z): the paved ways wholly, the yards between the rows mostly, nothing past the town.</summary>
        /// <summary>(round 5) Where the square's bridge stands (x; over the canal from the quay to a door in the far row).</summary>
        public const double SquareBridge = 16.8;
        /// <summary>(round 5) The lane the bridge leads into, cut from the far row: its sides (x). The house that stood across it is drawn the narrower, on the lane's east.</summary>
        public const double LaneWest = 15.0, LaneEast = 18.6;
        /// <summary>(round 5) Whether a far-row house at this middle and width stands across the bridge's lane.</summary>
        public static bool AcrossTheLane(double x, double z, double w) => Math.Abs(z + FarBank + 4.25) < 1.5 && x - w / 2 < LaneWest + 0.2 && x + w / 2 > LaneEast;

        // (the walked lines, each from a to b and so wide: along the quay and the north fronts, down the lane from the north, across the square from the lane's
        // mouth to the two gates, the water steps and the bridge, along the square's ends, and the ways to the outer bridges)
        private static readonly double[][] Lines =
        {
            new double[] { -70, -9.4, 70, -9.4, 1.3 }, new double[] { -26, 8.5, 22, 8.5, 1.1 }, new double[] { 5.75, 62, 5.75, 8.5, 1.2 },
            new double[] { 5.75, 8.5, -27.2, -9.2, 1.0 }, new double[] { 5.75, 8.5, 23.4, -9.2, 1.0 }, new double[] { 5.75, 8.5, 9, -11, 0.9 }, new double[] { 5.75, 8.5, SquareBridge, -9.6, 0.9 },
            new double[] { -24.6, -9.4, -24.6, 8.5, 0.9 }, new double[] { 20.3, -9.4, 20.3, 8.5, 0.9 },
            new double[] { -46, -11.5, -46, 30, 1.2 }, new double[] { 46, -11.5, 46, 30, 1.2 }, new double[] { -52, 28, 52, 28, 1.2 }, new double[] { -48, -29, 48, -29, 1.2 }, new double[] { SquareBridge, -FarBank, SquareBridge, -29, 1.0 },
        };

        /// <summary>(round 5) How walked a spot of the paving is (0..1): 1 on the lines feet take, their edges wandering.</summary>
        public static double Walked(double x, double z)
        {
            double most = 0, wander = 0.7 * (PlaceRelief.Noise(x / 2.3, z / 2.3, 62) - 0.5);
            foreach (double[] l in Lines)
            {
                double ax = l[2] - l[0], az = l[3] - l[1], t = Math.Max(0, Math.Min(1, ((x - l[0]) * ax + (z - l[1]) * az) / (ax * ax + az * az)));
                double dx = x - l[0] - ax * t, dz = z - l[1] - az * t, off = Math.Sqrt(dx * dx + dz * dz);
                most = Math.Max(most, 1 - PlaceLandscape.Smooth((off - l[4] + wander) / 1.2));
            }
            return most;
        }

        public static double Paved(double x, double z)
        {
            double off = double.MaxValue;
            foreach (double[] w in Ways) off = Math.Min(off, Math.Max(Math.Max(w[0] - x, x - w[1]), Math.Max(w[2] - z, z - w[3])));
            // (round 4: the paving green in patches: moss and grass where feet seldom fall, against the walls and in the worn hollows; the middle of a way mostly clean)
            double edge = PlaceLandscape.Smooth(Math.Max(0, -off) / 5.0), green = PlaceRelief.Noise(x / 2.6, z / 2.6, 59) * 0.6 + PlaceRelief.Noise(x / 0.9, z / 0.9, 60) * 0.4;
            double mossy = Math.Max(0, Math.Min(1, (green - 0.6 - 0.3 * edge) * 3.2)) * 0.3;   // (seen: at 0.55 from 0.5 the square was a blotched navy and olive)
            // (round 5: wear along the walked lines: the flags clean where feet pass, along the fronts and the quay and across from the lane to the bridges;
            // off them a film of dirt and green lies on the stone (a share of the ground under the paving's role), most against the walls)
            double grime = (1 - Walked(x, z)) * (0.1 + 0.16 * (1 - edge)) * (0.5 + PlaceRelief.Noise(x / 3.1, z / 3.1, 61));
            double way = (1 - PlaceLandscape.Smooth(off / 1.5)) * (1 - mossy) * (1 - grime), yards = 0.45 + 0.35 * PlaceRelief.Noise(x / 6.0, z / 6.0, 57);
            double town = 1 - PlaceLandscape.Smooth(Math.Max(Math.Abs(x) - 120, Math.Max(-56 - z, z - 62)) / 12);
            // (final, pass 2: the towpaths along the canal's and the side canals' banks out through the fields, and a dyke path to the north and the south)
            double tow = Math.Min(Math.Min(Math.Abs(z + Bank - 2.2), Math.Abs(z + FarBank + 2.2)), Math.Min(Math.Abs(Math.Abs(x) - SideCanals[1] - SideHalf - 3.2), Math.Min(Math.Abs(x - 6), Math.Abs(x + 60))));
            double path = 0.7 * (1 - PlaceLandscape.Smooth((tow - 0.7 + 0.5 * (PlaceRelief.Noise(x / 5.0, z / 5.0, 58) - 0.5)) / 0.8)) * (1 - town);
            return Math.Max(0, Math.Min(1, Math.Max(Math.Max(way, yards * town), path)));
        }

        // ---- the lanterns under the eaves (Unity x, y, z), as canaltown.js ctDressing hangs them: two at a shop's front or one, one at some of the houses'

        private IEnumerable<P3> Hung(Item item, TownFrame f, double w, double d)
        {
            int seed = (int)item.N[8];
            if (item.N[5] > 0 || item.N[4] == 0 && TownMesh.Hash(seed, 1, 61) > 0.55) yield break;
            double y = item.N[1] - (item.N[3] > 0 ? 0.55 : 0.35), z = d / 2 + (item.N[3] > 0 ? 1.0 : 0.5);
            if (TownMesh.Hash(seed, 2, 61) < 0.6) { yield return f.P(-w / 2 + 0.7, y, z); yield return f.P(w / 2 - 0.7, y, z); }
            else yield return f.P(0, y, z);
        }

        /// <summary>The court's own lantern posts on the quay's edge (Unity x, z), either side of the water steps, their arms in over the court.</summary>
        public static readonly double[][] Posts = { new[] { -9.0, -10.7 }, new[] { 14.0, -10.7 } };

        /// <summary>Where the few real lamps of a night hang (Unity x, height, z): the two posts on the quay, and across the court the two eaves' lanterns nearest over against them.</summary>
        public List<double[]> Lamps()
        {
            var at = new List<double[]>();
            foreach (double[] p in Posts) at.Add(new[] { p[0], 2.5, p[1] + 0.9 });
            foreach (double[] p in Posts)
            {
                double[] best = null;
                foreach (Item item in Items)
                {
                    if (item.Kind != "house") continue;
                    TownSolid s = Solids[item.First];
                    foreach (P3 l in Hung(item, Front(s, 0), s.Size[0], s.Size[1]))
                        if (l.Z > 8 && l.Z < 12 && (best == null || Math.Abs(l.X - p[0]) < Math.Abs(best[0] - p[0]))) best = new[] { l.X, l.Y - 0.4, l.Z - 0.5 };
                }
                if (best != null) at.Add(best);
            }
            return at;
        }

        // ---- the drawing

        /// <summary>The town's settings: its own style, less of it drawn in full than Pyongyang's (its rows stand closer), so the whole town is under 450 000 vertices.</summary>
        public static Settings Own(double lit = 0) => new Settings { House = TownStyle.Jiangnan(), Palace = TownStyle.Jiangnan(), Snow = 0, Lit = lit, Full = 14, Middle = 45, Shadows = 70 };

        private Dictionary<Item, int> _signs;
        /// <summary>
        /// Which board a shop carries (an index into TownSigns.Shops, taken modulo its length): by the shop's place among the plan's shops, five on at each, so the shops
        /// of a row, which the plan lists one after another, never carry the same name side by side.
        /// </summary>
        private int ShopSign(Item item)
        {
            if (_signs == null)
            {
                _signs = new Dictionary<Item, int>();
                foreach (Item i in Items) if (i.Kind == "house" && i.N.Length > 4 && i.N[4] > 0) _signs[i] = _signs.Count * 5;
            }
            return _signs.TryGetValue(item, out int sign) ? sign : -1;
        }

        public override List<Block> Build(Settings set = null, Item only = null)
        {
            set = set ?? Own();
            TownStyle house = set.House.Copy();
            house.Snow = set.Snow; house.Lit = set.Lit;
            TownStyle lamp = house.Copy();
            lamp.Paper = "redpaper";
            var merge = new Merge(this, set);
            TownMesh Mesh(P3 p) => merge.On(p.X, p.Z).Mesh;
            int Detail(P3 p, bool landmark = false) => merge.Detail(p.X, p.Z, landmark);
            foreach (Item item in only != null ? new List<Item> { only } : Items) Draw(item);
            if (only == null)
            {
                foreach (double[] p in Posts) { var foot = new P3(p[0], 0, p[1]); GiwaKit.LampPost(Mesh(foot), new TownFrame(foot, -90), 2.9, lamp, set.Lit > 0); }
                Banks();
                Groves();
                Square();
            }
            return merge.Blocks();

            // (willows along the two side canals out through the fields, and moss and stone at their mouths)
            void Banks()
            {
                foreach (double x in SideCanals)
                    for (int k = 0; k < 14; k++)
                    {
                        double z = (k < 7 ? 1 : -1) * (30 + 26 * (k % 7) + 9 * TownMesh.Hash(k, (int)x, 65)), at = x + (k % 2 == 0 ? 1 : -1) * (SideHalf + 1.6);
                        var foot = new P3(at, 0, z);
                        GiwaKit.Willow(Mesh(foot), foot, 6 + 2 * TownMesh.Hash(k, (int)x, 66), house, 0, k * 31 + (int)x);
                    }
                // (final, pass 2: and along the canal's own two banks out past the town, a willow or a clump of bamboo every twenty metres or so)
                for (int k = 0; k < 24; k++)
                {
                    double x = (k % 2 == 0 ? 1 : -1) * (138 + 17 * (k / 4) + 8 * TownMesh.Hash(k, 5, 67)), z = k / 2 % 2 == 0 ? -Bank + 2.2 : -FarBank - 2.2;
                    var foot = new P3(x, 0, z);
                    if (TownMesh.Hash(k, 6, 67) < 0.65) GiwaKit.Willow(Mesh(foot), foot, 6 + 2.5 * TownMesh.Hash(k, 7, 67), house, 0, k * 17 + 3);
                    else GiwaKit.Bamboo(Mesh(foot), foot, 7 + 2 * TownMesh.Hash(k, 8, 67), 0, k * 13 + 1);
                }
            }

            // (final, pass 2: bamboo at the town's back walls and its ragged edge, and an autumn tree by each bridge's head, where the plan leaves the ground free:
            // off the paved ways, the water and every solid, and far outside the floor, so nobody walks through them)
            void Groves()
            {
                bool Free(double x, double z, double r)
                {
                    if (Math.Abs(x) < 34 && Math.Abs(z) < 24) return false;                                     // (the square, its margin and the fronts round it)
                    if (z > -21 - r && z < -6 + r) return false;                                                // (the canal and its quay lane)
                    foreach (double[] w in Ways) if (x > w[0] - r && x < w[1] + r && z > w[2] - r && z < w[3] + r) return false;
                    foreach (double side in SideCanals) if (Math.Abs(x - side) < SideHalf + r + 1) return false;
                    foreach (TownSolid s in Solids)
                    {
                        if (s.At == null || s.Size == null) continue;
                        P3 c = At(s, 0);
                        double reach = Math.Sqrt(s.Size[0] * s.Size[0] + s.Size[1] * s.Size[1]) / 2 + r;
                        if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < reach * reach) return false;
                    }
                    return true;
                }
                int clumps = 0, trees = 0;
                for (int k = 0; k < 900 && clumps < 40; k++)
                {
                    double x = -124 + 248 * TownMesh.Hash(k, 3, 71), z = -60 + 124 * TownMesh.Hash(k, 4, 71);
                    if (!Free(x, z, 2.2)) continue;
                    var foot = new P3(x, 0, z);
                    // (pass 3: one in three a broad tree in a yard, over the roofs: the outer rows stood bare from above)
                    if (k % 3 == 0) GiwaKit.RustTree(Mesh(foot), foot, 7 + 3 * TownMesh.Hash(k, 5, 71), house, Detail(foot), k + 7, 1.5, null, "greenleaf");
                    else GiwaKit.Bamboo(Mesh(foot), foot, 6.5 + 3.5 * TownMesh.Hash(k, 5, 71), Detail(foot), k + 7);
                    clumps++;
                }
                foreach (double[] head in new[] { new[] { -46.0, -4.0 }, new[] { -46.0, -25.0 }, new[] { 46.0, -25.0 } })
                    for (int k = 0; k < 60; k++)
                    {
                        double x = head[0] + 16 * (TownMesh.Hash(k, trees, 72) - 0.5), z = head[1] + 10 * (TownMesh.Hash(k, trees, 73) - 0.5);
                        if (!Free(x, z, 1.6)) continue;
                        var foot = new P3(x, 0, z);
                        GiwaKit.RustTree(Mesh(foot), foot, 7 + 2 * TownMesh.Hash(k, 6, 72), house, Detail(foot, true), 40 + trees, 1.5, null, trees == 1 ? "goldleaf" : "rustleaf");
                        trees++;
                        break;
                    }
            }

            // (final, round 4: the square's life, drawn only: nothing here stops a man, and all that stands is off the court where the fight is (CourtX, CourtZ),
            // against the walls and clear of the plan's own jars, lions and rail. West, under the old tree: a well, the tree's roots lifting the flags, a rack.
            // East: the market's stalls pushed back to the wall, a handcart. North, under the eaves: drying racks, a stall. South: more boats moored at the
            // quay wall, a paifang over the quay lane at either end of the square. On the court itself only what lies flat: the rain standing in its worn hollows)
            void Square()
            {
                P3 At0(double x, double z) => new P3(x, 0, z);
                // (seen: in the street's small blocks the gutters and the pools made a block as wide as the square, and the houses in it were hidden for the view from anywhere on it.
                // The town's coarse blocks, never hidden: all of this is low or at the walls)
                TownMesh M(double x, double z) => merge.On(x, z, false, true).Mesh;
                int D(double x, double z) => Math.Max(1, Detail(At0(x, z), true));
                GiwaKit.Well(M(-20.6, -2.6), new TownFrame(At0(-20.6, -2.6), 20), house, 3);
                GiwaKit.LiftedSlabs(M(-22.6, -8.2), At0(-22.6, -8.2), 1.25, house, 7);
                // (the market only where the level has one (PlaceVariants: not beside Qi Jiguang's army); the town is built anew each time it is stood, so a level change takes it)
                if (PlaceVariants.Has("canaltown", PlaceVariants.Level, "market"))
                {
                    string[] cloths = { "indigocloth", "fadedred", "palecloth" };
                    double[] stalls = { -5.2, -0.6, 5.4 };
                    for (int k = 0; k < stalls.Length; k++)
                        GiwaKit.Stall(M(20.7, stalls[k]), new TownFrame(At0(20.7, stalls[k]), -90 + 8 * (TownMesh.Hash(k, 1, 75) - 0.5)), 2.3 + 0.5 * TownMesh.Hash(k, 2, 75), cloths[k % 3], house, D(20.7, stalls[k]), 30 + k);
                    GiwaKit.Stall(M(-25.2, 3.6), new TownFrame(At0(-25.2, 3.6), 90), 2.6, "indigocloth", house, D(-25.2, 3.6), 44);
                    GiwaKit.Cart(M(20.2, 9.3), new TownFrame(At0(20.2, 9.3), 205), house, D(20.2, 9.3));
                    foreach (double[] r in new[] { new[] { -21.4, 2.0 }, new[] { -13.6, 3.0 }, new[] { 14.6, 2.0 } })
                        GiwaKit.Rack(M(r[0], 10.05), new TownFrame(At0(r[0], 10.05), 0), (int)r[1], (int)(r[0] * 10) + 200);
                    GiwaKit.Stall(M(-3.2, 10.42), new TownFrame(At0(-3.2, 10.42), 180), 2.6, "fadedred", house, D(-3.2, 10.42), 41);   // (round 5: the racks and this stall a hand further back: the editor's dressing test keeps the long sides clear to 0.45 m beyond the floor, and their baskets stood 0.1 to 0.25 m inside it)
                }
                // (round 5, the openings' picture as the web's: boats seen over the quay's rail. From the square a boat under the near quay is hidden by the quay
                // itself, so most lie along the far row's water doors and one is poled down the middle; a mast with its sail furled stands over the rail from the near ones)
                foreach (double[] b in new[] { new[] { -13.5, -12.75, 1, 1 }, new[] { -2.5, -12.75, 0, 0 }, new[] { 22.6, -12.75, 1, 1 },
                    new[] { -9.0, -17.45, 1, 0 }, new[] { 3.5, -17.45, 0, 0 }, new[] { 10.4, -17.45, 1, 1 }, new[] { 24.5, -17.45, 1, 0 }, new[] { -5.0, -14.7, 1, 0 } })
                {
                    var f = new TownFrame(new P3(b[0], Water, b[1]), 90 + (b[1] > -14 || b[1] < -16 ? 3 : 14) * TownMesh.Hash((int)b[0], 3, 75));
                    TownMesh boat = Mesh(f.At);
                    GiwaKit.Boat(boat, f, 6.2, b[2] > 0, house, Math.Max(1, Detail(f.At, true)));
                    if (b[3] > 0)
                    {
                        P3 step = f.P(0, 0.1, 1.9), top = step + P3.Up * 4.3, yard = f.Way(0, 0, 1);
                        boat.Pole("boatwood", step, top, 0.06, 0.035, 5);
                        boat.Pole("boatwood", top - P3.Up * 0.5 - yard * 1.3, top - P3.Up * 0.5 + yard * 1.3, 0.03, 0.03, 4);
                        boat.Pole("hemp", top - P3.Up * 0.62 - yard * 1.15, top - P3.Up * 0.62 + yard * 1.15, 0.09, 0.09, 5);
                    }
                }
                // (the stone bridge in the openings' frame: a hump bridge from the quay, the rail open for its steps, over to a lane cut through the far row between two
                // gables, a brick gate and a lantern at the lane's end. Drawing only: it stands off the fighting ground, so a barrier of poles on trestles and the
                // porters' baskets stand across its foot: nobody is stopped by nothing at an open bridge)
                {
                    var f = new TownFrame(new P3(SquareBridge, 0, -(Bank + FarBank) / 2), 90);
                    GiwaKit.HumpBridge(M(SquareBridge, -Bank), f, FarBank - Bank, 1.8, 2.2, 3.0, Water, house, 3);
                    var gate = new TownFrame(new P3((LaneWest + LaneEast) / 2, 0, -26.6), 0);
                    GiwaKit.LaneGate(M(gate.At.X, gate.At.Z), gate, LaneEast - LaneWest, 1.7, 3.3, 0.45, house, 2);
                    P3 hung = gate.P(0, 3.0, 0.75);
                    M(hung.X, hung.Z).Pole(house.Timber, hung - new P3(0, 0, 0.5), hung, 0.025, 0.02, 4);
                    GiwaKit.RoundLantern(M(hung.X, hung.Z), new TownFrame(hung, 0), 0.42, lamp, set.Lit > 0, 2);
                    TownMesh bar = M(SquareBridge, -9.7);
                    foreach (int e in new[] { -1, 1 })
                        foreach (int leg in new[] { -1, 1 })
                            bar.Pole(house.Timber, new P3(SquareBridge + e * 1.15, -0.02, -9.82 + leg * 0.3), new P3(SquareBridge + e * 1.15, 0.95, -9.82 - leg * 0.12), 0.035, 0.03, 5);
                    foreach (double y in new[] { 0.78, 0.42 }) bar.Pole(house.Timber, new P3(SquareBridge - 1.4, y, -9.82), new P3(SquareBridge + 1.4, y + 0.03, -9.82), 0.035, 0.03, 5);
                    bar.Lump("basket", new P3(SquareBridge - 0.75, 0.2, -9.86), new P3(0.26, 0.2, 0.26), 20, 0.04, 0, 61, 0.3, 8, 4);
                    bar.Lump("basket", new P3(SquareBridge - 0.2, 0.17, -9.82), new P3(0.22, 0.17, 0.22), 50, 0.04, 0, 62, 0.3, 8, 4);
                }
                // (two or three willows on the quay, between the court and the rail; over the court their strands are browsed clear above a man's reach)
                foreach (double[] w in new[] { new[] { 4.0, 6.4 }, new[] { 13.2, 7.0 }, new[] { 20.9, 6.2 } })
                {
                    var foot = new P3(w[0], 0, -10.65);
                    GiwaKit.Willow(M(foot.X, foot.Z), foot, w[1], house, 2, (int)(w[0] * 10) + 300, (x, z) => Math.Abs(x) < CourtX + 0.35 && Math.Abs(z) < CourtZ + 0.7 ? 3.5 : 0.6);
                }
                foreach (double x in new[] { -27.2, 23.4 }) GiwaKit.Paifang(M(x, -9.05), new TownFrame(At0(x, -9.05), 90), 4.0, 5.0, house, D(x, -9.05), (int)x + 60);
                // (the gutters under the north and south eaves' drip: a dark slot in the flags, green along it)
                foreach (double z in new[] { 9.35, -9.3 })
                {
                    TownMesh g = M(0, z);
                    g.Quad("charred", new P3(-18, 0.014, z - 0.09), new P3(18, 0.014, z - 0.09), new P3(18, 0.014, z + 0.09), new P3(-18, 0.014, z + 0.09), P3.Up);
                    g.Quad("moss", new P3(-18, 0.012, z + 0.09), new P3(18, 0.012, z + 0.09), new P3(18, 0.012, z + 0.4), new P3(-18, 0.012, z + 0.4), P3.Up, 0.9, 1);
                }
                // (the pools: where the paving has worn hollow, more toward the quay and the gutters than in the trodden middle)
                for (int k = 0; k < 44; k++)
                {
                    double x = -24 + 44 * TownMesh.Hash(k, 1, 76), z = -10.5 + 20.5 * TownMesh.Hash(k, 2, 76), size = 0.5 + 1.5 * TownMesh.Hash(k, 3, 76);
                    if (Math.Abs(x + 22.6) < 2.5 && Math.Abs(z + 8.2) < 2.5) continue;
                    // (round 5: off the walked lines, which are worn but drain; clear of the bridge's foot and the well)
                    if (Walked(x, z) > 0.6 || (Math.Abs(x - SquareBridge) < 2.6 && z < -8.6) || (Math.Abs(x + 20.6) < 1.6 && Math.Abs(z + 2.6) < 1.6)) continue;
                    GiwaKit.Puddle(M(x, z), At0(x, z), size, 1 + (int)(2.99 * TownMesh.Hash(k, 4, 76)), k + 90);
                }
            }

            void Draw(Item item)
            {
                TownSolid s = item.First >= 0 ? Solids[item.First] : null, last = item.First >= 0 ? Solids[item.First + item.Count - 1] : null;
                double[] n = item.N;
                switch (item.Kind)
                {
                    case "house":
                    {
                        bool far = n[5] > 0;
                        if (far && !set.FarTown) break;
                        TownFrame f = Front(s, s.Bottom.Value + 1);
                        double w = s.Size[0], d = s.Size[1];
                        TownMesh m = far ? merge.On(f.At.X, f.At.Z, true).Mesh : merge.House(f.At.X, f.At.Z, 0.5 * Math.Sqrt(w * w + d * d), item.First).Mesh;
                        int detail = far ? 0 : Detail(f.At);
                        // (the plan's "left" gable is its front's local -x, which turning z over makes the +x end here)
                        int ends = (int)n[7], gables = (ends & 1) << 1 | ends >> 1;
                        if (!far && Math.Abs(f.Way(0, 0, 1).X) < 0.01 && Math.Abs(f.At.Z + FarBank + 4.25) < 1.5)
                        {
                            // (round 5: the bridge's lane. The house across it stands the narrower on the lane's east, a gable to the lane; its neighbour's end on the lane's west a gable too)
                            bool east = f.Way(1, 0, 0).X > 0;
                            if (AcrossTheLane(f.At.X, f.At.Z, w))
                            {
                                double end = f.At.X + w / 2;
                                w = end - LaneEast; f = new TownFrame(new P3(end - w / 2, f.At.Y, f.At.Z), f.Yaw); gables = 3;
                            }
                            else if (Math.Abs(f.At.X + w / 2 - LaneWest) < 0.2) gables |= east ? 2 : 1;
                        }
                        // (final, pass 2: the upper storeys of uneven height along a row, as built over generations: the drawing's only, the simulation's wall stands as it is)
                        double upper = n[2] * (0.8 + 0.5 * TownMesh.Hash((int)n[8], 3, 74));
                        GiwaKit.RowHouse(m, f, w, d, n[1], upper, n[3] > 0, n[4] > 0, n[6] > 0, gables, house, detail, (int)n[8], n[6] > 0 ? Dug : 0.4, n[4] > 0 ? ShopSign(item) : -1);
                        if (detail > 0) foreach (P3 p in Hung(item, f, w, d))
                            {
                                // (on its iron arm out from the beam)
                                m.Pole(house.Timber, p - f.Way(0, 0, n[3] > 0 ? 1.0 : 0.5), p, 0.025, 0.02, 4);
                                GiwaKit.RoundLantern(m, new TownFrame(p, f.Yaw), 0.42, lamp, set.Lit > 0, detail);
                            }
                        break;
                    }
                    case "jars": { TownFrame f = Front(s, 0); GiwaKit.Jars(Mesh(f.At), f, (int)n[0], house, Detail(f.At), (int)n[1], 0.62); break; }
                    case "yardwall":
                    {
                        TownFrame f = Along(s, 0);
                        double half = s.Size[0] / 2;
                        TownMesh m = Mesh(f.At);
                        GiwaKit.YardWall(m, f, -half, half, s.Size[1], 2.7, 0.4, house, Detail(f.At), false);
                        if (n[0] > 0) foreach (int side in new[] { -1, 1 }) m.Box(house.Plank, f, -1, 1, 0, 2.2, side > 0 ? 0 : -s.Size[1] / 2 - 0.06, side > 0 ? s.Size[1] / 2 + 0.06 : 0, 0.6);
                        break;
                    }
                    case "lanegate":
                    {
                        // (its two solids are the wall either side of the way)
                        TownFrame f = new TownFrame(P3.Lerp(At(s, 0), At(last, 0), 0.5), -Degrees(s));
                        double wide = (At(last, 0) - At(s, 0)).Length + (s.Size[0] + last.Size[0]) / 2;
                        GiwaKit.LaneGate(Mesh(f.At), f, wide, n[0], n[1], s.Size[1], house, Detail(f.At, true));
                        break;
                    }
                    case "archbridge": { TownFrame f = Along(s, 0); GiwaKit.HumpBridge(Mesh(f.At), f, n[0], n[1], n[2], s.Size[1], Water, house, Detail(f.At, true)); break; }
                    case "slabbridge": { TownFrame f = Along(s, 0); GiwaKit.SlabBridge(Mesh(f.At), f, n[0], s.Size[1], Water, house, Detail(f.At, true)); break; }
                    case "watersteps":
                    {
                        TownFrame f = Along(s, s.From.Value);
                        int detail = Math.Max(1, Detail(f.At, true));
                        GiwaKit.Stairs(Mesh(f.At), f, s.Size[0], s.Size[1], (int)s.Steps.Value, s.Rise.Value, house, detail, s.From.Value + Dug, false);
                        TownSolid landing = Solids[item.First + 1];
                        TownFrame l = Along(landing, landing.Top.Value);
                        GiwaKit.Terrace(Mesh(l.At), l, landing.Size[0], landing.Size[1], landing.Top.Value + Dug, house, detail, "moss");
                        break;
                    }
                    case "quayrail": case "quaykerb":
                    {
                        TownFrame f = Along(s, 0.02);
                        Pieces(s.Size[0], (a, b) =>
                        {
                            P3 mid = f.P((a + b) / 2, 0, 0);
                            if (Mouth(mid.X)) return;
                            if (item.Kind == "quayrail")
                            {
                                // (round 5: the square's quay rail opens for its bridge's steps)
                                P3 pa = f.P(a, 0, 0), pb = f.P(b, 0, 0);
                                double span = pb.X - pa.X, t0 = 0, t1 = 0;
                                if (Math.Abs(pa.Z + Bank - 0.25) < 0.2 && Math.Abs(pb.Z - pa.Z) < 0.01 && Math.Abs(span) > 0.1)
                                {
                                    t0 = (SquareBridge - 1.75 - pa.X) / span; t1 = (SquareBridge + 1.75 - pa.X) / span;
                                    if (t0 > t1) { double swap = t0; t0 = t1; t1 = swap; }
                                }
                                if (t1 <= 0 || t0 >= 1) GiwaKit.Balustrade(Mesh(mid), pa, pb, house, Detail(mid), 0.85);
                                else
                                {
                                    if (t0 > 0.03) GiwaKit.Balustrade(Mesh(mid), pa, f.P(a + (b - a) * t0, 0, 0), house, Detail(mid), 0.85);
                                    if (t1 < 0.97) GiwaKit.Balustrade(Mesh(mid), f.P(a + (b - a) * t1, 0, 0), pb, house, Detail(mid), 0.85);
                                }
                            }
                            else Mesh(mid).Box(house.Coping, f, a, b, 0, 0.36, -0.15, 0.15, 0.8);
                        });
                        break;
                    }
                    case "quay":
                    {
                        // (the plan's quays run with the water on their right; Unity's z turned over, the face is local +z of a frame from b to a)
                        P3 a0 = new P3(n[0], 0, -n[1]), b0 = new P3(n[2], 0, -n[3]), way = (a0 - b0).Unit;
                        var f = new TownFrame(P3.Lerp(a0, b0, 0.5), -Math.Atan2(way.Z, way.X) * 180 / Math.PI);
                        Pieces((a0 - b0).Length, (a, b) =>
                        {
                            P3 mid = f.P((a + b) / 2, 0, 0);
                            if (Mouth(mid.X)) return;
                            GiwaKit.Quay(Mesh(mid), f, a, b, Bed, Water, house, Detail(mid), 0.5);
                        });
                        break;
                    }
                    case "willow": { P3 foot = At(s, 0); GiwaKit.Willow(Mesh(foot), foot, n[0], house, Detail(foot), (int)n[1]); break; }   // (round 5: full detail only near the square, not as a landmark from afar: the vertices go to the square's own willows)
                    case "tree":
                    {
                        P3 foot = s != null ? At(s, 0) : new P3(n[3], 0, -n[4]);
                        // (the square's own tree in the blocks never hidden: seen from under its boughs the tree went and its roots stayed)
                        TownMesh m = n[2] > 0 ? merge.On(foot.X, foot.Z, false, true).Mesh : Mesh(foot);
                        int detail = Detail(foot);
                        if (n[2] > 0)
                        {
                            // (the square's old tree in its ring of stone, a bed of earth in it)
                            TownFrame ring = Along(s, 0);
                            double r = s.Size[0] / 2;
                            foreach (int e in new[] { -1, 1 })
                            {
                                m.Box(house.Coping, ring, -r, r, -0.2, 0.42, e > 0 ? r - 0.25 : -r, e > 0 ? r : -r + 0.25, 0.7);
                                m.Box(house.Coping, ring, e > 0 ? r - 0.25 : -r, e > 0 ? r : -r + 0.25, -0.2, 0.42, -r + 0.25, r - 0.25, 0.7);
                            }
                            m.Box("earth", ring, -r + 0.25, r - 0.25, 0, 0.32, -r + 0.25, r - 0.25);
                            foot = foot + P3.Up * 0.3;
                        }
                        GiwaKit.RustTree(m, foot, n[0], house, detail, (int)Math.Abs(n[1]), 1.6, null, "greenleaf");
                        break;
                    }
                    // (a boat lies along its local x in the plan, its bow our local +z)
                    case "boat": { var f = new TownFrame(new P3(n[0], Water, -n[1]), 90 - n[2] * 180 / Math.PI); GiwaKit.Boat(Mesh(f.At), f, 6.2, n[3] > 0, house, Math.Max(1, Detail(f.At, true))); break; }
                    case "lion": { TownFrame f = Front(s, 0); GiwaKit.Lion(Mesh(f.At), f, house, Detail(f.At, true)); break; }
                    // (its arm out over the way to the bridge)
                    case "lamppost": { P3 foot = At(s, 0); GiwaKit.LampPost(Mesh(foot), new TownFrame(foot, 180), n[0], lamp, set.Lit > 0); break; }
                    default: if (!Unseen(item.Kind)) throw new InvalidOperationException("no shape for the canal town's " + item.Kind); break;
                }
            }

            // (a long run cut in lengths of about 10 m, each in its own block at its own detail)
            void Pieces(double length, Action<double, double> draw)
            {
                int count = Math.Max(1, (int)Math.Round(length / 10));
                for (int k = 0; k < count; k++) draw(-length / 2 + length * k / count, -length / 2 + length * (k + 1) / count);
            }
        }
    }
}
