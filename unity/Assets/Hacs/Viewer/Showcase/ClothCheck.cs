using System;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The simulated cloth looked at in whatever fight is open (each method a live tuner's "call", as <see cref="KitCheck"/>'s): the switch turned, what it is doing said, and the solver's
    /// figures set while it runs (they are the game's own, the same for every man and place: set here to find them, then written into <see cref="ClothPiece.Spec"/>).
    /// </summary>
    public static class ClothCheck
    {
        private static BattleViewer Viewer => Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no battle is open");

        public static void Off() => Mode(0);
        public static void One() => Mode(1);
        public static void Two() => Mode(2);

        public static void Mode(int mode)
        {
            ClothSwitch.Mode = mode;
            Debug.Log("[cloth] mode " + ClothSwitch.Mode + (ClothSwitch.Ready ? "" : " (no solver yet: it starts with the first frame drawn)"));
        }

        /// <summary>The held fight moved on by so many sixtieths of a second (at the hold's pace) and stopped: frame by frame, for a run of stills.</summary>
        public static void Step1() => Step(1);
        public static void Step2() => Step(2);
        public static void Step4() => Step(4);
        private static void Step(int frames) { LiveHold.Steps = frames; Time.captureDeltaTime = 1f / 60f; LiveHold.Clock?.Invoke(1f / 60f); LiveHold.Playing?.Invoke(true); }
        public static void Hide() => BodyRenderer.ClothShown = false;
        public static void Show() => BodyRenderer.ClothShown = true;
        public static void Step2Hidden() { Hide(); Follow(); Step(2); }
        public static void Step2Shown() { Show(); Follow(); Step(2); }

        private static Vector3 _mid;
        private static bool _following;
        /// <summary>The held camera 5.5 m off to the side of the first two fighters, both whole in it, going with them.</summary>
        public static void Follow()
        {
            BattleViewer viewer = Viewer;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            if (director == null || viewer.Drawn == null || viewer.Drawn.FighterCount < 2) return;
            Vector3 a = viewer.Drawn.Particle(0, global::Hacs.Sim.P.Pelvis), b = viewer.Drawn.Particle(1, global::Hacs.Sim.P.Pelvis), to = (a + b) / 2;
            to.y = Mathf.Min(viewer.Drawn.Particle(0, global::Hacs.Sim.P.LFoot).y, viewer.Drawn.Particle(1, global::Hacs.Sim.P.LFoot).y) + 0.95f;
            _mid = _following ? Vector3.Lerp(_mid, to, 0.12f) : to;
            _following = true;
            director.HoldAim = _mid;
            director.HoldEye = _mid + new Vector3(0f, 0.35f, -5.5f);
            director.HoldFov = 40f;
        }
        public static void Unfollow() => _following = false;
        public static void Quarter() => LiveHold.Pace?.Invoke(0.25f);
        public static void Full() => LiveHold.Pace?.Invoke(1f);

        /// <summary>What the cloth is doing now.</summary>
        public static void Report() => Debug.Log("[cloth] " + Viewer.Bodies.ClothReport());

        /// <summary>A line in the log every so many seconds (0: none).</summary>
        public static void Log(double seconds) => BodyRenderer.ClothLogEvery = seconds;

        public static void Kits(bool on) { BodyRenderer.ClothKits = on; Remake(); }

        /// <summary>
        /// The figures as the live tuner's knobs ("knobs":"ClothCheck.Ease=0.6,ClothCheck.Fold=0.05","call":"Hacs.Viewer.Showcase.ClothCheck.Apply"): a knob is a
        /// static of this assembly, so they stand here and <see cref="Apply"/> puts those that were set (not NaN) into the solver's and the garment's, and makes the
        /// cloth again where the garment's changed.
        /// </summary>
        public static float Ease = float.NaN, Fold = float.NaN, Stretch = float.NaN, Reach = float.NaN, Hold = float.NaN, HoldLeast = float.NaN, Face = float.NaN, Drag = float.NaN,
            Damp = float.NaN, Passes = float.NaN, Wind = float.NaN, KitLoose = float.NaN, Slack = float.NaN, Long = float.NaN, EdgeStretch = float.NaN, EdgeFold = float.NaN, Slide = float.NaN, Friction = float.NaN, Parts = float.NaN;

        public static void Apply()
        {
            bool made = false;
            if (!float.IsNaN(Ease)) { made |= ClothGarment.Spec.Ease != Ease; ClothGarment.Spec.Ease = Ease; }
            if (!float.IsNaN(Fold)) { made |= ClothGarment.Spec.Fold != Fold; ClothGarment.Spec.Fold = Fold; }
            if (!float.IsNaN(Stretch)) { made |= ClothGarment.Spec.Stretch != Stretch; ClothGarment.Spec.Stretch = Stretch; }
            if (!float.IsNaN(Reach)) { made |= ClothGarment.Spec.Reach != Reach; ClothGarment.Spec.Reach = Reach; }
            if (!float.IsNaN(KitLoose)) { made |= ClothInputs.KitLoose != KitLoose; ClothInputs.KitLoose = KitLoose; }
            if (!float.IsNaN(Long)) { made |= ClothGarment.Spec.Long != Long; ClothGarment.Spec.Long = Long; }
            if (!float.IsNaN(EdgeStretch)) { made |= ClothGarment.Spec.EdgeStretch != EdgeStretch; ClothGarment.Spec.EdgeStretch = EdgeStretch; }
            if (!float.IsNaN(EdgeFold)) { made |= ClothGarment.Spec.EdgeFold != EdgeFold; ClothGarment.Spec.EdgeFold = EdgeFold; }
            if (!float.IsNaN(Parts)) { int parts = Parts >= 0.5f ? 1 : 0; made |= ClothGarment.Spec.Parts != parts; ClothGarment.Spec.Parts = parts; }
            if (!float.IsNaN(Slide)) ClothPiece.Spec.Slide = Slide;
            if (!float.IsNaN(Friction)) ClothPiece.Spec.Friction = Friction;
            if (!float.IsNaN(Hold)) ClothPiece.Spec.Hold = Hold;
            if (!float.IsNaN(HoldLeast)) ClothPiece.Spec.HoldLeast = HoldLeast;
            if (!float.IsNaN(Face)) ClothPiece.Spec.Face = Face;
            if (!float.IsNaN(Drag)) ClothPiece.Spec.Drag = Drag;
            if (!float.IsNaN(Damp)) ClothPiece.Spec.Damp = Damp;
            if (!float.IsNaN(Slack)) ClothPiece.Spec.Slack = Slack;
            if (!float.IsNaN(Wind)) ClothPiece.Spec.Wind = Wind;
            if (!float.IsNaN(Passes)) ClothPiece.Spec.Passes = Mathf.Max(1, Mathf.RoundToInt(Passes));
            if (made) Viewer.Bodies.ClothRemake();
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[cloth] ease {0}, fold {1}, stretch {2}, reach {3}, kit loose {4}; hold {5} to {6}, face {7}, drag {8}, damp {9}, slack {10}, wind {11}, passes {12}{13}",
                ClothGarment.Spec.Ease, ClothGarment.Spec.Fold, ClothGarment.Spec.Stretch, ClothGarment.Spec.Reach, ClothInputs.KitLoose, ClothPiece.Spec.Hold, ClothPiece.Spec.HoldLeast, ClothPiece.Spec.Face,
                ClothPiece.Spec.Drag, ClothPiece.Spec.Damp, ClothPiece.Spec.Slack, ClothPiece.Spec.Wind, ClothPiece.Spec.Passes, made ? "; the cloth made again" : ""));
        }

        /// <summary>Every man's body made again: his cloth's tables with it (after a figure of <see cref="ClothGarment.Spec"/> is changed).</summary>
        public static void Remake()
        {
            BattleViewer viewer = Viewer;
            viewer.Rebuilder.RebuildFighter(viewer.Source, 0);
        }

        /// <summary>A figure by its name ("Steps", "Passes", "Drag", "Reach", "Stretch", ...), of the solver's or of the garment's (then <see cref="Remake"/>).</summary>
        public static void Set(string name, double value)
        {
            foreach (Type spec in new[] { typeof(ClothPiece.Spec), typeof(ClothGarment.Spec) })
            {
                System.Reflection.FieldInfo field = spec.GetField(name);
                if (field == null) continue;
                field.SetValue(null, Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
                Debug.Log("[cloth] " + spec.Name + "." + name + " = " + field.GetValue(null) + (spec == typeof(ClothGarment.Spec) ? " (Remake to take it)" : ""));
                return;
            }
            Debug.LogWarning("[cloth] no figure named " + name);
        }
    }
}
