using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// The head as the fit measures it (src/headfit.js headFitPoints, headFitMarks): the soft skull's points and normals (float32, the head group's frame), its texture coordinates on the
    /// photo atlas, and its radius. <see cref="Breadth"/> is face.js:870's cranium half-breadth (head radii): a helmet made to the game's head is widened to a broader one (render.js:2800).
    /// </summary>
    public sealed class FitHead
    {
        public readonly float[] Points, Normals, Uvs;
        public readonly int Count;
        public readonly bool Atlas;
        public readonly double Radius;
        public readonly double Breadth;

        public FitHead(float[] points, float[] normals, float[] uvs, int count, bool atlas, double radius)
        {
            Points = points;
            Normals = normals;
            Uvs = uvs;
            Count = count;
            Atlas = atlas;
            Radius = radius;
            double breadth = 0;
            for (int i = 0; i < count; i++)
                if (points[i * 3 + 1] > 0.15 * radius) breadth = Math.Max(breadth, Math.Abs(points[i * 3 + 2]) / radius);
            Breadth = breadth;
        }
    }

    /// <summary>What <see cref="HelmetFit"/> did to one group (a helmet, a head prop): headfit.js fitHeadgear's `done`.</summary>
    public sealed class FitResult
    {
        public double Lift, WidenX = 1, WidenZ = 1;
        public int Laid, Seen = -1;
        public double Eye, Brow;
        public double? Band, Brim;
        public bool Covers;
    }

    /// <summary>The fit of one man's head gear and head props to his head: for each of his pieces (in the order given), the affine matrix to apply to its baked positions in the head's frame, and its laid positions if the cloth was laid over the head.</summary>
    public sealed class ManFit
    {
        /// <summary>Per piece: a column-major 4x4 (the JS's order, axes not mirrored) from the baked head-frame position to the fitted one; null: the identity.</summary>
        public double[][] Adjust;
        /// <summary>Per piece: where its vertices are once the fit has laid them over the head (head frame, before <see cref="Adjust"/>'s mask step); null: not laid.</summary>
        public float[][] Laid, LaidNormals;
        /// <summary>Per piece: where its chin cords are laid on the head (<see cref="ChinCord"/>: a tied hat's cords and knot, a piece of their own, <see cref="ChinCord.CordOf"/>), and their normals; null: none.</summary>
        public float[][] CordLaid, CordNormals;
        public readonly List<string> Groups = new List<string>();
        public readonly List<FitResult> Results = new List<FitResult>();
        public readonly List<double> Widens = new List<double>();
        public double MaskScale = 1;
    }

    /// <summary>
    /// headfit.js fitHeadgear and render.js fitMasksToFace on the baked pieces of a man (slice G4-W2b): a worn piece is set at its worn height over the head's brows and made larger where the head would stand
    /// out through it (a rigid piece), or its cloth laid over the head (a soft one, a hanging coif); a war mask is drawn out clear of the face. The head is G5a's (<see cref="HeadGeometries"/>);
    /// the pieces are helmetbake.mjs's, which hold the JS group's position and scale (<see cref="HelmetPiece.Origin"/>, <see cref="HelmetPiece.Span"/>). A piece is the JS group moved by
    /// (lift up, x and z scaled about its own axis), so the fit is a matrix of the head's frame: T(lift) T(p0) diag(wx, 1, wz) T(-p0) of a baked position, p0 the group's own position.
    /// Held to the page's own fit by Tests/Golden/helmetfit.json (golden/helmetfit.mjs). No UnityEngine here.
    /// </summary>
    public static class HelmetFit
    {
        // headfit.js HEAD_FIT
        private const double AtlasEyeU = 0.0668, AtlasEyeRow = 0.44, AtlasBrowRow = 0.4;
        private const double DrawnEye = -0.06, DrawnEyeAcross = 0.36, DrawnBrow = 0.24;
        private const double Clearance = 0.17, SeatBand = 0.2, SeatEdge = 0.1, SeatCloth = 0.15;
        private const double NearFace = 0.3, VisorReach = 0.15, Under = 0.5, Closed = 0.3, Drop = 0.1, Rise = 0.35, Most = 1.35, Gap = 0.003, Slight = 0.002, Wall = 0.5, Crown = 0.6, Far = 0.4;
        // (a hat baked standing off the head and made to be pulled down on it: the Landsknecht's barett, whose band the page sets 0.65 head radii over the
        // head's centre, 2 cm clear of the skull all round, with the web's hair volume under it. Its band is seated on the brow itself (PulledSeat), not
        // 0.2 head radii above it as a band hat's, its crown over the skull and its brim down to the brow as the reference sheets' (aw-reference-images
        // armour/sheets/landsknechts-1); the eyes' clearance still holds it: it comes down 5 cm, past the 1 cm any other piece may drop)
        private static readonly HashSet<string> Pulled = new HashSet<string> { "barett" };
        private const double PulledDrop = 0.8, PulledSeat = 0.0;
        private const int Passes = 4;
        private const int ClothAround = 48, ClothUp = 24;
        private const double ClothReach = 0.6, ClothCentre = 0.1;
        private static readonly double[][] Views = { new[] { 1.0, 0, 0 }, new[] { 0.7, 0, 0.7 }, new[] { 0.7, 0, -0.7 }, new[] { 0.0, 0, 1 }, new[] { 0.0, 0, -1 }, new[] { 0.8, 0.6, 0 }, new[] { 0.8, -0.6, 0 } };

        private static readonly Dictionary<string, string> Kinds = BuildKinds();
        private static readonly HashSet<string> SoftKinds = new HashSet<string> { "katozukin", "bashlyk", "clothWrap", "headWrap", "hachimaki", "llautu", "turban", "beanie", "widowCap" };

        private static Dictionary<string, string> BuildKinds()
        {
            var kinds = new Dictionary<string, string>();
            foreach (string k in new[] { "shako", "topHat", "furHat", "loovuuz", "bork", "qingHat", "policeCap", "feltHat", "guanYuCap", "cuirassierHelm", "beanie", "turban", "mingHat", "jingasa", "kasa", "widowCap", "cap", "hat", "boonie", "hachimaki", "llautu", "featherBand", "barett" }) kinds[k] = "band";
            foreach (string k in new[] { "kettleHat", "morion", "cabasset", "potHelmet", "kabuto", "mingHelm", "qingHelm", "hanHelm", "steppeHelm", "pagodaHelm", "ayyubidHelm", "chichak", "spangenhelm", "ridgeHelm", "montefortino", "galea", "arenaHelm", "opsHelmet", "riotHelmet", "headguard", "bascinet" }) kinds[k] = "edge";
            foreach (string k in new[] { "katozukin", "bashlyk", "clothWrap", "headWrap" }) kinds[k] = "cloth";
            return kinds;
        }

        private static double Seat(string type) => type == "band" ? SeatBand : type == "edge" ? SeatEdge : type == "cloth" ? SeatCloth : double.NaN;

        /// <summary>JS Math.round: half up.</summary>
        private static int Round(double x) => (int)Math.Floor(x + 0.5);

        // ---- a group being fitted: its baked pieces, the JS group's state

        private sealed class Group
        {
            public HelmetPiece[] Pieces;
            public int[][] Front;
            public string Kind;
            public double[] Origin;
            public double Lift, Fx = 1, Fz = 1, Widen = 1;
            public float[][] Laid;
            public float[][] LaidNormals;
            public bool Soft;

            public double Wx => Fx;
            public double Wz => Widen * Fz;

            /// <summary>The group's matrix of the head's frame for the baked positions (translation, then the diagonal, about the group's origin).</summary>
            public void Position(double x, double y, double z, out double ox, out double oy, out double oz)
            {
                ox = Origin[0] + Wx * (x - Origin[0]);
                oy = y + Lift;
                oz = Origin[2] + Wz * (z - Origin[2]);
            }
        }

        private static int[] FrontTriangles(HelmetPiece piece)
        {
            // (the baked double-sided pieces hold each triangle twice, the back copy with the vertex colour's alpha 255: the page's mesh has it once)
            var list = new List<int>();
            for (int t = 0; t + 2 < piece.Indices.Length; t += 3)
                if (piece.Rgba[piece.Indices[t] * 4 + 3] != 255) list.Add(t);
            return list.ToArray();
        }

        private static Group GroupOf(HelmetPiece[] pieces, string kind, double widen)
        {
            var group = new Group { Pieces = pieces, Front = new int[pieces.Length][], Kind = kind, Widen = widen, Soft = SoftKinds.Contains(kind), Laid = new float[pieces.Length][], LaidNormals = new float[pieces.Length][] };
            group.Origin = new double[] { pieces[0].Origin[0], pieces[0].Origin[1], pieces[0].Origin[2] };
            for (int i = 0; i < pieces.Length; i++) group.Front[i] = FrontTriangles(pieces[i]);
            return group;
        }

        /// <summary>The group's triangles in the head's frame under its current state (headtuck.js headTuckTriangles; a hanging piece is left out), as a grid, or null.</summary>
        private static HeadTuck.Grid GridOf(Group g)
        {
            int count = 0;
            for (int i = 0; i < g.Pieces.Length; i++) if (!g.Pieces[i].Hangs && !g.Pieces[i].Instanced) count += g.Front[i].Length;
            if (count == 0) return null;
            var tris = new double[count * 9];
            int at = 0;
            for (int i = 0; i < g.Pieces.Length; i++)
            {
                HelmetPiece piece = g.Pieces[i];
                if (piece.Hangs || piece.Instanced) continue;
                foreach (int t in g.Front[i])
                    for (int c = 0; c < 3; c++)
                    {
                        int v = piece.Indices[t + c] * 3;
                        g.Position(piece.Exact[v], piece.Exact[v + 1], piece.Exact[v + 2], out tris[at], out tris[at + 1], out tris[at + 2]);
                        at += 3;
                    }
            }
            return HeadTuck.BuildGrid(tris, tris.Length);
        }

        // ---- the head's marks and column

        private struct Marks { public double[] Eye, Brow; }

        private static Marks MarksOf(FitHead head, double r, float[] points, float[] pointsNormals)
        {
            if (!head.Atlas)
            {
                double Front(double y)
                {
                    double x = 0;
                    for (int i = 0; i < head.Count; i++)
                        if (Math.Abs(points[i * 3 + 1] - y) < 0.05 * r && Math.Abs(Math.Abs(points[i * 3 + 2]) - DrawnEyeAcross * r) < 0.08 * r) x = Math.Max(x, points[i * 3]);
                    return x;
                }
                return new Marks { Eye = new[] { Front(DrawnEye * r), DrawnEye * r, DrawnEyeAcross * r }, Brow = new[] { Front(DrawnBrow * r), DrawnBrow * r, DrawnEyeAcross * r } };
            }
            double[] Nearest(double row)
            {
                int best = -1;
                double distance = double.PositiveInfinity;
                for (int i = 0; i < head.Count; i++)
                {
                    double a = Math.Abs(head.Uvs[i * 2] - 0.5) - AtlasEyeU, b = 1 - head.Uvs[i * 2 + 1] - row;
                    double d = Math.Sqrt(a * a + b * b);
                    if (d < distance) { distance = d; best = i; }
                }
                return new double[] { points[best * 3], points[best * 3 + 1], Math.Abs(points[best * 3 + 2]) };
            }
            return new Marks { Eye = Nearest(AtlasEyeRow), Brow = Nearest(AtlasBrowRow) };
        }

        private struct Column { public double? Band, Brim; public bool Covers; }

        private static double RayAhead(double y, double z, double[] tris, int t)
        {
            double ay = tris[t + 1], az = tris[t + 2];
            double by = tris[t + 4] - ay, bz = tris[t + 5] - az;
            double cy = tris[t + 7] - ay, cz = tris[t + 8] - az;
            double det = by * cz - bz * cy;
            if (Math.Abs(det) < 1e-14) return double.PositiveInfinity;
            double py = y - ay, pz = z - az;
            double u = (py * cz - pz * cy) / det;
            double v = (by * pz - bz * py) / det;
            if (u < 0 || v < 0 || u + v > 1) return double.PositiveInfinity;
            double x = tris[t] + u * (tris[t + 3] - tris[t]) + v * (tris[t + 6] - tris[t]);
            return x >= 0 ? x : double.PositiveInfinity;
        }

        private struct Met { public double Y, Hit; public bool OnFace, Close; }

        private static Column ColumnOf(HeadTuck.Grid grid, FitHead head, float[] points, Marks marks, double r, bool soft)
        {
            double[] tris = grid.Tris;
            double step = 0.01 * r;
            double eye = marks.Eye[1];
            double from = eye - (soft ? 0 : Under) * r;
            double to = eye + 1.4 * r;
            double? band = null, brim = null;
            bool atEye = false, under = false;
            foreach (int side in new[] { 1, -1 })
            {
                double z = side * marks.Eye[2];
                var front = new Dictionary<int, double>();
                for (int i = 0; i < head.Count; i++)
                {
                    double y = points[i * 3 + 1];
                    if (Math.Abs(points[i * 3 + 2] - z) > 0.06 * r || y < from - step || y > to + step) continue;
                    int row = Round(y / step);
                    front[row] = front.TryGetValue(row, out double had) ? Math.Max(had, points[i * 3]) : points[i * 3];
                }
                double? Near(int row)
                {
                    if (front.TryGetValue(row, out double a)) return a;
                    if (front.TryGetValue(row - 1, out double b)) return b;
                    if (front.TryGetValue(row + 1, out double c)) return c;
                    return null;
                }
                var spanning = new List<int>();
                for (int t = 0; t < grid.Length; t += 9)
                {
                    if (Math.Min(tris[t + 2], Math.Min(tris[t + 5], tris[t + 8])) <= z && Math.Max(tris[t + 2], Math.Max(tris[t + 5], tris[t + 8])) >= z && Math.Max(tris[t], Math.Max(tris[t + 3], tris[t + 6])) > 0) spanning.Add(t);
                }
                var met = new List<Met>();
                for (double y = from; y <= to; y += step)
                {
                    double? ahead = Near(Round(y / step));
                    double hit = double.PositiveInfinity;
                    if (ahead.HasValue)
                    {
                        foreach (int t in spanning)
                        {
                            if (Math.Min(tris[t + 1], Math.Min(tris[t + 4], tris[t + 7])) > y || Math.Max(tris[t + 1], Math.Max(tris[t + 4], tris[t + 7])) < y) continue;
                            double along = RayAhead(y, z, tris, t);
                            if (along >= ahead.Value - HeadTuck.Reach) hit = Math.Min(hit, along);
                        }
                        if (hit > ahead.Value + 2.5 * r) hit = double.PositiveInfinity;
                    }
                    double a = ahead ?? 0;
                    met.Add(new Met { Y = y, Hit = hit, OnFace = hit <= a + NearFace * r, Close = hit <= a + VisorReach * r });
                }
                int first = met.FindIndex(m => m.Y >= eye - step / 2);
                int at = -1;
                for (int k = 0; k < met.Count; k++) if (k >= first && met[k].OnFace && met[k].Hit < double.PositiveInfinity) { at = k; break; }
                if (at < 0) for (int k = 0; k < met.Count; k++) if (k >= first && met[k].Hit < double.PositiveInfinity) { at = k; break; }
                if (at < 0) continue;
                if (met[at].OnFace) band = band == null ? met[at].Y : Math.Min(band.Value, met[at].Y);
                int low = at;
                while (low > 0 && met[low - 1].Hit < double.PositiveInfinity) low--;
                brim = brim == null ? met[low].Y : Math.Min(brim.Value, met[low].Y);
                if (first >= 0 && met[first].Close) atEye = true;
                foreach (Met m in met) if (m.Y <= eye - Closed * r && m.Close) { under = true; break; }
            }
            return new Column { Band = band, Brim = brim, Covers = atEye && under };
        }

        private struct Seen { public double[] P, N, Surface; public double Depth; }

        private static List<Seen> SeenOf(HeadTuck.Grid grid, FitHead head, float[] points, float[] normals)
        {
            var seen = new List<Seen>();
            var near = new HashSet<int>();
            var blocked = new HashSet<int>();
            var o = new double[3];
            for (int i = 0; i < head.Count; i++)
            {
                double[] p = { points[i * 3], points[i * 3 + 1], points[i * 3 + 2] };
                double[] n = { normals[i * 3], normals[i * 3 + 1], normals[i * 3 + 2] };
                double depth = HeadTuck.Nearest(grid, p, new[] { -n[0], -n[1], -n[2] }, near, HeadTuck.Reach, 0, HeadTuck.Facing);
                if (depth > HeadTuck.Reach || depth < Slight) continue;
                var under = new double[3];
                for (int k = 0; k < 3; k++) under[k] = p[k] - n[k] * (depth + HeadTuck.Margin);
                bool visible = false;
                foreach (double[] v in Views)
                {
                    if (v[0] * n[0] + v[1] * n[1] + v[2] * n[2] < 0.2) continue;
                    double length = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
                    var d = new[] { v[0] / length, v[1] / length, v[2] / length };
                    for (int k = 0; k < 3; k++) o[k] = under[k] + d[k] * 0.0005;
                    if (!HeadTuck.Blocked(grid, o, d, Far, blocked)) { visible = true; break; }
                }
                if (visible) seen.Add(new Seen { P = p, N = n, Surface = new[] { p[0] - n[0] * depth, p[1] - n[1] * depth, p[2] - n[2] * depth }, Depth = depth });
            }
            return seen;
        }

        // ---- headfit.js fitHeadgear

        private static FitResult FitGroup(FitHead head, Group g, double r)
        {
            HeadTuck.Grid grid = GridOf(g);
            if (grid == null) return null;
            // headFitPoints: the skull's points and normals (the normals unit, float32)
            float[] points = head.Points;
            var normals = new float[head.Count * 3];
            for (int i = 0; i < head.Count; i++)
            {
                double x = head.Normals[i * 3], y = head.Normals[i * 3 + 1], z = head.Normals[i * 3 + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                normals[i * 3] = (float)(x / length); normals[i * 3 + 1] = (float)(y / length); normals[i * 3 + 2] = (float)(z / length);
            }
            Marks marks = MarksOf(head, r, points, normals);
            var done = new FitResult();
            // 1. the seat
            Column column = ColumnOf(grid, head, points, marks, r, g.Soft);
            done.Eye = marks.Eye[1] / r;
            done.Brow = marks.Brow[1] / r;
            done.Band = column.Band == null ? (double?)null : column.Band.Value / r;
            done.Brim = column.Brim == null ? (double?)null : column.Brim.Value / r;
            done.Covers = column.Covers;
            if (!column.Covers && column.Brim != null)
            {
                Kinds.TryGetValue(g.Kind, out string type);
                double seat = type == null ? double.NaN : Pulled.Contains(g.Kind) ? PulledSeat : Seat(type);
                double clear = marks.Eye[1] + Clearance * r - column.Brim.Value;
                double lift = Math.Max(0, clear);
                if (!double.IsNaN(seat) && column.Band != null) lift = Math.Max(marks.Brow[1] + seat * r - column.Band.Value, clear);
                lift = Math.Min(Rise * r, Math.Max(-(Pulled.Contains(g.Kind) ? PulledDrop : Drop) * r, lift));
                if (Math.Abs(lift) > 1e-4)
                {
                    g.Lift += lift;
                    done.Lift = lift;
                    grid = GridOf(g);
                }
            }
            // 2. the size, or the cloth's lie
            if (g.Soft)
            {
                done.Laid = Lay(head, g, points, r, false);
                done.Lift = g.Lift;
                done.WidenX = g.Fx; done.WidenZ = g.Fz;
                return done;
            }
            double beforeCount = double.PositiveInfinity, beforeDeepest = double.PositiveInfinity;
            Action undo = null;
            var look = new HashSet<int>();
            for (int pass = 0; pass <= Passes && grid != null; pass++)
            {
                List<Seen> seen = SeenOf(grid, head, points, normals);
                double deepest = 0;
                foreach (Seen s in seen) deepest = Math.Max(deepest, s.Depth);
                if (pass > 0 && seen.Count >= beforeCount && deepest >= beforeDeepest)
                {
                    undo();
                    break;
                }
                beforeCount = seen.Count; beforeDeepest = deepest;
                done.Seen = seen.Count;
                if (seen.Count == 0 || pass == Passes) break;
                double wantX = 1, wantZ = 1, wantUp = 0;
                foreach (Seen s in seen)
                {
                    if (s.N[1] > Crown)
                    {
                        wantUp = Math.Max(wantUp, s.Depth / s.N[1] + Gap);
                        continue;
                    }
                    double to = Math.Sqrt(s.P[0] * s.P[0] + s.P[2] * s.P[2]) + Gap;
                    double den = Math.Max(1e-6, to - Gap);
                    var bearing = new[] { s.P[0] / den, 0, s.P[2] / den };
                    double wall = HeadTuck.Nearest(grid, new[] { 0, s.P[1], 0 }, bearing, look, to + Wall * r, Math.Max(0, to - HeadTuck.Reach), HeadTuck.Facing);
                    double from = wall < double.PositiveInfinity ? wall : Math.Sqrt(s.Surface[0] * s.Surface[0] + s.Surface[2] * s.Surface[2]);
                    if (from < 1e-4 || to <= from) continue;
                    double share = to / from;
                    double flat = Math.Sqrt(s.P[0] * s.P[0] + s.P[2] * s.P[2]);
                    if (Math.Abs(s.P[0]) >= 0.5 * flat) wantX = Math.Max(wantX, share);
                    if (Math.Abs(s.P[2]) >= 0.5 * flat) wantZ = Math.Max(wantZ, share);
                }
                double wasX = done.WidenX, wasZ = done.WidenZ, wasLift = done.Lift, wasFx = g.Fx, wasFz = g.Fz, wasY = g.Lift;
                double nextX = Math.Min(Most, done.WidenX * wantX);
                double nextZ = Math.Min(Most, done.WidenZ * wantZ);
                double up = Math.Max(0, Math.Min(wantUp, Rise * r - done.Lift));
                if (nextX == done.WidenX && nextZ == done.WidenZ && up < 1e-5) break;
                g.Fx *= nextX / done.WidenX;
                g.Fz *= nextZ / done.WidenZ;
                g.Lift += up;
                done.WidenX = nextX; done.WidenZ = nextZ;
                done.Lift += up;
                undo = () =>
                {
                    g.Fx = wasFx; g.Fz = wasFz; g.Lift = wasY;
                    done.WidenX = wasX; done.WidenZ = wasZ; done.Lift = wasLift;
                };
                grid = GridOf(g);
            }
            done.Laid = Lay(head, g, points, r, true);
            return done;
        }

        // ---- headfit.js layHeadgear

        private static int ClothCell(double x, double y, double z)
        {
            int around = (int)Math.Floor((((Math.Atan2(z, x) / (Math.PI * 2)) + 1) % 1) * ClothAround);
            int up = Math.Min(ClothUp - 1, (int)Math.Floor(((Math.Atan2(y, Math.Sqrt(x * x + z * z)) / Math.PI) + 0.5) * ClothUp));
            return up * ClothAround + around;
        }

        /// <summary>A soft piece (or a rigid one's hanging pieces) laid over the head: every point within the cloth's reach inside the head's outline is laid out onto it, HEAD_FIT.gap over it. Returns how many points moved.</summary>
        private static int Lay(FitHead head, Group g, float[] points, double r, bool onlyHangs)
        {
            double cy = ClothCentre * r;
            var outline = new float[ClothAround * ClothUp];
            for (int i = 0; i < head.Count; i++)
            {
                double x = points[i * 3], y = points[i * 3 + 1] - cy, z = points[i * 3 + 2];
                int at = ClothCell(x, y, z);
                outline[at] = (float)Math.Max(outline[at], Math.Sqrt(x * x + y * y + z * z));
            }
            var wide = new float[outline.Length];
            for (int at = 0; at < outline.Length; at++)
            {
                int up = at / ClothAround, around = at % ClothAround;
                float most = 0;
                for (int du = -1; du <= 1; du++)
                    for (int da = -1; da <= 1; da++)
                    {
                        int u = up + du;
                        if (u < 0 || u >= ClothUp) continue;
                        most = Math.Max(most, outline[u * ClothAround + ((around + da + ClothAround) % ClothAround)]);
                    }
                wide[at] = most;
            }
            int moved = 0;
            for (int i = 0; i < g.Pieces.Length; i++)
            {
                HelmetPiece piece = g.Pieces[i];
                if (onlyHangs && !piece.Hangs) continue;
                int n = piece.Vertices;
                float[] positions = null;
                for (int v = 0; v < n; v++)
                {
                    g.Position(piece.Exact[v * 3], piece.Exact[v * 3 + 1], piece.Exact[v * 3 + 2], out double x, out double y, out double z);
                    y -= cy;
                    double length = Math.Sqrt(x * x + y * y + z * z);
                    double reach = wide[ClothCell(x, y, z)];
                    if (reach == 0 || length >= reach + Gap || length < reach - ClothReach * r || length < 1e-6) continue;
                    double k = (reach + Gap) / length;
                    if (positions == null) positions = CurrentPositions(g, piece);
                    positions[v * 3] = (float)(x * k);
                    positions[v * 3 + 1] = (float)(y * k + cy);
                    positions[v * 3 + 2] = (float)(z * k);
                    if (piece.Rgba[v * 4 + 3] != 255) moved++; // (a double-sided piece holds each point twice; the page's mesh once)
                }
                if (positions != null) g.Laid[i] = positions;
            }
            return moved;
        }

        private static float[] CurrentPositions(Group g, HelmetPiece piece)
        {
            var positions = new float[piece.Vertices * 3];
            for (int v = 0; v < piece.Vertices; v++)
            {
                g.Position(piece.Exact[v * 3], piece.Exact[v * 3 + 1], piece.Exact[v * 3 + 2], out double x, out double y, out double z);
                positions[v * 3] = (float)x; positions[v * 3 + 1] = (float)y; positions[v * 3 + 2] = (float)z;
            }
            return positions;
        }

        // ---- render.js fitMasksToFace

        private const double MaskBand = 0.01, MaskAcross = 0.35, MaskClear = 0.03;

        /// <summary>The scale the war mask (and the pieces on it) is made larger by in x, to stand clear of the face; 1 where the face is already behind it.</summary>
        private static double MaskScaleOf(FitHead head, Group g)
        {
            var mask = new Dictionary<int, double>();
            for (int i = 0; i < g.Pieces.Length; i++)
            {
                HelmetPiece piece = g.Pieces[i];
                if (!piece.WarMask) continue;
                for (int v = 0; v < piece.Vertices; v++)
                {
                    g.Position(piece.Exact[v * 3], piece.Exact[v * 3 + 1], piece.Exact[v * 3 + 2], out double x, out double y, out double z);
                    Row(mask, x, y, z);
                }
            }
            if (mask.Count == 0) return 1;
            var face = new Dictionary<int, double>();
            for (int v = 0; v < head.Count; v++) Row(face, head.Points[v * 3], head.Points[v * 3 + 1], head.Points[v * 3 + 2]);
            double scale = 1;
            foreach (KeyValuePair<int, double> row in mask)
            {
                double front = row.Value;
                if (!(front > 0)) continue;
                if (!face.TryGetValue(row.Key, out double behind) || double.IsInfinity(behind) || double.IsNaN(behind)) continue;
                scale = Math.Max(scale, (behind + MaskClear * front) / front);
            }
            return scale;
        }

        private static void Row(Dictionary<int, double> rows, double x, double y, double z)
        {
            int band = Round(y / MaskBand);
            if (Math.Abs(z) > MaskAcross * Math.Max(0.01, Math.Abs(x)) + MaskAcross * 0.05) return;
            rows[band] = rows.TryGetValue(band, out double had) ? Math.Max(had, x) : x;
        }

        // ---- the man

        private static double[] Identity() => new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };

        /// <summary>The fit's matrix of a group's pieces: T(lift) T(p0) diag(wx, 1, wz) T(-p0) in the head's frame (column-major).</summary>
        private static double[] FitMatrix(Group g)
        {
            double[] m = Identity();
            m[0] = g.Wx; m[10] = g.Wz;
            m[12] = g.Origin[0] * (1 - g.Wx);
            m[13] = g.Lift;
            m[14] = g.Origin[2] * (1 - g.Wz);
            return m;
        }

        /// <summary>The matrix, in the head's frame, of render.js fitMasksToFace's scaling of one mask object (its x axis <paramref name="axis"/>, its position <paramref name="point"/>, both in the group's frame): M = G A G^-1, G the group's matrix.</summary>
        private static double[] MaskMatrix(Group g, double s, float[] point, float[] axis)
        {
            // the group's matrix G = T(t) diag(sg): t its position with the lift, sg its scale (the span, and the fit's widening)
            double[] sg = { g.Pieces[0].Span[0] * g.Wx, g.Pieces[0].Span[1], g.Pieces[0].Span[2] * g.Wz };
            double[] t = { g.Origin[0], g.Origin[1] + g.Lift, g.Origin[2] };
            double ax = axis[0], ay = axis[1], az = axis[2];
            double[] a = { ax, ay, az };
            // A v = L v + c: L = I + (s - 1) a a^T; c = (s - 1) ((Px, 0, 0) - a (a . P))
            double aDotP = ax * point[0] + ay * point[1] + az * point[2];
            double[] c = { (s - 1) * (point[0] - ax * aDotP), (s - 1) * (0 - ay * aDotP), (s - 1) * (0 - az * aDotP) };
            var l = new double[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) l[i, j] = (i == j ? 1 : 0) + (s - 1) * a[i] * a[j];
            // the head's frame: v' = (Sg L Sg^-1) (v - t) + Sg c + t
            var lin = new double[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) lin[i, j] = sg[i] * l[i, j] / sg[j];
            double[] m = Identity();
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) m[j * 4 + i] = lin[i, j];
                double translate = sg[i] * c[i] + t[i];
                for (int j = 0; j < 3; j++) translate -= lin[i, j] * t[j];
                m[12 + i] = translate;
            }
            return m;
        }

        /// <summary>a, then b applied first: the column-major product a * b.</summary>
        public static double[] Multiply(double[] a, double[] b) => Multiply(a, b, new double[16]);

        /// <summary>The same into <paramref name="m"/> (16 long, not <paramref name="a"/> nor <paramref name="b"/>), returned.</summary>
        public static double[] Multiply(double[] a, double[] b, double[] m)
        {
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 4; r++)
                {
                    double sum = 0;
                    for (int k = 0; k < 4; k++) sum += a[k * 4 + r] * b[c * 4 + k];
                    m[c * 4 + r] = sum;
                }
            return m;
        }

        /// <summary>Fit a man's head gear and head props (the pieces of <paramref name="file"/> at <paramref name="pieces"/>, those anchored to the head) to his head: render.js:2796-2829.</summary>
        public static ManFit Of(HelmetMeshFile file, int[] pieces, FitHead head)
        {
            var fit = new ManFit { Adjust = new double[pieces.Length][], Laid = new float[pieces.Length][], LaidNormals = new float[pieces.Length][] };
            var order = new List<string>();
            var byGroup = new Dictionary<string, List<int>>();
            for (int k = 0; k < pieces.Length; k++)
            {
                HelmetPiece p = file.Pieces[pieces[k]];
                if (p.Anchor != HelmetMeshFile.AnchorHead) continue;
                if (!byGroup.TryGetValue(p.Group, out List<int> list)) { byGroup[p.Group] = list = new List<int>(); order.Add(p.Group); }
                list.Add(k);
            }
            double r = head.Radius;
            foreach (string name in order)
            {
                List<int> slots = byGroup[name];
                var members = new HelmetPiece[slots.Count];
                for (int i = 0; i < members.Length; i++) members[i] = file.Pieces[pieces[slots[i]]];
                bool helmet = name == "headgear";
                double widen = helmet && members[0].Fitted && head.Breadth > members[0].Breadth ? head.Breadth / members[0].Breadth : 1;
                Group g = GroupOf(members, members[0].FitKind, widen);
                // (a cage stands clear of the head all round and is locked on it: it is not lifted off the eyes nor drawn in, as a hat is)
                FitResult done = members[0].FitKind == "branks" ? new FitResult() : FitGroup(head, g, r);
                fit.Groups.Add(name);
                fit.Results.Add(done);
                fit.Widens.Add(widen);
                // the page's group scale z already carries the widening: a piece not fitted at all (no triangles) is still that wide
                double maskScale = helmet ? MaskScaleOf(head, g) : 1;
                if (helmet) fit.MaskScale = maskScale;
                double[] fitMatrix = FitMatrix(g);
                for (int i = 0; i < members.Length; i++)
                {
                    HelmetPiece p = members[i];
                    double[] m = fitMatrix;
                    if (g.Laid[i] != null)
                    {
                        fit.Laid[slots[i]] = g.Laid[i];
                        fit.LaidNormals[slots[i]] = NormalsOf(p, g);
                        m = Identity();
                    }
                    if (maskScale > 1 && (p.WarMask || p.MaskPiece)) m = Multiply(MaskMatrix(g, maskScale, p.MaskPoint, p.MaskAxis), m);
                    fit.Adjust[slots[i]] = m;
                    // (a tied hat's cords: from where the hat's fit puts their top, laid on the head)
                    p.Read();
                    HelmetPiece cord = ChinCord.CordOf(p);
                    if (cord != null) Tie(fit, slots[i], cord, g, head);
                }
            }
            return fit;
        }

        /// <summary>
        /// Only the chin cords of a man's tied hats laid on his head, his hats left as baked (a crowd's template, its hats not fitted: <see cref="ChinCord"/> alone, a few
        /// milliseconds, no seat nor size). Null when none of the pieces has cords.
        /// </summary>
        public static ManFit Cords(HelmetMeshFile file, int[] pieces, FitHead head)
        {
            ManFit fit = null;
            for (int k = 0; k < pieces.Length; k++)
            {
                HelmetPiece p = file.Pieces[pieces[k]];
                if (p.Anchor != HelmetMeshFile.AnchorHead || !ChinCord.Tied.Contains(p.FitKind)) continue;
                p.Read();
                HelmetPiece cord = ChinCord.CordOf(p);
                if (cord == null) continue;
                fit ??= new ManFit { Adjust = new double[pieces.Length][], Laid = new float[pieces.Length][], LaidNormals = new float[pieces.Length][] };
                Tie(fit, k, cord, null, head);
            }
            return fit;
        }

        /// <summary>Lay one piece's chin cords on the head into the fit's slot: their points where the hat's group puts them (<paramref name="g"/>; null: as baked), then <see cref="ChinCord.Lay"/>.</summary>
        private static void Tie(ManFit fit, int slot, HelmetPiece cord, Group g, FitHead head)
        {
            if (!Laid(cord, g, head, out float[] laid, out float[] normals)) return;
            fit.CordLaid ??= new float[fit.Adjust.Length][];
            fit.CordNormals ??= new float[fit.Adjust.Length][];
            fit.CordLaid[slot] = laid;
            fit.CordNormals[slot] = normals;
        }

        /// <summary>
        /// A cord piece (a hat's cut out, <see cref="ChinCord.Split"/>, or one made, <see cref="ChinCord.Make"/>) laid on a man's head in the head's frame: once a lead, or
        /// once a crowd template on its coarse head (its points divided by the template's ratio, as <see cref="Cords"/>'s caller does), the laid mesh drawn on the head's
        /// matrix. False: no knot place found under the chin (nothing laid; draw no cord).
        /// </summary>
        public static bool Cord(HelmetPiece cord, FitHead head, out float[] laid, out float[] normals) => Laid(cord, null, head, out laid, out normals);

        private static bool Laid(HelmetPiece cord, Group g, FitHead head, out float[] laid, out float[] normals)
        {
            laid = normals = null;
            double r = head.Radius;
            ChinCord.Parts parts = ChinCord.Of(cord, r);
            if (!parts.Any) return false;
            int n = cord.Vertices;
            laid = new float[n * 3];
            normals = new float[n * 3];
            double[] exact = cord.Exact;
            for (int v = 0; v < n; v++)
            {
                double x = exact[v * 3], y = exact[v * 3 + 1], z = exact[v * 3 + 2];
                double nx = cord.Normals[v * 3], ny = cord.Normals[v * 3 + 1], nz = cord.Normals[v * 3 + 2];
                if (g != null) { g.Position(x, y, z, out x, out y, out z); nx /= g.Wx; nz /= g.Wz; }
                laid[v * 3] = (float)x; laid[v * 3 + 1] = (float)y; laid[v * 3 + 2] = (float)z;
                double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (length == 0) length = 1;
                normals[v * 3] = (float)(nx / length); normals[v * 3 + 1] = (float)(ny / length); normals[v * 3 + 2] = (float)(nz / length);
            }
            var headNormals = new float[head.Count * 3];
            for (int i = 0; i < head.Count; i++)
            {
                double x = head.Normals[i * 3], y = head.Normals[i * 3 + 1], z = head.Normals[i * 3 + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                headNormals[i * 3] = (float)(x / length); headNormals[i * 3 + 1] = (float)(y / length); headNormals[i * 3 + 2] = (float)(z / length);
            }
            if (ChinCord.Lay(head, head.Points, headNormals, r, parts, cord, laid, normals) == 0) { laid = normals = null; return false; }
            return true;
        }

        /// <summary>The baked normals of a laid piece turned by the fit's scaling (the page leaves a laid vertex's normal as it was and turns it with the mesh).</summary>
        private static float[] NormalsOf(HelmetPiece piece, Group g)
        {
            var normals = new float[piece.Vertices * 3];
            for (int v = 0; v < piece.Vertices; v++)
            {
                double x = piece.Normals[v * 3] / g.Wx, y = piece.Normals[v * 3 + 1], z = piece.Normals[v * 3 + 2] / g.Wz;
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                normals[v * 3] = (float)(x / length); normals[v * 3 + 1] = (float)(y / length); normals[v * 3 + 2] = (float)(z / length);
            }
            return normals;
        }
    }
}
