using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The phone's frame rate (lane 6, the hub's ruling 2026-12-13): a mobile player asks for 60 frames a second from the moment it boots (iOS paces
    /// at 30 unless asked); the Phone quality level and its URP asset decide what gives to hold it. A PC player is left as it is (vsync paces it).
    /// </summary>
    public static class MobileFrameRate
    {
        public const int Phone = 60;

        /// <summary>The target frame rate for a player: 60 on a mobile one, else -1 (the platform's own pacing).</summary>
        public static int For(bool mobile) => mobile ? Phone : -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = For(true);
        }
    }
}
