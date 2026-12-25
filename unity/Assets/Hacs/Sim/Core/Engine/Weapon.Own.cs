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

        private static double[] Other(ref double[] a, ref double[] b, double[] now)
        {
            if (a == null) a = new double[3];
            if (!ReferenceEquals(a, now)) return a;
            if (b == null) b = new double[3];
            return b;
        }
    }
}
