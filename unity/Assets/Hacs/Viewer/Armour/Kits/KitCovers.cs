using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// What a kit's fixed, closed pieces hide of the man under them (<see cref="KitCover"/>): the triangles of his skin and of the clothes lofted on him that
    /// lie wholly inside a cover are left out, so nothing is there to come through. The covers are shares of a bone and an arc round it, so one kit's fit any
    /// man's bones. No UnityEngine here.
    /// </summary>
    public static class KitCovers
    {
        /// <summary>A cover reaches only what rides its own bone by this share: an arm hanging beside the chest is not under the breastplate, nor a thigh over the boot's foot.</summary>
        public const double Rides = 0.05;

        /// <summary>Which points of a finished body are inside a cover. <paramref name="frames"/>: the bones it was lofted on; <paramref name="regions"/>: each point's role ("skin" his own).</summary>
        public static bool[] Inside(float[] positions, string[] regions, int[] skinIndex, float[] skinWeight, BoneFrame[] frames, KitCover[] covers)
        {
            var inside = new bool[regions.Length];
            foreach (KitCover cover in covers)
            {
                BoneFrame f = frames[cover.Bone];
                D3 along = D3.Sub(f.End, f.Origin);
                double length = D3.Length(along);
                if (length < 1e-6) continue;
                D3 axis = D3.Scale(along, 1 / length), left = f.Z.Z >= 0 ? f.Z : D3.Scale(f.Z, -1);
                bool round = cover.ArcTo - cover.ArcFrom >= 2 * Math.PI - 1e-6;
                for (int v = 0; v < inside.Length; v++)
                {
                    if (inside[v] || (!cover.Clothes && regions[v] != "skin")) continue;
                    bool rides = false;
                    for (int s = v * 4; s < v * 4 + 4; s++) rides |= skinIndex[s] == cover.Bone && skinWeight[s] >= Rides;
                    if (!rides) continue;
                    D3 p = D3.Sub(new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), f.Origin);
                    double t = D3.Dot(p, axis) / length;
                    if (t < cover.From || t > cover.To) continue;
                    if (!round)
                    {
                        double at = Math.Atan2(D3.Dot(p, left), D3.Dot(p, f.X)), past = at - cover.ArcFrom;
                        past -= Math.Floor(past / (2 * Math.PI)) * 2 * Math.PI;
                        if (past > cover.ArcTo - cover.ArcFrom) continue;
                    }
                    inside[v] = true;
                }
            }
            return inside;
        }

        /// <summary>The triangles not wholly inside; <paramref name="order"/>: the points they still use, in order, and <paramref name="indices"/> into those.</summary>
        public static int[] Kept(int[] indices, bool[] inside, out int[] order)
        {
            var kept = new List<int>(indices.Length);
            var used = new int[inside.Length];
            for (int v = 0; v < used.Length; v++) used[v] = -1;
            var points = new List<int>();
            for (int t = 0; t < indices.Length; t += 3)
            {
                if (inside[indices[t]] && inside[indices[t + 1]] && inside[indices[t + 2]]) continue;
                for (int c = 0; c < 3; c++)
                {
                    int v = indices[t + c];
                    if (used[v] < 0) { used[v] = points.Count; points.Add(v); }
                    kept.Add(used[v]);
                }
            }
            order = points.ToArray();
            return kept.ToArray();
        }

        /// <summary>
        /// Draws a finished body's cloth in under the plates over it, in place: each point towards its bone's line by its tuck, as far as it rides that bone. Hose laid on the flesh stood
        /// out through a hoop or the edge of a cuisse as the limb bent; drawn in it still fills what is seen between them. And a limb thicker (<paramref name="girth"/>, over the kit's
        /// body's) than a kit is ever let out (<paramref name="most"/>) is drawn in to that: a very heavy man's hose stood out over his plates.
        /// </summary>
        public static void TuckIn(float[] positions, int[] skinIndex, float[] skinWeight, BoneFrame[] frames, KitTuck[] tucks, double[] girth = null, double most = KitWearer.GirthMost)
        {
            foreach (KitTuck tuck in tucks)
            {
                BoneFrame f = frames[tuck.Bone];
                D3 along = D3.Sub(f.End, f.Origin);
                double length = D3.Length(along);
                if (length < 1e-6) continue;
                D3 axis = D3.Scale(along, 1 / length);
                double over = girth == null ? 0 : Math.Max(0, 1 - most / Math.Max(girth[tuck.Bone], 1e-3));
                for (int v = 0; v < positions.Length / 3; v++)
                {
                    double rides = 0;
                    for (int s = v * 4; s < v * 4 + 4; s++) if (skinIndex[s] == tuck.Bone) rides += skinWeight[s];
                    if (rides <= 0) continue;
                    D3 p = D3.Sub(new D3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), f.Origin);
                    double at = D3.Dot(p, axis), t = at / length;
                    double share = Math.Max(0, Math.Min(1, Math.Min(t - tuck.From, tuck.To - t) / KitTuck.Ease));
                    if (share <= 0) continue;
                    D3 off = D3.Sub(p, D3.Scale(axis, at));
                    double r = D3.Length(off);
                    if (r < 1e-6) continue;
                    // (never more than half way in)
                    off = D3.Scale(off, Math.Min(0.5, (tuck.By / r + (tuck.Whole ? over : 0)) * share * Math.Min(1, rides)));
                    positions[v * 3] -= (float)off.X;
                    positions[v * 3 + 1] -= (float)off.Y;
                    positions[v * 3 + 2] -= (float)off.Z;
                }
            }
        }

        /// <summary>An array of <paramref name="width"/> values a point, of the points in <paramref name="order"/> (null stays null).</summary>
        public static T[] Pick<T>(T[] values, int[] order, int width)
        {
            if (values == null) return null;
            var picked = new T[order.Length * width];
            for (int i = 0; i < order.Length; i++) Array.Copy(values, order[i] * width, picked, i * width, width);
            return picked;
        }
    }

    /// <summary>A stretch of cloth drawn in under a kit's plates (<see cref="KitCovers.TuckIn"/>): shares along a bone, and how far in (m), eased over <see cref="Ease"/> at either end.</summary>
    public struct KitTuck
    {
        public const double Ease = 0.08;
        public int Bone;
        public double From, To, By;
        /// <summary>Where the wearer is drawn in to the kit's own most: one tuck of those that overlap along a bone.</summary>
        public bool Whole;
    }
}
