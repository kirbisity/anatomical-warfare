using System;
using System.Globalization;

using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Menu;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The live duel's HUD (slice LS4), in UI Toolkit with the page's look (index.html header.hud and banner, boxer.css; the design system's
    /// variables from Menu/UI/Theme.uss): each corner's card (his name, how he stands, health with the ghost of the harm still to come for the
    /// man played, stamina), the clock, the lock-on's name over the man it is on, the keys the page answers, the end's banner with Next bout, and the
    /// controls: ¼× 1× 4×, Pause, Restart (a new bout at the next seed), Watch / Play red / Play blue. Watching, only the mode strip shows (the
    /// viewer's own controls are up); playing, all of it, and the viewer's controls give way.
    /// </summary>
    public sealed class LiveHud : MonoBehaviour
    {
        public LiveWatch Watch;
        /// <summary>The live game (slice LS5), started from the menu: both cards and the clock show watching too, who plays is picked at the start (no Watch / Play strip), the banner's buttons are Again and Menu, and Menu is among the controls.</summary>
        public bool Game;
        /// <summary>Menu was pressed (the controls' button, or the banner's): the way back to the menu.</summary>
        public Action MenuRequested;
        /// <summary>The key legend is open (slice LS5): folded by default, the Keys button and F1 open it.</summary>
        public bool LegendOpen;
        /// <summary>The game's own battle screen is up (the player's BattleHud): the clock, the footer, the log, the banner and the played man's status are its, and this draws only the screen's effects, the marks over the men and the loading cover.</summary>
        public bool Quiet;
        /// <summary>Quiet, the corner cards too (their test read-outs stay with -hacsDev).</summary>
        public bool QuietCards = true;

        private void Hush()
        {
            if (!Quiet) return;
            Show(_keys, false); Show(_controls, false); Show(_cameraBar, false); Show(_log, false); Show(_conclude, false);
            Show(_banner, false); Show(_lock, false); Show(_pausedMark, false); Show(_status, false); Show(_clock, false);
            if (QuietCards) Show(_hud, false);
        }

        /// <summary>The HUD's tree (the tests press its buttons: hud-again, hud-menu, hud-keys).</summary>
        public VisualElement Root => _root;

        /// <summary>The roots of the HUDs drawn beside this one (the player's battle HUD): a click on one is that HUD's, no blow and no turn of the camera (ShowcaseDirector.OverUi).</summary>
        public static readonly System.Collections.Generic.HashSet<VisualElement> OtherRoots = new System.Collections.Generic.HashSet<VisualElement>();

        private UIDocument _doc;
        private VisualElement _root, _hud, _keys, _banner, _controls, _loading, _again, _bannerMenu;
        private readonly Card[] _cards = new Card[2];
        private Label _clock, _lock, _bannerText, _pausedMark;
        // the played man's status, low at the left (boxer.css .player-status: the corner cards give way to it, on a mouse as on a phone)
        private VisualElement _status, _statusHealthBar, _statusStamina, _statusAdrenaline, _statusNauseaBar, _statusNausea, _statusChillBar, _statusChill;
        private GradientFill _statusHealth;
        private Label _statusName, _statusTag;
        private Button _pause, _keysButton, _menuButton, _setupButton;
        private VisualElement[] _modeStrip;
        private readonly Button[] _speeds = new Button[3], _modes = new Button[3];
        private static readonly float[] SpeedValues = { 0.25f, 1f, 4f };
        private string _keysFor;
        // (hud-rest) the camera bar, the fight log, Conclude, Retry and the language switch of the web's HUD
        /// <summary>The camera's hold (0 the shots' own, 1 free, 2 following a man) and the man followed: the director's (ShowcaseDirector wires them).</summary>
        public Func<int> CameraMode, CameraFollowed;
        /// <summary>Frame all was pressed: the camera goes back to the shots.</summary>
        public Action FrameAll;
        /// <summary>The language was switched here: whoever else draws words (the touch controls) draws them again.</summary>
        public Action LanguageChanged;
        private VisualElement _cameraBar, _log;
        private Label _cameraNote;
        private Button _frameAll, _conclude, _retry, _langSwitch;
        private bool _rebuild;
        private LiveJsFrames _logBout;
        private int _logSeen;
        private readonly System.Collections.Generic.List<(Label Line, float At)> _logLines = new System.Collections.Generic.List<(Label, float)>();
        /// <summary>Lines the log holds at once, and how long one stays (s): the web's log is a short ticker.</summary>
        public const int LogLines = 6;
        public const float LogSeconds = 9f;
        private static string W(string key) => HudWords.Of(LiveTouch.Language(), key);

        private sealed class Card
        {
            public VisualElement Root;
            public Label Name, Kd, You, Meta, General;
            public GradientFill Health;
            public VisualElement Due, Stamina, HealthBar, StaminaBar, Debt, Brain, BloodBar, Blood, NauseaBar, Nausea, ChillBar, Chill;
            // (what its words were last made of: made again only when that changes. A change of language makes the cards anew.)
            public string NameOf, NameSaid, MetaSaid;
            public float NameRating;
            public bool NameRated, MetaSandbox;
            public int MetaSpeed = int.MinValue, MetaFear, MetaAdrenaline;
            public readonly KdSaid Kd1 = new KdSaid();
        }

        /// <summary>"2 knockdowns", kept until the count or the language changes.</summary>
        private sealed class KdSaid { public int Count = -1; public string Of, Text; }
        private readonly KdSaid _statusKd = new KdSaid();

        /// <summary>The page's screen effects (slice V1): the flash, the icons, the dark edges, the art's glare and name.</summary>
        public LiveScreenFx Fx => _fx;
        private LiveScreenFx _fx;

        private void OnEnable()
        {
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            // (a copy: the clip points it at a texture, and the asset is not to be changed by Play)
            _doc.panelSettings = HudPanelScale.Load(gameObject);   // (round 31: its scale kept by HudPanelScale, not asked of the screen every frame)
            _doc.panelSettings.sortingOrder = 10;   // (under the touch controls' panel, 11, and the battle screen's, 12)
            Build();
        }

        private void OnDisable()
        {
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); }
            HudKeepOut.Clear(this);
            _fx?.Destroy(); _fx = null;
            _doc = null;
        }

        /// <summary>Draw the HUD into <paramref name="target"/> (cleared to nothing each frame) instead of over the screen: the clip lays it over its frames.</summary>
        public void RenderInto(RenderTexture target)
        {
            if (_doc == null) return;
            PanelSettings settings = _doc.panelSettings;
            settings.targetTexture = target;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0, 0, 0, 0);
        }

        private void Build()
        {
            VisualElement top = _doc.rootVisualElement;
            top.Clear();
            var sheet = Resources.Load<StyleSheet>("LiveHud/LiveHud");
            if (sheet != null) top.styleSheets.Add(sheet);
            top.pickingMode = PickingMode.Ignore;
            _root = Add(top, "hud-root");
            _root.pickingMode = PickingMode.Ignore;
            // (slice V1: the page's screen effects, under the cards)
            _fx?.Destroy();
            _fx = new LiveScreenFx(_root);

            _hud = Add(_root, "hud");
            _cards[0] = MakeCard(_hud, "red");
            _clock = new Label("0:00");
            _clock.AddToClassList("clock");
            _hud.Add(_clock);
            _cards[1] = MakeCard(_hud, "blue");

            _lock = new Label();
            _lock.AddToClassList("lock");
            _lock.pickingMode = PickingMode.Ignore;
            _root.Add(_lock);

            _status = Add(_root, "status");
            _status.pickingMode = PickingMode.Ignore;
            VisualElement statusTop = Add(_status, "status-top");
            _statusName = new Label(); _statusName.AddToClassList("status-name"); statusTop.Add(_statusName);
            _statusTag = new Label(); _statusTag.AddToClassList("status-tag"); statusTop.Add(_statusTag);
            _statusHealthBar = Add(_status, "bar");
            _statusHealthBar.AddToClassList("health");
            _statusHealth = new GradientFill();
            _statusHealth.AddToClassList("bar-fill");
            _statusHealthBar.Add(_statusHealth);
            VisualElement sStamina = Add(_status, "bar");
            sStamina.AddToClassList("stamina");
            sStamina.AddToClassList("slim");
            _statusStamina = Add(sStamina, "bar-fill");
            VisualElement sAdrenaline = Add(_status, "bar");
            sAdrenaline.AddToClassList("adrenaline");
            _statusAdrenaline = Add(sAdrenaline, "bar-fill");
            _statusNauseaBar = Add(_status, "bar"); _statusNauseaBar.AddToClassList("nausea"); _statusNauseaBar.style.display = DisplayStyle.None;
            _statusNausea = Add(_statusNauseaBar, "bar-fill");
            _statusChillBar = Add(_status, "bar"); _statusChillBar.AddToClassList("chill"); _statusChillBar.style.display = DisplayStyle.None;
            _statusChill = Add(_statusChillBar, "bar-fill");
            _status.style.display = DisplayStyle.None;

            _keys = Add(_root, "keys");

            // (index.html #camera-bar: what the camera is doing, and Frame all once it is not the shots'; watching only)
            _cameraBar = Add(_root, "camera-bar");
            _cameraNote = new Label(W("camera.auto")); _cameraNote.AddToClassList("camera-note");
            _cameraBar.Add(_cameraNote);
            _frameAll = MakeButton(W("camera.frameAll"), () => FrameAll?.Invoke());
            _frameAll.name = "hud-frame-all";
            _cameraBar.Add(_frameAll);
            _cameraBar.style.display = DisplayStyle.None;

            // (index.html #log: the fight's lines, low at the left, watching only)
            _log = Add(_root, "log");
            _log.pickingMode = PickingMode.Ignore;
            _logLines.Clear(); _logBout = null; _logSeen = 0;

            _pausedMark = new Label(W("paused"));
            _pausedMark.AddToClassList("paused-mark");
            _root.Add(_pausedMark);

            _banner = Add(_root, "banner");
            _bannerText = new Label();
            _bannerText.AddToClassList("banner-text");
            _banner.Add(_bannerText);
            VisualElement actions = Add(_banner, "banner-actions");
            // (main.js #banner-again: the same men, the next seed; #banner-menu: home)
            // (index.html .banner-actions: Menu, then the primary button at the right)
            Button bannerMenu = MakeButton(W("menu"), RequestMenu);
            bannerMenu.name = "hud-banner-menu";
            actions.Add(bannerMenu);
            // (index.html #banner-retry: the same bout again, beside Next bout)
            Button retry = MakeButton(W("retry"), Retry);
            retry.name = "hud-retry";
            actions.Add(retry);
            _retry = retry;
            Button again = MakeButton(W("rematch"), Again, "primary");
            again.name = "hud-again";
            actions.Add(again);
            _bannerMenu = bannerMenu;
            _again = again;

            _loading = Add(_root, "loading");
            // (only a dark ground till the first picture stands: what is loading, the player's own card says, Player/LoadingCard.cs)
            Show(_loading, false);

            _controls = Add(_root, "controls");
            // (index.html footer.controls: Menu, Pause, Restart; the speeds and the Watch / Play strip are the sandbox's, kept for the showcase)
            VisualElement go = Add(_controls, "seg");
            go.Add(_menuButton = MakeButton(W("menu"), RequestMenu));
            _menuButton.name = "hud-menu";
            // (the web's sandbox panel stays up while it runs: Setup is the way back to it, in a sandbox run only)
            go.Add(_setupButton = MakeButton(W("sandboxSetup"), RequestSetup));
            _setupButton.name = "hud-setup";
            go.Add(_keysButton = MakeButton(W("keys"), () => LegendOpen = !LegendOpen));
            _keysButton.name = "hud-keys";
            VisualElement transport = Add(_controls, "seg");
            transport.Add(_pause = MakeButton(W("pause"), TogglePause));
            transport.Add(MakeButton(W("restart"), Again));
            VisualElement speeds = Add(_controls, "seg");
            string[] speedLabels = { "\u00BC\u00D7", "1\u00D7", "4\u00D7" };
            for (int i = 0; i < 3; i++)
            {
                float speed = SpeedValues[i];
                speeds.Add(_speeds[i] = MakeButton(speedLabels[i], () => Watch?.Viewer?.Playback.SetSpeed(speed)));
            }
            VisualElement modes = Add(_controls, "seg");
            _modeStrip = new[] { modes, go };
            string[] modeLabels = { W("watch"), W("playRed"), W("playBlue") };
            for (int i = 0; i < 3; i++)
            {
                int player = i - 1;
                modes.Add(_modes[i] = MakeButton(modeLabels[i], () => Watch?.Play(player)));
            }
            // (index.html #conclude: while a defeat stands called but not yet the verdict; #lang-switch: the other language's name)
            VisualElement extra = Add(_controls, "seg");
            _conclude = MakeButton(W("conclude"), () => Watch?.Pad.Keys.Conclude(), "primary");
            _conclude.name = "hud-conclude"; _conclude.tooltip = W("concludeTitle");
            _conclude.style.display = DisplayStyle.None;
            extra.Add(_conclude);
            _langSwitch = MakeButton(LiveTouch.Language() == Lang.Zh ? "EN" : "\u4E2D\u6587", SwitchLanguage);
            _langSwitch.name = "hud-lang";
            extra.Add(_langSwitch);
            // (mac/hud-legible: the hit badges are kept off the cards, the clock, the controls' strip and the key legend)
            HudKeepOut.Set(this, new HudKeepOut.Zone(_cards[0].Root), new HudKeepOut.Zone(_cards[1].Root), new HudKeepOut.Zone(_clock),
                new HudKeepOut.Zone(_controls, true), new HudKeepOut.Zone(_keys));
        }

        private static VisualElement Add(VisualElement parent, string cls)
        {
            var e = new VisualElement();
            e.AddToClassList(cls);
            parent.Add(e);
            return e;
        }

        private static Button MakeButton(string text, Action click, string extra = null)
        {
            var b = new Button(click) { text = text, focusable = false };
            b.AddToClassList("hud-button");
            if (extra != null) b.AddToClassList(extra);
            return b;
        }

        private static Card MakeCard(VisualElement parent, string corner)
        {
            var c = new Card { Root = Add(parent, "card") };
            c.Root.AddToClassList(corner);
            c.Root.pickingMode = PickingMode.Ignore;
            VisualElement top = Add(c.Root, "card-top");
            c.Name = new Label(); c.Name.AddToClassList("card-name"); top.Add(c.Name);
            // (index.html .gen: the General badge by his name, shown on the man who commands his side in a Battle Mode fight)
            c.General = new Label(W("general").ToUpperInvariant()); c.General.AddToClassList("card-general"); c.General.style.display = DisplayStyle.None; top.Add(c.General);
            c.Kd = new Label(); c.Kd.AddToClassList("card-kd"); top.Add(c.Kd);
            VisualElement health = Add(c.Root, "bar");
            health.AddToClassList("health");
            c.Health = new GradientFill();
            c.Health.AddToClassList("bar-fill");
            health.Add(c.Health);
            c.Due = Add(health, "bar-due");
            c.HealthBar = health;
            VisualElement stamina = Add(c.Root, "bar");
            stamina.AddToClassList("stamina");
            c.Stamina = Add(stamina, "bar-fill");
            c.StaminaBar = stamina;
            c.Debt = Add(stamina, "bar-debt");
            c.Debt.style.display = DisplayStyle.None;
            // (index.html: nausea then chill between the stamina and the brain strain, each hidden until it shows, 4 px high: boxer.css .card .bar.nausea)
            c.NauseaBar = Add(c.Root, "bar");
            c.NauseaBar.AddToClassList("nausea"); c.NauseaBar.style.display = DisplayStyle.None; c.NauseaBar.tooltip = W("nausea");
            c.Nausea = Add(c.NauseaBar, "bar-fill");
            c.ChillBar = Add(c.Root, "bar");
            c.ChillBar.AddToClassList("chill"); c.ChillBar.style.display = DisplayStyle.None; c.ChillBar.tooltip = W("chill");
            c.Chill = Add(c.ChillBar, "bar-fill");
            VisualElement brain = Add(c.Root, "bar");
            brain.AddToClassList("brain");
            c.Brain = Add(brain, "bar-fill");
            VisualElement blood = Add(c.Root, "bar");
            blood.AddToClassList("blood");
            blood.style.display = DisplayStyle.None;
            c.BloodBar = blood;
            c.Blood = Add(blood, "bar-fill");
            c.Meta = new Label(); c.Meta.AddToClassList("card-meta"); c.Root.Add(c.Meta);
            c.You = new Label(W("you").ToUpperInvariant()); c.You.AddToClassList("card-you"); c.Root.Add(c.You);
            return c;
        }

        /// <summary>The same bout again, at the same seed (the web's banner Retry).</summary>
        public void Retry() => Watch?.NewBout(Watch.Seed);

        /// <summary>The language flips between English and Chinese, kept (LangChoice) and drawn again from the next frame (the web's #lang-switch).</summary>
        public void SwitchLanguage()
        {
            Lang other = LiveTouch.Language() == Lang.Zh ? Lang.En : Lang.Zh;
            PlayerPrefs.SetString(LangChoice.StorageKey, LangChoice.ToStored(other));
            _rebuild = true;
        }

        /// <summary>Another bout of the same men at the next seed (main.js newBoutSteps; the man played stays).</summary>
        public void Again() => Watch?.NewBout(Watch.Seed + 1);

        /// <summary>Back to the menu: the sidecar is closed, then the menu scene is loaded.</summary>
        public void RequestMenu()
        {
            if (MenuRequested != null) MenuRequested();
            else Watch?.Stop();
        }

        /// <summary>Whether the run under way is the sandbox's (Setup is then among the controls).</summary>
        public static bool InSandbox => GameSession.Current.Request != null && GameSession.Current.Request.Mode == GameModeKeys.Sandbox;

        /// <summary>Back to the sandbox's setup (the sandbox's HUD Setup button): the same way back as Menu, and the menu opens on the sandbox screen with its choices kept.</summary>
        public void RequestSetup()
        {
            GameSession.SandboxSetupPending = true;
            RequestMenu();
        }

        private void TogglePause()
        {
            if (Watch?.Viewer == null) return;
            Watch.Viewer.Playback.Playing = !Watch.Viewer.Playback.Playing;
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveHud.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_root == null || Watch == null) return;
            if (_rebuild) { _rebuild = false; _keysFor = null; Build(); LanguageChanged?.Invoke(); }
            FrameCost.Skip();
            LiveJsFrames bout = Watch.Shown;
            bool played = Watch.Played;
            bool open = bout != null && bout.Status != null;
            // (slice LS5: in the game the cards, the speeds and Pause show watching too)
            bool full = played || Game;
            _fx?.Update(Watch, open, _root.layout);
#if ENABLE_INPUT_SYSTEM
            if (played && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame) LegendOpen = !LegendOpen;
#endif
            Show(_hud, open && full);
            // (mac/phone-controls: on a touch screen the web's phone HUD: no key legend, no Keys (F1), no speeds; while a man is played his status is
            // low at the left (LiveTouch) and the corner cards give way (boxer.css body.playing .hud .card); the footer of Menu, Pause and Restart and the
            // clock kept clear of the safe area)
            bool touch = Touch;
            TouchFit(touch);
            // (boxer.css body.playing .hud .card { visibility: hidden }: the cards give way to the status low at the left, on a mouse as on a phone;
            // on a touch screen LiveTouch draws that status)
            for (int i = 0; i < 2; i++) _cards[i].Root.style.visibility = played ? Visibility.Hidden : Visibility.Visible;
            Show(_keys, open && played && LegendOpen && !touch);
            Show(_controls, open);
            Show(_loading, Game && !open);
            _controls.EnableInClassList("watching", !full);
            for (int i = 0; i < 3; i++) _speeds[i].parent.style.display = full && !touch && !Game ? DisplayStyle.Flex : DisplayStyle.None;
            _pause.parent.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            _modeStrip[0].style.display = Game ? DisplayStyle.None : DisplayStyle.Flex;
            _modeStrip[1].style.display = Game ? DisplayStyle.Flex : DisplayStyle.None;
            _keysButton.style.display = played && !touch ? DisplayStyle.Flex : DisplayStyle.None;
            _keysButton.EnableInClassList("on", LegendOpen);
            _bannerMenu.style.display = Game ? DisplayStyle.Flex : DisplayStyle.None;
            _setupButton.style.display = Game && InSandbox ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < 3; i++) _modes[i].EnableInClassList("on", Watch.Pad.Player == i - 1);
            Show(_cameraBar, open && !played && !Touch);
            Show(_log, open && !played);
            if (!open) { Show(_cameraBar, false); Show(_log, false); Show(_conclude, false); Show(_banner, false); Show(_lock, false); Show(_pausedMark, false); Show(_status, false); Hush(); return; }
            Playback playback = Watch.Viewer.Playback;
            for (int i = 0; i < 3; i++) _speeds[i].EnableInClassList("on", Mathf.Abs(playback.Speed - SpeedValues[i]) < 1e-4f);
            _pause.text = W(playback.Playing ? "pause" : "resume");
            Show(_pausedMark, full && !playback.Playing);

            LiveStatus status = bout.Status;
            int second = Math.Max(0, (int)Math.Floor(status.Time));
            if (second != _clockSecond) { _clockSecond = second; _clock.text = Clock(status.Time); }
            for (int i = 0; i < 2 && i < status.Men.Length && i < bout.FighterCount; i++) Paint(_cards[i], bout, status, i);
            if (played && _keysFor != Watch.Sim?.KeyMapJson) FillKeys(Watch.Sim?.KeyMapJson);

            // the lock-on's name over the man it is on
            LivePlayer me = bout.Player;
            bool locked = played && me != null && me.HasFoe && status.Lock >= 0 && status.Lock < bout.FighterCount && Watch.Viewer.ViewCamera != null;
            if (locked)
            {
                Camera cam = Watch.Viewer.ViewCamera;
                var head = new Vector3((float)me.FoeX, (float)me.FoeY + 1.05f, (float)SimDrawn.Z(me.FoeZ));
                Vector3 screen = cam.WorldToScreenPoint(head);
                Rect panel = _root.layout;
                locked = screen.z > 0 && panel.width > 0 && cam.pixelWidth > 0;
                if (locked)
                {
                    // (the camera's pixels to the panel's units: the screen's, or the clip's texture's)
                    _lock.style.left = screen.x / cam.pixelWidth * panel.width;
                    _lock.style.top = (cam.pixelHeight - screen.y) / cam.pixelHeight * panel.height;
                    _lock.text = HudCase.Upper(bout.Fighter(status.Lock).Name);
                }
            }
            Show(_lock, locked);

            LiveBanner banner = bout.Banner;
            bool ended = banner != null && !string.IsNullOrEmpty(banner.text) && !Watch.MomentPlaying;   // (main.js: the result waits for the moment playing out)
            if (ended) _bannerText.text = HudWords.Wins(LiveTouch.Language(), banner.kind, banner.name).ToUpperInvariant();
            Show(_banner, ended);
            PaintStatus(bout, status, played && !touch);
            PaintCamera(bout);
            PaintLog(bout);
            // (main.js keepConclude: a defeat called, not yet the verdict, and the fight not over; a man played or watched alike)
            Show(_conclude, bout.Hud.VerdictPending && status.Winner == 0 && !ended);
            Hush();
            FrameBytes.Mark("live hud");
        }

        private string _followingOf, _followingName, _followingSaid;

        private string Following(string words, string name)
        {
            if (_followingOf == words && _followingName == name) return _followingSaid;
            _followingOf = words;
            _followingName = name;
            return _followingSaid = words.Replace("{name}", name);
        }

        /// <summary>The camera bar's note (main.js showCameraBar: fight.autoCamera, fight.zoomed, fight.following) and Frame all while the camera is not the shots'.</summary>
        private void PaintCamera(LiveJsFrames bout)
        {
            int mode = CameraMode != null ? CameraMode() : 0;
            int man = CameraFollowed != null ? CameraFollowed() : -1;
            string note = mode == 2 && man >= 0 && man < bout.FighterCount
                ? Following(W("camera.following"), LiveTouch.FirstName(bout.Fighter(man).Name))
                : mode != 0 ? W("camera.zoomed") : W("camera.auto");
            if (_cameraNote.text != note) _cameraNote.text = note;
            Show(_frameAll, mode != 0);
        }

        /// <summary>The fight log (main.js logEvent): the events the viewer has shown, as short lines that fade after <see cref="LogSeconds"/>.</summary>
        private void PaintLog(LiveJsFrames bout)
        {
            if (!ReferenceEquals(bout, _logBout)) { _logBout = bout; _logSeen = 0; _log.Clear(); _logLines.Clear(); }
            float now = Time.unscaledTime;
            int shown = Watch.Viewer?.Drawn != null ? Watch.Viewer.Drawn.Frame : int.MaxValue;
            var events = bout.Events;
            Lang lang = LiveTouch.Language();
            while (_logSeen < events.Count && events[_logSeen].Frame <= shown)
            {
                FightEvent e = events[_logSeen++];
                string line = HudLog.Line(lang, e.Kind, NameOf(bout, e.A), NameOf(bout, e.B), e.Text);
                if (line == null) continue;
                // the same line again right after it folds into one with a count ("... blocked x5"), and its fade starts afresh
                if (_logLines.Count > 0 && _logLines[_logLines.Count - 1].Line.userData is LogRun last && last.Text == line)
                {
                    last.Count++;
                    Label prior = _logLines[_logLines.Count - 1].Line;
                    prior.text = line + " \u00d7" + last.Count;
                    _logLines[_logLines.Count - 1] = (prior, now);
                    continue;
                }
                var label = new Label(line);
                label.userData = new LogRun { Text = line, Count = 1 };
                label.AddToClassList("log-line");
                label.pickingMode = PickingMode.Ignore;
                _log.Add(label);
                _logLines.Add((label, now));
                if (_logLines.Count > LogLines) { _logLines[0].Line.RemoveFromHierarchy(); _logLines.RemoveAt(0); }
            }
            while (_logLines.Count > 0 && now - _logLines[0].At > LogSeconds) { _logLines[0].Line.RemoveFromHierarchy(); _logLines.RemoveAt(0); }
        }

        private sealed class LogRun { public string Text; public int Count; }

        private static string NameOf(LiveJsFrames bout, int id) => id >= 0 && id < bout.FighterCount ? LiveTouch.FirstName(bout.Fighter(id).Name) : null;

        /// <summary>The played man's status on a mouse screen (boxer.css .player-status: his name, how he stands, health, stamina and adrenaline, low at the left over the footer).</summary>
        private void PaintStatus(LiveJsFrames bout, LiveStatus status, bool on)
        {
            int mine = Watch.Pad.Player;
            on = on && status != null && mine >= 0 && mine < status.Men.Length && mine < bout.FighterCount;
            Show(_status, on);
            if (!on) return;
            LiveMan man = status.Men[mine];
            _statusName.text = HudCase.Upper(bout.Fighter(mine).Name);
            _statusTag.text = KdWord(man, bout.FighterCount > 2, _statusKd);
            float now = Mathf.Clamp01(man.Health);
            _statusHealth.style.width = Length.Percent(Mathf.Round(now * 100));
            _statusHealth.Share = now;
            _statusStamina.style.width = Length.Percent(Mathf.Clamp01(man.Stamina) * 100);
            _statusAdrenaline.style.width = Length.Percent(Mathf.Clamp01(man.Adrenaline) * 100);
            bout.Hud.Afflictions(mine, out float sick, out float chill);
            Afflict(_statusNauseaBar, _statusNausea, sick);
            Afflict(_statusChillBar, _statusChill, chill);
        }

        /// <summary>afflictview.js paintAfflictions' bar: shown from 0.01, at its share.</summary>
        private static void Afflict(VisualElement bar, VisualElement fill, float value)
        {
            bool on = value >= 0.01f;
            bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) fill.style.width = Length.Percent(Mathf.Round(Mathf.Clamp01(value) * 100));
        }

        /// <summary>A card's corner word (main.js updateHud, fight.kd.*): how the man stands, or his knockdowns.</summary>
        private static string KdWord(LiveMan man, bool crowd, KdSaid kept)
        {
            if (man.State == 2) return W(crowd ? "kd.killed" : "kd.out");
            if (man.State == 1) return W("kd.down");
            if ((man.Flags & LiveMan.Panicked) != 0) return W("kd.panic");
            if ((man.Flags & LiveMan.Dazed) != 0) return W("kd.dazed");
            if ((man.Flags & LiveMan.Reeling) != 0) return W("kd.reeling");
            string of = W("kd.count");
            if (kept.Count != man.Knockdowns || kept.Of != of)
            {
                kept.Count = man.Knockdowns;
                kept.Of = of;
                kept.Text = of.Replace("{n}", man.Knockdowns.ToString(CultureInfo.InvariantCulture));
            }
            return kept.Text;
        }

        /// <summary>(mac/phone-controls) The HUD is the touch screen's: LiveTouch's controls are drawn (a phone, -hacsTouch); a test may set it.</summary>
        public bool Touch { get => _touchSet ?? LiveTouch.Wanted; set => _touchSet = value; }
        private bool? _touchSet;
        private bool _touchFitted;

        /// <summary>On a touch screen: the clock under the safe area's top, the footer over its bottom, its buttons a finger tall (44 pt).</summary>
        private void TouchFit(bool touch)
        {
            if (!touch) { if (_touchFitted) { _hud.style.top = StyleKeyword.Null; _controls.style.bottom = StyleKeyword.Null; _touchFitted = false; } return; }
            Rect panel = _root.layout;
            if (!(panel.width > 0) || !(panel.height > 0)) return;
            TouchLayout.Insets safe = LiveTouch.SafeOverride ?? TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), new Vector2(panel.width, panel.height));
            _hud.style.top = 10f + safe.Top;
            _controls.style.bottom = 6f + safe.Bottom;
            if (_touchFitted) return;
            _touchFitted = true;
            foreach (Button b in _controls.Query<Button>().ToList()) { b.style.minHeight = TouchLayout.Least; b.style.minWidth = TouchLayout.Least; }
        }

        /// <summary>Slice V2: whose health bar bleeds now, and the pulse of its edge (0..1): the tests and the proof read them.</summary>
        public readonly bool[] Bleeding = new bool[2];
        public float BleedPulse;

        private void Paint(Card card, LiveJsFrames bout, LiveStatus status, int i)
        {
            LiveMan man = status.Men[i];
            // (the sandbox only: the lead's fighting rating after his name, main.js renderHud)
            bool sandbox = bout.Hud.Sandbox;
            float rating = 0f;
            bool hasRating = sandbox && bout.Hud.Rating(i, out rating);
            string name = bout.Fighter(i).Name;
            if (card.NameSaid == null || card.NameOf != name || card.NameRated != hasRating || card.NameRating != rating)
            {
                card.NameOf = name;
                card.NameRated = hasRating;
                card.NameRating = rating;
                card.NameSaid = name.ToUpperInvariant() + (hasRating ? " · " + rating.ToString("0.#", CultureInfo.InvariantCulture) : "");
            }
            card.Name.text = card.NameSaid;
            // (main.js updateHud: the card's corner words, healthbar.js the bars)
            card.Kd.text = KdWord(man, bout.FighterCount > 2, card.Kd1);
            // (the web's brain-strain bar, the blood-lost bar once he bleeds, and the hand's speed: boxer.css .bar.brain, .bar.blood, .meta)
            card.Brain.style.width = Length.Percent(Mathf.Clamp01(man.Brain) * 100);
            card.BloodBar.style.display = man.Blood > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            card.Blood.style.width = Length.Percent(Mathf.Clamp01(man.Blood) * 100);
            bout.Hud.Afflictions(i, out float sick, out float chill);
            Afflict(card.NauseaBar, card.Nausea, sick);
            Afflict(card.ChillBar, card.Chill, chill);
            card.General.style.display = bout.Hud.IsGeneral(i) ? DisplayStyle.Flex : DisplayStyle.None;
            // (made again when a figure it shows changes: the speed to a tenth, the two shares to a hundredth)
            int speed = Mathf.RoundToInt(man.HandSpeed * 10f), fear = sandbox ? Mathf.RoundToInt(man.Fear * 100) : 0, adrenaline = sandbox ? Mathf.RoundToInt(man.Adrenaline * 100) : 0;
            if (card.MetaSaid == null || card.MetaSpeed != speed || card.MetaFear != fear || card.MetaAdrenaline != adrenaline || card.MetaSandbox != sandbox)
            {
                card.MetaSpeed = speed;
                card.MetaFear = fear;
                card.MetaAdrenaline = adrenaline;
                card.MetaSandbox = sandbox;
                card.MetaSaid = W("hand") + " " + man.HandSpeed.ToString("0.0", CultureInfo.InvariantCulture) + " m/s"
                    // (the sandbox reads out fear and adrenaline; everywhere else one health bar says enough: main.js renderHud)
                    + (sandbox ? " · " + W("fear") + " " + fear + "% · " + W("adrenaline") + " " + adrenaline + "%" : "");
            }
            card.Meta.text = card.MetaSaid;
            float now = Mathf.Clamp01(man.Health);
            card.Health.style.width = Length.Percent(Mathf.Round(now * 100));
            card.Health.Share = now;
            bool own = Watch.Pad.Player == i;
            float to = own ? Mathf.Clamp01(man.HealthDue) : now;
            bool ghost = now - to >= 0.005f;
            card.Due.style.display = ghost ? DisplayStyle.Flex : DisplayStyle.None;
            card.Due.style.left = Length.Percent(to * 100);
            card.Due.style.width = Length.Percent(Mathf.Max(0, now - to) * 100);
            card.Stamina.style.width = Length.Percent(Mathf.Clamp01(man.Stamina) * 100);
            // (slice V2, overdraftview.js paintStamina: in the overdraft the bar goes dark red, a red segment growing from the left for how deep the man played is)
            LookMe me = own ? bout.Me : null;
            float debt = me != null ? Mathf.Clamp01((float)me.debt) : 0f;
            card.StaminaBar.EnableInClassList("overdrawn", debt > 0f);
            card.Debt.style.display = debt > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            if (debt > 0f) card.Debt.style.width = Length.Percent(Mathf.Round(debt * 100));
            // (slice V2, main.js 2537 and boxer.css 422-425: bleeding fast, the bar's blood runs out of it: red streaks draining left 40 px in 0.6 s, the bar's edge pulsing over 0.9 s)
            bool bleeding = (man.Flags & LiveMan.BleedingFast) != 0;
            if (bleeding != card.Health.Bleeding) { card.Health.Bleeding = bleeding; card.Health.MarkDirtyRepaint(); if (!bleeding) card.HealthBar.style.borderTopColor = card.HealthBar.style.borderBottomColor = card.HealthBar.style.borderLeftColor = card.HealthBar.style.borderRightColor = StyleKeyword.Null; }
            if (bleeding)
            {
                double t = Time.unscaledTimeAsDouble;
                card.Health.Drain = (float)(t / 0.6 % 1.0);
                card.Health.MarkDirtyRepaint();
                // (ease-in-out between the two keyframes: a 1 px edge of rgba(255, 40, 60, 0.4) to 0.95; the 9 px glow of the peak is not drawn: UI Toolkit has no box shadow)
                float pulse = 0.5f - 0.5f * Mathf.Cos((float)(t / 0.9 * 2 * Math.PI));
                var edge = new Color(1f, 40 / 255f, 60 / 255f, Mathf.Lerp(0.4f, 0.95f, pulse));
                card.HealthBar.style.borderTopColor = card.HealthBar.style.borderBottomColor = card.HealthBar.style.borderLeftColor = card.HealthBar.style.borderRightColor = edge;
                BleedPulse = pulse;
            }
            Bleeding[i] = bleeding;
            card.You.style.display = own ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private int _clockSecond = -1;

        private static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)Math.Floor(seconds));
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        [Serializable] private class KeyMap { public KeyMapAttack[] attacks; public KeyMapOther[] others; public double guardTap; }
        [Serializable] private class KeyMapAttack { public string key, move, label, kind; }
        [Serializable] private class KeyMapOther { public string key, label, what; }

        // (the keys the page answers: pad.mjs keyMap, sent at the end of the sidecar's hello)
        private void FillKeys(string json)
        {
            _keysFor = json;
            _keys.Clear();
            if (string.IsNullOrEmpty(json)) return;
            KeyMap map;
            try { map = JsonUtility.FromJson<KeyMap>(json); } catch (Exception) { return; }
            if (map.others != null) foreach (KeyMapOther o in map.others) AddKey(Cap(o.key), o.label);
            if (map.attacks != null) foreach (KeyMapAttack a in map.attacks) AddKey(Cap(a.key), a.label);
            // (slice P-INPUT: a man holding a weapon strikes with it on these hand keys, as a tap on him does (HostPad.ArmedKey); the click is the page's tap)
            // (round 21: the two rows in the game's language, as the HUD's other words: HudWords)
            Lang lang = LiveTouch.Language();
            AddKey("J K U Y", HudWords.Of(lang, "keys.armed"));
            AddKey(HudWords.Of(lang, "keys.clickCap"), HudWords.Of(lang, "keys.click"));
        }

        private void AddKey(string cap, string label)
        {
            VisualElement row = Add(_keys, "keys-row");
            var k = new Label(cap); k.AddToClassList("key-cap"); row.Add(k);
            var l = new Label(label); l.AddToClassList("key-label"); row.Add(l);
        }

        private static string Cap(string key) => key == " " ? "Space" : key == "tab" ? "Tab" : key == "shift" ? "Shift" : key.ToUpperInvariant();

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The health bar's fill: boxer.css 416's linear-gradient(90deg, #e0353b, gold 45%, #57d68d) over the fill's own width, drawn as two quads.</summary>
        private sealed class GradientFill : VisualElement
        {
            public float Share = 1f;
            /// <summary>Bleeding fast (boxer.css 423): the fill is red streaks, 10 px of #b3121e and 10 of #e0353b, moving left by <see cref="Drain"/> of 40 px.</summary>
            public bool Bleeding;
            public float Drain;
            private static readonly Color Dark = new Color32(0xb3, 0x12, 0x1e, 0xff);
            private static readonly Color Red = new Color32(0xe0, 0x35, 0x3b, 0xff), Gold = new Color32(0xd8, 0xb2, 0x5e, 0xff), Green = new Color32(0x57, 0xd6, 0x8d, 0xff);

            public GradientFill() => generateVisualContent += Draw;

            private void Draw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                if (Bleeding)
                {
                    // (repeating-linear-gradient(90deg, #b3121e 0 10px, #e0353b 10px 20px), its position moved left)
                    float start = r.xMin - Drain * 40f;
                    int first = Mathf.FloorToInt((r.xMin - start) / 10f), last = Mathf.CeilToInt((r.xMax - start) / 10f);
                    int bands = Mathf.Clamp(last - first, 1, 80);
                    MeshWriteData stripes = mgc.Allocate(bands * 4, bands * 6);
                    for (int b = 0; b < bands; b++)
                    {
                        float x0 = Mathf.Max(r.xMin, start + (first + b) * 10f), x1 = Mathf.Min(r.xMax, start + (first + b + 1) * 10f);
                        Color c = ((first + b) & 1) == 0 ? Dark : Red;
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x0, r.yMin, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x1, r.yMin, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x1, r.yMax, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x0, r.yMax, Vertex.nearZ), tint = c });
                        int n = b * 4;
                        stripes.SetNextIndex((ushort)n); stripes.SetNextIndex((ushort)(n + 1)); stripes.SetNextIndex((ushort)(n + 2));
                        stripes.SetNextIndex((ushort)n); stripes.SetNextIndex((ushort)(n + 2)); stripes.SetNextIndex((ushort)(n + 3));
                    }
                    return;
                }
                MeshWriteData mesh = mgc.Allocate(6, 12);
                float mid = r.xMin + r.width * 0.45f;
                Vertex V(float x, float y, Color c) => new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c };
                mesh.SetAllVertices(new[]
                {
                    V(r.xMin, r.yMin, Red), V(mid, r.yMin, Gold), V(r.xMax, r.yMin, Green),
                    V(r.xMin, r.yMax, Red), V(mid, r.yMax, Gold), V(r.xMax, r.yMax, Green),
                });
                mesh.SetAllIndices(new ushort[] { 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4 });
            }
        }
    }
}
