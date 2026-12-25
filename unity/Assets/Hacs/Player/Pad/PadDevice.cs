using System;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// The gamepad itself, read once a frame for everybody (the screens' layer, the fight, the controls' list): what is pressed, whose make it is, whether the player's hand is on it
    /// or on the keyboard and mouse (<see cref="Using"/>: every hint follows it at once), its settings, and its motors.
    /// </summary>
    public static class PadDevice
    {
        private const float TriggerAt = 0.45f, TriggerOff = 0.3f;

        private static PadBook _book;
        private static PadSettings _settings;
        private static int _frame = -1;
        private static bool _lt, _rt;
        private static Vector2 _mouse;
        private static readonly PadRumble Shakes = new PadRumble();
        private static bool _shaking;

        public static PadReader Reader { get; } = new PadReader();

        /// <summary>The last hand was on the pad.</summary>
        public static bool Using { get; private set; }

        /// <summary>A pad is connected.</summary>
        public static bool Present { get; private set; }

        public static PadFamily Family { get; private set; }

        /// <summary>The hand went to the pad, or from it to the keys, or the pad is of another make, or its buttons were given other work: what shows buttons is drawn anew.</summary>
        public static event Action Changed;

        /// <summary>The pad in use was pulled out or its battery died.</summary>
        public static event Action Lost;

        /// <summary>The player's buttons.</summary>
        public static PadBook Book => _book ??= PadBook.Load(PlayerPrefs.GetString(PrefKeys.PadKeys, ""));
        public static PadSettings Settings => _settings ??= PadSettings.Load(PlayerPrefs.GetString(PrefKeys.PadSticks, ""));

        public static void Keep()
        {
            PlayerPrefs.SetString(PrefKeys.PadKeys, Book.Save());
            PlayerPrefs.SetString(PrefKeys.PadSticks, Settings.Save());
            Changed?.Invoke();
        }

        public static float Dead => Settings.Dead / 100f;

        /// <summary>A sentence with its buttons named as the pad in hand has them.</summary>
        public static string Say(string text, Lang lang) => PadGlyphs.Fill(text, Book, Family, lang);

#if ENABLE_INPUT_SYSTEM
        private static Gamepad _named;
        private static PadFamily _namedFamily;
#endif

        /// <summary>The device read, once a frame whoever asks first.</summary>
        public static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
#if ENABLE_INPUT_SYSTEM
            Gamepad pad = Gamepad.current;
            bool was = Present;
            Present = pad != null;
            if (pad == null || !Application.isFocused)
            {
                Reader.Clear();
                Still();
                if (was && pad == null && Using) { Set(false); Lost?.Invoke(); }
                return;
            }
            // (asked of a pad once: its name does not change while it is in)
            if (!ReferenceEquals(pad, _named)) { _named = pad; _namedFamily = PadGlyphs.FamilyOf(pad.layout + " " + pad.description.manufacturer + " " + pad.description.product); }
            PadFamily family = _namedFamily;
            bool other = family != Family;
            Family = family;
            Reader.Step(Read(pad), Time.unscaledTimeAsDouble);
            if (Reader.Touched) { if (!Using || other) { Using = true; Changed?.Invoke(); } }
            else if (Using && Hands()) Set(false);
            if (Using) _mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : _mouse;
            Shake(pad);
#endif
        }

        private static void Set(bool on)
        {
            if (Using == on) return;
            Using = on;
            Changed?.Invoke();
        }

#if ENABLE_INPUT_SYSTEM
        // (a press begun and let go within one long frame, a roster's hundred pictures being laid, is a press all the same)
        private static bool Down(UnityEngine.InputSystem.Controls.ButtonControl button) => button.wasPressedThisFrame | button.isPressed;

        private static PadInput Read(Gamepad pad)
        {
            // (a trigger is a button past its middle, and still one till it is well back)
            _lt = pad.leftTrigger.ReadValue() > (_lt ? TriggerOff : TriggerAt);
            _rt = pad.rightTrigger.ReadValue() > (_rt ? TriggerOff : TriggerAt);
            Vector2 left = pad.leftStick.ReadUnprocessedValue(), right = pad.rightStick.ReadUnprocessedValue();
            var now = new PadInput { LeftX = left.x, LeftY = left.y, RightX = right.x, RightY = right.y };
            void On(PadKey key, bool down) { if (down) now = now.With(key); }
            On(PadKey.A, Down(pad.buttonSouth));
            On(PadKey.B, Down(pad.buttonEast));
            On(PadKey.X, Down(pad.buttonWest));
            On(PadKey.Y, Down(pad.buttonNorth));
            On(PadKey.LB, Down(pad.leftShoulder));
            On(PadKey.RB, Down(pad.rightShoulder));
            On(PadKey.LT, _lt);
            On(PadKey.RT, _rt);
            On(PadKey.View, Down(pad.selectButton));
            On(PadKey.Menu, Down(pad.startButton));
            On(PadKey.L3, Down(pad.leftStickButton));
            On(PadKey.R3, Down(pad.rightStickButton));
            On(PadKey.Up, Down(pad.dpad.up));
            On(PadKey.Down, Down(pad.dpad.down));
            On(PadKey.Left, Down(pad.dpad.left));
            On(PadKey.Right, Down(pad.dpad.right));
            return now;
        }

        /// <summary>A key pressed, a mouse's button or the mouse moved on purpose (not the desk shaken).</summary>
        private static bool Hands()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.anyKey.wasPressedThisFrame) return true;
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            return mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || (mouse.position.ReadValue() - _mouse).sqrMagnitude > 9f;
        }

        private static void Shake(Gamepad pad)
        {
            HitFeelSettings feel = HitFeelPrefs.Current;
            (float low, float high) = Using && feel.On("haptic") ? Shakes.Levels(Time.unscaledTimeAsDouble, (float)feel.Intensity("haptic")) : (0f, 0f);
            if (low <= 0f && high <= 0f) { Still(); return; }
            _shaking = true;
            pad.SetMotorSpeeds(low, high);
        }
#endif

        /// <summary>The keyboard's keys that work a screen, as a pad's: the arrows, Enter (A), Escape (B), Tab and Shift+Tab (RB, LB), Page Down and Up (RT, LT).</summary>
        public static PadInput KeysHeld()
        {
            var now = new PadInput();
#if ENABLE_INPUT_SYSTEM
            Keyboard keys = Keyboard.current;
            if (keys == null || !Application.isFocused) return now;
            void On(PadKey key, bool down) { if (down) now = now.With(key); }
            On(PadKey.Up, keys.upArrowKey.isPressed);
            On(PadKey.Down, keys.downArrowKey.isPressed);
            On(PadKey.Left, keys.leftArrowKey.isPressed);
            On(PadKey.Right, keys.rightArrowKey.isPressed);
            On(PadKey.A, keys.enterKey.isPressed || keys.numpadEnterKey.isPressed);
            On(PadKey.B, keys.escapeKey.isPressed);
            On(keys.shiftKey.isPressed ? PadKey.LB : PadKey.RB, keys.tabKey.isPressed);
            On(PadKey.LT, keys.pageUpKey.isPressed);
            On(PadKey.RT, keys.pageDownKey.isPressed);
#endif
            return now;
        }

        /// <summary>The mouse pressed, or moved more than a shaken desk moves it, since <paramref name="at"/> (kept up to date).</summary>
        public static bool MouseStirred(ref Vector2 at)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            Vector2 now = mouse.position.ReadValue();
            bool moved = (now - at).sqrMagnitude > 36f || mouse.leftButton.wasPressedThisFrame;
            if (moved) at = now;
            return moved;
#else
            return false;
#endif
        }

        /// <summary>A shake begun; nothing with the pad out of hand or its vibration off.</summary>
        public static void Rumble(PadPulse pulse) { if (Using) Shakes.Add(pulse, Time.unscaledTimeAsDouble); }

        /// <summary>The motors stopped (a pause, the window left, the game closed: a motor left on goes on by itself).</summary>
        public static void Still()
        {
            Shakes.Clear();
            if (!_shaking) return;
            _shaking = false;
#if ENABLE_INPUT_SYSTEM
            Gamepad.current?.ResetHaptics();
            foreach (Gamepad each in Gamepad.all) each.ResetHaptics();
#endif
        }
    }
}
