using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// (lane hair 3) The hair's secondary motion: one damped pendulum per head, driven by the head's own motion in the frames (its acceleration and
    /// its tilt against gravity). Its lean (dimensionless, in the hair mesh's own axes, never along the hang) moves each point of a lock by the lean
    /// times the point's <see cref="HairMesh.Swing"/> weight (its distance down the lock times how far along it is), so the roots stay and the tips swing.
    /// Long hair, queues, plaits, ribbons and a long beard swing; the shell and knots do not. Off on the Very Low and Low qualities.
    /// </summary>
    public sealed class HairSwing
    {
        /// <summary>The pendulum's own frequency (Hz), its damping ratio, its length (m: how far a head's acceleration throws it), the most it leans.</summary>
        public const double Hz = 1.3, DampingRatio = 0.3, Length = 0.12, MaxLean = 0.9;
        /// <summary>A head that moves further than this in a frame has been seeked or cut to: the swing starts again from rest.</summary>
        public const double Jump = 1.0;
        /// <summary>The largest acceleration taken (m/s^2): a frame's jitter must not throw the hair.</summary>
        public const double MaxAcceleration = 40;

        /// <summary>The lean now, and how fast it changes.</summary>
        public Vector3 Lean, Speed;
        private Vector3 _lastPosition, _lastVelocity;
        private int _primed;

        /// <summary>Whether hair swings at this quality level (QualitySettings: 0 Very Low, 1 Low).</summary>
        public static bool Enabled(int qualityLevel) => qualityLevel >= 2;

        public void Reset()
        {
            Lean = Speed = Vector3.zero;
            _primed = 0;
        }

        /// <summary>
        /// One step of <paramref name="dt"/> seconds with the head at <paramref name="localToWorld"/> (its hair mesh's matrix). True when the lean is far
        /// enough from rest that the points must be moved.
        /// </summary>
        public bool Step(Matrix4x4 localToWorld, float dt)
        {
            if (dt <= 0) return Lean.sqrMagnitude > 1e-8f;
            dt = Mathf.Min(dt, 0.05f);
            Vector3 position = localToWorld.GetColumn(3);
            if (_primed > 0 && (position - _lastPosition).magnitude > Jump) Reset();
            Vector3 velocity = _primed > 0 ? (position - _lastPosition) / dt : Vector3.zero;
            Vector3 acceleration = _primed > 1 ? (velocity - _lastVelocity) / dt : Vector3.zero;
            _lastPosition = position;
            _lastVelocity = velocity;
            if (_primed < 2) _primed++;
            if (acceleration.magnitude > MaxAcceleration) acceleration = acceleration.normalized * (float)MaxAcceleration;
            Matrix4x4 toLocal = localToWorld.inverse;
            Vector3 down = toLocal.MultiplyVector(Vector3.down);
            float scale = down.magnitude;
            if (scale < 1e-6f) return false;
            down /= scale;
            Vector3 accelerationLocal = toLocal.MultiplyVector(acceleration) / scale;
            return Advance(accelerationLocal, down, dt);
        }

        /// <summary>The pendulum advanced by <paramref name="dt"/> under a head acceleration and a down direction, both in the hair's own axes (testable alone).</summary>
        public bool Advance(Vector3 accelerationLocal, Vector3 downLocal, float dt)
        {
            float w = (float)(2 * System.Math.PI * Hz), c = (float)(2 * DampingRatio) * w;
            // where it hangs at rest: the hair falls along the world's down, so a head tilted leans its hair the other way in its own axes
            Vector3 target = downLocal - Vector3.down;
            Vector3 push = -accelerationLocal / (float)Length;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = -w * w * (Lean - target) - c * Speed + push;
                Speed += a * h;
                Lean += Speed * h;
                // (across the hang only: a lock does not stretch)
                Lean.y = 0;
                Speed.y = 0;
                if (Lean.magnitude > MaxLean) { Lean = Lean.normalized * (float)MaxLean; Speed *= 0.5f; }
            }
            return Lean.sqrMagnitude > 1e-8f;
        }
    }
}
