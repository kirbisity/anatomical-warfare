#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Viewer
{
    /// <summary>
    /// The keyboard read for the played duel (slice LS4): the Input System's keyboard, each frame, to <see cref="LiveKeys"/> under the page's key
    /// names (KeyboardEvent.key lower-cased: 'w', 'arrowup', 'shift', 'tab', ' ', ',', '.'), timed on the player's clock. A press and its letting go
    /// within one frame come as both, in that order (a tap of the guard is still a tap). Only the keys the page answers in a fight are read.
    /// Shift held changes a key's name as the browser's KeyboardEvent.key does on a US keyboard (',' is '<', '.' is '>', '1' is '!'), which the
    /// page then does not answer, as on the page; letters are lower-cased by the page, so a letter is itself either way. A key is let go under the
    /// name it was pressed with (the page would let it go under the name of the moment: they differ only if Shift changes in between).
    /// </summary>
    public static class LiveKeyboard
    {
#if ENABLE_INPUT_SYSTEM
        private static readonly (Key key, string name)[] Keys = Table();
        /// <summary>KeyboardEvent.key with Shift held, US layout (letters: the page lower-cases them).</summary>
        private static readonly System.Collections.Generic.Dictionary<string, string> Shifted = new System.Collections.Generic.Dictionary<string, string>
        {
            { "1", "!" }, { "2", "@" }, { "3", "#" }, { "4", "$" }, { "5", "%" }, { "6", "^" }, { "7", "&" }, { "8", "*" }, { "9", "(" }, { "0", ")" },
            { ",", "<" }, { ".", ">" }, { "/", "?" }, { "-", "_" }, { "=", "+" }, { ";", ":" }, { "'", "\"" }, { "[", "{" }, { "]", "}" },
        };
        private static readonly string[] PressedAs = new string[Table().Length];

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
            // (for Route only: the page answers neither)
            keys.Add((Key.LeftCtrl, "ctrl"));
            keys.Add((Key.RightCtrl, "ctrl"));
            keys.Add((Key.LeftAlt, "alt"));
            return keys.ToArray();
        }

        /// <summary>The key pressed this frame by its page name ("escape" too), or null: the controls' list asks it for an action's new key.</summary>
        public static string PressedNow()
        {
            Keyboard board = Keyboard.current;
            if (board == null) return null;
            if (board.escapeKey.wasPressedThisFrame) return "escape";
            foreach ((Key key, string name) in Keys) if (board[key] != null && board[key].wasPressedThisFrame) return name;
            return null;
        }

        /// <summary>The keyboard is there.</summary>
        public static bool Present => Keyboard.current != null;

        private static bool _focused = true;

        /// <summary>The window has the focus (a walk that proves the loss of it puts its own here).</summary>
        public static System.Func<bool> Focused = () => UnityEngine.Application.isFocused;

        /// <summary>
        /// The game's own say over the keys (the player's key book): a key pressed (true) or let go, by its page name, and the page's key it goes to the fight as; null: it does not
        /// go there. Set, Shift changes no name (a runner's 8 is still an 8) and the sound's own keys (F8, M) are left to the settings. Null: the page's keys as they are.
        /// </summary>
        public static System.Func<string, bool, string> Route;

        // (the live watch reads the keyboard through this; the viewer's assembly knows no Input System)
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => LiveWatch.KeyboardPoll = Poll;

        /// <summary>This frame's presses and lettings go into <paramref name="keys"/>, at <paramref name="now"/> (the player's clock).</summary>
        public static void Poll(LiveKeys keys, double now)
        {
            // (the window lost the focus: every key let go, as the page's blur)
            bool focused = Focused();
            if (_focused && !focused) { keys.Blur(); System.Array.Clear(PressedAs, 0, PressedAs.Length); }
            _focused = focused;
            Keyboard board = Keyboard.current;
            if (board == null || !focused) return;
            // (slice V1, the sound's keys, V1-audio: F8 the page's mix or Unity's, M mute)
            var sound = Hacs.Viewer.Audio.HacsAudio.Current;
            if (Route == null && sound != null && board.f8Key.wasPressedThisFrame) Hacs.Viewer.Audio.HacsAudio.SetPageMix(!sound.Settings.PageMix);
            if (Route == null && sound != null && board.mKey.wasPressedThisFrame) Hacs.Viewer.Audio.HacsAudio.ToggleMute();
            bool shift = board.leftShiftKey.isPressed || board.rightShiftKey.isPressed;
            for (int i = 0; i < Keys.Length; i++)
            {
                (Key key, string name) = Keys[i];
                var control = board[key];
                if (control == null) continue;
                bool pressed = control.wasPressedThisFrame, released = control.wasReleasedThisFrame;
                if (Route != null)
                {
                    if (pressed)
                    {
                        PressedAs[i] = Route(name, true);
                        if (PressedAs[i] != null) keys.Press(PressedAs[i], now);
                    }
                    if (!released || name == "shift" && shift) continue;
                    Route(name, false);
                    if (PressedAs[i] != null) keys.Release(PressedAs[i], now);
                    PressedAs[i] = null;
                    continue;
                }
                if (name == "ctrl" || name == "alt") continue;
                if (pressed)
                {
                    PressedAs[i] = shift && Shifted.TryGetValue(name, out string upper) ? upper : name;
                    keys.Press(PressedAs[i], now);
                }
                if (released && !(name == "shift" && shift)) keys.Release(PressedAs[i] ?? name, now);
            }
        }
#else
        public static System.Func<string, bool, string> Route;
        public static string PressedNow() => null;
        public static bool Present => false;
        public static void Poll(LiveKeys keys, double now) { }
#endif
    }
}
