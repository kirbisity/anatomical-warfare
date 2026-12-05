using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The camera: the JS game's (render.js placeCamera) orbit round a target, started where its rig starts (yaw -0.5, pitch 0.2, 5.2 m, looking at
    /// (0, 1.1, 0), a 40 degree field of view), with the target easing to the centre of the fight (6% of the way each 60th of a second, as the JS
    /// does) and the distance following the fight's spread, times the viewer's own zoom. The orbit's angles are the JS world's (three.js: x, y, z
    /// right handed); the camera is placed in Unity's, z mirrored.
    /// </summary>
    public sealed class OrbitRig
    {
        public const float StartYaw = -0.5f, StartPitch = 0.2f, StartDistance = 5.2f, StartHeight = 1.1f, FieldOfView = 40f;
        public const float Ease = 0.06f;

        public float Yaw = StartYaw, Pitch = StartPitch;
        /// <summary>The viewer's zoom: a multiplier of the framing distance (1: the fight just framed).</summary>
        public float Zoom = 1f;
        /// <summary>Follow the fight's centre and framing (else the camera stays where it is, to orbit and zoom by hand).</summary>
        public bool Follow = true;

        /// <summary>The JS world's target, then the rig's smoothed distance.</summary>
        public Vector3 Target = new Vector3(0, StartHeight, 0);
        public float Distance = StartDistance;

        /// <summary>Back to the JS start: the angles, the zoom, the target at the origin.</summary>
        public void Reset()
        {
            Yaw = StartYaw; Pitch = StartPitch; Zoom = 1f; Follow = true;
            Target = new Vector3(0, StartHeight, 0);
            Distance = StartDistance;
        }

        public void Orbit(float dYaw, float dPitch)
        {
            Yaw += dYaw;
            Pitch = Mathf.Clamp(Pitch + dPitch, -0.15f, 1.45f);
        }

        public void ZoomBy(float factor) => Zoom = Mathf.Clamp(Zoom * factor, 0.15f, 12f);

        /// <summary>
        /// One frame: ease towards the fight. <paramref name="centre"/> is the fight's centre in JS axes (x, z; y ignored) and <paramref name="spread"/> the
        /// radius of the men round it in metres; <paramref name="snap"/> puts the target there at once (a new fight, a scrub).
        /// </summary>
        public void Update(float dt, Vector2 centre, float spread, bool snap = false)
        {
            if (!Follow) return;
            float k = snap ? 1f : 1f - Mathf.Pow(1f - Ease, dt * 60f);
            Target = Vector3.Lerp(Target, new Vector3(centre.x, StartHeight, centre.y), k);
            // the JS rig keeps 5.2 m for one man or two; a crowd is framed by its spread (fov 40, a 16:9 view: its half width is 0.58 of the distance)
            float framing = Mathf.Max(StartDistance, spread / (Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) * 1.6f));
            Distance = snap ? framing : Mathf.Lerp(Distance, framing, k);
        }

        /// <summary>The camera's place and turn, in Unity's axes (the JS orbit with z mirrored), looking at the target.</summary>
        public void Place(Transform camera)
        {
            float d = Distance * Zoom;
            var js = new Vector3(Mathf.Cos(Pitch) * Mathf.Cos(Yaw) * d, Mathf.Sin(Pitch) * d, Mathf.Cos(Pitch) * Mathf.Sin(Yaw) * d);
            Vector3 target = new Vector3(Target.x, Target.y, -Target.z);
            Vector3 position = target + new Vector3(js.x, js.y, -js.z);
            camera.position = position;
            camera.rotation = Quaternion.LookRotation(target - position, Vector3.up);
        }

        /// <summary>The fight's centre and spread from a frame: the men still up (all, if none are), their mean and 2.5 times their standard deviation (JS axes).</summary>
        public static void Frame(FrameBuffer frame, out Vector2 centre, out float spread)
        {
            int n = 0;
            double sx = 0, sz = 0, sxx = 0, szz = 0;
            for (int pass = 0; pass < 2 && n == 0; pass++)
            {
                for (int i = 0; i < frame.FighterCount; i++)
                {
                    if (pass == 0 && FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                    // the pelvis, Unity axes: back to JS for the rig
                    double x = frame.Particles[i * FrameBuffer.ParticleFloats + Hacs.Sim.P.Pelvis * 3];
                    double z = -frame.Particles[i * FrameBuffer.ParticleFloats + Hacs.Sim.P.Pelvis * 3 + 2];
                    sx += x; sz += z; sxx += x * x; szz += z * z; n++;
                }
            }
            if (n == 0) { centre = Vector2.zero; spread = 0; return; }
            double mx = sx / n, mz = sz / n;
            double variance = Math.Max(0, (sxx / n - mx * mx) + (szz / n - mz * mz));
            centre = new Vector2((float)mx, (float)mz);
            // two men ~3 m apart (a duel) are inside the 5.2 m the rig keeps; the spread is of the men's distances from the centre
            spread = n <= 1 ? 0 : (float)(2.5 * Math.Sqrt(variance));
        }
    }
}
