using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A story place's file drawn as a Korean town's houses, whole and burnt (pure; 12-25, The Last Night): its "ground" solids each by its
    /// style (clay on wattle between posts, plank walls with their gaps, paper lattice, heated floors, boards on posts, yard walls, rubble,
    /// ash) and its "dress" list (roofs whole, burnt through, slid and fallen; beds of coals; what was left lying in the rooms and yards).
    /// The file is in the simulation's plan; <c>north</c> says how that plan's second axis lies in the picture, as for <see cref="ScotsPlace"/>.
    /// The walls a fire or a torch is to shine through are drawn with real gaps (planks apart, paper torn off its lattice, daub fallen from
    /// the wattle), so that one shadowed light behind them throws moving bars over a floor.
    /// </summary>
    public static class GiwaPlace
    {
        /// <summary>The coals' three surfaces (they breathe out of step: the viewer's materials), the dying glow, the ash, the soot-black plaster, black ice.</summary>
        public static readonly string[] Coals = { "ember-a", "ember-b", "ember-c" };
        public const string Dying = "ember-dim", Ash = "ash", Soot = "sootwall", Ice = "blackice", Charred = "charred";

        /// <summary>Everything of the file that is seen, into <paramref name="mesh"/>. <paramref name="skip"/>: solids the caller draws itself (by id).</summary>
        public static void Build(TownMesh mesh, DataNode file, Func<double, double> north, TownStyle style, double deep, Func<string, bool> skip = null, double shift = 0)
        {
            // (shift: the file's x less this is the picture's. The town's own plan is drawn at (x - its Shift, y, -z): a story on the town fight's ground gives
            // north z => -z and the town's Shift, and stands where the town round it is drawn)
            var lay = new Lay(mesh, north, style ?? Burnt(), deep) { Shift = shift };
            var drawn = new HashSet<string>();
            if (file.Has("dress")) foreach (DataNode piece in file["dress"].Items) if (piece.Has("id")) drawn.Add(piece["id"].Text());
            foreach (DataNode solid in file["ground"].Items)
            {
                string id = solid.Has("id") ? solid["id"].Text() : "";
                if (skip != null && skip(id)) continue;
                if (drawn.Contains(id)) continue;   // (a thing in a yard: its dress piece draws it)
                Solid(lay, solid, id);
            }
            if (file.Has("dress")) foreach (DataNode piece in file["dress"].Items) Dress(lay, piece);
        }

        /// <summary>
        /// What of the town itself the file stands again in its own state (its "replaces" boxes, in the town's plan): true of a town solid whose middle lies in one.
        /// For <see cref="TownPlan.Settings.Leave"/>, so the town's own drawing leaves those yards to this one.
        /// </summary>
        public static Func<TownSolid, bool> Replaced(DataNode file)
        {
            var boxes = new List<double[]>();
            if (file.Has("replaces")) foreach (DataNode r in file["replaces"].Items) { double[] at = Numbers(r["at"]), size = Numbers(r["size"]); boxes.Add(new[] { at[0] - size[0] / 2, at[0] + size[0] / 2, at[1] - size[1] / 2, at[1] + size[1] / 2 }); }
            return s =>
            {
                foreach (double[] b in boxes) if (s.At[0] > b[0] && s.At[0] < b[1] && s.At[1] > b[2] && s.At[1] < b[3]) return true;
                return false;
            };
        }

        /// <summary>The ground the story walks, in the town's plan (x0, x1, z0, z1): the bounds of what the file stands again. Null if it stands nothing.</summary>
        public static double[] Walked(DataNode file)
        {
            if (!file.Has("replaces") || file["replaces"].Count == 0) return null;
            double[] b = { double.MaxValue, double.MinValue, double.MaxValue, double.MinValue };
            foreach (DataNode r in file["replaces"].Items)
            {
                double[] at = Numbers(r["at"]), size = Numbers(r["size"]);
                b[0] = Math.Min(b[0], at[0] - size[0] / 2); b[1] = Math.Max(b[1], at[0] + size[0] / 2); b[2] = Math.Min(b[2], at[1] - size[1] / 2); b[3] = Math.Max(b[3], at[1] + size[1] / 2);
            }
            return b;
        }

        /// <summary>
        /// The paths trodden in the yards' snow (TownPlan.Settings.Paths: ax, az, bx, bz, half width, strength): from each gate, low gate and breach of a yard to the nearest
        /// opening of each house in it. The garrison went through every house last night, one man behind another; a hole one must creep through has no path to it.
        /// </summary>
        public static List<double[]> Paths(DataNode file)
        {
            var paths = new List<double[]>();
            if (!file.Has("ways") || !file.Has("houses")) return paths;
            foreach (DataNode way in file["ways"].Items)
            {
                string kind = way["kind"].Text();
                if (kind != "gate" && kind != "breach" && kind != "low") continue;
                double[] from = Numbers(way["at"]);
                foreach (DataNode house in file["houses"].Items)
                {
                    if (house["yard"].Text() != way["yard"].Text() || !house.Has("openings")) continue;
                    double[] to = null; double near = double.MaxValue;
                    foreach (DataNode o in house["openings"].Items)
                    {
                        double[] at = Numbers(o["at"]);
                        double d = (at[0] - from[0]) * (at[0] - from[0]) + (at[1] - from[1]) * (at[1] - from[1]);
                        if (d < near) { near = d; to = at; }
                    }
                    if (to != null && near > 1) paths.Add(new[] { from[0], from[1], to[0], to[1], kind == "gate" ? 0.5 : 0.4, kind == "gate" ? 0.95 : 0.8 });
                }
            }
            return paths;
        }

        /// <summary>The town's house style for a burnt winter night: thin snow, nothing lit.</summary>
        public static TownStyle Burnt() { TownStyle st = TownStyle.House(); st.Snow = 0.6; st.Lit = 0; st.SnowRope = true; return st; }

        private sealed class Lay
        {
            public readonly TownMesh M; public readonly Func<double, double> North; public readonly TownStyle St; public readonly double Deep;
            public readonly TownFrame Zero;
            public double Shift;
            public Lay(TownMesh m, Func<double, double> north, TownStyle st, double deep) { M = m; North = north; St = st; Deep = deep; Zero = new TownFrame(new P3(0, 0, 0), 0); }
            public P3 P(double x, double y, double z) => new P3(x - Shift, y, North(z));
            /// <summary>A box square to the plan.</summary>
            public void Box(string surface, double x0, double x1, double y0, double y1, double z0, double z1, double foot = 1, bool bottom = false, bool top = true)
            {
                double a = North(z0), b = North(z1);
                M.Box(surface, Zero, Math.Min(x0, x1) - Shift, Math.Max(x0, x1) - Shift, y0, y1, Math.Min(a, b), Math.Max(a, b), foot, bottom, top);
            }
            /// <summary>A frame at a plan point whose own x runs along the plan's x (<paramref name="alongX"/>) or its z: for shapes even about their middle.</summary>
            public TownFrame Along(double x, double y, double z, bool alongX) => new TownFrame(P(x, y, z), alongX ? 0 : 90);
            public void Pole(string surface, double x0, double y0, double z0, double x1, double y1, double z1, double r0, double r1, int sides = 5, bool cap = true) => M.Pole(surface, P(x0, y0, z0), P(x1, y1, z1), r0, r1, sides, cap);
        }

        private static int Seed(string id) { unchecked { int h = 17; foreach (char c in id) h = h * 31 + c; return h & 0x7fffffff; } }
        private static double H(int seed, int k, int salt) => TownMesh.Hash(seed % 9973, k, salt);
        private static double Num(DataNode n, string key, double or = 0) => n.Has(key) && n[key].IsNumber ? n[key].Number() : or;
        private static string Text(DataNode n, string key) => n.Has(key) && !n[key].IsNumber && !n[key].IsBool ? n[key].Text() : null;
        private static bool Flag(DataNode n, string key) => n.Has(key) && n[key].IsBool && n[key].Bool();
        private static double[] Numbers(DataNode list) { var v = new double[list.Count]; for (int i = 0; i < v.Length; i++) v[i] = list[i].Number(); return v; }

        // ---- the ground's solids

        private static void Solid(Lay l, DataNode solid, string id)
        {
            string kind = solid["kind"].Text(), style = Text(solid, "style");
            double yaw = Num(solid, "yaw");
            double[] at = Numbers(solid["at"]), size = Numbers(solid["size"]);
            bool quarter = kind == "ramp" && Math.Abs(Math.Abs(yaw) - Math.PI / 2) < 1e-3;
            if (!quarter && Math.Abs(yaw) > 1e-9) throw new NotSupportedException("giwa place: " + id + " is turned; the kit draws square-on solids");
            if (quarter) size = new[] { size[1], size[0] };
            double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, z0 = at[1] - size[1] / 2, z1 = at[1] + size[1] / 2;
            double bottom = Num(solid, "bottom");
            if (kind == "ramp") { Ramp(l, style, x0, x1, z0, z1, Math.Max(bottom, 0), Num(solid, "from"), Num(solid, "to"), quarter); return; }
            double top = Num(solid, "top");
            bool grounded = bottom <= 0.01;
            double low = grounded ? Math.Max(l.Deep, -0.6) : bottom;
            int seed = Seed(id);
            bool alongX = size[0] >= size[1];
            double len = alongX ? size[0] : size[1], thick = alongX ? size[1] : size[0];
            TownStyle st = l.St;
            switch (style)
            {
                case "over": case "trunk": case "rack": case "earth": return;
                case "yardwall":
                    if (!grounded || top < 1.2) { l.Box(st.Wall, x0, x1, low, top, z0, z1, 0.8); return; }
                    GiwaKit.YardWall(l.M, l.Along(at[0], 0, at[1], alongX), -len / 2, len / 2, thick, top, 0.5, st, 1, false);
                    // (12-25: the snow the wind has laid at a wall's foot, on one side of it by the seed: a long low swell, under a hand's height where a man treads,
                    // rounded and without an edge, so a yard is not one flat sheet meeting its walls in a line)
                    if (st.Snow > 0.1 && len > 2.4 && H(seed, 2, 71) < 0.6)
                    {
                        double along = Math.Min(len * 0.45, 1.1 + 1.6 * H(seed, 3, 71)), out_ = 0.45 + 0.35 * H(seed, 4, 71), side = H(seed, 5, 71) < 0.5 ? -1 : 1;
                        double slide = (H(seed, 6, 71) - 0.5) * (len - 2 * along), off = side * (thick / 2 + 0.05);
                        l.M.Lump(st.White, l.P(at[0] + (alongX ? slide : off), 0.0, at[1] + (alongX ? off : slide)), new P3(alongX ? along : out_, 0.17, alongX ? out_ : along), 0, 0.06, 0, seed, 0.1, 12, 3, null, 0, 0.55, true);
                    }
                    return;
                case "burnt":
                    if (id.Contains("slid") || id.Contains("beam")) return;   // (the slid roof's foot, the fallen beam: their dress pieces draw them)
                    if (kind == "slab") { l.Box(Charred, x0, x1, low, top - 0.03, z0, z1, 0.7); l.Box(Ash, x0, x1, top - 0.03, top, z0, z1); return; }
                    Stub(l, at[0], at[1], alongX, len, thick, low, top, seed);
                    return;
                case "paper": Lattice(l, at[0], at[1], alongX, len, thick, bottom, top, seed, 0.35); return;
                case "ondol": l.Box(st.Rubble, x0, x1, low, top - 0.04, z0, z1, 0.7); l.Box("floorpaper", x0 + 0.02, x1 - 0.02, top - 0.04, top, z0 + 0.02, z1 - 0.02); return;
                case "boards":
                    if (!grounded) { Boards(l, x0, x1, z0, z1, bottom, top, seed, id.Contains("pavilion") ? 0 : 1.9); return; }
                    l.Box(st.Rubble, x0 - 0.04, x1 + 0.04, low, top - 0.07, z0 - 0.04, z1 + 0.04, 0.7); Boards(l, x0, x1, z0, z1, top - 0.07, top, seed, 0);
                    return;
                case "ash": l.Box(Ash, x0, x1, low, top, z0, z1, 0.6); return;
                case "stone": l.Box(st.Stone, x0, x1, low, top, z0, z1, 0.75); if (st.Snow > 0.2 && H(seed, 1, 3) < 0.5) l.Box(st.White, x0 + 0.05, x1 - 0.1, top, top + 0.04, z0 + 0.06, z1 - 0.05); return;
                case "footing": l.Box(st.Rubble, x0, x1, low, top, z0, z1, 0.7); return;
                case "rubble": if (id.Contains("slid-heap")) Fallen(l, x0, x1, z0, z1, top, seed); else Heap(l, x0, x1, z0, z1, top, seed, kind == "wall"); return;
                case "loft": l.Box(st.Under, x0, x1, bottom, top, z0, z1, 0.6, true, false); return;
                case "citywall": l.Box("citystone", x0, x1, low, top, z0, z1, 0.8, !grounded); return;
                case "ice": l.Box(Ice, x0, x1, top - 0.02, top, z0, z1); return;
                case "tiles": l.Box(st.Tile, x0, x1, bottom, top, z0, z1, 0.8, true); l.Box(st.White, x0 + 0.2, x1 - 0.3, top, top + 0.05, z0 + 0.15, z1 - 0.2); return;
                case "wood": Logs(l, x0, x1, z0, z1, top, seed); return;
                case "snow": l.M.Lump(st.White, l.P(at[0], top * 0.2, at[1]), new P3(size[0] * 0.55, top * 0.9, size[1] * 0.55), 0, 0.12, 2, seed, 0.35, 10, 4, null, 0, 0.55, true); return;
                case "post": l.Pole(st.Column, at[0], 0, at[1], at[0], top, at[1], 0.17, 0.16, 8, false); l.Box(st.Stone, x0 - 0.1, x1 + 0.1, low, 0.22, z0 - 0.1, z1 + 0.1, 0.8); return;
                default: break;
            }
            // a house wall: clay on wattle between posts; a store's of planks; a kitchen's with its slatted vent
            if (kind == "slab") { l.Box(st.Stone, x0, x1, low, top, z0, z1, 0.75); return; }
            HouseWall(l, id, at[0], at[1], alongX, len, thick, low, top, seed);
        }

        private static void HouseWall(Lay l, string id, double cx, double cz, bool alongX, double len, double thick, double low, double top, int seed)
        {
            TownStyle st = l.St;
            TownFrame f = l.Along(cx, 0, cz, alongX);
            double h = len / 2, t = thick / 2;
            bool lintel = id.EndsWith("-l"), sill = id.EndsWith("-s"), store = id.Contains("-store"), kitchen = id.Contains("-kitchen");
            if (sill) { l.M.Box(st.Stone, f, -h, h, low, top, -t, t, 0.8); return; }
            if (lintel)
            {
                l.M.Box(st.Timber, f, -h - 0.06, h + 0.06, low, Math.Min(top, low + 0.16), -t - 0.02, t + 0.02, 0.8, true);
                if (top > low + 0.17) l.M.Box(store ? st.Plank : st.Wall, f, -h, h, low + 0.16, top, -t + 0.02, t - 0.02, 0.85, false, false);
                return;
            }
            double foot = Math.Min(top, low + 0.3);
            if (low < 0.4) { l.M.Box(st.Rubble, f, -h, h, Math.Min(low, -0.3), foot, -t - 0.03, t + 0.03, 0.7); } else foot = low;
            if (store) Planks(l, f, -h, h, foot, top - 0.14, t, seed);
            else if (kitchen && len > 1.0 && top - foot > 2.4 && (id.Contains("-end-") || id.Contains("-back-")))
            {
                // (the kitchen's vent: a band of upright slats under the plate, the smoke's way out and a light's way in)
                double v0 = foot + (top - foot) * 0.52, v1 = top - 0.34;
                l.M.Box(st.Wall, f, -h, h, foot, v0, -t + 0.02, t - 0.02, 0.8, false, true);
                l.M.Box(st.Wall, f, -h, h, v1, top - 0.14, -t + 0.02, t - 0.02, 0.9, true, false);
                for (double x = -h + 0.1; x < h - 0.05; x += 0.11) l.M.Box(st.Timber, f, x, x + 0.045, v0, v1, -0.03, 0.03, 0.9, false, false);
            }
            else Daub(l, f, -h, h, foot, top - 0.14, t, seed, id.Contains("n1-room-front") ? 0.6 : id.Contains("n1-") || H(seed, 7, 5) < 0.25 ? 0.22 : 0.06);
            l.M.Box(st.Timber, f, -h, h, top - 0.14, top, -t - 0.02, t + 0.02, 0.85, true);
            foreach (double x in new[] { -h, h }) l.M.Box(st.Column, f, x - 0.08, x + 0.08, foot, top - 0.14, -t - 0.03, t + 0.03, 0.75, false, false);
        }

        /// <summary>Clay on wattle in panels of about 0.6 m; a share of them have lost their clay in the heat and show the sticks, with the gaps between them.</summary>
        private static void Daub(Lay l, TownFrame f, double x0, double x1, double y0, double y1, double t, int seed, double bare)
        {
            int n = Math.Max(1, (int)Math.Round((x1 - x0) / 0.6));
            for (int k = 0; k < n; k++)
            {
                double a = x0 + (x1 - x0) * k / n, b = x0 + (x1 - x0) * (k + 1) / n;
                if (H(seed, k, 11) >= bare) { l.M.Box(l.St.Wall, f, a, b, y0, y1, -t + 0.02, t - 0.02, 0.8, false, false); continue; }
                // (the hole is the panel's middle height; clay still above and below it)
                double g0 = y0 + (y1 - y0) * (0.18 + 0.25 * H(seed, k, 12)), g1 = y0 + (y1 - y0) * (0.6 + 0.3 * H(seed, k, 13));
                l.M.Box(Soot, f, a, b, y0, g0, -t + 0.02, t - 0.02, 0.8, false, true);
                l.M.Box(Soot, f, a, b, g1, y1, -t + 0.02, t - 0.02, 0.9, true, false);
                Wattle(l, f, a, b, g0, g1, 0);
            }
        }

        /// <summary>Wattle bare: upright stakes and woven withes, with air between.</summary>
        private static void Wattle(Lay l, TownFrame f, double x0, double x1, double y0, double y1, double ragged)
        {
            for (double x = x0 + 0.05; x < x1 - 0.02; x += 0.13)
            {
                double up = y1 - ragged * TownMesh.Hash((int)(x * 100), (int)(y1 * 10), 15);
                l.M.Box(Charred, f, x - 0.014, x + 0.014, y0, Math.Max(y0 + 0.05, up), -0.014, 0.014, 0.9, false, false);
            }
            for (double y = y0 + 0.12; y < y1 - ragged; y += 0.2) l.M.Box(Charred, f, x0, x1, y - 0.011, y + 0.011, -0.03, -0.012, 0.9, true, true);
        }

        /// <summary>A plank wall, its boards shrunk apart: every board its own, some a finger from the next.</summary>
        private static void Planks(Lay l, TownFrame f, double x0, double x1, double y0, double y1, double t, int seed)
        {
            double x = x0 + 0.08; int k = 0;
            while (x < x1 - 0.08)
            {
                double wide = 0.17 + 0.07 * H(seed, k, 21), gap = H(seed, k, 22) < 0.45 ? 0.028 + 0.02 * H(seed, k, 23) : 0.006;
                double b = Math.Min(x1 - 0.08, x + wide);
                l.M.Box(l.St.Plank, f, x, b, y0, y1, -0.02, 0.02, 0.75, false, false);
                x = b + gap; k++;
            }
            foreach (double y in new[] { y0 + (y1 - y0) * 0.3, y0 + (y1 - y0) * 0.75 }) l.M.Box(l.St.Timber, f, x0, x1, y - 0.05, y + 0.05, 0.02, 0.05, 0.8, true);
        }

        /// <summary>A paper door or window: a lattice of thin timber, its paper on in places and torn or burnt off in others (<paramref name="torn"/> the share gone).</summary>
        private static void Lattice(Lay l, double cx, double cz, bool alongX, double len, double thick, double y0, double y1, int seed, double torn)
        {
            TownFrame f = l.Along(cx, 0, cz, alongX);
            double h = len / 2;
            l.M.Box(l.St.Timber, f, -h, h, y0, y0 + 0.07, -0.03, 0.03, 0.8); l.M.Box(l.St.Timber, f, -h, h, y1 - 0.07, y1, -0.03, 0.03, 0.9, true);
            foreach (double x in new[] { -h, h }) l.M.Box(l.St.Timber, f, x - 0.035, x + 0.035, y0, y1, -0.03, 0.03, 0.8, false, false);
            int cols = Math.Max(2, (int)Math.Round(len / 0.14)), rows = Math.Max(2, (int)Math.Round((y1 - y0) / 0.16));
            for (int i = 1; i < cols; i++) { double x = -h + len * i / cols; l.M.Box(l.St.Timber, f, x - 0.008, x + 0.008, y0 + 0.07, y1 - 0.07, -0.012, 0.012, 0.9, false, false); }
            for (int j = 1; j < rows; j++) { double y = y0 + (y1 - y0) * j / rows; l.M.Box(l.St.Timber, f, -h, h, y - 0.008, y + 0.008, -0.014, 0.014, 0.9, true, true); }
            // (the paper: whole squares where it holds; where a patch is gone a run of squares is open together, as paper tears)
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    if (TownMesh.Hash(seed % 997 + i / 2, j / 3, 31) < torn) continue;
                    double a = -h + len * i / cols, b = -h + len * (i + 1) / cols, c = y0 + (y1 - y0) * j / rows, d = y0 + (y1 - y0) * (j + 1) / rows;
                    l.M.Quad(l.St.Paper, f.P(a, c, 0), f.P(b, c, 0), f.P(b, d, 0), f.P(a, d, 0), f.Way(0, 0, 1));
                    l.M.Quad(l.St.Paper, f.P(b, c, -0.002), f.P(a, c, -0.002), f.P(a, d, -0.002), f.P(b, d, -0.002), f.Way(0, 0, -1));
                }
        }

        /// <summary>What a fire left of a wall: clay black with soot to about half its height, the wattle's sticks standing over it, a post burnt to a point.</summary>
        private static void Stub(Lay l, double cx, double cz, bool alongX, double len, double thick, double low, double top, int seed)
        {
            TownFrame f = l.Along(cx, 0, cz, alongX);
            double h = len / 2, t = thick / 2, clay = low + (top - low) * (0.45 + 0.3 * H(seed, 1, 41)), lean = clay - 0.25 * H(seed, 2, 41);
            l.M.Box(l.St.Rubble, f, -h, h, Math.Min(low, -0.3), Math.Max(low, 0.25), -t - 0.03, t + 0.03, 0.7);
            l.M.Beam(Soot, f, -h, h, Math.Max(low, 0.25), Math.Max(low, 0.25), clay, lean, -t + 0.02, t - 0.02, 0.7);
            if (top - clay > 0.15) Wattle(l, f, -h, h, Math.Min(clay, lean) - 0.05, top, 0.5 * (top - clay));
            if (H(seed, 3, 41) < 0.55)
            {
                double x = H(seed, 4, 41) < 0.5 ? -h : h, up = top + 0.3 + 1.1 * H(seed, 5, 41);
                l.M.Pole(Charred, f.P(x, Math.Max(low, 0), 0), f.P(x + 0.06 * (H(seed, 6, 41) - 0.5), up, 0.05 * (H(seed, 7, 41) - 0.5)), 0.085, 0.02, 6, true);
            }
        }

        /// <summary>Floor boards (each its own, a crack between), and where <paramref name="posts"/> is over 0 the posts and joists they lie on, that spacing apart.</summary>
        private static void Boards(Lay l, double x0, double x1, double z0, double z1, double y0, double y1, int seed, double posts)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            double a0 = alongX ? z0 : x0, a1 = alongX ? z1 : x1; int k = 0;
            for (double a = a0; a < a1 - 0.02; k++)
            {
                double b = Math.Min(a1, a + 0.24 + 0.08 * H(seed, k, 51));
                if (alongX) l.Box(l.St.Plank, x0, x1, y1 - 0.04, y1, a + 0.004, b - 0.004, 0.8, true); else l.Box(l.St.Plank, a + 0.004, b - 0.004, y1 - 0.04, y1, z0, z1, 0.8, true);
                a = b;
            }
            if (posts <= 0) { if (y1 - y0 > 0.05) l.Box(l.St.Timber, x0, x1, y0, y1 - 0.04, z0, z1, 0.7, true, false); return; }
            int nx = Math.Max(1, (int)Math.Round((x1 - x0) / posts)), nz = Math.Max(1, (int)Math.Round((z1 - z0) / posts));
            for (int i = 0; i <= nx; i++)
            {
                double x = x0 + 0.1 + (x1 - x0 - 0.2) * i / nx;
                l.Box(l.St.Timber, x - 0.06, x + 0.06, y1 - 0.2, y1 - 0.04, z0, z1, 0.7, true, false);
                for (int j = 0; j <= nz; j++)
                {
                    double z = z0 + 0.1 + (z1 - z0 - 0.2) * j / nz;
                    l.Box(l.St.Column, x - 0.08, x + 0.08, 0.2, y1 - 0.2, z - 0.08, z + 0.08, 0.7, false, false);
                    l.Box(l.St.Stone, x - 0.17, x + 0.17, -0.3, 0.2, z - 0.17, z + 0.17, 0.8);
                }
            }
        }

        /// <summary>Rubble: a wall come down in a heap of stones and clay, snow in its hollows. <paramref name="high"/>: a heap that shuts a way, its crest near the solid's top.</summary>
        private static void Heap(Lay l, double x0, double x1, double z0, double z1, double top, int seed, bool high)
        {
            double w = x1 - x0, d = z1 - z0;
            l.M.Lump(l.St.Rubble, l.P((x0 + x1) / 2, top * 0.15, (z0 + z1) / 2), new P3(w * 0.56, top * (high ? 0.8 : 0.9), d * 0.56), 0, 0.2, 3, seed, 0.3, 12, 5, l.St.White, l.St.Snow, 0.6);
            int n = (int)Math.Min(40, Math.Max(4, w * d * 2.2));
            for (int k = 0; k < n; k++)
            {
                double u = H(seed, k, 61), v = H(seed, k, 62), s = 0.14 + 0.2 * H(seed, k, 63), fall = 1 - 2.2 * ((u - 0.5) * (u - 0.5) + (v - 0.5) * (v - 0.5));
                l.M.Lump(H(seed, k, 64) < 0.25 ? l.St.Wall : l.St.Rubble, l.P(x0 + w * u, Math.Max(0.05, top * Math.Max(0.1, fall) * (high ? 1 : 0.8)), z0 + d * v), new P3(s, s * 0.7, s * 0.85), 360 * H(seed, k, 65), 0.25, 2, seed + k, 0.1, 6, 3);
            }
        }

        /// <summary>
        /// (12-26) What came down with a roof, heaped: clay and broken tile, sherds lying every way on it, burnt beam ends in it, snow on its crown. No flat face; nothing
        /// stands over the solid's top by more than a sherd, for a man steps out over it.
        /// </summary>
        private static void Fallen(Lay l, double x0, double x1, double z0, double z1, double top, int seed)
        {
            double w = x1 - x0, d = z1 - z0;
            l.M.Lump(l.St.Rubble, l.P((x0 + x1) / 2, top * 0.15, (z0 + z1) / 2), new P3(w * 0.58, top * 0.88, d * 0.62), 0, 0.22, 0, seed, 0.3, 14, 5, l.St.White, l.St.Snow * 0.6, 0.75, true);
            for (int k = 0; k < 30; k++)
            {
                double u = H(seed, k, 121), v = H(seed, k, 122), s = 0.08 + 0.12 * H(seed, k, 123), fall = Math.Max(0.15, 1 - 2.4 * ((u - 0.5) * (u - 0.5) + (v - 0.5) * (v - 0.5)));
                l.M.Lump(H(seed, k, 124) < 0.8 ? l.St.Tile : l.St.Rubble, l.P(x0 - 0.08 + (w + 0.16) * u, top * fall * 0.92, z0 - 0.1 + (d + 0.2) * v), new P3(s, s * 0.28, s * 0.62), 360 * H(seed, k, 125), 0.2, 2, seed + k, 0.1, 6, 3);
            }
            for (int k = 0; k < 4; k++)
            {
                // (a beam's burnt end, lying in the heap and out of its yard side)
                double x = x0 + w * (0.15 + 0.7 * H(seed, k, 126)), lean = (H(seed, k, 127) - 0.5) * 0.7, y = top * (0.3 + 0.35 * H(seed, k, 128));
                l.Pole(Charred, x, y + 0.08, z1 - 0.05, x + lean, Math.Max(0.06, y - 0.2), z0 - 0.25 - 0.3 * H(seed, k, 129), 0.06, 0.035, 5);
            }
            if (l.St.Snow > 0.2) l.M.Lump(l.St.White, l.P((x0 + x1) / 2 + w * 0.1 * (H(seed, 1, 130) - 0.5), top * 0.9, (z0 + z1) / 2), new P3(w * 0.36, 0.06, d * 0.4), 0, 0.15, 0, seed, 0.0, 10, 3, null, 0, 0.55, true);
        }

        /// <summary>Split wood stacked: rows of billets end on.</summary>
        private static void Logs(Lay l, double x0, double x1, double z0, double z1, double top, int seed)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1; int k = 0;
            for (double y = 0.07; y < top; y += 0.13)
                for (double a = a0 + 0.07; a < a1; a += 0.14, k++)
                {
                    double r = 0.055 + 0.015 * H(seed, k, 71);
                    if (alongX) l.Pole("log", a, y, z0 + 0.03 * H(seed, k, 72), a, y, z1 - 0.03 * H(seed, k, 73), r, r, 5);
                    else l.Pole("log", x0 + 0.03 * H(seed, k, 72), y, a, x1 - 0.03 * H(seed, k, 73), y, a, r, r, 5);
                }
            if (l.St.Snow > 0.2) l.Box(l.St.White, x0 + 0.05, x1 - 0.05, top, top + 0.06, z0 + 0.05, z1 - 0.05);
        }

        private static void Ramp(Lay l, string style, double x0, double x1, double z0, double z1, double bottom, double from, double to, bool quarter)
        {
            // a fallen roof as a slope: its tiles, and its rafters under it
            string surface = style == "tiles" ? l.St.Tile : l.St.Rubble;
            P3 a, b, c, d;
            if (!quarter) { a = l.P(x0, from, z0); b = l.P(x1, to, z0); c = l.P(x1, to, z1); d = l.P(x0, from, z1); }
            else { a = l.P(x0, from, z0); b = l.P(x1, from, z0); c = l.P(x1, to, z1); d = l.P(x0, to, z1); }
            P3 up = P3.Cross(b - a, d - a); if (up.Y < 0) up = -up;
            l.M.Quad(surface, a, b, c, d, up); l.M.Quad(l.St.Under, a - P3.Up * 0.12, b - P3.Up * 0.12, c - P3.Up * 0.12, d - P3.Up * 0.12, -up);
            l.M.Quad(l.St.White, P3.Lerp(a, b, 0.1) + P3.Up * 0.03, P3.Lerp(a, b, 0.8) + P3.Up * 0.03, P3.Lerp(d, c, 0.9) + P3.Up * 0.03, P3.Lerp(d, c, 0.2) + P3.Up * 0.03, up);
        }

        // ---- the dress

        private static void Dress(Lay l, DataNode n)
        {
            string kind = n["kind"].Text(), id = Text(n, "id") ?? kind;
            int seed = Seed(id);
            double[] at = n.Has("at") ? Numbers(n["at"]) : null, size = n.Has("size") ? Numbers(n["size"]) : null;
            double y0 = 0, y1 = 0;
            if (n.Has("y")) { if (n["y"].IsNumber) y0 = y1 = n["y"].Number(); else { double[] y = Numbers(n["y"]); y0 = y[0]; y1 = y[1]; } }
            TownStyle st = l.St;
            switch (kind)
            {
                case "roof": Roof(l, n, at, size, seed); break;
                case "embers": Embers(l, at[0], at[1], y0, size[0], size[1], seed, Flag(n, "dying")); break;
                case "beam":
                {
                    var p = new List<double>(); foreach (DataNode q in n["points"].Items) foreach (DataNode v in q.Items) p.Add(v.Number());
                    double r = Num(n, "thick", 0.22) / 2;
                    for (int k = 0; k + 5 < p.Count; k += 3)
                    {
                        l.Pole(Charred, p[k], p[k + 1], p[k + 2], p[k + 3], p[k + 4], p[k + 5], r, r * 0.9, 6);
                        if (Num(n, "glow") > 0) l.Pole(Dying, p[k], p[k + 1] - r * 0.55, p[k + 2], p[k + 3], p[k + 4] - r * 0.55, p[k + 5], r * 0.62, r * 0.5, 5, false);
                    }
                    break;
                }
                case "slidroof":
                {
                    // the slope that slid: its head against the wall 1.45 over the floor line, its eave in the yard.
                    // (12-26, the coordinator: it stood as one grey plate with a hole. A roof that came down: courses of tiles, a column of them slipped here and there, many
                    // gone, most of all toward the eave and round two holes; the laths and the charred rafters showing where they are gone, some rafters burnt off short;
                    // the eave broken into the snow, sherds before it; what snow did not slide off lying in a few drifts and banked at the foot)
                    double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, zh = at[1] + size[1] * 0.58, zf = at[1] - size[1] * 0.42, yh = Math.Min(y1, 2.3), yf = 0.12;
                    // (lane C, 12-26: drawn as one straight slope from the yard to the wall it went through the man who creeps under it, a rafter across his body. It lies
                    // where the solids have it: its upper part nearly level over the veranda, nothing of it under 2.05 there (the solid n1-slid-roof is 2.05 to 2.25, the
                    // tunnel under it 1.2 high), its back broken over the fallen eave (a wall to 1.55 at z 24.65 to 24.9), the lower part hanging from the break into the
                    // yard. East of the ridge beam, where nothing holds it and no one goes under it, the break sags lower)
                    double zk = zf + 0.36, zl = zf - 0.3, hold = x0 + 1.25;
                    double Knee(double u) { double x = x0 + (x1 - x0) * u; return x <= hold ? 2.24 : 2.24 - 0.55 * Math.Min(1, (x - hold) / 1.6); }
                    double Head(double u) => Math.Max(yh + 0.04, Knee(u) + 0.08);
                    double low = Math.Sqrt((zk - zl) * (zk - zl) + 2.1 * 2.1), high = zh - zk, slope = low + high, tk = low / slope;
                    int cols = Math.Max(4, (int)Math.Round(size[0] / 0.3)), courses = Math.Max(4, (int)Math.Round(slope / 0.28));
                    P3 Bare(double u, double t)
                    {
                        double x = x0 + (x1 - x0) * u;
                        return t < tk ? P3.Lerp(l.P(x, yf, zl), l.P(x, Knee(u), zk), t / tk) : P3.Lerp(l.P(x, Knee(u), zk), l.P(x, Head(u), zh), (t - tk) / (1 - tk));
                    }
                    P3 Up(double u, double t)
                    {
                        P3 along = t < tk ? Bare(u, tk) - Bare(u, 0) : Bare(u, 1) - Bare(u, tk), n = P3.Cross(Bare(1, 0) - Bare(0, 0), along);
                        return (n.Y < 0 ? -n : n).Unit;
                    }
                    P3 On(double u, double t, double lift) => Bare(u, t) + Up(u, t) * lift;
                    double h1u = 0.2 + 0.2 * H(seed, 1, 91), h1t = 0.45 + 0.25 * H(seed, 2, 91), h2u = 0.62 + 0.25 * H(seed, 3, 91), h2t = 0.3 + 0.3 * H(seed, 4, 91);
                    bool Gone(int col, int row)
                    {
                        double u = (col + 0.5) / cols, t = (row + 0.5) / courses;
                        double hole = Math.Min(Math.Sqrt((u - h1u) * (u - h1u) * 4 + (t - h1t) * (t - h1t)), Math.Sqrt((u - h2u) * (u - h2u) * 4 + (t - h2t) * (t - h2t)));
                        if (hole < 0.16) return true;
                        return H(seed, col * 53 + row, 92) < 0.14 + 0.62 * (1 - t) * (1 - t) * (1 - t) + (hole < 0.28 ? 0.35 : 0);
                    }
                    for (int col = 0; col < cols; col++)
                    {
                        double u0 = col / (double)cols, u1 = (col + 1) / (double)cols, slip = H(seed, col, 93) < 0.3 ? 0.2 + 0.7 * H(seed, col, 94) : 0.08 * H(seed, col, 94);
                        for (int row = 0; row < courses; row++)
                        {
                            if (Gone(col, row)) continue;
                            double t0 = Math.Max(0.0, (row - slip) / courses), t1 = Math.Min(1.0, t0 + 1.18 / courses); if (t0 < tk && t1 > tk) { if (tk - t0 > t1 - tk) t1 = tk - 1e-4; else t0 = tk; }
                            P3 up = Up((u0 + u1) / 2, (t0 + t1) / 2);
                            double skew = 0.012 * (H(seed, col * 53 + row, 95) - 0.5);
                            // (a tile: its lower edge proud over the course below, a hair askew)
                            P3 p0 = On(u0 + 0.004, t0, 0.055 + skew), p1 = On(u1 - 0.004, t0, 0.055 - skew), p2 = On(u1 - 0.004, t1, 0.02), p3 = On(u0 + 0.004, t1, 0.02);
                            l.M.Quad(st.Tile, p0, p1, p2, p3, up);
                            l.M.Quad(st.Under, p1, p0, p3, p2, -up);
                            l.M.Quad(st.Tile, On(u0 + 0.004, t0, 0.0), On(u1 - 0.004, t0, 0.0), p1, p0, (Bare(u0, t0) - Bare(u0, t1)).Unit);
                            // (the round tile over the joint, where both its neighbours lie)
                            if (col + 1 < cols && !Gone(col + 1, row) && H(seed, col * 53 + row, 96) < 0.85) l.M.Pole(st.Tile, On(u1, t0, 0.075), On(u1, t1, 0.05), 0.05, 0.045, 4, false, 0.85);
                        }
                    }
                    // the laths across, each in lengths, some burnt away; the rafters under them, some burnt off short
                    for (int row = 0; row <= courses; row++)
                        for (int part = 0; part < cols; part += 3)
                            if (H(seed, row * 17 + part, 97) < 0.78) l.M.Pole(Charred, On(part / (double)cols, row / (double)courses, -0.015), On(Math.Min(cols, part + 3) / (double)cols, row / (double)courses, -0.015), 0.016, 0.016, 4, false);
                    int rafters = Math.Max(2, (int)(size[0] / 0.5));
                    for (int k = 0; k <= rafters; k++)
                    {
                        double u = k / (double)rafters, to = H(seed, k, 98) < 0.3 ? 0.5 + 0.35 * H(seed, k, 99) : 1, from = H(seed, k, 100) < 0.25 ? 0.12 + 0.15 * H(seed, k, 101) : 0;
                        // (in two lengths, broken at the roof's back; the lower hangs)
                        if (from < tk) l.M.Pole(Charred, On(u, from, -0.09), On(u, Math.Min(to, tk - 0.01), -0.09), 0.055, 0.05, 5, true);
                        if (to > tk) l.M.Pole(Charred, On(u, Math.Max(from, tk + 0.01), -0.09), On(u, to, -0.09), 0.055, 0.05, 5, true);
                    }
                    // the snow that stayed, and the eave in the yard: a bank at its foot, sherds before it
                    for (int k = 0; k < 4 && st.Snow > 0.2; k++)
                    {
                        double u = 0.12 + 0.76 * H(seed, k, 102), t = 0.35 + 0.55 * H(seed, k, 103);
                        if (!Gone((int)(u * cols), (int)(t * courses))) l.M.Lump(st.White, On(u, t, 0.05), new P3(0.3 + 0.35 * H(seed, k, 104), 0.07, 0.25 + 0.2 * H(seed, k, 105)), 0, 0.1, 0, seed + k, 0.0, 10, 3, null, 0, 0.55, true);
                    }
                    if (st.Snow > 0.2) l.M.Lump(st.White, l.P(at[0], 0.0, zl - 0.1), new P3(size[0] * 0.5, 0.16, 0.42), 0, 0.12, 0, seed, 0.0, 16, 3, null, 0, 0.55, true);
                    for (int k = 0; k < 16; k++)
                    {
                        double sx = x0 + size[0] * H(seed, k, 106), sz = zl + 0.1 - 0.85 * H(seed, k, 107) * H(seed, k, 107), big = 0.07 + 0.1 * H(seed, k, 108);
                        l.M.Lump(st.Tile, l.P(sx, 0.1 + 0.08 * H(seed, k, 109), sz), new P3(big, big * 0.3, big * 0.65), 360 * H(seed, k, 110), 0.2, 2, seed + k, 0.1, 6, 3);
                    }
                    break;
                }
                case "jars":
                {
                    int count = (int)Num(n, "count", 5), broken = (int)Num(n, "broken");
                    GiwaKit.Jars(l.M, l.Along(at[0], y0, at[1], true), Math.Max(1, count - broken), st, 2, seed);
                    for (int k = 0; k < broken; k++)   // (the broken ones: a foot of a jar and its shards)
                    {
                        double x = at[0] + (H(seed, k, 91) - 0.5) * size[0], z = at[1] + (H(seed, k, 92) - 0.5) * size[1];
                        l.M.Lump("onggi", l.P(x, y0 + 0.1, z), new P3(0.26, 0.16, 0.26), 0, 0.2, 2, seed + k, 0.5, 8, 2);
                        for (int j = 0; j < 4; j++) l.Box("onggi", x + H(seed, k * 4 + j, 93) - 0.5, x + H(seed, k * 4 + j, 93) - 0.5 + 0.14, y0, y0 + 0.02, z + H(seed, k * 4 + j, 94) - 0.5, z + H(seed, k * 4 + j, 94) - 0.5 + 0.1);
                    }
                    break;
                }
                case "well":
                    for (int s = 0; s < 4; s++) l.M.Box(st.Stone, l.Along(at[0], 0, at[1], true).Child(0, 0, 0, 90 * s), -0.65, 0.65, -0.3, 0.8, 0.45, 0.65, 0.75);
                    l.Box("dark", at[0] - 0.45, at[0] + 0.45, 0.3, 0.32, at[1] - 0.45, at[1] + 0.45);
                    break;
                case "tree":
                    // (12-26, the coordinator: a trunk with straight spikes. The town's own winter tree, bare: it forks, bends and carries snow on its boughs)
                    GiwaKit.RustTree(l.M, l.Along(at[0], 0, at[1], true).P(0, 0, 0), y1, st, 2, seed, 0, null, "rustleaf", Text(n, "burnt") != null ? Charred : "bark");
                    break;
                case "rack":
                {
                    bool alongX = size[0] >= size[1]; double h = Math.Max(size[0], size[1]) / 2;
                    TownFrame f = l.Along(at[0], 0, at[1], alongX);
                    foreach (double x in new[] { -h, 0, h }) l.M.Pole("log", f.P(x, 0, 0), f.P(x, y1, 0), 0.04, 0.035, 5, true);
                    foreach (double y in new[] { y1 - 0.05, y1 * 0.6 }) l.M.Pole("log", f.P(-h - 0.1, y, 0), f.P(h + 0.1, y, 0), 0.025, 0.025, 5, true);
                    // (12-26, the coordinator: the washing a stiff board. Cloth now, hung over the lower rail by its top edge, in the place's wind and frost: HungFlags)
                    for (int k = 0; k < 3; k++)
                    {
                        if (H(seed, k, 111) >= 0.7) continue;
                        double x = -h + 0.3 + (2 * h - 1.2) * k / 2, drop = 0.75 + 0.3 * H(seed, k, 113); string cloth = H(seed, k, 112) < 0.5 ? "palecloth" : "hemp";
                        // (seen 12-26: the place's hung cloth, HungFlags, is not drawn in the story's ground, cause not found. Until it is: the cloth frozen as it hung,
                        // a sheet sagging between its three pegs, in folds that deepen downward, its hem uneven and blown a little off the plumb; it does not move)
                        l.M.Box(cloth, f, x, x + 0.7, y1 * 0.6 - 0.03, y1 * 0.6 + 0.032, -0.032, 0.032, 0.9);
                        const int across = 10, down = 6; double phase = 6.28 * H(seed, k, 114), lean = 0.05 + 0.08 * H(seed, k, 115);
                        P3 At(int a, int b)
                        {
                            double u = a / (double)across, v = b / (double)down, span = u * 2 - Math.Floor(u * 2);
                            double y = y1 * 0.6 - 0.02 - 0.045 * Math.Sin(Math.PI * span) * (1 - v * 0.5) - drop * v * (1 - 0.07 * Math.Sin(u * 7 + phase));
                            return f.P(x + 0.7 * u + 0.02 * v * Math.Sin(u * 5 + phase), y, 0.034 + lean * v * v + 0.04 * v * Math.Sin(u * 9.4 + phase) + 0.012 * Math.Sin(u * 23 + phase * 2));
                        }
                        for (int a = 0; a < across; a++)
                            for (int b = 0; b < down; b++)
                            {
                                P3 p00 = At(a, b), p10 = At(a + 1, b), p11 = At(a + 1, b + 1), p01 = At(a, b + 1), face = P3.Cross(p10 - p00, p01 - p00).Unit;
                                l.M.Quad(cloth, p00, p10, p11, p01, face);
                                l.M.Quad(cloth, p10, p00, p01, p11, -face);
                            }
                    }
                    break;
                }
                case "cart":
                {
                    bool alongX = size[0] >= size[1], burnt = Flag(n, "burnt"); double h = Math.Max(size[0], size[1]) / 2, w = Math.Min(size[0], size[1]) / 2;
                    TownFrame f = l.Along(at[0], 0, at[1], alongX); string wood = burnt ? Charred : "log";
                    l.M.Box(wood, f, -h + 0.3, h - 0.5, 0.62, 0.7, -w + 0.12, w - 0.12, 0.8, true);
                    foreach (double z in new[] { -w + 0.05, w - 0.05 })
                    {
                        for (int k = 0; k < 8; k++) { double a = Math.PI * 2 * k / 8; l.M.Pole(wood, f.P(-0.1, 0.55, z), f.P(-0.1 + 0.55 * Math.Cos(a), 0.55 + 0.55 * Math.Sin(a), z), 0.025, 0.025, 4); l.M.Pole(wood, f.P(-0.1 + 0.55 * Math.Cos(a), 0.55 + 0.55 * Math.Sin(a), z), f.P(-0.1 + 0.55 * Math.Cos(a + Math.PI / 4), 0.55 + 0.55 * Math.Sin(a + Math.PI / 4), z), 0.035, 0.035, 4); }
                        l.M.Pole(wood, f.P(-h + 0.3, 0.66, z * 0.8), f.P(h, burnt ? 0.1 : 0.5, z * 0.5), 0.04, 0.035, 5, true);
                    }
                    if (burnt) Embers(l, at[0], at[1], 0.05, 0.8, 0.6, seed, true);
                    break;
                }
                case "shed":
                {
                    // a lean-to come down: its roof flat on what was under it, the posts across it
                    double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, z0 = at[1] - size[1] / 2, z1 = at[1] + size[1] / 2;
                    l.Box(Charred, x0, x1, 0.0, y1 * 0.5, z0, z1, 0.6);
                    l.M.Quad(st.Tile, l.P(x0 - 0.2, y1 * 0.6, z0 - 0.2), l.P(x1 + 0.2, y1, z0 - 0.2), l.P(x1 + 0.2, y1 * 0.9, z1 + 0.2), l.P(x0 - 0.2, y1 * 0.5, z1 + 0.2), P3.Up);
                    for (int k = 0; k < 5; k++) l.Pole(Charred, x0 + size[0] * H(seed, k, 121), y1 * 0.7, z0 - 0.3, x0 + size[0] * H(seed, k, 122), y1 + 0.1 + 0.5 * H(seed, k, 123), z1 + 0.4, 0.06, 0.03, 5);
                    break;
                }
                case "dung": l.M.Lump("dark", l.P(at[0], 0.05, at[1]), new P3(size[0] * 0.55, y1, size[1] * 0.55), 0, 0.15, 2, seed, 0.3, 10, 4, st.White, st.Snow * 0.6, 0.7); break;
                case "boat":
                {
                    bool alongX = size[0] >= size[1]; double h = Math.Max(size[0], size[1]) / 2, w = Math.Min(size[0], size[1]) / 2;
                    TownFrame f = l.Along(at[0], 0, at[1], alongX);   // (a river boat keel up for the winter)
                    l.M.Beam("boatwood", f, -h, 0, 0.0, 0.0, 0.2, y1, -w, w, 0.7); l.M.Beam("boatwood", f, 0, h, 0.0, 0.0, y1, 0.25, -w, w, 0.7);
                    if (st.Snow > 0.2) l.M.Box(st.White, f, -h * 0.7, h * 0.6, y1 - 0.02, y1 + 0.05, -w * 0.6, w * 0.6);
                    break;
                }
                case "drift":
                    // (12-25: soft: no flat cuts in it (the two joints made a boulder under snow), and a low wide skirt so it runs out into the yard without a foot line)
                    l.M.Lump(st.White, l.P(at[0], 0.02, at[1]), new P3(size[0] * 0.6, Math.Max(0.2, y1), size[1] * 0.6), 0, 0.1, 0, seed, 0.35, 14, 5, null, 0, 0.55, true);
                    l.M.Lump(st.White, l.P(at[0], 0.0, at[1]), new P3(size[0] * 0.95, 0.5 * Math.Max(0.2, y1), size[1] * 0.95), 0, 0.08, 0, seed + 1, 0.1, 14, 3, null, 0, 0.55, true);
                    break;
                case "fallenwall":
                {
                    double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, z0 = at[1] - size[1] / 2, z1 = at[1] + size[1] / 2;
                    Heap(l, x0, x1, z0, z1, y1, seed, true);
                    for (int k = 0; k < 6; k++) l.Pole(Charred, x0 + size[0] * H(seed, k, 131), y1 * 0.4, z0 + size[1] * H(seed, k, 132), x0 + size[0] * H(seed, k, 133), y1 * (0.9 + 0.6 * H(seed, k, 134)), z0 + size[1] * H(seed, k, 135), 0.07, 0.03, 5);
                    for (int k = 0; k < 10; k++) { double x = x0 + size[0] * H(seed, k, 136), z = z0 + size[1] * H(seed, k, 137); l.Box(st.Tile, x, x + 0.3, y1 * 0.7, y1 * 0.7 + 0.03, z, z + 0.24); }
                    break;
                }
                case "culvert":
                {
                    double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, z0 = at[1] - size[1] / 2, z1 = at[1] + size[1] / 2;
                    foreach (double z in new[] { z0 - 0.02, z1 + 0.02 })   // (its two mouths: jambs and a lintel of dressed stone)
                    {
                        l.Box(st.Stone, x0 - 0.3, x0, -0.3, y1 + 0.05, z - 0.08, z + 0.08, 0.8); l.Box(st.Stone, x1, x1 + 0.3, -0.3, y1 + 0.05, z - 0.08, z + 0.08, 0.8);
                        l.Box(st.Coping, x0 - 0.4, x1 + 0.4, y1, y1 + 0.3, z - 0.1, z + 0.1, 0.85, true);
                    }
                    l.Box("dark", x0, x1, y1 - 0.01, y1, z0, z1, 1, true, false);
                    break;
                }
                case "pavilion":
                    GiwaKit.Roof(l.M, l.Along(at[0], y0, at[1], size[0] >= size[1]), Math.Max(size[0], size[1]), Math.Min(size[0], size[1]), y1 - y0, st, 1);
                    break;
                // ---- what was left lying in the rooms
                case "hearth":
                    l.Box(Soot, at[0] - 0.7, at[0] + 0.7, y0, y0 + 0.55, at[1] - 0.45, at[1] + 0.45, 0.7);
                    l.M.Lump("dark", l.P(at[0], y0 + 0.62, at[1]), new P3(0.36, 0.2, 0.36), 0, 0, 0, seed, 0.3, 10, 3);
                    l.Box("dark", at[0] - 0.2, at[0] + 0.2, y0 + 0.1, y0 + 0.4, at[1] - 0.47, at[1] - 0.44);
                    break;
                case "brokenbar":
                    // the door's bar snapped and its leaf thrown in: broken from outside
                    l.Pole("log", at[0] - 0.5, y0 + 0.05, at[1] + 0.5, at[0] + 0.1, y0 + 0.07, at[1] + 0.9, 0.045, 0.04, 5);
                    l.Pole("log", at[0] + 0.25, y0 + 0.05, at[1] + 0.7, at[0] + 0.7, y0 + 0.3, at[1] + 0.4, 0.045, 0.03, 5);
                    l.M.Box(st.Plank, l.Along(at[0], y0, at[1] + 1.2, true).Child(0, 0, 0, 24), -0.45, 0.45, 0.02, 0.07, -0.9, 0.9, 0.8, true);
                    break;
                case "chest":
                    l.Box("darkwood", at[0] - 0.45, at[0] + 0.45, y0, y0 + 0.5, at[1] - 0.25, at[1] + 0.25, 0.7); l.Box("darkwood", at[0] - 0.47, at[0] + 0.1, y0 + 0.5, y0 + 0.56, at[1] - 0.27, at[1] + 0.27, 0.9);
                    l.Box("palecloth", at[0] - 0.1, at[0] + 0.5, y0 + 0.5, y0 + 0.54, at[1] - 0.5, at[1] + 0.1);   // (its lid off, what was in it pulled out)
                    break;
                case "bedding": case "quilts":
                {
                    double sx = size != null ? size[0] : 1.8, sz = size != null ? size[1] : 0.9, high = size != null ? Math.Max(0.25, y1 - y0) : 0.12;
                    // (seen 12-26: the mat as a cut lump was a flat-faced octagon. A sleeping mat with a thin quilt half thrown back on it)
                    // (lastnight-3, lane C: the pale mat's rim under a black quilt read as a loose lit board. The mat dull hemp and thin, the quilt undyed padded cotton over its
                    // end and sides down to the floor, its thrown-back fold showing the indigo lining: nothing pale and straight left at the rim)
                    if (kind == "bedding")
                    {
                        l.Box("hemp", at[0] - sx * 0.5, at[0] + sx * 0.5, y0, y0 + 0.02, at[1] - sz * 0.5, at[1] + sz * 0.5);
                        l.Box("quiltcloth", at[0] - sx * 0.08, at[0] + sx * 0.5 + 0.03, y0, y0 + 0.07, at[1] - sz * 0.5 - 0.03, at[1] + sz * 0.5 + 0.02, 0.92);
                        l.Box("indigocloth", at[0] - sx * 0.2, at[0] - sx * 0.06, y0 + 0.02, y0 + 0.11, at[1] - sz * 0.5 - 0.02, at[1] + sz * 0.46, 0.85);
                        break;
                    }
                    // (12-25, seen: three lumps cut flat by their joints stood as one grey faceted block a third of the first picture. Quilts folded and stacked: each one two
                    // folds of padded cotton, the lower a finger wider, indigo and undyed by turns, none lying square on the one under it; and a bolster on top)
                    int quilts = Math.Max(2, (int)Math.Round(high / 0.11));
                    double each = high / quilts, hx = sx * 0.5 - 0.06, hz = sz * 0.5 - 0.06;
                    for (int k = 0; k < quilts; k++)
                    {
                        string cloth = k % 2 == 0 ? "indigocloth" : "palecloth";
                        double dx = 0.05 * (H(seed, k, 1) - 0.5), dz = 0.05 * (H(seed, k, 2) - 0.5), b = y0 + each * k, m = b + each * 0.5;
                        l.Box(cloth, at[0] + dx - hx, at[0] + dx + hx, b, m - 0.006, at[1] + dz - hz, at[1] + dz + hz);
                        l.Box(cloth, at[0] + dx - hx + 0.015, at[0] + dx + hx - 0.01, m + 0.004, b + each - 0.004, at[1] + dz - hz + 0.012, at[1] + dz + hz - 0.02);
                    }
                    l.M.Lump("palecloth", l.P(at[0] - hx * 0.35, y0 + high + 0.05, at[1] + hz * 0.2), new P3(0.24, 0.07, 0.11), 20, 0.06, 0, seed + 9, 0.6, 14, 4, null, 0, 0.55, true);
                    break;
                }
                case "table":
                {
                    // a small table (soban), and on it the meal that was not eaten
                    l.M.Pole("darkwood", l.P(at[0], y0 + 0.24, at[1]), l.P(at[0], y0 + 0.27, at[1]), 0.3, 0.3, 10, true);
                    for (int k = 0; k < 4; k++) { double a = Math.PI / 4 + Math.PI / 2 * k; l.Pole("darkwood", at[0] + 0.2 * Math.Cos(a), y0, at[1] + 0.2 * Math.Sin(a), at[0] + 0.17 * Math.Cos(a), y0 + 0.24, at[1] + 0.17 * Math.Sin(a), 0.018, 0.022, 4); }
                    for (int k = 0; k < 4; k++) { double a = 1.3 * k; l.M.Lump(k == 0 ? "bronze" : "onggi", l.P(at[0] + 0.15 * Math.Cos(a), y0 + 0.3, at[1] + 0.15 * Math.Sin(a)), new P3(0.055, 0.035, 0.055), 0, 0, 0, seed + k, 0.4, 7, 2); }
                    break;
                }
                case "loom":
                {
                    string wood = Flag(n, "burnt") ? Charred : "log";
                    foreach (double dx in new[] { -0.45, 0.45 }) { l.Pole(wood, at[0] + dx, y0, at[1] - 0.7, at[0] + dx, y0 + 1.1, at[1] - 0.7, 0.035, 0.03, 5); l.Pole(wood, at[0] + dx, y0, at[1] + 0.7, at[0] + dx, y0 + 0.5, at[1] + 0.7, 0.035, 0.03, 5); l.Pole(wood, at[0] + dx, y0 + 1.0, at[1] - 0.7, at[0] + dx, y0 + 0.45, at[1] + 0.7, 0.03, 0.03, 5); }
                    l.Pole(wood, at[0] - 0.5, y0 + 1.0, at[1] - 0.7, at[0] + 0.5, y0 + 1.0, at[1] - 0.7, 0.04, 0.04, 6); l.Pole(wood, at[0] - 0.5, y0 + 0.45, at[1] + 0.7, at[0] + 0.5, y0 + 0.45, at[1] + 0.7, 0.04, 0.04, 6);
                    if (wood != Charred) l.M.Quad("palecloth", l.P(at[0] - 0.38, y0 + 0.98, at[1] - 0.68), l.P(at[0] + 0.38, y0 + 0.98, at[1] - 0.68), l.P(at[0] + 0.38, y0 + 0.47, at[1] + 0.66), l.P(at[0] - 0.38, y0 + 0.47, at[1] + 0.66), P3.Up);
                    break;
                }
                case "screen":
                {
                    // a folding screen stood half open: its panels zigzag
                    bool alongX = size[0] >= size[1]; double h = Math.Max(size[0], size[1]) / 2;
                    TownFrame f = l.Along(at[0], y0, at[1], alongX); int panels = 6;
                    for (int k = 0; k < panels; k++) { double a = -h + 2 * h * k / panels, b = -h + 2 * h * (k + 1) / panels, za = k % 2 == 0 ? -0.1 : 0.1; l.M.Quad("oldpaper", f.P(a, 0.03, za), f.P(b, 0.03, -za), f.P(b, y1 - y0, -za), f.P(a, y1 - y0, za), f.Way(0, 0, 1)); l.M.Quad("oldpaper", f.P(b, 0.03, -za - 0.01), f.P(a, 0.03, za - 0.01), f.P(a, y1 - y0, za - 0.01), f.P(b, y1 - y0, -za - 0.01), f.Way(0, 0, -1)); }
                    break;
                }
                case "straw": l.M.Lump("thatch", l.P(at[0], y0 + (y1 - y0) * 0.3, at[1]), new P3(size[0] * 0.55, (y1 - y0) * 0.75, size[1] * 0.55), 0, 0.2, 3, seed, 0.3, 10, 4); break;
                case "sacks":
                    for (int k = 0; k < 6; k++) l.M.Lump("hemp", l.P(at[0] + (H(seed, k, 141) - 0.5) * size[0] * 0.7, y0 + 0.18 + 0.3 * (k / 3), at[1] + (H(seed, k, 142) - 0.5) * size[1] * 0.6), new P3(0.42, 0.2, 0.28), 90 * H(seed, k, 143), 0.1, 2, seed + k, 0.2, 8, 3);
                    break;
                case "ladder":
                {
                    // (two poles and their rungs leant against a wall: its foot out by the piece's width, toward "lean" its head)
                    double out_ = size != null ? size[0] : 1, half = (size != null ? size[1] : 0.45) / 2, dir = Text(n, "lean") == "west" ? -1 : 1;
                    foreach (double s in new[] { -half, half }) l.Pole("log", at[0] - dir * out_, y0, at[1] + s, at[0], y1, at[1] + s, 0.035, 0.03, 5);
                    for (double h = 0.35; h < y1 - y0 - 0.2; h += 0.32)
                    {
                        double x = at[0] - dir * out_ * (1 - h / (y1 - y0));
                        l.Pole("log", x, y0 + h, at[1] - half - 0.05, x, y0 + h, at[1] + half + 0.05, 0.02, 0.02, 4);
                    }
                    break;
                }
                case "shoes": case "childshoes":
                {
                    double s = kind == "childshoes" ? 0.6 : 1; int pairs = (int)Num(n, "pairs", 1);
                    for (int k = 0; k < pairs * 2; k++) l.M.Lump("thatch", l.P(at[0] + 0.13 * s * (k % 2) + 0.4 * (k / 2), y0 + 0.03, at[1] + 0.02 * k), new P3(0.05 * s, 0.03, 0.13 * s), 8 * k, 0, 0, seed + k, 0.4, 6, 2);
                    break;
                }
                default: break;   // (snowfall, scorch, farglow, woodpile: the viewer's or the solids')
            }
        }

        /// <summary>A bed of coals: ash in a low mound, the coals in it in three surfaces that breathe out of step, charred timbers across it with red under them. <paramref name="dying"/>: a few dull coals only.</summary>
        private static void Embers(Lay l, double x, double z, double y, double sx, double sz, int seed, bool dying)
        {
            l.M.Lump(Ash, l.P(x, y - 0.12, z), new P3(sx * 0.62 + 0.3, 0.2, sz * 0.62 + 0.3), 0, 0.12, 2, seed, 0.5, 12, 3);
            int n = (int)Math.Max(8, sx * sz * (dying ? 7 : 28));
            for (int k = 0; k < n; k++)
            {
                double u = H(seed, k, 151) - 0.5, v = H(seed, k, 152) - 0.5, r = 0.025 + 0.04 * H(seed, k, 153), far = 4 * (u * u + v * v);
                // (the bright ones in the middle of the bed, the dull ones out at its rim)
                string coal = dying || H(seed, k, 154) < far ? Dying : Coals[1 + k % 2];   // (the palest surface kept for the cracks under timbers: a lump of it read as a pale paper shape)
                // (a broken lump: ash grey where it looks up, red only in its sides and under it; one in seven broken open and red all over. Seen 12-25: lumps
                // glowing all over read as flat bright polygons)
                bool open = !dying && k % 7 == 3;
                l.M.Lump(coal, l.P(x + u * sx, y + 0.03 + 0.05 * (1 - far), z + v * sz), new P3(r, r * 0.75, r * 0.8), 360 * H(seed, k, 155), 0.35, 2, seed + k, 0.1, 6, 3,
                    open ? null : Ash, open ? 0 : 1, 0.3);
            }
            int timbers = dying ? 2 : (int)Math.Max(2, sx * sz * 0.9);
            for (int k = 0; k < timbers; k++)
            {
                double a = Math.PI * H(seed, k, 161), cx = x + (H(seed, k, 162) - 0.5) * sx, cz = z + (H(seed, k, 163) - 0.5) * sz, len = 0.7 + 0.9 * H(seed, k, 164), lift = 0.1 + 0.5 * H(seed, k, 165);
                l.Pole(Charred, cx - Math.Cos(a) * len, y + 0.06, cz - Math.Sin(a) * len, cx + Math.Cos(a) * len, y + lift, cz + Math.Sin(a) * len, 0.07, 0.045, 5);
                // (red only in the cracks under a charred timber: three short dull lengths with black between. Seen 12-25: one bright length its whole
                // way read as a strip of cut paper)
                if (!dying && k % 2 == 0)
                    for (int c = 0; c < 3; c++)
                    {
                        double f0 = -0.75 + 0.36 * c + 0.1 * H(seed, k * 3 + c, 166), f1 = f0 + 0.1 + 0.14 * H(seed, k * 3 + c, 167);
                        double yl = y + 0.06 + (lift - 0.06) * 0.5 * (f0 + f1 + 2) / 2 - 0.045;
                        l.Pole(c == 1 ? Coals[k % 3] : Dying, cx + Math.Cos(a) * len * f0, yl, cz + Math.Sin(a) * len * f0, cx + Math.Cos(a) * len * f1, yl, cz + Math.Sin(a) * len * f1, 0.04, 0.03, 4, false);
                    }
            }
        }

        /// <summary>
        /// A house's roof, one ridge along it: each room's share whole, holed (burnt through over the room: the rafters stand black across the hole), slid (its front slope
        /// gone down over the veranda: the back half stands, the front's rafters burnt to points) or fallen (nothing up but stumps of rafters at the plates).
        /// </summary>
        private static void Roof(Lay l, DataNode n, double[] at, double[] size, int seed)
        {
            string front = Text(n, "front") ?? "n";
            bool alongX = front == "n" || front == "s";
            double L = alongX ? size[0] : size[1], D = alongX ? size[1] : size[0], eave = Num(n, "eave", 3), ridge = Num(n, "ridge", 4.5), over = 0.6, drop = (ridge - eave) * over / (D / 2);
            TownStyle st = l.St;
            P3 W(double u, double y, double v)
            {
                switch (front)
                {
                    case "n": return l.P(at[0] - size[0] / 2 + u, y, at[1] - size[1] / 2 + v);
                    case "s": return l.P(at[0] - size[0] / 2 + u, y, at[1] + size[1] / 2 - v);
                    case "w": return l.P(at[0] - size[0] / 2 + v, y, at[1] - size[1] / 2 + u);
                    default: return l.P(at[0] + size[0] / 2 - v, y, at[1] - size[1] / 2 + u);
                }
            }
            // one slope of a span between u0 and u1: side 0 the front (v from the ridge down to -over), 1 the back; `hole`: the rows across its middle are gone
            void Slope(double u0, double u1, int side, bool hole, int k)
            {
                double vr = D / 2, ve = side == 0 ? -over : D + over;
                P3 up = P3.Cross(W(u1, ridge, vr) - W(u0, ridge, vr), W(u0, eave - drop, ve) - W(u0, ridge, vr)); if (up.Y < 0) up = -up; up = up.Unit;
                int rows = Math.Max(2, (int)Math.Round((u1 - u0) / 0.34));
                for (int i = 0; i < rows; i++)
                {
                    double a = u0 + (u1 - u0) * i / rows, b = u0 + (u1 - u0) * (i + 1) / rows;
                    double t0 = 0, t1 = 1;
                    if (hole) { double mid = Math.Abs((i + 0.5) / rows - 0.5); if (mid < 0.34) { t0 = 0.12 + 0.2 * H(seed, k * 40 + i, 171); t1 = 0.62 + 0.3 * H(seed, k * 40 + i, 172); } }
                    P3 At(double u, double t, double lift = 0) => P3.Lerp(W(u, ridge, vr), W(u, eave - drop, ve), t) + up * lift;
                    void Strip(double f0, double f1)
                    {
                        if (f1 - f0 < 0.02) return;
                        l.M.Quad(st.Tile, At(a, f0), At(b, f0), At(b, f1), At(a, f1), up);
                        l.M.Quad(st.Under, At(b, f0, -0.1), At(a, f0, -0.1), At(a, f1, -0.1), At(b, f1, -0.1), -up);
                        // (the round tile's row down the slope, and the snow lying between the rows, thinner by the ridge and gone round a hole)
                        P3 r0 = At((a + b) / 2, f0, 0.035), r1 = At((a + b) / 2, f1, 0.035);
                        l.M.Pole(st.Tile, r0, r1, 0.05, 0.05, 4, false, 0.85);
                        if (st.Snow > 0.2 && !hole && H(seed, k * 40 + i, 173) < 0.82) l.M.Quad(st.White, At(a, f0 + 0.04, 0.095), At(b, f0 + 0.04, 0.095), At(b, f1 * (0.86 + 0.14 * H(seed, k * 40 + i + 1, 175)), 0.095), At(a, f1 * (0.86 + 0.14 * H(seed, k * 40 + i, 175)), 0.095), up);
                    }
                    if (t0 <= 0) Strip(0, 1); else { Strip(0, t0); Strip(t1, 1); l.M.Pole(Charred, At(a, t0 - 0.03, -0.06), At(a + 0.05, t1 + 0.03, -0.06), 0.05, 0.04, 5); }
                }
            }
            void Stumps(double u0, double u1, int side, int k, double most)
            {
                double vr = D / 2, vp = side == 0 ? 1.3 : D - 0.1;
                for (double u = u0 + 0.2; u < u1; u += 0.45)
                {
                    double f = most * Math.Pow(H(seed, (int)(u * 20) + side * 500, 181), 1.5);
                    if (f < 0.12) continue;
                    l.M.Pole(Charred, W(u, eave, vp), W(u + 0.1 * (H(seed, (int)(u * 20), 182) - 0.5), eave + (ridge - eave) * f, vp + (vr - vp) * f), 0.055, 0.012, 5, false);
                }
            }
            int index = 0; double last = -1;
            foreach (DataNode span in n["spans"].Items)
            {
                double u0 = Num(span, "from"), u1 = Num(span, "to"); string state = Text(span, "state") ?? "whole";
                double e0 = u0 <= 0.001 ? u0 - over : u0, e1 = u1 >= L - 0.001 ? u1 + over : u1;
                bool up = state == "whole" || state == "holed" || state == "slid";
                if (up)
                {
                    Slope(e0, e1, 1, state == "holed", index);
                    if (state != "slid") Slope(e0, e1, 0, state == "holed", index); else Stumps(u0, u1, 0, index, 0.85);
                    P3 a = W(e0, ridge + 0.02, D / 2), b = W(e1, ridge + 0.02, D / 2);
                    l.M.Pole(st.RidgeTile, a, b, 0.14, 0.14, 6, true);
                    if (st.Snow > 0.2) l.M.Pole(st.White, a + P3.Up * 0.09, b + P3.Up * 0.09, 0.1, 0.1, 5, true);
                    // the gable's clay where this share ends on the house's end or on a share that is down
                    foreach ((double u, bool open) in new[] { (u0, u0 <= 0.001 || last != 1), (u1, true) })
                        if (open) l.M.Tri(u <= 0.001 || u >= L - 0.001 ? st.Gable : Soot, W(u, eave, 1.2), W(u, eave, D), W(u, ridge - 0.05, D / 2), W(u + (u == u0 ? -1 : 1), 0, 0) - W(u, 0, 0));
                    last = 1;
                }
                else if (state == "fallen") { Stumps(u0, u1, 0, index, 0.6); Stumps(u0, u1, 1, index, 0.75); last = 0; }
                else last = 0;
                index++;
            }
        }
    }
}
