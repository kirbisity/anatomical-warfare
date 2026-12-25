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
        public static float FaceFoot = 7f, FaceDepth = 9f, FaceFrom = -720f, FaceTo = 760f;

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
                float fallen = Mathf.Min(1.5f + 0.5f * W(2.1f, 5), top * 0.5f);
                var d = new float[rows]; var y = new float[rows];
                d[0] = 6f + 1f * W(1.7f, 3); y[0] = float.NaN;
                d[1] = 3.3f + 0.3f * W(2.3f, 4); y[1] = fallen;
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
            // ---- the corner platforms: round, a little over the wall, their own skirts
            Kit.Begin("steppe fort corners");
            for (int k = 0; k < towers.Count; k++)
            {
                Vector3 p = at[towers[k]];
                p.y = _ground(p.x, p.z);
                Kit.Cylinder("loesswall", p + Vector3.down, 5.8f, FortWall + 3.2f, 10, 4.4f);
                Kit.Blob("loessfall", p + Vector3.up * (FortWall + 2.15f), new Vector3(4.5f, 0.9f, 4.5f), k * 37f, 0.12f, 41 + k);
                Kit.Blob("loessfall", p + Vector3.down * 0.3f, new Vector3(9.5f, 2.8f, 9.5f), k * 53f, 0.22f, 47 + k);
            }
            // ---- earth fallen from the face, in heaps at the foot
            Kit.Begin("steppe fort falls", low: true);
            for (int k = 0; k < 12; k++)
            {
                int i = Pick(count);
                if (gate[i] < 8f) continue;
                Vector3 p = at[i] + outs[i] * R(3.6f, 5.2f);
                p.y = _ground(p.x, p.z) - 0.25f;
                Kit.Blob("loessfall", p, new Vector3(R(2.5f, 4.5f), R(0.8f, 1.7f), R(2f, 3.5f)), R(0f, 360f), 0.25f, 60 + k);
            }
            // ---- the gate: the way 4.4 m wide and 8 m deep between two piers, the doors set back in it (one leaf swung in), the timber tower over, tiled
            Kit.Begin("steppe fort gate");
            Vector3 front = turn * Vector3.back, across = turn * Vector3.right;
            Vector3 g = centre + front * half;
            g.y = _ground(g.x, g.z);
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                Kit.Box("loesswall", g + across * (sgn * 4.3f) + Vector3.down, new Vector3(4.2f, 9.8f, 8f), yaw);
                Kit.Blob("loessfall", g + front * 4.4f + across * (sgn * 5.6f) + Vector3.down * 0.3f, new Vector3(4f, 1.7f, 3f), yaw, 0.25f, 80 + sgn);
            }
            Kit.Box("loesswall2", g + Vector3.up * 4.6f, new Vector3(4.6f, 4.2f, 8f), yaw, true);
            Kit.Box("darkwood", g - front * 2f - across * 1.1f, new Vector3(2.2f, 4.6f, 0.18f), yaw);
            Kit.Box("darkwood", g - front * 3.1f + across * 2.05f, new Vector3(0.18f, 4.6f, 2.2f), yaw);
            Kit.Box("darkwood", g + Vector3.up * 8.8f, new Vector3(10.5f, 2.9f, 6f), yaw);
            Kit.Hip("tiles", g + Vector3.up * 11.7f, 12.5f, 7.5f, 0f, 2.3f, 0.9f, yaw);
            Vector3 pole = g + Vector3.up * 8.8f + across * 6.6f + front * 2f;
            Kit.Pole("darkwood", pole, pole + Vector3.up * 7f, 0.07f, 0.05f, 5);
            Kit.Box("standard", pole + Vector3.up * 5.2f + across * 0.95f, new Vector3(1.8f, 1.5f, 0.03f), yaw);
            // ---- the beacon towers on the brow, 600 m apart along the scarp; the nearest alight, its smoke one leaning column
            for (int b = 0; b < 3; b++)
            {
                double along = 70 + (b - 1) * 620.0, acrossM = PlaceDress.ScarpEdge(along) + 75;
                double c = Math.Cos(PlaceDress.ScarpTurn), sn = Math.Sin(PlaceDress.ScarpTurn);
                float x = (float)(along * c + acrossM * sn), z = (float)(acrossM * c - along * sn);
                Kit.Begin("beacon tower");
                Vector3 foot = On(x, z) + Vector3.down * 1.5f;
                Kit.Cylinder("loesswall", foot, 6.2f, 11.5f, 4, 4.3f);
                Kit.Cylinder("loesswall2", foot + Vector3.up * 11.5f, 4.6f, 1.1f, 4, 4.6f);
                Kit.Blob("loessfall", foot + Vector3.up * 1.2f, new Vector3(10f, 2.6f, 10f), b * 31f, 0.2f, 90 + b);
                if (b == 1) Fires.Add(new Burning { At = foot + Vector3.up * 12.8f, Fire = 0f, Column = 2.6f, Smoke = new Color(0.5f, 0.48f, 0.46f, 0.6f), Thick = 1f });
            }
        }

        /// <summary>
        /// The scarp's bare cut face: loess stands in a wall where it is undercut, in bands (old soils darker and harder, standing a little proud), fluted by the
        /// rain and notched by gullies. Laid from the scarp's foot (PlaceDress.ScarpEdge) to its brow, before the Terrain's slope, with the brow's flat carried
        /// back to the terrace; tapered into the ground at each end.
        /// </summary>
        private void ScarpFace()
        {
            double c = Math.Cos(PlaceDress.ScarpTurn), sn = Math.Sin(PlaceDress.ScarpTurn);
            Vector3 At(double along, double across) => new Vector3((float)(along * c + across * sn), 0f, (float)(across * c - along * sn));
            float[] rise = { 0f, 0.13f, 0.29f, 0.43f, 0.62f, 0.8f, 1f };
            const double step = 7;
            int n = (int)((FaceTo - FaceFrom) / step), rows = rise.Length + 1;
            var pts = new Vector3[n + 1, rows];
            for (int i = 0; i <= n; i++)
            {
                double along = FaceFrom + i * step, edge = PlaceDress.ScarpEdge(along), foot = edge + FaceFoot + PlaceDress.ScarpNotch(along) * 0.6;
                float taper = Ease((float)Math.Min(along - FaceFrom, FaceTo - along) / 60f);
                Vector3 low = At(along, foot), brow = At(along, edge + 36);
                float lowY = _ground(low.x, low.z) - 1.5f, browY = _ground(brow.x, brow.z) + 0.25f;
                for (int k = 0; k < rows; k++)
                {
                    Vector3 p;
                    float y;
                    if (k < rise.Length)
                    {
                        p = At(along, foot + FaceDepth * rise[k] + (k == 0 ? 0 : PlaceDress.ScarpFlute(along, k)) - (k % 2 == 1 ? 0.7 : 0));
                        // (each band's bed dips and rises along the face: no ruled stripes)
                        float bed = k == 0 || k == rise.Length - 1 ? rise[k] : rise[k] + 0.03f * (float)PlaceDress.ScarpFlute(along * 0.17 + 40, k + 7);
                        y = Mathf.Lerp(lowY, browY, bed);
                    }
                    else { p = brow; y = browY; }
                    p.y = Mathf.Lerp(_ground(p.x, p.z) - 0.6f, y, taper);
                    pts[i, k] = p;
                }
            }
            Vector3 toField = -At(0, 1) + Vector3.up * 0.3f;
            Kit.Begin("scarp face");
            for (int i = 0; i < n; i++)
            {
                float a0 = (float)(i * step), a1 = (float)((i + 1) * step);
                for (int k = 0; k + 1 < rows; k++)
                {
                    bool cap = k + 1 == rows - 1;
                    Vector3 a = pts[i, k], b = pts[i + 1, k], d = pts[i + 1, k + 1], e = pts[i, k + 1];
                    float v0 = cap ? 0f : a.y, v1 = cap ? Vector3.Distance(a, e) : e.y;
                    Kit.Patch(cap ? "loessfall" : k % 2 == 0 ? "loessface" : "loessband", a, b, d, e, cap ? Vector3.up : toField,
                        new Vector2(a0, v0), new Vector2(a1, cap ? 0f : b.y), new Vector2(a1, cap ? v1 : d.y), new Vector2(a0, v1));
                }
            }
        }
    }
}
