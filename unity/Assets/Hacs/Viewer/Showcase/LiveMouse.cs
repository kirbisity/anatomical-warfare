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
    /// to turn) and never a click; held still longer it is a press, not a click: the page's hold, a shove or a pin (the pad's shove key, as the touch's hold sends it). The right and the middle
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
        /// <summary>The mouse strikes (the player's setting): off, its left button only turns the view and presses the screen's buttons.</summary>
        public static bool Strikes = true;

        /// <summary>Set by the HUD side: true for a screen point (px, top-left origin) over a HUD control, whose click is the control's and no blow.</summary>
        public static Func<Vector2, bool> OverUi;

        private static bool _down, _moved, _held;
        private static Vector2 _from;
        private static double _at;   // (real time, s: a slowed playback does not stretch the hold)
        private static LiveWatch _watch;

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
            if (mouse == null || !Application.isFocused || !Strikes) { _down = false; return; }
            Vector2 at = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _down = OverUi == null || !OverUi(new Vector2(at.x, Screen2Top(at.y)));
                _moved = false;
                _held = false;
                _from = at;
                _at = Time.realtimeSinceStartupAsDouble;
            }
            else if (_down && (at - _from).magnitude > DragFromPx) _moved = true;
            // (any other button down with it: the view's, never a blow)
            if (_down && (mouse.rightButton.isPressed || mouse.middleButton.isPressed)) _moved = true;
            // (the page's press, gesture.js hold: held still past HoldFrom it is a shove, or a man down held to the floor: the pad's shove key, aimed along the
            // pointer's ray as the touch's hold aims it (LiveTouch). The yard's shove step asks a mouse for it; the walk of 12-20 found no way to do it.)
            if (_down && !_moved && !_held && Time.realtimeSinceStartupAsDouble - _at >= HoldFrom) { _held = true; Hold(keys, now, at); }
            if (!mouse.leftButton.wasReleasedThisFrame || !_down) return;
            _down = false;
            if (_moved || Time.realtimeSinceStartupAsDouble - _at >= HoldFrom) return;
            Click(keys, now, at);
        }

        private static void Hold(LiveKeys keys, double now, Vector2 at)
        {
            if (_watch == null) _watch = UnityEngine.Object.FindFirstObjectByType<LiveWatch>();
            if (_watch == null || !_watch.Played || _watch.Viewer == null) return;
            Camera cam = _watch.Viewer.ViewCamera;
            string key = HostPad.ShoveKey;
            if (cam != null && UnityEngine.Screen.width > 0 && UnityEngine.Screen.height > 0)
            {
                // (the screen's px to the camera's, which a dynamic resolution may draw smaller)
                Ray ray = cam.ScreenPointToRay(new Vector3(at.x / UnityEngine.Screen.width * cam.pixelWidth, at.y / UnityEngine.Screen.height * cam.pixelHeight, 0f));
                key = LiveTouch.ShoveKeyOf(ray.origin, ray.direction);
            }
            keys.Press(key, now);
            keys.Release(key, now);
        }

        private static float Screen2Top(float y) => UnityEngine.Screen.height - y;

        private static void Click(LiveKeys keys, double now, Vector2 at)
        {
            if (_watch == null) _watch = UnityEngine.Object.FindFirstObjectByType<LiveWatch>();
            if (_watch == null || !_watch.Played || _watch.Viewer == null) return;
            string key = KeyAt(_watch, at, DisplayScale);
            if (key == null) return;
            keys.Press(key, now);
            keys.Release(key, now);
        }

        /// <summary>
        /// (mac/phone-controls) The click key for a press at <paramref name="at"/> (screen px, y up) on <paramref name="watch"/>'s fight, through the
        /// shared <see cref="TouchAim"/> in the web's px (the screen's over <paramref name="scale"/>): null off him.
        /// </summary>
        public static string KeyAt(LiveWatch watch, Vector2 at, float scale)
        {
            Camera cam = watch.Viewer.ViewCamera;
            FrameBuffer frame = watch.Viewer.Drawn;
            if (cam == null || frame == null) return null;
            int foe = TouchAim.Foe(watch.Shown, frame, watch.Pad.Player, cam);
            float s = scale > 0f ? scale : 1f;
            var size = new Vector2(cam.pixelWidth / s, cam.pixelHeight / s);
            if (!TouchAim.Figure(cam, frame, foe, size, Figure)) return null;
            return TouchAim.KeyOf(TouchAim.Place(new Vector2(at.x, cam.pixelHeight - at.y) / s, Figure));
        }

        private static readonly Vector2[] Figure = new Vector2[5];
#else
        public static bool Strikes = true;
        public static System.Func<UnityEngine.Vector2, bool> OverUi;
        public static void Poll(LiveKeys keys, double now) { }
#endif
    }
}
