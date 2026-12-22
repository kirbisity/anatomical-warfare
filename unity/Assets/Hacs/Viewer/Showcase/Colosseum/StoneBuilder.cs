using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// A mesh in the making (slice C1): quads and fans added with the way each faces given, so the winding is made right here and not by the caller; the texture laid
    /// by the metre (u along the wall, v up it); a vertex colour for the weathering (rgb a grey, a free). Flat faces: every quad has its own corners.
    /// </summary>
    public sealed class StoneBuilder
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color32> Colours = new List<Color32>();
        public readonly List<int> Indices = new List<int>();
        /// <summary>Metres of wall a tile of the texture covers.</summary>
        public float Tile = 2.5f;

        public int Triangles => Indices.Count / 3;

        private int Add(Vector3 p, Vector3 n, Vector2 uv, Color32 c)
        {
            Positions.Add(p); Normals.Add(n); Uvs.Add(uv); Colours.Add(c);
            return Positions.Count - 1;
        }

        /// <summary>A triangle facing <paramref name="facing"/> (Unity's front face is clockwise: the corners are put in that order whatever order they came in).</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Color32 shade)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            bool swap = Vector3.Dot(n, facing) < 0f;
            if (swap) n = -n;
            int i = Add(a, n, ua / Tile, shade), j = Add(b, n, ub / Tile, shade), k = Add(c, n, uc / Tile, shade);
            Indices.Add(i);
            if (swap) { Indices.Add(k); Indices.Add(j); } else { Indices.Add(j); Indices.Add(k); }
        }

        /// <summary>(live4) <see cref="Triangle(Vector3, Vector3, Vector3, Vector3, Vector2, Vector2, Vector2, Color32)"/> with a shade at each corner.</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Color32 sa, Color32 sb, Color32 sc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            bool swap = Vector3.Dot(n, facing) < 0f;
            if (swap) n = -n;
            int i = Add(a, n, ua / Tile, sa), j = Add(b, n, ub / Tile, sb), k = Add(c, n, uc / Tile, sc);
            Indices.Add(i);
            if (swap) { Indices.Add(k); Indices.Add(j); } else { Indices.Add(j); Indices.Add(k); }
        }

        /// <summary>(live11) A triangle with a normal at each corner (a rounded shape's smooth shading: a rock, a snow mound, a pine's pad), wound to face the normals' mean.</summary>
        public void SmoothTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc, Color32 shade)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            bool swap = Vector3.Dot(n, na + nb + nc) < 0f;
            int i = Add(a, na, ua / Tile, shade), j = Add(b, nb, ub / Tile, shade), k = Add(c, nc, uc / Tile, shade);
            Indices.Add(i);
            if (swap) { Indices.Add(k); Indices.Add(j); } else { Indices.Add(j); Indices.Add(k); }
        }

        /// <summary>(live4) A quad with a shade at each corner.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color32 sa, Color32 sb, Color32 sc, Color32 sd)
        {
            Triangle(a, b, c, facing, ua, ub, uc, sa, sb, sc);
            Triangle(a, c, d, facing, ua, uc, ud, sa, sc, sd);
        }

        /// <summary>A quad a, b, c, d round its edge, facing <paramref name="facing"/>; its uv in metres.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color32 shade)
        {
            Triangle(a, b, c, facing, ua, ub, uc, shade);
            Triangle(a, c, d, facing, ua, uc, ud, shade);
        }

        public static Color32 Grey(float value, float alpha = 1f)
        {
            byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
            return new Color32(v, v, v, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = Positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Positions);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colours);
            mesh.SetTriangles(Indices, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>One point of a ring's section: the ellipse's share it stands at, how far out of that line (m, level, along the ellipse's normal), and its height.</summary>
    public struct RingPoint
    {
        public float S, Out, Y;
        public RingPoint(float s, float y, float outward = 0f) { S = s; Y = y; Out = outward; }
    }

    /// <summary>The amphitheatre's shapes on a <see cref="StoneBuilder"/>: rings swept round the ellipse, and walls drawn flat (x along the wall, y up, z toward the sand) and bent to it.</summary>
    public sealed class RingShapes
    {
        private readonly ColosseumPlan _plan;
        private readonly Dictionary<int, EllipsePath> _paths = new Dictionary<int, EllipsePath>();

        public RingShapes(ColosseumPlan plan) { _plan = plan; }

        public EllipsePath Path(float s)
        {
            int key = Mathf.RoundToInt(s * 1000f);
            if (!_paths.TryGetValue(key, out EllipsePath path)) _paths[key] = path = new EllipsePath(s * _plan.Rx, s * _plan.Rz);
            return path;
        }

        public Vector3 Point(RingPoint p, float t) => _plan.At(p.S, t, p.Y) + _plan.Out(p.S, t) * p.Out;

        /// <summary>
        /// A section swept round the ellipse from angle t0 to t1 in <paramref name="steps"/>: each stretch of the section a band of flat quads, facing the sand and the sky
        /// (<paramref name="facing"/>: x toward the sand, y up; the default suits everything seen from the arena) or as given. A <paramref name="moulded"/> section is a moulding's
        /// outline drawn from its foot to its top with the stone behind it: each stretch faces away from the stone, so a cornice's soffit faces down (facing the sky it was
        /// culled from below and the sky showed through as a line). <paramref name="shade"/> gives each point's grey from its place.
        /// </summary>
        public void Sweep(StoneBuilder b, IList<RingPoint> section, float t0 = 0f, float t1 = Mathf.PI * 2f, int steps = 240, Vector2? facing = null, Func<Vector3, float> shade = null, bool moulded = false)
        {
            Vector2 f = facing ?? new Vector2(1f, 1f);
            float along = 0f;
            for (int k = 0; k < section.Count - 1; k++)
            {
                RingPoint p = section[k], q = section[k + 1];
                float mean = (p.S + q.S) * 0.5f * (_plan.Rx + _plan.Rz) * 0.5f;
                float span = Vector3.Distance(Point(p, 0f), Point(q, 0f));
                for (int i = 0; i < steps; i++)
                {
                    float ta = Mathf.Lerp(t0, t1, i / (float)steps), tb = Mathf.Lerp(t0, t1, (i + 1) / (float)steps);
                    Vector3 a = Point(p, ta), c = Point(q, ta), d = Point(q, tb), e = Point(p, tb);
                    float tm = (ta + tb) * 0.5f;
                    Vector3 toward = -_plan.Out(1f, tm) * f.x + Vector3.up * f.y;
                    if (moulded)
                    {
                        Vector3 inward = -_plan.Out(1f, tm).normalized, run = Point(q, tm) - Point(p, tm);
                        toward = inward * run.y - Vector3.up * Vector3.Dot(run, inward);
                    }
                    var shadeA = StoneBuilder.Grey(shade != null ? shade((a + d) * 0.5f) : 1f);
                    b.Quad(a, c, d, e, toward, new Vector2(ta * mean, along), new Vector2(ta * mean, along + span), new Vector2(tb * mean, along + span), new Vector2(tb * mean, along), shadeA);
                }
                along += span;
            }
        }

        /// <summary>A wall's own frame at <paramref name="u"/> m round the ellipse at share s: where it stands, the way along it, the way toward the sand.</summary>
        public void Frame(float s, float u, out Vector3 origin, out Vector3 along, out Vector3 inward)
        {
            float t = Path(s).AngleAt(u);
            origin = _plan.At(s, t, 0f);
            along = _plan.Along(s, t);
            inward = -_plan.Out(s, t);
        }

        /// <summary>A point drawn flat on the wall at share s (x m along from <paramref name="u"/>, y up, z toward the sand), bent to the ellipse.</summary>
        public Vector3 Bend(float s, float u, float x, float y, float z)
        {
            Frame(s, u + x, out Vector3 origin, out _, out Vector3 inward);
            return origin + Vector3.up * y + inward * z;
        }

        /// <summary>A box drawn on the wall (its middle at u, x; from y0 to y1; from z0 to z1 proud of the wall), its five seen faces, cut along its length so it follows the bend.</summary>
        public void Box(StoneBuilder b, float s, float u, float x0, float x1, float y0, float y1, float z0, float z1, float shade = 1f, int cuts = 1)
        {
            Color32 c = StoneBuilder.Grey(shade);
            for (int i = 0; i < cuts; i++)
            {
                float xa = Mathf.Lerp(x0, x1, i / (float)cuts), xb = Mathf.Lerp(x0, x1, (i + 1) / (float)cuts);
                Frame(s, u + (xa + xb) * 0.5f, out _, out Vector3 along, out Vector3 inward);
                Vector3 p000 = Bend(s, u, xa, y0, z0), p100 = Bend(s, u, xb, y0, z0), p010 = Bend(s, u, xa, y1, z0), p110 = Bend(s, u, xb, y1, z0);
                Vector3 p001 = Bend(s, u, xa, y0, z1), p101 = Bend(s, u, xb, y0, z1), p011 = Bend(s, u, xa, y1, z1), p111 = Bend(s, u, xb, y1, z1);
                var uv00 = new Vector2(u + xa, y0); var uv10 = new Vector2(u + xb, y0); var uv01 = new Vector2(u + xa, y1); var uv11 = new Vector2(u + xb, y1);
                b.Quad(p001, p011, p111, p101, inward, uv00, uv01, uv11, uv10, c);
                b.Quad(p011, p010, p110, p111, Vector3.up, uv01, uv01 + new Vector2(0, z1 - z0), uv11 + new Vector2(0, z1 - z0), uv11, c);
                b.Quad(p001, p000, p100, p101, Vector3.down, uv00, uv00 - new Vector2(0, z1 - z0), uv10 - new Vector2(0, z1 - z0), uv10, c);
                if (i == 0) b.Quad(p000, p010, p011, p001, -along, new Vector2(u + xa - (z1 - z0), y0), new Vector2(u + xa - (z1 - z0), y1), uv01, uv00, c);
                if (i == cuts - 1) b.Quad(p100, p110, p111, p101, along, new Vector2(u + xb + (z1 - z0), y0), new Vector2(u + xb + (z1 - z0), y1), uv11, uv10, c);
            }
        }

        /// <summary>
        /// One bay of an arcade on the wall at share s, its middle at <paramref name="u"/> m round: the face from y0 to y0 + top, <paramref name="width"/> m wide, an arch
        /// of half width <paramref name="arch"/> springing at y0 + spring through it (the opening's foot at y0 + sill), and the opening's reveal <paramref name="depth"/> m
        /// back from the face (arena.js: the wall of the bay, a pier each side, the arch between). <paramref name="shade"/>: the bay's own tone.
        /// </summary>
        public void ArchBay(StoneBuilder b, float s, float u, float width, float y0, float top, float arch, float spring, float depth, float sill = 0f, float shade = 1f, int round = 12)
        {
            float half = width * 0.5f;
            Color32 c = StoneBuilder.Grey(shade), dark = StoneBuilder.Grey(shade * 0.62f);
            Vector3 P(float x, float y, float z) => Bend(s, u, x, y0 + y, z);
            Vector2 UV(float x, float y) => new Vector2(u + x, y0 + y);
            Frame(s, u, out _, out Vector3 along, out Vector3 inward);
            // the piers, each in two widths so the face follows the bend
            for (int side = -1; side <= 1; side += 2)
                for (int cut = 0; cut < 2; cut++)
                {
                    float xa = side * Mathf.Lerp(arch, half, cut * 0.5f), xb = side * Mathf.Lerp(arch, half, (cut + 1) * 0.5f);
                    b.Quad(P(xa, 0, 0), P(xa, top, 0), P(xb, top, 0), P(xb, 0, 0), inward, UV(xa, 0), UV(xa, top), UV(xb, top), UV(xb, 0), c);
                }
            // over the arch: from its curve up to the top
            for (int k = 0; k < round; k++)
            {
                float a0 = Mathf.PI * k / round, a1 = Mathf.PI * (k + 1) / round;
                float xa = -arch * Mathf.Cos(a0), ya = spring + arch * Mathf.Sin(a0), xb = -arch * Mathf.Cos(a1), yb = spring + arch * Mathf.Sin(a1);
                b.Quad(P(xa, ya, 0), P(xa, top, 0), P(xb, top, 0), P(xb, yb, 0), inward, UV(xa, ya), UV(xa, top), UV(xb, top), UV(xb, yb), c);
                // the arch's soffit, facing down into the opening
                Vector3 down = -(Vector3.up * Mathf.Sin((a0 + a1) * 0.5f) - along * Mathf.Cos((a0 + a1) * 0.5f));
                b.Quad(P(xa, ya, 0), P(xb, yb, 0), P(xb, yb, -depth), P(xa, ya, -depth), down, UV(xa, ya), UV(xb, yb), UV(xb, yb) + new Vector2(0, depth), UV(xa, ya) + new Vector2(0, depth), dark);
            }
            // the jambs, and the sill across the opening's foot
            b.Quad(P(-arch, sill, 0), P(-arch, spring, 0), P(-arch, spring, -depth), P(-arch, sill, -depth), along, UV(-arch, sill), UV(-arch, spring), UV(-arch - depth, spring), UV(-arch - depth, sill), dark);
            b.Quad(P(arch, sill, 0), P(arch, spring, 0), P(arch, spring, -depth), P(arch, sill, -depth), -along, UV(arch, sill), UV(arch, spring), UV(arch + depth, spring), UV(arch + depth, sill), dark);
            if (sill > 0f)
            {
                b.Quad(P(-arch, 0, 0), P(-arch, sill, 0), P(arch, sill, 0), P(arch, 0, 0), inward, UV(-arch, 0), UV(-arch, sill), UV(arch, sill), UV(arch, 0), c);
                b.Quad(P(-arch, sill, 0), P(-arch, sill, -depth), P(arch, sill, -depth), P(arch, sill, 0), Vector3.up, UV(-arch, sill), UV(-arch, sill + depth), UV(arch, sill + depth), UV(arch, sill), c);
            }
        }

        /// <summary>An engaged half column on the wall at u (arena.js halfColumn): from y0 to y1, its radius at the foot and the top, standing proud toward the sand.</summary>
        public void HalfColumn(StoneBuilder b, float s, float u, float y0, float y1, float r0, float r1, float shade = 1f, int sides = 8)
        {
            Color32 c = StoneBuilder.Grey(shade);
            Frame(s, u, out _, out Vector3 along, out Vector3 inward);
            for (int k = 0; k < sides; k++)
            {
                float a0 = Mathf.PI * k / sides, a1 = Mathf.PI * (k + 1) / sides, am = (a0 + a1) * 0.5f;
                Vector3 facing = inward * Mathf.Sin(am) - along * Mathf.Cos(am);
                Vector3 p0 = Bend(s, u, -r0 * Mathf.Cos(a0), y0, r0 * Mathf.Sin(a0)), p1 = Bend(s, u, -r1 * Mathf.Cos(a0), y1, r1 * Mathf.Sin(a0));
                Vector3 q0 = Bend(s, u, -r0 * Mathf.Cos(a1), y0, r0 * Mathf.Sin(a1)), q1 = Bend(s, u, -r1 * Mathf.Cos(a1), y1, r1 * Mathf.Sin(a1));
                float ua = u + r0 * a0, ub = u + r0 * a1;
                b.Quad(p0, p1, q1, q0, facing, new Vector2(ua, y0), new Vector2(ua, y1), new Vector2(ub, y1), new Vector2(ub, y0), c);
            }
        }

        /// <summary>A round pole from a to b (a mast, a rope drawn thick enough to be seen).</summary>
        public static void Pole(StoneBuilder b, Vector3 from, Vector3 to, float r0, float r1, float shade = 1f, int sides = 6)
        {
            Color32 c = StoneBuilder.Grey(shade);
            Vector3 axis = (to - from).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, other = Vector3.Cross(axis, side);
            float length = Vector3.Distance(from, to);
            for (int k = 0; k < sides; k++)
            {
                float a0 = Mathf.PI * 2f * k / sides, a1 = Mathf.PI * 2f * (k + 1) / sides, am = (a0 + a1) * 0.5f;
                Vector3 d0 = side * Mathf.Cos(a0) + other * Mathf.Sin(a0), d1 = side * Mathf.Cos(a1) + other * Mathf.Sin(a1), dm = side * Mathf.Cos(am) + other * Mathf.Sin(am);
                b.Quad(from + d0 * r0, to + d0 * r1, to + d1 * r1, from + d1 * r0, dm, new Vector2(r0 * a0, 0), new Vector2(r0 * a0, length), new Vector2(r0 * a1, length), new Vector2(r0 * a1, 0), c);
            }
        }
    }
}
