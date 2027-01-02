using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The bodies the armour kits are modelled on (a kit file's <c>body</c>): the bind frames of its skin and its girths, as the page's own code makes them
    /// (unity/Tools~/blender/assets/armour/common/dump_body.mjs: Li Rusong's preset, 1.7424 m drawn), and a wearer's girth against it.
    /// </summary>
    public static class KitBodies
    {
        // each bone's x, y, z axes and origin
        private static readonly double[] StandardRows =
        {
            1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0.923472, 0, // pelvis
            1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 1.09283, 0, // spine
            1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 1.24338, 0, // chest
            0.995094, -0.098932, 0, 0.098932, 0.995094, 0, 0, 0, 1, 0, 1.39392, 0, // neck
            0.995094, -0.098932, 0, 0.098932, 0.995094, 0, 0, 0, 1, 0.020909, 1.60423, 0, // head
            1, 0, 0, 0, -0.230345, 0.973109, 0, -0.973109, -0.230345, 0, 1.39392, 0, // lClavicle
            1, 0, 0, 0, -0.982661, 0.185411, 0, -0.185411, -0.982661, 0, 1.35036, 0.184022, // lUpperArm
            1, 0, 0, 0, -0.983001, 0.183601, 0, -0.183601, -0.983001, 0, 1.04645, 0.241366, // lForearm
            1, 0, 0, 0, -0.230345, -0.973109, 0, 0.973109, -0.230345, 0, 1.39392, 0, // rClavicle
            1, 0, 0, 0, -0.982661, -0.185411, 0, 0.185411, -0.982661, 0, 1.35036, -0.184022, // rUpperArm
            1, 0, 0, 0, -0.983001, -0.183601, 0, 0.183601, -0.983001, 0, 1.04645, -0.241366, // rForearm
            0.996098, -0.088207, -0.002756, -0.088225, -0.99458, -0.055011, 0.002111, 0.05504, -0.998482, 0, 0.923472, 0.093218, // lThigh
            0.997799, -0.066288, -0.001544, -0.066226, -0.997463, 0.026125, -0.003272, -0.025966, -0.999657, -0.037665, 0.498868, 0.069733, // lShin
            0, 1, 0, 0.999998, 0, -0.001851, -0.001851, 0, -0.999998, -0.066053, 0.071297, 0.080932, // lFoot
            0.996098, -0.088207, 0.00276, -0.088225, -0.994576, 0.055094, -0.002115, -0.055122, -0.998477, 0, 0.923472, -0.093218, // rThigh
            0.997799, -0.066289, 0.001546, -0.066226, -0.997463, -0.026125, 0.003274, 0.025965, -0.999657, -0.037665, 0.49887, -0.069698, // rShin
            0, 1, 0, 0.999998, 0, 0.001854, 0.001854, 0, -0.999998, -0.066053, 0.071299, -0.080897, // rFoot
        };

        private const double StandardHead = 0.095832, StandardForearm = 0.327397, StandardNeck = 0.210308, StandardHeight = 1.7424;

        /// <summary>The standard's body.segments skinRadius: trunk, upper arm, forearm, thigh, shank (m).</summary>
        private static readonly double[] StandardGirth = { 0.153874, 0.045817, 0.037929, 0.065717, 0.049682 };

        /// <summary>
        /// A kit file's <c>body</c> when it is modelled on the standard man as <see cref="BodyForm"/> mends him (the dump made by unity/dotnet-body/tools/mended_dump.py):
        /// the same bind frames and girths, the skin's shape the game now draws. Under a kit of the plain "standard" the man keeps the old skin.
        /// </summary>
        public const string Mended = "standard-mended";

        private static BoneFrame[] _standard;

        /// <summary>A body's bind frames and its head's radius, or null for a name not known.</summary>
        public static BoneFrame[] Bind(string body, out double head)
        {
            head = StandardHead;
            return body == "standard" || body == Mended ? _standard ??= Standard() : null;
        }

        /// <summary>The bind frames, the head's radius and the girths of the body a kit was made on: its own, or one named here; null for a name not known.</summary>
        public static BoneFrame[] Bind(KitFile kit, out double head, out double[] girths)
        {
            girths = kit.Own?.Girths ?? StandardGirth;
            if (kit.Own == null) return Bind(kit.Body, out head);
            head = kit.Own.Head;
            return Frames(kit.Own.Rows, kit.Own.Neck, kit.Own.Head, kit.Own.Forearm, kit.HeightM);
        }

        private static BoneFrame[] Standard() => Frames(StandardRows, StandardNeck, StandardHead, StandardForearm, StandardHeight);

        private static BoneFrame[] Frames(double[] rows, double neck, double head, double forearm, double height)
        {
            var frames = new BoneFrame[Rig.BoneCount];
            D3 At(int i) => new D3(rows[i], rows[i + 1], rows[i + 2]);
            for (int bone = 0; bone < Rig.BoneCount; bone++)
                frames[bone] = new BoneFrame { X = D3.Normalize(At(bone * 12)), Y = D3.Normalize(At(bone * 12 + 3)), Z = D3.Normalize(At(bone * 12 + 6)), Origin = At(bone * 12 + 9) };
            void Ends(int bone, int next) => frames[bone].End = frames[next].Origin;
            void Reaches(int bone, double length) => frames[bone].End = D3.Add(frames[bone].Origin, D3.Scale(frames[bone].Y, length));
            Ends(Rig.Pelvis, Rig.Spine);
            Ends(Rig.Spine, Rig.Chest);
            Ends(Rig.Chest, Rig.Neck);
            Reaches(Rig.Neck, neck * 0.55);
            Reaches(Rig.Head, head);
            Ends(Rig.LClavicle, Rig.LUpperArm);
            Ends(Rig.LUpperArm, Rig.LForearm);
            Reaches(Rig.LForearm, forearm);
            Ends(Rig.RClavicle, Rig.RUpperArm);
            Ends(Rig.RUpperArm, Rig.RForearm);
            Reaches(Rig.RForearm, forearm);
            Ends(Rig.LThigh, Rig.LShin);
            Ends(Rig.LShin, Rig.LFoot);
            Reaches(Rig.LFoot, 0.16 * height / 1.8);
            Ends(Rig.RThigh, Rig.RShin);
            Ends(Rig.RShin, Rig.RFoot);
            Reaches(Rig.RFoot, 0.16 * height / 1.8);
            return frames;
        }

        /// <summary>How much wider the man is than the body a kit was made on (<paramref name="on"/>: its five girths; null, the standard's) at each of the rig's bones (his neck, shoulders and feet: the same).</summary>
        public static double[] GirthOf(BodyRecord body, double[] on = null)
        {
            var girth = new double[Rig.BoneCount];
            for (int bone = 0; bone < girth.Length; bone++) girth[bone] = 1;
            double Of(int segment, int standard) => body.SkinRadius(segment) > 0 ? body.SkinRadius(segment) / (on ?? StandardGirth)[standard] : 1;
            girth[Rig.Pelvis] = girth[Rig.Spine] = girth[Rig.Chest] = Of(BodyRecord.TrunkSegment, 0);
            girth[Rig.LUpperArm] = Of(BodyRecord.LUpperArmSegment, 1);
            girth[Rig.RUpperArm] = Of(BodyRecord.RUpperArmSegment, 1);
            girth[Rig.LForearm] = Of(BodyRecord.LForearmSegment, 2);
            girth[Rig.RForearm] = Of(BodyRecord.RForearmSegment, 2);
            girth[Rig.LThigh] = Of(BodyRecord.LThighSegment, 3);
            girth[Rig.RThigh] = Of(BodyRecord.RThighSegment, 3);
            girth[Rig.LShin] = Of(BodyRecord.LShankSegment, 4);
            girth[Rig.RShin] = Of(BodyRecord.RShankSegment, 4);
            return girth;
        }
    }
}
