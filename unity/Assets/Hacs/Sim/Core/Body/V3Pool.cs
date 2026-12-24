// Perf lane (u-perf-phys): V3's arithmetic over reused arrays. Every function here is V3's (or Fighters.Point's, Yaw.Rotate's, Joints.TurnAbout's)
// expression for expression, in its order, so the bits are the same; the only difference is where the result lives: a slot of this pool, not a new array.
// A slot is good until the Release of the Mark taken before it was handed out; a caller that keeps a result past that (a field, a list) copies it.
// One pool per world (PhysicsState.Vec): no static state.
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public sealed class V3Pool
    {
        // (an array, not a List: List's indexer is a call Mono does not inline, and Take is the hottest function of the physics)
        private double[][] _slots = new double[64][];
        private int _count;
        private int _top;

        // Reused results of Joints.TrunkAxesInto and LimbTwistInto (a function that has made one is done with it before it asks again).
        private readonly TrunkAxes _axesA = new TrunkAxes { Up = new double[3], Left = new double[3], Forward = new double[3] };
        public TrunkAxes AxesA => _axesA;
        private readonly TrunkAxes _axesB = new TrunkAxes { Up = new double[3], Left = new double[3], Forward = new double[3] };
        public TrunkAxes AxesB => _axesB;
        private readonly LimbTurn _turnA = new LimbTurn();
        public LimbTurn TurnA => _turnA;
        private readonly LimbTurn _turnB = new LimbTurn();
        public LimbTurn TurnB => _turnB;

        /// <summary>The pool's depth now: pass it to Release when this function's temporaries are done with.</summary>
        public int Mark() => _top;

        public void Release(int mark)
        {
            if (Poison) for (int i = mark; i < _top; i++) { double[] slot = _slots[i]; slot[0] = slot[1] = slot[2] = double.NaN; }
            _top = mark;
        }

        /// <summary>A check for tests (StepAllocationTests): what is given back is made NaN, so a slot used after its release changes the fight's hash.</summary>
        public bool Poison;

        /// <summary>
        /// <paramref name="a"/> for a caller to keep past the Release of <paramref name="mark"/>: a copy of it if it is a slot handed out since the mark,
        /// else <paramref name="a"/> itself (an array of the caller's or the intent's, kept as the source keeps it by reference).
        /// </summary>
        public double[] Keep(int mark, double[] a)
        {
            if (a == null) return null;
            double[][] slots = _slots;
            for (int i = mark; i < _top; i++)
                if (ReferenceEquals(slots[i], a)) return new[] { a[0], a[1], a[2] };
            return a;
        }

        /// <summary>Keep, the copy a slot of <paramref name="kept"/> where there is one.</summary>
        public double[] Keep(V3Pool kept, int mark, double[] a)
        {
            if (kept == null || a == null) return Keep(mark, a);
            double[][] slots = _slots;
            for (int i = mark; i < _top; i++)
                if (ReferenceEquals(slots[i], a)) return kept.Of(a[0], a[1], a[2]);
            return a;
        }

        /// <summary>The three numbers of <paramref name="a"/> written in <paramref name="into"/>, which is given back.</summary>
        public static double[] Copy(double[] a, double[] into)
        {
            into[0] = a[0];
            into[1] = a[1];
            into[2] = a[2];
            return into;
        }

        /// <summary>A slot, its three numbers whatever they were.</summary>
        public double[] Take()
        {
            if (_top == _count) Grow();
            return _slots[_top++];
        }

        private void Grow()
        {
            if (_count == _slots.Length) System.Array.Resize(ref _slots, _slots.Length * 2);
            _slots[_count++] = new double[3];
        }

        public double[] Of(double x, double y, double z)
        {
            double[] r = Take();
            r[0] = x;
            r[1] = y;
            r[2] = z;
            return r;
        }

        /// <summary>Fighters.Point: [array[index * 3], array[index * 3 + 1], array[index * 3 + 2]].</summary>
        public double[] Point(double[] array, int index)
        {
            double[] r = Take();
            r[0] = array[index * 3];
            r[1] = array[index * 3 + 1];
            r[2] = array[index * 3 + 2];
            return r;
        }

        public double[] Add(double[] a, double[] b)
        {
            double[] r = Take();
            r[0] = a[0] + b[0];
            r[1] = a[1] + b[1];
            r[2] = a[2] + b[2];
            return r;
        }

        public double[] Sub(double[] a, double[] b)
        {
            double[] r = Take();
            r[0] = a[0] - b[0];
            r[1] = a[1] - b[1];
            r[2] = a[2] - b[2];
            return r;
        }

        public double[] Scale(double[] a, double s)
        {
            double[] r = Take();
            r[0] = a[0] * s;
            r[1] = a[1] * s;
            r[2] = a[2] * s;
            return r;
        }

        public double[] Cross(double[] a, double[] b)
        {
            double[] r = Take();
            r[0] = a[1] * b[2] - a[2] * b[1];
            r[1] = a[2] * b[0] - a[0] * b[2];
            r[2] = a[0] * b[1] - a[1] * b[0];
            return r;
        }

        public double[] Normalize(double[] a)
        {
            double length = Js.Or(JsMath.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]), 1);
            double[] r = Take();
            r[0] = a[0] / length;
            r[1] = a[1] / length;
            r[2] = a[2] / length;
            return r;
        }

        public double[] Lerp(double[] a, double[] b, double t)
        {
            double[] r = Take();
            r[0] = a[0] + (b[0] - a[0]) * t;
            r[1] = a[1] + (b[1] - a[1]) * t;
            r[2] = a[2] + (b[2] - a[2]) * t;
            return r;
        }

        /// <summary>Yaw.Rotate(new[] { x, y, z }, angle).</summary>
        public double[] YawRotate(double x, double y, double z, double angle)
        {
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double[] r = Take();
            r[0] = x * cos + z * sin;
            r[1] = y;
            r[2] = -x * sin + z * cos;
            return r;
        }

        /// <summary>Yaw.Rotate(point, angle).</summary>
        public double[] YawRotate(double[] point, double angle) => YawRotate(point[0], point[1], point[2], angle);

        /// <summary>Joints.TurnAbout.</summary>
        public double[] TurnAbout(double[] v, double[] axis, double angle)
        {
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            double vx = v[0];
            double vy = v[1];
            double vz = v[2];
            double ax = axis[0];
            double ay = axis[1];
            double az = axis[2];
            double keep = (ax * vx + ay * vy + az * vz) * (1 - cos);
            double[] r = Take();
            r[0] = vx * cos + (ay * vz - az * vy) * sin + ax * keep;
            r[1] = vy * cos + (az * vx - ax * vz) * sin + ay * keep;
            r[2] = vz * cos + (ax * vy - ay * vx) * sin + az * keep;
            return r;
        }
    }
}
