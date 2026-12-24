using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The wide legs of long hakama on a man who is down. Cut twice as wide as the leg, each stood round it like a pipe wherever it lay; here the cloth has bones of its own (four of
    /// <see cref="SkirtBones"/>' eight, he wears no skirt), which are his leg's own maps while he is up, and as he lies are pressed flat towards the ground about the leg's line: over
    /// the leg above, under it below, as wide as it was across. No UnityEngine here.
    /// </summary>
    public static class LegCloth
    {
        /// <summary>
        /// Marks (1), as cut, the skin of his hips and thighs under long hakama, from the waist to below the knee: they open at the hips' sides as they are worn, over the robe tucked into them,
        /// and bare skin showed there as a thigh came forward.
        /// </summary>
        public static void Within(float[] positions, string[] roles, BoneFrame[] frames, byte[] inside)
        {
            double top = frames[Rig.LThigh].Origin.Y + 0.14, low = frames[Rig.LShin].Origin.Y - 0.12, aside = System.Math.Abs(frames[Rig.LThigh].Origin.Z) + 0.17;
            for (int v = 0; v < roles.Length; v++)
                if (roles[v] == "skin" && positions[v * 3 + 1] < top && positions[v * 3 + 1] > low && System.Math.Abs(positions[v * 3 + 2]) < aside) inside[v] = 1;
        }

        /// <summary>What is left of the cloth's height over a leg flat on the ground: down to a finger off the thigh, and off the shin.</summary>
        public const double Thigh = 0.75, Shin = 0.70;
        /// <summary>From this of a limb's level share (the sine of its slope from plumb) to this, its cloth lies.</summary>
        private const double LevelFrom = 0.5, LevelFull = 0.85;

        /// <summary>Hands the legs' cloth (<paramref name="roles"/>, but his skin) from his thighs and shins to its own bones, in place; false, and nothing changed, for none.</summary>
        public static bool Hang(string[] roles, int[] skinIndex, float[] skinWeight)
        {
            bool any = false;
            for (int v = 0; v < roles.Length; v++)
            {
                if (roles[v] != "kit" && roles[v] != "trim2") continue;
                for (int s = v * 4; s < v * 4 + 4; s++)
                {
                    int slot = SlotOf(skinIndex[s]);
                    if (slot < 0 || skinWeight[s] <= 0) continue;
                    skinIndex[s] = slot;
                    any = true;
                }
            }
            return any;
        }

        /// <summary>The bone the cloth of a leg's bone hangs on, -1 for any other bone's.</summary>
        public static int SlotOf(int bone) => bone == Rig.LThigh ? Rig.BoneCount : bone == Rig.LShin ? Rig.BoneCount + 1 : bone == Rig.RThigh ? Rig.BoneCount + 4 : bone == Rig.RShin ? Rig.BoneCount + 5 : -1;

        /// <summary>The cloth's bones after the rig's 17 in <paramref name="into"/>; the four of the eight no cloth hangs on are the thighs' and shins' again.</summary>
        public static void Pose(BoneFrame[] frames, Affine[] into)
        {
            for (int leg = 0; leg < 2; leg++)
            {
                int thigh = leg == 0 ? Rig.LThigh : Rig.RThigh, shin = leg == 0 ? Rig.LShin : Rig.RShin, at = Rig.BoneCount + leg * 4;
                // (a man on his hands and knees is up: his thighs stand)
                double lies = 1 - KitBones.Upright(Math.Max(frames[Rig.Pelvis].Y.Y, D3.Normalize(D3.Sub(frames[thigh].Origin, frames[shin].Origin)).Y));
                into[at] = Pressed(into[thigh], frames[thigh], Thigh, lies);
                into[at + 1] = Pressed(into[shin], frames[shin], Shin, lies);
                into[at + 2] = into[thigh];
                into[at + 3] = into[shin];
            }
        }

        /// <summary>The bone's map, then pressed to <paramref name="left"/> of its height square to the limb's own line.</summary>
        private static Affine Pressed(in Affine bone, in BoneFrame limb, double left, double lies)
        {
            if (lies <= 0) return bone;
            D3 along = D3.Normalize(D3.Sub(limb.End, limb.Origin)), up = D3.Sub(new D3(0, 1, 0), D3.Scale(along, along.Y));
            double level = D3.Length(up), t = Math.Max(0, Math.Min(1, (level - LevelFrom) / (LevelFull - LevelFrom)));
            if (t <= 0) return bone;
            up = D3.Scale(up, 1 / level);
            double by = (left - 1) * lies * t * t * (3 - 2 * t);
            D3 Press(D3 v) => D3.Add(v, D3.Scale(up, by * D3.Dot(v, up)));
            return new Affine { X = Press(bone.X), Y = Press(bone.Y), Z = Press(bone.Z), T = D3.Add(limb.Origin, Press(D3.Sub(bone.T, limb.Origin))) };
        }
    }
}
