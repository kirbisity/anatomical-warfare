using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The kit a lofted armour carries on it that the loft does not make (Fable review 1, part B; owner rule D61: built the Unity way), added to a man's
    /// painted armour as more of its own mesh, so it is skinned with him: each piece takes the bone weights of the armour point nearest it and moves with
    /// that part of him, rigid. Laid on the armour's bind pose (the JS's axes: y up, +x his front, z across), on the surface a ray from in front meets.
    /// <list type="bullet">
    /// <item>B #4, riot and SWAT (reference-images clothing/modern-uniforms riot-police-clear-shields-line-01): pouches on the vest's front, a radio
    /// pouch high on the chest; the SWAT's heavy vest three magazine pouches across;</item>
    /// <item>B #11, special forces and the modern rifleman (plate carrier): three magazine pouches across the front, an admin pouch over them, and the
    /// belt kit: a pouch at each hip and one at the back;</item>
    /// <item>B #7, the legionary (armour/roman-armour roman-legionaries-segmented-armour-pair-01): the belt's apron of hanging straps, studded, at
    /// the front.</item>
    /// </list>
    /// A box's faces go to the worn part (matte, no texture), the studs to the steel part.
    /// </summary>
    public static class KitGear
    {
        /// <summary>The kinds that carry gear here (the look's <c>armor.kind</c>).</summary>
        public static bool Carries(string armourKind) => armourKind == "riot" || armourKind == "heavyRiot" || armourKind == "plateCarrier" || armourKind == "segmentata";

        /// <summary>A box to lay: centre across (z) and height (y) on the front, its size (across, up, out), turned about the surface normal by
        /// <paramref name="Yaw"/>; a hip pouch is laid from the side (<see cref="Side"/>: +1 or -1, from his left or right) or the back (<see cref="Back"/>).</summary>
        public struct Box
        {
            public float Z, Y, Across, Up, Out;
            public int Side;
            public bool Back;
            public float Shade;
        }

        /// <summary>The gear of a kind, its heights from the man's belt (<paramref name="belt"/>: y) and scaled by <paramref name="scale"/> (his height over 1.8 m).</summary>
        public static List<Box> BoxesOf(string kind, float belt, float scale)
        {
            var boxes = new List<Box>();
            float s = scale;
            void Add(float z, float dy, float w, float h, float d, int side = 0, bool back = false, float shade = 0.82f) =>
                boxes.Add(new Box { Z = z * s, Y = belt + dy * s, Across = w * s, Up = h * s, Out = d * s, Side = side, Back = back, Shade = shade });
            switch (kind)
            {
                case "plateCarrier":
                    for (int k = -1; k <= 1; k++) Add(k * 0.075f, 0.13f, 0.068f, 0.12f, 0.032f);
                    Add(0, 0.25f, 0.15f, 0.07f, 0.018f, shade: 0.7f);
                    Add(0, -0.02f, 0.07f, 0.075f, 0.04f, side: 1);
                    Add(0, -0.02f, 0.07f, 0.075f, 0.04f, side: -1);
                    Add(0, -0.01f, 0.11f, 0.07f, 0.035f, back: true);
                    break;
                case "heavyRiot":
                    for (int k = -1; k <= 1; k++) Add(k * 0.072f, 0.15f, 0.065f, 0.11f, 0.03f, shade: 1.6f);
                    Add(0.07f, 0.3f, 0.05f, 0.09f, 0.028f, shade: 1.6f);
                    Add(0, -0.02f, 0.06f, 0.07f, 0.035f, side: 1, shade: 1.6f);
                    break;
                case "riot":
                    Add(0.075f, 0.28f, 0.05f, 0.09f, 0.03f, shade: 1.6f);
                    Add(-0.06f, 0.14f, 0.09f, 0.06f, 0.025f, shade: 1.6f);
                    Add(0.06f, 0.14f, 0.07f, 0.06f, 0.025f, shade: 1.6f);
                    Add(0, -0.02f, 0.06f, 0.07f, 0.035f, side: -1, shade: 1.6f);
                    break;
            }
            return boxes;
        }

        /// <summary>Add the gear of the man's kind to his painted armour (nothing for a kind that carries none). Returns the points added.</summary>
        public static int Add(ArmourPaint paint, float heightM)
        {
            if (paint?.Final == null || !Carries(paint.Kind)) return 0;
            FitFinal f = paint.Final;
            float belt = BeltHeight(f);
            if (float.IsNaN(belt)) return 0;
            float scale = heightM > 0 ? heightM / 1.8f : 1f;
            var shell = new ShellDecal(f.Positions, f.Indices, v => f.Regions[v] != "skin");
            var into = new Gear();
            if (paint.Kind == "segmentata") Straps(into, shell, f, paint, belt, scale);
            else foreach (Box b in BoxesOf(paint.Kind, belt, scale)) Lay(into, shell, f, paint, b);
            if (into.Points.Count == 0) return 0;
            Join(paint, into);
            return into.Points.Count;
        }

        /// <summary>The belt's height: the belt's own points, else the middle of the armour's belt region ("belt", "gold" round the waist), else NaN.</summary>
        public static float BeltHeight(FitFinal f)
        {
            foreach (string region in new[] { "belt", "gold" })
            {
                float sum = 0; int n = 0;
                for (int v = 0; v < f.Vertices; v++) if (f.Regions[v] == region) { sum += f.Positions[v * 3 + 1]; n++; }
                if (n > 0) return sum / n;
            }
            // (no belt: the hips' height, the skirt's or trousers' top: the lowest point of the top's region)
            float low = float.MaxValue;
            for (int v = 0; v < f.Vertices; v++) if (f.Regions[v] == "top") low = Math.Min(low, f.Positions[v * 3 + 1]);
            return low == float.MaxValue ? float.NaN : low + 0.05f;
        }

        private sealed class Gear
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector3> Colours = new List<Vector3>();
            public readonly List<int> Anchor = new List<int>();
            public readonly List<int> Worn = new List<int>(), Steel = new List<int>();
        }

        /// <summary>The armour point nearest <paramref name="at"/> (its bones are the piece's).</summary>
        private static int Nearest(FitFinal f, Vector3 at)
        {
            int best = 0; float d = float.MaxValue;
            for (int v = 0; v < f.Vertices; v++)
            {
                if (f.Regions[v] == "skin") continue;
                float dx = f.Positions[v * 3] - at.x, dy = f.Positions[v * 3 + 1] - at.y, dz = f.Positions[v * 3 + 2] - at.z;
                float e = dx * dx + dy * dy + dz * dz;
                if (e < d) { d = e; best = v; }
            }
            return best;
        }

        private static Vector3 ColourOf(ArmourPaint paint, int v) => new Vector3(paint.Colors[v * 3], paint.Colors[v * 3 + 1], paint.Colors[v * 3 + 2]);

        /// <summary>A pouch: a box standing out of the surface, its lid a shade darker.</summary>
        private static void Lay(Gear g, ShellDecal shell, FitFinal f, ArmourPaint paint, Box b)
        {
            Vector3 from, way;
            if (b.Back) { from = new Vector3(-1, b.Y, b.Z); way = Vector3.right; }
            else if (b.Side != 0) { from = new Vector3(0, b.Y, b.Side); way = new Vector3(0, 0, -b.Side); }
            else { from = new Vector3(1, b.Y, b.Z); way = Vector3.left; }
            if (!shell.Cast(from, way, out Vector3 hit, out Vector3 n)) return;
            // (the box stands square to the body: its out the way the ray came, flattened to the level)
            Vector3 outward = -way;
            Vector3 up = Vector3.up, across = Vector3.Cross(up, outward).normalized;
            int anchor = Nearest(f, hit);
            Vector3 cloth = ColourOf(paint, anchor) * b.Shade;
            Vector3 lid = cloth * 0.8f;
            Vector3 c = hit - outward * 0.004f;
            Cube(g, c, across, up, outward, b.Across, b.Up, b.Out + 0.004f, cloth, anchor, false);
            // the lid: a flap over the top third, a little proud
            Cube(g, c + up * (b.Up * 0.34f) + outward * 0.0015f, across, up, outward, b.Across * 1.04f, b.Up * 0.32f, b.Out + 0.006f, lid, anchor, false);
        }

        /// <summary>The legionary's apron: six straps from the belt's front, studded, a little apart at the foot.</summary>
        private static void Straps(Gear g, ShellDecal shell, FitFinal f, ArmourPaint paint, float belt, float scale)
        {
            var leather = new Vector3(0.23f, 0.14f, 0.085f);
            var brass = new Vector3(0.73f, 0.54f, 0.24f);
            const int count = 6;
            float length = 0.24f * scale, width = 0.018f * scale, step = 0.024f * scale;
            for (int k = 0; k < count; k++)
            {
                float z = (k - (count - 1) / 2f) * step;
                if (!shell.Cast(new Vector3(1, belt, z), Vector3.left, out Vector3 top, out _)) continue;
                int anchor = Nearest(f, top);
                Vector3 outward = Vector3.right;
                Vector3 foot = top + Vector3.down * length + outward * 0.03f * scale + new Vector3(0, 0, z * 0.35f);
                Vector3 along = (foot - top).normalized, across = Vector3.Cross(along, outward).normalized;
                Vector3 face = Vector3.Cross(across, along).normalized;
                Vector3 mid = (top + foot) / 2 + face * 0.006f;
                Cube(g, mid, across, along, face, width, length, 0.004f, leather, anchor, false);
                // the studs down it, and the weighted end
                for (int st = 0; st < 5; st++)
                {
                    Vector3 at = top + along * (length * (0.15f + 0.17f * st)) + face * 0.01f;
                    Cube(g, at, across, along, face, width * 0.6f, width * 0.6f, 0.004f, brass, anchor, true);
                }
                Cube(g, foot + face * 0.008f, across, along, face, width * 1.1f, width * 0.9f, 0.006f, brass, anchor, true);
            }
        }

        /// <summary>A box at <paramref name="centre"/> (its back face's centre), its axes, sizes; flat-shaded, 24 points.</summary>
        private static void Cube(Gear g, Vector3 centre, Vector3 across, Vector3 up, Vector3 outward, float w, float h, float d, Vector3 colour, int anchor, bool steel)
        {
            Vector3 C(float a, float b, float c) => centre + across * (a * w / 2) + up * (b * h / 2) + outward * (c * d);
            void Face(Vector3 n, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                int first = g.Points.Count;
                foreach (Vector3 p in new[] { p0, p1, p2, p3 }) { g.Points.Add(p); g.Normals.Add(n); g.Colours.Add(colour); g.Anchor.Add(anchor); }
                List<int> into = steel ? g.Steel : g.Worn;
                // (wound counter-clockwise seen from outside, in the JS's right-handed axes)
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (Vector3.Dot(cross, n) >= 0) { into.Add(first); into.Add(first + 1); into.Add(first + 2); into.Add(first); into.Add(first + 2); into.Add(first + 3); }
                else { into.Add(first); into.Add(first + 2); into.Add(first + 1); into.Add(first); into.Add(first + 3); into.Add(first + 2); }
            }
            Face(outward, C(-1, -1, 1), C(1, -1, 1), C(1, 1, 1), C(-1, 1, 1));
            Face(up, C(-1, 1, 0), C(1, 1, 0), C(1, 1, 1), C(-1, 1, 1));
            Face(-up, C(-1, -1, 0), C(1, -1, 0), C(1, -1, 1), C(-1, -1, 1));
            Face(across, C(1, -1, 0), C(1, 1, 0), C(1, 1, 1), C(1, -1, 1));
            Face(-across, C(-1, -1, 0), C(-1, 1, 0), C(-1, 1, 1), C(-1, -1, 1));
        }

        /// <summary>The gear joined to the painted armour: every per-point array grown, the triangles put in the worn and steel parts.</summary>
        private static void Join(ArmourPaint paint, Gear g)
        {
            FitFinal f = paint.Final;
            int n0 = f.Vertices, add = g.Points.Count, n = n0 + add;
            float[] Grow(float[] a, int per) { if (a == null) return null; var b = new float[n * per]; Array.Copy(a, b, n0 * per); return b; }
            var positions = Grow(f.Positions, 3);
            var normals = Grow(f.Normals, 3);
            var uvs = Grow(f.Uvs, 2);
            var weights = Grow(f.SkinWeight, 4);
            var bones = new int[n * 4]; Array.Copy(f.SkinIndex, bones, n0 * 4);
            var regions = new string[n]; Array.Copy(f.Regions, regions, n0);
            var rigid = f.Rigid == null ? null : new bool[n]; if (rigid != null) Array.Copy(f.Rigid, rigid, n0);
            var colours = Grow(paint.Colors, 3);
            var steelMask = new bool[n]; if (paint.SteelMask != null) Array.Copy(paint.SteelMask, steelMask, n0);
            var skinMask = new bool[n]; if (paint.SkinMask != null) Array.Copy(paint.SkinMask, skinMask, n0);
            for (int i = 0; i < add; i++)
            {
                int v = n0 + i, a = g.Anchor[i];
                positions[v * 3] = g.Points[i].x; positions[v * 3 + 1] = g.Points[i].y; positions[v * 3 + 2] = g.Points[i].z;
                normals[v * 3] = g.Normals[i].x; normals[v * 3 + 1] = g.Normals[i].y; normals[v * 3 + 2] = g.Normals[i].z;
                // (uv 0, 0: no tile band, no cloth cell; the triangles are put in their parts here)
                if (uvs != null) { uvs[v * 2] = 0; uvs[v * 2 + 1] = 0; }
                Array.Copy(f.SkinIndex, a * 4, bones, v * 4, 4);
                Array.Copy(f.SkinWeight, a * 4, weights, v * 4, 4);
                regions[v] = "gear";
                if (rigid != null) rigid[v] = true;
                colours[v * 3] = g.Colours[i].x; colours[v * 3 + 1] = g.Colours[i].y; colours[v * 3 + 2] = g.Colours[i].z;
            }
            var indices = new int[f.Indices.Length + g.Worn.Count + g.Steel.Count];
            Array.Copy(f.Indices, indices, f.Indices.Length);
            int at = f.Indices.Length;
            foreach (int k in g.Worn) indices[at++] = n0 + k;
            foreach (int k in g.Steel) indices[at++] = n0 + k;
            paint.Final = new FitFinal
            {
                Vertices = n, Positions = positions, Normals = normals, Uvs = uvs, Indices = indices, Regions = regions, Rigid = rigid,
                SkinIndex = bones, SkinWeight = weights, Sway = Grow(f.Sway, 1), Air = Grow(f.Air, 1), FallOff = Grow(f.FallOff, 4), FallWay = Grow(f.FallWay, 4), Skirt = f.Skirt,
                Covered = f.Covered, HiddenTriangles = f.HiddenTriangles,
            };
            paint.Colors = colours;
            paint.SteelMask = steelMask;
            paint.SkinMask = skinMask;
            SplitParts p = paint.Parts;
            if (p == null) return;
            var worn = new int[p.Worn.Length + g.Worn.Count]; Array.Copy(p.Worn, worn, p.Worn.Length);
            for (int i = 0; i < g.Worn.Count; i++) worn[p.Worn.Length + i] = n0 + g.Worn[i];
            var steel = new int[p.Steel.Length + g.Steel.Count]; Array.Copy(p.Steel, steel, p.Steel.Length);
            for (int i = 0; i < g.Steel.Count; i++) steel[p.Steel.Length + i] = n0 + g.Steel[i];
            var target = new byte[indices.Length / 3]; Array.Copy(p.TriangleTarget, target, p.TriangleTarget.Length);
            for (int t = p.TriangleTarget.Length; t < target.Length; t++) target[t] = (byte)(t - p.TriangleTarget.Length < g.Worn.Count / 3 ? 5 : 1);
            p.Worn = worn; p.Steel = steel; p.TriangleTarget = target;
        }
    }
}
