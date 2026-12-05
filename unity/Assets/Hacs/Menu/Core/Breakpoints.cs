namespace Hacs.Menu
{
    /// <summary>
    /// The CSS media queries the menu screens use, as functions of the panel size (UI Toolkit has no media queries; PARITY D3).
    /// The router sets the classes `narrow`, `short` and `very-short` from these, and the screens' USS keys on them.
    /// Narrow is `(max-width: 760px)`; Short is `(max-height: 760px) and (min-width: 761px)` (a laptop; the phone is Narrow);
    /// VeryShort is `(max-height: 460px) and (min-width: 761px)` (boxer.css L2514: a phone on its side). Other queries of boxer.css (640, 560, 420 ...) are added when a screen needs them.
    /// </summary>
    public static class Breakpoints
    {
        public static bool Narrow(float width, float height) => width <= 760f;

        public static bool Short(float width, float height) => height <= 760f && width >= 761f;

        public static bool VeryShort(float width, float height) => height <= 460f && width >= 761f;
    }
}
