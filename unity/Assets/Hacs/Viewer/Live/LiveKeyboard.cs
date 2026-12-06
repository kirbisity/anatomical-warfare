#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Viewer
{
    /// <summary>
    /// The keyboard read for the played duel (slice LS4): the Input System's keyboard, each frame, to <see cref="LiveKeys"/> under the page's key
    /// names (KeyboardEvent.key lower-cased: 'w', 'arrowup', 'shift', 'tab', ' ', ',', '.'), timed on the player's clock. A press and its letting go
    /// within one frame come as both, in that order (a tap of the guard is still a tap). Only the keys the page answers in a fight are read.
    /// Unity names the key, not the character: Shift and ',' is ',' here (the page would read '<' and do nothing).
    /// </summary>
    public static class LiveKeyboard
    {
#if ENABLE_INPUT_SYSTEM
        private static readonly (Key key, string name)[] Keys = Table();

        private static (Key, string)[] Table()
        {
            var keys = new System.Collections.Generic.List<(Key, string)>();
            for (Key k = Key.A; k <= Key.Z; k++) keys.Add((k, ((char)('a' + (k - Key.A))).ToString()));
            for (Key k = Key.Digit1; k <= Key.Digit9; k++) keys.Add((k, ((char)('1' + (k - Key.Digit1))).ToString()));
            keys.Add((Key.Digit0, "0"));
            keys.Add((Key.UpArrow, "arrowup"));
            keys.Add((Key.DownArrow, "arrowdown"));
            keys.Add((Key.LeftArrow, "arrowleft"));
            keys.Add((Key.RightArrow, "arrowright"));
            keys.Add((Key.LeftShift, "shift"));
            keys.Add((Key.RightShift, "shift"));
            keys.Add((Key.Tab, "tab"));
            keys.Add((Key.Space, " "));
            keys.Add((Key.Comma, ","));
            keys.Add((Key.Period, "."));
            keys.Add((Key.Slash, "/"));
            keys.Add((Key.Minus, "-"));
            keys.Add((Key.Equals, "="));
            keys.Add((Key.Semicolon, ";"));
            keys.Add((Key.Quote, "'"));
            keys.Add((Key.LeftBracket, "["));
            keys.Add((Key.RightBracket, "]"));
            return keys.ToArray();
        }

        /// <summary>The keyboard is there.</summary>
        public static bool Present => Keyboard.current != null;

        /// <summary>This frame's presses and lettings go into <paramref name="keys"/>, at <paramref name="now"/> (the player's clock).</summary>
        public static void Poll(LiveKeys keys, double now)
        {
            Keyboard board = Keyboard.current;
            if (board == null) return;
            foreach ((Key key, string name) in Keys)
            {
                var control = board[key];
                if (control == null) continue;
                bool pressed = control.wasPressedThisFrame, released = control.wasReleasedThisFrame;
                if (pressed) keys.Press(name, now);
                if (released && !(name == "shift" && (board.leftShiftKey.isPressed || board.rightShiftKey.isPressed))) keys.Release(name, now);
            }
        }
#else
        public static bool Present => false;
        public static void Poll(LiveKeys keys, double now) { }
#endif
    }
}
