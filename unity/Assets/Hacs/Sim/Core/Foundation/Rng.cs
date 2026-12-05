namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// mulberry32 over a uint32 state kept as data (physics.js:121-137 rngStepper/seededRandom): the state is the field
    /// <c>world.rng.state</c>, so a snapshot carries it. Every stream over one Rng draws the one sequence.
    /// </summary>
    public sealed class Rng
    {
        /// <summary>The JS <c>{ state: seed >>> 0 }</c> (createWorld, physics.js:2324).</summary>
        public uint State;

        public Rng(uint seed) { State = seed; }

        /// <summary>
        /// seededRandom(seed) (physics.js:121): a new stream from a JS number seed, as the cast's (simcases.js:55). The fight's
        /// stream (<c>world.rng</c>, createWorld) is a second Rng from the same seed; the two are never one object.
        /// </summary>
        public static Rng Seeded(double seed) => new Rng(Js.ToUint32(seed));

        /// <summary>The same double the JS stepper returns: in [0, 1), a multiple of 2^-32.</summary>
        public double Next()
        {
            unchecked
            {
                State += 0x6d2b79f5u;
                uint t = State;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }
}
