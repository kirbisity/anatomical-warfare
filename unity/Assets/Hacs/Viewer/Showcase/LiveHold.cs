using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (live1) A place held open for tuning in the one kept editor (unity/Docs~/lead/live-tune.md): the walk <c>-hacsWalk hold-ground-KEY</c> or <c>hold-level-KEY</c>
    /// opens the battle, pauses it and holds the camera at <see cref="Fixed"/> until <see cref="Release"/>; the live tuner (Editor LiveTune) moves the camera, sets
    /// knobs, stands the place again and takes stills meanwhile. The poses are the walk's stills' (PlayerProof FixedView and WideViews), so a still taken here sits
    /// beside a built player's and the page's from the same eye.
    /// </summary>
    public static class LiveHold
    {
        /// <summary>The tuner lets the held battle go (the walk then ends and Play with it).</summary>
        public static bool Release;
        /// <summary>The walk has the battle open, paused and held.</summary>
        public static bool Held;
        /// <summary>Called every frame while held (the editor's tuner hooks in here: a batch editor in Play does not run its own update).</summary>
        public static System.Action Tick;

        public struct Pose { public Vector3 Eye, Aim; public float Fov; }

        /// <summary>The walk's three stills' poses (m, Unity's axes): high off the field's corner over its middle; behind one end from high up; across from the far corner.</summary>
        public static readonly Pose Fixed = new Pose { Eye = new Vector3(-28f, 7f, -22f), Aim = new Vector3(6f, 1.5f, 4f), Fov = 50f };
        public static readonly Pose Wide1 = new Pose { Eye = new Vector3(-150f, 60f, -190f), Aim = new Vector3(0f, 0f, 60f), Fov = 55f };
        public static readonly Pose Wide2 = new Pose { Eye = new Vector3(190f, 75f, 150f), Aim = new Vector3(-20f, 0f, -20f), Fov = 55f };

        public static bool Named(string name, out Pose pose)
        {
            if ((name == "sun" || name == "away") && RenderSettings.sun != null) { pose = SunPose(-RenderSettings.sun.transform.forward, name == "sun"); return true; }
            pose = name == "fixed" ? Fixed : name == "wide1" ? Wide1 : name == "wide2" ? Wide2 : default;
            return name == "fixed" || name == "wide1" || name == "wide2";
        }

        /// <summary>
        /// (live10) A man's eye on the field toward the sun or away from it, as the owner's steppe references are taken: <paramref name="facing"/>, 50 m off the field's
        /// middle on the far side from the sun, looking 18 degrees left of it and 3.5 up (the sun high in the frame's right third); else 50 m sunward, the sun behind,
        /// looking 6.5 degrees down over the field. <paramref name="toSun"/>: the way to the sun (unit, Unity's axes).
        /// </summary>
        public static Pose SunPose(Vector3 toSun, bool facing)
        {
            Vector3 h = new Vector3(toSun.x, 0f, toSun.z);
            h = h.sqrMagnitude > 1e-6f ? h.normalized : Vector3.forward;
            if (facing)
            {
                Vector3 eye = -h * 50f + Vector3.up * 1.7f;
                Vector3 look = Quaternion.AngleAxis(-18f, Vector3.up) * h;
                return new Pose { Eye = eye, Aim = eye + look * 100f + Vector3.up * 6.1f, Fov = 50f };
            }
            Vector3 back = h * 50f + Vector3.up * 1.7f;
            return new Pose { Eye = back, Aim = back - h * 100f - Vector3.up * 11.4f, Fov = 50f };
        }
    }
}
