using System;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using PadKey = Hacs.Menu.PadKey;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// The game's battle screen (UI Toolkit, over the picture): quiet while a fight is watched, complete while a side is commanded. It takes the place of the duel HUD's own cards,
    /// clock, log and footer in a game started from the menu (<see cref="LiveHud.Quiet"/>); the screen effects and the marks over the men stay that HUD's, and on a touch screen
    /// the fight's round buttons stay <see cref="LiveTouch"/>'s.
    /// This file: the screen's frame, the strength bar (or the two men's health), the news, the camera's line and the corner. Beside it: the man played and the orders
    /// (BattleHud.Command.cs), the pause and the end (BattleHud.Panels.cs). What a battle shows is <see cref="LiveHostData.Battle"/>, a reading the sim's worker publishes after
    /// each tick (nothing here touches the world); the rules of what is said and shown are plain C# in Menu/Core/Hud, tested without Unity.
    /// </summary>
    public sealed partial class BattleHud : MonoBehaviour
    {
        /// <summary>The screen of the run under way (the proof opens its states).</summary>
        public static BattleHud Running { get; private set; }

        /// <summary>The test read-outs are drawn too (the old cards: hand speed, knockdowns, fear, ratings): -hacsDev.</summary>
        public static bool Dev => _dev ??= Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsDev") >= 0;
        private static bool? _dev;

        /// <summary>Seconds without the mouse or a key before the corner and the camera's line go, and how long a piece of news stays.</summary>
        public const float IdleAfter = 4f, NewsFor = 6f;
        /// <summary>A battle just opened keeps them this long (s), so whoever watches sees that he may take command.</summary>
        public const float OpensFor = 15f;

        private UIDocument _doc;
        private VisualElement _root, _strength, _corner, _news, _camera, _logPanel;
        private ScrollView _logRows;
        private readonly SideView[] _sides = new SideView[2];
        private StrengthTrack _track;
        private Label _clock, _byHand, _newsWhen, _newsWhat, _cameraWord, _cameraName;
        private Button _wide, _take, _conclude, _speed;
        private Lang _lang;
        private LiveHud _live;
        private LiveTouch _touch;
        private LiveWatch _boundTo;
        private LiveJsFrames _bout;
        private BattleReading _read, _atEnd;
        private readonly NewsDesk _desk = new NewsDesk();
        private readonly BattleChronicle _course = new BattleChronicle();
        private NewsItem _newsShown;
        private float _newsAt = -100f, _activeAt;
        private int _events, _logDrawn;
        private bool _logOpen, _photo;
        private Vector2 _pointer, _fitted;

        // the sides as they stand on the screen, left and right (a side played is on the left, as on the web)
        private string _leftName = "", _rightName = "";
        private bool _leftRed = true;
        private SideNumbers _left, _right;

        private sealed class SideView
        {
            public SideSign Sign;
            public Label Name, Number, Of, Leader;
        }

        /// <summary>A word of the screen: HudWords', else the menu's ui strings.</summary>
        private string W(string key)
        {
            string word = HudWords.Of(_lang, key);
            return word != key || LiveLaunch.Words == null ? word : LiveLaunch.Words.T(key);
        }

        /// <summary>A proper name in the language in force.</summary>
        private static string N(string english) => LiveLaunch.Words != null ? LiveLaunch.Words.Name(english) : english ?? "";

        private static bool Touch => LiveTouch.Wanted;
        private bool Narrow => _fitted.x < 640f || Touch && TouchLayout.HudNarrow(_fitted.x, _fitted.y);
        private bool Low => _fitted.y <= 480f;

        /// <summary>A tutorial is under way: its card teaches, so the hints keep quiet and nobody is handed over.</summary>
        private static bool Lessons => GameSession.Current.Request?.Mode == GameModeKeys.Tutorial;

        private static LiveWatch Watch => LiveGameFlow.Running != null ? LiveGameFlow.Running.Watch : null;

        private void OnEnable()
        {
            PadDevice.Changed += PadChanged;
            PadDevice.Lost += PadGone;
            Running = this;
            _lang = LiveTouch.Language();
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = HudPanelScale.Load(gameObject);   // (round 31: its scale kept by HudPanelScale, not asked of the screen every frame)
            CjkFonts.Install(_doc.panelSettings);   // Chinese words need the font
            _doc.panelSettings.sortingOrder = 12;   // (over LiveTouch's panel, 11, whose surface takes every finger that no button here takes; under the tutorial's, 50, and the loading card's, 100)
            _activeAt = Time.unscaledTime;
            Build();
        }

        private void OnDisable()
        {
            if (Running == this) Running = null;
            if (_root != null) LiveHud.OtherRoots.Remove(_root);
            if (_live != null) _live.Quiet = false;
            PadDevice.Changed -= PadChanged;
            PadDevice.Lost -= PadGone;
            PadDevice.Still();
            Photo = false;
            DropMarks();
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); }
            HudKeepOut.Clear(this);
            if (_feel != null) { _feel.Heard -= Heard; _feel = null; }
            WheelOpen = false;
            _doc = null;
        }

        // ---- building -------------------------------------------------------------------------------------------------------------

        private void Build()
        {
            VisualElement top = _doc.rootVisualElement;
            top.Clear();
            top.styleSheets.Clear();
            var sheet = Resources.Load<StyleSheet>("BattleHud/BattleHud");
            if (sheet != null) top.styleSheets.Add(sheet);
            top.pickingMode = PickingMode.Ignore;
            top.style.flexGrow = 1;
            if (_root != null) LiveHud.OtherRoots.Remove(_root);
            _root = HudKit.Box(top, "bh");
            _root.style.display = DisplayStyle.None;
            LiveHud.OtherRoots.Add(_root);   // (a click on one of its buttons is the button's: no blow, no turn of the camera)
            _root.EnableInClassList("still", Reduced());
            _hushed = false;
            _fitted = Vector2.zero;
            _logDrawn = 0;
            _newsShown = null;
            _sidesDrawn = false;
            _clockSecond = -1;
            _namesSaid[0] = _namesSaid[1] = null;
            _short.Clear();
            _speedWord = null;
            _meDrawn = null;
            _armyDrawn = null;

            BuildStrength();
            BuildCommand();
            BuildNews();
            BuildCamera();
            _conclude = HudKit.Press(_root, "hud-conclude", W("conclude"), () => Watch?.Pad.Keys.Conclude(), "conclude primary", null, Touch ? null : "Enter");
            _conclude.tooltip = W("concludeTitle");
            HudKit.Show(_conclude, false);
            _corner = HudKit.Box(_root, "corner fades");
            HudKit.Press(_corner, "hud-log", null, () => LogOpen = !LogOpen, Touch ? "square wide" : "square", "log").tooltip = W("hud.log");
            HudKit.Press(_corner, "hud-pause", null, () => PauseOpen = true, Touch ? "square wide" : "square", "pause").tooltip = W("hud.pause");
            BuildFight();
            BuildMarks();
            PadCaps();
            BuildWheel();
            BuildPanels();
            // (the marks over the men are kept off the bar, the news, the plates and the end)
            HudKeepOut.Set(this, new HudKeepOut.Zone(_strength), new HudKeepOut.Zone(_corner), new HudKeepOut.Zone(_news), new HudKeepOut.Zone(_camera),
                new HudKeepOut.Zone(_me), new HudKeepOut.Zone(_army), new HudKeepOut.Zone(_logPanel), new HudKeepOut.Zone(_result), new HudKeepOut.Zone(_foe), new HudKeepOut.Zone(_hints), new HudKeepOut.Zone(_wheel));
        }

        private void BuildStrength()
        {
            _strength = HudKit.Box(_root, "strength plate");
            VisualElement names = HudKit.Box(_strength, "row");
            VisualElement left = HudKit.Box(names, "side");
            _sides[0] = new SideView { Sign = new SideSign(true) };
            left.Add(_sides[0].Sign);
            _sides[0].Name = HudKit.Text(left, "name");
            _clock = HudKit.Text(names, "clock", "0:00");
            VisualElement right = HudKit.Box(names, "side right");
            _sides[1] = new SideView { Name = HudKit.Text(right, "name"), Sign = new SideSign(false) };
            right.Add(_sides[1].Sign);
            _track = new StrengthTrack();
            _strength.Add(_track);
            VisualElement counts = HudKit.Box(_strength, "row counts");
            VisualElement a = HudKit.Box(counts, "side");
            _sides[0].Number = HudKit.Text(a, "number");
            _sides[0].Of = HudKit.Text(a, "muted");
            _sides[0].Leader = HudKit.Text(a, "bad");
            _sides[0].Leader.style.marginLeft = 10;
            _byHand = HudKit.Text(counts, "by-hand gold");
            VisualElement b = HudKit.Box(counts, "side right");
            _sides[1].Leader = HudKit.Text(b, "bad");
            _sides[1].Leader.style.marginRight = 10;
            _sides[1].Number = HudKit.Text(b, "number");
            _sides[1].Of = HudKit.Text(b, "muted");
        }

        private void BuildNews()
        {
            _news = HudKit.Box(_root, "news plate fades");
            _newsWhen = HudKit.Text(_news, "when");
            _newsWhat = HudKit.Text(_news, "what");
            _news.style.opacity = 0;
            _logPanel = HudKit.Box(_root, "log-panel plate", true);
            HudKit.Text(_logPanel, "name", W("news.title"));
            _logRows = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _logRows.style.marginTop = 6;
            _logPanel.Add(_logRows);
            HudKit.Show(_logPanel, false);
        }

        private void BuildCamera()
        {
            _camera = HudKit.Box(_root, "camera plate fades");
            _cameraWord = HudKit.Text(_camera, "muted");
            _cameraName = HudKit.Text(_camera, "name");
            _wide = HudKit.Press(_camera, "hud-frame-all", W("hud.wide"), () => _live?.FrameAll?.Invoke());
            _speed = HudKit.Press(_camera, "hud-speed", SpeedWord(1f), NextSpeed, null, null, Touch ? null : "X");
            _take = HudKit.Press(_camera, "hud-take", W("hud.takeCommand"), TakeCommand, "primary", null, Touch ? null : "Enter");
            HudKit.Show(_camera, false);
        }

        private static bool Reduced() =>
            Hacs.Menu.Motion.IsReduced(Hacs.Menu.Motion.FromStored(PlayerPrefs.GetInt(global::Hacs.Prefs.PrefKeys.Motion, (int)MotionSetting.Auto)), OsMotion.Reduced());

        // ---- the states the keys and the proof open --------------------------------------------------------------------------------

        /// <summary>The Conclude button shown with none beaten (the walk that tries every button).</summary>
        public static bool EveryButton;

        /// <summary>The end's card is on the screen.</summary>
        public bool EndOpen => _end != null && _end.style.display == DisplayStyle.Flex;

        /// <summary>The list of what happened is open.</summary>
        public bool LogOpen { get => _logOpen; set => _logOpen = value; }

        /// <summary>Photo mode: nothing of the interface is drawn and the camera is free (BattleHud.Photo).</summary>
        public bool Photo
        {
            get => _photo;
            set
            {
                if (_photo == value) return;
                _photo = value;
                _photoFor = 0;
                if (value) PhotoBegin(); else PhotoEnd();
                if (_touch != null) _touch.Away = value;
            }
        }

        // ---- each frame -----------------------------------------------------------------------------------------------------------

        /// <summary>The fight is decided and its last moment has played out.</summary>
        private static bool Ended(LiveWatch watch) => watch.Shown != null && LiveGameFlow.Decided(watch.Shown.Banner) && !watch.MomentPlaying;

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.BattleHud.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            FrameCost.Skip();
            Draw();
            FrameCost.Lap("battle hud");
        }

        private void Draw()
        {
            if (_root == null) return;
            ReplayStep();
            LiveWatch watch = Watch;
            Bind(watch);
            LiveJsFrames bout = watch != null ? watch.Shown : null;
            GamePhase phase = GameSession.Current.Phase;
            bool live = bout != null && bout.Status != null && watch.Viewer != null && (phase == GamePhase.Playing || phase == GamePhase.Ended);
            if (!live) { HudKit.Show(_root, false); _rings?.Hide(); return; }
            if (LiveTouch.Language() != _lang)
            {
                _lang = LiveTouch.Language();
                LiveLaunch.Words?.SetLang(_lang);
                _desk.Clear();
                Build();
            }
            if (!ReferenceEquals(bout, _bout)) NewBout(bout);
            Away(watch);
            MeasureQuality(watch, bout);
            ReadKeys(watch);
            PadPanels(watch);
            HudKit.Show(_root, !_photo);
            if (_photo) { _rings?.Hide(); return; }
            Fit();
            bool over = Ended(watch);
            BattleReading r = watch.Sim is CSharpSim ? CSharpSim.Data.Battle : null;
            bool fresh = !ReferenceEquals(r, _read);
            _read = r;
            // (the day decided, the figures, the clock and the card stay at that moment: a man who dies of his wounds after it was not in the sentence and stood in the table)
            if (r == null || !r.Battle || !r.Over) _atEnd = null; else _atEnd ??= r;
            BattleReading told = _atEnd ?? r;
            if (r != null && r.Battle) DrawBattle(watch, told, fresh); else DrawDuel(watch, bout);
            DrawNews(watch);
            DrawCamera(watch, bout, over);
            DrawCommand(watch, bout, r, over);
            DrawMarks(watch, bout, r, over);
            if (_concludePlayed != watch.Played) PadCaps();
            // (a side beaten, or in a battle he plays the field stood still: then too the end is his to call, BattleEnd.StoodStill)
            bool still = watch.Played && r != null && r.StoodStill;
            _mayEnd = (bout.Hud.VerdictPending || still) && bout.Status.Winner == 0 && !over;
            HudKit.Show(_conclude, (_mayEnd || EveryButton && !over) && !PauseOpen);
            _conclude.tooltip = W(still && !bout.Hud.VerdictPending ? "concludeStill" : "concludeTitle");
            DrawPanels(watch, bout, told, over);
            Hush(Hushed);
            bool idle = Time.unscaledTime - _activeAt > IdleAfter && !Touch && !PauseOpen;
            _corner.style.opacity = _camera.style.opacity = idle ? 0.4f : 1f;
            // (the end says it all: the bar would go on counting beside it)
            // (and a story has no armies to count: its own card is the story's, Story/StoryScreen.cs)
            HudKit.Show(_strength, _end.style.display != DisplayStyle.Flex && GameSession.Current.Request?.Mode != GameModeKeys.Story);
        }

        private void Bind(LiveWatch watch)
        {
            if (watch == _boundTo) return;
            _boundTo = watch;
            _live = watch != null ? FindAnyObjectByType<LiveHud>() : null;
            _touch = watch != null ? FindAnyObjectByType<LiveTouch>() : null;
            if (_live != null) { _live.Quiet = true; _live.QuietCards = !Dev; }
            if (_touch != null) _touch.Quiet = true;
        }

        private void NewBout(LiveJsFrames bout)
        {
            _bout = bout;
            _atEnd = null;
            _desk.Clear();
            _course.Clear();
            _logRows.Clear();
            _logDrawn = 0;
            _newsShown = null;
            _newsAt = -100f;
            _events = 0;
            _activeAt = Time.unscaledTime + OpensFor - IdleAfter;
            _sidesDrawn = false;
            _meDrawn = null;
            _armyDrawn = null;
            ResultClosed = false;
            _counted = _offersHarder = _offersLesson = false;
            NewBoutCommand();
        }

        /// <summary>The panel's size and safe area: a phone's upright and side layouts by class, everything kept off the island and the home bar.</summary>
        private void Fit()
        {
            Rect panel = _root.parent.layout;
            var size = new Vector2(panel.width, panel.height);
            if (!(size.x > 0) || size == _fitted) return;
            _fitted = size;
            _sidesDrawn = false;
            _root.EnableInClassList("narrow", Narrow);
            _root.EnableInClassList("low", Low);
            _root.EnableInClassList("touch", Touch);
            // (the strip of orders beside the man's plate needs about 1240: under it, over the plate)
            _root.EnableInClassList("tight", !Touch && size.x < 1240f);
            // (the tutorial's own Skip stands in the corner: this one under it)
            if (!Touch && Lessons) _corner.style.top = 58;
            if (!Touch) return;
            TouchLayout.Insets safe = LiveTouch.SafeOverride ?? TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), size);
            _root.style.left = safe.Left;
            _root.style.right = safe.Right;
            _root.style.top = safe.Top;
            _root.style.bottom = safe.Bottom;
            // (what a finger presses stands clear of the controls of the other panel: one table for both)
            var at = TouchLayout.Hud(size.x, size.y, safe);
            void Stand(VisualElement e, HudPart part) { e.style.left = at[part].x - safe.Left; e.style.top = at[part].y - safe.Top; }
            Stand(_army, HudPart.Arms);
            _corner.style.top = at[HudPart.Pause].y - safe.Top;
            _conclude.style.top = at[HudPart.Conclude].y - safe.Top;
            _conclude.style.width = at[HudPart.Conclude].width;
            Stand(_drum, HudPart.Orders);
            _drum.style.bottom = StyleKeyword.Auto;
            _drum.style.translate = new Translate(0, 0);
            // (on its side the bar between the arms and the corner)
            if (Low)
            {
                _strength.style.left = at[HudPart.Arms].xMax - safe.Left + 6f;
                _strength.style.right = size.x - safe.Right - at[HudPart.Log].x + 6f;
                _strength.style.width = StyleKeyword.Auto;
                _strength.style.translate = new Translate(0, 0);
            }
            // (turned upright again: the sheet's own)
            else _strength.style.left = _strength.style.right = _strength.style.width = StyleKeyword.Null;
            if (!Low) _strength.style.translate = StyleKeyword.Null;
        }

        // ---- the strength bar -----------------------------------------------------------------------------------------------------

        private SideNumbers Numbers(BattleCount c) => new SideNumbers
        {
            Start = c.Start, Fit = c.Fit, Hurt = c.Hurt, Dead = c.Dead, Fled = c.Fled, Broke = c.Broke, Taken = c.Taken, Rallied = c.Rallied,
            ToShot = c.ToShot, ToGuns = c.ToGuns, ToHorse = c.ToHorse, ToHand = c.ToHand, ToSmothered = c.ToSmothered, ToOther = c.ToOther,
            General = c.General == null ? null : ShortOf(c.General), GeneralFell = c.GeneralFell,
        };

        // (a side's name and a man's are made once: the reading hands the same arrays and names from tick to tick)
        private readonly Dictionary<string, string> _short = new Dictionary<string, string>();
        private readonly string[][] _namesOf = new string[2][];
        private readonly string[] _namesSaid = new string[2];

        /// <summary>A man's name as the plates say it: in the language in force, without its title.</summary>
        private string ShortOf(string english)
        {
            if (string.IsNullOrEmpty(english)) return "";
            return _short.TryGetValue(english, out string said) ? said : _short[english] = HudNames.Short(N(english));
        }

        /// <summary>The two sides as the screen names them now (the walks read them).</summary>
        public string SidesNamed => _leftName + " / " + _rightName;

        private string SideName(string[] names, bool red)
        {
            int side = red ? 0 : 1;
            if (ReferenceEquals(_namesOf[side], names) && _namesSaid[side] != null) return _namesSaid[side];
            _namesOf[side] = names;
            return _namesSaid[side] = MakeSideName(names, red);
        }

        private string MakeSideName(string[] names, bool red)
        {
            var said = new List<string>(names.Length);
            foreach (string name in names) said.Add(N(name));
            return HudNames.Side(said, _lang, W(red ? "redTeam" : "blueTeam"));
        }

        private void DrawBattle(LiveWatch watch, BattleReading r, bool fresh)
        {
            // (built anew, as when the language is changed on the end's card: the sides are named again though the fight stands still)
            if (!fresh && _namesSaid[0] != null) return;
            SetClock(r.Time);
            bool flip = !watch.Played && r.Corner != "red";
            _leftRed = r.Corner == "red" ^ flip;
            SideNumbers left = Numbers(flip ? r.Theirs : r.Mine), right = Numbers(flip ? r.Mine : r.Theirs);
            bool changed = !_sidesDrawn || !left.Equals(_left) || !right.Equals(_right) || r.ByHand != _handDrawn || watch.Played != _playedDrawn;
            _left = left;
            _right = right;
            _leftName = SideName(flip ? r.TheirNames : r.MineNames, _leftRed);
            _rightName = SideName(flip ? r.MineNames : r.TheirNames, !_leftRed);
            _desk.Read(r.Time, _lang, _leftName, _left, _rightName, _right, r.Over);
            if (!r.Over || _course.Samples.Count == 0) _course.Read(r.Time, _left, _right);
            if (!changed) return;
            _sidesDrawn = true;
            _handDrawn = r.ByHand;
            _playedDrawn = watch.Played;
            _track.Battle(StrengthBar.Of(_left, _right), _leftRed);
            DrawSide(0, _leftName, _left, _leftRed);
            DrawSide(1, _rightName, _right, !_leftRed);
            HudKit.Set(_byHand, watch.Played ? W("hud.byHand").Replace("{n}", r.ByHand.ToString()) : "");
        }

        private bool _mayEnd, _sidesDrawn, _playedDrawn;
        private int _handDrawn, _clockSecond = -1;

        private void SetClock(double time)
        {
            int second = (int)time;
            if (second == _clockSecond) return;
            _clockSecond = second;
            HudKit.Set(_clock, HudNames.Clock(time));
        }

        private void DrawSide(int i, string name, SideNumbers n, bool red)
        {
            SideView v = _sides[i];
            Named(v, name, red);
            HudKit.Set(v.Number, n.Fit.ToString());
            HudKit.Set(v.Of, W(Narrow || Low ? "hud.ofShort" : "hud.of").Replace("{n}", n.Start.ToString()));
            v.Of.EnableInClassList("warn", false);
            // (a general's name is the camera's line and the news; here only that a side has lost its own)
            bool lost = !Narrow && !Low && n.HasGeneralFallen;
            HudKit.Show(v.Leader, lost);
            if (lost) HudKit.Set(v.Leader, W("hud.leaderless"));
        }

        private void Named(SideView v, string name, bool red)
        {
            v.Sign.Red = red;
            float wide = _strength.resolvedStyle.width, full = Narrow || Low ? 16f : 19f;
            float room = ((float.IsNaN(wide) || wide <= 0 ? 660f : wide) - 76f - 28f) / 2f - 28f;
            // (a name too long for its half gives up its title, never its end)
            if (HudNames.Fit(name, room, full, 0f) < 13f) name = HudNames.Short(name);
            HudKit.Set(v.Name, name);
            v.Name.style.fontSize = Mathf.Floor(HudNames.Fit(name, room, full, 11f));
        }

        private void DrawDuel(LiveWatch watch, LiveJsFrames bout)
        {
            LiveStatus status = bout.Status;
            SetClock(status.Time);
            if (status.Men.Length < 2 || bout.FighterCount < 2) return;
            int me = watch.Pad.Player == 1 ? 1 : 0;
            _leftRed = bout.Fighter(me).Corner == 0;
            for (int i = 0; i < 2; i++)
            {
                int man = i == 0 ? me : 1 - me;
                if (!_sidesDrawn) Named(_sides[i], N(bout.Fighter(man).Name), bout.Fighter(man).Corner == 0);
                string tag = Tag(status.Men[man]);
                HudKit.Set(_sides[i].Number, "");
                HudKit.Set(_sides[i].Of, tag ?? "");
                _sides[i].Of.EnableInClassList("warn", tag != null);
                HudKit.Show(_sides[i].Leader, false);
            }
            _sidesDrawn = _strength.resolvedStyle.width > 0;
            HudKit.Set(_byHand, "");
            _track.Duel(status.Men[me].Health, status.Men[1 - me].Health, _leftRed);
            // (a duel's news: its own blows, from the events the picture has shown)
            int shown = watch.Viewer.Drawn != null ? watch.Viewer.Drawn.Frame : int.MaxValue;
            for (; _events < bout.Events.Count && bout.Events[_events].Frame <= shown; _events++)
            {
                FightEvent e = bout.Events[_events];
                string line = HudLog.Line(_lang, e.Kind, Man(bout, e.A), Man(bout, e.B), _lang == Lang.En ? e.Text : null);
                if (line != null) _desk.Add(e.Frame * bout.FrameSeconds, line, e.Kind == "landed" || e.Kind == "blocked" ? 1 : 2);
            }
        }

        private string Man(LiveJsFrames bout, int id) => id >= 0 && id < bout.FighterCount ? ShortOf(bout.Fighter(id).Name) : null;

        /// <summary>How a man stands, in a word, or null while he is well.</summary>
        private string Tag(LiveMan man)
        {
            string key = man.State == 2 ? "tag.out" : man.State == 1 ? "tag.down" : (man.Flags & LiveMan.Panicked) != 0 ? "tag.broken" : (man.Flags & LiveMan.Dazed) != 0 ? "tag.dazed"
                : (man.Flags & LiveMan.Reeling) != 0 ? "tag.reeling" : (man.Flags & LiveMan.BleedingFast) != 0 ? "tag.bleeding" : null;
            return key == null ? null : W(key);
        }

        // ---- the news -------------------------------------------------------------------------------------------------------------

        private void DrawNews(LiveWatch watch)
        {
            NewsItem latest = _desk.Latest;
            if (latest != null && !ReferenceEquals(latest, _newsShown))
            {
                _newsShown = latest;
                _newsAt = Time.unscaledTime;
                HudKit.Set(_newsWhen, HudNames.Clock(latest.Time));
                HudKit.Set(_newsWhat, latest.Text);
                _newsWhat.EnableInClassList("gold", latest.Weight >= 3);
            }
            float stays = latest != null && latest.Weight >= 3 ? NewsFor * 1.7f : NewsFor;
            // (a story has no battle's news: nobody is told that a man he cannot see staggers)
            // (on a phone the wheel has its place: the line waits till it closes)
            bool waits = Touch && WheelOpen;
            if (waits) _newsAt += Time.unscaledDeltaTime;
            _news.style.opacity = latest != null && !InStory && !waits && !(Touch && Lessons) && !_logOpen && !PauseOpen && Time.unscaledTime - _newsAt < stays ? 1f : 0f;
            // (over the man's plate while one is played; on a phone clear of the thumbs, under the corner)
            bool above = watch.Played && !Touch;
            // (his plate grows by a line or two when something ails him)
            float over = above && _me.layout.height > 0f ? Mathf.Max(136f, _me.layout.height + 26f) : 136f;
            if (Touch && watch.Played) { _news.style.bottom = StyleKeyword.Auto; _news.style.top = Narrow ? 184 : 76; }
            else { _news.style.top = StyleKeyword.Auto; _news.style.bottom = above ? over : Narrow ? 84 : 16; }
            if (!Touch) _logPanel.style.bottom = above ? over : 58;
            // (nothing has happened yet: nothing is drawn)
            HudKit.Show(_logPanel, _logOpen && _desk.Log.Count > 0);
            if (!_logOpen) return;
            for (; _logDrawn < _desk.Log.Count; _logDrawn++)
            {
                NewsItem item = _desk.Log[_logDrawn];
                VisualElement row = HudKit.Box(null, item.Weight >= 2 ? "log-row big" : "log-row");
                HudKit.Text(row, "when", HudNames.Clock(item.Time));
                HudKit.Text(row, "what", item.Text);
                _logRows.Insert(0, row);   // (the newest first)
            }
        }

        // ---- the camera's line and Take command ------------------------------------------------------------------------------------

        private void DrawCamera(LiveWatch watch, LiveJsFrames bout, bool over)
        {
            bool on = !watch.Played && !over && !PauseOpen;
            // (a man played has the fight at its own pace)
            if (_sped && watch.Played) { watch.Viewer.Playback.SetSpeed(1f); _sped = false; }
            HudKit.Show(_camera, on);
            if (!on) return;
            int mode = _live != null && _live.CameraMode != null ? _live.CameraMode() : 0, man = _live != null && _live.CameraFollowed != null ? _live.CameraFollowed() : -1;
            bool follows = mode == 2 && man >= 0 && man < bout.FighterCount;
            HudKit.Set(_cameraWord, W(follows ? "hud.following" : mode == 1 ? "camera.zoomed" : "camera.auto"));
            _cameraWord.style.marginRight = follows ? 0 : 12;
            HudKit.Show(_cameraName, follows);
            if (follows)
            {
                string name = N(bout.Fighter(man).Name);
                HudKit.Set(_cameraName, _fitted.x < 900f || name.Length > 44 ? ShortOf(bout.Fighter(man).Name) : name);
            }
            HudKit.Show(_wide, mode != 0);
            HudKit.Show(_speed, !Lessons);
            HudKit.Say(_speed, SpeedWord(watch.Viewer.Playback.Speed));
            int take = ToTake(bout);
            bool can = take >= 0 && !Lessons;
            HudKit.Show(_take, can);
            if (can) HudKit.Say(_take, W(bout.Hud.IsGeneral(take) ? "hud.takeCommand" : "hud.play"));
        }

        /// <summary>The paces a fight can be watched at (index.html #speeds): a quarter, its own, four times.</summary>
        private static readonly float[] WatchSpeeds = { 1f, 4f, 0.25f };
        private bool _sped;

        private float _speedSaid = -1f;
        private string _speedWord;
        private string SpeedWord(float speed)
        {
            if (speed == _speedSaid && _speedWord != null) return _speedWord;
            _speedSaid = speed;
            return _speedWord = W("hud.speed").Replace("{n}", speed == 0.25f ? "\u00BC" : speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>The next pace of a fight watched (its button, X on the keyboard and on the pad).</summary>
        public void NextSpeed()
        {
            LiveWatch watch = Watch;
            if (watch == null || watch.Played || watch.Viewer == null) return;
            int at = Array.IndexOf(WatchSpeeds, watch.Viewer.Playback.Speed);
            watch.Viewer.Playback.SetSpeed(WatchSpeeds[(at + 1) % WatchSpeeds.Length]);
            _sped = true;
            _activeAt = Time.unscaledTime;
        }

        /// <summary>The man Take command would play: the one the camera follows, while he is up; else a general; in a duel the first man. -1: nobody.</summary>
        private int ToTake(LiveJsFrames bout)
        {
            LiveMan[] men = bout.Status.Men;
            int followed = _live != null && _live.CameraMode != null && _live.CameraMode() == 2 && _live.CameraFollowed != null ? _live.CameraFollowed() : -1;
            if (followed >= 0 && followed < men.Length && men[followed].State != 2) return followed;
            for (int i = 0; i < men.Length; i++) if (men[i].State != 2 && bout.Hud.IsGeneral(i)) return i;
            return bout.FighterCount == 2 && men.Length == 2 && men[0].State != 2 ? 0 : -1;
        }

        /// <summary>Play a man of the fight under way (the web's Play, from watching): the camera goes behind him, and a new bout starts on his side.</summary>
        public void TakeCommand()
        {
            LiveWatch watch = Watch;
            if (watch == null || watch.Played || watch.Shown == null || watch.Shown.Status == null) return;
            int man = ToTake(watch.Shown);
            if (man < 0) return;
            watch.PlayAs = watch.Shown.Fighter(man).Corner;
            watch.Pad.Switch(man);
            _handOff.Clear();
            // (a common man taken where the general has fallen commands: said as his waking is)
            _wakeToSay = watch.Shown.Hud.IsGeneral(man) || watch.Shown.FighterCount <= 2 ? -1 : man;
            _activeAt = Time.unscaledTime;
        }

        /// <summary>Back to watching, the man played handed to the battle again.</summary>
        public void JustWatch()
        {
            LiveWatch watch = Watch;
            if (watch == null || !watch.Played) return;
            watch.PlayAs = -1;
            watch.Pad.Switch(-1);
        }

        // ---- the screen's own keys ------------------------------------------------------------------------------------------------

        private int _photoFor;   // (frames: the button that chose photo mode does not end it)

        /// <summary>
        /// The window has lost the focus: what the screen itself held (the last charge, the wheel) is let go, so that nothing goes off by itself, and a player's fight is paused
        /// as by Esc, until he goes on with it. An automated run goes on behind other windows (PlayersRun).
        /// </summary>
        private void Away(LiveWatch watch)
        {
            bool focused = LiveKeyboard.Focused();
            if (_wasFocused && !focused) { _finalKey = _padFinal = false; _finalSince = double.NaN; WheelCancel(); }
            _wasFocused = focused;
            if (Application.isMobilePlatform || !global::Hacs.Prefs.PlayersRun.PausesAway(focused, global::Hacs.Prefs.PlayersRun.Now, !Ended(watch), PauseOpen)) return;
            if (_photo) watch.Viewer.Playback.Playing = false;
            else PauseOpen = true;
        }

        private bool _wasFocused = true;

        /// <summary>A fight stands on the screen, and Esc and the pad's Menu are this screen's (before that they are LiveGameFlow's).</summary>
        public bool Standing => _root != null && (_photo || _root.style.display != DisplayStyle.None);

        private void ReadKeys(LiveWatch watch)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            bool pressed = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                if ((at - _pointer).sqrMagnitude > 4f || pressed) _activeAt = Mathf.Max(_activeAt, Time.unscaledTime);
                _pointer = at;
            }
            if (_photo) { PhotoKeys(pressed); return; }
            if (keys == null || !Application.isFocused) return;
            if (KeySettingsRows.Waiting) return;   // (a cap in the controls takes the next key)
            bool any = keys.anyKey.wasPressedThisFrame;
            if (any && !watch.Played) _activeAt = Time.unscaledTime;
            if (keys.escapeKey.wasPressedThisFrame) { if (!StoryAskAwayIfUp() && !CloseCommand()) PauseOpen = !PauseOpen; }
            else if (keys.f1Key.wasPressedThisFrame) PauseOpen = !PauseOpen;   // (the controls stand in the pause)
            else if (keys.f2Key.wasPressedThisFrame) Photo = true;
            else if (keys.backquoteKey.wasPressedThisFrame) LogOpen = !LogOpen;
            else if (keys.xKey.wasPressedThisFrame && !watch.Played && _camera.style.display == DisplayStyle.Flex && _speed.style.display == DisplayStyle.Flex) NextSpeed();
            else if ((keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && !PauseOpen)
            {
                if (_conclude.style.display == DisplayStyle.Flex) watch.Pad.Keys.Conclude();
                else if (_camera.style.display == DisplayStyle.Flex && _take.style.display != DisplayStyle.None) TakeCommand();
            }
#endif
        }
    }
}
