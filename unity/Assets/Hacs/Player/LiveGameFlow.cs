using System;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

using PadKey = Hacs.Menu.PadKey;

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
            _begun = Time.realtimeSinceStartup;
            Application.logMessageReceived += Logged;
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
            Application.logMessageReceived -= Logged;
            if (_shade != null) Destroy(_shade);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveGameFlow.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            GameSession session = GameSession.Current;
            if (_leaving) return;
            // (Esc and the pad's Menu are the battle screen's once a fight stands on it; before that, and when none ever will, they lead back to the menu)
            if ((BattleHud.Running == null || !BattleHud.Running.Standing) && LeaveAsked()) { Debug.Log("[game] left before the fight stood"); BackToMenu(); return; }
            if (_watch == null) _watch = FindAnyObjectByType<LiveWatch>();
            string wrong = _watch != null ? _watch.Failure : null;
            if (wrong == null && session.Phase == GamePhase.Loading) wrong = Stuck();
            if (wrong != null && PlayersRun.Now && session.Phase != GamePhase.Ended)
            {
                // (whatever failed: back to the menu with one plain line, the reason in the log)
                Debug.LogError("[game] the run failed: " + wrong);
                MenuRouter.Notice = (session.Request?.Title, _watch != null && _watch.Shown != null ? "fail.stopped" : "fail.start");
                BackToMenu();
                return;
            }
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

        private bool _leaving;
        private float _begun, _thrownAt = -1f;
        private string _thrown;

        /// <summary>Seconds a fight still loading is given after an error in the log, and seconds the live scene may stand without a watch, before the start counts as failed.</summary>
        public const float ThrownFor = 10f, NoWatchFor = 20f;

        // (what the scene's own making throws reaches no watch: the first such error while the fight loads is kept)
        private void Logged(string text, string trace, LogType type)
        {
            if (type != LogType.Exception || _thrown != null || GameSession.Current.Phase != GamePhase.Loading) return;
            _thrown = text;
            _thrownAt = Time.realtimeSinceStartup;
        }

        /// <summary>Why a fight that still loads will not come any more, or null while it may.</summary>
        private string Stuck()
        {
            float now = Time.realtimeSinceStartup;
            if (_thrown != null && now - _thrownAt > ThrownFor) return "still loading " + ThrownFor + " s after: " + _thrown;
            return _watch == null && now - _begun > NoWatchFor ? "the live scene has no watch" : null;
        }

        private static bool LeaveAsked()
        {
#if ENABLE_INPUT_SYSTEM
            if (!LiveKeyboard.Focused()) return false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
            PadDevice.Poll();
            return PadDevice.Present && PadDevice.Reader.Pressed(PadKey.Menu);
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
            _leaving = true;
            // (a watch that failed may fail again in stopping: the way back stays open all the same)
            try { if (_watch != null) _watch.Stop(); } catch (Exception e) { Debug.LogException(e); }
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

        private string LeaveWord() => _leaveWord ??= PadDevice.Using ? PadDevice.Say(HudWords.Of(Chinese() ? Lang.Zh : Lang.En, "load.leavePad"), Chinese() ? Lang.Zh : Lang.En) : HudWords.Of(Chinese() ? Lang.Zh : Lang.En, "load.leave");
        private string _leaveWord;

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
            _title.font = font;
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
            // (a long load says the way out)
            if (Time.realtimeSinceStartup - _begun > 15f) GUI.Label(new Rect(0, Screen.height - 60 * scale, Screen.width, 30 * scale), LeaveWord(), _line);
            GUI.Label(new Rect(0, below, Screen.width, 30 * scale), LoadingWord() + new string('.', 1 + (int)(Time.realtimeSinceStartup * 2) % 3), _line);
        }
    }
}
