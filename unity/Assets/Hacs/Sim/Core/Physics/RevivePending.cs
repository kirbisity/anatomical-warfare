// Slice B3-S: what reclothe (Revive.cs) calls that is ported but out of this lane's reach. physics.js:140 particleRadii is C7.1's
// Fighters.ParticleRadii, private in Physics/Fighters.cs, a file this lane does not write (its one edit is Worlds.cs). Until that method is
// made internal (one word, needs/b3-s.md), this is its body line for line, and RevivePendingTests holds it to Fighters' on every man a
// world makes (createFighter's `radius` is particleRadii(body)): the join deletes this file and calls Fighters.ParticleRadii.
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    internal static class RevivePending
    {
        /// <summary>particleRadii(body) (physics.js:140), as Fighters.ParticleRadii: each particle's contact radius, the flesh around it.</summary>
        internal static double[] ParticleRadii(Tables t, MemoTables memo, BodyModel body)
        {
            OrderedMap<string, Segment> segments = body.Segments;
            var radii = new double[P.Count];
            for (int index = 0; index < P.Count; index++)
            {
                string name = t.Body.Particles[index];
                string side = name.Substring(0, 1);
                double radius;
                if (name == "head") radius = body.Lengths.HeadRadius;
                else if (name == "neck") radius = segments["trunk"].SkinRadius * 0.45;
                else if (name == "pelvis") radius = segments["trunk"].SkinRadius * 0.7;
                else if (name.EndsWith("Shoulder", System.StringComparison.Ordinal)) radius = segments[side + "UpperArm"].SkinRadius * 1.2;
                else if (name.EndsWith("Elbow", System.StringComparison.Ordinal)) radius = segments[side + "Forearm"].SkinRadius;
                else if (name.EndsWith("Hand", System.StringComparison.Ordinal)) radius = Fighters.FistRadius(t, memo, body);
                else if (name.EndsWith("Hip", System.StringComparison.Ordinal)) radius = segments[side + "Thigh"].SkinRadius;
                else if (name.EndsWith("Knee", System.StringComparison.Ordinal)) radius = segments[side + "Shank"].SkinRadius;
                // The ankle: on the floor through the foot, or through a heel under it.
                else radius = 0.045 + (body.Gear?.HeelLift ?? 0);
                radii[index] = radius;
            }
            return radii;
        }
    }
}
