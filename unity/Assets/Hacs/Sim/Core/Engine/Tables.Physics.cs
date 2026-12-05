// physics.js's constant tables that the solver and its callers index (slice C7.2; ENGINE-DESIGN 3.1, 3.3): made from constants
// by field initializers, so every constructor (Load, With) has them; nothing writes them.
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>physics.js:99 PARTICLE_INFO, by particle index (15).</summary>
        public readonly global::Hacs.Sim.Physics.ParticleInfo[] ParticleInfo = global::Hacs.Sim.Physics.ParticleInfo.Build();

        /// <summary>physics.js:109 TRUNK_PARTICLES (exported).</summary>
        public readonly int[] TrunkParticles = global::Hacs.Sim.Physics.ParticleInfo.TrunkParticles();

        /// <summary>physics.js:7427 JOINT_SEGMENTS (exported): the segments a joint's break ruins, the limb's own below it first.</summary>
        public readonly OrderedMap<string, string[]> JointSegments = global::Hacs.Sim.Physics.Solver.JointSegmentsTable();
    }
}
