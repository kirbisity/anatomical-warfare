using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// A lofted skirt (a robe's, a coat's, a fauld's, a tunic's) hung on bones of its own (<see cref="SkirtBones"/>), in place of a share of the pelvis and whichever
    /// thigh is nearest. Every layer of it takes the same share of the same panels by its place round and down, so the layers move as one and none comes
    /// through another. Which points are a skirt's is known by the bones the loft lets them take. No UnityEngine here.
    /// </summary>
    public static class LoftSkirts
    {
        /// <summary>The bones a loft gives a skirt's points: the pelvis and the thighs, and the shins with them on a close robe.</summary>
        private const int Hanging = 1 << Rig.Pelvis | 1 << Rig.LThigh | 1 << Rig.RThigh, HangingLow = Hanging | 1 << Rig.LShin | 1 << Rig.RShin;

        /// <summary>The figures of it (m, and degrees round), for a man of <see cref="Thigh"/>.</summary>
        public static class Spec
        {
            /// <summary>From where over the hip joints, down to where under them, the cloth passes from the pelvis to its panels; and either side of the knee.</summary>
            public const double Waist = 0.05, Hip = -0.10, Knee = 0.07;
            /// <summary>Where round, from the middle before and from the middle behind, the cloth passes from a leg's panel to its flank, which goes with the leg whichever way it
            /// moves (its own bones); and how far either side of the middle from one leg's panel to the other's.</summary>
            public const double FlankFrom = 55, FlankFull = 88, Middle = 10;
            /// <summary>A skirt shorter than this below the hips (two thirds of the thigh) is left on the thighs: a tunic's or a jacket's, and the laced plates of a samurai's
            /// kusazuri or a tasset, whose stiff panels go with one thigh each and crumple hung between the two.</summary>
            public const double Least = 0.29;
            /// <summary>What is left of a skirt point's own looseness: its swing is its bones' now, the shader's a stir of the wind.</summary>
            public const double Stir = 0.3;
            /// <summary>How much of the trousers above a robe's hem (shin lengths) keeps its own colour, the rest under it in the robe's.</summary>
            public const double HemShows = 0.12;
            /// <summary>What a long skirt hides (<see cref="Within"/>): how far under its own top, how far over its hem (the legs are seen there), how far off its cloth may be, and how far a leg may stand out past it.</summary>
            public const double Inside = 0.04, Seat = 0.12, Hem = 0.16, Reach = 0.16, Round = 0.04;
            /// <summary>The thigh the figures are given for.</summary>
            public const double Thigh = 0.426888;
        }

        private const double HungFlank = 0.7;

        /// <summary>The switch, read by each build of a man's clothes (<c>-hacsNoSkirtBones</c> turns it off, BodyRenderer: his skirts then ride his pelvis and thighs).</summary>
        public static bool On = true;

        public static bool IsSkirt(int boneMask) => boneMask == Hanging || boneMask == HangingLow;

        /// <summary>
        /// Hangs the skirt points of a finished body (<paramref name="masks"/>: the bones each may take) on the skirt's bones, their weights rewritten in place, and
        /// returns the bones; null, and nothing changed, where he has no skirt long enough.
        /// </summary>
        /// <param name="positions">The points as lofted, in the JS world's axes; <paramref name="frames"/>: the bones they were lofted on.</param>
        public static SkirtBones Hang(float[] positions, int[] masks, BoneFrame[] frames, int[] skinIndex, float[] skinWeight)
        {
            double k = D3.Length(D3.Sub(frames[Rig.LThigh].End, frames[Rig.LThigh].Origin)) / Spec.Thigh, hip = (frames[Rig.LThigh].Origin.Y + frames[Rig.RThigh].Origin.Y) / 2, hem = double.PositiveInfinity;
            var skirt = new List<int>();
            for (int v = 0; v < masks.Length; v++)
            {
                if (!IsSkirt(masks[v])) continue;
                skirt.Add(v);
                hem = Math.Min(hem, positions[v * 3 + 1]);
            }
            if (skirt.Count == 0 || hip - hem < Spec.Least * k) return null;
            double knee = (frames[Rig.LShin].Origin.Y + frames[Rig.RShin].Origin.Y) / 2;
            D3 middle = frames[Rig.Pelvis].Origin;
            var shares = new double[Rig.BoneCount + SkirtBones.Count];
            foreach (int v in skirt)
            {
                Array.Clear(shares, 0, shares.Length);
                double y = positions[v * 3 + 1], round = Math.Atan2(positions[v * 3 + 2] - middle.Z, positions[v * 3] - middle.X) * 180 / Math.PI;
                double below = 1 - Smooth(hip + Spec.Hip * k, hip + Spec.Waist * k, y), shin = 1 - Smooth(knee - Spec.Knee * k, knee + Spec.Knee * k, y);
                shares[Rig.Pelvis] = 1 - below;
                // (round: 0 ahead, positive to the left)
                double at = Math.Abs(round), edge = at < 90 ? at : 180 - at, flank = Smooth(Spec.FlankFrom, Spec.FlankFull, edge), left = Smooth(-Spec.Middle, Spec.Middle, edge * Math.Sign(round));
                for (int leg = 0; leg < 2; leg++)
                {
                    double share = below * (leg == 0 ? left : 1 - left);
                    int panel = Rig.BoneCount + leg * 4 + (at < 90 ? 0 : 2);
                    shares[panel] = share * (1 - flank) * (1 - shin);
                    // (below the knee a flank goes as much with the cloth before and behind it, which hangs, as with a shin drawn back under him)
                    double hung = share * flank * shin * HungFlank;
                    shares[panel + 1] = share * (1 - flank) * shin + hung / 2;
                    shares[Rig.BoneCount + leg * 4 + (at < 90 ? 2 : 0) + 1] = hung / 2;
                    shares[leg == 0 ? Rig.LThigh : Rig.RThigh] = share * flank * (1 - shin);
                    shares[leg == 0 ? Rig.LShin : Rig.RShin] = share * flank * shin - hung;
                }
                Write(shares, v, skinIndex, skinWeight);
            }
            return new SkirtBones(frames, hem);
        }

        /// <summary>
        /// Marks (1) the points well above its hem that lie inside a long skirt, as cut: the legs and the trousers' seat. It hangs as one tube that parts nowhere, so they are seen
        /// only where they come out through it. What is worn over it (a jacket's hem, a belt) lies outside its nearest cloth and is left.
        /// </summary>
        public static void Within(float[] positions, float[] normals, int[] masks, string[] roles, Dictionary<int, string> worn, BoneFrame[] frames, byte[] inside)
        {
            double hip = (frames[Rig.LThigh].Origin.Y + frames[Rig.RThigh].Origin.Y) / 2, knee = (frames[Rig.LShin].Origin.Y + frames[Rig.RShin].Origin.Y) / 2, k = (hip - knee) / Spec.Thigh;
            double hem = double.PositiveInfinity, top = double.NegativeInfinity;
            var skirt = new List<int>();
            for (int v = 0; v < masks.Length; v++)
            {
                if (!IsSkirt(masks[v])) continue;
                skirt.Add(v);
                hem = Math.Min(hem, positions[v * 3 + 1]);
                top = Math.Max(top, positions[v * 3 + 1]);
            }
            // (only under a skirt past the knee: under a shorter one the thigh is seen)
            if (skirt.Count == 0 || hem > knee - Spec.Knee * k) return;
            double low = hem + Spec.Hem * k, high = top - Spec.Inside * k;
            for (int v = 0; v < masks.Length; v++)
            {
                double x = positions[v * 3], y = positions[v * 3 + 1], z = positions[v * 3 + 2], near = Spec.Reach * Spec.Reach;
                // (a coarse robe's flat sides cut inside the round of the legs they were laid on: a leg, or the trousers on it, is under it all the same)
                bool leg = roles[v] == "kit" || roles[v] == "skin" || roles[v] == "top" && worn.TryGetValue(v, out string part) && (part.EndsWith("Thigh", StringComparison.Ordinal) || part.EndsWith("Shin", StringComparison.Ordinal));
                // (and the seat of his trousers over the skirt's own top, under the robe's body: from twelve metres off its black came through the waist in rags)
                if (y < low || y > (leg ? high + (Spec.Inside + Spec.Seat) * k : high) || inside[v] != 0 || IsSkirt(masks[v])) continue;
                int at = -1;
                foreach (int s in skirt)
                {
                    double dx = positions[s * 3] - x, dy = positions[s * 3 + 1] - y, dz = positions[s * 3 + 2] - z, d = dx * dx + dy * dy + dz * dz;
                    if (d < near) { near = d; at = s; }
                }
                if (at >= 0 && (x - positions[at * 3]) * normals[at * 3] + (y - positions[at * 3 + 1]) * normals[at * 3 + 1] + (z - positions[at * 3 + 2]) * normals[at * 3 + 2] < (leg ? Spec.Round : 0)) inside[v] = 1;
            }
        }

        /// <summary>The stiff bodies but the skirts': <see cref="Hang"/> has given those their weights, each point by its place, as the cloth under it.</summary>
        public static int[] NotSkirt(int[] stiff, int[] masks)
        {
            var kept = (int[])stiff.Clone();
            for (int v = 0; v < kept.Length; v++) if (IsSkirt(masks[v])) kept[v] = 0;
            return kept;
        }

        /// <summary>The skirts' points made as much less loose as their bones do the swinging of them (<see cref="Spec.Stir"/>).</summary>
        public static void Settle(float[] sway, int[] masks)
        {
            for (int v = 0; sway != null && v < sway.Length; v++) if (IsSkirt(masks[v])) sway[v] = (float)(sway[v] * Spec.Stir);
        }

        private static double Smooth(double from, double to, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>The four largest shares, summed to one.</summary>
        private static void Write(double[] shares, int v, int[] skinIndex, float[] skinWeight)
        {
            double total = 0;
            for (int slot = 0; slot < 4; slot++)
            {
                int most = 0;
                for (int bone = 1; bone < shares.Length; bone++) if (shares[bone] > shares[most]) most = bone;
                skinIndex[v * 4 + slot] = most;
                skinWeight[v * 4 + slot] = (float)shares[most];
                total += shares[most];
                shares[most] = 0;
            }
            for (int slot = 0; slot < 4; slot++) skinWeight[v * 4 + slot] = (float)(skinWeight[v * 4 + slot] / total);
        }
    }
}
