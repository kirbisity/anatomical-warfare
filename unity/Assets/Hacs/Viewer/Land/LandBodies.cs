using System;
using Hacs.Viewer.Env;
using UnityEngine;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// index.js envUpdate's bodies (:943-990): what stands on the ground nearest the camera, as spheres, for the shade at its feet (the sky the bodies leave the ground) and the grass
    /// under them: five a fighter (the two feet, the hips, the neck as the chest, the head), the four fighters nearest the camera, and their middle with the reach past which the
    /// shade is under a hundredth. Spheres are in the JS's axes (z mirrored from Unity's). No allocation per call.
    /// </summary>
    public static class LandBodies
    {
        private const int Fighters = EnvGlobals.BodyCount / 5;
        private static readonly Vector4[] List = new Vector4[EnvGlobals.BodyCount];
        private static readonly int[] Nearest = new int[Fighters];
        private static readonly float[] Far = new float[Fighters];

        /// <summary>Set the spheres of the four fighters of <paramref name="drawn"/> nearest <paramref name="eye"/> (a Unity position) through <see cref="EnvGlobals.SetBodies"/>.</summary>
        public static void Update(FrameBuffer drawn, Vector3 eye)
        {
            int chosen = 0;
            for (int man = 0; man < drawn.FighterCount; man++)
            {
                Vector3 hips = drawn.Particle(man, Hacs.Sim.P.Pelvis);
                // (the JS's `far`: the hips' distance over the ground from the eye; a stable sort, so equals keep the lower id)
                float far = (float)Math.Sqrt((double)(hips.x - eye.x) * (hips.x - eye.x) + (double)(hips.z - eye.z) * (hips.z - eye.z));
                int at = chosen;
                while (at > 0 && Far[at - 1] > far) at--;
                if (at >= Fighters) continue;
                int last = Math.Min(chosen, Fighters - 1);
                for (int k = last; k > at; k--) { Far[k] = Far[k - 1]; Nearest[k] = Nearest[k - 1]; }
                Far[at] = far;
                Nearest[at] = man;
                if (chosen < Fighters) chosen++;
            }
            // 0.11 a foot, 0.22 the hips, 0.2 the chest, 0.11 the head (ENV.shadow.bodies)
            float foot = (float)LandTune.ShadowBodies[0], hipsR = (float)LandTune.ShadowBodies[1], chest = (float)LandTune.ShadowBodies[2], head = (float)LandTune.ShadowBodies[3];
            int filled = 0;
            for (int n = 0; n < chosen; n++)
            {
                int man = Nearest[n];
                List[filled++] = Sphere(drawn.Particle(man, Hacs.Sim.P.LFoot), foot);
                List[filled++] = Sphere(drawn.Particle(man, Hacs.Sim.P.RFoot), foot);
                List[filled++] = Sphere(drawn.Particle(man, Hacs.Sim.P.Pelvis), hipsR);
                List[filled++] = Sphere(drawn.Particle(man, Hacs.Sim.P.Neck), chest);
                List[filled++] = Sphere(drawn.Particle(man, Hacs.Sim.P.Head), head);
            }
            // their middle and their reach: past bodyReach m from the farthest of them the shade is under a hundredth
            var middle = new Vector3(0, 0, 0);
            for (int k = 0; k < filled; k++) middle += new Vector3(List[k].x, List[k].y, List[k].z) / filled;
            float reach = 0;
            for (int k = 0; k < filled; k++) reach = Mathf.Max(reach, (new Vector3(List[k].x, List[k].y, List[k].z) - middle).magnitude + 2.5f);
            for (; filled < EnvGlobals.BodyCount; filled++) List[filled] = Vector4.zero;
            EnvGlobals.SetBodies(List, new Vector4(middle.x, middle.y, middle.z, reach));
        }

        /// <summary>No bodies (the shaders see open ground).</summary>
        public static void Clear() => EnvGlobals.SetBodies(null, Vector4.zero);

        private static Vector4 Sphere(Vector3 unity, float radius) => new Vector4(unity.x, unity.y, -unity.z, radius);
    }
}
