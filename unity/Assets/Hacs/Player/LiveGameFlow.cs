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
        private LoadingCard _card;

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
            if (GameSession.Current.Phase == GamePhase.Loading) _card = new GameObject("Anatomical Warfare loading card").AddComponent<LoadingCard>();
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
            if (_card != null) Destroy(_card.gameObject);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveGameFlow.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            GameSession session = GameSession.Current;
            if (_leaving) return;
            // (the load as the player waits through it: how long the card stood and its longest single frame, for the log)
            // (by the clock, not Unity's own frame time, which is held under a most; the frame that draws the first picture is the load's too: the card goes after it)
            if (session.Phase == GamePhase.Loading || _loadOver)
            {
                float now = Time.realtimeSinceStartup;
                if (_loadFrames++ == 0) _loadBegan = now;
                else
                {
                    _loadLongest = Mathf.Max(_loadLongest, now - _loadAt);
                    if (now - _loadAt > 0.1f)
                    {
                        _loadLong++;
                        _loadWhere += (_loadWhere.Length > 0 ? "; " : "") + ((now - _loadAt) * 1000f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms at "
                            + (_loadAt - _loadBegan).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s (" + (_loadOver ? "drawn first" : _loadStage == 2 ? LoadSteps.LastPiece : "stage " + _loadStage) + ")";
                    }
                }
                _loadAt = now;
                _loadStage = StageNow();
                // (the first frames of a battle are drawn off the screen (WarmRender): the card is what is seen till then, and its end the load's)
                if (_loadOver && !Warming())
                {
                    _loadOver = false;
                    Debug.Log("[load] the card stood " + (now - _loadBegan).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s in " + _loadFrames + " frames, the longest "
                        + (_loadLongest * 1000f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms, " + _loadLong + " over 100 ms" + (_loadWhere.Length > 0 ? ": " + _loadWhere : ""));
                }
            }
            // (Esc and the pad's Menu are the battle screen's once a fight stands on it; before that, and when none ever will, they lead back to the menu)
            // (a story that plays has a screen of its own, and asks before it is left)
            // (the moment between two bouts is not one of them: "Fight again", and Esc a little early)
            bool stands = BattleHud.Running != null && BattleHud.Running.Standing;
            if (stands) _stood = Time.realtimeSinceStartup;
            // (as long as the loading card stands they do as it says, though the fight has begun beneath it and draws its first frames: nothing of it has been played)
            bool card = _card != null || session.Phase == GamePhase.Loading;
            if ((card || !stands && session.Request?.Mode != GameModeKeys.Story && Time.realtimeSinceStartup - _stood > 1.5f) && LeaveAsked(card)) { Debug.Log("[game] left before the fight stood"); BackToMenu(); return; }
            if (_watch == null) _watch = FindAnyObjectByType<LiveWatch>();
            string wrong = _watch != null ? _watch.Failure : null;
            if (_card != null)
            {
                if (session.Phase != GamePhase.Loading && !(_loadOver && Warming())) { Destroy(_card.gameObject); _card = null; }
                else _card.Stage(StageNow());
            }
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
                    if (_watch.Shown != null && _watch.Shown.Status != null && Time.realtimeSinceStartup >= HoldLoadingUntil)
                    {
                        session.Loaded();
                        _loadOver = true;
                        _loadedAt = Time.realtimeSinceStartup;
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

        /// <summary>A walk's: the loading card stays until then (Time.realtimeSinceStartup), to be looked at where the loading is quick.</summary>
        public static float HoldLoadingUntil;

        private bool _leaving;
        private int _loadFrames, _loadLong;
        private float _loadBegan, _loadLongest, _loadAt;
        private bool _loadOver;
        private float _loadedAt;
        private int _loadStage;
        private string _loadWhere = "";

        private bool Warming() => _watch != null && _watch.Viewer != null && _watch.Viewer.WarmingUp && Time.realtimeSinceStartup - _loadedAt < 5f;
        private float _stood, _still;
        private int _stage = -1;

        /// <summary>Seconds a load may stand at one stage without going on before it counts as failed. (What is thrown out of the loading itself is the watch's Failure at once; any other
        /// error is the log's alone.)</summary>
        public const float StillFor = 180f;
        private int _pieces;

        /// <summary>How far the loading is: 0 the scene, 1 the fight made, 2 its men dressed and its ground laid, 3 the first picture.</summary>
        private int StageNow() => _watch == null ? 0 : _watch.Putting ? 2 : _watch.Shown == null ? 1 : _watch.Shown.Status == null ? 2 : 3;

        /// <summary>Why a fight that still loads will not come any more, or null while it may.</summary>
        private string Stuck()
        {
            int stage = StageNow();
            // (the stepped load is one stage and may be a long one on a slow machine: each piece of it done is progress)
            if (stage != _stage || LoadSteps.Pieces != _pieces) { _stage = stage; _pieces = LoadSteps.Pieces; _still = 0; }
            // (one long frame is work, not standing still: it counts as a second at most)
            _still += Mathf.Min(1f, Time.unscaledDeltaTime);
            return _still > StillFor ? "no progress for " + StillFor + " s at stage " + stage + " of the loading" + (stage == 2 ? ", after its piece " + LoadSteps.Pieces : "") : null;
        }

        private static bool LeaveAsked(bool loading)
        {
#if ENABLE_INPUT_SYSTEM
            if (!LiveKeyboard.Focused()) return false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
            PadDevice.Poll();
            return PadDevice.Present && (PadDevice.Reader.Pressed(PadKey.Menu) || loading && PadDevice.Reader.Pressed(PadKey.B));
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
    }
}
