using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The surfaces the Scottish masonry is laid in (PlaceKit's names): one for each of a story place's "stone" names. Dunnottar's are the rock's own
    /// pudding stone as rubble with wide lime joints, and the red sandstone it is dressed in at corners, openings, steps and copes.
    /// </summary>
    public sealed class ScotsStyle
    {
        public string Rock = "dun-rock", Turf = "dun-turf", Rubble = "dun-wall", RubbleAcross = "dun-wall-b", Dressed = "dun-dressed", Brick = "dun-brick", Flags = "dun-flags", Slate = "dun-slate",
            Timber = "darkwood", Earth = "dun-soil", Trodden = "dun-path", Dark = "dark", Lit = "shoji", Ember = "dun-ember", Iron = "gunmetal", Charred = "charred", Bone = "dun-bone", Kale = "turf",
            Gorse = "dun-gorse", Wicker = "dun-wicker", Canvas = "dun-canvas", Puddle = "dun-puddle",
            // (the house's things: straw, a blanket's and a sack's cloth, hangings, a cask's and a board's paler oak, glazed crocks, cord, iron worked bright, a stain, a court's cobbles)
            Straw = "thatch", Blanket = "hessian", Hanging = "fadedred", HangingBlue = "indigocloth", Cask = "log", Crock = "onggi", Rope = "rope", Bright = "dun-worn", Stain = "dun-stain", Cobble = "dun-cobble";   // (the kale is the one green thing: the kit's own lawn green)

        /// <summary>Dress pieces left out of the mesh, by id: what the viewer draws another way (a moor's ground and its ways on a Terrain, ScotsMoorGround).</summary>
        public HashSet<string> Skip;
        /// <summary>The living rock is drawn as one baked mass (ScotsCrag): no face of it is hung on the boxes here, only the turf of its tops.</summary>
        public bool Mass;

        /// <summary>The surface of a stone's name; a name it does not know is rubble (a wall is never left undrawn).</summary>
        public string Of(string stone)
        {
            switch (stone)
            {
                case "rock": return Rock;
                // (the living rock, drawn as one crag surface over its solids and not as boxes: ScotsKit.CragMass; anything else that asks is rock)
                case "crag": return Rock;
                case "turf": return Turf;
                case "dressed": return Dressed;
                case "brick": return Brick;
                case "flags": return Flags;
                case "cobble": return Cobble;
                case "slate": return Slate;
                case "timber": return Timber;
                case "earth": return Earth;
                // (the strand, until it has surfaces of its own: wet sand and shingle as trodden earth, weed on the rock as rock)
                case "sand": case "shingle": return Earth;
                case "weed": return Rock;
                default: return Rubble;
            }
        }
    }

    /// <summary>One piece of a story place's "dress" list (what is seen and never walked), as its file has it: plan metres, east and north, heights as the place's.</summary>
    /// <summary>
    /// A plant stood on a moor (the game's own tufts, ferns and shrubs, stood by the viewer: ScotsMoor): 0 moor grass, 1 dead bracken, 2 heather;
    /// where in the place's plan (east, up, north), how tall (m), its turn (degrees), and whether it stands in a dense stretch (drawn fuller).
    /// </summary>
    public struct ScotsPlant
    {
        public int Kind;
        public double X, Y, Z, Tall, Turn;
        public bool Dense;
    }

    public sealed class ScotsPiece
    {
        public string Kind, Id, Stone;
        /// <summary>Which of a kind's sorts (a chest "plain", a bed "tester", a barrel "lying", a hanging "blue"); how many of it in a row; a threshold worn hollow.</summary>
        public string Of;
        public int Count;
        public bool Worn;
        /// <summary>A rock wrap's sides of its box: any of "s", "e", "n", "w" (none: all four).</summary>
        public string Sides;
        /// <summary>[east, north] of its middle (or of its place on a wall's face); [east-west, north-south] size; [low, high] (a single height: [y]).</summary>
        public double[] At, Size, Y;
        /// <summary>A path's corners, east and north by turns (a ladder's foot and head: east, north, up by turns); a roof's chimneys, [east, north, top] by turns.</summary>
        public double[] Points, Chimneys;
        public double Width, Facing, Lit, Eave, Ridge, Spring, Crown, Out, Yaw, High;
        /// <summary>A crag stands in the sea, whose level is High.</summary>
        public bool AlongX = true, Crowsteps, Low, Upright, House, Sea;
    }

    /// <summary>
    /// A kit of Scottish masonry of the 14th to 17th centuries (pure; 12-25), for Dunnottar's story place and any tower, range or kirk like it: rubble
    /// walls with dressed long-and-short corners, door and window margins, slits, lancets and wide-mouthed gun loops, crow-stepped gables over stone
    /// slates, lean-to roofs, corbelled parapets, barrel vaults, a bell-cote, consecration crosses, a bricked arch; and a starved garrison's things
    /// (a gun under its cloth, a kale yard, a midden's bones, a burnt roof's timbers, a cart on one wheel). Every shape is written in the place's own
    /// plan (east, up, north) and laid through <c>north</c>, the one function that says how the plan's north lies in the picture (the story's
    /// ground gives its own), so the kit holds no sign of its own. Faces are wound by the way they look, so a mirrored picture is whole.
    /// What tells a player the way "by the stone" is drawn to be read: a quoin is proud of the rubble, new brick is another colour and another bond
    /// than the arch it fills, a cross cut lower is cut in a slab of another stone.
    /// </summary>
    public static partial class ScotsKit
    {
        private const double Course = 0.32;

        private sealed class Lay
        {
            public TownMesh M;
            public Func<double, double> North;
            public P3 A(double x, double y, double z) => new P3(x, y, North(z));
            public P3 Way(double x, double y, double z) => A(x, y, z) - A(0, 0, 0);
            /// <summary>A frame of the town kit at a plan point, its local +x the plan's east (for the kit's own shapes that are not handed).</summary>
            public TownFrame Frame(double x, double y, double z, double yawDegrees) => new TownFrame(A(x, y, z), yawDegrees);
        }

        // A frame on a wall's face: u along the wall, v up, w out of the wall. (Shapes here are the same left and right, so u's hand does not matter.)
        private readonly struct Face
        {
            public readonly Lay L;
            public readonly double X, Y, Z, Nx, Nz;
            public Face(Lay l, double x, double y, double z, double facing)
            {
                L = l; X = x; Y = y; Z = z;
                double nx = Math.Cos(facing), nz = Math.Sin(facing);
                Nx = Math.Abs(nx) < 1e-9 ? 0 : nx; Nz = Math.Abs(nz) < 1e-9 ? 0 : nz;
            }
            public P3 P(double u, double v, double w) => L.A(X - Nz * u + Nx * w, Y + v, Z + Nx * u + Nz * w);
            public P3 Out => L.Way(Nx, 0, Nz);
            public P3 Along => L.Way(-Nz, 0, Nx);
            /// <summary>A block on the face from w0 out to w1: its front and its four edges (its back is in the wall).</summary>
            public void Block(string surface, double u0, double u1, double v0, double v1, double w0, double w1, double shade = 1)
            {
                TownMesh m = L.M;
                m.Quad(surface, P(u0, v0, w1), P(u1, v0, w1), P(u1, v1, w1), P(u0, v1, w1), Out, shade, shade, u0, v0);
                if (w1 - w0 < 1e-6) return;
                m.Quad(surface, P(u0, v1, w0), P(u1, v1, w0), P(u1, v1, w1), P(u0, v1, w1), P3.Up, shade, shade, u0, 0);
                m.Quad(surface, P(u0, v0, w0), P(u1, v0, w0), P(u1, v0, w1), P(u0, v0, w1), -P3.Up, shade * 0.8, shade * 0.8, u0, 0);
                m.Quad(surface, P(u0, v0, w0), P(u0, v0, w1), P(u0, v1, w1), P(u0, v1, w0), -Along, shade * 0.9, shade * 0.9, 0, v0);
                m.Quad(surface, P(u1, v0, w0), P(u1, v0, w1), P(u1, v1, w1), P(u1, v1, w0), Along, shade * 0.9, shade * 0.9, 0, v0);
            }
            public void Pane(string surface, double u0, double u1, double v0, double v1, double w, double shade = 1) =>
                L.M.Quad(surface, P(u0, v0, w), P(u1, v0, w), P(u1, v1, w), P(u0, v1, w), Out, shade, shade, u0, v0);
        }

        // ---- solids

        /// <summary>
        /// One solid of the place as it stands, in its stone: a box from <paramref name="y0"/> to <paramref name="y1"/>. A wall's faces are a little darker at the
        /// foot (damp, splashed); a small rock standing alone is a lump of the cliff over its box; turf and earth are a skin over the rock they lie on.
        /// </summary>
        public static void Solid(TownMesh m, Func<double, double> north, ScotsStyle st, string stone, string kind, string id, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            if (x1 - x0 < 1e-6 || y1 - y0 < 1e-6 || z1 - z0 < 1e-6) return;
            var l = new Lay { M = m, North = north };
            string surface = st.Of(stone);
            if (kind == "wall" && id != null && stone == "rubble" && y1 - y0 < 1.8 && (id.StartsWith("footing", StringComparison.Ordinal) || id.StartsWith("kale-dyke", StringComparison.Ordinal)))
            {
                Ragged(l, st, x0, x1, y0, y1, z0, z1);
                return;
            }
            // (the leaguer's bounds on the Black Hill keep a man from walking off its sides: a metre thick and three high, drawn they stood as a
            // straight beam along the brink. The coordinator: "a bank one cannot climb must look so, steep, wet, with a palisade stump or the fall
            // behind it; a player who walks into nothing believes in a fault": a steep wet face of cut earth on the brink's turf bank, a stockade on it)
            if (kind == "wall" && id != null && id.StartsWith("leaguer-", StringComparison.Ordinal)) { Stockade(l, st, x0, x1, y0, y1, z0, z1); return; }
            // (a roof's mass keeps men out from among the rafters: the roof itself is the dress's, and this is not seen)
            if (id != null && id.StartsWith("roof-mass", StringComparison.Ordinal)) return;
            // (a parapet of the leads: its rubble under a cope of dressed stone, a thumb wider than the wall)
            if (kind == "wall" && id != null && id.EndsWith("parapet", StringComparison.Ordinal))
            {
                Box(l, surface, x0, x1, y0, y1 - 0.12, z0, z1, 1, false, false);
                Box(l, st.Dressed, x0 - 0.04, x1 + 0.04, y1 - 0.12, y1, z0 - 0.04, z1 + 0.04, 1, true, true);
                return;
            }
            // (the house's things a man walks round and hides behind are the ground's own solids, drawn as what they are: a board on trestles, a brewer's tun)
            if (id != null && id.StartsWith("board-", StringComparison.Ordinal)) { Trestle(l, st, x0, x1, z0, z1, y1 - 0.765); return; }
            if (id != null && id.StartsWith("tun-", StringComparison.Ordinal)) { Vat(l, st, (x0 + x1) / 2, (z0 + z1) / 2, y0, Math.Min(x1 - x0, z1 - z0) / 2, y1 - y0); return; }
            if (id != null && id.StartsWith("timber-stack", StringComparison.Ordinal)) { Logs(l, st, x0, x1, y0, y1, z0, z1); return; }
            if (id != null && id.StartsWith("peat-stack", StringComparison.Ordinal)) { Peats(l, st, x0, x1, y0, y1, z0, z1); return; }
            bool skin = (stone == "turf" || stone == "earth") && y1 - y0 > 0.6 && kind != "wall";
            // (no darker foot by the box: a wall is built of several, each of its own height, and the damp is the surface's own)
            double foot = 1;
            if (stone == "rock" && kind != "wall" && x1 - x0 < 10 && z1 - z0 < 10 && y1 - y0 > 0.3 && id != null && id.StartsWith("outcrop", StringComparison.Ordinal))
            {
                Hump(l, st, x0, x1, y0, y1, z0, z1);
                return;
            }
            // (seen at night: "rows of the same dark stone blotches repeat on every wall". A wall that runs north-south is laid at a second scale
            // and a shade apart, so no two walls that meet carry the same rows)
            if (kind == "wall" && stone == "rubble" && z1 - z0 > x1 - x0) surface = st.RubbleAcross;
            Box(l, skin ? st.Rock : surface, x0, x1, y0, skin ? y1 - 0.02 : y1, z0, z1, foot, !skin, kind != "wall" && y0 > 0.5);
            if (kind == "wall" && stone == "rubble" && CopeHigh > 0 && y1 - y0 >= 2.2 && Math.Min(x1 - x0, z1 - z0) <= 1.0 && Math.Max(x1 - x0, z1 - z0) >= 4 && !Walked(id)) Copes(l, surface, x0, x1, y1, z0, z1);
            // (a moor drawn as Terrain lies on this floor and dips under it: its turf's face is left out, ScotsStyle.Skip "top:id")
            if (skin && !(st.Skip != null && id != null && st.Skip.Contains("top:" + id))) Top(l, surface, x0, x1, y1, z0, z1);
        }

        /// <summary>A wall whose top is a floor, is leaned on or is climbed over, by its name (the story's host, 12-25): no drawn stone on it, a man's hands would go through.</summary>
        private static bool Walked(string id)
        {
            if (id == null) return false;
            foreach (string part in new[] { "parapet", "rail", "sill", "ledge", "walk", "curtain", "keep", "head" })
                if (id.IndexOf(part, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>The most a cope stone stands over its wall's top (m; 0: none). Under the hand and a half a drawn thing may stand off a walked face.</summary>
        public static float CopeHigh = 0.13f;
        /// <summary>
        /// (The coordinator, 12-25: the castle's outline is ruled lines.) A thin rubble wall's top is no ruled line: its cope is stones set on edge,
        /// each of its own length and height, one missing here and there. Drawn only, on walls a man's breadth thick or less, which nobody walks.
        /// </summary>
        private static void Copes(Lay l, string surface, double x0, double x1, double y, double z0, double z1)
        {
            bool along = x1 - x0 >= z1 - z0;
            double length = along ? x1 - x0 : z1 - z0, thick = along ? z1 - z0 : x1 - x0;
            int seed = (int)Math.Floor(x0 * 5 + z0 * 3 + y * 2);
            int k = 0;
            for (double d = 0; d < length - 0.05; k++)
            {
                double len = Math.Min(length - d, 0.6 + 1.2 * TownMesh.Hash(k, 1, seed)), h = TownMesh.Hash(k, 2, seed);
                if (h > 0.14)
                {
                    double high = CopeHigh * (0.25 + 0.75 * h * h), inset = Math.Min(thick * 0.4, Math.Max(0.2, thick * (0.2 + 0.1 * TownMesh.Hash(k, 3, seed))));  // (back from both faces: a roof's eave lying on the wall's edge covers it)
                    if (along) Box(l, surface, x0 + d + 0.01, x0 + d + len - 0.01, y - 0.01, y + high, z0 + inset, z1 - inset, 1, true, false);
                    else Box(l, surface, x0 + inset, x1 - inset, y - 0.01, y + high, z0 + d + 0.01, z0 + d + len - 0.01, 1, true, false);
                }
                d += len;
            }
        }

        /// <summary>
        /// A bound a man cannot cross on open ground, in the solid's own footprint and to its own top: a face of cut wet earth standing two thirds of
        /// its height, and on it a stockade of riven stakes of unlike height, some broken to stumps, a few gone. (The Black Hill's leaguer-* walls.)
        /// </summary>
        public static float StockadeEarth = 0.62f;
        private static void Stockade(Lay l, ScotsStyle st, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            TownMesh m = l.M;
            bool along = x1 - x0 >= z1 - z0;
            double length = along ? x1 - x0 : z1 - z0, thick = along ? z1 - z0 : x1 - x0, show = Math.Min(y1 - y0, 3.2), bank = y1 - show + show * StockadeEarth;
            Box(l, st.Earth, x0, x1, y0, bank, z0, z1, 1, true, false);
            int seed = (int)Math.Floor(x0 * 3 + z0 * 7), n = Math.Max(1, (int)(length / 0.62));
            for (int i = 0; i < n; i++)
            {
                double h = TownMesh.Hash(i, 1, seed);
                if (h > 0.93) continue;
                double t = (i + 0.5 + 0.3 * (TownMesh.Hash(i, 2, seed) - 0.5)) / n, off = (TownMesh.Hash(i, 3, seed) - 0.5) * thick * 0.35;
                double x = along ? x0 + length * t : (x0 + x1) / 2 + off, z = along ? (z0 + z1) / 2 + off : z0 + length * t;
                // (a stump now and then, the rest to the bound's top give or take a hand)
                double top = h < 0.12 ? bank + 0.25 + 0.5 * TownMesh.Hash(i, 4, seed) : y1 - 0.22 * TownMesh.Hash(i, 5, seed);
                double lx = (TownMesh.Hash(i, 6, seed) - 0.5) * 0.14, lz = (TownMesh.Hash(i, 7, seed) - 0.5) * 0.14, r = 0.1 + 0.06 * TownMesh.Hash(i, 8, seed);
                m.Pole(st.Timber, l.A(x, bank - 0.3, z), l.A(x + lx, top, z + lz), r, r * (h < 0.12 ? 0.9 : 0.45), 4);
            }
        }

        /// <summary>
        /// The living rock over a set of the ground's solids (each [x0, x1, z0, z1, top]; stone "crag"), drawn as one surface and no box: the
        /// simulation keeps its boxes underneath, and nothing drawn here stands more than a hand and a half (0.2 m) off where a man walks or
        /// leans (a face may stand out further, to half a metre, from 2.3 m over the ground beside it: over his head). Tops: turf on what is flat and away from an edge, bare conglomerate in patches and toward every edge, heaving a few
        /// centimetres, the edge itself broken (it drops up to a hand, unevenly). Faces, wherever a solid stands over the ground beside it
        /// (<paramref name="floor"/>: the walked height at a point, of every solid): the conglomerate's beds, each of its own thickness standing
        /// out or back up to a hand and a half, dipping along the rock, a dark joint between bed and bed; the faces go round a solid's corners
        /// whole. Where a side falls to the sea the face is drawn for three metres only: a cliff's own dress (crag) takes it from there.
        /// (Before: the boxes themselves in rock paper, then faces hung on the boxes: "wraps on boxes stay boxes".)
        /// </summary>
        public static void CragMass(TownMesh m, Func<double, double> north, ScotsStyle st, List<double[]> rocks, Func<double, double, double> floor)
        {
            var l = new Lay { M = m, North = north };
            const double row = 0.4, most = 0.16;
            // a bed of the conglomerate at a height along the rock: which bed, and how far up it (0..1)
            double Bed(double x, double z, double y, out double within)
            {
                // (the beds dip along the rock, a third of a metre in each; one in two is a massive bed twice as thick as the thin ones)
                double b = (y + 0.36 * x + 0.1 * z) / 1.5 + 1.1 * PlaceRelief.Noise(x * 0.04, z * 0.04, 411) + 0.12 * PlaceRelief.Noise(x * 0.3 + y * 0.4, z * 0.3, 413);
                double k = Math.Floor(b);
                within = b - k;
                if (TownMesh.Hash((int)k, 1, 415) < 0.5) { within *= 2; k = k * 2; if (within >= 1) { within -= 1; k += 1; } within *= 1; }
                else k = k * 2;
                return k;
            }
            foreach (double[] rock in rocks)
            {
                double x0 = rock[0], x1 = rock[1], z0 = rock[2], z1 = rock[3], top = rock[4];
                // (a broad top in broader pieces: the whole place's mesh is held to a budget)
                double step = (x1 - x0) * (z1 - z0) > 150 ? 0.85 : 0.6;
                int nx = Math.Max(1, (int)Math.Ceiling((x1 - x0) / step)), nz = Math.Max(1, (int)Math.Ceiling((z1 - z0) / step));
                // ---- how far each point of each side stands over the ground beside it (south, east, north, west; 0: none, the rock goes on)
                double[][] side =
                {
                    new[] { x0, z0, x1, z0, 0, -1 }, new[] { x1, z0, x1, z1, 1, 0 }, new[] { x1, z1, x0, z1, 0, 1 }, new[] { x0, z1, x0, z0, -1, 0 },
                };
                var foot = new double[4][];
                for (int s = 0; s < 4; s++)
                {
                    int n = s % 2 == 0 ? nx : nz;
                    foot[s] = new double[n + 1];
                    for (int j = 0; j <= n; j++)
                    {
                        double t = Math.Min(0.995, Math.Max(0.005, (double)j / n)), px = side[s][0] + (side[s][2] - side[s][0]) * t, pz = side[s][1] + (side[s][3] - side[s][1]) * t;
                        double beside = floor(px + side[s][4] * 0.35, pz + side[s][5] * 0.35);
                        foot[s][j] = top - beside > 14 ? top - 3 : beside;
                    }
                }
                // a top point's distance to the nearest side that stands over its neighbour (an edge a man could step off)
                double Edge(double x, double z)
                {
                    double best = 99;
                    int ix = Math.Min(nx, Math.Max(0, (int)Math.Round((x - x0) / (x1 - x0) * nx))), iz = Math.Min(nz, Math.Max(0, (int)Math.Round((z - z0) / (z1 - z0) * nz)));
                    if (foot[0][ix] < top - 0.3) best = Math.Min(best, z - z0);
                    if (foot[2][nx - ix] < top - 0.3) best = Math.Min(best, z1 - z);
                    if (foot[1][iz] < top - 0.3) best = Math.Min(best, x1 - x);
                    if (foot[3][nz - iz] < top - 0.3) best = Math.Min(best, x - x0);
                    return best;
                }
                double Rim(double x, double z) => Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z));
                // the top's height at a point: heaving inside, flat at the solid's rim (where the next solid's top meets it), dropped where the rim is an edge
                double High(double x, double z)
                {
                    double rim = Rim(x, z), edge = Edge(x, z);
                    double heave = 0.09 * Math.Max(0, 0.3 + PlaceRelief.Noise(x * 0.33, z * 0.33, 419)) * Math.Min(1, rim / 1.2);
                    double drop = edge < 0.05 ? 0.03 + 0.15 * (0.5 + 0.5 * PlaceRelief.Noise(x * 0.9, z * 0.9, 421)) : 0;
                    return top + heave - drop;
                }
                // ---- the top
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        double ax = x0 + (x1 - x0) * i / nx, bx = x0 + (x1 - x0) * (i + 1) / nx, az = z0 + (z1 - z0) * j / nz, bz = z0 + (z1 - z0) * (j + 1) / nz;
                        double cx = (ax + bx) / 2, cz = (az + bz) / 2;
                        // (seen at night before the gate: "torn in patches of grey, green and brown with straight edges": rock and turf were chosen piece by
                        // piece of the top, so every patch had the pieces' square edges. Now the top is turf but for the one bare row along an edge a man
                        // could step off, and the rock that shows through the turf elsewhere lies on it as low rounded outcrops of its own outline)
                        double edge = Edge(cx, cz);
                        bool turf = edge > 0.5 || st.Mass;
                        if (turf && edge > 1.3 && PlaceRelief.Noise(cx * 0.12, cz * 0.12, 433) < -0.2 && TownMesh.Hash((int)Math.Floor(cx * 3), (int)Math.Floor(cz * 3), 439) < 0.3)
                        {
                            double big = TownMesh.Hash((int)Math.Floor(cx * 3), (int)Math.Floor(cz * 3), 441);
                            m.Lump(st.Rock, l.A(cx, High(cx, cz) - 0.01, cz), new P3(0.45 + 0.9 * big, 0.05, 0.35 + 0.7 * TownMesh.Hash((int)Math.Floor(cx * 3), (int)Math.Floor(cz * 3), 443)), 360 * big, 0.3, 0, (int)Math.Floor(cx * 7 + cz * 13), 0, 8, 2, null, 0, 0.55, true);
                        }
                        double tone = 0.84 + 0.16 * PlaceRelief.Noise(cx * 0.07, cz * 0.07, 437);
                        m.Quad(turf ? st.Turf : st.Rock, l.A(ax, High(ax, az), az), l.A(bx, High(bx, az), az), l.A(bx, High(bx, bz), bz), l.A(ax, High(ax, bz), bz), P3.Up, tone, tone, ax * 0.5, az * 0.5);
                    }
                // ---- the faces, round the solid
                for (int s = 0; s < 4 && !st.Mass; s++)
                {
                    int n = s % 2 == 0 ? nx : nz;
                    double[] sd = side[s], before = side[(s + 3) % 4], after = side[(s + 1) % 4];
                    // a point of the face: on the side at `j` of n, at height y, stood out by its bed (at a corner: along the diagonal, so two faces meet)
                    P3 At(int j, double y, double low)
                    {
                        double t = (double)j / n, px = sd[0] + (sd[2] - sd[0]) * t, pz = sd[1] + (sd[3] - sd[1]) * t;
                        double ox = sd[4], oz = sd[5];
                        if (j == 0) { ox = (ox + before[4]) * 0.7; oz = (oz + before[5]) * 0.7; } else if (j == n) { ox = (ox + after[4]) * 0.7; oz = (oz + after[5]) * 0.7; }
                        double k = Bed(px, pz, y, out double within);
                        // (over a man's head the beds may stand out further: nobody leans there. To 0.55 m from 2.3 m over the ground beside)
                        double free = Math.Max(0, Math.Min(1, (y - low - 2.3) / 0.8));
                        double stand = within < 0.1 ? 0 : (most + 0.39 * free * (0.5 + 0.5 * PlaceRelief.Noise(px * 0.11 + pz * 0.11, y * 0.2, 445))) * (0.15 + 0.85 * TownMesh.Hash((int)k, 3, 443)) + 0.03 * PlaceRelief.Noise(px * 0.8 + pz * 0.8, y * 0.8, 447);
                        stand = Math.Max(0, Math.Min(stand, 0.18 + 0.37 * free));
                        // (the head of the face comes back to the top's own edge, the foot to the ground's)
                        stand *= Math.Min(1, (top - y) / 0.3) * Math.Min(1, 0.4 + (y - low) / 0.5);
                        double high = y >= top - 1e-6 ? High(px, pz) : y;
                        return l.A(px + ox * (stand + 0.01), high, pz + oz * (stand + 0.01));
                    }
                    for (int j = 0; j < n; j++)
                    {
                        double low = Math.Min(foot[s][j], foot[s][j + 1]);
                        if (low > top - 0.25) continue;
                        int rows = Math.Max(1, (int)Math.Ceiling((top - low) / row));
                        double mx = sd[0] + (sd[2] - sd[0]) * (j + 0.5) / n, mz = sd[1] + (sd[3] - sd[1]) * (j + 0.5) / n;
                        for (int r = 0; r < rows; r++)
                        {
                            double ya = low + (top - low) * r / rows, yb = low + (top - low) * (r + 1) / rows;
                            double k = Bed(mx, mz, (ya + yb) / 2, out double within);
                            // a bed's own tone, its joint dark, and the damp toward the foot
                            double tone = (within < 0.14 ? 0.55 : 0.74 + 0.26 * TownMesh.Hash((int)k, 5, 449)) * (0.85 + 0.15 * Math.Min(1, (ya - low) / 2.5));
                            m.Quad(st.Rock, At(j, ya, low), At(j + 1, ya, low), At(j + 1, yb, low), At(j, yb, low), l.Way(sd[4], 0.12, sd[5]), tone, tone, j * step, ya);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The rock breaking the turf, Dunnottar's pudding stone: one rounded hump over the solid's box, worn smooth (its cobbles are the
        /// surface's), turf grown up its sides and in its lee. The hump is the box's height and a little broader than it, so a man is stopped
        /// where he sees rock.
        /// </summary>
        private static void Hump(Lay l, ScotsStyle st, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x0 * 13 + z0 * 7);
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hx = (x1 - x0) / 2, hz = (z1 - z0) / 2, low = Math.Max(y0, y1 - 3.2), high = y1 - low + 0.12;
            m.Lump(st.Rock, l.A(cx, low, cz), new P3(hx * 1.32, high, hz * 1.32), 0, 0.1, 0, seed, 0, 14, 6, null, 0, 0.55, true);
            // turf up its sides: three or four low green shoulders round its foot
            int n = 3 + (int)(2 * TownMesh.Hash(seed, 1, 5));
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * (k + TownMesh.Hash(seed, k, 6)) / n, r = 0.5 + 0.25 * TownMesh.Hash(seed, k, 7);
                m.Lump(st.Turf, l.A(cx + Math.Cos(a) * hx * 1.15, low, cz + Math.Sin(a) * hz * 1.15), new P3(hx * r + 0.4, high * (0.3 + 0.35 * TownMesh.Hash(seed, k, 8)), hz * r + 0.4), 0, 0.12, 0, seed + k, 0, 9, 4, null, 0, 0.55, true);
            }
        }

        /// <summary>A stack of timber: logs laid along its length, course on course, within the solid's box (the top course short of a few).</summary>
        private static void Logs(Lay l, ScotsStyle st, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, b0 = alongX ? z0 : x0, b1 = alongX ? z1 : x1;
            Func<double, double, double, P3> at = (a, y, b) => alongX ? l.A(a, y, b) : l.A(b, y, a);
            int seed = (int)Math.Floor(x0 * 5 + z0 * 11), across = Math.Max(2, (int)Math.Round((b1 - b0) / 0.3)), courses = Math.Max(1, (int)Math.Round((y1 - y0) / 0.27));
            double r = Math.Min((b1 - b0) / across, (y1 - y0) / courses) / 2;
            for (int c = 0; c < courses; c++)
                for (int k = 0; k < across; k++)
                {
                    if (c == courses - 1 && courses > 1 && TownMesh.Hash(k, c, seed) < 0.35) continue;
                    double b = b0 + (b1 - b0) * (k + 0.5) / across, y = y0 + (y1 - y0) * (c + 0.5) / courses, slip = 0.25 * (TownMesh.Hash(k, c, seed + 1) - 0.5);
                    l.M.Pole(st.Timber, at(a0 + 0.02 + Math.Max(0, slip), y, b), at(a1 - 0.02 + Math.Min(0, slip), y, b), r * (0.85 + 0.15 * TownMesh.Hash(k, c, seed + 2)), r * 0.8, 6, true, 0.75 + 0.25 * TownMesh.Hash(k, c, seed + 3));
                }
        }

        /// <summary>A stack of peats: dark turves built up with a batter, its head rounded off and a few fallen at its foot.</summary>
        private static void Peats(Lay l, ScotsStyle st, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            int seed = (int)Math.Floor(x0 * 3 + z0 * 17), courses = Math.Max(2, (int)Math.Round((y1 - y0) / 0.25));
            for (int c = 0; c < courses; c++)
            {
                double t = (double)c / courses, inBy = 0.22 * t * t * Math.Min(x1 - x0, z1 - z0), tone = 0.7 + 0.3 * TownMesh.Hash(c, 1, seed);
                Box(l, st.Earth, x0 + inBy, x1 - inBy, y0 + (y1 - y0) * t, y0 + (y1 - y0) * (c + 1) / courses - 0.02, z0 + inBy, z1 - inBy, tone, true, false);
            }
            for (int k = 0; k < 5; k++)
            {
                double x = x0 + (x1 - x0) * TownMesh.Hash(k, 2, seed), z = TownMesh.Hash(k, 3, seed) < 0.5 ? z0 - 0.2 - 0.3 * TownMesh.Hash(k, 4, seed) : z1 + 0.2 + 0.3 * TownMesh.Hash(k, 4, seed);
                l.M.Box(st.Earth, l.Frame(x, y0, z, 360 * TownMesh.Hash(k, 5, seed)), -0.16, 0.16, 0, 0.08, -0.09, 0.09, 0.8, false, true);
            }
        }

        /// <summary>
        /// A wall long left to itself (an old building's footing, a dry-stone dyke): no ruled line in it. Its head is broken into lengths of their
        /// own heights, never over the solid's own (a man's cover is what the place says it is, or a little less to the eye); stones lie where
        /// they fell at its foot; turf has crept up it and over its ends.
        /// </summary>
        private static void Ragged(Lay l, ScotsStyle st, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            TownMesh m = l.M;
            bool alongX = x1 - x0 >= z1 - z0;
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, b0 = alongX ? z0 : x0, b1 = alongX ? z1 : x1, high = y1 - y0;
            int seed = (int)Math.Floor(x0 * 7 + z0 * 13);
            Func<double, double, double, P3> at = (a, y, b) => alongX ? l.A(a, y, b) : l.A(b, y, a);
            Func<double, double, double, P3> way = (a, y, b) => alongX ? l.Way(a, y, b) : l.Way(b, y, a);
            int k = 0;
            double before = y1 - high * 0.3 * TownMesh.Hash(0, 1, seed);
            for (double a = a0; a < a1 - 1e-6; k++)
            {
                double len = Math.Min(a1 - a, 0.55 + 0.8 * TownMesh.Hash(k, 2, seed));
                if (a1 - a - len < 0.3) len = a1 - a;
                // (every fourth length or so stands whole; the rest have lost a course or three; an end has lost more)
                double lost = TownMesh.Hash(k, 3, seed) < 0.28 ? 0 : high * (0.1 + 0.4 * TownMesh.Hash(k, 4, seed));
                if (a - a0 < 0.6 || a1 - a - len < 0.6) lost = Math.Max(lost, high * (0.3 + 0.3 * TownMesh.Hash(k, 5, seed)));
                double head = Math.Max(y0 + 0.2, y1 - lost), shift = 0.05 * (TownMesh.Hash(k, 6, seed) - 0.5), tone = 0.85 + 0.15 * TownMesh.Hash(k, 7, seed);
                double c0 = b0 + shift, c1 = b1 + shift;
                m.Quad(st.Rubble, at(a, y0, c0), at(a + len, y0, c0), at(a + len, head, c0), at(a, before, c0), way(0, 0, -1), 0.75 * tone, tone, a, y0);
                m.Quad(st.Rubble, at(a, y0, c1), at(a + len, y0, c1), at(a + len, head, c1), at(a, before, c1), way(0, 0, 1), 0.75 * tone, tone, a, y0);
                m.Quad(st.Rubble, at(a, before, c0), at(a + len, head, c0), at(a + len, head, c1), at(a, before, c1), P3.Up, tone, tone, a, c0);
                // (each length's two ends, to its own head there: the lengths stand a little out of line with one another)
                m.Quad(st.Rubble, at(a, y0, c0), at(a, y0, c1), at(a, before, c1), at(a, before, c0), way(-1, 0, 0), 0.8, 0.8, c0, y0);
                m.Quad(st.Rubble, at(a + len, y0, c0), at(a + len, y0, c1), at(a + len, head, c1), at(a + len, head, c0), way(1, 0, 0), 0.8, 0.8, c0, y0);
                // fallen stones at the foot, on one side or the other; turf creeping up it
                if (TownMesh.Hash(k, 8, seed) < 0.55)
                {
                    double side = TownMesh.Hash(k, 9, seed) < 0.5 ? b0 - 0.25 - 0.35 * TownMesh.Hash(k, 10, seed) : b1 + 0.25 + 0.35 * TownMesh.Hash(k, 10, seed), r = 0.14 + 0.16 * TownMesh.Hash(k, 11, seed);
                    m.Lump(st.Rubble, at(a + len / 2, y0 + r * 0.5, side), new P3(r * 1.3, r, r), 360 * TownMesh.Hash(k, 12, seed), 0.25, 2, seed + k, 0.25, 6, 3);
                }
                if (TownMesh.Hash(k, 13, seed) < 0.4)
                {
                    double side = TownMesh.Hash(k, 14, seed) < 0.5 ? b0 - 0.1 : b1 + 0.1;
                    m.Lump(st.Turf, at(a + len / 2, y0 + 0.05, side), new P3(alongX ? 0.7 : 0.4, 0.14 + 0.25 * high * TownMesh.Hash(k, 15, seed), alongX ? 0.4 : 0.7), 0, 0.2, 2, seed + k * 3, 0.3, 7, 3);
                }
                before = head; a += len;
            }
            // its two ends under turf
            foreach (double a in new[] { a0, a1 })
                m.Lump(st.Turf, at(a, y0 + 0.05, (b0 + b1) / 2), new P3(0.6, 0.22, 0.6), 0, 0.2, 2, seed + (a == a0 ? 5 : 9), 0.3, 7, 3);
        }

        /// <summary>A ramp of the place: its top a slope along east-west from <paramref name="from"/> (at x0) to <paramref name="to"/> (at x1), its sides the rock.</summary>
        public static void Ramp(TownMesh m, Func<double, double> north, ScotsStyle st, string stone, double x0, double x1, double z0, double z1, double bottom, double from, double to)
        {
            var l = new Lay { M = m, North = north };
            string rock = st.Rock, top = st.Of(stone);
            m.Quad(top, l.A(x0, from, z0), l.A(x1, to, z0), l.A(x1, to, z1), l.A(x0, from, z1), P3.Up, 1, 1, x0, z0);
            m.Quad(rock, l.A(x0, bottom, z0), l.A(x1, bottom, z0), l.A(x1, to, z0), l.A(x0, from, z0), l.Way(0, 0, -1), 0.8, 1, x0, bottom);
            m.Quad(rock, l.A(x0, bottom, z1), l.A(x1, bottom, z1), l.A(x1, to, z1), l.A(x0, from, z1), l.Way(0, 0, 1), 0.8, 1, x0, bottom);
            m.Quad(rock, l.A(x0, bottom, z0), l.A(x0, bottom, z1), l.A(x0, from, z1), l.A(x0, from, z0), l.Way(-1, 0, 0), 0.8, 1, z0, bottom);
            m.Quad(rock, l.A(x1, bottom, z0), l.A(x1, bottom, z1), l.A(x1, to, z1), l.A(x1, to, z0), l.Way(1, 0, 0), 0.8, 1, z0, bottom);
        }

        /// <summary>The same falling along north-south: its top from <paramref name="south"/> (at z0) to <paramref name="northward"/> (at z1).</summary>
        public static void RampNorth(TownMesh m, Func<double, double> north, ScotsStyle st, string stone, double x0, double x1, double z0, double z1, double bottom, double south, double northward)
        {
            var l = new Lay { M = m, North = north };
            string rock = st.Rock, top = st.Of(stone);
            m.Quad(top, l.A(x0, south, z0), l.A(x1, south, z0), l.A(x1, northward, z1), l.A(x0, northward, z1), P3.Up, 1, 1, x0, z0);
            m.Quad(rock, l.A(x0, bottom, z0), l.A(x1, bottom, z0), l.A(x1, south, z0), l.A(x0, south, z0), l.Way(0, 0, -1), 0.8, 1, x0, bottom);
            m.Quad(rock, l.A(x0, bottom, z1), l.A(x1, bottom, z1), l.A(x1, northward, z1), l.A(x0, northward, z1), l.Way(0, 0, 1), 0.8, 1, x0, bottom);
            m.Quad(rock, l.A(x0, bottom, z0), l.A(x0, bottom, z1), l.A(x0, northward, z1), l.A(x0, south, z0), l.Way(-1, 0, 0), 0.8, 1, z0, bottom);
            m.Quad(rock, l.A(x1, bottom, z0), l.A(x1, bottom, z1), l.A(x1, northward, z1), l.A(x1, south, z0), l.Way(1, 0, 0), 0.8, 1, z0, bottom);
        }

        private static void Box(Lay l, string surface, double x0, double x1, double y0, double y1, double z0, double z1, double foot, bool top, bool bottom)
        {
            TownMesh m = l.M;
            m.Quad(surface, l.A(x0, y0, z0), l.A(x1, y0, z0), l.A(x1, y1, z0), l.A(x0, y1, z0), l.Way(0, 0, -1), foot, 1, x0, y0);
            m.Quad(surface, l.A(x0, y0, z1), l.A(x1, y0, z1), l.A(x1, y1, z1), l.A(x0, y1, z1), l.Way(0, 0, 1), foot, 1, x0, y0);
            m.Quad(surface, l.A(x0, y0, z0), l.A(x0, y0, z1), l.A(x0, y1, z1), l.A(x0, y1, z0), l.Way(-1, 0, 0), foot, 1, z0, y0);
            m.Quad(surface, l.A(x1, y0, z0), l.A(x1, y0, z1), l.A(x1, y1, z1), l.A(x1, y1, z0), l.Way(1, 0, 0), foot, 1, z0, y0);
            if (top) Top(l, surface, x0, x1, y1, z0, z1);
            if (bottom) m.Quad(surface, l.A(x0, y0, z0), l.A(x1, y0, z0), l.A(x1, y0, z1), l.A(x0, y0, z1), -P3.Up, 0.7, 0.7, x0, z0);
        }

        private static void Top(Lay l, string surface, double x0, double x1, double y, double z0, double z1) =>
            l.M.Quad(surface, l.A(x0, y, z0), l.A(x1, y, z0), l.A(x1, y, z1), l.A(x0, y, z1), P3.Up, 1, 1, x0, z0);

        // ---- the dress

        /// <summary>One piece of the dress list, by its kind; <paramref name="floor"/> is the ground's height at a plan point (a path lies on it).</summary>
        public static void Dress(TownMesh m, Func<double, double> north, ScotsStyle st, ScotsPiece p, Func<double, double, double> floor)
        {
            if (st.Skip != null && p.Id != null && st.Skip.Contains(p.Id)) return;
            if (st.Mass && (p.Kind == "crag" || p.Kind == "rockwrap" || p.Kind == "rockface")) return;
            var l = new Lay { M = m, North = north };
            double x = p.At != null ? p.At[0] : 0, z = p.At != null ? p.At[1] : 0;
            double y0 = p.Y != null && p.Y.Length > 0 ? p.Y[0] : 0, y1 = p.Y != null && p.Y.Length > 1 ? p.Y[1] : y0;
            double hx = p.Size != null ? p.Size[0] / 2 : 0, hz = p.Size != null ? p.Size[1] / 2 : 0;
            if (House(l, st, p, x, z, y0, y1, hx, hz)) return;
            switch (p.Kind)
            {
                case "roof":
                    if (p.Crowsteps) Roof(l, st, x - hx, x + hx, z - hz, z + hz, p.Eave, p.Ridge, p.AlongX);
                    else LeanTo(l, st, p.Stone == "timber" ? st.Timber : st.Slate, x - hx, x + hx, z - hz, z + hz, p.Eave, p.Ridge);
                    if (p.Chimneys != null)
                        for (int i = 0; i + 2 < p.Chimneys.Length; i += 3) Chimney(l, st, p.Chimneys[i], p.Chimneys[i + 1], p.Eave, p.Chimneys[i + 2]);
                    break;
                case "window": Window(l, st, x, z, y0, y1, p.Width, p.Facing, p.Lit > 0, true); break;
                case "slit": Window(l, st, x, z, y0, y1, p.Width, p.Facing, p.Lit > 0, false); break;
                case "lancet": Lancet(l, st, x, z, y0, y1, p.Width, p.Facing); break;
                case "gunloop": GunLoop(l, st, x, z, y0, p.Width, p.Facing); break;
                case "doorframe": DoorFrame(l, st, x, z, y0, y1, p.Width, p.Facing, false); break;
                case "brickarch": DoorFrame(l, st, x, z, y0, y1, p.Width, p.Facing, true); break;
                case "roughbrick": RoughBrick(l, st, x, z, y0, y1, p.Width, p.Facing); break;
                case "doorline": new Face(l, x, y0, z, p.Facing).Block(st.Lit, -p.Width / 2, p.Width / 2, 0, 0.022, 0, 0.02); break;
                case "quoins": Quoins(l, st, x, z, y0, y1, p.Size[0], p.Size[1]); break;
                case "corbels": Corbels(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.Out); break;
                case "vault": Vault(l, st.Of(p.Stone), x - hx, x + hx, z - hz, z + hz, p.Spring, p.Crown, p.AlongX); break;
                case "cross": Cross(l, st, x, z, y0, p.Facing, p.Low); break;
                case "bellcote": Bellcote(l, st, x, z, y0, y1); break;
                case "grave": Grave(l, st, x, z, y0, p.Yaw, p.Upright, (int)Math.Floor(x * 7 + z * 3)); break;
                case "hearth": Hearth(l, st, x, z, y0, p.Width, p.Facing, p.Lit > 0); break;
                case "forge": Forge(l, st, x, z, y0, p.Lit > 0); break;
                case "well": Well(l, st, x, z, y0, p.House); break;
                case "ladder": Ladder(l, st, p.Points); break;
                case "path":
                    Path(l, p.Stone == null || p.Stone == "earth" ? st.Trodden : st.Of(p.Stone), p.Points, p.Width, floor);
                    if (p.Stone == null || p.Stone == "earth") Puddles(l, st, p.Points, p.Width, floor);
                    break;
                case "cannon": Gun(l, st, x, z, y0, p.Facing); break;
                case "kale": KaleYard(l, st, x - hx, x + hx, z - hz, z + hz, y0); break;
                case "bones": Bones(l, st, x - hx, x + hx, z - hz, z + hz, y0); break;
                case "burnt": Burnt(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.High); break;
                case "cart": Cart(l, st, x, z, y0, p.Yaw); break;
                case "moor": Moor(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.Points, p.Width); break;
                case "tussocks": Tussocks(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.Points, p.Width); break;
                case "gorse": Gorse(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.High); break;
                case "bank": Bank(l, st.Of(p.Stone ?? "turf"), p.Points, p.Width, p.High, floor, p.Y != null && p.Y.Length > 0 ? y0 : double.NaN); break;
                case "gabions": Gabions(l, st, p.Points, y0); break;
                case "tent": Tent(l, st, x, z, y0, hx, hz, p.High, p.AlongX); break;
                case "deadfire": DeadFire(l, st, x, z, y0); break;
                case "campfire": Fire(l, st, x, y0, z, p.Lit > 0); break;
                case "rockface": RockFace(l, st, p.Points, y0, y1); break;
                // (a file may stand these itself; the story's host stands its own from the place's spots and lights)
                case "windlass": Windlass(m, north, st, x, y0, z, p.Facing, p.High > 0 ? p.High : 2.6, true, p.Yaw); break;
                case "cresset": Cresset(m, north, st, x, y0, z, p.Facing, p.Lit > 0); break;
                case "brazier": Brazier(m, north, st, x, y0, z, p.Lit > 0); break;
                case "rockwrap": RockWrap(l, st, x - hx, x + hx, z - hz, z + hz, y0, y1, p.Sides, p.Out, p.Width, p.Stone == "turf"); break;
                case "scarp": Scarp(l, st, p.Points, y0, y1, p.Eave, p.Out); break;
                case "crag": Crag(l, st, p.Points, y0, y1, (int)Math.Floor(y1 * 3) + (p.Points == null ? 0 : (int)Math.Floor(p.Points[0] + p.Points[1])), p.Sea ? p.High : double.NaN); break;
            }
        }

        /// <summary>
        /// A pitched roof of stone slates between two crow-stepped gables. The slates lie in courses that grow smaller to the ridge, each course's foot
        /// proud of the one below; the gables stand up through the roof in steps, each step capped with a dressed stone; a ridge of dressed stone.
        /// </summary>
        private static void Roof(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double eave, double ridge, bool alongX)
        {
            // (written for a ridge along east-west; a ridge along north-south is the same shape with the plan's two axes changed over)
            Func<double, double, double, P3> at = (a, y, b) => alongX ? l.A(a, y, b) : l.A(b, y, a);
            Func<double, double, double, P3> way = (a, y, b) => alongX ? l.Way(a, y, b) : l.Way(b, y, a);
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, b0 = alongX ? z0 : x0, b1 = alongX ? z1 : x1;
            double mid = (b0 + b1) / 2, half = (b1 - b0) / 2, rise = ridge - eave, gable = 0.55, over = 0.16;
            TownMesh m = l.M;
            // the slates
            int rows = Math.Max(4, Math.Min(22, (int)Math.Round(Math.Sqrt(half * half + rise * rise) / 0.36)));
            foreach (int s in new[] { -1, 1 })
            {
                P3 facing = way(0, half, s * rise);
                for (int r = 0; r < rows; r++)
                {
                    // (courses are deeper at the eave and shallower at the ridge, as stone slates are laid)
                    double t0 = 1 - Math.Pow(1 - (double)r / rows, 1.25), t1 = 1 - Math.Pow(1 - (double)(r + 1) / rows, 1.25);
                    double lift = 0.03, low = eave - over * rise / half, all = rise + over * rise / half;
                    double bo0 = mid + s * (half + over) * (1 - t0), bo1 = mid + s * (half + over) * (1 - t1);
                    double ya = low + all * t0 + lift, yb = low + all * t1;
                    double tone = 0.82 + 0.18 * TownMesh.Hash(r, s + 2, (int)Math.Floor(a0 * 3 + b0));
                    m.Quad(st.Slate, at(a0 + gable - 0.04, ya, bo0), at(a1 - gable + 0.04, ya, bo0), at(a1 - gable + 0.04, yb, bo1), at(a0 + gable - 0.04, yb, bo1), facing, tone, tone, a0, r * 0.4);
                    // the course's foot: the slates' thickness, in shadow
                    m.Quad(st.Slate, at(a0 + gable - 0.04, ya - lift, bo0), at(a1 - gable + 0.04, ya - lift, bo0), at(a1 - gable + 0.04, ya, bo0), at(a0 + gable - 0.04, ya, bo0), way(0, 0, s), 0.45, 0.45, a0, 0);
                }
            }
            Bar(l, st.Dressed, at, way, a0 + gable - 0.06, a1 - gable + 0.06, ridge - 0.02, ridge + 0.14, mid - 0.13, mid + 0.13, 0.9);
            // the gables
            int steps = Math.Max(3, (int)Math.Round(rise / 0.42));
            foreach (int e in new[] { 0, 1 })
            {
                double g0 = e == 0 ? a0 : a1 - gable, g1 = g0 + gable;
                for (int i = 0; i < steps; i++)
                {
                    double ya = eave + rise * i / steps, yb = eave + rise * (i + 1) / steps + 0.24, h = half * (1 - (double)i / steps), tread = half / steps;
                    Bar(l, st.Rubble, at, way, g0, g1, ya, yb - 0.1, mid - h, mid + h, 1, false);
                    if (i == steps - 1) { Bar(l, st.Dressed, at, way, g0 - 0.03, g1 + 0.03, yb - 0.1, yb + 0.02, mid - h - 0.03, mid + h + 0.03, 1); continue; }
                    // each step's cope: a dressed stone on its outer tread, a thumb proud of the gable's two faces
                    foreach (int s in new[] { -1, 1 })
                    {
                        double c0 = s < 0 ? mid - h - 0.03 : mid + h - tread - 0.02, c1 = s < 0 ? mid - h + tread + 0.02 : mid + h + 0.03;
                        Bar(l, st.Dressed, at, way, g0 - 0.03, g1 + 0.03, yb - 0.1, yb, c0, c1, 1);
                    }
                }
                // the skew putts: the stones the lowest steps start from, at the wall's head
                foreach (int s in new[] { -1, 1 })
                    Bar(l, st.Dressed, at, way, g0 - 0.04, g1 + 0.04, eave - 0.3, eave, mid + s * half - (s < 0 ? 0.05 : 0.3), mid + s * half + (s < 0 ? 0.3 : 0.05), 0.95);
            }
        }

        // A box in a roof's own axes (a along the ridge, b across it).
        private static void Bar(Lay l, string surface, Func<double, double, double, P3> at, Func<double, double, double, P3> way, double a0, double a1, double y0, double y1, double b0, double b1, double shade, bool top = true)
        {
            TownMesh m = l.M;
            m.Quad(surface, at(a0, y0, b0), at(a1, y0, b0), at(a1, y1, b0), at(a0, y1, b0), way(0, 0, -1), shade, shade, a0, y0);
            m.Quad(surface, at(a0, y0, b1), at(a1, y0, b1), at(a1, y1, b1), at(a0, y1, b1), way(0, 0, 1), shade, shade, a0, y0);
            m.Quad(surface, at(a0, y0, b0), at(a0, y0, b1), at(a0, y1, b1), at(a0, y1, b0), way(-1, 0, 0), shade, shade, b0, y0);
            m.Quad(surface, at(a1, y0, b0), at(a1, y0, b1), at(a1, y1, b1), at(a1, y1, b0), way(1, 0, 0), shade, shade, b0, y0);
            if (top) m.Quad(surface, at(a0, y1, b0), at(a1, y1, b0), at(a1, y1, b1), at(a0, y1, b1), P3.Up, shade, shade, a0, b0);
        }

        /// <summary>A lean-to of stone slates or of boards: its head along the south side (against the wall it leans on, at <paramref name="ridge"/>), its eave along the north.</summary>
        private static void LeanTo(Lay l, ScotsStyle st, string surface, double x0, double x1, double z0, double z1, double eave, double ridge)
        {
            TownMesh m = l.M;
            int rows = Math.Max(4, Math.Min(22, (int)Math.Round((z1 - z0) / 0.4)));
            P3 facing = l.Way(0, z1 - z0, ridge - eave);
            for (int r = 0; r < rows; r++)
            {
                double t0 = (double)r / rows, t1 = (double)(r + 1) / rows, over = 0.25;
                double za = z1 + over - (z1 + over - z0) * t0, zb = z1 + over - (z1 + over - z0) * t1, ya = eave + (ridge - eave) * t0 + 0.03, yb = eave + (ridge - eave) * t1;
                double tone = 0.82 + 0.18 * TownMesh.Hash(r, 5, (int)Math.Floor(x0 * 3 + z0));
                m.Quad(surface, l.A(x0 - 0.15, ya, za), l.A(x1 + 0.15, ya, za), l.A(x1 + 0.15, yb, zb), l.A(x0 - 0.15, yb, zb), facing, tone, tone, x0, r * 0.4);
                m.Quad(surface, l.A(x0 - 0.15, ya - 0.03, za), l.A(x1 + 0.15, ya - 0.03, za), l.A(x1 + 0.15, ya, za), l.A(x0 - 0.15, ya, za), l.Way(0, 0, 1), 0.45, 0.45, x0, 0);
            }
            // its two ends: the walls' heads carried up under the roof
            string end = surface == st.Slate ? st.Rubble : surface;
            m.Tri(end, l.A(x0, eave, z1), l.A(x0, eave, z0), l.A(x0, ridge, z0), l.Way(-1, 0, 0));
            m.Tri(end, l.A(x1, eave, z1), l.A(x1, eave, z0), l.A(x1, ridge, z0), l.Way(1, 0, 0));
        }

        private static void Chimney(Lay l, ScotsStyle st, double x, double z, double from, double top)
        {
            Box(l, st.Rubble, x - 0.45, x + 0.45, from, top - 0.14, z - 0.35, z + 0.35, 1, false, false);
            Box(l, st.Dressed, x - 0.52, x + 0.52, top - 0.14, top, z - 0.42, z + 0.42, 1, true, true);
        }

        /// <summary>
        /// A window in its dressed margin (jambs, lintel, sill, a thumb proud of the rubble), the glass dark or lit, iron stanchions in it; or
        /// (<paramref name="barred"/> false) a slit: two long jamb stones and the dark between.
        /// </summary>
        private static void Window(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing, bool lit, bool barred)
        {
            var f = new Face(l, x, y0, z, facing);
            double w = width / 2, h = y1 - y0, jamb = barred ? 0.16 : 0.11, proud = 0.025;
            f.Block(st.Dressed, -w - jamb, -w, 0, h, 0, proud);
            f.Block(st.Dressed, w, w + jamb, 0, h, 0, proud);
            f.Block(st.Dressed, -w - jamb - 0.05, w + jamb + 0.05, h, h + (barred ? 0.22 : 0.16), 0, proud);
            f.Block(st.Dressed, -w - jamb - 0.03, w + jamb + 0.03, -0.12, 0, 0, proud + (barred ? 0.03 : 0));
            f.Pane(lit ? st.Lit : st.Dark, -w, w, 0, h, 0.004);
            if (!barred || width < 0.4) return;
            int bars = Math.Max(1, (int)Math.Round(width / 0.22) - 1);
            for (int i = 1; i <= bars; i++) l.M.Pole(st.Iron, f.P(-w + width * i / (bars + 1), 0, 0.012), f.P(-w + width * i / (bars + 1), h, 0.012), 0.011, 0.011, 4);
            l.M.Pole(st.Iron, f.P(-w, h * 0.5, 0.014), f.P(w, h * 0.5, 0.014), 0.011, 0.011, 4);
        }

        /// <summary>A kirk's lancet: a narrow light under a pointed head, its margin dressed.</summary>
        private static void Lancet(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing)
        {
            var f = new Face(l, x, y0, z, facing);
            double w = width / 2, h = y1 - y0, spring = h - width * 0.9, jamb = 0.14, proud = 0.025;
            f.Block(st.Dressed, -w - jamb, -w, 0, spring, 0, proud);
            f.Block(st.Dressed, w, w + jamb, 0, spring, 0, proud);
            f.Block(st.Dressed, -w - jamb - 0.03, w + jamb + 0.03, -0.12, 0, 0, proud + 0.03);
            f.Pane(st.Dark, -w, w, 0, spring, 0.004);
            TownMesh m = l.M;
            m.Tri(st.Dark, f.P(-w, spring, 0.004), f.P(w, spring, 0.004), f.P(0, h, 0.004), f.Out);
            // the head: two dressed stones meeting at the point
            m.Quad(st.Dressed, f.P(-w - jamb, spring, proud), f.P(-w, spring, proud), f.P(0, h, proud), f.P(0, h + jamb * 1.3, proud), f.Out);
            m.Quad(st.Dressed, f.P(w, spring, proud), f.P(w + jamb, spring, proud), f.P(0, h + jamb * 1.3, proud), f.P(0, h, proud), f.Out);
        }

        /// <summary>A wide-mouthed gun loop of the 16th century: one long dressed stone lying in the rubble, a flat oval cut through it, dark.</summary>
        private static void GunLoop(Lay l, ScotsStyle st, double x, double z, double y, double width, double facing)
        {
            var f = new Face(l, x, y, z, facing);
            double w = width / 2, h = width * 0.42;
            f.Block(st.Dressed, -w - 0.18, w + 0.18, -0.14, h + 0.14, 0, 0.03);
            TownMesh m = l.M;
            int n = 10;
            P3 mid = f.P(0, h / 2, 0.034);
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                m.Tri(st.Dark, mid, f.P(w * Math.Cos(a0), h / 2 + h / 2 * Math.Sin(a0), 0.034), f.P(w * Math.Cos(a1), h / 2 + h / 2 * Math.Sin(a1), 0.034), f.Out);
            }
        }

        /// <summary>
        /// A doorway's dressed margin: jambs of long and short stones and a lintel (the opening itself is the place's own). <paramref name="arch"/>: an old
        /// arch's ring instead, a low round head of voussoirs over the jambs: what a bricked-up door keeps of itself.
        /// </summary>
        private static void DoorFrame(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing, bool arch)
        {
            var f = new Face(l, x, y0, z, facing);
            double w = width / 2, h = y1 - y0, proud = 0.03;
            int courses = Math.Max(2, (int)Math.Round(h / Course));
            for (int i = 0; i < courses; i++)
            {
                double v0 = h * i / courses, v1 = h * (i + 1) / courses, len = i % 2 == 0 ? 0.34 : 0.2, tone = 0.9 + 0.1 * TownMesh.Hash(i, 3, (int)Math.Floor(x * 5 + z));
                f.Block(st.Dressed, -w - len, -w, v0, v1 - 0.012, 0, proud, tone);
                f.Block(st.Dressed, w, w + len, v0, v1 - 0.012, 0, proud, tone);
            }
            if (!arch) { f.Block(st.Dressed, -w - 0.4, w + 0.4, h, h + 0.3, 0, proud + 0.01); return; }
            int stones = 7;
            for (int i = 0; i < stones; i++)
            {
                double a0 = Math.PI * i / stones, a1 = Math.PI * (i + 1) / stones - 0.02, r0 = w, r1 = w + 0.3, lift = h - w * 0.35, squash = 0.35;
                l.M.Quad(st.Dressed, f.P(r0 * Math.Cos(a0), lift + r0 * squash * Math.Sin(a0), proud), f.P(r1 * Math.Cos(a0), lift + (r1 * squash + 0.2) * Math.Sin(a0), proud),
                    f.P(r1 * Math.Cos(a1), lift + (r1 * squash + 0.2) * Math.Sin(a1), proud), f.P(r0 * Math.Cos(a1), lift + r0 * squash * Math.Sin(a1), proud), f.Out, 0.9 + 0.1 * TownMesh.Hash(i, 9, 4), 1);
            }
        }

        /// <summary>The back of a wall bricked up in haste: mortar squeezed from the joints and never struck off, a brick or two left where they fell.</summary>
        private static void RoughBrick(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing)
        {
            var f = new Face(l, x, y0, z, facing);
            int seed = (int)Math.Floor(x * 11 + z * 5);
            for (int i = 0; i < 26; i++)
            {
                double u = (TownMesh.Hash(i, 1, seed) - 0.5) * width * 0.94, v = Math.Round(TownMesh.Hash(i, 2, seed) * (y1 - y0) / 0.075) * 0.075, len = 0.05 + 0.1 * TownMesh.Hash(i, 3, seed);
                f.Block(st.Dressed, u - len / 2, u + len / 2, v - 0.012, v + 0.012, 0, 0.012 + 0.016 * TownMesh.Hash(i, 4, seed), 1.25);
            }
            for (int i = 0; i < 3; i++)
            {
                P3 at = f.P((TownMesh.Hash(i, 6, seed) - 0.5) * width, 0, 0.25 + 0.3 * TownMesh.Hash(i, 7, seed));
                l.M.Box(st.Brick, new TownFrame(at, 360 * TownMesh.Hash(i, 8, seed)), -0.11, 0.11, 0, 0.07, -0.05, 0.05, 1, false, true);
            }
        }

        /// <summary>
        /// A building's dressed corner: long and short stones by turns up it, each seen on both of the corner's faces and a thumb proud of the rubble.
        /// (<paramref name="dx"/>, <paramref name="dz"/>): the two ways out of the corner, each -1 or 1 (east or west, north or south).
        /// </summary>
        private static void Quoins(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double dx, double dz)
        {
            int courses = Math.Max(1, (int)Math.Round((y1 - y0) / Course));
            double proud = 0.02;
            TownMesh m = l.M;
            for (int i = 0; i < courses; i++)
            {
                double v0 = y0 + (y1 - y0) * i / courses, v1 = y0 + (y1 - y0) * (i + 1) / courses - 0.012;
                // (seen by firelight: "too regular a ladder". No two stones of one length: a long one 0.5 to 0.78, a short one 0.22 to 0.38, and now and then two longs or two shorts follow)
                int qs = (int)Math.Floor(x * 3 + z * 5);
                bool longX = (i % 2 == 0) != (TownMesh.Hash(i, 7, qs) < 0.18);
                double qa = 0.5 + 0.28 * TownMesh.Hash(i, 5, qs), qb = 0.22 + 0.16 * TownMesh.Hash(i, 6, qs);
                double onX = longX ? qa : qb, onZ = longX ? qb : qa, tone = 0.8 + 0.2 * TownMesh.Hash(i, 2, qs);
                double xo = x + dx * proud, zo = z + dz * proud;
                // the face that looks along dz (it runs back along x from the corner), then the face that looks along dx
                m.Quad(st.Dressed, l.A(xo, v0, zo), l.A(x - dx * onX, v0, zo), l.A(x - dx * onX, v1, zo), l.A(xo, v1, zo), l.Way(0, 0, dz), tone, tone, 0, v0);
                m.Quad(st.Dressed, l.A(xo, v0, zo), l.A(xo, v0, z - dz * onZ), l.A(xo, v1, z - dz * onZ), l.A(xo, v1, zo), l.Way(dx, 0, 0), tone, tone, 0, v0);
                // their returns into the rubble, and each stone's top
                m.Quad(st.Dressed, l.A(x - dx * onX, v0, zo), l.A(x - dx * onX, v0, z), l.A(x - dx * onX, v1, z), l.A(x - dx * onX, v1, zo), l.Way(-dx, 0, 0), tone * 0.8, tone * 0.8);
                m.Quad(st.Dressed, l.A(xo, v0, z - dz * onZ), l.A(x, v0, z - dz * onZ), l.A(x, v1, z - dz * onZ), l.A(xo, v1, z - dz * onZ), l.Way(0, 0, -dz), tone * 0.8, tone * 0.8);
                m.Quad(st.Dressed, l.A(xo, v1, zo), l.A(x - dx * onX, v1, zo), l.A(x - dx * onX, v1, z), l.A(xo, v1, z), P3.Up, tone * 0.7, tone * 0.7);
                m.Quad(st.Dressed, l.A(xo, v1, zo), l.A(xo, v1, z - dz * onZ), l.A(x, v1, z - dz * onZ), l.A(x, v1, zo), P3.Up, tone * 0.7, tone * 0.7);
            }
        }

        /// <summary>A parapet's corbel table round a tower's head at <paramref name="y"/>: corbels of two stages every 0.6 m, a continuous course on them.</summary>
        private static void Corbels(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, double outBy)
        {
            Box(l, st.Dressed, x0 - outBy, x1 + outBy, y + 0.25, y + 0.42, z0 - outBy, z1 + outBy, 1, true, true);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                double from = alongX ? x0 : z0, to = alongX ? x1 : z1;
                int n = Math.Max(2, (int)Math.Round((to - from) / 0.6));
                double face = side == 0 ? z0 : side == 1 ? z1 : side == 2 ? x0 : x1, sign = side % 2 == 0 ? -1 : 1;
                for (int i = 0; i <= n; i++)
                {
                    double c = from + (to - from) * i / n;
                    for (int stage = 0; stage < 2; stage++)
                    {
                        double reach = outBy * (stage == 0 ? 0.45 : 0.9), v0 = y - 0.12 + 0.18 * stage, v1 = v0 + 0.19;
                        double f0 = sign < 0 ? face - reach : face, f1 = sign < 0 ? face : face + reach;
                        if (alongX) Box(l, st.Dressed, c - 0.12, c + 0.12, v0, v1, f0, f1, 0.85, false, true);
                        else Box(l, st.Dressed, f0, f1, v0, v1, c - 0.12, c + 0.12, 0.85, false, true);
                    }
                }
            }
        }

        /// <summary>A barrel vault's soffit over a room, seen from under it: rubble on its centring's line, from the spring on both sides to the crown.</summary>
        private static void Vault(Lay l, string surface, double x0, double x1, double z0, double z1, double spring, double crown, bool alongX)
        {
            Func<double, double, double, P3> at = (a, y, b) => alongX ? l.A(a, y, b) : l.A(b, y, a);
            Func<double, double, double, P3> way = (a, y, b) => alongX ? l.Way(a, y, b) : l.Way(b, y, a);
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, b0 = alongX ? z0 : x0, b1 = alongX ? z1 : x1, mid = (b0 + b1) / 2, half = (b1 - b0) / 2;
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                double t0 = Math.PI * i / n, t1 = Math.PI * (i + 1) / n;
                double ba = mid - half * Math.Cos(t0), bb = mid - half * Math.Cos(t1), ya = spring + (crown - spring) * Math.Sin(t0), yb = spring + (crown - spring) * Math.Sin(t1);
                double tm = (t0 + t1) / 2;
                l.M.Quad(surface, at(a0, ya, ba), at(a1, ya, ba), at(a1, yb, bb), at(a0, yb, bb), way(0, -Math.Sin(tm), Math.Cos(tm)), 0.85, 0.85, a0, i * half * Math.PI / n);
            }
            // the two ends over the spring: the walls carried up to the soffit
            foreach (double a in new[] { a0, a1 })
                for (int i = 0; i < n; i++)
                {
                    double t0 = Math.PI * i / n, t1 = Math.PI * (i + 1) / n;
                    l.M.Tri(surface, at(a, crown + 0.01, mid - half * Math.Cos((t0 + t1) / 2)), at(a, spring + (crown - spring) * Math.Sin(t0), mid - half * Math.Cos(t0)),
                        at(a, spring + (crown - spring) * Math.Sin(t1), mid - half * Math.Cos(t1)), way(a == a0 ? 1 : -1, 0, 0), 0.8);
                }
        }

        /// <summary>
        /// A consecration cross: a cross with splayed arms cut into a round of dressed stone set in the wall at <paramref name="y"/> (its middle).
        /// <paramref name="low"/>: the one cut in a slab of its own, paler and newer than the rest.
        /// </summary>
        private static void Cross(Lay l, ScotsStyle st, double x, double z, double y, double facing, bool low)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            double r = 0.21, proud = low ? 0.02 : 0.012, shade = low ? 1.2 : 0.95;
            int n = 12;
            P3 mid = f.P(0, 0, proud);
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                m.Tri(st.Dressed, mid, f.P(r * Math.Cos(a0), r * Math.Sin(a0), proud), f.P(r * Math.Cos(a1), r * Math.Sin(a1), proud), f.Out, shade);
            }
            // four arms, each narrow at the middle and splayed at its end (a cross pattee), cut dark
            for (int arm = 0; arm < 4; arm++)
            {
                double a = Math.PI / 2 * arm, c = Math.Cos(a), s = Math.Sin(a), reach = r * 0.82, thin = 0.014, wide = 0.05;
                Func<double, double, P3> p = (along, across) => f.P(c * along - s * across, s * along + c * across, proud + 0.003);
                m.Quad(st.Dark, p(0.01, -thin), p(reach, -wide), p(reach, wide), p(0.01, thin), f.Out);
            }
        }

        /// <summary>A bell-cote on a gable's head: two dressed piers, a gablet over them, the bell hung between.</summary>
        private static void Bellcote(Lay l, ScotsStyle st, double x, double z, double y0, double y1)
        {
            foreach (int s in new[] { -1, 1 }) Box(l, st.Dressed, x - 0.3, x + 0.3, y0 - 0.6, y1 - 0.5, z + s * 0.68 - 0.22, z + s * 0.68 + 0.22, 1, false, false);
            Box(l, st.Dressed, x - 0.36, x + 0.36, y1 - 0.5, y1 - 0.3, z - 1.0, z + 1.0, 1, true, true);
            TownMesh m = l.M;
            foreach (int s in new[] { -1, 1 })
            {
                m.Quad(st.Dressed, l.A(x - 0.36, y1 - 0.3, z + s * 1.0), l.A(x + 0.36, y1 - 0.3, z + s * 1.0), l.A(x + 0.36, y1 + 0.35, z), l.A(x - 0.36, y1 + 0.35, z), l.Way(0, 1, s));
                m.Tri(st.Dressed, l.A(x + s * 0.36, y1 - 0.3, z - 1.0), l.A(x + s * 0.36, y1 - 0.3, z + 1.0), l.A(x + s * 0.36, y1 + 0.35, z), l.Way(s, 0, 0));
            }
            m.Pole(st.Iron, l.A(x, y1 - 0.62, z), l.A(x, y1 - 1.12, z), 0.07, 0.24, 8, true);
            m.Pole(st.Timber, l.A(x, y1 - 0.56, z - 0.48), l.A(x, y1 - 0.56, z + 0.48), 0.05, 0.05, 5, true);
        }

        /// <summary>A grave: a ledger slab lying in the turf, or a headstone standing in it a little out of true.</summary>
        private static void Grave(Lay l, ScotsStyle st, double x, double z, double y, double yaw, bool upright, int seed)
        {
            TownFrame f = l.Frame(x, y, z, yaw * 180 / Math.PI);
            if (upright) l.M.Beam(st.Dressed, f, -0.34, 0.34, -0.1, -0.1, 0.95 + 0.3 * TownMesh.Hash(seed, 1, 5), 0.9 + 0.3 * TownMesh.Hash(seed, 2, 5), -0.07, 0.07, 0.8, false, true, 0.04 * (TownMesh.Hash(seed, 3, 5) - 0.5));
            else l.M.Box(st.Flags, f, -0.5, 0.5, -0.05, 0.1 + 0.05 * TownMesh.Hash(seed, 4, 5), -1.0, 1.0, 0.85, false, true);
        }

        /// <summary>A fireplace in a wall: dressed jambs and a long lintel, the fire's place dark (or embers).</summary>
        private static void Hearth(Lay l, ScotsStyle st, double x, double z, double y, double width, double facing, bool lit)
        {
            var f = new Face(l, x, y, z, facing);
            double w = width / 2;
            f.Block(st.Dressed, -w - 0.3, -w, 0, 1.5, 0, 0.12);
            f.Block(st.Dressed, w, w + 0.3, 0, 1.5, 0, 0.12);
            f.Block(st.Dressed, -w - 0.4, w + 0.4, 1.5, 1.9, 0, 0.16);
            f.Pane(st.Dark, -w, w, 0, 1.5, 0.006);
            if (lit) f.Block(st.Ember, -0.3, 0.3, 0.02, 0.12, 0.006, 0.25, 1);
        }

        /// <summary>A smith's forge: a rubble hearth waist high, the fire banked on it (embers, no flame), a hood of boards over it, the anvil on its block.</summary>
        private static void Forge(Lay l, ScotsStyle st, double x, double z, double y, bool lit)
        {
            Box(l, st.Rubble, x - 0.8, x + 0.8, y, y + 0.8, z - 0.6, z + 0.6, 0.85, true, false);
            Box(l, lit ? st.Ember : st.Dark, x - 0.3, x + 0.3, y + 0.8, y + 0.86, z - 0.25, z + 0.25, 1, true, false);
            TownMesh m = l.M;
            double h0 = y + 1.75, h1 = y + 2.7;
            m.Quad(st.Timber, l.A(x - 0.85, h0, z + 0.65), l.A(x + 0.85, h0, z + 0.65), l.A(x + 0.3, h1, z + 0.1), l.A(x - 0.3, h1, z + 0.1), l.Way(0, 0.5, 1));
            m.Quad(st.Timber, l.A(x - 0.85, h0, z - 0.6), l.A(x - 0.85, h0, z + 0.65), l.A(x - 0.3, h1, z + 0.1), l.A(x - 0.3, h1, z - 0.3), l.Way(-1, 0.5, 0));
            m.Quad(st.Timber, l.A(x + 0.85, h0, z - 0.6), l.A(x + 0.85, h0, z + 0.65), l.A(x + 0.3, h1, z + 0.1), l.A(x + 0.3, h1, z - 0.3), l.Way(1, 0.5, 0));
            Box(l, st.Timber, x + 1.3, x + 1.75, y, y + 0.55, z + 0.5, z + 0.95, 0.8, true, false);
            Box(l, st.Iron, x + 1.2, x + 1.85, y + 0.55, y + 0.75, z + 0.62, z + 0.83, 1, true, true);
        }

        /// <summary>
        /// A well's gear over its stone ring (the ring is the place's own): two posts, the windlass, the rope down; with <paramref name="house"/>, a
        /// roof of boards over it on the same posts, and the watch's lantern hung under its eave.
        /// </summary>
        private static void Well(Lay l, ScotsStyle st, double x, double z, double y, bool house)
        {
            TownMesh m = l.M;
            foreach (int s in new[] { -1, 1 }) m.Pole(st.Timber, l.A(x + s * 1.1, y, z), l.A(x + s * 1.1, y + 2.4, z), 0.08, 0.07, 6, true);
            m.Pole(st.Timber, l.A(x - 1.2, y + 2.05, z), l.A(x + 1.2, y + 2.05, z), 0.09, 0.09, 8, true);
            m.Pole(st.Timber, l.A(x + 1.2, y + 2.05, z), l.A(x + 1.2, y + 1.8, z + 0.3), 0.025, 0.025, 4, true);
            m.Pole("hessian", l.A(x, y + 2.0, z), l.A(x, y + 0.4, z), 0.015, 0.015, 4);
            if (!house) return;
            foreach (int s in new[] { -1, 1 })
                m.Quad(st.Timber, l.A(x - 1.6, y + 2.35, z + s * 1.5), l.A(x + 1.6, y + 2.35, z + s * 1.5), l.A(x + 1.6, y + 3.1, z), l.A(x - 1.6, y + 3.1, z), l.Way(0, 1.5, s * 0.75));
            foreach (int s in new[] { -1, 1 })
                m.Tri(st.Timber, l.A(x + s * 1.6, y + 2.35, z - 1.5), l.A(x + s * 1.6, y + 2.35, z + 1.5), l.A(x + s * 1.6, y + 3.1, z), l.Way(s, 0, 0));
            // (the lantern itself is the place's light; here its horn box)
            Box(l, st.Lit, x + 0.95, x + 1.07, y + 1.78, y + 1.98, z + 0.15, z + 0.27, 1, true, true);
        }

        /// <summary>A ladder between two points ([east, north, up] by turns: its foot, its head): two poles and the rungs.</summary>
        private static void Ladder(Lay l, ScotsStyle st, double[] ends)
        {
            if (ends == null || ends.Length < 6) return;
            P3 foot = l.A(ends[0], ends[2], ends[1]), head = l.A(ends[3], ends[5], ends[4]);
            P3 run = head - foot, side = P3.Cross(run, P3.Up).Unit * 0.22;
            TownMesh m = l.M;
            P3 over = run.Unit * 0.5;
            m.Pole(st.Timber, foot - side, head - side + over, 0.03, 0.028, 5, true);
            m.Pole(st.Timber, foot + side, head + side + over, 0.03, 0.028, 5, true);
            int rungs = Math.Max(2, (int)(run.Length / 0.3));
            for (int i = 1; i <= rungs; i++) m.Pole(st.Timber, foot - side + run * ((double)i / (rungs + 1)), foot + side + run * ((double)i / (rungs + 1)), 0.016, 0.016, 4);
        }

        /// <summary>A trodden way over the turf: bare earth a finger over the ground, along its corners ([east, north] by turns), ragged at its edges.</summary>
        private static void Path(Lay l, string surface, double[] points, double width, Func<double, double, double> floor)
        {
            if (points == null || points.Length < 4) return;
            TownMesh m = l.M;
            var left = new List<P3>();
            var right = new List<P3>();
            int k = 0;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                double ax = points[i], az = points[i + 1], bx = points[i + 2], bz = points[i + 3], length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                if (length < 1e-6) continue;
                int n = Math.Max(1, (int)(length / 1.5));
                double nx = -(bz - az) / length, nz = (bx - ax) / length;
                for (int j = i == 0 ? 0 : 1; j <= n; j++, k++)
                {
                    double x = ax + (bx - ax) * j / n, z = az + (bz - az) * j / n;
                    double wl = width / 2 * (0.8 + 0.4 * TownMesh.Hash(k, 1, 17)), wr = width / 2 * (0.8 + 0.4 * TownMesh.Hash(k, 2, 17));
                    left.Add(l.A(x + nx * wl, (floor == null ? 0 : floor(x + nx * wl, z + nz * wl)) + 0.02, z + nz * wl));
                    right.Add(l.A(x - nx * wr, (floor == null ? 0 : floor(x - nx * wr, z - nz * wr)) + 0.02, z - nz * wr));
                }
            }
            for (int i = 0; i + 1 < left.Count; i++) m.Quad(surface, right[i], right[i + 1], left[i + 1], left[i], P3.Up, 0.9, 0.9, 0, i * 1.5);
        }

        /// <summary>
        /// The living rock of a cliff's face, over the flat side of the ground's own box: Dunnottar's conglomerate (pudding stone). No beds: a
        /// few great rounded buttresses bulging out and down from the lip, split by deep upright clefts where one buttress meets the next, turf
        /// hanging over the lip, lying in every hollow and on the easier slopes between. The big forms only; the cobbles are the surface's.
        /// <paramref name="points"/>: the face's line in the plan ([east, north] by turns), gone along with the rock on the left hand; the face
        /// falls from <paramref name="y1"/> at that line to <paramref name="y0"/>, standing out further the lower it is. Nothing of it is ruled:
        /// the cliff's edge lies beyond the wall's foot on a shelf of turf of its own breadth and height everywhere, gullies bite back to the
        /// wall, a slab has slipped off the face, boulders lie at the foot, and where it stands in the sea (<paramref name="sea"/>) the sea has undercut it.
        /// </summary>
        private static void Crag(Lay l, ScotsStyle st, double[] points, double y0, double y1, int seed, double sea = double.NaN)
        {
            if (points == null || points.Length < 4 || y1 - y0 < 1) return;
            TownMesh m = l.M;
            bool surf = !double.IsNaN(sea) && y0 < sea + 0.5;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                double ax = points[i], az = points[i + 1], bx = points[i + 2], bz = points[i + 3], length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                if (length < 1) continue;
                double dx = (bx - ax) / length, dz = (bz - az) / length, ox = dz, oz = -dx;
                // the buttresses: where each begins along the line, 6 to 40 m broad (most of them narrow, a few great), the last ending with the line
                var starts = new List<double> { 0 };
                for (int k = 0; starts[starts.Count - 1] < length; k++) { double h = TownMesh.Hash(k, i, seed); starts.Add(starts[starts.Count - 1] + 6 + 34 * h * h); }
                if (starts.Count > 2 && length - starts[starts.Count - 2] < 5) starts.RemoveAt(starts.Count - 2);
                starts[starts.Count - 1] = length;
                int count = starts.Count - 1;
                // what each is: 0 a buttress, 1 a steep green slope lying back, 2 a gully biting back to the wall's foot (on a long face two or
                // three, the first of them green to its foot)
                var what = new int[count];
                int gullies = 0;
                for (int k = 0; k < count; k++)
                {
                    double h = TownMesh.Hash(k, i + 9, seed), wide = starts[k + 1] - starts[k];
                    if (k > 0 && k < count - 1 && wide < 16 && what[k - 1] != 2 && h < 0.3 && gullies < 3) { what[k] = 2; gullies++; }
                    else if (h > 0.8) what[k] = 1;
                }
                if (gullies == 0 && count >= 5) { what[count / 2] = 2; gullies = 1; }
                int firstGully = Array.IndexOf(what, 2);
                double top = y1 - y0;
                int across = Math.Max(2, (int)Math.Ceiling(length / 2.2)), down = Math.Max(5, Math.Min(17, (int)Math.Ceiling(top / 2.6))) + 1;
                var grid = new P3[down + 1, across + 1];
                var deep = new double[across + 1];
                var kind = new int[across + 1];
                var footOut = new double[across + 1];
                for (int c = 0; c <= across; c++)
                {
                    double u = length * c / across;
                    int b = 0;
                    while (b + 1 < count && u > starts[b + 1]) b++;
                    // (how far through its buttress: 0 and 1 in the clefts on either side, where the rock stands back)
                    double t = (u - starts[b]) / (starts[b + 1] - starts[b]), round = Math.Pow(Math.Sin(Math.PI * Math.Max(0, Math.Min(1, t))), 0.38);
                    // (no two alike: how far each stands out, where its belly is, which way it leans)
                    double big = 0.3 + 1.0 * TownMesh.Hash(b, i + 3, seed), peak = 0.55 + 0.6 * TownMesh.Hash(b, i + 5, seed), lean = 7 * (TownMesh.Hash(b, i + 7, seed) - 0.5);
                    bool gully = what[b] == 2, slope = what[b] == 1, green = gully && b == firstGully;
                    kind[c] = green ? 2 : gully ? 1 : 0;
                    deep[c] = gully ? 0.25 + 0.2 * Math.Sin(Math.PI * t) : round;
                    // the lip: beyond the wall's foot the ground runs out on a shelf of turf, 1 to 8 m broad, and the cliff's own edge is where
                    // the shelf ends, up to a metre over the wall's foot or as much as 5 m under it; in a gully there is no shelf, the break
                    // is at the wall's foot (which stands there on its own made footing)
                    double wx = ax + dx * u, wz = az + dz * u;
                    double shelf = gully ? 0.35 : (1 + 7 * (0.5 + 0.5 * PlaceRelief.Noise(wx / 19, wz / 19, seed + 11)) * round) * (0.5 + 0.5 * big);
                    double drop = gully ? 0.3 : Math.Max(-1, 2 + 3.4 * PlaceRelief.Noise(wx / 27 + 3.1, wz / 27, seed + 13) + 1.5 * PlaceRelief.Noise(wx / 8, wz / 8, seed + 17)) * Math.Min(1, shelf / 3);
                    // (seen at night from the road: "two great dark curved fins, like horns". A face's free end stood open, its whole swollen profile seen from the side.
                    // Every piece now dies back to its own line over its last 7 m at either end, so the end closes on the rock it dresses: a cleft where two pieces meet)
                    double fromEnd = Math.Min(i == 0 ? u : 1e9, i + 4 >= points.Length ? length - u : 1e9), ends = fromEnd >= 7 ? 1 : fromEnd / 7 * fromEnd / 7 * (3 - 2 * fromEnd / 7);
                    shelf *= ends; drop *= ends;
                    double lipY = y1 - drop, fall = lipY - y0;
                    grid[0, c] = l.A(wx, y1 - 0.04, wz);
                    for (int r = 1; r <= down; r++)
                    {
                        double v = (double)(r - 1) / (down - 1), y = lipY - fall * v;
                        // the lip rolls over (turf), the belly bulges, the foot spreads; a cleft keeps the face nearly upright and behind the others;
                        // a gully is a steep chute straight down from the wall's foot; the sea has cut a notch under everything at its own line
                        double roll = 0.9 * Math.Sqrt(v), belly = Math.Sin(Math.PI * Math.Pow(v, peak)) * (3 + 0.14 * fall) * big, foot = 0.3 * fall * v * v;
                        double hang = gully ? 0.42 * fall * v * (0.7 + 0.3 * Math.Sin(Math.PI * t)) : slope ? 0.8 * fall * v * (0.8 + 0.2 * round) : (belly + foot) * (0.12 + 0.88 * round);
                        double outBy = shelf + (gully ? 0 : -2.2 * (1 - round) * Math.Sin(Math.PI * Math.Min(1, v * 1.4) / 2)) + roll + hang
                            + 3 * v * PlaceRelief.Noise(wx / 26 + y / 31, wz / 26 - y / 23, seed + 31)
                            + 1.1 * v * PlaceRelief.Noise(wx / 9 + y / 7, wz / 9 - y / 11, seed + 43) * round;
                        if (surf && !gully && y < sea + 3.5) outBy -= 3.2 * Math.Sin(Math.PI * Math.Min(1, (sea + 3.5 - y) / 5)) * round;
                        double slip = (gully ? 0 : lean * v * round) + 1.6 * v * PlaceRelief.Noise(u / 14, y / 9, seed + 57);
                        outBy = shelf + (outBy - shelf) * ends; slip *= ends;
                        grid[r, c] = l.A(wx + dx * slip + ox * outBy, y, wz + dz * slip + oz * outBy);
                        if (r == down) footOut[c] = outBy;
                    }
                }
                P3 outward = l.Way(ox, 0.25, oz);
                for (int r = 0; r < down; r++)
                    for (int c = 0; c < across; c++)
                    {
                        P3 a = grid[r, c], b = grid[r, c + 1], cc = grid[r + 1, c + 1], d = grid[r + 1, c];
                        P3 n = P3.Cross(cc - a, d - b).Unit;
                        if (P3.Dot(n, outward) < 0) n = -n;
                        // turf: the shelf and the lip, the green gully to its foot, and wherever the rock lies back enough to hold it
                        double hollow = PlaceRelief.Noise((a.X + cc.X) / 16, (a.Y + cc.Y) / 12 + (a.Z + cc.Z) / 16, seed + 77);
                        bool wet = surf && Math.Min(cc.Y, d.Y) < sea + 2.2;
                        bool green = !wet && (r <= 1 || (kind[c] == 2 && kind[c + 1] == 2) || n.Y > 0.62 - 0.16 * hollow);
                        double cleft = 0.5 * (deep[c] + deep[c + 1]), tone = (0.38 + 0.62 * cleft * cleft) * (0.9 + 0.1 * hollow) * (wet ? 0.55 : 1);
                        m.Quad(green ? st.Turf : st.Rock, a, b, cc, d, n, tone, tone * (green ? 1 : 0.88), c * 2.2, r * 2.6);
                    }
                // what has come off the face: boulders and rubble at its foot (in the surf, where the sea is), thickest under the gullies
                double total = y1 - y0;
                int stones = (int)(length / 5);
                for (int k = 0; k < stones; k++)
                {
                    int h = seed + k * 37 + i * 5, c = Math.Min(across, (int)(across * TownMesh.Hash(h, 1, 9)));
                    double u = length * c / across, big = TownMesh.Hash(h, 2, 9), r = 0.6 + 3.2 * big * big * (kind[c] != 0 ? 1.3 : 1);
                    double outBy = footOut[c] + r * 0.4 + (4 + 0.12 * total) * TownMesh.Hash(h, 3, 9) * (kind[c] != 0 ? 1.6 : 1);
                    m.Lump(st.Rock, l.A(ax + dx * u + ox * outBy, y0 + r * 0.15, az + dz * u + oz * outBy), new P3(r * (1 + 0.5 * TownMesh.Hash(h, 4, 9)), r * (0.55 + 0.3 * TownMesh.Hash(h, 5, 9)), r),
                        360 * TownMesh.Hash(h, 6, 9), 0.14, 1, h, 0.5, 9, 4, null, 0, 0.55, true);
                }
                // one great piece slipped and leaning off the face (on a long, high face): a slab as high as two thirds of the cliff, its head
                // gone out from the wall and a dark gap behind it, turf still on its head
                if (length > 60 && total > 18)
                {
                    int c = (int)(across * (0.25 + 0.5 * TownMesh.Hash(seed, i, 21)));
                    for (int tries = 0; tries < across && kind[c] != 0; tries++) c = (c + 7) % across;
                    double u = length * c / across, high = total * 0.66, wide = 7 + 5 * TownMesh.Hash(seed, i, 22), thick = 3.2, stand = footOut[c] * 0.55 + 4, tilt = 0.2 * high;
                    Func<double, double, double, P3> at = (along, up, outBy) => l.A(ax + dx * (u + along) + ox * (stand + outBy + tilt * up / high), y0 + up, az + dz * (u + along) + oz * (stand + outBy + tilt * up / high));
                    int rows = 6;
                    for (int r = 0; r < rows; r++)
                    {
                        double u0 = high * r / rows, u1 = high * (r + 1) / rows, w0 = wide * (1 - 0.35 * r / rows) / 2, w1 = wide * (1 - 0.35 * (r + 1) / rows) / 2, t0 = thick * (1 - 0.3 * r / rows), t1 = thick * (1 - 0.3 * (r + 1) / rows);
                        double j0 = 0.6 * PlaceRelief.Noise(r * 0.9, 1.3, seed + 91), j1 = 0.6 * PlaceRelief.Noise((r + 1) * 0.9, 1.3, seed + 91), tone = 0.7 + 0.3 * TownMesh.Hash(r, 3, seed + 23);
                        m.Quad(st.Rock, at(-w0 + j0, u0, t0), at(w0 + j0, u0, t0), at(w1 + j1, u1, t1), at(-w1 + j1, u1, t1), l.Way(ox, 0.2, oz), tone, tone, 0, u0);
                        m.Quad(st.Rock, at(-w0 + j0, u0, 0), at(w0 + j0, u0, 0), at(w1 + j1, u1, 0), at(-w1 + j1, u1, 0), l.Way(-ox, -0.2, -oz), 0.4, 0.4, 0, u0);
                        m.Quad(st.Rock, at(-w0 + j0, u0, 0), at(-w0 + j0, u0, t0), at(-w1 + j1, u1, t1), at(-w1 + j1, u1, 0), l.Way(-dx, 0, -dz), tone * 0.8, tone * 0.8, 0, u0);
                        m.Quad(st.Rock, at(w0 + j0, u0, 0), at(w0 + j0, u0, t0), at(w1 + j1, u1, t1), at(w1 + j1, u1, 0), l.Way(dx, 0, dz), tone * 0.8, tone * 0.8, 0, u0);
                        if (r == rows - 1) m.Quad(st.Turf, at(-w1 + j1, u1, 0), at(w1 + j1, u1, 0), at(w1 + j1, u1, t1), at(-w1 + j1, u1, t1), P3.Up, 1, 1);
                    }
                }
            }
        }

        // ---- a starved garrison's things

        /// <summary>A gun on its platform that nobody stands at: the barrel on a block carriage, a tarred cloth lashed over it against the rain.</summary>
        private static void Gun(Lay l, ScotsStyle st, double x, double z, double y, double facing)
        {
            double cx = Math.Cos(facing), cz = Math.Sin(facing);
            TownMesh m = l.M;
            P3 breech = l.A(x - cx * 0.9, y + 0.62, z - cz * 0.9), muzzle = l.A(x + cx * 1.4, y + 0.7, z + cz * 1.4);
            m.Pole(st.Iron, breech, muzzle, 0.15, 0.1, 8, true);
            // the carriage: two cheeks and two small trucks
            foreach (int s in new[] { -1, 1 })
            {
                P3 a = l.A(x - cx * 1.0 - cz * s * 0.24, y + 0.12, z - cz * 1.0 + cx * s * 0.24), b = l.A(x + cx * 0.5 - cz * s * 0.24, y + 0.12, z + cz * 0.5 + cx * s * 0.24);
                m.Pole(st.Timber, a, b, 0.14, 0.14, 4, true);
                m.Pole(st.Timber, a + P3.Up * 0.3, b + P3.Up * 0.3, 0.12, 0.12, 4, true);
            }
            // the cloth: a dark ridge over breech and trunnions
            m.Lump(st.Dark, l.A(x - cx * 0.2, y + 0.7, z - cz * 0.2), new P3(0.5 + 0.6 * Math.Abs(cx), 0.26, 0.5 + 0.6 * Math.Abs(cz)), 0, 0.12, 2, (int)Math.Floor(x * 7 + z), 0.2, 8, 3);
        }

        /// <summary>A kale yard dug over in March: ridges of turned earth running east-west, a few winter kale stalks left standing in them.</summary>
        private static void KaleYard(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y)
        {
            TownMesh m = l.M;
            int rows = Math.Max(1, (int)((z1 - z0) / 1.1)), seed = (int)Math.Floor(x0 * 3 + z0);
            for (int r = 0; r < rows; r++)
            {
                double z = z0 + 1.1 * r + 0.55, tone = 0.8 + 0.2 * TownMesh.Hash(r, 1, seed);
                m.Quad(st.Earth, l.A(x0, y, z - 0.3), l.A(x1, y, z - 0.3), l.A(x1, y + 0.16, z), l.A(x0, y + 0.16, z), l.Way(0, 1, -0.5), tone, tone, x0, 0);
                m.Quad(st.Earth, l.A(x0, y + 0.16, z), l.A(x1, y + 0.16, z), l.A(x1, y, z + 0.3), l.A(x0, y, z + 0.3), l.Way(0, 1, 0.5), tone * 0.85, tone * 0.85, x0, 0.4);
                for (int k = 0; k < (int)((x1 - x0) / 2.2); k++)
                {
                    if (TownMesh.Hash(r, k, seed + 3) > 0.35) continue;
                    double x = x0 + 1 + 2.2 * k + TownMesh.Hash(r, k, seed + 4);
                    m.Pole(st.Kale, l.A(x, y + 0.14, z), l.A(x, y + 0.5, z), 0.02, 0.015, 4);
                    m.Lump(st.Kale, l.A(x, y + 0.55, z), new P3(0.16, 0.1, 0.16), 0, 0.3, 2, seed + r * 31 + k, 0.2, 6, 3);
                }
            }
        }

        /// <summary>A midden's bones: the long bones, ribs and a skull or two of the beasts a garrison has eaten, pale in the mud.</summary>
        private static void Bones(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x0 * 5 + z0 * 3), n = (int)((x1 - x0) * (z1 - z0) * 2.2);
            for (int i = 0; i < n; i++)
            {
                double x = x0 + (x1 - x0) * TownMesh.Hash(i, 1, seed), z = z0 + (z1 - z0) * TownMesh.Hash(i, 2, seed), turn = 2 * Math.PI * TownMesh.Hash(i, 3, seed);
                double len = 0.12 + 0.3 * TownMesh.Hash(i, 4, seed);
                P3 a = l.A(x, y + 0.03, z), b = l.A(x + Math.Cos(turn) * len, y + 0.03 + 0.06 * TownMesh.Hash(i, 5, seed), z + Math.Sin(turn) * len);
                if (i % 11 == 0) m.Lump(st.Bone, l.A(x, y + 0.1, z), new P3(0.13, 0.1, 0.2), turn * 180 / Math.PI, 0.15, 2, seed + i, 0.2, 7, 4);
                else if (i % 4 == 0)
                {
                    // a rib: a bone bowed up from the mud
                    P3 mid = P3.Lerp(a, b, 0.5) + P3.Up * 0.12;
                    m.Pole(st.Bone, a, mid, 0.012, 0.012, 4); m.Pole(st.Bone, mid, b, 0.012, 0.008, 4);
                }
                else m.Pole(st.Bone, a, b, 0.022, 0.016, 5, true);
            }
        }

        /// <summary>A burnt roof where it fell: charred rafters leaning from the wall heads to the floor and lying across it, broken slates among them.</summary>
        private static void Burnt(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, double high)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x0 * 3 + z0 * 7), rafters = Math.Max(3, (int)((x1 - x0) / 1.1));
            for (int i = 0; i < rafters; i++)
            {
                double x = x0 + (x1 - x0) * (i + 0.5) / rafters + 0.3 * (TownMesh.Hash(i, 1, seed) - 0.5);
                bool leaning = TownMesh.Hash(i, 2, seed) < 0.45, south = TownMesh.Hash(i, 3, seed) < 0.5;
                P3 a, b;
                if (leaning)
                {
                    a = l.A(x, y + high * (0.7 + 0.3 * TownMesh.Hash(i, 4, seed)), south ? z0 : z1);
                    b = l.A(x + 0.5 * (TownMesh.Hash(i, 5, seed) - 0.5), y + 0.05, (z0 + z1) / 2 + (south ? 1 : -1) * 0.8 * TownMesh.Hash(i, 6, seed));
                }
                else
                {
                    a = l.A(x - 0.4, y + 0.08, z0 + 0.3 + (z1 - z0 - 0.6) * TownMesh.Hash(i, 4, seed));
                    b = l.A(x + 0.6, y + 0.1 + 0.25 * TownMesh.Hash(i, 5, seed), z0 + 0.3 + (z1 - z0 - 0.6) * TownMesh.Hash(i, 6, seed));
                }
                m.Pole(st.Charred, a, b, 0.07, 0.05, 5, true, 0.6 + 0.4 * TownMesh.Hash(i, 7, seed));
            }
            for (int i = 0; i < (int)((x1 - x0) * (z1 - z0) * 0.7); i++)
            {
                TownFrame f = l.Frame(x0 + (x1 - x0) * TownMesh.Hash(i, 8, seed), y, z0 + (z1 - z0) * TownMesh.Hash(i, 9, seed), 360 * TownMesh.Hash(i, 10, seed));
                m.Box(st.Slate, f, -0.14, 0.14, 0, 0.02 + 0.05 * TownMesh.Hash(i, 11, seed), -0.1, 0.1, 0.7, false, true);
            }
        }

        /// <summary>A cart without a wheel: its bed down on one corner, the wheel it has left standing, its shafts in the turf.</summary>
        // ---- open ground and a besieger's works (the Black Hill: moor grass, gorse, the leaguer's trace)

        // The nearest a plan point comes to a line of corners (east and north by turns); far off with no line.
        private static double Off(double[] line, double x, double z)
        {
            double best = double.MaxValue;
            if (line == null) return best;
            for (int i = 0; i + 3 < line.Length; i += 2)
            {
                double ax = line[i], az = line[i + 1], dx = line[i + 2] - ax, dz = line[i + 3] - az, len = dx * dx + dz * dz;
                double t = len < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / len));
                double ox = x - ax - dx * t, oz = z - az - dz * t;
                best = Math.Min(best, Math.Sqrt(ox * ox + oz * oz));
            }
            return best;
        }

        /// <summary>
        /// Rough grazing over a stretch of flat ground: tussocks a hand to a foot high, one in a dozen a broad low swell, so that no edge of the
        /// ground and no skyline on it is ruled. Nothing rises where a man's feet would vanish in it (the walked ground stays the flat one under
        /// it), and nothing within <paramref name="clear"/> of the line <paramref name="keep"/> (a trodden way).
        /// </summary>
        private static void Tussocks(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, double[] keep, double clear)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x0 * 3 + z0 * 11), n = Math.Min(1400, (int)((x1 - x0) * (z1 - z0) / 7));
            for (int i = 0; i < n; i++)
            {
                double x = x0 + (x1 - x0) * TownMesh.Hash(i, 1, seed), z = z0 + (z1 - z0) * TownMesh.Hash(i, 2, seed), h = TownMesh.Hash(i, 3, seed);
                bool swell = i % 12 == 0;
                // (editor, by day: at a foot high they stood on the moor like loaves; a tussock is a hand high and its edge is lost in the grass)
                double r = swell ? 2.4 + 3 * h : 0.3 + 0.45 * h, high = swell ? 0.08 + 0.1 * h : 0.05 + 0.09 * TownMesh.Hash(i, 4, seed);
                if (Off(keep, x, z) < clear + r) continue;
                if (x - r < x0 || x + r > x1 || z - r < z0 || z + r > z1) continue;
                // (sunk to half its depth: only the cap stands out of the ground, so there is no dark upright rim round it, which read as paving)
                m.Lump(st.Turf, l.A(x, y - high, z), new P3(r * 1.15, high * 2, r * 1.15 * (0.75 + 0.5 * TownMesh.Hash(i, 5, seed))), 0, swell ? 0.12 : 0.2, 0, seed + i, 0, swell ? 12 : 8, swell ? 5 : 4, null, 0, 0.55, true);
            }
        }

        /// <summary>
        /// How far a moor's ground heaves over its flat floor at a point (m, 0 to a hand's breadth): broad humps, none within
        /// <paramref name="clear"/> of the trodden way <paramref name="keep"/> nor at the stretch's edge, where it meets the flat ground again.
        /// </summary>
        public static double MoorHeave(double x0, double x1, double z0, double z1, double[] keep, double clear, double x, double z)
        {
            double edge = Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z)), way = Off(keep, x, z) - clear;
            double t = Math.Max(0, Math.Min(1, Math.Min(edge / 3, way / 2.5)));
            double n = 0.5 + 0.35 * PlaceRelief.Noise(x * 0.11, z * 0.11, 31) + 0.15 * PlaceRelief.Noise(x * 0.37, z * 0.37, 57);
            return 0.12 * t * Math.Max(0, Math.Min(1, n));
        }

        /// <summary>
        /// A moor's ground over a stretch of flat floor: a skin of turf heaving in broad humps (<see cref="MoorHeave"/>), mottled dark and
        /// pale in broad patches. Its grass, bracken and heather are the game's own plants, stood on it by the viewer (<see cref="MoorPlants"/>).
        /// (The first moor was cushions of turf laid on a lawn: "the wrong tool".)
        /// </summary>
        private static void Moor(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, double[] keep, double clear)
        {
            TownMesh m = l.M;
            int nx = Math.Max(1, (int)Math.Ceiling((x1 - x0) / 2)), nz = Math.Max(1, (int)Math.Ceiling((z1 - z0) / 2));
            double High(double x, double z) => y + 0.012 + MoorHeave(x0, x1, z0, z1, keep, clear, x, z);
            // (the mottling fades out toward the way over six metres: where the skin stops beside the way the floor shows, and a darker skin met it in a
            // straight edge along the cells' border, seen from the fire as a line through the turf)
            double Tone(double x, double z) => 1 - 0.16 * (1 - PlaceRelief.Noise(x * 0.045, z * 0.045, 77)) * Math.Max(0, Math.Min(1, (Off(keep, x, z) - clear) / 6));
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double ax = x0 + (x1 - x0) * i / nx, bx = x0 + (x1 - x0) * (i + 1) / nx, az = z0 + (z1 - z0) * j / nz, bz = z0 + (z1 - z0) * (j + 1) / nz;
                    // (nothing over the way: the way is the floor's own)
                    if (Off(keep, (ax + bx) / 2, (az + bz) / 2) < clear) continue;
                    m.Quad(st.Turf, l.A(ax, High(ax, az), az), l.A(bx, High(bx, az), az), l.A(bx, High(bx, bz), bz), l.A(ax, High(ax, bz), bz), P3.Up,
                        Tone((ax + bx) / 2, az), Tone((ax + bx) / 2, bz), ax * 0.5, az * 0.5);
                }
        }

        /// <summary>
        /// The plants of a "moor" piece, into <paramref name="into"/>: thin over the open ground, dense in a strip either side of the trodden way
        /// and along the stretch's edges (its brinks and dykes), none on the way. Heather and dead bracken lie in broad patches of their own,
        /// moor grass everywhere else. Each stands on the heaved ground. The same for a piece on every machine.
        /// </summary>
        public static void MoorPlants(ScotsPiece p, List<ScotsPlant> into)
        {
            if (p.At == null || p.Size == null) return;
            double x0 = p.At[0] - p.Size[0] / 2, x1 = p.At[0] + p.Size[0] / 2, z0 = p.At[1] - p.Size[1] / 2, z1 = p.At[1] + p.Size[1] / 2, y = p.Y != null && p.Y.Length > 0 ? p.Y[0] : 0;
            const double cell = 0.8;
            int nx = (int)((x1 - x0) / cell), nz = (int)((z1 - z0) / cell), seed = (int)Math.Floor(x0 * 3 + z0 * 11);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = x0 + (i + TownMesh.Hash(i, j, seed)) * cell, z = z0 + (j + TownMesh.Hash(i, j, seed + 1)) * cell;
                    double way = Off(p.Points, x, z) - p.Width, edge = Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z));
                    if (way < 0.15) continue;
                    double boost = Math.Max(way < 4 ? 2.0 * (1 - way / 4) : 0, edge < 6 ? 1.4 * (1 - edge / 6) : 0);
                    if (TownMesh.Hash(i, j, seed + 2) > (0.28 + boost) * cell * cell) continue;
                    int kind = PlaceRelief.Noise(x * 0.06, z * 0.06, 91) > 0.25 && TownMesh.Hash(i, j, seed + 3) < 0.7 ? 2
                        : PlaceRelief.Noise(x * 0.09, z * 0.09, 123) > 0.3 && TownMesh.Hash(i, j, seed + 3) < 0.6 ? 1 : 0;
                    double h = TownMesh.Hash(i, j, seed + 4);
                    into.Add(new ScotsPlant
                    {
                        Kind = kind, X = x, Z = z, Y = y + MoorHeave(x0, x1, z0, z1, p.Points, p.Width, x, z) - 0.02,
                        Tall = kind == 2 ? 0.22 + 0.2 * h : kind == 1 ? 0.3 + 0.25 * h : 0.28 + 0.34 * h, Turn = 360 * TownMesh.Hash(i, j, seed + 5), Dense = boost > 0.5,
                    });
                }
        }

        /// <summary>
        /// Gorse: a thicket over the stretch, each bush a few ragged humps of different heights leaning on one another with spikes standing out
        /// of them, waist to head high, so no two outlines are alike (one bush for a stretch under a pace). (The first were single round lumps:
        /// "a hedge of drums".)
        /// </summary>
        private static void Gorse(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, double high)
        {
            TownMesh m = l.M;
            if (high <= 0) high = 1.4;
            int seed = (int)Math.Floor(x0 * 7 + z0 * 5), n = Math.Max(1, (int)((x1 - x0) * (z1 - z0) / 5.5));
            // (seen from the moor at night, in the player: "rows of dark boxes on the horizon, right beside the castle". Bushes of one size, each a
            // seven-sided dome, stood evenly along the brink. A thicket is one broken mass: broad low mounds along the stretch, of unlike length and
            // height, that the bushes grow out of and between which it sinks to the knee or stops; the bushes rounder, and of more unlike heights)
            bool along = x1 - x0 >= z1 - z0;
            double longSide = along ? x1 - x0 : z1 - z0, across = along ? z1 - z0 : x1 - x0;
            if (longSide > 5)
                for (double d = 0; d < longSide;)
                {
                    int q = (int)(d * 3);
                    double len = 2.5 + 5.5 * TownMesh.Hash(q, 11, seed) * TownMesh.Hash(q, 12, seed), gap = TownMesh.Hash(q, 13, seed) < 0.3 ? 1.5 + 3 * TownMesh.Hash(q, 14, seed) : 0;
                    double mid = d + len / 2, off = (TownMesh.Hash(q, 15, seed) - 0.5) * across * 0.4, tall = high * (0.35 + 0.45 * TownMesh.Hash(q, 16, seed));
                    double cx = along ? x0 + mid : (x0 + x1) / 2 + off, cz = along ? (z0 + z1) / 2 + off : z0 + mid;
                    if (mid < longSide)
                        m.Lump(st.Gorse, l.A(cx, y - 0.1, cz), new P3(along ? len * 0.62 : across * 0.42, tall, along ? across * 0.42 : len * 0.62), 0, 0.45, 0, seed + q, 0, 12, 4);
                    d += len * 0.85 + gap;
                }
            for (int i = 0; i < n; i++)
            {
                double bx = n == 1 ? (x0 + x1) / 2 : x0 + (x1 - x0) * TownMesh.Hash(i, 1, seed), bz = n == 1 ? (z0 + z1) / 2 : z0 + (z1 - z0) * TownMesh.Hash(i, 2, seed);
                double size = 0.45 + 1.1 * TownMesh.Hash(i, 3, seed) * TownMesh.Hash(i, 9, seed), tall = high * (0.3 + 0.7 * TownMesh.Hash(i, 4, seed) * TownMesh.Hash(i, 4, seed));
                int humps = 3 + (int)(3 * TownMesh.Hash(i, 5, seed));
                for (int k = 0; k < humps; k++)
                {
                    double a = 2 * Math.PI * TownMesh.Hash(i, k, seed + 1), d = k == 0 ? 0 : size * (0.45 + 0.5 * TownMesh.Hash(i, k, seed + 2));
                    double x = bx + Math.Cos(a) * d, z = bz + Math.Sin(a) * d, r = size * (k == 0 ? 0.9 : 0.4 + 0.35 * TownMesh.Hash(i, k, seed + 3)), h = tall * (k == 0 ? 1 : 0.4 + 0.5 * TownMesh.Hash(i, k, seed + 4));
                    // (seen in the slot 12-25: the bushes stood taller than broad and read as a row of boxes over the mounds; a gorse bush is a dome, no taller than it is broad)
                    h = Math.Min(h, 1.1 * r);
                    m.Lump(st.Gorse, l.A(x, y - 0.05, z), new P3(r, h, r * (0.7 + 0.6 * TownMesh.Hash(i, k, seed + 5))), 0, 0.5, 0, seed + i * 7 + k, 0, 9, 4);
                    // spikes: shoots standing out of the hump's back, each its own way
                    for (int q = 0; q < 3; q++)
                    {
                        double sa = 2 * Math.PI * TownMesh.Hash(i * 5 + k, q, seed + 6), lean = 0.25 + 0.5 * TownMesh.Hash(i * 5 + k, q, seed + 7), len = 0.3 + 0.35 * TownMesh.Hash(i * 5 + k, q, seed + 8);
                        P3 foot = l.A(x + Math.Cos(sa) * r * 0.5, y + h * 0.7, z + Math.Sin(sa) * r * 0.5);
                        m.Pole(st.Gorse, foot, l.A(x + Math.Cos(sa) * (r * 0.5 + len * lean), y + h * 0.75 + len, z + Math.Sin(sa) * (r * 0.5 + len * lean)), 0.06, 0.01, 3, false, 0.85);
                    }
                }
            }
        }

        /// <summary>Standing water on a trodden way: a puddle every dozen paces or so, where the ground under it is level.</summary>
        private static void Puddles(Lay l, ScotsStyle st, double[] points, double width, Func<double, double, double> floor)
        {
            if (points == null || points.Length < 4 || floor == null) return;
            TownMesh m = l.M;
            int seed = (int)Math.Floor(points[0] * 3 + points[1] * 11), k = 0;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                double ax = points[i], az = points[i + 1], dx = points[i + 2] - ax, dz = points[i + 3] - az, len = Math.Sqrt(dx * dx + dz * dz);
                for (double d = 3 + 6 * TownMesh.Hash(i, 1, seed); d < len - 1; d += 7 + 9 * TownMesh.Hash(k, 2, seed), k++)
                {
                    double off = (TownMesh.Hash(k, 3, seed) - 0.5) * width * 0.5, x = ax + dx / len * d + dz / len * off, z = az + dz / len * d - dx / len * off;
                    double at = floor(x, z), r = 0.3 + 0.45 * TownMesh.Hash(k, 4, seed);
                    if (Math.Abs(floor(x + 0.8, z) - at) > 0.03 || Math.Abs(floor(x, z + 0.8) - at) > 0.03 || Math.Abs(floor(x - 0.8, z) - at) > 0.03) continue;
                    m.Lump(st.Puddle, l.A(x, at + 0.035, z), new P3(r, 0.012, r * (0.5 + 0.4 * TownMesh.Hash(k, 5, seed))), 0, 0.25, 0, seed + k, 0, 9, 1, null, 0, 0.55, true);
                }
            }
        }

        /// <summary>
        /// A watch fire on open ground at a plan point: a ring of stones, four or five round logs of uneven length laid across one another, their
        /// inner ends burnt black, and when <paramref name="lit"/> the embers glowing between them (the flame is the caller's: a light, a flame's
        /// own drawing). The story's host calls it for a rest's fire.
        /// </summary>
        public static void CampFire(TownMesh m, Func<double, double> north, ScotsStyle st, double x, double y, double z, bool lit) =>
            Fire(new Lay { M = m, North = north }, st, x, y, z, lit);

        /// <summary>
        /// A watch's brazier at a plan point: an iron basket of upright bars and two hoops on three legs, coals in it (glowing when
        /// <paramref name="lit"/>; the flame and the light are the caller's). The story's host calls it for a fire that stands on paving.
        /// </summary>
        public static void Brazier(TownMesh m, Func<double, double> north, ScotsStyle st, double x, double y, double z, bool lit)
        {
            var l = new Lay { M = m, North = north };
            const int bars = 10;
            double foot = 0.55, head = 0.95, r0 = 0.2, r1 = 0.3;
            for (int i = 0; i < 3; i++)
            {
                double a = 2 * Math.PI * i / 3 + 0.5;
                m.Pole(st.Iron, l.A(x + Math.Cos(a) * 0.34, y, z + Math.Sin(a) * 0.34), l.A(x + Math.Cos(a) * r0, y + foot, z + Math.Sin(a) * r0), 0.016, 0.014, 4);
            }
            for (int i = 0; i < bars; i++)
            {
                double a0 = 2 * Math.PI * i / bars, a1 = 2 * Math.PI * (i + 1) / bars;
                m.Pole(st.Iron, l.A(x + Math.Cos(a0) * r0, y + foot, z + Math.Sin(a0) * r0), l.A(x + Math.Cos(a0) * r1, y + head, z + Math.Sin(a0) * r1), 0.009, 0.009, 4);
                foreach (double t in new[] { 0.0, 1.0 })
                {
                    double r = r0 + (r1 - r0) * t, h = y + foot + (head - foot) * t;
                    m.Pole(st.Iron, l.A(x + Math.Cos(a0) * r, h, z + Math.Sin(a0) * r), l.A(x + Math.Cos(a1) * r, h, z + Math.Sin(a1) * r), 0.011, 0.011, 4);
                }
            }
            m.Pole(st.Iron, l.A(x, y + foot - 0.015, z), l.A(x, y + foot, z), r0, r0, bars, true);
            Coals(m, st, l.A(x, y + foot, z), r0 + 0.03, 0.16, lit, (int)Math.Floor(x * 7 + z * 13));
        }

        /// <summary>
        /// A cresset on a wall's face: an iron arm out of the stone with a stay under it, and at its end a small basket of bars and two hoops,
        /// coals in it (glowing when <paramref name="lit"/>; the flame and the light are the caller's). (<paramref name="x"/>,
        /// <paramref name="z"/>): where the arm leaves the wall, in the plan; <paramref name="y"/>: the basket's foot (about 1.9 m over the
        /// floor, over a man's head); <paramref name="facing"/>: the way the wall's face looks, the angle of its outward normal in the plan.
        /// </summary>
        public static void Cresset(TownMesh m, Func<double, double> north, ScotsStyle st, double x, double y, double z, double facing, bool lit)
        {
            var l = new Lay { M = m, North = north };
            var f = new Face(l, x, y, z, facing);
            const int bars = 8;
            const double reach = 0.42, high = 0.26, r0 = 0.085, r1 = 0.15;
            m.Pole(st.Iron, f.P(0, 0, 0), f.P(0, 0, reach), 0.016, 0.014, 4);
            m.Pole(st.Iron, f.P(0, -0.3, 0), f.P(0, -0.01, reach - 0.1), 0.011, 0.011, 4);
            f.Block(st.Iron, -0.035, 0.035, -0.34, 0.05, 0, 0.012, 0.9);
            for (int i = 0; i < bars; i++)
            {
                double a0 = 2 * Math.PI * i / bars, a1 = 2 * Math.PI * (i + 1) / bars;
                m.Pole(st.Iron, f.P(Math.Cos(a0) * r0, 0, reach + Math.Sin(a0) * r0), f.P(Math.Cos(a0) * r1, high, reach + Math.Sin(a0) * r1), 0.007, 0.007, 4);
                foreach (double t in new[] { 0.0, 1.0 })
                {
                    double r = r0 + (r1 - r0) * t, h = high * t;
                    m.Pole(st.Iron, f.P(Math.Cos(a0) * r, h, reach + Math.Sin(a0) * r), f.P(Math.Cos(a1) * r, h, reach + Math.Sin(a1) * r), 0.009, 0.009, 4);
                }
            }
            m.Pole(st.Iron, f.P(0, -0.012, reach), f.P(0, 0, reach), r0, r0, bars, true);
            Coals(m, st, f.P(0, 0, reach), r0 + 0.03, 0.15, lit, (int)Math.Floor(x * 7 + z * 13));
        }

        // A basket's fire: a heap of small black coals, and (lit) red ones glowing down between them with a few low tongues of flame. (Seen in
        // the editor as one ember lump: "the cresset's bowl shows a hard bright half disc".) `foot`: the middle of the heap's bed.
        private static void Coals(TownMesh m, ScotsStyle st, P3 foot, double r, double high, bool lit, int seed)
        {
            m.Lump(st.Charred, foot + P3.Up * (high * 0.3), new P3(r, high * 0.45, r), 0, 0.25, 0, seed, 0, 8, 3, null, 0, 0.55, true);
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                double a = 2.4 * i + TownMesh.Hash(i, 1, seed), d = r * 0.85 * Math.Sqrt((i + 0.5) / n), size = r * (0.2 + 0.14 * TownMesh.Hash(i, 2, seed));
                double up = high * (0.45 + 0.5 * (1 - d / r) + 0.12 * TownMesh.Hash(i, 3, seed));
                bool red = lit && i % 3 == 1;
                m.Lump(red ? st.Ember : st.Charred, foot + new P3(Math.Cos(a) * d, up - (red ? size * 0.45 : 0), Math.Sin(a) * d), new P3(size, size * 0.8, size), a, 0.35, 0, seed + i, 0, 5, 3, null, 0, 0.55, false);
            }
            if (!lit) return;
            for (int i = 0; i < 4; i++)
            {
                double a = 1.7 * i + 0.6, d = r * 0.4 * TownMesh.Hash(i, 4, seed), tall = high * (0.5 + 0.5 * TownMesh.Hash(i, 5, seed));
                P3 at = foot + new P3(Math.Cos(a) * d, high * 0.8, Math.Sin(a) * d);
                m.Pole(st.Ember, at, at + new P3(Math.Cos(a) * 0.01, tall, Math.Sin(a) * 0.01), r * 0.13, 0.002, 5);
            }
        }

        /// <summary>The height of a windlass's axle over its floor: where the host stands <see cref="WindlassDrum"/>.</summary>
        public const double WindlassAxle = 0.86;

        /// <summary>
        /// A gate's windlass by a wall: two oak cheeks on sole plates with their braces, between them (with <paramref name="drum"/>) the drum
        /// and what turns with it (<see cref="WindlassDrum"/>, here at <paramref name="angle"/>), a pawl on the one cheek over the drum's
        /// toothed wheel, and the chain from the drum's back up to a sheave under the vault, <paramref name="high"/> over the floor, and on into
        /// a slot in the stone. (<paramref name="x"/>, <paramref name="z"/>): the wall's face behind it at the floor, in the plan;
        /// <paramref name="facing"/>: the angle of that face's outward normal; the axle lies along the wall, 0.62 m out from it. A host that
        /// turns the drum draws this without it and the drum as an object of its own.
        /// </summary>
        public static void Windlass(TownMesh m, Func<double, double> north, ScotsStyle st, double x, double y, double z, double facing, double high, bool drum, double angle = 0)
        {
            var l = new Lay { M = m, North = north };
            var f = new Face(l, x, y, z, facing);
            const double mid = 0.62, half = 0.62, axle = WindlassAxle;
            void Whole(string surface, double u0, double u1, double v0, double v1, double w0, double w1, double shade)
            {
                f.Block(surface, u0, u1, v0, v1, w0, w1, shade);
                m.Quad(surface, f.P(u0, v0, w0), f.P(u1, v0, w0), f.P(u1, v1, w0), f.P(u0, v1, w0), -f.Out, shade * 0.85, shade * 0.85, u0, v0);
            }
            foreach (int s in new[] { -1, 1 })
            {
                double u = s * half;
                Whole(st.Timber, u - 0.09, u + 0.09, 0, 0.09, mid - 0.5, mid + 0.5, 0.75);
                Whole(st.Timber, u - 0.075, u + 0.075, 0.09, 1.18, mid - 0.11, mid + 0.11, 0.9);
                foreach (int k in new[] { -1, 1 })
                    m.Pole(st.Timber, f.P(u, 0.09, mid + k * 0.44), f.P(u, 0.7, mid + k * 0.1), 0.045, 0.045, 4, false, 0.8);
                // the axle's iron strap on the cheek's outer face
                m.Pole(st.Iron, f.P(u + s * 0.076, axle, mid), f.P(u + s * 0.1, axle, mid), 0.07, 0.06, 8, true);
            }
            // the pawl: an iron bar pivoted on the one cheek's inner face, its nose down on the wheel's teeth
            m.Pole(st.Iron, f.P(half - 0.1, axle + 0.4, mid + 0.2), f.P(half - 0.1, axle + 0.265, mid + 0.03), 0.018, 0.013, 4);
            m.Pole(st.Iron, f.P(half - 0.075, axle + 0.4, mid + 0.2), f.P(half - 0.13, axle + 0.4, mid + 0.2), 0.024, 0.024, 6, true);
            // the chain: off the drum's back, straight up to the sheave, over it and into the slot
            double top = Math.Max(axle + 0.8, high - 0.22), back = mid - 0.21;
            Chain(m, st, f.P(0, axle, back), f.P(0, top, back), 3);
            m.Pole(st.Iron, f.P(-0.03, top + 0.02, back - 0.1), f.P(0.03, top + 0.02, back - 0.1), 0.1, 0.1, 12, true);
            foreach (int s in new[] { -1, 1 }) m.Pole(st.Iron, f.P(s * 0.045, top + 0.02, back - 0.1), f.P(s * 0.045, high, back - 0.1), 0.012, 0.012, 4);
            Chain(m, st, f.P(0, top + 0.1, back - 0.16), f.P(0, high, back - 0.3), 5);
            m.Quad(st.Dark, f.P(-0.09, high - 0.004, back - 0.42), f.P(0.09, high - 0.004, back - 0.42), f.P(0.09, high - 0.004, back - 0.2), f.P(-0.09, high - 0.004, back - 0.2), -P3.Up);
            if (drum) Drum(m, st, (a, v, w) => f.P(a, axle + v, mid + w), angle, (int)Math.Floor(x * 7 + z * 13));
        }

        /// <summary>
        /// What turns in a windlass, about the origin with its axle along x: the drum, the chain's turns wound on its middle, four hand bars
        /// through each end, and the toothed wheel the pawl falls on. For a host that turns it: an object of its own at the frame's axle
        /// (<see cref="WindlassAxle"/> over the floor, 0.62 m out from the wall), its x along the wall, spun about x.
        /// </summary>
        public static void WindlassDrum(TownMesh m, ScotsStyle st) => Drum(m, st, (a, v, w) => new P3(a, v, w), 0, 7);

        private static void Drum(TownMesh m, ScotsStyle st, Func<double, double, double, P3> at, double angle, int seed)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            P3 R(double a, double v, double w) => at(a, v * c - w * s, v * s + w * c);
            const double r = 0.19, half = 0.53;
            m.Pole(st.Timber, R(-half, 0, 0), R(half, 0, 0), r, r, 12, true, 0.95);
            m.Pole(st.Iron, R(-0.63, 0, 0), R(0.63, 0, 0), 0.03, 0.03, 6, true);
            foreach (int e in new[] { -1, 1 }) m.Pole(st.Iron, R(e * (half - 0.03), 0, 0), R(e * half, 0, 0), r + 0.008, r + 0.008, 12);
            // the chain's turns, side by side on the drum's middle
            for (int i = 0; i < 7; i++)
            {
                double a = -0.15 + 0.05 * i;
                for (int k = 0; k < 10; k++)
                {
                    double t0 = 2 * Math.PI * k / 10, t1 = 2 * Math.PI * (k + 1) / 10, rr = r + 0.014;
                    m.Pole(st.Iron, R(a + 0.05 * k / 10.0, Math.Cos(t0) * rr, Math.Sin(t0) * rr), R(a + 0.05 * (k + 1) / 10.0, Math.Cos(t1) * rr, Math.Sin(t1) * rr), k % 2 == 0 ? 0.017 : 0.011, k % 2 == 0 ? 0.017 : 0.011, 4);
                }
            }
            // the hand bars: two through each end, crossed, a hand's breadth apart along the axle
            foreach (int e in new[] { -1, 1 })
                for (int k = 0; k < 2; k++)
                {
                    double a = e * (0.33 + 0.07 * k), t = Math.PI / 2 * k + (e > 0 ? Math.PI / 4 : 0);
                    m.Pole(st.Timber, R(a, Math.Cos(t) * 0.55, Math.Sin(t) * 0.55), R(a, -Math.Cos(t) * 0.55, -Math.Sin(t) * 0.55), 0.026, 0.026, 6, true, 0.85);
                }
            // the toothed wheel at the pawl's end
            const double wheel = 0.25, wa = 0.5;
            m.Pole(st.Iron, R(wa - 0.012, 0, 0), R(wa + 0.012, 0, 0), wheel, wheel, 16, true);
            for (int i = 0; i < 16; i++)
            {
                double t0 = 2 * Math.PI * i / 16, t1 = t0 + 0.22;
                m.Pole(st.Iron, R(wa, Math.Cos(t0) * (wheel - 0.01), Math.Sin(t0) * (wheel - 0.01)), R(wa, Math.Cos(t1) * (wheel + 0.035), Math.Sin(t1) * (wheel + 0.035)), 0.016, 0.004, 4);
            }
        }

        // A chain hanging between two points: links by turns across and along, each a short thick bar.
        private static void Chain(TownMesh m, ScotsStyle st, P3 from, P3 to, int seed)
        {
            P3 d = to - from;
            double length = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
            int n = Math.Max(1, (int)(length / 0.055));
            for (int i = 0; i < n; i++)
            {
                P3 a = from + d * ((i + 0.08) / n), b = from + d * ((i + 0.92) / n);
                m.Pole(st.Iron, a, b, i % 2 == 0 ? 0.017 : 0.009, i % 2 == 0 ? 0.017 : 0.009, 4);
            }
        }

        private static void Fire(Lay l, ScotsStyle st, double x, double y, double z, bool lit)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x * 7 + z * 13);
            m.Lump(st.Charred, l.A(x, y - 0.01, z), new P3(0.5, 0.05, 0.5), 0, 0.15, 0, seed, 0, 10, 2, null, 0, 0.55, true);
            for (int i = 0; i < 10; i++)
            {
                double a = 2 * Math.PI * (i + 0.5 * TownMesh.Hash(i, 1, seed)) / 10, r = 0.72 + 0.1 * TownMesh.Hash(i, 2, seed);
                m.Lump(st.Rock, l.A(x + Math.Cos(a) * r, y - 0.03, z + Math.Sin(a) * r), new P3(0.13 + 0.08 * TownMesh.Hash(i, 3, seed), 0.11 + 0.07 * TownMesh.Hash(i, 4, seed), 0.15), 0, 0.2, 0, seed + i, 0, 6, 2, null, 0, 0.55, true);
            }
            int logs = 4 + (int)(2 * TownMesh.Hash(seed, 1, 3));
            for (int i = 0; i < logs; i++)
            {
                // each log from near the middle outward, its outer end on the ground, its inner end up on the others
                double a = 2 * Math.PI * (i + 0.6 * TownMesh.Hash(i, 5, seed)) / logs, len = 0.5 + 0.3 * TownMesh.Hash(i, 6, seed), r = 0.05 + 0.035 * TownMesh.Hash(i, 7, seed);
                double cx = Math.Cos(a), cz = Math.Sin(a), up = 0.1 + 0.08 * TownMesh.Hash(i, 8, seed);
                P3 inner = l.A(x + cx * 0.06, y + up + r, z + cz * 0.06), mid = l.A(x + cx * len * 0.45, y + up * 0.6 + r, z + cz * len * 0.45), outer = l.A(x + cx * len, y + r, z + cz * len);
                m.Pole(st.Charred, inner, mid, r * 0.8, r, 6, true);
                m.Pole(st.Timber, mid, outer, r, r * 1.05, 6, true, 0.85);
            }
            if (lit) m.Lump(st.Ember, l.A(x, y + 0.02, z), new P3(0.24, 0.09, 0.22), 0, 0.3, 0, seed + 3, 0, 7, 2);
        }

        /// <summary>
        /// The living rock wrapped round a box of the ground so that the box is not seen: the conglomerate swelling out of each named side from
        /// <paramref name="y0"/> to the box's top <paramref name="y1"/>, cut by upright clefts, carried round the corners between two wrapped
        /// sides, and rolled over the top edge as a low uneven kerb (a hand high at most) with a ragged strip lying in on the top, so that no
        /// edge of the box is left ruled, top or corner. An end that meets no wrapped side dies back into the box. <paramref name="turf"/>: the
        /// kerb and the strip are turf hanging over the lip. <paramref name="lean"/>: how far the face's foot stands out beyond its head (a
        /// batter, m), for a face nobody walks beside. (The first rock faces were flat sheets before one side each: they stood off the
        /// boxes "as flat dark wedges" and the boxes' tops and corners still showed.)
        /// </summary>
        private static void RockWrap(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y0, double y1, string sides, double outMost, double lean, bool turf)
        {
            if (y1 - y0 < 0.3) return;
            if (string.IsNullOrEmpty(sides)) sides = "senw";
            if (outMost <= 0) outMost = 0.45;
            TownMesh m = l.M;
            // the four sides in their order round the box (south, east, north, west): each from its first corner to its next, with its outward way
            double[][] side =
            {
                new[] { x0, z0, x1, z0, 0, -1 }, new[] { x1, z0, x1, z1, 1, 0 }, new[] { x1, z1, x0, z1, 0, 1 }, new[] { x0, z1, x0, z0, -1, 0 },
            };
            const string order = "senw";
            bool all = sides.Contains("s") && sides.Contains("e") && sides.Contains("n") && sides.Contains("w");
            int seed = (int)Math.Floor(x0 * 5 + z0 * 3 + y0);
            for (int first = 0; first < 4; first++)
            {
                // a run: wrapped sides one after another, begun where the side before is not wrapped (or at the south side, when all are)
                if (!sides.Contains(order[first].ToString())) continue;
                if (all ? first != 0 : sides.Contains(order[(first + 3) % 4].ToString())) continue;
                var px = new List<double>(); var pz = new List<double>(); var nx = new List<double>(); var nz = new List<double>(); var open = new List<double>();
                int count = 0;
                while (count < 4 && sides.Contains(order[(first + count) % 4].ToString())) count++;
                double runLength = 0;
                for (int k = 0; k < count; k++) { double[] s = side[(first + k) % 4]; runLength += Math.Abs(s[2] - s[0]) + Math.Abs(s[3] - s[1]); }
                double gone = 0;
                for (int k = 0; k < count; k++)
                {
                    double[] s = side[(first + k) % 4], next = side[(first + k + 1) % 4];
                    double length = Math.Abs(s[2] - s[0]) + Math.Abs(s[3] - s[1]);
                    int n = Math.Max(2, (int)(length / 1.2));
                    bool turns = all || k + 1 < count;
                    for (int j = k == 0 ? 0 : 1; j <= n; j++)
                    {
                        double t = (double)j / n;
                        px.Add(s[0] + (s[2] - s[0]) * t); pz.Add(s[1] + (s[3] - s[1]) * t);
                        // (a corner between two wrapped sides stands out along the diagonal, so the wrap goes round it whole)
                        bool corner = (j == n && turns) || (j == 0 && all);
                        double[] other = j == 0 ? side[(first + 3) % 4] : next;
                        double cx = corner ? s[4] + other[4] : s[4], cz = corner ? s[5] + other[5] : s[5], norm = Math.Sqrt(cx * cx + cz * cz);
                        nx.Add(cx / norm * (corner ? 1.2 : 1)); nz.Add(cz / norm * (corner ? 1.2 : 1));
                        double at = gone + length * t;
                        open.Add(all ? 1 : Math.Min(1, Math.Min(at, runLength - at) / 1.5));
                    }
                    gone += length;
                }
                int cols = px.Count - 1, rows = Math.Max(2, (int)((y1 - y0) / 1.1));
                var cleft = new bool[cols + 1];
                for (int c = 2; c < cols - 1; c += 3 + (int)(4 * TownMesh.Hash(c, first, seed))) cleft[c] = true;
                var grid = new P3[rows + 3, cols + 1];
                var deep = new double[rows + 3, cols + 1];
                for (int c = 0; c <= cols; c++)
                {
                    double along = c * 1.2;
                    for (int r = 0; r <= rows; r++)
                    {
                        double s = (double)r / rows, y = y0 + (y1 - y0) * s;
                        double swell = outMost * (0.25 + 0.75 * (0.5 + 0.5 * PlaceRelief.Noise(along * 0.26 + first * 9.1, y * 0.33, seed)));
                        // the head of the face leans back to the kerb
                        double o = ((cleft[c] ? 0.04 : swell) * (r == rows ? 0.5 : 1) + lean * (1 - s) * (0.7 + 0.3 * PlaceRelief.Noise(along * 0.15, 2.2, seed + 3))) * open[c] + 0.02;
                        deep[r, c] = o;
                        grid[r, c] = l.A(px[c] + nx[c] * o, y, pz[c] + nz[c] * o);
                    }
                    // the kerb: up over the edge, a hand high at most, and in on the top
                    double kerb = (0.03 + 0.09 * (0.5 + 0.5 * PlaceRelief.Noise(along * 0.5, 7.7, seed + 5))) * open[c];
                    double strip = 0.35 + 0.6 * (0.5 + 0.5 * PlaceRelief.Noise(along * 0.4, 3.3, seed + 7));
                    grid[rows + 1, c] = l.A(px[c] - nx[c] * 0.08, y1 + kerb, pz[c] - nz[c] * 0.08);
                    grid[rows + 2, c] = l.A(px[c] - nx[c] * strip * open[c], y1 + 0.012, pz[c] - nz[c] * strip * open[c]);
                    deep[rows + 1, c] = deep[rows + 2, c] = outMost;
                }
                for (int r = 0; r < rows + 2; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        bool top = r >= rows;
                        double lo = 0.6 + 0.4 * Math.Min(1, (deep[r, c] + deep[r, c + 1]) / 2 / outMost), hi = 0.6 + 0.4 * Math.Min(1, (deep[r + 1, c] + deep[r + 1, c + 1]) / 2 / outMost);
                        P3 facing = top ? P3.Up : l.Way((nx[c] + nx[c + 1]) / 2, 0.15, (nz[c] + nz[c + 1]) / 2);
                        m.Quad(top && turf ? st.Turf : st.Rock, grid[r, c], grid[r, c + 1], grid[r + 1, c + 1], grid[r + 1, c], facing, lo, hi, c * 1.2, r * 1.1);
                    }
            }
        }

        /// <summary>
        /// The living rock's face in front of a box's sheer side: the conglomerate's rounded swelling, cut by an upright cleft every few paces,
        /// from <paramref name="y0"/> to <paramref name="y1"/> along a line (the rock on the line's left hand; the face looks to its right). It
        /// stands out a hand to a foot and a half and is flush at its head and its ends, so the ground above and beside it is the box's own.
        /// </summary>
        private static void RockFace(Lay l, ScotsStyle st, double[] points, double y0, double y1)
        {
            if (points == null || points.Length < 4 || y1 - y0 < 0.5) return;
            TownMesh m = l.M;
            double ax = points[0], az = points[1], dx = points[2] - ax, dz = points[3] - az, len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.5) return;
            dx /= len; dz /= len;
            double ox = dz, oz = -dx;
            int cols = Math.Max(2, (int)(len / 1.3)), rows = Math.Max(2, (int)((y1 - y0) / 1.2)), seed = (int)Math.Floor(ax * 5 + az * 3 + y0);
            var cleft = new bool[cols + 1];
            for (int c = 2; c < cols - 1; c += 3 + (int)(4 * TownMesh.Hash(c, 1, seed))) cleft[c] = true;
            var grid = new P3[rows + 1, cols + 1];
            var deep = new double[rows + 1, cols + 1];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    double t = (double)c / cols, s = (double)r / rows, wx = ax + dx * len * t, wz = az + dz * len * t;
                    double edge = Math.Min(1, Math.Min(t, 1 - t) * cols / 1.5) * Math.Min(1, (1 - s) * rows / 1.2);
                    double swell = 0.12 + 0.42 * (0.5 + 0.5 * PlaceRelief.Noise((wx + wz) * 0.21, (y0 + (y1 - y0) * s) * 0.3, seed)) * (0.6 + 0.4 * Math.Sin(Math.PI * Math.Min(1, s * 1.3)));
                    double o = cleft[c] ? 0.02 : swell * edge + 0.02;
                    deep[r, c] = o;
                    grid[r, c] = l.A(wx + ox * o, y0 + (y1 - y0) * s, wz + oz * o);
                }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    // (a tone of its own to each piece made a chequer; the tone follows the swelling: dark in the clefts and the hollows)
                    double lo = 0.6 + 0.75 * Math.Min(0.5, (deep[r, c] + deep[r, c + 1]) / 2), hi = 0.6 + 0.75 * Math.Min(0.5, (deep[r + 1, c] + deep[r + 1, c + 1]) / 2);
                    m.Quad(st.Rock, grid[r, c], grid[r, c + 1], grid[r + 1, c + 1], grid[r + 1, c], l.Way(ox, 0.15, oz), lo, hi, c * 1.3, r * 1.2);
                }
        }

        /// <summary>
        /// A bank along a line: thrown-up earth (a breastwork, a trench's spoil) or a turf dyke grown over, <paramref name="width"/> at its foot and
        /// about <paramref name="high"/>, its crest rising and sinking, on the ground under it (or on <paramref name="y"/> when given).
        /// </summary>
        private static void Bank(Lay l, string surface, double[] points, double width, double high, Func<double, double, double> floor, double y)
        {
            if (points == null || points.Length < 4 || width <= 0 || high <= 0) return;
            TownMesh m = l.M;
            int seed = (int)Math.Floor(points[0] * 3 + points[1] * 7), k = 0;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                double ax = points[i], az = points[i + 1], dx = points[i + 2] - ax, dz = points[i + 3] - az, len = Math.Sqrt(dx * dx + dz * dz);
                int n = Math.Max(1, (int)Math.Ceiling(len / (width * 0.45)));
                for (int j = 0; j <= n; j++, k++)
                {
                    double t = (double)j / n, x = ax + dx * t + (TownMesh.Hash(k, 1, seed) - 0.5) * width * 0.25, z = az + dz * t + (TownMesh.Hash(k, 2, seed) - 0.5) * width * 0.25;
                    double r = width * (0.5 + 0.2 * TownMesh.Hash(k, 3, seed)), h = high * (0.7 + 0.4 * TownMesh.Hash(k, 4, seed));
                    double at = double.IsNaN(y) ? (floor != null ? floor(x, z) : 0) : y;
                    m.Lump(surface, l.A(x, at - 0.03, z), new P3(r, h, r), 0, 0.14, 0, seed + k, 0, 10, 4, null, 0, 0.55, true);
                }
            }
        }

        /// <summary>
        /// A scarp falling away from a line (a causeway's side, a neck of land): from the line's heights (<paramref name="y0"/> at its start,
        /// <paramref name="y1"/> at its end) down to <paramref name="foot"/>, <paramref name="run"/> metres out on the line's right hand, turf above
        /// and the rock breaking through below. It stands in front of a box's sheer side; nothing of it is walked.
        /// </summary>
        private static void Scarp(Lay l, ScotsStyle st, double[] points, double y0, double y1, double foot, double run)
        {
            if (points == null || points.Length < 4 || run <= 0) return;
            TownMesh m = l.M;
            double ax = points[0], az = points[1], dx = points[2] - ax, dz = points[3] - az, len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 1) return;
            dx /= len; dz /= len;
            double ox = dz, oz = -dx;
            int cols = Math.Max(2, (int)(len / 1.8)), rows = 10, seed = (int)Math.Floor(ax * 3 + az * 5);
            var grid = new P3[rows + 1, cols + 1];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    double t = (double)c / cols, s = (double)r / rows, top = y0 + (y1 - y0) * t, drop = Math.Max(0, top - foot);
                    double wide = run * (0.35 + 0.65 * drop / Math.Max(1, Math.Max(y0, y1) - foot)) * (0.8 + 0.4 * PlaceRelief.Noise((ax + dx * len * t) * 0.06, (az + dz * len * t) * 0.06, seed));
                    // (seen from the gate at night: the slope ended in the air at the neck's foot, a sheet 17 m wide seen edge on and from behind, "flat
                    // black sheets under the road". It folds back into the road's own side over its last ten metres at either end)
                    double end = Math.Min(1, Math.Min(t, 1 - t) * len / 10);
                    wide *= end * end * (3 - 2 * end);
                    double bulge = Math.Sin(Math.PI * s) * (PlaceRelief.Noise(t * len * 0.11, s * 3.1, seed + 3) - 0.5) * Math.Min(3, drop * 0.12);
                    double fall = s * s * (3 - 2 * s) * 0.55 + s * 0.45;
                    grid[r, c] = l.A(ax + dx * len * t + ox * (wide * Math.Pow(s, 0.85) + bulge), top - drop * fall + bulge * 0.4 - (r == 0 ? 0.05 : 0), az + dz * len * t + oz * (wide * Math.Pow(s, 0.85) + bulge));
                }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    // (seen by day: turf and rock by the toss of a coin per piece of 3.5 m made a chequer. The turf's lower edge wanders along the slope)
                    bool green = r < rows * (0.5 + 0.22 * PlaceRelief.Noise(c * 0.23, 1.7, seed + 9) + 0.08 * PlaceRelief.Noise(c * 0.9, 4.1, seed + 11));
                    double low = 0.72 + 0.28 * (1 - (double)r / rows), high = 0.72 + 0.28 * (1 - (double)(r + 1) / rows);
                    m.Quad(green ? st.Turf : st.Rock, grid[r, c], grid[r, c + 1], grid[r + 1, c + 1], grid[r + 1, c], l.Way(ox, 0.8, oz), low, high, c * 1.8, r * 1.8);
                }
        }

        /// <summary>Gabions along a line, a pace apart: wicker baskets a yard across and breast high, filled with earth, some leaning, one or two burst.</summary>
        private static void Gabions(Lay l, ScotsStyle st, double[] points, double y)
        {
            if (points == null || points.Length < 4) return;
            TownMesh m = l.M;
            int seed = (int)Math.Floor(points[0] * 5 + points[1] * 3), k = 0;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                double ax = points[i], az = points[i + 1], dx = points[i + 2] - ax, dz = points[i + 3] - az, len = Math.Sqrt(dx * dx + dz * dz);
                if (len < 1e-6) continue;
                int n = Math.Max(1, (int)(len / 1.08));
                for (int j = 0; j < n; j++, k++)
                {
                    // (seen from the moor at night, 12-25: "rows of dark boxes on the horizon". They are these, not the gorse: baskets of one height, one
                    // breadth and one spacing. Baskets are woven on the spot: of unlike height and girth, pushed out of line, leaning, their stakes
                    // standing a hand or two over the weave, so the row's top is a broken, bristling line)
                    double t = (j + 0.5 + 0.3 * (TownMesh.Hash(k, 6, seed) - 0.5)) / n, off = (TownMesh.Hash(k, 7, seed) - 0.5) * 0.3;
                    double x = ax + dx * t - dz / len * off, z = az + dz * t + dx / len * off, h = 0.92 + 0.5 * TownMesh.Hash(k, 1, seed) * TownMesh.Hash(k, 8, seed);
                    double lx = (TownMesh.Hash(k, 2, seed) - 0.5) * 0.42, lz = (TownMesh.Hash(k, 3, seed) - 0.5) * 0.42, girth = 0.42 + 0.14 * TownMesh.Hash(k, 10, seed);
                    if (TownMesh.Hash(k, 4, seed) > 0.88)
                    {
                        // burst: its earth run out in a heap, a few staves left standing
                        m.Lump(st.Earth, l.A(x, y - 0.02, z), new P3(0.8, 0.45, 0.8), 0, 0.2, 0, seed + k, 0, 8, 3, null, 0, 0.55, true);
                        for (int q = 0; q < 4; q++)
                        {
                            double a = 2 * Math.PI * (q + TownMesh.Hash(k, q, seed + 9)) / 4;
                            m.Pole(st.Timber, l.A(x + Math.Cos(a) * 0.42, y, z + Math.Sin(a) * 0.42), l.A(x + Math.Cos(a) * 0.55, y + 0.5 + 0.4 * TownMesh.Hash(k, q, seed + 5), z + Math.Sin(a) * 0.55), 0.025, 0.02, 4);
                        }
                        continue;
                    }
                    m.Pole(st.Wicker, l.A(x, y - 0.03, z), l.A(x + lx, y + h, z + lz), girth, girth * 0.92, 10, false, 0.9);
                    m.Lump(st.Earth, l.A(x + lx, y + h - 0.06, z + lz), new P3(girth * 0.9, 0.16 + 0.14 * TownMesh.Hash(k, 11, seed), girth * 0.9), 0, 0.15, 0, seed + k, 0, 8, 2, null, 0, 0.55, true);
                    for (int q = 0; q < 5; q++)
                    {
                        double a = 2 * Math.PI * (q + TownMesh.Hash(k, q, seed + 9)) / 5, up = 0.1 + 0.3 * TownMesh.Hash(k, q, seed + 5), r = girth * 0.93;
                        m.Pole(st.Timber, l.A(x + lx * 0.8 + Math.Cos(a) * r, y + h * 0.8, z + lz * 0.8 + Math.Sin(a) * r), l.A(x + lx * 1.1 + Math.Cos(a) * r, y + h + up, z + lz * 1.1 + Math.Sin(a) * r), 0.03, 0.022, 4);
                    }
                }
            }
        }

        /// <summary>A soldier's ridge tent: wet canvas over a ridge pole on two uprights, its skirts pegged to the ground, one end laced shut, one dark.</summary>
        private static void Tent(Lay l, ScotsStyle st, double x, double z, double y, double hx, double hz, double high, bool alongX)
        {
            TownMesh m = l.M;
            if (high <= 0) high = 1.9;
            double along = alongX ? hx : hz, across = alongX ? hz : hx, sag = 0.12;
            P3 At(double u, double v, double w) => alongX ? l.A(x + u, y + v, z + w) : l.A(x + w, y + v, z + u);
            P3 Out(double u, double v, double w) => alongX ? l.Way(u, v, w) : l.Way(w, v, u);
            foreach (int s in new[] { -1, 1 })
            {
                // each slope in two lengths, the ridge sagging between its poles
                m.Quad(st.Canvas, At(-along, 0, s * across), At(0, 0, s * across * 1.04), At(0, high - sag, 0), At(-along, high, 0), Out(0, across, s * high), 0.8, 1, 0, 0);
                m.Quad(st.Canvas, At(0, 0, s * across * 1.04), At(along, 0, s * across), At(along, high, 0), At(0, high - sag, 0), Out(0, across, s * high), 0.8, 1, along, 0);
            }
            m.Tri(st.Canvas, At(-along, 0, -across), At(-along, 0, across), At(-along, high, 0), Out(-1, 0.2, 0), 0.85);
            m.Tri(st.Canvas, At(along, 0, -across), At(along, 0, across), At(along, high, 0), Out(1, 0.2, 0), 0.85);
            // the open end: a dark mouth between the flaps
            m.Tri(st.Dark, At(along + 0.012, 0, -across * 0.3), At(along + 0.012, 0, across * 0.3), At(along + 0.012, high * 0.8, 0), Out(1, 0.2, 0));
            m.Pole(st.Timber, At(-along, 0, 0), At(-along, high + 0.12, 0), 0.035, 0.03, 5);
            m.Pole(st.Timber, At(along, 0, 0), At(along, high + 0.12, 0), 0.035, 0.03, 5);
        }

        /// <summary>A fire long out: a ring of stones, the black wet ash in it, three charred ends.</summary>
        private static void DeadFire(Lay l, ScotsStyle st, double x, double z, double y)
        {
            TownMesh m = l.M;
            int seed = (int)Math.Floor(x * 7 + z * 13);
            m.Lump(st.Charred, l.A(x, y - 0.01, z), new P3(0.6, 0.06, 0.6), 0, 0.15, 0, seed, 0, 10, 2, null, 0, 0.55, true);
            for (int i = 0; i < 9; i++)
            {
                double a = 2 * Math.PI * (i + 0.5 * TownMesh.Hash(i, 1, seed)) / 9, r = 0.7 + 0.1 * TownMesh.Hash(i, 2, seed);
                if (i == 4) continue;   // one stone kicked out of the ring
                m.Lump(st.Rock, l.A(x + Math.Cos(a) * r, y - 0.02, z + Math.Sin(a) * r), new P3(0.14 + 0.08 * TownMesh.Hash(i, 3, seed), 0.12 + 0.06 * TownMesh.Hash(i, 4, seed), 0.15), 0, 0.2, 0, seed + i, 0, 6, 2, null, 0, 0.55, true);
            }
            for (int i = 0; i < 3; i++)
            {
                double a = 2 * Math.PI * (i + TownMesh.Hash(i, 5, seed)) / 3;
                m.Pole(st.Charred, l.A(x + Math.Cos(a) * 0.1, y + 0.05, z + Math.Sin(a) * 0.1), l.A(x + Math.Cos(a) * 0.75, y + 0.09, z + Math.Sin(a) * 0.75), 0.04, 0.03, 5);
            }
        }

        private static void Cart(Lay l, ScotsStyle st, double x, double z, double y, double yaw)
        {
            TownFrame f = l.Frame(x, y, z, yaw * 180 / Math.PI);
            TownMesh m = l.M;
            // the bed, tipped toward the lost wheel
            m.Beam(st.Timber, f, -1.2, 1.2, 0.5, 0.62, 0.62, 0.74, -0.6, 0.6, 0.8, true, true);
            foreach (int s in new[] { -1, 1 }) m.Beam(st.Timber, f, -1.2, 1.2, 0.62, 0.74, 0.95, 1.07, s * 0.6 - 0.03, s * 0.6 + 0.03, 0.8, false, true);
            // the wheel that is left: a rim and its spokes
            P3 hub = f.P(0.1, 0.62, 0.72);
            int n = 10;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                m.Pole(st.Timber, hub + f.Way(Math.Cos(a0) * 0.6, Math.Sin(a0) * 0.6, 0), hub + f.Way(Math.Cos(a1) * 0.6, Math.Sin(a1) * 0.6, 0), 0.04, 0.04, 4);
                if (i % 2 == 0) m.Pole(st.Timber, hub, hub + f.Way(Math.Cos(a0) * 0.58, Math.Sin(a0) * 0.58, 0), 0.025, 0.02, 4);
            }
            // the axle's bare end on a stone where the other was, and the shafts
            m.Pole(st.Timber, f.P(0.1, 0.5, -0.75), f.P(0.1, 0.62, 0.75), 0.05, 0.05, 5, true);
            m.Box(st.Timber, f, -0.1, 0.3, 0, 0.42, -0.95, -0.6, 0.8, false, true);
            foreach (int s in new[] { -1, 1 }) m.Pole(st.Timber, f.P(1.2, 0.62, s * 0.5), f.P(3.0, 0.08, s * 0.45), 0.04, 0.035, 5, true);
        }
    }
}
