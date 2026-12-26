namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The one place that says which way a finger's drag turns a camera, from the drag as the glass reports it (px, x right, y DOWN) to radians of the camera's
    /// orbit (yaw from +x toward the page's +z; pitch up over the man). The sign is the page's touch.js (:232 `look(dx * lookYaw, dy * lookPitch)`), the same
    /// for the battle, the duel and the story, which are all the played man's camera. A finger to the right looks to the right, a finger down raises the camera.
    /// Watching is another camera in the page, main.js's canvas drag (:3319), whose yaw is the other way: the field is taken hold of and follows the finger
    /// (<see cref="Watch"/>). The mouse's drag is that same code there and here (MouseCamera); the pad has its own (BattleHud.Keys).
    /// </summary>
    public static class TouchLook
    {
        /// <summary>touch.js TOUCH.lookYaw, lookPitch: radians a page pixel.</summary>
        public const float YawPerPixel = 0.008f, PitchPerPixel = 0.005f;

        /// <summary>main.js :3319-3320: watching, radians a page pixel.</summary>
        public const float WatchYawPerPixel = 0.008f, WatchPitchPerPixel = 0.006f;

        /// <summary>The played man's camera.</summary>
        public static (float Yaw, float Pitch) Turn(float dx, float dyDown) => (dx * YawPerPixel, dyDown * PitchPerPixel);

        /// <summary>The watching camera.</summary>
        public static (float Yaw, float Pitch) Watch(float dx, float dyDown) => (-dx * WatchYawPerPixel, dyDown * WatchPitchPerPixel);

        /// <summary>Two fingers, <paramref name="before"/> px apart and now <paramref name="after"/>: the watching camera's distance times this (main.js :3325; apart comes in).</summary>
        public static float Pinch(float before, float after) => before / (after > 1f ? after : 1f);
    }
}
