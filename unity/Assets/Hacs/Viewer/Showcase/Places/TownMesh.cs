using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>A point or a way in Unity's frame (x east, y up, z north), metres; pure, so the kit's shapes are made and tested without Unity.</summary>
    public readonly struct P3
    {
        public readonly double X, Y, Z;
        public P3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static readonly P3 Up = new P3(0, 1, 0);
        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator -(P3 a) => new P3(-a.X, -a.Y, -a.Z);
        public static P3 operator *(P3 a, double s) => new P3(a.X * s, a.Y * s, a.Z * s);
        public static double Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static P3 Cross(P3 a, P3 b) => new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static P3 Lerp(P3 a, P3 b, double t) => a + (b - a) * t;
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public P3 Unit { get { double l = Length; return l < 1e-12 ? Up : this * (1 / l); } }
    }

    /// <summary>A piece's own frame: its middle at the foot, turned <see cref="Yaw"/> degrees about the up axis as Unity turns (its front local +z, its right local +x).</summary>
    public readonly struct TownFrame
    {
        public readonly P3 At;
        public readonly double Yaw;
        private readonly double _c, _s;
        public TownFrame(P3 at, double yaw) { At = at; Yaw = yaw; double a = yaw * Math.PI / 180; _c = Math.Cos(a); _s = Math.Sin(a); }
        public P3 Way(double x, double y, double z) => new P3(x * _c + z * _s, y, -x * _s + z * _c);
        public P3 P(double x, double y, double z) => At + Way(x, y, z);
        /// <summary>A frame at local (x, y, z) of this one, turned <paramref name="turn"/> degrees more.</summary>
        public TownFrame Child(double x, double y, double z, double turn = 0) => new TownFrame(P(x, y, z), Yaw + turn);
    }

    /// <summary>
    /// The town kit's mesh in the making (pure): corners, normals, uv in metres, a grey shade and its indices, one part a surface (PlaceKit.Surfaces' names).
    /// A quad's four corners are shared by its two triangles; the winding is made right from the way a face looks (Unity's front face), as StoneBuilder does.
    /// PlaceKit.Lay copies the parts into a piece.
    /// </summary>
    public sealed class TownMesh
    {
        public sealed class Part
        {
            public readonly List<P3> Positions = new List<P3>(), Normals = new List<P3>();
            public readonly List<double> U = new List<double>(), V = new List<double>();
            /// <summary>0..1: the vertex colour's grey (a Shaded surface's light: low where a wall's foot is damp).</summary>
            public readonly List<float> Shade = new List<float>();
            public readonly List<int> Indices = new List<int>();

            public int Add(P3 p, P3 n, double u, double v, double shade)
            {
                Positions.Add(p); Normals.Add(n); U.Add(u); V.Add(v); Shade.Add((float)Math.Max(0, Math.Min(1, shade)));
                return Positions.Count - 1;
            }

            /// <summary>A triangle of three corners already in, wound to face <paramref name="facing"/>.</summary>
            public void Face(int a, int b, int c, P3 facing)
            {
                P3 n = P3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
                if (P3.Dot(n, n) < 1e-14) return;
                Indices.Add(a);
                if (P3.Dot(n, facing) < 0) { Indices.Add(c); Indices.Add(b); } else { Indices.Add(b); Indices.Add(c); }
            }
        }

        public readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>();

        /// <summary>
        /// A flag that hangs in the place, as cloth (the viewer's FlagField through HungFlags), not as part of the mesh: the top corner of its cloth at the staff, the level way its
        /// top edge was built along, its width and height (m), how much its fly end narrows (0: none; a pennon near 1), whether it also hangs from a bar along its top
        /// (a tall banner on its arm), the surfaces of its field and of its cross (or null), and what it is made of (silk, linen, wool, painted).
        /// </summary>
        public sealed class Hung
        {
            public P3 Top, Out;
            public double W, H, Taper;
            public bool Bar;
            /// <summary>(12-26) Hung over a line or rail by its top edge alone, no staff down its side: washing on a frame (<see cref="Out"/> the rail's way).</summary>
            public bool Line;
            public string Field, Cross, Stuff;
            /// <summary>What is painted on it, or null: convex pieces (x y pairs in the cloth's fractions, x from the staff to the fly, y from the top down) each of a surface's colour, a later one over an earlier.</summary>
            public List<(double[] Ring, string Surface)> Pieces;
            /// <summary>How many pieces deep each of <see cref="Pieces"/> lies (1: on the field; 2: on a piece of 1; ...), or null: each later piece over all earlier. With many pieces give this: a piece stands a hair proud for each layer, not for each piece.</summary>
            public List<int> Layers;
            /// <summary>
            /// A torn fly edge, or null: how much of the cloth's length is gone at the fly (0: whole .. 1), at evenly spaced heights from the top corner to the bottom one
            /// (two numbers and more; the edge runs straight between them). The field and its painting end at it; the cloth behind flies as if whole.
            /// </summary>
            public double[] Torn;
            /// <summary>
            /// A picture the whole cloth wears, or null: an image file under StreamingAssets/Content (as "flags/scots-standard.png"; PNG or JPG, about 1024 wide, its top
            /// row the cloth's top edge, its left the staff's side; it is given mipmaps as it is read). Where it is there and the look can draw it, it is drawn in
            /// place of <see cref="Field"/>, <see cref="Cross"/> and <see cref="Pieces"/> (two faces of some hundred triangles, whatever is painted); where not, those are
            /// drawn as before: keep them as the fallback. The back shows it mirrored, as a cloth painted through. Torn as the rest.
            /// </summary>
            public string Picture;
            /// <summary>A name to find it by while it flies (HungFlags.Slide: run it down its staff), or null.</summary>
            public string Id;
        }

        public readonly List<Hung> Flags = new List<Hung>();
        /// <summary>Off: the places' flags built into the mesh, stiff, as they were.</summary>
        public static bool ClothFlags = true;
        public int Vertices { get { int n = 0; foreach (Part p in Parts.Values) n += p.Positions.Count; return n; } }
        public int Triangles { get { int n = 0; foreach (Part p in Parts.Values) n += p.Indices.Count / 3; return n; } }

        public Part Of(string surface)
        {
            if (!Parts.TryGetValue(surface, out Part part)) Parts[surface] = part = new Part();
            return part;
        }

        /// <summary>
        /// The mesh cut into pieces by squares of the ground <paramref name="cell"/> metres wide, each triangle in the square its middle stands in. A renderer lights an
        /// object with only its few strongest lights: a quarter laid as one object took eight of its fifteen fires and the room one wakes in stayed black beside
        /// its own coals (seen 12-25). Cut, each piece has the lights near it.
        /// </summary>
        public List<TownMesh> Cut(double cell)
        {
            var pieces = new Dictionary<long, TownMesh>();
            var order = new List<TownMesh>();
            foreach (KeyValuePair<string, Part> each in Parts)
            {
                Part from = each.Value;
                var moved = new Dictionary<long, int>();
                for (int i = 0; i + 2 < from.Indices.Count; i += 3)
                {
                    P3 a = from.Positions[from.Indices[i]], b = from.Positions[from.Indices[i + 1]], c = from.Positions[from.Indices[i + 2]];
                    long cx = (long)Math.Floor((a.X + b.X + c.X) / 3 / cell), cz = (long)Math.Floor((a.Z + b.Z + c.Z) / 3 / cell), key = cx * 1000003L + cz;
                    if (!pieces.TryGetValue(key, out TownMesh piece)) { pieces[key] = piece = new TownMesh(); order.Add(piece); }
                    Part to = piece.Of(each.Key);
                    for (int k = 0; k < 3; k++)
                    {
                        int index = from.Indices[i + k];
                        long seen = key * 4000037L + index;
                        if (!moved.TryGetValue(seen, out int at))
                            moved[seen] = at = to.Add(from.Positions[index], from.Normals[index], from.U[index], from.V[index], from.Shade[index]);
                        to.Indices.Add(at);
                    }
                }
            }
            return order;
        }

        // ---- shapes

        /// <summary>A flat quad a, b, c, d round its edge facing <paramref name="facing"/>; its uv along a to b and up from it, in metres (from <paramref name="u0"/>, <paramref name="v0"/>).</summary>
        public void Quad(string surface, P3 a, P3 b, P3 c, P3 d, P3 facing, double low = 1, double high = 1, double u0 = 0, double v0 = 0)
        {
            P3 n = P3.Cross(c - a, d - b);
            if (P3.Dot(n, n) < 1e-14) return;
            n = n.Unit;
            if (P3.Dot(n, facing) < 0) n = -n;
            P3 along = b - a;
            if (along.Length < 1e-6) along = c - d;
            along = along.Unit;
            P3 up = d - a;
            up = up - along * P3.Dot(up, along);
            if (up.Length < 1e-6) { up = c - b; up = up - along * P3.Dot(up, along); }
            up = up.Unit;
            Part part = Of(surface);
            int i = part.Add(a, n, u0, v0, low);
            int j = part.Add(b, n, u0 + P3.Dot(b - a, along), v0 + P3.Dot(b - a, up), low);
            int k = part.Add(c, n, u0 + P3.Dot(c - a, along), v0 + P3.Dot(c - a, up), high);
            int l = part.Add(d, n, u0 + P3.Dot(d - a, along), v0 + P3.Dot(d - a, up), high);
            part.Face(i, j, k, facing);
            part.Face(i, k, l, facing);
        }

        public void Tri(string surface, P3 a, P3 b, P3 c, P3 facing, double shade = 1)
        {
            P3 n = P3.Cross(b - a, c - a);
            if (P3.Dot(n, n) < 1e-14) return;
            n = n.Unit;
            if (P3.Dot(n, facing) < 0) n = -n;
            P3 along = (b - a).Unit, up = P3.Cross(n, along);
            Part part = Of(surface);
            int i = part.Add(a, n, 0, 0, shade), j = part.Add(b, n, (b - a).Length, 0, shade), k = part.Add(c, n, P3.Dot(c - a, along), Math.Abs(P3.Dot(c - a, up)), shade);
            part.Face(i, j, k, facing);
        }

        /// <summary>A box between local corners; <paramref name="foot"/> its sides' light at the bottom (under 1: damp and splashed); no underside unless asked.</summary>
        public void Box(string surface, TownFrame f, double x0, double x1, double y0, double y1, double z0, double z1, double foot = 1, bool bottom = false, bool top = true) =>
            Beam(surface, f, x0, x1, y0, y0, y1, y1, z0, z1, foot, bottom, top);

        /// <summary>A box whose foot and head may slope along x: from <paramref name="b0"/>..<paramref name="t0"/> at x0 to <paramref name="b1"/>..<paramref name="t1"/> at x1 (a wall climbing a hill).</summary>
        public void Beam(string surface, TownFrame f, double x0, double x1, double b0, double b1, double t0, double t1, double z0, double z1, double foot = 1, bool bottom = false, bool top = true, double lean = 0)
        {
            // (lean: the +z face's head stands this far back from its foot: a battered wall)
            double z1t = z1 - lean;
            P3 a = f.P(x0, b0, z0), b = f.P(x1, b1, z0), c = f.P(x1, b1, z1), d = f.P(x0, b0, z1);
            P3 e = f.P(x0, t0, z0), g = f.P(x1, t1, z0), h = f.P(x1, t1, z1t), i = f.P(x0, t0, z1t);
            // (the uv run on along the wall by the world's metres, so a wall cut in pieces is laid as one)
            double u = (f.At.X + f.At.Z), l = Math.Abs(x1 - x0);
            Quad(surface, d, c, h, i, f.Way(0, 0, 1), foot, 1, u + x0);
            Quad(surface, b, a, e, g, f.Way(0, 0, -1), foot, 1, u - x0 - l);
            Quad(surface, c, b, g, h, f.Way(1, 0, 0), foot, 1, u);
            Quad(surface, a, d, i, e, f.Way(-1, 0, 0), foot, 1, u);
            if (top) Quad(surface, i, h, g, e, P3.Up, 1, 1, u + x0);
            if (bottom) Quad(surface, a, b, c, d, -P3.Up, 1, 1, u + x0);
        }

        /// <summary>A round pole from <paramref name="from"/> to <paramref name="to"/>, smooth round its girth; its head closed by a flat cap when asked.</summary>
        public void Pole(string surface, P3 from, P3 to, double r0, double r1, int sides = 6, bool cap = false, double shade = 1)
        {
            P3 axis = to - from;
            double length = axis.Length;
            if (length < 1e-6) return;
            axis = axis.Unit;
            P3 side = P3.Cross(axis, Math.Abs(axis.Y) < 0.9 ? P3.Up : new P3(1, 0, 0)).Unit, other = P3.Cross(axis, side);
            Part part = Of(surface);
            int first = part.Positions.Count;
            for (int k = 0; k <= sides; k++)
            {
                double a = 2 * Math.PI * k / sides;
                P3 n = side * Math.Cos(a) + other * Math.Sin(a);
                part.Add(from + n * r0, n, r0 * a, 0, shade);
                part.Add(to + n * r1, n, r0 * a, length, shade);
            }
            for (int k = 0; k < sides; k++)
            {
                int i = first + 2 * k;
                P3 facing = part.Normals[i] + part.Normals[i + 2];
                part.Face(i, i + 1, i + 3, facing);
                part.Face(i, i + 3, i + 2, facing);
            }
            if (cap) Disc(surface, to, axis, r1, sides, shade);
        }

        /// <summary>A flat disc about <paramref name="middle"/> facing <paramref name="facing"/> (a log's end, a tile's round end).</summary>
        public void Disc(string surface, P3 middle, P3 facing, double radius, int sides, double shade = 1)
        {
            P3 n = facing.Unit, side = P3.Cross(n, Math.Abs(n.Y) < 0.9 ? P3.Up : new P3(1, 0, 0)).Unit, other = P3.Cross(n, side);
            Part part = Of(surface);
            int hub = part.Add(middle, n, 0, 0, shade), first = hub + 1;
            for (int k = 0; k < sides; k++)
            {
                double a = 2 * Math.PI * k / sides;
                part.Add(middle + (side * Math.Cos(a) + other * Math.Sin(a)) * radius, n, radius * Math.Cos(a), radius * Math.Sin(a), shade);
            }
            for (int k = 0; k < sides; k++) part.Face(hub, first + k, first + (k + 1) % sides, n);
        }

        /// <summary>
        /// A bar swept along <paramref name="line"/> (a roof's ridge, a rail): <paramref name="wide"/> across, <paramref name="high"/> over the line, its ends closed;
        /// <paramref name="sunk"/> how far its sides run under the line.
        /// </summary>
        public void Bar(string surface, IList<P3> line, double wide, double high, double sunk = 0.05)
        {
            if (line.Count < 2) return;
            var side = new P3[line.Count];
            for (int k = 0; k < line.Count; k++)
            {
                P3 way = line[Math.Min(line.Count - 1, k + 1)] - line[Math.Max(0, k - 1)];
                side[k] = new P3(way.Z, 0, -way.X).Unit * (wide / 2);
            }
            double run = 0;
            for (int k = 0; k + 1 < line.Count; k++)
            {
                P3 a = line[k], b = line[k + 1], top = P3.Up * high, low = P3.Up * -sunk;
                P3 al = a - side[k], ar = a + side[k], bl = b - side[k + 1], br = b + side[k + 1];
                Quad(surface, ar + low, br + low, br + top, ar + top, side[k], 1, 1, run);
                Quad(surface, bl + low, al + low, al + top, bl + top, -side[k], 1, 1, run);
                Quad(surface, al + top, ar + top, br + top, bl + top, P3.Up, 1, 1, run);
                if (k == 0) Quad(surface, al + low, ar + low, ar + top, al + top, a - b);
                if (k + 2 == line.Count) Quad(surface, br + low, bl + low, bl + top, br + top, b - a);
                run += (b - a).Length;
            }
        }

        /// <summary>
        /// A lump (a boulder, a pine's cloud of needles, a jar): an ellipsoid <paramref name="radii"/> about <paramref name="middle"/>, pushed in and out by
        /// <paramref name="lumpy"/> and cut flat by <paramref name="joints"/> planes (weathered granite), drawn down to <paramref name="from"/> of its height under the middle.
        /// Where a face looks up past <paramref name="snowFrom"/> and the broken snow lies (<paramref name="snow"/> 0..1), it is drawn in <paramref name="snowSurface"/>, a little proud.
        /// </summary>
        public void Lump(string surface, P3 middle, P3 radii, double yaw, double lumpy, int joints, int seed, double from, int around, int up, string snowSurface = null, double snow = 0, double snowFrom = 0.55, bool smooth = false)
        {
            var f = new TownFrame(middle, yaw);
            var planes = new P3[joints];
            var reach = new double[joints];
            for (int k = 0; k < joints; k++)
            {
                double a = 2 * Math.PI * Hash(seed, k, 11), e = -0.2 + 1.2 * Hash(seed, k, 12);
                planes[k] = new P3(Math.Cos(a) * Math.Cos(e), Math.Sin(e), Math.Sin(a) * Math.Cos(e));
                reach[k] = 0.66 + 0.26 * Hash(seed, k, 13);
            }
            double low = -Math.Asin(Math.Max(0, Math.Min(1, from)));
            var points = new P3[up + 1, around + 1];
            var shade = new double[up + 1];
            for (int i = 0; i <= up; i++)
            {
                double e = low + (Math.PI / 2 - low) * i / up;
                shade[i] = 0.7 + 0.3 * Math.Min(1, i / (up * 0.4));
                for (int j = 0; j <= around; j++)
                {
                    double a = 2 * Math.PI * (j % around) / around, h = seed * 0.618;
                    var v = new P3(Math.Cos(a) * Math.Cos(e), Math.Sin(e), Math.Sin(a) * Math.Cos(e));
                    double r = 1 + lumpy * (0.6 * Math.Sin(2 * a + 7.1 * h) * Math.Cos(3 * e + 3.3 * h) + 0.4 * Math.Sin(3 * a + 2 * e + 11.7 * h) + 0.25 * Math.Sin(7 * a + 5 * e + 1.7 * h)) * Math.Cos(e);
                    for (int k = 0; k < joints; k++) { double d = P3.Dot(planes[k], v); if (d > 0.05) r = Math.Min(r, reach[k] / d); }
                    points[i, j] = f.P(v.X * r * radii.X, v.Y * r * radii.Y, v.Z * r * radii.Z);
                }
            }
            double proud = 0.02 + 0.03 * Math.Min(1, radii.Y);
            for (int i = 0; i < up; i++)
                for (int j = 0; j < around; j++)
                {
                    P3 a = points[i, j], b = points[i, j + 1], c = points[i + 1, j + 1], d = points[i + 1, j];
                    P3 out_ = (a + b + c + d) * 0.25 - middle, n = P3.Cross(c - a, d - b);
                    if (n.Length < 1e-9) n = P3.Cross(b - a, c - a);
                    n = n.Unit;
                    if (P3.Dot(n, out_) < 0) n = -n;
                    bool white = snowSurface != null && snow > 0 && n.Y > snowFrom && Broken(a.X + b.X, a.Z + b.Z, 1.1, seed) < 0.35 + snow * 0.75;
                    P3 lift = white ? P3.Up * proud : new P3(0, 0, 0);
                    if (smooth && !white)
                    {
                        Part part = Of(surface);
                        P3 N(P3 p) { P3 q = p - middle; return new P3(q.X / (radii.X * radii.X), q.Y / (radii.Y * radii.Y), q.Z / (radii.Z * radii.Z)).Unit; }
                        int p0 = part.Add(a, N(a), j, i, shade[i]), p1 = part.Add(b, N(b), j + 1, i, shade[i]), p2 = part.Add(c, N(c), j + 1, i + 1, shade[i + 1]), p3 = part.Add(d, N(d), j, i + 1, shade[i + 1]);
                        part.Face(p0, p1, p2, out_);
                        part.Face(p0, p2, p3, out_);
                    }
                    else Quad(white ? snowSurface : surface, a + lift, b + lift, c + lift, d + lift, out_, shade[i], shade[i + 1], j * 0.7, i * 0.7);
                }
        }

        // ---- the seeded chance everything is laid by (the same on every machine)

        public static double Hash(int a, int b, int seed)
        {
            unchecked
            {
                uint h = (uint)a * 0x8da6b343u ^ (uint)b * 0xd8163841u ^ (uint)seed * 0xcb1ab31fu;
                h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
                return (h & 0xffffff) / 16777216.0;
            }
        }

        /// <summary>Broken snow (0..1, even): patches about <paramref name="patch"/> m across with a ragged grain; snow lies where it is under the snow's amount.</summary>
        public static double Broken(double x, double z, double patch, int seed)
        {
            double slow = 0.5 + 0.62 * PlaceRelief.Noise(x / patch, z / patch, seed + 3);
            return Math.Max(0, Math.Min(1, 0.68 * slow + 0.32 * Hash((int)Math.Floor(x * 7), (int)Math.Floor(z * 7), seed)));
        }
    }
}
