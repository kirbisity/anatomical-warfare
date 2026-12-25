using Hacs.Menu;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hacs.Player
{
    /// <summary>
    /// The run's way through the live scene (lane B4c), following <see cref="GameSession.Current"/>: the menu begins a run (Loading) and loads the
    /// live scene, where this is made; it covers the screen with the loading card until the live watch draws the bout's first frame (Playing), and
    /// marks the mode's end when the banner is up and its last moment has played out (Ended). Back at the menu's scene the session is at the menu
    /// again, however it got there (the HUD's Menu, the end's own way back, <see cref="BackToMenu"/>). With
    /// <see cref="ReturnAfterEnd"/> set (the player's proof), the end goes back to the menu by itself after so many seconds; else the player chooses
    /// (the banner's buttons, the HUD's Menu). No scene is edited: the hook is on <see cref="SceneManager.sceneLoaded"/>.
    /// </summary>
    public sealed class LiveGameFlow : MonoBehaviour
    {
        /// <summary>Seconds after the end before the run goes back to the menu by itself (negative: never; the player's proof sets it).</summary>
        public static float ReturnAfterEnd = -1f;
        /// <summary>The flow of the run under way, null with none (the proof reads it).</summary>
        public static LiveGameFlow Running { get; private set; }

        private LiveWatch _watch;
        private float _endedAt = -1f;
        private GUIStyle _title, _line, _blurb;
        private Texture2D _shade;

        public LiveWatch Watch => _watch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            GameSession session = GameSession.Current;
            if (scene.name == LiveLaunch.MenuScene)
            {
                session.BackToMenu();
                return;
            }
            if (scene.name != LiveLaunch.LiveScene || session.Phase != GamePhase.Loading || Running != null) return;
            GameObject flow = new GameObject("Anatomical Warfare game flow");
            flow.AddComponent<LiveGameFlow>();
            flow.AddComponent<BattleHud>();
        }

        private void Awake()
        {
            Running = this;
            ClothSwitch.Read();
            KitsOf(GameSession.Current.Request);
        }

        /// <summary>Which fight this is, for the modelled armour kits some men wear in it only (KitWearers): the battle's or the menu duel's key, or a versus's cards.</summary>
        private static void KitsOf(GameRequest request)
        {
            if (request == null || request.Mode != GameModeKeys.Battle && request.Mode != GameModeKeys.Duel && request.Mode != GameModeKeys.Versus) { KitShelf.Fight(); return; }
            if (request.Mode != GameModeKeys.Versus) { KitShelf.Fight(request.Key); return; }
            bool Has(string json, string corner) => json != null && json.Contains("\"" + corner + "\":");
            KitShelf.Fight(null, request.Red.Count > 0 ? request.Red[0] : null, Has(request.KitsJson, "red"), request.Blue.Count > 0 ? request.Blue[0] : null, Has(request.KitsJson, "blue"));
        }

        private void OnDestroy()
        {
            if (Running == this) Running = null;
            if (_shade != null) Destroy(_shade);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveGameFlow.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            GameSession session = GameSession.Current;
            if (_watch == null) _watch = FindAnyObjectByType<LiveWatch>();
            if (_watch == null) return;
            if (_watch.Failure != null && session.Phase != GamePhase.Ended)
            {
                Debug.LogError("[game] the run failed: " + _watch.Failure.Split('\n')[0]);
                if (session.Phase == GamePhase.Loading) session.Loaded();
                session.End("failed: " + _watch.Failure.Split('\n')[0]);
                _endedAt = Time.realtimeSinceStartup;
                return;
            }
            switch (session.Phase)
            {
                case GamePhase.Loading:
                    if (_watch.Shown != null && _watch.Shown.Status != null)
                    {
                        session.Loaded();
                        Debug.Log("[game] " + session.Request?.Title + ": playing");
                    }
                    break;
                case GamePhase.Playing:
                    LiveBanner banner = _watch.Shown?.Banner;
                    // (a battle's banner has no text: main.js shows its summary instead; its verdict ends the run all the same)
                    if (Decided(banner) && !_watch.MomentPlaying)
                    {
                        string outcome = banner.battle ? BattleOutcome(banner, _watch.Shown?.Status) : banner.text;
                        session.End(outcome);
                        _endedAt = Time.realtimeSinceStartup;
                        Debug.Log("[game] " + session.Request?.Title + ": ended, " + outcome);
                    }
                    break;
                case GamePhase.Ended:
                    if (ReturnAfterEnd >= 0f && _endedAt >= 0f && Time.realtimeSinceStartup - _endedAt >= ReturnAfterEnd) BackToMenu();
                    break;
            }
        }

        /// <summary>The fight is decided: a duel's banner with its words, or a battle's (whose words are its summary's, so none on the banner).</summary>
        public static bool Decided(LiveBanner banner) => banner != null && (banner.battle || !string.IsNullOrEmpty(banner.text));

        /// <summary>A battle's verdict as the session keeps it: "red wins (collapsed)", or "draw (time)".</summary>
        private static string BattleOutcome(LiveBanner banner, LiveStatus status)
        {
            string how = status != null && !string.IsNullOrEmpty(status.How) ? " (" + status.How + ")" : "";
            return (string.IsNullOrEmpty(banner.winner) ? "draw" : banner.winner + " wins") + how;
        }

        /// <summary>The way back: the live watch stopped (its producer closed), then the menu's scene loaded (where the session is at the menu again).</summary>
        public void BackToMenu()
        {
            if (_watch != null) _watch.Stop();
            _endedAt = -1f;
            SceneManager.LoadScene(LiveLaunch.MenuScene);
        }

        /// <summary>
        /// Leaves this run for another at once (the tutorial's Next): the live watch stopped, the session back at the menu, and the new request begun by the menu's own
        /// path, which loads the live scene afresh. False where the request is refused.
        /// </summary>
        public bool Replace(GameRequest request)
        {
            if (_watch != null) _watch.Stop();
            _endedAt = -1f;
            GameSession.Current.BackToMenu();
            return Hacs.Menu.UI.MenuRouter.StartGame(request);
        }

        /// <summary>The language in force is Chinese: the menu's words where a menu opened, else the stored choice (as the HUD reads it).</summary>
        private static bool Chinese()
        {
            Strings words = LiveLaunch.Words;
            if (words != null) return words.Lang == Lang.Zh;
            return LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString()) == Lang.Zh;
        }

        /// <summary>The card's "Loading" in the language in force (ui strings `load.loading`); English where no menu handed its words over.</summary>
        private static string LoadingWord() => LiveLaunch.Words?.T("load.loading") ?? "Loading";

        private void OnGUI()
        {
            GameSession session = GameSession.Current;
            useGUILayout = false; // (every rect here is given: nothing for Unity to lay out, which it allocates for at every event)
            if (session.Phase != GamePhase.Loading) return;
            if (_shade == null)
            {
                _shade = new Texture2D(1, 1);
                _shade.SetPixel(0, 0, new Color(0.04f, 0.035f, 0.03f, 1f));
                _shade.Apply();
            }
            GUI.depth = -1000;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _shade);
            float scale = Mathf.Max(1f, Screen.height / 720f);
            _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(30 * scale), normal = { textColor = new Color(0.93f, 0.86f, 0.7f) } };
            _line ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(15 * scale), normal = { textColor = new Color(0.75f, 0.72f, 0.66f) } };
            // the battle's place and date over the title and its blurb under it (main.js levelLoadInfo: kicker, title, line)
            _blurb ??= new GUIStyle(_line) { wordWrap = true, alignment = TextAnchor.UpperCenter };
            // (Chinese words need a font that has them: the menus' Noto Sans SC, where the language in force is Chinese; the default skin's font has none)
            Font font = Chinese() ? Hacs.Menu.UI.CjkFonts.Imgui : null;
            // (a story's card in the menu title's serif, as the story is told in: StoryFonts)
            bool story = session.Request?.Mode == GameModeKeys.Story;
            _title.font = story ? Hacs.Menu.UI.StoryFonts.Serif(Chinese()) ?? font : font;
            _title.fontSize = Mathf.RoundToInt(30 * scale * (story ? Hacs.Menu.UI.StoryFonts.Larger(Chinese()) : 1f));
            _line.font = font;
            _blurb.font = font;
            GameRequest request = session.Request;
            float top = Screen.height * 0.36f;
            if (!string.IsNullOrEmpty(request?.Kicker)) GUI.Label(new Rect(0, top, Screen.width, 30 * scale), request.Kicker, _line);
            GUI.Label(new Rect(0, top + 30 * scale, Screen.width, 50 * scale), request?.Title ?? "", _title);
            float below = top + 84 * scale;
            if (!string.IsNullOrEmpty(request?.Line))
            {
                float width = Mathf.Min(Screen.width * 0.8f, 720f * scale);
                GUI.Label(new Rect((Screen.width - width) / 2f, below, width, 90 * scale), request.Line, _blurb);
                below += 96 * scale;
            }
            GUI.Label(new Rect(0, below, Screen.width, 30 * scale), LoadingWord() + new string('.', 1 + (int)(Time.realtimeSinceStartup * 2) % 3), _line);
        }
    }
}
