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

        /// <summary>(final) The held battle let run, slowly or at its pace, and stopped again (the tuner's "call"): dust, smoke and the fight seen moving in a still.</summary>
        public static System.Action<bool> Playing;
        public static System.Action<float> Pace;
        /// <summary>The watched fight's own step a drawn frame (s; 0: by the clock). A live fight goes by the clock's real time (LiveWatch.FixedDt), whatever
        /// Time.captureDeltaTime says: stepped without this, two drawn frames of a batch editor were a fifth of a second of the fight.</summary>
        public static System.Action<float> Fixed;
        /// <summary>The held fight played for this many drawn frames at a sixtieth of a second each (Time.captureDeltaTime), then stopped: a batch editor draws a few
        /// frames a second, and by the clock the fight skips a dozen frames between two drawn, so what reads it frame by frame (a footfall's dust) sees nothing.</summary>
        public static int Steps;
        public static void Step60() => Step(60);
        public static void Step180() => Step(180);
        public static void Step600() => Step(600);
        private static void Step(int frames) { Steps = frames; UnityEngine.Time.captureDeltaTime = 1f / 60f; Fixed?.Invoke(1f / 60f); Run(); }
        /// <summary>A frame of the hold: the stepping counted down, and the fight stopped at its end.</summary>
        public static void Stepped() { if (Steps > 0 && --Steps == 0) Stop(); }
        public static void Run() { Pace?.Invoke(1f); Playing?.Invoke(true); }
        /// <summary>At a quarter speed: a batch editor draws a few frames a second, and what reads the fight frame by frame (a footfall's dust) needs them close.</summary>
        public static void Slow() { Pace?.Invoke(0.25f); Playing?.Invoke(true); }
        public static void Stop() { Steps = 0; UnityEngine.Time.captureDeltaTime = 0f; Fixed?.Invoke(0f); Playing?.Invoke(false); }

        public struct Pose { public Vector3 Eye, Aim; public float Fov; }

        /// <summary>The walk's three stills' poses (m, Unity's axes): high off the field's corner over its middle; behind one end from high up; across from the far corner.</summary>
        public static readonly Pose Fixed = new Pose { Eye = new Vector3(-28f, 7f, -22f), Aim = new Vector3(6f, 1.5f, 4f), Fov = 50f };
        public static readonly Pose Wide1 = new Pose { Eye = new Vector3(-150f, 60f, -190f), Aim = new Vector3(0f, 0f, 60f), Fov = 55f };
        public static readonly Pose Wide2 = new Pose { Eye = new Vector3(190f, 75f, 150f), Aim = new Vector3(-20f, 0f, -20f), Fov = 55f };

        private static readonly Pose[] Shores =
        {
            new Pose { Eye = new Vector3(15f, 8.5f, -23f), Aim = new Vector3(-4f, 1.4f, 9f), Fov = 52f },
            new Pose { Eye = new Vector3(70f, 48f, -125f), Aim = new Vector3(-12f, 0f, 6f), Fov = 55f },
            new Pose { Eye = new Vector3(105f, 46f, 125f), Aim = new Vector3(-14f, 0f, -4f), Fov = 55f },
        };

        /// <summary>
        /// (12-22) The places whose own stand in the way of the walk's three poses: the canal town's houses stand where the fixed eye does, its fields where the wide ones look from
        /// (fixed: from the court's north-west corner over the fight to the quay and the houses on the water; the wides: over the south rows, and from the back street).
        /// </summary>
        public static readonly System.Collections.Generic.Dictionary<string, Pose[]> Own = new System.Collections.Generic.Dictionary<string, Pose[]>
        {
            ["canaltown"] = new[]
            {
                new Pose { Eye = new Vector3(-17f, 6.5f, 8.8f), Aim = new Vector3(7f, 0.6f, -9f), Fov = 55f },
                new Pose { Eye = new Vector3(-95f, 38f, -105f), Aim = new Vector3(4f, 0f, 6f), Fov = 55f },
                new Pose { Eye = new Vector3(105f, 42f, 100f), Aim = new Vector3(-6f, 0f, -12f), Fov = 55f },
            },
            // (final: Agincourt's field lies between two woods and the walk's eye stood inside the southern one, a black frame: from the wood's edge at the field's
            // west end down its length; the wides stand over the trees as they did)
            ["agincourt"] = new[] { new Pose { Eye = new Vector3(-40f, 8f, -5f), Aim = new Vector3(6f, 1.5f, 2f), Fov = 50f }, Wide1, Wide2 },
            // (the coasts: the walk's eye stood in the fort or its bastion; from the besiegers' side of the curtain over the breach to the north water, and from the sea either way)
            ["hospitallerFort"] = Shores, ["coastFort"] = Shores, ["coastVillage"] = Shores,
            ["dunnottar"] = new[]
            {
                new Pose { Eye = new Vector3(-28f, 7f, 20f), Aim = new Vector3(12f, -4f, 160f), Fov = 50f },
                new Pose { Eye = new Vector3(-150f, 40f, 40f), Aim = new Vector3(20f, -14f, 190f), Fov = 55f },
                new Pose { Eye = new Vector3(190f, 45f, 330f), Aim = new Vector3(20f, -10f, 170f), Fov = 55f },
            },
        };

        /// <summary>The pose <paramref name="which"/> (0 fixed, 1 and 2 the wides) at <paramref name="place"/>: its own, else the walk's.</summary>
        public static Pose At(string place, int which) => place != null && Own.TryGetValue(place, out Pose[] own) ? own[which] : which == 0 ? Fixed : which == 1 ? Wide1 : Wide2;

        /// <summary>The key of the place now standing (null: none staged).</summary>
        public static string Place { get { ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>(); return director != null ? director.Stage?.Key : null; } }

        public static bool Named(string name, out Pose pose)
        {
            if ((name == "sun" || name == "away") && RenderSettings.sun != null) { pose = SunPose(-RenderSettings.sun.transform.forward, name == "sun"); return true; }
            pose = name == "fixed" ? At(Place, 0) : name == "wide1" ? At(Place, 1) : name == "wide2" ? At(Place, 2) : default;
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
