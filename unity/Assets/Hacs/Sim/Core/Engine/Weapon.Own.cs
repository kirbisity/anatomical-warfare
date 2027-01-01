// A held weapon's own arrays, written over each time it is posed (WeaponPose.updateWeapon, every substep) instead of made anew: two of each, in turn, so
// the one a reader took this substep is not the one now written. What keeps a weapon's point or direction longer (an event, a thing dropped) keeps a copy.
namespace Hacs.Sim.Engine
{
    public sealed partial class Weapon
    {
        private double[] _spinA, _spinB, _dirA, _dirB, _tipA, _tipB, _velocityA, _velocityB, _facingA, _facingB;

        /// <summary>The array to write his next spin (direction, tip, tip velocity) in: his own, and never the one he holds now (which may be another's, as his horse's velocity is).</summary>
        internal double[] NextSpin() => Other(ref _spinA, ref _spinB, Spin);
        internal double[] NextDir() => Other(ref _dirA, ref _dirB, Dir);
        internal double[] NextTip() => Other(ref _tipA, ref _tipB, Tip);
        internal double[] NextTipVelocity() => Other(ref _velocityA, ref _velocityB, TipVelocity);

        /// <summary>The array to write a drawn bow's facing in, the same way.</summary>
        internal double[] NextFacing() => Other(ref _facingA, ref _facingB, Facing);

        /// <summary>
        /// The wound this weapon's last blow made, as the blow told it: in whom (his id; -1, none), in which part (the contact's key), how deep
        /// (m; 0, turned or stopped on him; infinite, cut through), whether a point's (in along the blade) or an edge's, and how fast his
        /// hands can draw it (m/s). The solver's contact reads it: a blade is in a man no deeper than its wound.
        /// </summary>
        public double WoundIn = -1;
        public string WoundPart;
        public double WoundDepth;
        public bool WoundThrust;
        public double WoundDraw;
        /// <summary>
        /// The stroke that made the wound: while it goes on it carries the blade, and the man is not struck again by it; the blade's next
        /// stroke has no wound yet (Contacts.CollideStriker).
        /// </summary>
        public Punch WoundStroke;
        /// <summary>
        /// A point's wound, for the solver to keep it in him (Contacts.HoldPoint): the part's particles and the one that fixes its turn
        /// (-1: not kept), where along the part, where the point went in, in the part's own measure (Lodge.PartMeasure), how far past
        /// that place the point now is (m), and when that was last reckoned.
        /// </summary>
        public int WoundA, WoundB, WoundRef = -1;
        public double WoundT, WoundSunk, WoundTime, WoundSeen;
        public double WoundAtA, WoundAtB, WoundAtC;

        /// <summary>Whether the other hand has closed on the weapon: from then on the two are one thing (WeaponPose.UpdateWeapon). (Not saved: a hand on it is found on it again at once.)</summary>
        internal bool Gripped;

        private static double[] Other(ref double[] a, ref double[] b, double[] now)
        {
            if (a == null) a = new double[3];
            if (!ReferenceEquals(a, now)) return a;
            if (b == null) b = new double[3];
            return b;
        }
    }
}
