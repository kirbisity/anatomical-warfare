using System;

namespace Hacs.Viewer
{
    /// <summary>A limb a hung piece may not enter: a tapered capsule on a bone, in the bind pose, its radii the limb with its clothes and a gap (m).</summary>
    public struct KitStop
    {
        /// <summary>The bone that carries it (<see cref="Mount"/>: the horse's own, handed in posed).</summary>
        public int Bone;
        public D3 A, B;
        public double Ra, Rb;
        public const int Mount = -1;
    }

    /// <summary>
    /// A bone the viewer works out itself, after the rig's 17 (the armour kits' contract, kit v1): a <b>mix</b>, a rigid share of the turn across a joint, or a
    /// <b>hinge</b>, one stiff hung segment. In the bind pose, the JS world's axes; angles in radians.
    /// </summary>
    public sealed class KitBone
    {
        public string Name = "";
        public bool Hinge;
        /// <summary>A mix's two bones, joined at <see cref="B"/>'s origin, and its share of the turn from the one to the other.</summary>
        public int A, B;
        public double Share;
        /// <summary>A hinge's parent: a rig bone, or a kit bone before it.</summary>
        public int Parent;
        /// <summary>Its hinge point, the hinge's line (unit; <see cref="Free"/>: none, it swings both ways), and the way it lies at rest (unit). Axis × rest points away from the body.</summary>
        public D3 Joint, Axis, Rest;
        public bool Free, Ground;
        public double Length, HalfWidth, Limit, Pushed = Math.PI * 0.75, Hang = 1, Slide;
        public KitStop[] Stops = Array.Empty<KitStop>();

        /// <summary>The same bone among others renumbered: <paramref name="now"/> says where each of the bones it names is.</summary>
        public KitBone Moved(int[] now)
        {
            var moved = (KitBone)MemberwiseClone();
            moved.A = now[A];
            moved.B = now[B];
            moved.Parent = now[Parent];
            moved.Stops = (KitStop[])Stops.Clone();
            for (int i = 0; i < moved.Stops.Length; i++) if (moved.Stops[i].Bone >= 0) moved.Stops[i].Bone = now[moved.Stops[i].Bone];
            return moved;
        }
    }

    /// <summary>What the air, the ground and his horse do to a man's hung pieces this frame.</summary>
    public struct KitAir
    {
        /// <summary>The wind's push, a share of the piece's own weight (JS axes).</summary>
        public D3 Wind;
        /// <summary>The ground's height under him (m); negative infinity: none.</summary>
        public double GroundY;
        /// <summary>His horse's barrel and saddle, posed (JS axes), or none.</summary>
        public KitStop[] Mounts;
        public int MountCount;
    }

    /// <summary>
    /// A man's hung pieces from frame to frame. A crowd man's are where they hang alone, held between solves; a man drawn near has their speeds and
    /// where each hinge was, for the springs. Two angles a hinge: a free one swings about two lines.
    /// </summary>
    public sealed class KitSwing
    {
        public readonly double[] Angle, Slid, Speed, Pushed, Limb;
        /// <summary>Which of its limbs each piece was last struck by (-1 none).</summary>
        public readonly int[] By;
        public readonly D3[] At, Pace;
        public bool Fresh = true;

        public KitSwing(int hinges, bool sprung)
        {
            Angle = new double[hinges * 2];
            Slid = new double[hinges];
            if (!sprung) return;
            Speed = new double[hinges * 2];
            Pushed = new double[hinges];
            Limb = new double[hinges];
            By = new int[hinges];
            for (int h = 0; h < hinges; h++) By[h] = -1;
            At = new D3[hinges];
            Pace = new D3[hinges];
        }

        public bool Sprung => Speed != null;

        /// <summary>Forget the past (a seek, a man back from off screen): the next solve lays every piece where it would hang at rest.</summary>
        public void Reset() => Fresh = true;
    }

    /// <summary>
    /// The kit's body against one wearer's: the inverses that carry a point of the kit's bind pose into each of his bones (stretched along the bone to his
    /// length, and across it to his girth: <see cref="Fit"/>), and how much thicker his limbs are, for the stops.
    /// </summary>
    public sealed class KitWearer
    {
        /// <summary>The rig's 17.</summary>
        public Affine[] Inverses;
        public readonly double[] Girth = new double[Rig.BoneCount];
        /// <summary>How much stouter than the kit's body he is himself, however far the kit is let out for it.</summary>
        public double Stout = 1;
        /// <summary>His size against the kit's body.</summary>
        public double Size = 1;
        /// <summary>How much wider, side to side, the kit is drawn at his hips than on its own body.</summary>
        public double Wide = 1;

        /// <summary>How far a kit may be drawn in or let out across a bone.</summary>
        public const double GirthLeast = 0.85, GirthMost = 1.20;
        /// <summary>The room an armoured upper arm takes toward his side (m, the kit's body's), and the slope his arms rest at (its sine): how wide a coat may be before they hang into it.</summary>
        public const double ArmRoom = 0.06, ArmRest = 0.139;
        /// <summary>How much of his own girth a coat keeps at his sides however his arms hang: a heavy man's coat is not drawn far inside him.</summary>
        public const double SideLeast = 0.84;
        /// <summary>A thigh's half breadth at the hip (m, the kit's body's): over his hips, which a kit leaves drawn, it is never narrower than they are.</summary>
        public const double ThighHalf = 0.085;

        /// <summary>
        /// How wide the kit is at a trunk bone, side to side: by his own girth, but no wider than his resting arms leave it, as the kit's body's arms do there. A slim man's
        /// shoulders are narrower by more than his trunk, a heavy man's arms thicker on shoulders no wider. The chest, where the shoulder pieces hang, goes by his shoulders.
        /// </summary>
        private static double Side(int bone, double girth, BoneFrame[] bind, BoneFrame[] own, double arm, double thigh)
        {
            double At(BoneFrame[] f) => Math.Abs(f[Rig.LUpperArm].Origin.Z - f[Rig.RUpperArm].Origin.Z) / 2;
            double Room(BoneFrame[] f, double thick) => At(f) + D3.Length(D3.Sub(f[Rig.LUpperArm].End, f[Rig.LUpperArm].Origin)) * ArmRest - ArmRoom * thick;
            double was = Room(bind, 1), wide = At(bind);
            if (was < 1e-3 || wide < 1e-3) return girth;
            // (the chest by his shoulders alone: narrowed on a broad man, his shoulder blades came through its back)
            if (bone == Rig.Chest) return girth * Math.Min(1, At(own) / wide);
            double side = Math.Min(girth, Room(own, arm) / was);
            if (bone != Rig.Pelvis) return Math.Max(SideLeast * girth, side);
            double Hips(BoneFrame[] f, double thick) => Math.Abs(f[Rig.LThigh].Origin.Z - f[Rig.RThigh].Origin.Z) / 2 + ThighHalf * thick;
            return Math.Max(Math.Min(girth, Hips(own, thigh) / Hips(bind, 1)), side);
        }

        /// <summary>
        /// <paramref name="bind"/>: the kit's body's bind frames; <paramref name="own"/>: the wearer's; <paramref name="girth"/>: his width over the
        /// kit's body's at each bone (null: the same); <paramref name="head"/>: his head's size over the kit's body's (the head is scaled whole);
        /// <paramref name="most"/>: how far this kit is let out.
        /// </summary>
        public static KitWearer Fit(BoneFrame[] bind, BoneFrame[] own, double[] girth, double head, double most = GirthMost)
        {
            var wearer = new KitWearer { Inverses = new Affine[Rig.BoneCount], Stout = girth == null ? 1 : girth[Rig.Pelvis] };
            double[] inverses = Skinning.StretchedInverses(bind, own, head);
            double was = D3.Length(D3.Sub(bind[Rig.LThigh].End, bind[Rig.LThigh].Origin)), now = D3.Length(D3.Sub(own[Rig.LThigh].End, own[Rig.LThigh].Origin));
            if (was > 1e-6) wearer.Size = now / was;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                double g = girth == null ? 1 : Math.Max(GirthLeast, Math.Min(most, girth[bone]));
                wearer.Girth[bone] = bone == Rig.Head ? head : g;
                double side = bone == Rig.Pelvis || bone == Rig.Spine || bone == Rig.Chest ? Side(bone, g, bind, own, girth == null ? 1 : Math.Max(GirthLeast, Math.Min(most, girth[Rig.LUpperArm])), girth == null ? 1 : Math.Max(1, girth[Rig.LThigh])) : g;
                if (bone == Rig.Pelvis) wearer.Wide = side;
                // (scale(g, along, side) × inverse: the rows of x and z)
                for (int column = 0; bone != Rig.Head && column < 4; column++)
                {
                    inverses[bone * Skinning.Floats + column * 4] *= g;
                    inverses[bone * Skinning.Floats + column * 4 + 2] *= side;
                }
                wearer.Inverses[bone] = Affine.Of(inverses, bone * Skinning.Floats);
            }
            return wearer;
        }
    }

    /// <summary>
    /// The moment (s) at which the men drawn stand. They are drawn between two of the fight's frames, and what hangs on them must move by that same share of a frame: counted in whole frames,
    /// a running man's skirts were jolted whenever the screen's frames were not the fight's.
    /// </summary>
    public static class DrawnClock
    {
        /// <param name="frame">The earlier of the two frames, <paramref name="length"/> s each.</param>
        /// <param name="told">The moment the viewer says (not a number: none said). One set for another frame, by a caller that draws one of its own, is not this one's.</param>
        public static double At(int frame, double length, double told) =>
            told >= (frame - 0.01) * length && told <= (frame + 1.01) * length ? told : frame * length;

        /// <summary>The seconds since <paramref name="last"/> (none the first time, or back in time), which is then <paramref name="now"/>.</summary>
        public static double Since(ref double last, double now)
        {
            double dt = now > last ? now - last : 0;
            last = now;
            return dt;
        }
    }
}
