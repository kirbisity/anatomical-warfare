namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The one place that says which way a finger's drag turns a camera, from the drag as the glass reports it (px, x right, y DOWN) to radians of the camera's
    /// orbit (yaw from +x toward the page's +z; pitch up over the man). The sign is the page's touch.js (:232 `look(dx * lookYaw, dy * lookPitch)`), the same
    /// for the battle, the duel and the story, which are all the played man's camera. A finger to the right looks to the right, a finger down raises the camera.
    /// The mouse and the pad have their own (MouseCamera, BattleHud.Keys): the page's main.js canvas drag, whose yaw is the other way.
    /// </summary>
    public static class TouchLook
    {
        /// <summary>touch.js TOUCH.lookYaw, lookPitch: radians a page pixel.</summary>
        public const float YawPerPixel = 0.008f, PitchPerPixel = 0.005f;

        public static (float Yaw, float Pitch) Turn(float dx, float dyDown) => (dx * YawPerPixel, dyDown * PitchPerPixel);
    }
}
