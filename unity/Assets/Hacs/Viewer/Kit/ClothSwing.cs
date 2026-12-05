using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The swing of one man's loose cloth and hanging mail: src/clothsway.js ClothSwing ported line for line (slice G4-W3). Per bone, how far (m, world)
    /// the loose cloth it carries hangs off where the bone has it: a point on a damped spring behind each bone's far end, and a second spring behind the
    /// first for armour's hem. <see cref="Update"/> moves both with the bones' frames by a frame's `dt`; it runs once per frame per man drawn in full
    /// and allocates nothing. Every array is a float32, as the JS's Float32Arrays are: each store rounds, so the springs' state is the JS's own.
    /// <para>
    /// THE HOOK for the body shader (the lead merges it with slice W1's role handling): the vertex shader reads, per man, <see cref="Swing"/> and
    /// <see cref="Hem"/> (<see cref="Count"/> × 3 floats each, in the JS's world axes: x, y, z of the bone, z NOT mirrored; negate the z of each triple
    /// when the shader works in Unity's mirrored space), <see cref="Clock"/> (uClothClock), <see cref="Soft"/> (uClothSoft), <see cref="Wet"/> (uClothWet),
    /// and the shared wind (<see cref="ClothWind"/>: uWindTime, uWindWay, uWindStrength). The per-vertex inputs the loft already makes are its `sway`
    /// (clothSway: the loose share; negative: armour that gives), `air` (clothAir), and the sleeve-fall pair. The shader's own move is clothsway.js
    /// SWAY_MOVE; its numbers are in <see cref="Spec"/> so the shader and this class cannot differ. See Kit/SWAY-HOOK.md.
    /// </para>
    /// </summary>
    public sealed class ClothSwing
    {
        /// <summary>CLOTH_SWAY (clothsway.js :15-65), the figures the spring and the shader both read.</summary>
        public static class Spec
        {
            public const double Hz = 1.5, Damping = 0.3, Trail = 0.02, Reach = 0.08, Jump = 0.7;
            public const double Bow = 0.24, Flap = 0.08, Wavelength = 0.4, Inward = 0.12;
            public const double ArmourAir = 0.15, ArmourRigidAir = 0.05, ChainHz = 1.0, ChainDamping = 0.2, ChainReach = 0.12;
            public const double RippleAmp = 0.012, RippleHz = 1.6, RippleWaves0 = 9, RippleWaves1 = 6;
            public const double SoftEase = 0.5, SoftFloor = 0.3, SoftWind = 1.6, FlutterAmp = 0.008, FlutterWaves0 = 11, FlutterWaves1 = 8, FlutterRest = 0.25;
            public const double WetMass = 2, WetDamping = 0.9, WetFree = 0.2;
            public const double FallNarrow = 22, FallTurn = 0.35, FallPlumb = 0.4, FallTilt0 = 0.15, FallTilt1 = 0.62;
        }

        public readonly int Count;
        /// <summary>uClothSwing: per bone the loose cloth's offset (m), x y z.</summary>
        public readonly float[] Swing;
        /// <summary>uClothHem: per bone the armour hem's offset (m), x y z.</summary>
        public readonly float[] Hem;
        /// <summary>uClothClock: the ripple's clock (rad, wrapped at 1000).</summary>
        public double Clock;
        /// <summary>uClothSoft: whether the man has the soft swing (0..1, eased towards <see cref="SoftWanted"/> over CLOTH_SWAY.soft.ease).</summary>
        public double Soft, SoftWanted;
        /// <summary>uClothWet: how soaked his clothes are (0..1).</summary>
        public double Wet;

        private float[] _at;
        private readonly float[] _speed, _was, _pace, _chain, _chainSpeed;

        public ClothSwing(int bones)
        {
            Count = bones;
            Swing = new float[bones * 3];
            Hem = new float[bones * 3];
            _speed = new float[bones * 3];
            _was = new float[bones * 3];
            _pace = new float[bones * 3];
            _chain = new float[bones * 3];
            _chainSpeed = new float[bones * 3];
        }

        /// <summary>The springs' state, for the test that carries it through a fight (the JS's `at`, `speed`, `was`, `pace`, `chain`, `chainSpeed`).</summary>
        public float[] StateAt => _at;
        public float[] StateSpeed => _speed;
        public float[] StateWas => _was;
        public float[] StatePace => _pace;
        public float[] StateChain => _chain;
        public float[] StateChainSpeed => _chainSpeed;

        private const double Step = 1.0 / 120;

        /// <summary>clothsway.js ClothSwing.update: move the springs with the bones' frames (rig.js boneFrames; each bone's `end`) by `dt` s.</summary>
        public void Update(BoneFrame[] frames, double dt)
        {
            bool fresh = _at == null;
            if (fresh) _at = new float[Count * 3];
            if (!fresh && !(dt > 0)) return;
            double wet = Wet;
            double heavy = 1 / Math.Sqrt(1 + Spec.WetMass * wet);
            double omega = Math.PI * 2 * Spec.Hz * heavy;
            double damping = Spec.Damping + (Spec.WetDamping - Spec.Damping) * wet;
            double chainOmega = Math.PI * 2 * Spec.ChainHz * heavy;
            double chainDamping = Spec.ChainDamping + (Spec.WetDamping - Spec.ChainDamping) * wet;
            double chainReach = Spec.ChainReach;
            Clock = (Clock + dt * Math.PI * 2 * Spec.RippleHz) % 1000;
            Soft += (SoftWanted - Soft) * Math.Min(1, dt / Spec.SoftEase);
            int steps = fresh ? 0 : Math.Max(1, (int)Math.Ceiling(dt / Step));
            double h = steps != 0 ? dt / steps : 0;
            float[] swing = Swing, hem = Hem, at = _at;
            for (int bone = 0; bone < Count; bone++)
            {
                BoneFrame frame = frames[bone];
                double tx = frame.End.X, ty = frame.End.Y, tz = frame.End.Z;
                double moved = JsMath.Hypot(tx - _was[bone * 3], ty - _was[bone * 3 + 1], tz - _was[bone * 3 + 2]);
                bool reset = fresh || moved > Spec.Jump;
                for (int axis = 0; axis < 3; axis++)
                {
                    int slot = bone * 3 + axis;
                    double target = axis == 0 ? tx : axis == 1 ? ty : tz;
                    if (reset)
                    {
                        at[slot] = _was[slot] = _chain[slot] = (float)target;
                        _speed[slot] = _pace[slot] = swing[slot] = _chainSpeed[slot] = hem[slot] = 0;
                        continue;
                    }
                    // The bone's own speed, smoothed (the physics' steps are not the frames'): the spring is damped against it.
                    double pace = (target - _was[slot]) / dt;
                    _pace[slot] = (float)(_pace[slot] + (pace - _pace[slot]) * Math.Min(1, dt / 0.08));
                    for (int step = 1; step <= steps; step++)
                    {
                        double goal = _was[slot] + (target - _was[slot]) * step / steps;
                        _speed[slot] = (float)(_speed[slot] + (omega * omega * (goal - at[slot]) - 2 * damping * omega * (_speed[slot] - pace)) * h);
                        at[slot] = (float)(at[slot] + _speed[slot] * h);
                        _chainSpeed[slot] = (float)(_chainSpeed[slot] + (chainOmega * chainOmega * (at[slot] - _chain[slot]) - 2 * chainDamping * chainOmega * (_chainSpeed[slot] - _speed[slot])) * h);
                        _chain[slot] = (float)(_chain[slot] + _chainSpeed[slot] * h);
                    }
                    _was[slot] = (float)target;
                    swing[slot] = (float)(at[slot] - target - _pace[slot] * Spec.Trail);
                    hem[slot] = (float)(_chain[slot] - target - _pace[slot] * Spec.Trail);
                }
                // The hem eased into its reach (not stopped at it: a hard stop kinks it), its spring held back at twice that.
                double hemFar = JsMath.Hypot(hem[bone * 3], hem[bone * 3 + 1], hem[bone * 3 + 2]);
                if (hemFar > 0)
                {
                    if (hemFar > 2 * chainReach)
                        for (int axis = 0; axis < 3; axis++) _chain[bone * 3 + axis] = (float)(_chain[bone * 3 + axis] - hem[bone * 3 + axis] * (1 - 2 * chainReach / hemFar));
                    double drawn = chainReach * JsMath.Tanh(Math.Min(hemFar, 2 * chainReach) / chainReach);
                    for (int axis = 0; axis < 3; axis++) hem[bone * 3 + axis] = (float)(hem[bone * 3 + axis] * (drawn / hemFar));
                }
                double far = JsMath.Hypot(swing[bone * 3], swing[bone * 3 + 1], swing[bone * 3 + 2]);
                if (far > Spec.Reach)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double target = axis == 0 ? tx : axis == 1 ? ty : tz;
                        swing[bone * 3 + axis] = (float)(swing[bone * 3 + axis] * (Spec.Reach / far));
                        // (Held at its reach: the spring does not wind up beyond it.)
                        at[bone * 3 + axis] = (float)(target + swing[bone * 3 + axis] + _pace[bone * 3 + axis] * Spec.Trail);
                    }
                }
            }
        }
    }
}
