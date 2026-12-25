using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (desert 4) The steppe's earthworks, as shapes and not as boxes with a scan on them: Tumu's post fort of tamped loess (a wall swept round a rounded square,
    /// its top slumped and worn round, a skirt of fallen earth at its foot, a gate with depth) and the scarp's bare cut face (banded, fluted, notched by gullies)
    /// laid before the Terrain's slope, which at 16 m a sample can only be a dune.
    /// </summary>
    public sealed partial class PlaceDressing
    {
        /// <summary>The fort's middle (m, the place's frame), half its side, its wall's height, its corners' radius (knobs).</summary>
        public static float FortX = -118f, FortZ = 214f, FortHalf = 38f, FortWall = 7.2f, FortRound = 7f;
        /// <summary>The scarp's cut face: how far (m) before the Terrain's slope its foot stands, its depth from foot to brow, and how far along the scarp it is drawn each way (knobs).</summary>
        public static float FaceFoot = 15f, FaceDepth = 6f, FaceFrom = -720f, FaceTo = 760f;

        // (a smooth wander along a wall, -1..1: a few sines, seeded)
        private static float Wave(float t, int seed)
        {
            float h = seed * 0.6180339f;
            return Mathf.Sin(t * 0.37f + h * 5.1f) * 0.5f + Mathf.Sin(t * 0.13f + h * 9.7f) * 0.3f + Mathf.Sin(t * 0.91f + h * 2.3f) * 0.2f;
        }

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>
        /// Tumu's post fort (土木堡) on the plain under the scarp: a rounded square of tamped loess 76 m a side, its wall 7 m high on a batter, rammed in lifts (each
        /// a band of its own tone), the top worn round and slumped, one stretch fallen to a breach, the earth that came off it lying in a skirt at the foot; corner
        /// platforms; a gate toward the field, its way 8 m deep between piers with the doors set back in it, a timber tower over; and the frontier's beacon towers
        /// on the scarp's brow, one sending up its smoke: the alarm.
        /// </summary>
        private void SteppeFort()
        {
            float half = FortHalf, round = FortRound, span = half - round, gateHalf = 3.4f;
            float yaw = -(float)(PlaceDress.ScarpTurn * Mathf.Rad2Deg);
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            var centre = new Vector3(FortX, 0, FortZ);
            // ---- the wall's line: a rounded square, open at the gate
            var at = new List<Vector3>(); var outs = new List<Vector3>(); var run = new List<float>(); var open = new List<bool>(); var gate = new List<float>();
            var towers = new List<int>();
            void Add(Vector3 p, Vector3 o, float toGate)
            {
                run.Add(at.Count == 0 ? 0f : run[run.Count - 1] + Vector3.Distance(at[at.Count - 1], p));
                at.Add(p); outs.Add(o); open.Add(false); gate.Add(toGate);
            }
            for (int side = 0; side < 4; side++)
            {
                Quaternion rot = turn * Quaternion.Euler(0, -90f * side, 0);
                Vector3 o = rot * Vector3.back, a = rot * Vector3.right;
                void Straight(float u0, float u1)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / 3.2f));
                    for (int k = 0; k <= n; k++)
                    {
                        float u = Mathf.Lerp(u0, u1, k / (float)n);
                        Add(centre + o * half + a * u, o, side == 0 ? Mathf.Abs(u) - gateHalf : 99f);
                    }
                }
                if (side == 0) { Straight(-span, -gateHalf); open[open.Count - 1] = true; Straight(gateHalf, span); }
                else Straight(-span, span);
                Vector3 mid = centre + o * span + a * span;
                for (int k = 1; k < 6; k++)
                {
                    float th = k / 6f * Mathf.PI / 2f;
                    Vector3 dir = o * Mathf.Cos(th) + a * Mathf.Sin(th);
                    if (k == 3) towers.Add(at.Count);
                    Add(mid + dir * round, dir, 99f);
                }
            }
            int count = at.Count;
            float around = run[count - 1] + Vector3.Distance(at[count - 1], at[0]);
            // ---- its section at each place: toe of the fallen earth, the batter in five lifts, the worn top, the inner face
            const int rows = 14;
            var pts = new Vector3[count, rows]; var vs = new float[count, rows]; var inside = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float s = run[i], ground = _ground(at[i].x, at[i].z);
                float W(float f, int seed) => Wave(s * f, seed);
                float top = FortWall - 0.7f * (0.5f + 0.5f * W(1.9f, 11)) - 0.5f * Mathf.Max(0f, W(4.3f, 12))
                    - 2.4f * Mathf.Exp(-Mathf.Pow((s - 51f) / 5f, 2f)) - 4.4f * Mathf.Exp(-Mathf.Pow((s - 113f) / 4.5f, 2f)) + 1.6f * Ease(1f - gate[i] / 9f);
                float fallen = Mathf.Min(1.5f + 0.6f * W(0.31f, 5), top * 0.5f);
                var d = new float[rows]; var y = new float[rows];
                d[0] = 6f + 1.2f * W(0.23f, 3); y[0] = float.NaN;
                d[1] = 3.3f + 0.3f * W(0.37f, 4); y[1] = fallen;
                for (int k = 1; k <= 5; k++) { float t = k / 5f; d[1 + k] = Mathf.Lerp(3f, 1.9f, t) + 0.1f * W(3.1f, 6 + k); y[1 + k] = Mathf.Lerp(fallen, top - 0.5f, t); }
                d[7] = 1.6f; y[7] = top - 0.12f;
                d[8] = 0.9f; y[8] = top + 0.06f;
                d[9] = -0.9f; y[9] = top + 0.06f;
                d[10] = -1.6f; y[10] = top - 0.12f;
                d[11] = -1.9f; y[11] = top - 0.5f;
                d[12] = -2.7f; y[12] = Mathf.Min(1.2f, top * 0.4f);
                d[13] = -4.6f; y[13] = float.NaN;
                float v = 0f;
                for (int j = 0; j < rows; j++)
                {
                    Vector3 p = at[i] + outs[i] * d[j];
                    // (the skirt's toe lies on the ground where it is, a little under it)
                    p.y = float.IsNaN(y[j]) ? _ground(p.x, p.z) - 0.4f : ground + y[j];
                    if (j > 0) v += Vector3.Distance(pts[i, j - 1], p);
                    pts[i, j] = p; vs[i, j] = v;
                }
                inside[i] = new Vector3(at[i].x, ground + 1f, at[i].z);
            }
            string[] skin = { "loessfall", "loesswall", "loesswall2", "loesswall", "loesswall2", "loesswall", "loesswall2", "loessfall", "loessfall", "loessfall", "loesswall", "loesswall2", "loessfall" };
            Kit.Begin("steppe fort walls");
            for (int i = 0; i < count; i++)
            {
                if (open[i]) continue;
                int n = (i + 1) % count;
                float s0 = run[i], s1 = n == 0 ? around : run[n];
                for (int j = 0; j + 1 < rows; j++)
                {
                    Vector3 a = pts[i, j], b = pts[n, j], c = pts[n, j + 1], e = pts[i, j + 1];
                    Vector3 facing = (a + b + c + e) / 4f - (inside[i] + inside[n]) / 2f;
                    Kit.Patch(skin[j], a, b, c, e, facing, new Vector2(s0, vs[i, j]), new Vector2(s1, vs[n, j]), new Vector2(s1, vs[n, j + 1]), new Vector2(s0, vs[i, j + 1]));
                }
            }
            // ---- the corner platforms: round mounds of the same rammed earth, a little over the wall
            Kit.Begin("steppe fort corners");
            for (int k = 0; k < towers.Count; k++)
            {
                Vector3 p = at[towers[k]];
                Mound(new Vector3(p.x, 0f, p.z), 5.8f, 5.8f, 5.8f, k * 23f, FortWall + 3.2f, 1.5f, 4.2f, 41 + k);
            }
            // ---- earth fallen from the face: heaps of clods against the foot, each a few lumps, none alike
            Kit.Begin("steppe fort falls", low: true);
            for (int k = 0; k < 14; k++)
            {
                int i = Pick(count);
                if (gate[i] < 7f) continue;
                Heap(at[i] + outs[i] * R(3.2f, 4.4f), 70 + k * 5);
            }
            // ---- the gate: the way 4.4 m wide and 8 m deep between two piers of the same earth, the doors set back in it (one leaf swung in); over it the
            // timber gate tower under a tiled hip roof, its ridge along the wall, a board under its eaves
            Kit.Begin("steppe fort gate");
            Vector3 front = turn * Vector3.back, across = turn * Vector3.right;
            Vector3 g = centre + front * half;
            g.y = _ground(g.x, g.z);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                Vector3 pier = g + across * (sgn * 4.6f);
                Mound(new Vector3(pier.x, 0f, pier.z), 2.4f, 4.2f, 0.9f, yaw, 8.9f, 0.45f, 0.7f, 83 + sgn);
                Heap(g + front * 4.9f + across * (sgn * 6.4f), 86 + sgn);
            }
            Kit.Box("loesswall2", g + Vector3.up * 4.6f, new Vector3(4.9f, 4.1f, 6.6f), yaw, true);
            Kit.Box("darkwood", g - front * 2f - across * 1.1f, new Vector3(2.2f, 4.6f, 0.18f), yaw);
            Kit.Box("darkwood", g - front * 3.1f + across * 2.05f, new Vector3(0.18f, 4.6f, 2.2f), yaw);
            Vector3 floor = g + Vector3.up * 8.7f;
            Kit.Box("darkwood", floor, new Vector3(11.5f, 0.3f, 6.6f), yaw);
            Kit.Box("timber", floor + Vector3.up * 0.3f, new Vector3(10.6f, 2.8f, 5.6f), yaw);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Kit.Pole("darkwood", floor + across * (sx * 5.4f) + front * (sz * 3f), floor + across * (sx * 5.4f) + front * (sz * 3f) + Vector3.up * 3.1f, 0.16f, 0.14f, 6);
            Vector3 eaves = floor + Vector3.up * 3.1f;
            // (the roof's own thickness: a board under the tiles out to the eaves, the tiles' edge over it)
            Kit.Box("darkwood", eaves - Vector3.up * 0.05f, new Vector3(13.4f, 0.22f, 8.6f), yaw);
            Kit.Box("tiles", eaves + Vector3.up * 0.17f, new Vector3(13.7f, 0.2f, 8.9f), yaw);
            Kit.Hip("tiles", eaves + Vector3.up * 0.37f, 7.5f, 12.3f, 0.55f, 3.3f, 0.7f, yaw + 90f);
            Kit.Box("tiles", eaves + Vector3.up * 4.15f, new Vector3(5.2f, 0.28f, 0.3f), yaw);
            Vector3 pole = floor + across * 6.6f + front * 2f;
            Kit.Pole("darkwood", pole, pole + Vector3.up * 8f, 0.07f, 0.05f, 5);
            Kit.Box("standard", pole + Vector3.up * 6.2f + across * 0.95f, new Vector3(1.8f, 1.5f, 0.03f), yaw);
            // ---- the beacon towers on the brow, 600 m apart along the scarp; the nearest alight, its smoke one leaning column
            for (int b = 0; b < 3; b++)
            {
                double along = 70 + (b - 1) * 620.0, acrossM = PlaceDress.ScarpEdge(along) + 75;
                double c = Math.Cos(PlaceDress.ScarpTurn), sn = Math.Sin(PlaceDress.ScarpTurn);
                float x = (float)(along * c + acrossM * sn), z = (float)(acrossM * c - along * sn);
                Kit.Begin("beacon tower");
                float top = Mound(new Vector3(x, 0f, z), 6.2f, 6.2f, 1.6f, yaw + b * 7f, 11.5f, 1.9f, 4.6f, 90 + b * 3);
                // (the fire's platform: a low rim, worn)
                Mound(new Vector3(x, 0f, z), 3.9f, 3.9f, 1.2f, yaw + b * 7f, 1.1f, 0.25f, 0.3f, 93 + b * 3, top - 0.25f);
                if (b == 1) Fires.Add(new Burning { At = new Vector3(x, top + 1.2f, z), Fire = 0f, Column = 2.6f, Smoke = new Color(0.5f, 0.48f, 0.46f, 0.6f), Thick = 1f });
            }
        }

        /// <summary>A heap of fallen earth at <paramref name="p"/> (x, z): three or four clods, lumpy, lying against one another.</summary>
        private void Heap(Vector3 p, int seed, float size = 1f)
        {
            // (slot 3: smooth lumps a metre and more across drew as loaves; a low slump of loose earth and broken clods on and round it, few-sided, half sunk)
            Vector3 foot = p;
            foot.y = _ground(p.x, p.z) - 0.25f * size;
            Kit.Blob("loessfall", foot, new Vector3(R(1.8f, 2.6f), R(0.4f, 0.7f), R(1.4f, 2.1f)) * size, R(0f, 360f), 0.5f, seed, 0.3f, 9, 3);
            int n = 5 + Pick(4);
            for (int k = 0; k < n; k++)
            {
                Vector3 q = p + new Vector3(R(-2.2f, 2.2f), 0f, R(-1.8f, 1.8f)) * size;
                var radii = new Vector3(R(0.3f, 0.9f), R(0.22f, 0.55f), R(0.3f, 0.8f)) * size;
                q.y = _ground(q.x, q.z) + R(0f, 0.25f) * size - radii.y * 0.35f;
                Kit.Blob("loessfall", q, radii, R(0f, 360f), 0.9f, seed + 1 + k, 0.3f, 6, 3);
            }
        }

        /// <summary>
        /// A solid of rammed earth with the wall's own section: a rounded rectangle (half sizes, corner radius, turned <paramref name="yaw"/>) about
        /// <paramref name="centre"/> (x, z), <paramref name="height"/> over the ground (or over <paramref name="from"/>, a world height, for one stood on
        /// another), its faces leaning in by <paramref name="batter"/>, rammed in five lifts of two tones, its top worn round and uneven, a skirt of fallen
        /// earth <paramref name="skirt"/> m out at its foot. A gate pier, a corner platform, a beacon tower. Returns its top's world height.
        /// </summary>
        private float Mound(Vector3 centre, float hx, float hz, float round, float yaw, float height, float batter, float skirt, int seed, float from = float.NaN)
        {
            round = Mathf.Min(round, Mathf.Min(hx, hz));
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            var at = new List<Vector3>(); var outs = new List<Vector3>(); var run = new List<float>();
            void Add(Vector3 p, Vector3 o)
            {
                run.Add(at.Count == 0 ? 0f : run[run.Count - 1] + Vector3.Distance(at[at.Count - 1], p));
                at.Add(p); outs.Add(o);
            }
            for (int side = 0; side < 4; side++)
            {
                Quaternion rot = turn * Quaternion.Euler(0, -90f * side, 0);
                Vector3 o = rot * Vector3.back, a = rot * Vector3.right;
                float reach = side % 2 == 0 ? hz : hx, span = (side % 2 == 0 ? hx : hz) - round;
                int n = Mathf.Max(1, Mathf.CeilToInt(2f * span / 2.4f));
                if (span > 0.05f) for (int k = 0; k <= n; k++) Add(centre + o * reach + a * Mathf.Lerp(-span, span, k / (float)n), o);
                Vector3 mid = centre + o * (reach - round) + a * span;
                int arcs = round > 3f ? 8 : 4;
                for (int k = span > 0.05f ? 1 : 0; k < arcs; k++)
                {
                    float th = k / (float)arcs * Mathf.PI / 2f;
                    Vector3 dir = o * Mathf.Cos(th) + a * Mathf.Sin(th);
                    Add(mid + dir * round, dir);
                }
            }
            int count = at.Count;
            float around = run[count - 1] + Vector3.Distance(at[count - 1], at[0]);
            float ground = float.IsNaN(from) ? _ground(centre.x, centre.z) : from;
            const int rows = 9;
            var pts = new Vector3[count, rows]; var vs = new float[count, rows];
            float highest = 0f;
            for (int i = 0; i < count; i++)
            {
                float s = run[i];
                float top = height - 0.45f * (0.5f + 0.5f * Wave(s * 2.3f, seed)) - 0.3f * Mathf.Max(0f, Wave(s * 5.1f, seed + 1));
                highest = Mathf.Max(highest, top);
                float fallen = Mathf.Min(1.3f + 0.5f * Wave(s * 0.31f, seed + 2), top * 0.3f);
                var d = new float[rows - 1]; var y = new float[rows - 1];
                d[0] = skirt * (1f + 0.3f * Wave(s * 0.23f, seed + 3)); y[0] = float.NaN;
                d[1] = 0.3f; y[1] = fallen;
                for (int k = 1; k <= 5; k++) { float t = k / 5f; d[1 + k] = Mathf.Lerp(0.15f, -batter, t) + 0.08f * Wave(s * 3.1f, seed + 4 + k); y[1 + k] = Mathf.Lerp(fallen, top - 0.4f, t); }
                d[7] = -batter - 0.35f; y[7] = top - 0.06f;
                float v = 0f;
                for (int j = 0; j < rows; j++)
                {
                    Vector3 p;
                    if (j == rows - 1) p = new Vector3(centre.x, ground + highest + 0.12f, centre.z);
                    else
                    {
                        p = at[i] + outs[i] * d[j];
                        // (one stood on the ground has its skirt's toe on the ground where it is; one stood on another ends at its foot)
                        p.y = float.IsNaN(y[j]) ? (float.IsNaN(from) ? _ground(p.x, p.z) - 0.4f : ground) : ground + y[j];
                    }
                    if (j > 0) v += Vector3.Distance(pts[i, j - 1], p);
                    pts[i, j] = p; vs[i, j] = v;
                }
            }
            // (the top's middle a little over its worn rim, the same point for all)
            for (int i = 0; i < count; i++) pts[i, rows - 1] = new Vector3(centre.x, ground + highest + 0.12f, centre.z);
            string[] skin = { "loessfall", "loesswall", "loesswall2", "loesswall", "loesswall2", "loesswall", "loesswall2", "loessfall" };
            var core = new Vector3(centre.x, ground + 1f, centre.z);
            for (int i = 0; i < count; i++)
            {
                int n = (i + 1) % count;
                float s0 = run[i], s1 = n == 0 ? around : run[n];
                for (int j = 0; j + 1 < rows; j++)
                {
                    Vector3 a = pts[i, j], b = pts[n, j], c = pts[n, j + 1], e = pts[i, j + 1];
                    Vector3 facing = j + 2 >= rows ? Vector3.up : (a + b + c + e) / 4f - core;
                    Kit.Patch(skin[j], a, b, c, e, facing, new Vector2(s0, vs[i, j]), new Vector2(s1, vs[n, j]), new Vector2(s1, vs[n, j + 1]), new Vector2(s0, vs[i, j + 1]));
                }
            }
            return ground + highest;
        }

        /// <summary>
        /// The scarp's bare cut face: where loess is undercut it stands in a wall, in beds (old soils a shade darker and harder, standing a little proud) that
        /// thicken, thin and pinch out along it, fluted by the rain; where a gully comes down through the brow the wall is gone and the slope runs through.
        /// Set into the Terrain's slope, not before it: the slope itself is the fallen earth that buries the foot (the cut starts half way up it), heaps lie
        /// against the cut, and the brow's flat is carried back onto the terrace, so the face is cut out of the land. Tapered into the ground at each end.
        /// </summary>
        private void ScarpFace()
        {
            double c = Math.Cos(PlaceDress.ScarpTurn), sn = Math.Sin(PlaceDress.ScarpTurn);
            Vector3 At(double along, double across) => new Vector3((float)(along * c + across * sn), 0f, (float)(across * c - along * sn));
            float[] rise = { 0f, 0.2f, 0.38f, 0.58f, 0.8f, 1f };
            const double step = 6;
            int n = (int)((FaceTo - FaceFrom) / step), beds = rise.Length, rows = beds + 2;
            var pts = new Vector3[n + 1, rows];
            for (int i = 0; i <= n; i++)
            {
                double along = FaceFrom + i * step, edge = PlaceDress.ScarpEdge(along), notch = PlaceDress.ScarpNotch(along);
                double foot = edge + FaceFoot + notch * 0.4;
                Vector3 low = At(along, foot), brow = At(along, edge + 40);
                float lowY = _ground(low.x, low.z) - 1f, browY = _ground(brow.x, brow.z) + 0.25f;
                // (no wall at the ends, in a gully, or where the land behind stands no higher than the slope)
                float taper = Ease((float)Math.Min(along - FaceFrom, FaceTo - along) / 60f) * (1f - Ease(((float)notch / 11f - 0.3f) / 0.4f)) * Ease((browY - lowY - 2f) / 5f);
                // (row 0: the toe of the heaps against the cut; row 1: their top, the cut's own foot)
                float heap = 3.2f + 1.3f * (float)PlaceDress.ScarpFlute(along * 0.6 + 11, 13);
                Vector3 toe = At(along, foot - 5 - 0.8 * PlaceDress.ScarpFlute(along * 0.45, 12));
                toe.y = _ground(toe.x, toe.z) - 0.3f;
                pts[i, 0] = toe;
                float last = 0f;
                for (int k = 0; k < beds; k++)
                {
                    // (each bed's own height along the face: they thicken, thin and pinch out; none ruled)
                    float bed = k == 0 || k == beds - 1 ? rise[k] : Mathf.Clamp(rise[k] + 0.1f * (float)PlaceDress.ScarpFlute(along * 0.17 + 40, k + 7), last + 0.015f, 0.97f);
                    last = bed;
                    Vector3 p = At(along, foot + 0.5 + FaceDepth * bed + (k == 0 ? 0 : PlaceDress.ScarpFlute(along, k)) - (k % 2 == 1 ? 0.6 : 0));
                    float y = Mathf.Lerp(lowY + heap, browY, bed);
                    p.y = Mathf.Lerp(_ground(p.x, p.z) - 0.6f, y, taper);
                    pts[i, 1 + k] = p;
                }
                brow.y = Mathf.Lerp(_ground(brow.x, brow.z) - 0.6f, browY, taper);
                pts[i, rows - 1] = brow;
            }
            Vector3 toField = -At(0, 1) + Vector3.up * 0.3f;
            Kit.Begin("scarp face");
            // (blocks fallen from the cut, lying on the slope under it: more under the gullies' mouths, none alike)
            for (double along = FaceFrom + 70; along < FaceTo - 70; along += R(14f, 34f))
            {
                double foot = PlaceDress.ScarpEdge(along) + FaceFoot + PlaceDress.ScarpNotch(along) * 0.4;
                Heap(At(along, foot - R(1f, 7f)), 300 + (int)along, R(1.2f, 2.2f));
            }
            for (int i = 0; i < n; i++)
            {
                float a0 = (float)(i * step), a1 = (float)((i + 1) * step);
                for (int k = 0; k + 1 < rows; k++)
                {
                    bool heaps = k == 0, cap = k + 2 == rows;
                    Vector3 a = pts[i, k], b = pts[i + 1, k], d = pts[i + 1, k + 1], e = pts[i, k + 1];
                    float v0 = cap ? 0f : a.y, v1 = cap ? Vector3.Distance(a, e) : e.y;
                    Kit.Patch(heaps || cap ? "loessfall" : k % 2 == 1 ? "loessface" : "loessband", a, b, d, e, cap ? Vector3.up : toField,
                        new Vector2(a0, v0), new Vector2(a1, cap ? 0f : b.y), new Vector2(a1, cap ? v1 : d.y), new Vector2(a0, v1));
                }
            }
        }
    }
}
