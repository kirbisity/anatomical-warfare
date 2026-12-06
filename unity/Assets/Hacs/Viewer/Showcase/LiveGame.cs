using Hacs.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The live game's way in and out (slice LS5). The menu leaves a request (<see cref="LiveLaunch"/>: the duel and the man played, or watched) and loads
    /// the showcase scene; when that scene is up this starts the bout the request names (the sidecar, the HUD in its game form: the controls the viewer
    /// and the watch draw give way). <see cref="Menu"/> is the way back: the sidecar is closed first, then the menu scene is loaded. No scene is edited:
    /// the hook is on <see cref="SceneManager.sceneLoaded"/>, which runs after the scene's own Awake and OnEnable.
    /// </summary>
    public static class LiveGame
    {
        /// <summary>A bout was begun from the menu in this process (the tests read it).</summary>
        public static Duel Started { get; private set; }
        /// <summary>Called with the watch just made, before its first frame (the clip's run sets its lockstep and fixed step here).</summary>
        public static System.Action<LiveWatch> Configure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (!LiveLaunch.Pending) return;
            var director = Object.FindAnyObjectByType<ShowcaseDirector>();
            if (director == null) return;
            Begin(director);
        }

        /// <summary>Start the bout the menu asked for in this director's scene.</summary>
        public static LiveWatch Begin(ShowcaseDirector director)
        {
            Duel duel = LiveLaunch.Take(out int playAs);
            if (duel == null) return null;
            Started = duel;
            // (slice P1b: a battle's men stand in their kit)
            BodyRenderer.DressCrowd = duel.Battle;
            LiveWatch live = director.WatchLive(true, duel.Fight, duel.Seed);
            live.Game = true;
            live.PlayAs = playAs;
            Hacs.Viewer.Audio.HacsAudio.Attach(live.Viewer, () => live.Pad.Played ? live.Pad.Player : -1, duel.Seed);
            director.Hud.Game = true;
            director.Hud.Sides = new[] { duel.Red, duel.Blue };
            // (slice P1b: a battle's watch hands the sim the camera's view, as the page's does)
            if (duel.Battle) live.WatchView = director.WatchViewAt;
            Configure?.Invoke(live);
            director.Hud.MenuRequested = Menu;
            Debug.Log("[game] " + duel.Key + ", seed " + duel.Seed + ", " + (playAs < 0 ? "watched" : "playing the " + (playAs == 0 ? "red" : "blue") + " corner"));
            return live;
        }

        /// <summary>Back to the menu: the live watch is stopped (its sidecar closed and gone), then the menu scene is loaded.</summary>
        public static void Menu()
        {
            var director = Object.FindAnyObjectByType<ShowcaseDirector>();
            if (director != null && director.Live != null) director.Live.Stop();
            Started = null;
            SceneManager.LoadScene(LiveLaunch.MenuScene);
        }
    }
}
