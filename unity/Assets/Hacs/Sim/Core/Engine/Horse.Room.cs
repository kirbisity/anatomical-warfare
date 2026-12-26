// A horse's posed parts (allocation lane, Unity's own): its capsules, its legs, its brain and all their points, made again at every substep of it. It has two sets
// of them, written in turn (NextPosed, at the head of Mounted.PoseHorse): what a reader took of the last pose lies untouched while the next is made, and is good
// until the pose after that. What must be kept longer (where a blow landed, a leg cut off) is a point of its own, as it was. Private: no snapshot or probe reads it.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    internal sealed class HorsePosed
    {
        private readonly List<Capsule> _capsules = new List<Capsule>();
        private readonly List<HorseLeg> _legs = new List<HorseLeg>();
        private readonly List<double[]> _points = new List<double[]>();
        private readonly Brain _brain = new Brain();
        private int _capsule, _leg, _point;

        public HorsePosed Begin()
        {
            _capsule = _leg = _point = 0;
            return this;
        }

        public double[] Point()
        {
            if (_point == _points.Count) _points.Add(new double[3]);
            return _points[_point++];
        }

        public Capsule Capsule(string key, string part, double[] a, double[] b, double radius, double mass)
        {
            if (_capsule == _capsules.Count) _capsules.Add(new Capsule());
            Capsule made = _capsules[_capsule++];
            made.Key = key;
            made.Part = part;
            made.A = a;
            made.B = b;
            made.Radius = radius;
            made.Mass = mass;
            return made;
        }

        public HorseLeg Leg(double[] root, double[] knee, double[] hoof)
        {
            if (_leg == _legs.Count) _legs.Add(new HorseLeg());
            HorseLeg made = _legs[_leg++];
            made.Root = root;
            made.Knee = knee;
            made.Hoof = hoof;
            made.Severed = null;
            return made;
        }

        public Brain Brain(double[] at, double radius)
        {
            _brain.At = at;
            _brain.Radius = radius;
            return _brain;
        }
    }

    public sealed partial class Horse
    {
        private HorsePosed _posed, _posedBefore;

        /// <summary>Where it last stood with every foot on one ground (x, z, yaw; null: not yet, or in the air): FieldWorks.HorseKeepsItsGround. (Not saved: found again on the first step.)</summary>
        internal double[] Stood;

        internal HorsePosed NextPosed()
        {
            HorsePosed next = _posedBefore ?? new HorsePosed();
            _posedBefore = _posed;
            _posed = next;
            return next.Begin();
        }
    }
}
