#if ENABLE_INPUT_SYSTEM
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Hacs.Game.Host;
#endif

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The mouse's attack for the played duel (slice P-INPUT), beside <see cref="LiveKeyboard"/>: the page's tap on the man (touch.js's surface and gesture.js's
    /// recogniser, fightui/target.js). A click is a tap: the LEFT button pressed and let go within <see cref="HoldFrom"/> s with the pointer moved no more
    /// than <see cref="DragFrom"/> px from where it went down (gesture.js GESTURE.holdFrom 0.3, dragFrom 14). Moved further it is a drag for good (the camera's
    /// to turn) and never a click; held still longer it is a press, not a click (the page's hold: a shove or a pin, not ported). The right and the middle
    /// buttons only look: they never strike (touch.js: "the right (or middle) button turns the view wherever it is pressed; it never strikes"). The click is
    /// decided at the let-go, so a drag that began on the man is never also a blow.
    /// The place it lands on is the page's (fightUiPlaceOnHim over his head, neck, hips and feet as drawn, in screen px); off him it is nothing (the page
    /// pulses its ring). It goes into <see cref="LiveKeys"/> as the key the pad answers, <see cref="HostPad.ClickKey"/> (`click-head-l`), so the sim and the
    /// key logs see it as they see any key; the pad picks the move of his style that answers it (the weapon's blow for a man holding one).
    /// </summary>
    public static class LiveMouse
    {
        /// <summary>gesture.js GESTURE.dragFrom: px the pointer may wander and still be a click.</summary>
        public const float DragFrom = 14f;
        /// <summary>gesture.js GESTURE.holdFrom: s held still before a press is a hold, not a click.</summary>
        public const float HoldFrom = 0.3f;

        /// <summary>The display's scale against the web's CSS px (Screen.dpi / 96; 1 when the dpi is unknown).</summary>
        public static float DisplayScale => UnityEngine.Screen.dpi > 0f ? UnityEngine.Screen.dpi / 96f : 1f;

        /// <summary>DragFrom in screen px on this display: the web's 14 CSS px times <see cref="DisplayScale"/> (DragFrom itself stays in web px).</summary>
        public static float DragFromPx => DragFrom * DisplayScale;

#if ENABLE_INPUT_SYSTEM
        /// <summary>Set by the HUD side: true for a screen point (px, top-left origin) over a HUD control, whose click is the control's and no blow.</summary>
        public static Func<Vector2, bool> OverUi;

        private static bool _down, _moved;
        private static Vector2 _from;
        private static double _at;   // (real time, s: a slowed playback does not stretch the hold)
        private static readonly int[] Particles = { 0, 1, 8, 13, 14 };
        private static readonly double[] Tap = new double[2];
        private static LiveWatch _watch;
        private static readonly double[][] Figure = { new double[2], new double[2], new double[2], new double[2], new double[2], new double[2] };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            Action<LiveKeys, double> before = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = (keys, now) => { before?.Invoke(keys, now); Poll(keys, now); };
        }

        /// <summary>This frame's mouse into <paramref name="keys"/> (on the player's clock <paramref name="now"/>).</summary>
        public static void Poll(LiveKeys keys, double now)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !Application.isFocused) { _down = false; return; }
            Vector2 at = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _down = OverUi == null || !OverUi(new Vector2(at.x, Screen2Top(at.y)));
                _moved = false;
                _from = at;
                _at = Time.realtimeSinceStartupAsDouble;
            }
            else if (_down && (at - _from).magnitude > DragFromPx) _moved = true;
            // (any other button down with it: the view's, never a blow)
            if (_down && (mouse.rightButton.isPressed || mouse.middleButton.isPressed)) _moved = true;
            if (!mouse.leftButton.wasReleasedThisFrame || !_down) return;
            _down = false;
            if (_moved || Time.realtimeSinceStartupAsDouble - _at >= HoldFrom) return;
            Click(keys, now, at);
        }

        private static float Screen2Top(float y) => UnityEngine.Screen.height - y;

        private static void Click(LiveKeys keys, double now, Vector2 at)
        {
            if (_watch == null) _watch = UnityEngine.Object.FindFirstObjectByType<LiveWatch>();
            if (_watch == null || !_watch.Played || _watch.Viewer == null) return;
            Camera cam = _watch.Viewer.ViewCamera;
            FrameBuffer frame = _watch.Viewer.Drawn;
            LiveJsFrames bout = _watch.Shown;
            int me = _watch.Pad.Player;
            if (cam == null || frame == null || bout == null || me < 0) return;
            // His man: the one locked on, else in a duel the one not played (as the touch controls take him).
            int foe = bout.Status != null && bout.Status.Lock >= 0 && bout.Status.Lock != me ? bout.Status.Lock : bout.FighterCount == 2 ? 1 - me : -1;
            if (foe < 0 || foe >= frame.FighterCount) return;
            // (Hacs.Sim.P's order: 0 head, 1 neck, 8 pelvis, 13 and 14 the feet; screen px, y down, as the pointer is read here)
            for (int i = 0; i < Particles.Length; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(frame.Particle(foe, Particles[i]));
                if (s.z <= 0) return;
                Figure[i][0] = s.x;
                Figure[i][1] = cam.pixelHeight - s.y;
            }
            Tap[0] = at.x;
            Tap[1] = cam.pixelHeight - at.y;
            FightUiPlace place = FightUi.PlaceOnHim(Tap, Figure[0], Figure[1], Figure[2], Figure[3], Figure[4]);
            if (place == null) return;
            string key = HostPad.ClickKey(place.Zone, place.Side);
            keys.Press(key, now);
            keys.Release(key, now);
        }
#else
        public static System.Func<UnityEngine.Vector2, bool> OverUi;
        public static void Poll(LiveKeys keys, double now) { }
#endif
    }
}
