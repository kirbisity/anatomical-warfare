// The battle tutorial's ground guides as plain geometry (no scene, no material): the gold ring at a point, the gold road with its chevrons and
// arrowhead round the spearmen's flank, the range line from the guns out to the ring. All in Unity's ground plane (x, z), laid on the ground by
// a height function and lifted a little over it. src/battleguide.js is the web's drawing of the same guides; the road's shape is its flankRoad.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Guides
{
    /// <summary>The guides' sizes and colours (battleguide.js BATTLE_GUIDE, kept close; the Unity drawing is its own).</summary>
    public static class GuideLook
    {
        public static readonly Color32 Gold = new Color32(255, 190, 40, 255);
        /// <summary>The dark edge round the gold, so it reads on grass and sand alike.</summary>
        public static readonly Color32 Edge = new Color32(25, 14, 2, 180);
        /// <summary>The road's band under its chevrons: dark, see-through.</summary>
        public static readonly Color32 RoadBand = new Color32(25, 14, 2, 110);

        public const float RingWidth = 0.6f, RoadWidth = 1.1f, LineWidth = 0.35f;
        /// <summary>The gold's share of a band's width (the rest is its dark edges).</summary>
        public const float GoldShare = 0.6f;
        /// <summary>How high over the ground a guide lies (m): clear of the ground's own mesh between two samples, so the two never fight.</summary>
        public const float Lift = 0.12f;
        /// <summary>A ribbon's vertices every this many m along it.</summary>
        public const float Step = 0.5f;
        /// <summary>A chevron every this many m along the road, and how fast they crawl the way to go (m/s).</summary>
        public const float Chevron = 1.4f, Crawl = 1.6f;
        /// <summary>The arrowhead at the road's end: its length and width (m).</summary>
        public const float ArrowLength = 3f, ArrowWidth = 2.6f;
        /// <summary>The cross mark at the range line's far end: its length (m).</summary>
        public const float TickLength = 2.2f;
        public const int RingSegments = 96;
        public const float PulseHz = 0.9f;
    }

    /// <summary>One sample along a path: where, and how far along it (m).</summary>
    public struct PathSample
    {
        public Vector2 At;
        public float Along;
    }

    /// <summary>A mesh's vertices, colours and triangles as they are built, reused frame to frame.</summary>
    public sealed class GuideMeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Color32> Colours = new List<Color32>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Vertices.Clear();
            Colours.Clear();
            Triangles.Clear();
        }

        public int Add(Vector3 at, Color32 colour)
        {
            Vertices.Add(at);
            Colours.Add(colour);
            return Vertices.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }
    }

    public static class GuideGeometry
    {
        /// <summary>A ring's points round <paramref name="centre"/> at <paramref name="radius"/> m (closed: the last joins the first).</summary>
        public static Vector2[] Ring(Vector2 centre, float radius, int segments = GuideLook.RingSegments)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            return points;
        }

        /// <summary>
        /// battleguide.js flankRoad: the road round the flank, from his horse (<paramref name="from"/>) out to the end of the spearmen's line on his side
        /// of it (their middle <paramref name="centre"/>, the way their line faces <paramref name="facing"/> (a unit, toward his men), its half-width
        /// <paramref name="half"/> m, plus <paramref name="clear"/>), on past their flank to <paramref name="behind"/> m beyond their rear, and in to
        /// their backs (the last point <paramref name="into"/> m behind their middle). Six points.
        /// </summary>
        public static Vector2[] FlankRoad(Vector2 from, Vector2 centre, Vector2 facing, float half, float clear = 5f, float behind = 7f, float into = 2.5f)
        {
            Vector2 back = -facing;
            var left = new Vector2(-facing.y, facing.x);
            Vector2 rel = from - centre;
            float across = Vector2.Dot(rel, left);
            float depth = Vector2.Dot(rel, back);
            // (his side of their line, the nearer end; and how far out the road keeps clear of their spears)
            float side = across >= 0 ? 1f : -1f;
            float outward = side * (half + clear);
            Vector2 At(float d, float a) => centre + back * d + left * a;
            return new[] { At(depth, across), At(depth, outward), At(0, outward), At(behind, outward), At(behind, outward * 0.35f), At(into, 0) };
        }

        /// <summary>The range line: from <paramref name="centre"/> (the guns' middle) <paramref name="range"/> m the way <paramref name="toward"/> (the spearmen), to the ring.</summary>
        public static (Vector2 Start, Vector2 End) RangeLine(Vector2 centre, Vector2 toward, float range)
        {
            Vector2 way = toward.sqrMagnitude > 1e-8f ? toward.normalized : Vector2.right;
            return (centre, centre + way * range);
        }

        /// <summary>battleguide.js resample: points every <paramref name="step"/> m along a polyline, each with the distance along it.</summary>
        public static List<PathSample> Resample(IReadOnlyList<Vector2> points, float step, bool closed, List<PathSample> into = null)
        {
            into ??= new List<PathSample>();
            into.Clear();
            if (points == null || points.Count == 0) return into;
            int count = closed ? points.Count + 1 : points.Count;
            float along = 0;
            for (int i = 0; i < count - 1; i++)
            {
                Vector2 a = points[i % points.Count], b = points[(i + 1) % points.Count];
                float length = Vector2.Distance(a, b);
                int parts = Mathf.Max(1, Mathf.CeilToInt(length / step));
                for (int k = 0; k < parts; k++)
                {
                    float share = (float)k / parts;
                    into.Add(new PathSample { At = Vector2.Lerp(a, b, share), Along = along + length * share });
                }
                along += length;
            }
            into.Add(new PathSample { At = points[(count - 1) % points.Count], Along = along });
            return into;
        }

        /// <summary>Where on a resampled path <paramref name="along"/> m lies, and the way it runs there (a unit).</summary>
        public static Vector2 PointAlong(IReadOnlyList<PathSample> path, float along, out Vector2 way)
        {
            way = Vector2.right;
            if (path.Count == 0) return Vector2.zero;
            if (path.Count == 1) return path[0].At;
            int i = 1;
            while (i < path.Count - 1 && path[i].Along < along) i++;
            PathSample a = path[i - 1], b = path[i];
            Vector2 d = b.At - a.At;
            if (d.sqrMagnitude > 1e-10f) way = d.normalized;
            float span = b.Along - a.Along;
            float t = span > 1e-6f ? Mathf.Clamp01((along - a.Along) / span) : 0f;
            return Vector2.Lerp(a.At, b.At, t);
        }

        private static Vector3 On(Vector2 p, Func<float, float, float> ground, float lift) =>
            new Vector3(p.x, (ground != null ? ground(p.x, p.y) : 0f) + lift, p.y);

        /// <summary>
        /// A band <paramref name="width"/> m wide along a resampled path, laid on the ground: gold in the middle (<see cref="GuideLook.GoldShare"/> of it)
        /// between two dark edges, or all one colour (<paramref name="edge"/> null-coloured as the middle: <paramref name="edged"/> false).
        /// </summary>
        public static void Ribbon(GuideMeshData mesh, IReadOnlyList<PathSample> path, float width, Func<float, float, float> ground, Color32 middle, bool edged = true, float lift = GuideLook.Lift)
        {
            if (path.Count < 2) return;
            // Across the band: the dark edge, the gold, the dark edge (six vertices a sample, so the colours meet hard).
            float g = width * GuideLook.GoldShare * 0.5f, w = width * 0.5f;
            float[] across = edged ? new[] { -w, -g, -g, g, g, w } : new[] { -w, w };
            Color32[] colour = edged ? new[] { GuideLook.Edge, GuideLook.Edge, middle, middle, GuideLook.Edge, GuideLook.Edge } : new[] { middle, middle };
            int per = across.Length;
            int first = mesh.Vertices.Count;
            for (int s = 0; s < path.Count; s++)
            {
                Vector2 before = path[Mathf.Max(0, s - 1)].At, after = path[Mathf.Min(path.Count - 1, s + 1)].At;
                Vector2 dir = after - before;
                if (dir.sqrMagnitude < 1e-10f) dir = Vector2.right;
                dir.Normalize();
                var left = new Vector2(-dir.y, dir.x);
                for (int k = 0; k < per; k++) mesh.Add(On(path[s].At + left * across[k], ground, lift), colour[k]);
            }
            for (int s = 0; s < path.Count - 1; s++)
            {
                int a = first + s * per, b = a + per;
                for (int k = 0; k < per - 1; k += edged ? 2 : 1) mesh.Quad(a + k, b + k, b + k + 1, a + k + 1);
            }
        }

        /// <summary>The ring: a gold band with dark edges round <paramref name="centre"/>.</summary>
        public static void RingMesh(GuideMeshData mesh, Vector2 centre, float radius, Func<float, float, float> ground, List<PathSample> scratch = null)
        {
            List<PathSample> path = Resample(Ring(centre, radius), GuideLook.Step, true, scratch);
            Ribbon(mesh, path, GuideLook.RingWidth, ground, GuideLook.Gold);
        }

        /// <summary>The range line from the guns' middle to the ring, and a cross mark where it meets it.</summary>
        public static void RangeLineMesh(GuideMeshData mesh, Vector2 start, Vector2 end, Func<float, float, float> ground, List<PathSample> scratch = null)
        {
            List<PathSample> path = Resample(new[] { start, end }, GuideLook.Step, false, scratch);
            Ribbon(mesh, path, GuideLook.LineWidth, ground, GuideLook.Gold);
            Vector2 way = end - start;
            if (way.sqrMagnitude < 1e-8f) return;
            way.Normalize();
            var left = new Vector2(-way.y, way.x);
            path = Resample(new[] { end - left * GuideLook.TickLength * 0.5f, end + left * GuideLook.TickLength * 0.5f }, GuideLook.Step, false, scratch);
            Ribbon(mesh, path, GuideLook.LineWidth * 1.4f, ground, GuideLook.Gold);
        }

        /// <summary>
        /// The road round the flank: a dark see-through band, gold chevrons on it pointing the way to go (slid <paramref name="crawl"/> m along it:
        /// the crawl), and the arrowhead past its end pointing its last way.
        /// </summary>
        public static void RoadMesh(GuideMeshData mesh, IReadOnlyList<Vector2> road, Func<float, float, float> ground, float crawl = 0f, List<PathSample> scratch = null)
        {
            if (road == null || road.Count < 2) return;
            List<PathSample> path = Resample(road, GuideLook.Step, false, scratch);
            Ribbon(mesh, path, GuideLook.RoadWidth, ground, GuideLook.RoadBand, false, GuideLook.Lift);
            float total = path[path.Count - 1].Along;
            float chevron = GuideLook.Chevron;
            float phase = ((crawl % chevron) + chevron) % chevron;
            // (each chevron a ">" in a tile `chevron` m long and the road wide: two quads, on the ground, the tile's u along the road)
            for (float start = phase - chevron; start < total; start += chevron)
            {
                if (start < 0 || start + chevron > total - 0.2f) continue;
                Chevron(mesh, path, start, chevron, GuideLook.RoadWidth, ground);
            }
            Vector2 end = road[road.Count - 1];
            Vector2 last = end - road[road.Count - 2];
            Arrowhead(mesh, end, last.sqrMagnitude > 1e-8f ? last.normalized : Vector2.right, ground);
        }

        // The chevron's outline in its tile (battleguide.js chevronTexture, 64 texels a side): u along, v across.
        private static readonly Vector2[] ChevronTile =
        {
            new Vector2(8, 6), new Vector2(34, 6), new Vector2(58, 32), new Vector2(32, 32), new Vector2(34, 58), new Vector2(8, 58),
        };

        private static void Chevron(GuideMeshData mesh, IReadOnlyList<PathSample> path, float start, float length, float width, Func<float, float, float> ground)
        {
            var at = new int[ChevronTile.Length];
            for (int i = 0; i < ChevronTile.Length; i++)
            {
                float u = start + ChevronTile[i].x / 64f * length;
                float v = (ChevronTile[i].y / 64f - 0.5f) * width;
                Vector2 p = PointAlong(path, u, out Vector2 way);
                var left = new Vector2(-way.y, way.x);
                at[i] = mesh.Add(On(p + left * v, ground, GuideLook.Lift + 0.01f), GuideLook.Gold);
            }
            // (the ">" as two quads: its near arm and its far arm, meeting at its point and its notch)
            mesh.Quad(at[0], at[1], at[2], at[3]);
            mesh.Quad(at[3], at[2], at[4], at[5]);
        }

        /// <summary>The arrowhead: its base at <paramref name="at"/>, its point <see cref="GuideLook.ArrowLength"/> m on the way <paramref name="way"/>, dark-edged.</summary>
        public static void Arrowhead(GuideMeshData mesh, Vector2 at, Vector2 way, Func<float, float, float> ground)
        {
            var left = new Vector2(-way.y, way.x);
            void Head(float scale, Vector2 shift, Color32 colour, float lift)
            {
                float length = GuideLook.ArrowLength * scale, half = GuideLook.ArrowWidth * 0.5f * scale;
                Vector2 o = at + shift;
                int tip = mesh.Add(On(o + way * length, ground, lift), colour);
                int l = mesh.Add(On(o + left * half, ground, lift), colour);
                int notch = mesh.Add(On(o + way * (0.25f * length), ground, lift), colour);
                int r = mesh.Add(On(o - left * half, ground, lift), colour);
                mesh.Tri(l, tip, notch);
                mesh.Tri(notch, tip, r);
            }
            // (the dark one a little larger, under the gold, its point a little beyond: the gold's edge)
            Head(1.18f, -way * 0.35f, GuideLook.Edge, GuideLook.Lift + 0.01f);
            Head(1f, Vector2.zero, GuideLook.Gold, GuideLook.Lift + 0.02f);
        }

        /// <summary>The arrowhead's point for a road: where the guide says "into their backs".</summary>
        public static Vector2 ArrowTip(IReadOnlyList<Vector2> road)
        {
            Vector2 end = road[road.Count - 1], way = end - road[road.Count - 2];
            return end + (way.sqrMagnitude > 1e-8f ? way.normalized : Vector2.right) * GuideLook.ArrowLength;
        }
    }
}
