using System.Runtime.InteropServices;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// What the system says about motion, as the page's `prefers-reduced-motion: reduce` reads it. Windows: "Show animations in Windows" off is the setting
    /// (SPI_GETCLIENTAREAANIMATION). Other platforms: not read yet (iOS needs UIAccessibilityIsReduceMotionEnabled through a native plug-in, Android the animator
    /// duration scale): false, so Auto means full motion there until they are, and the player's own setting (SettingsScreen) decides.
    /// </summary>
    public static class OsMotion
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint SpiGetClientAreaAnimation = 0x1042;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);

        public static bool Reduced()
        {
            int animations = 1;
            return SystemParametersInfo(SpiGetClientAreaAnimation, 0, ref animations, 0) && animations == 0;
        }
#else
        public static bool Reduced() => false;
#endif
    }
}
