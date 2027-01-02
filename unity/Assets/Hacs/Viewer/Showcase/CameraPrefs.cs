using Hacs.Menu;
using Hacs.Menu.UI;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The Settings screen's two camera choices as the fight reads them (the menu keeps them in PlayerPrefs under <see cref="Hacs.Prefs.PrefKeys"/>): the viewpoint
    /// (left, behind, right: the index into <see cref="FollowCam.Views"/>) and the breath (the camera's small drift). The breath, with none kept, is off under reduced
    /// motion (the player's own motion choice, Auto following the system), as <see cref="DisplaySettings.Read"/> says.
    /// </summary>
    public static class CameraPrefs
    {
        private sealed class Store : Hacs.Prefs.IPrefsStore
        {
            public bool HasKey(string key) => PlayerPrefs.HasKey(key);
            public string GetString(string key) => PlayerPrefs.GetString(key, "");
            public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
            public int GetInt(string key) => PlayerPrefs.GetInt(key, 0);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        }

        /// <summary>The viewpoint kept, as an index into <see cref="FollowCam.Views"/> (the default, left, is 0).</summary>
        public static int View() => ViewIndex(DisplaySettings.Read(new Store(), DisplaySettings.CameraView));

        /// <summary>A viewpoint's name as its index (an unknown name the default).</summary>
        public static int ViewIndex(string name)
        {
            int at = System.Array.IndexOf(FollowCam.Views, name);
            return at < 0 ? 0 : at;
        }

        /// <summary>The lightning's flashes' height (StormCourse.Soften): 1, or SoftFlash when the player chose soft or, with nothing kept, the motion is reduced.</summary>
        public static float SoftFlash = 0.25f;
        public static double Flash()
        {
            bool reduced = Hacs.Menu.Motion.IsReduced(Hacs.Menu.Motion.FromStored(PlayerPrefs.GetInt(Hacs.Prefs.PrefKeys.Motion, 0)), OsMotion.Reduced());
            return DisplaySettings.Read(new Store(), DisplaySettings.Flashes, reduced) == "soft" ? SoftFlash : 1.0;
        }

        /// <summary>Whether the camera breathes: the kept choice, else on unless the motion is reduced.</summary>
        public static bool Breath()
        {
            bool reduced = Hacs.Menu.Motion.IsReduced(Hacs.Menu.Motion.FromStored(PlayerPrefs.GetInt(Hacs.Prefs.PrefKeys.Motion, 0)), OsMotion.Reduced());
            return DisplaySettings.Read(new Store(), DisplaySettings.CameraBreath, reduced) == "on";
        }
    }
}
