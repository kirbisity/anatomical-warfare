// physics.js:84-109 (slice C7.2): ANCHOR, MOTOR_GROUP and PARTICLE_INFO, each particle described once (read every substep by the
// integrator), and TRUNK_PARTICLES. Built once per Tables (Engine/Tables.Physics.cs): ENGINE-DESIGN 3.1, "a Tables member of 15".
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>physics.js:99 PARTICLE_INFO's entry: `{ index, name, side, arm, foot, knee, leg, hip, anchor, motorGroup, upperArm, forearm }`.</summary>
    public sealed class ParticleInfo
    {
        public readonly int Index;
        public readonly string Name;
        /// <summary>`name[0]`: "l" or "r" for a limb's, the first letter of head, neck and pelvis otherwise.</summary>
        public readonly string Side;
        public readonly bool Arm;
        public readonly bool Foot;
        public readonly bool Knee;
        public readonly bool Leg;
        /// <summary>`P[`${name[0]}Hip`]`: the hip of the particle's side; null (undefined) for head, neck and pelvis.</summary>
        public readonly int? Hip;
        /// <summary>`ANCHOR[name]` as a particle: what its muscle pulls it from; null where the source's is null.</summary>
        public readonly int? Anchor;
        /// <summary>`MOTOR_GROUP[name]`: its key in WORLD.motor.</summary>
        public readonly string MotorGroup;
        public readonly string UpperArm;
        public readonly string Forearm;

        private ParticleInfo(int index, string name, string anchor, string motorGroup)
        {
            Index = index;
            Name = name;
            Side = name.Substring(0, 1);
            Arm = name.EndsWith("Hand", System.StringComparison.Ordinal) || name.EndsWith("Elbow", System.StringComparison.Ordinal);
            Foot = name.EndsWith("Foot", System.StringComparison.Ordinal);
            Knee = name.EndsWith("Knee", System.StringComparison.Ordinal);
            Leg = name.EndsWith("Foot", System.StringComparison.Ordinal) || name.EndsWith("Knee", System.StringComparison.Ordinal);
            Hip = Side == "l" ? P.LHip : Side == "r" ? P.RHip : (int?)null;
            Anchor = anchor == null ? (int?)null : IndexOf(anchor);
            MotorGroup = motorGroup;
            UpperArm = Side + "UpperArm";
            Forearm = Side + "Forearm";
        }

        /// <summary>The 15 entries in PARTICLES' order (body.js:14), with physics.js:87 ANCHOR and :92 MOTOR_GROUP.</summary>
        public static ParticleInfo[] Build()
        {
            var all = new ParticleInfo[P.Count];
            all[P.Head] = new ParticleInfo(P.Head, "head", "neck", "head");
            all[P.Neck] = new ParticleInfo(P.Neck, "neck", "pelvis", "trunk");
            all[P.LShoulder] = new ParticleInfo(P.LShoulder, "lShoulder", "pelvis", "trunk");
            all[P.RShoulder] = new ParticleInfo(P.RShoulder, "rShoulder", "pelvis", "trunk");
            all[P.LElbow] = new ParticleInfo(P.LElbow, "lElbow", "lShoulder", "elbow");
            all[P.RElbow] = new ParticleInfo(P.RElbow, "rElbow", "rShoulder", "elbow");
            all[P.LHand] = new ParticleInfo(P.LHand, "lHand", "lShoulder", "hand");
            all[P.RHand] = new ParticleInfo(P.RHand, "rHand", "rShoulder", "hand");
            all[P.Pelvis] = new ParticleInfo(P.Pelvis, "pelvis", null, "pelvis");
            all[P.LHip] = new ParticleInfo(P.LHip, "lHip", "pelvis", "trunk");
            all[P.RHip] = new ParticleInfo(P.RHip, "rHip", "pelvis", "trunk");
            all[P.LKnee] = new ParticleInfo(P.LKnee, "lKnee", null, "knee");
            all[P.RKnee] = new ParticleInfo(P.RKnee, "rKnee", null, "knee");
            all[P.LFoot] = new ParticleInfo(P.LFoot, "lFoot", null, "foot");
            all[P.RFoot] = new ParticleInfo(P.RFoot, "rFoot", null, "foot");
            return all;
        }

        /// <summary>physics.js:109 TRUNK_PARTICLES: pelvis, the hips, the neck, the shoulders.</summary>
        public static int[] TrunkParticles() => new[] { P.Pelvis, P.LHip, P.RHip, P.Neck, P.LShoulder, P.RShoulder };

        private static int IndexOf(string name)
        {
            switch (name)
            {
                case "neck": return P.Neck;
                case "pelvis": return P.Pelvis;
                case "lShoulder": return P.LShoulder;
                case "rShoulder": return P.RShoulder;
                default: throw new System.ArgumentException("not an anchor: " + name);
            }
        }
    }
}
