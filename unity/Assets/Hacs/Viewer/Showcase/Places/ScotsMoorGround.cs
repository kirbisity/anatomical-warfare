using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A moor's ground as a Terrain draws it (pure; 12-25, the look round after the first play: "a carpet with bent twigs on it, the road a ribbon"):
    /// over a "moor" piece's stretch, at every point how high the drawn ground lies, what covers it and how thick the grass stands. Four covers,
    /// in the splat's order: heath (the dark litter under heather), rough grass, wet peaty earth (the trodden ways and the hollows) and standing
    /// water (the bog pools in the hollows' middles, there in any weather; the rain's puddles in the ruts are the weather's: <see cref="Lows"/>). The ways are the place file's "path" pieces that run over the stretch: no ribbon laid
    /// on the turf but the ground itself worn bare, its edge broken, two ruts in it with a grown crown between them where it is broad enough.
    /// Nothing here is a solid: the men walk the flat floor (<see cref="Y"/>), and the drawn ground is never more than <see cref="Over"/>
    /// over it (<see cref="High"/>); the floor's own top face under it is left undrawn (<see cref="Draws"/>). The same on every machine.
    /// </summary>
    public sealed class ScotsMoorGround
    {
        /// <summary>The covers, in the splat's order.</summary>
        public const int Heath = 0, Grass = 1, Earth = 2, Water = 3, Covers = 4;

        /// <summary>A trodden way over the stretch: its corners ([east, north] by turns) and its breadth (m).</summary>
        public sealed class Way { public string Id; public double[] Points; public double Width; }

        public string Id;
        /// <summary>The stretch in the place's plan (east, north) and its floor's height.</summary>
        public double X0, X1, Z0, Z1, Y;
        /// <summary>The line the moor's heave keeps clear of, and by how much (the piece's own "points" and "width").</summary>
        public double[] Keep;
        /// <summary>Where men stand and things lie on the moor ([east, north, radius] each): the place's kept points, its tents, fires and carts. No tussock, hollow or pool there.</summary>
        public readonly List<double[]> Clearings = new List<double[]>();
        public double Clear;
        public readonly List<Way> Ways = new List<Way>();
        /// <summary>The ids of the ground's solids the moor lies on (their tops at its floor's height, the moor's middle on them).</summary>
        public readonly List<string> Under = new List<string>();

        /// <summary>The moors of a place file, each with the ways that run over it. A way belongs to a moor when its middle corner lies on it.</summary>
        public static List<ScotsMoorGround> Of(DataNode file)
        {
            var moors = new List<ScotsMoorGround>();
            if (!file.Has("dress")) return moors;
            foreach (DataNode n in file["dress"].Items)
            {
                if (n["kind"].Text() != "moor") continue;
                ScotsPiece p = ScotsPlace.Piece(n);
                if (p.At == null || p.Size == null) continue;
                moors.Add(new ScotsMoorGround
                {
                    Id = p.Id, X0 = p.At[0] - p.Size[0] / 2, X1 = p.At[0] + p.Size[0] / 2, Z0 = p.At[1] - p.Size[1] / 2, Z1 = p.At[1] + p.Size[1] / 2,
                    Y = p.Y != null && p.Y.Length > 0 ? p.Y[0] : 0, Keep = p.Points, Clear = p.Width,
                });
            }
            if (file.Has("ground"))
                foreach (DataNode g in file["ground"].Items)
                {
                    if (!g.Has("id") || !g.Has("top") || g["kind"].Text() != "slab") continue;
                    double[] at = { g["at"][0].Number(), g["at"][1].Number() }, size = { g["size"][0].Number(), g["size"][1].Number() };
                    foreach (ScotsMoorGround moor in moors)
                    {
                        double mx = (moor.X0 + moor.X1) / 2, mz = (moor.Z0 + moor.Z1) / 2;
                        if (Math.Abs(g["top"].Number() - moor.Y) < 1e-6 && Math.Abs(mx - at[0]) <= size[0] / 2 && Math.Abs(mz - at[1]) <= size[1] / 2 && !moor.Under.Contains(g["id"].Text()))
                        {
                            moor.Under.Add(g["id"].Text());
                            // (the drawn ground out to the brinks of the slab it lies on: the slab's own top is not drawn under it, and a strip left bare would be a hole)
                            moor.X0 = Math.Min(moor.X0, at[0] - size[0] / 2); moor.X1 = Math.Max(moor.X1, at[0] + size[0] / 2);
                            moor.Z0 = Math.Min(moor.Z0, at[1] - size[1] / 2); moor.Z1 = Math.Max(moor.Z1, at[1] + size[1] / 2);
                        }
                    }
                }
            foreach (DataNode n in file["dress"].Items)
            {
                if (n["kind"].Text() != "path") continue;
                ScotsPiece p = ScotsPlace.Piece(n);
                if (p.Points == null || p.Points.Length < 4 || (p.Stone != null && p.Stone != "earth")) continue;
                foreach (ScotsMoorGround moor in moors)
                {
                    int inside = 0, corners = p.Points.Length / 2;
                    for (int i = 0; i < corners; i++) if (moor.Holds(p.Points[2 * i], p.Points[2 * i + 1], 1.5)) inside++;
                    if (inside * 2 >= corners) moor.Ways.Add(new Way { Id = p.Id, Points = p.Points, Width = p.Width > 0 ? p.Width : 1.5 });
                }
            }
            // (12-25, by reading: the story's man begins two paces off the way and sits by a fire, and a tussock to the knee or a pool could stand
            // on either spot: the kept points and what is pitched or burns on the moor are cleared a pace round)
            foreach (ScotsMoorGround moor in moors)
            {
                for (int i = 0; moor.Keep != null && i + 1 < moor.Keep.Length; i += 2) moor.Clearings.Add(new[] { moor.Keep[i], moor.Keep[i + 1], Math.Max(1.0, moor.Clear) });
                // (the story's own points, by its host 12-25: a live fire with the men round it who rest there (the light and the rest spot), the spot
                // where one leaves, and the start with the captain a pace or two beside it; all on the moor's floor, none in the dress)
                foreach (string list in new[] { "lights", "spots" })
                    if (file.Has(list))
                        foreach (DataNode n in file[list].Items)
                            if (n.Has("at") && moor.Holds(n["at"][0].Number(), n["at"][1].Number()))
                                moor.Clearings.Add(new[] { n["at"][0].Number(), n["at"][1].Number(), list == "lights" ? 2.6 : n.Has("kind") && n["kind"].Text() == "rest" ? 2.0 : 1.2 });
                if (file.Has("start") && file["start"].Has("at"))
                {
                    // (the start is written [east, height, north])
                    DataNode at = file["start"]["at"];
                    double east = at[0].Number(), north = at[at.Items.Count - 1].Number();
                    if (moor.Holds(east, north)) moor.Clearings.Add(new[] { east, north, 3.0 });
                }
                foreach (DataNode n in file["dress"].Items)
                {
                    string kind = n["kind"].Text();
                    if (kind != "tent" && kind != "deadfire" && kind != "campfire" && kind != "cart") continue;
                    ScotsPiece p = ScotsPlace.Piece(n);
                    if (p.At == null || !moor.Holds(p.At[0], p.At[1])) continue;
                    moor.Clearings.Add(new[] { p.At[0], p.At[1], 1.2 + (p.Size != null ? Math.Max(p.Size[0], p.Size[1]) / 2 : 0) });
                }
            }
            return moors;
        }

        /// <summary>How far a plan point is kept clear (1 inside a clearing, 0 a pace outside its edge).</summary>
        public double Kept(double x, double z)
        {
            double kept = 0;
            foreach (double[] c in Clearings)
            {
                double d = Math.Sqrt((x - c[0]) * (x - c[0]) + (z - c[1]) * (z - c[1]));
                kept = Math.Max(kept, 1 - Smooth((d - c[2]) / 1.0));
            }
            return kept;
        }

        /// <summary>The ids of the pieces this ground draws itself: the moor's skin and the ways' ribbons are left out of the kit's mesh.</summary>
        public IEnumerable<string> Draws()
        {
            if (Id != null) yield return Id;
            // (the turf's top face of the solid the moor lies on: the drawn ground dips under the floor, and the face would show through it)
            foreach (string under in Under) yield return "top:" + under;
            foreach (Way way in Ways) if (way.Id != null) yield return way.Id;
        }

        public bool Holds(double x, double z, double margin = 0) => x >= X0 - margin && x <= X1 + margin && z >= Z0 - margin && z <= Z1 + margin;

        // how far a point lies from a way's middle line, and how far along it (m)
        private static double Off(double[] line, double x, double z, out double along)
        {
            double best = double.MaxValue, run = 0;
            along = 0;
            for (int i = 0; i + 3 < line.Length; i += 2)
            {
                double ax = line[i], az = line[i + 1], dx = line[i + 2] - ax, dz = line[i + 3] - az, len2 = dx * dx + dz * dz, len = Math.Sqrt(len2);
                double t = len2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / len2));
                double px = ax + dx * t - x, pz = az + dz * t - z, d = Math.Sqrt(px * px + pz * pz);
                if (d < best) { best = d; along = run + len * t; }
                run += len;
            }
            return best;
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        // PlaceRelief's noise as a share, 0..1
        private static double N(double x, double z, double scale, int seed) => Math.Max(0, Math.Min(1, 0.5 + 0.5 * PlaceRelief.Noise(x / scale, z / scale, seed)));

        /// <summary>What a point of the stretch is: every share 0..1.</summary>
        public struct Spot
        {
            /// <summary>Worn bare by feet and wheels (1 in a way's middle, 0 a pace off its broken edge).</summary>
            public double Worn;
            /// <summary>In a rut (1 in its bottom).</summary>
            public double Rut;
            /// <summary>The grown crown between the ruts of a broad way.</summary>
            public double Crown;
            /// <summary>A wet hollow of the open moor (1 in its middle).</summary>
            public double Hollow;
            /// <summary>A bog pool: water that stands in a hollow's middle in any weather (the ground's own, drawn with it).</summary>
            public double Water;
            /// <summary>A low where rain gathers: a rut's low stretch (the weather's puddle lies there, not drawn here).</summary>
            public double Low;
            /// <summary>Heather's ground (1) against rough grass (0).</summary>
            public double Heath;
            /// <summary>The trampled verge beside a way.</summary>
            public double Verge;
        }

        public Spot At(double x, double z)
        {
            var s = new Spot();
            double nearest = double.MaxValue;
            foreach (Way way in Ways)
            {
                double d = Off(way.Points, x, z, out double along);
                // (the breadth swells and narrows along the way, and the edge is bitten by a finer noise: no two paces of it alike)
                double half = way.Width / 2 * (0.85 + 0.4 * N(along, 0, 9, 211)), edge = d - half + 0.8 * (N(x, z, 1.7, 223) - 0.5) + 0.3 * (N(x, z, 0.4, 227) - 0.5);
                double worn = 1 - Smooth(edge / 0.4 + 0.5);
                // (two ruts a cart's gauge apart where the way is broad enough for one (the leaguer's carts went this way), a single trodden line where it is a footpath)
                bool cart = way.Width >= 1.4;
                double gauge = cart ? Math.Min(0.62, way.Width * 0.36) : 0, wander = 0.12 * (N(along, 3, 6, 229) - 0.5);
                double r = (d - gauge - wander) / (cart ? 0.17 : 0.24), rut = Math.Exp(-r * r) * (0.55 + 0.45 * N(along, 7, 3.5, 233));
                double crown = cart ? Math.Exp(-(d / 0.28) * (d / 0.28)) * N(along, 11, 5, 239) : 0;
                if (worn > s.Worn) { s.Worn = worn; s.Rut = rut * worn; s.Crown = crown * worn; }
                nearest = Math.Min(nearest, d - half);
                // (rain gathers in a rut's low stretches)
                // (broader than the rut's own bottom: a puddle spreads over the rut's shoulders, and the weather lays its pools on a half-metre grid)
                double wide = (d - gauge - wander) / 0.42;
                double lies = Smooth((N(along, 13, 4.2, 241) - 0.56) / 0.1) * Math.Exp(-wide * wide) * worn;
                s.Low = Math.Max(s.Low, lies);
            }
            s.Verge = Ways.Count == 0 ? 0 : (1 - Smooth(nearest / 1.6)) * (1 - s.Worn);
            // (the open moor: heather in broad patches of its own, wet hollows where the heave is low; none of either on a way)
            double open = Smooth(nearest / 1.2), border = Smooth(Math.Min(Math.Min(x - X0, X1 - x), Math.Min(z - Z0, Z1 - z)) / 3);
            s.Heath = Smooth((0.6 * N(x, z, 15, 251) + 0.4 * N(x, z, 3.7, 257) - 0.46) / 0.14) * (1 - s.Worn) * (1 - 0.7 * s.Verge);
            double low = 0.65 * N(x, z, 10, 263) + 0.35 * N(x, z, 2.6, 269);
            s.Hollow = (1 - Smooth((low - 0.3) / 0.1)) * open * border;
            s.Water = Math.Max(s.Water, (1 - Smooth((low - 0.22) / 0.04)) * open * border);
            double clear = 1 - Kept(x, z);
            s.Hollow *= clear; s.Water *= clear;
            return s;
        }

        /// <summary>
        /// The drawn ground's height at a plan point (m). The men stand on the floor and the whole moor is walked, so the drawn ground is never more
        /// than <see cref="Over"/> over it (a barefoot man's soles, his prints, blood, a dropped thing, the fire's foot stay in sight), and on a worn
        /// way not over it at all; its shape goes DOWNWARD: the ruts, the hollows, the dips between the humps. The moor's roughness is the scans'
        /// relief and the tussocks'. (The first cut heaved it to 15 cm over the floor: a man waded in the ground to over his ankles.)
        /// </summary>
        public double High(double x, double z)
        {
            Spot s = At(x, z);
            // (the kit's heave, 0 to 0.12, as a share: the humps' tops at the bound, the dips between them under the floor)
            double heave = ScotsKit.MoorHeave(X0, X1, Z0, Z1, Keep, Clear, x, z) / 0.12;
            double open = Over - Dip * (1 - heave) * Math.Min(1, s.Verge > 0 ? 1 - s.Verge : 1) - 0.03 * s.Hollow;
            double way = 0.004 * s.Crown - 0.02 * s.Rut;
            double high = open + (way - open) * s.Worn;
            // (a pool lies level)
            if (s.Water > 0.5) high = PoolLevel;
            return Y + Math.Min(Over, high);
        }

        /// <summary>The most the drawn ground stands over the floor anywhere (m), and how deep the dips between the humps go under the humps' tops.</summary>
        public const double Over = 0.018, Dip = 0.05;

        /// <summary>A bog pool's surface over the floor (m): a man standing in one has it over his soles.</summary>
        public const double PoolLevel = 0.016;

        /// <summary>The height of the water's surface at a plan point where a bog pool stands, negative infinity where none does (for what wets
        /// a man standing in it: the viewer's wet book).</summary>
        public double Surface(double x, double z) => Holds(x, z) && At(x, z).Water > 0.5 ? Y + PoolLevel : double.NegativeInfinity;

        /// <summary>Where rain gathers on the stretch: the depth (m) under a low's rim, in the ruts' low stretches and the hollows round the
        /// pools; 0 outside one. For the weather's puddles (PlacePuddles.LayLows): this ground draws none of them.</summary>
        public double Lows(double x, double z)
        {
            if (!Holds(x, z)) return 0;
            Spot s = At(x, z);
            // (seen in the slot 12-25: a bog pool drawn by the ground alone stood as a black blot beside the rain's pale pools; in rain the weather's
            // sheet lies on it too, deepest of the lows, and the hollows round it fill a little later than they did)
            // (the coordinator, 12-25: "the track dies after ten metres; ruts with water in them would do it by night": every rut holds a little water
            // along its whole length in rain, more in its low stretches, so the two pale lines lead the eye to the castle)
            return 0.04 * Math.Max(Math.Max(Math.Max(s.Low, 0.55 * s.Rut), 0.7 * s.Hollow), 1.5 * s.Water);
        }

        /// <summary>The covers' shares at a plan point into <paramref name="into"/> (they sum to 1).</summary>
        public void Cover(double x, double z, float[] into)
        {
            Spot s = At(x, z);
            double water = s.Water;
            double earth = Math.Max(s.Worn * (1 - 0.75 * s.Crown), s.Hollow * 0.9) * (1 - water);
            double rest = Math.Max(0, 1 - water - earth);
            // (the fine grain: grass and heath never meet in a line)
            double heath = Math.Max(0, Math.Min(1, s.Heath + 0.5 * (N(x, z, 0.8, 271) - 0.5) * (s.Heath > 0.02 && s.Heath < 0.98 ? 1 : 0)));
            into[Heath] = (float)(rest * heath);
            into[Grass] = (float)(rest * (1 - heath));
            into[Earth] = (float)earth;
            into[Water] = (float)water;
        }

        /// <summary>How thick the grass stands at a plan point (0 none: a way's bare earth, water, off the stretch; 1 the open moor's). Heather's
        /// ground and the hollows keep some: the tussocks thin there, they do not stop.</summary>
        public double Blades(double x, double z)
        {
            if (!Holds(x, z)) return 0;
            Spot s = At(x, z);
            double edge = Smooth(Math.Min(Math.Min(x - X0, X1 - x), Math.Min(z - Z0, Z1 - z)) / 1.5);
            // (the coordinator, 12-25: "strewn too evenly, all of two sizes; moor grass stands in clumps and leaves bare wet lanes and heather
            // patches between; let them run together in places and be missing in others, and thin out toward the track". Three scales: broad
            // stands and bare lanes of tens of metres, clumps of a few metres in them that run together, and each tussock's own thickness)
            double stand = Smooth((0.62 * N(x, z, 21, 281) + 0.38 * N(x, z, 6.5, 283) - 0.4) / 0.16);
            double clump = 0.25 + 0.75 * Smooth((N(x, z, 3.1, 287) - 0.3) / 0.3);
            double own = 0.45 + 0.55 * N(x, z, 0.9, 293);
            double sward = stand * clump * own * (1 - 0.55 * s.Verge) * (1 - 0.5 * s.Heath);
            return Math.Min(1, edge * Math.Max(0, 1 - s.Worn * (1 - 0.6 * s.Crown) * 1.4) * (1 - s.Water) * (1 - 0.75 * s.Hollow) * sward * (1 - Kept(x, z)));
        }
    }
}
