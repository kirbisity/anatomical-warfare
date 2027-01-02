using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hacs.Menu.Setup;
using Hacs.Prefs;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// Owns the menu's UIDocument (and through it the PanelSettings): loads the data, puts the backdrop and the screen up, swaps
    /// screens (Push, Back), and sets `narrow`, `short` and `very-short` on the panel's root as its size changes (PARITY D3).
    /// The data comes in as TextAssets set on the component, not Resources: the files stay where the export script writes them
    /// (Data/), only what the scene references is built in, and there is no path string to get wrong. The scene is wired by
    /// the editor's MenuSceneBuilder, which also lists the posters.
    /// </summary>
    public sealed class MenuRouter : MonoBehaviour
    {
        // where a visitor's having been through the tutorial's yard is kept (tutorial.js TUTORIAL.storageKey, '1' when done)

        [SerializeField] private UIDocument document;
        [SerializeField] private StyleSheet theme;
        [SerializeField] private VisualTreeAsset homeLayout;
        [SerializeField] private VisualTreeAsset levelsLayout;
        [SerializeField] private VisualTreeAsset duelLayout;
        [SerializeField] private VisualTreeAsset sandboxLayout;
        [SerializeField] private VisualTreeAsset warLayout;
        [SerializeField] private VisualTreeAsset settingsLayout;
        [SerializeField] private TextAsset uiStrings;
        [SerializeField] private TextAsset names;
        [SerializeField] private TextAsset catalog;
        [SerializeField] private TextAsset icons;
        [SerializeField] private TextAsset posters;
        [SerializeField] private TextAsset emblems;
        [SerializeField] private Texture2D emblemSheet;
        [SerializeField] private Texture2D[] posterImages;
        // (lane U-S1: the roster pages: their layout, the notes' file, and the portrait sheets with their index)
        [SerializeField] private VisualTreeAsset rostersLayout;
        [SerializeField] private TextAsset rosterNotes;
        [SerializeField] private TextAsset portraitIndex;
        [SerializeField] private Texture2D portraitSmall;
        [SerializeField] private Texture2D portraitCard;
        // (the armour sets at card size, for the set's pop-up: their sheet and its index)
        [SerializeField] private TextAsset portraitSetsIndex;
        [SerializeField] private Texture2D portraitSets;
        // (the weapons' pictures and their index: Hacs > Draw the weapon pictures)
        [SerializeField] private TextAsset weaponPicturesIndex;
        [SerializeField] private Texture2D weaponPictures;

        private readonly Stack<(VisualElement Root, string Group, IDisposable Owner)> _stack = new Stack<(VisualElement, string, IDisposable)>();
        private Strings _strings;
        private MenuCatalog _catalog;
        private Emblems _emblems;
        private Dictionary<string, Texture2D> _images;
        private VisualElement _stage;
        private HomeScreen _home;
        private Texture2D _ground;   // the ground of the screens that have none of their own (Gradients.ScreenGround)
        private MotionSetting _motion;   // the player's reduced-motion choice (D9), kept in the prefs
        private Tooltips _tooltips;
        private BranchMemory _branch;   // the war open last (menu.js openBranch), kept in the player's prefs
        private string _tutorialPart;  // the tutorial card's lesson picked, for the session (menu.js `tutorialPart`); null: the next one not done

        /// <summary>How far the player has come from his first start (the player's store).</summary>
        public static NewcomerPath Newcomer => new NewcomerPath(Store);
        private static readonly IPrefsStore Store = new PlayerPrefsStore();
        private float _start;

        /// <summary>The picture behind the screens; null until Open.</summary>
        public MenuBackdrop Backdrop { get; private set; }

        /// <summary>
        /// (lane U-FACE) The player chose the face customiser in Settings. The menu cannot name the screen (it draws a 3D head with the viewer's renderer,
        /// which this assembly cannot see): the player's assembly hooks this and pushes the screen with <see cref="Push"/>.
        /// </summary>
        public static event Action<MenuRouter> FaceRequested;

        /// <summary>
        /// The fighter creator asked to shape a fighter's face: the router, the face he has, and what to call with the face shaped. The player's assembly hooks this too and pushes the face screen in its fighter mode.
        /// </summary>
        public static event Action<MenuRouter, CustomFace, Action<CustomFace>> FaceEditRequested;

        /// <summary>The creator's way to that screen (what the screens of Deadliest Warrior and the sandbox are handed).</summary>
        private void EditFace(CustomFace start, Action<CustomFace> done)
        {
            if (FaceEditRequested != null) FaceEditRequested(this, start, done); else Debug.Log("[menu] the face customiser is not in this build");
        }

        /// <summary>The words of the menu now up (the screens the player's assembly adds speak in its language).</summary>
        public Strings Strings => _strings;

        /// <summary>The prefs-backed store of the player's own face (the customiser's, and what a fight is handed when it is worn).</summary>
        public static CustomFaceStore FaceStore() =>
            new CustomFaceStore(() => PlayerPrefs.GetString(CustomFaceStore.StorageKey, ""), text => { PlayerPrefs.SetString(CustomFaceStore.StorageKey, text); PlayerPrefs.Save(); });

        private void Start()
        {
            // (lane B4c: the menu up is the run's end, however it was reached)
            GameSession.Current.BackToMenu();
            Open(Environment.TickCount);
            // (lane DW-A) back from a Deadliest Warrior bout: its screen again, the picks, place and side kept
            if (VersusStage.ReturnPending)
            {
                VersusStage.ReturnPending = false;
                OpenVersus();
            }
            // back from a sandbox run by its HUD's Setup: the sandbox's setup again, its choices kept
            if (GameSession.SandboxSetupPending)
            {
                GameSession.SandboxSetupPending = false;
                OpenSandbox();
            }
        }

        private void Update()
        {
            Backdrop?.Seek(Time.unscaledTime - _start);
            DeskScale();
        }

        private int _scaledFor;

        // The menu was drawn at one size of pixel whatever the screen: at 2560 by 1440 its words were three quarters of their size at 1080, and at 4K half (the rosters could not be
        // read from a chair, let alone a sofa). A player's screen over 1080 lines draws it larger by as much. (Not in the editor, where the settings are the project's own file.)
        private void DeskScale()
        {
            if (Application.isMobilePlatform || Application.isEditor || document == null || document.panelSettings == null || _scaledFor == UnityEngine.Screen.height) return;
            _scaledFor = UnityEngine.Screen.height;
            document.panelSettings.scale = Mathf.Clamp(UnityEngine.Screen.height / 1080f, 1f, 3f);
        }

        private void OnDestroy() => Release();

        private const string MotionKey = PrefKeys.Motion;

        // The test bench's unit from Settings: the page's button picks none (its bench opens from a roster entry), so the plate knight, as the versus default.
        private const string BenchUnit = "plate";

        private static bool _prefsMigrated;

        /// <summary>PlayerPrefs as the migration's store.</summary>
        private sealed class PlayerPrefsStore : IPrefsStore
        {
            public bool HasKey(string key) => PlayerPrefs.HasKey(key);
            public string GetString(string key) => PlayerPrefs.GetString(key, "");
            public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
            public int GetInt(string key) => PlayerPrefs.GetInt(key, 0);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        }

        /// <summary>The one-time copy of the old `gladiator.*` keys to the game's own (PrefKeys), at the first opening, before any read.</summary>
        private static void MigratePrefs()
        {
            if (_prefsMigrated) return;
            _prefsMigrated = true;
            if (PrefKeys.Migrate(new PlayerPrefsStore()) > 0) PlayerPrefs.Save();
        }

        /// <summary>
        /// Loads the data, builds the backdrop and shows the home screen. `backdropSeed` fixes the backdrop's random picks. The language is the stored one, else the
        /// system's (Chinese or English: LangChoice); the motion setting the stored one (Auto). `lang` and `motion` set them for this opening (captures, tests).
        /// </summary>
        public void Open(int backdropSeed, Lang? lang = null, MotionSetting? motion = null)
        {
            MigratePrefs();
            Release();
            _motion = motion ?? Motion.FromStored(PlayerPrefs.GetInt(MotionKey, (int)MotionSetting.Auto));
            Lang language = lang ?? LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString());
            CjkFonts.Install(document.panelSettings);   // Chinese needs the font whichever language is up now: it can be switched to
            PhoneScale(document.panelSettings);
            _strings = Strings.FromJson(uiStrings.text, names.text, language);
            LiveLaunch.Words = _strings;   // (the live scene's loading card reads the menu's words)
            _catalog = MenuCatalog.FromJson(catalog.text);
            LiveLaunch.Catalog = _catalog;   // (and the battle screen a battle's own name)
            _emblems = Emblems.FromJson(emblems.text);
            EmblemMarks.Set(_emblems, emblemSheet);
            IconElement.Icons = IconSet.FromJson(icons.text);
            _images = posterImages.ToDictionary(image => image.name);

            VisualElement root = document.rootVisualElement;
            root.Clear();
            root.styleSheets.Add(theme);
            root.RegisterCallback<GeometryChangedEvent>(e => SetBreakpoints(root, e.newRect.width, e.newRect.height));
            Backdrop = new MenuBackdrop(Posters.FromJson(posters.text), _images, backdropSeed, Motion.IsReduced(_motion, OsMotion.Reduced()));
            root.Add(Backdrop);
            _stage = new VisualElement();
            _stage.StretchToParentSize();
            root.Add(_stage);
            _tooltips = new Tooltips(root);

            _start = Time.unscaledTime;
            _ground = Gradients.ScreenGround();
            _home = new HomeScreen(homeLayout, _strings, _catalog);
            Newcomer.Migrate();
            _home.Newcomer = !Newcomer.Done(NewcomerPath.Basics);
            _home.Chosen += OnHomeChosen;
            _home.QuitAsked += AskQuit;
            _home.LangAsked += SetLang;
            _stack.Clear();
            Push(_home.Root, HomeScreen.PosterGroup, null, ownGround: true);
            if (Notice is (string failed, string word)) ShowRefusal(failed ?? "", HudWords.Of(_strings.Lang, word));
            Notice = null;
        }

        // Frees what the router baked: the screens' textures, the backdrop's, and the screens' subscriptions to the language.
        private void Release()
        {
            while (_stack.Count > 0) _stack.Pop().Owner?.Dispose();
            _home?.Dispose();
            Backdrop?.Dispose();
            Gradients.Release(_ground);
            _home = null;
            Backdrop = null;
            _ground = null;
        }

        /// <summary>
        /// Shows a screen over the one before, drawing its group of posters behind it. A screen without a ground of its own gets the
        /// shared one (boxer.css L2624); `owner` is disposed when the screen is left by Back.
        /// </summary>
        public void Push(VisualElement screen, string posterGroup, IDisposable owner = null, bool ownGround = false)
        {
            if (!ownGround) screen.style.backgroundImage = _ground;
            _stack.Push((screen, posterGroup, owner));
            Show(screen, posterGroup);
        }

        /// <summary>Back to the screen before; the first screen stays.</summary>
        public void Back()
        {
            if (_stack.Count < 2) return;
            _stack.Pop().Owner?.Dispose();
            var (screen, group, _) = _stack.Peek();
            Show(screen, group);
        }

        private void Show(VisualElement screen, string posterGroup)
        {
            _stage.Clear();
            _stage.Add(screen);
            Backdrop.SetGroup(posterGroup);
            _tooltips?.ToFront();
        }

        /// <summary>
        /// What a press on the home screen does: Battle Mode opens its screen; Versus, the sandbox and the tutorials start their mode (lane B4c: each
        /// with its default request until its own setup screen exists, U-SETUP); the story and Last Stand Squad are on hold (D53, D55); the
        /// rosters open their pages (OpenRoster, lane U-S1).
        /// </summary>
        public void OnHomeChosen(HomeAction action)
        {
            GameRequest request = action == HomeAction.Sandbox && sandboxLayout != null ? null : RequestOf(action);
            if (action == HomeAction.Story && StoryShelf.Open) OpenStories();
            else if (action == HomeAction.Battle) OpenLevels();
            else if (action == HomeAction.Sandbox && sandboxLayout != null) OpenSandbox();
            else if (action == HomeAction.Settings) OpenSettings();
            else if (action == HomeAction.Versus) OpenVersus();
            else if (action == HomeAction.Armour) OpenRoster(RosterKind.Armour);
            else if (action == HomeAction.Weapons) OpenRoster(RosterKind.Weapons);
            else if (action == HomeAction.Units) OpenRoster(RosterKind.Units);
            else if (request != null) StartGame(request);
            else Debug.Log("[menu] " + action + ": no screen yet");
        }

        /// <summary>
        /// The request a home press starts (null: it opens a screen, or has none yet). The defaults stand in for the setup screens (U-SETUP): Versus
        /// the plate knight against the Tosei samurai, the sandbox the murmillo against the retiarius, both in the Colosseum. The story and Last
        /// Stand Squad give their on-hold request, which the session refuses by name.
        /// </summary>
        public static GameRequest RequestOf(HomeAction action)
        {
            switch (action)
            {
                case HomeAction.Versus: return GameRequest.Versus("plate", "tosei", "colosseum");
                case HomeAction.Sandbox: return SandboxSetup.Open(ReadSimData).ToRequest(Environment.TickCount & 0x7fffffff);   // the content's default sandbox (tables/sandbox.json)
                case HomeAction.Tutorial: return GameRequest.Tutorial(NewcomerPath.Basics);
                case HomeAction.BattleTutorial: return GameRequest.Tutorial("battle");
                // ON HOLD (D53, D55): stubbed entry points, refused by GameSession.Begin with their reason
                // (12-25: the story's first night, in the making, where the game's story host has set its door; else refused as before)
                case HomeAction.Story: return GameModeKeys.StoryDoor?.Invoke() ?? new GameRequest { Mode = GameModeKeys.Story, Title = "Story" };
                case HomeAction.Gate: return new GameRequest { Mode = GameModeKeys.LastGate, Title = "Last Stand Squad" };
                default: return null;
            }
        }

        /// <summary>
        /// (lane B4c) Starts a run of any mode: the session takes it (Loading; a mode on hold is refused and said), the live scene is handed the
        /// request (LiveLaunch) and loaded behind the loading card, where the live watch starts it by the host's one path (its entry).
        /// Returns false when the session refused it.
        /// </summary>
        public static bool StartGame(GameRequest request)
        {
            // (a second press while the first is loading: the first goes on, and nothing is said of a failure there is not)
            if (GameSession.Current.Phase == GamePhase.Loading) return false;
            // (lane U-FACE: the face the player chose to wear goes with every run, whichever screen began it)
            if (request.FaceJson == null) request.FaceJson = FaceStore().FaceForFight();
            // the loading card's words for the modes that have no catalog card (main.js matchLoadInfo, the menuGame entries)
            // (from the live scene, the tutorial's Next, no menu stands: its words as it handed them over)
            Strings words = FindAnyObjectByType<MenuRouter>()?._strings ?? LiveLaunch.Words;
            if (words != null) LoadInfo.ForRun(request, words);
            if (!GameSession.Current.Begin(request, out string refusal))
            {
                Debug.Log("[menu] " + (request.Title ?? request.Mode) + ": " + refusal);
                var router = FindAnyObjectByType<MenuRouter>();
                if (router != null) router.ShowRefusal(request.Title ?? request.Mode, HudWords.Of(router._strings.Lang, GameModeKeys.OnHold(request.Mode) ? "fail.parked" : "fail.start"));
                return false;
            }
            LiveLaunch.Request(request);
            FindAnyObjectByType<MenuRouter>()?.ShowLoading(request.Title ?? request.Mode, request.Kicker, request.Line);
            SceneManager.LoadSceneAsync(LiveLaunch.LiveScene);
            return true;
        }

        private VisualElement _overlay;

        /// <summary>The loading card over the menu while the live scene loads (the live scene's own card takes over there, LiveGameFlow).</summary>
        private void ShowLoading(string title, string kicker = null, string line = null)
        {
            string about = (string.IsNullOrEmpty(kicker) ? "" : kicker + "\n") + (string.IsNullOrEmpty(line) ? "" : line + "\n");
            Overlay(title, about + _strings.T("load.loading") + "…", false);
        }

        private void SetLang(Lang lang)
        {
            PlayerPrefs.SetString(LangChoice.StorageKey, LangChoice.ToStored(lang));
            PlayerPrefs.Save();
            _strings.SetLang(lang);
        }

        /// <summary>What the menu says as it opens again: a fight that could not go on, its title and the word's key (fail.start, fail.stopped); null: nothing.</summary>
        public static (string Title, string Word)? Notice;

        private void ShowRefusal(string title, string why) => Overlay(title, why, true);

        private void Overlay(string title, string line, bool dismissable)
        {
            if (document == null) return;
            _overlay?.RemoveFromHierarchy();
            _overlay = new VisualElement { name = dismissable ? "refusal" : "loading", pickingMode = PickingMode.Position }.Pad(PadMarks.Modal);
            _overlay.StretchToParentSize();
            _overlay.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, dismissable ? 0.85f : 1f);
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.alignItems = Align.Center;
            var head = new Label(title) { name = "overlay-title" };
            head.style.fontSize = 30;
            head.style.color = new Color(0.93f, 0.86f, 0.7f);
            var text = new Label(line) { name = "overlay-line" };
            text.style.fontSize = 15;
            text.style.color = new Color(0.75f, 0.72f, 0.66f);
            VisualElement on = _overlay;
            if (dismissable) _overlay.Add(on = Plate());
            head.style.whiteSpace = text.style.whiteSpace = WhiteSpace.Normal;
            head.style.unityTextAlign = text.style.unityTextAlign = TextAnchor.MiddleCenter;
            on.Add(head);
            if (!string.IsNullOrEmpty(line)) on.Add(text);
            if (dismissable)
            {
                _overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == _overlay) CloseOverlay(); });
                var shut = new Button(CloseOverlay) { name = "overlay-close", text = _strings.T("cards.close") };
                SideButtonLook(shut);
                shut.style.marginTop = 18;
                shut.style.minWidth = 200;
                on.Add(shut.Pad(PadMarks.Back));
            }
            document.rootVisualElement.Add(_overlay);
        }

        /// <summary>The box a question or a refusal stands in, over the darkened screen: nothing behind it is read through its words.</summary>
        private static VisualElement Plate()
        {
            var plate = new VisualElement { name = "overlay-plate" };
            IStyle s = plate.style;
            s.backgroundColor = new Color(0.075f, 0.066f, 0.055f, 1f);
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = new Color(0.72f, 0.58f, 0.32f, 0.55f);
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.paddingTop = 30;
            s.paddingBottom = 28;
            s.paddingLeft = s.paddingRight = 44;
            s.minWidth = 420;
            s.maxWidth = Length.Percent(90);
            s.alignItems = Align.Center;
            return plate;
        }

        private void CloseOverlay()
        {
            _overlay?.RemoveFromHierarchy();
            _overlay = null;
        }

        // Leaving the game, asked once more: a button beside the settings is easily pressed.
        private void AskQuit()
        {
            Overlay(HudWords.Of(_strings.Lang, "quit.title"), "", true);
            Button stay = _overlay.Q<Button>("overlay-close");
            stay.text = HudWords.Of(_strings.Lang, "quit.no");
            var quit = new Button(() => { PlayerPrefs.Save(); Quit(); }) { name = "quit-yes", text = HudWords.Of(_strings.Lang, "quit.yes") };
            SideButtonLook(quit);
            quit.style.marginTop = 18;
            quit.style.minWidth = 200;
            stay.style.marginTop = 8;
            stay.parent.Insert(stay.parent.IndexOf(stay), quit.Pad(PadMarks.First));
        }

        /// <summary>What leaves the game (the proof puts its own here, to press Quit and stay).</summary>
        public static Action Quit = Application.Quit;

        // ---- what the pad's layer asks ----

        /// <summary>The menu's whole panel, and the screen on top of the stack.</summary>
        public VisualElement Panel => document != null ? document.rootVisualElement : null;
        public VisualElement Top => _stack.Count > 0 ? _stack.Peek().Root : null;

        /// <summary>Room kept at the foot of every screen (the pad's line of buttons).</summary>
        public void KeepFoot(float height) { if (_stage != null && _stage.style.bottom != height) _stage.style.bottom = height; }

        private void OpenLevels()
        {
            // (the card opens on the first lesson not done; kept for the session once he has picked another)
            NewcomerPath path = Newcomer;
            string next = _tutorialPart ?? path.Next;
            // menu.js levels(): the war kept last opens at once (`openBranch`), else the wars are listed
            _branch ??= new BranchMemory(() => PlayerPrefs.HasKey(BranchMemory.StorageKey) ? PlayerPrefs.GetString(BranchMemory.StorageKey) : null,
                key => { if (key == null) PlayerPrefs.DeleteKey(BranchMemory.StorageKey); else PlayerPrefs.SetString(BranchMemory.StorageKey, key); });
            var levels = new LevelsScreen(levelsLayout, _strings, _catalog, _emblems, emblemSheet, _images, next, path.Done(NewcomerPath.Basics), path.Offered);
            levels.TutorialPartChanged += part => _tutorialPart = part;
            levels.Back += Back;
            // (lane B4c) the custom battle: the battle kept last (its file, custombattle.js readCustomBattle's storage), else the first visit's; its
            // setup screen (U-CB) comes later. The tutorial: its part.
            levels.CustomChosen += OpenCustomPicker;
            levels.TutorialStarted += part => StartGame(GameRequest.Tutorial(part));
            levels.WarChosen += OpenWar;
            levels.DuelChosen += OpenDuel;
            Push(levels.Root, LevelsScreen.PosterGroup, levels);
            War kept = _branch.Resolve(_catalog.Wars());
            if (kept != null) OpenWar(kept.Key);
        }

        // Deadliest Warrior (VersusScreen): two corners pick a fighter each, Fight starts the bout with those two (the dice from the clock).
        /// <summary>Opens Deadliest Warrior's fighter creator on a new man wearing <paramref name="face"/> (the face screen's "Copy to a new fighter").</summary>
        public void OpenFighterMaker(CustomFace face) => OpenVersus(face);

        private void OpenVersus(CustomFace wear = null)
        {
            string data = Path.Combine(Application.dataPath, "Hacs", "Sim", "Data");
            VersusFighters fighters = VersusFighters.Load(name => File.ReadAllText(Path.Combine(data, name)));
            MyFighters mine = fighters.Saves(ReadSaved, WriteSaved);
            var screen = new VersusScreen(_strings, fighters, Environment.TickCount, mine, Sheets(), stage: VersusStage.Kept, kits: fighters.Kits, creator: fighters.Creator(mine));
            screen.KeptFace = () => { CustomFaceStore faces = FaceStore(); return faces.Worn ? faces.Load() : null; };   // a made man starts in the face the player wears
            screen.EditFace = EditFace;
            screen.Back += Back;
            screen.Fought += (red, blue) =>
            {
                GameRequest request = screen.Stage.Request(fighters, red, blue, Environment.TickCount & 0x7fffffff);
                Hacs.Prefs.BattleSky.PickWeather(request.Place, screen.Stage.WeatherAsked);
                Hacs.Prefs.BattleSky.Pick(request.Place, screen.Stage.HourAsked);
                if (StartGame(request)) VersusStage.ReturnPending = true;
            };
            Push(screen.Root, HomeScreen.PosterGroup, screen);
            if (wear != null) screen.MakeFighterWith(wear);
        }

        // The rosters' data, made once from the sim's data files the first time a roster page opens (the content takes a moment to make).
        private MenuRosters _rosters;
        private PortraitSheets _portraitSheets;

        private PortraitSheets Sheets() =>
            _portraitSheets ??= new PortraitSheets(portraitIndex != null ? PortraitIndex.FromJson(portraitIndex.text, portraitSets != null ? portraitSetsIndex?.text : null, weaponPictures != null ? weaponPicturesIndex?.text : null) : null,
                portraitSmall, portraitCard, portraitSets, weaponPictures);

        /// <summary>The sim's data folder: Assets/Hacs/Sim/Data in the editor, HACS_Data/Hacs/Sim/Data in a player (as the live host's data, CSharpSim.DataDir).</summary>
        private static string SimDataDir => System.IO.Path.Combine(Application.dataPath, "Hacs", "Sim", "Data");

        // menu.js: the rosters' home links (rosterview.js). Each page lists its roster's cards; the Test button of an entry's pop-up starts the bench (game.testBench).
        private void OpenRoster(RosterKind kind)
        {
            if (rostersLayout == null || rosterNotes == null)
            {
                Debug.LogError("[menu] the roster pages are not wired in the menu scene: rebuild it (Hacs > Build the menu scene)");
                return;
            }
            try
            {
                string dir = SimDataDir;
                _rosters ??= MenuRosters.Load(name => System.IO.File.ReadAllText(System.IO.Path.Combine(dir, name)), rosterNotes.text);
                var screen = new RostersScreen(rostersLayout, _strings, _rosters, kind, Sheets());
                screen.Back += Back;
                screen.TestChosen += id => StartGame(GameRequest.Bench(id));
                Push(screen.Root, HomeScreen.PosterGroup, screen);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowRefusal(_strings.T(kind == RosterKind.Armour ? "roster.armour.title" : kind == RosterKind.Weapons ? "roster.weapons.title" : "roster.units.title"),
                    HudWords.Of(_strings.Lang, "fail.open"));
            }
        }

        private static string ReadSimData(string name) => System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Hacs", "Sim", "Data", name));

        private static SandboxSetup _sandbox;   // the sandbox's choices, kept for the session (static: the menu scene is loaded afresh after each run) (made from the sim's data the first time it is opened)

        // The sandbox's setup (U-SB): the place, the men of each side, Mounted, Stand still, who plays; Fight starts the sandbox with them.
        private void OpenSandbox()
        {
            _sandbox ??= SandboxSetup.Open(ReadSimData);
            // (the fighter builder and My fighters: the Deadliest Warrior creator and the one store of fighters kept, as the web's sandbox builder has them)
            VersusFighters fighters = VersusFighters.Load(ReadSimData);
            MyFighters mine = fighters.Saves(ReadSaved, WriteSaved);
            var screen = new SandboxScreen(sandboxLayout, _strings, _sandbox, fighters, mine, fighters.Creator(mine), Sheets());
            screen.KeptFace = () => { CustomFaceStore faces = FaceStore(); return faces.Worn ? faces.Load() : null; };
            screen.EditFace = EditFace;
            screen.Back += Back;
            screen.Fight += request => StartGame(request);
            Push(screen.Root, HomeScreen.PosterGroup, screen);
        }

        // The settings the Unity menu has (SettingsScreen): the language and the reduced motion; each is stored and takes effect at once.
        private void OpenSettings()
        {
            var screen = new SettingsScreen(settingsLayout, _strings, _motion, OsMotion.Reduced(), setting => DisplaySettings.Read(new PlayerPrefsStore(), setting, Motion.IsReduced(_motion, OsMotion.Reduced())));
            screen.Back += Back;
            screen.DisplayPicked += (setting, value) => { KeepDisplay(setting, value); };
            screen.BenchChosen += () => StartGame(GameRequest.Bench(BenchUnit));
            screen.FaceChosen += () => { if (FaceRequested != null) FaceRequested(this); else Debug.Log("[menu] the face customiser is not in this build"); };
            screen.LangPicked += SetLang;
            screen.MotionPicked += motion =>
            {
                _motion = motion;
                PlayerPrefs.SetInt(MotionKey, (int)motion);
                Backdrop.SetReduced(Motion.IsReduced(_motion, OsMotion.Reduced()));
            };
            Push(screen.Root, HomeScreen.PosterGroup, screen);
        }

        // A picture or controls choice kept, and the two the picture reads at once handed on.
        private static void KeepDisplay(DisplaySetting setting, string value)
        {
            DisplaySettings.Write(new PlayerPrefsStore(), setting, value);
            // (auto chosen anew measures from the beginning)
            if (setting == DisplaySettings.Quality && value == "auto") PlayerPrefs.DeleteKey(PrefKeys.QualityAuto);
            PlayerPrefs.Save();
            Comfort.Take(setting.PrefKey, value);
        }

        // The stories side by side. A dark one asks for the screen's brightness once, before its first night.
        private void OpenStories()
        {
            var screen = new StoriesScreen(_strings, StoryShelf.Cards());
            screen.Back += Back;
            screen.Chosen += (story, anew) =>
            {
                void Begin() => StartGame(StoryShelf.Begin(story.Id, anew));
                if (!story.Dark || PlayerPrefs.GetString(PrefKeys.BrightnessAsked, "") == "1") { Begin(); return; }
                var asked = new BrightnessScreen(_strings, DisplaySettings.Read(new PlayerPrefsStore(), DisplaySettings.Brightness), step => KeepDisplay(DisplaySettings.Brightness, step), Back, () =>
                {
                    PlayerPrefs.SetString(PrefKeys.BrightnessAsked, "1");
                    PlayerPrefs.Save();
                    Begin();
                });
                Push(asked.Root, HomeScreen.PosterGroup, asked, ownGround: true);
            };
            Push(screen.Root, HomeScreen.PosterGroup, screen);
        }

        // A war's own screen (menu.js branchScreen): its battles. Pressing the war keeps it (keepBranch(key)), Back forgets it (keepBranch(null)) and shows the wars.
        private void OpenWar(string key)
        {
            War war = null;
            foreach (War each in _catalog.Wars()) if (each.Key == key) war = each;
            if (war == null) return;
            _branch.Keep(key);
            var screen = new WarScreen(warLayout, _strings, _catalog, war, _images, Newcomer.Offered);
            screen.Back += () => { _branch.Keep(null); Back(); };
            screen.BattleChosen += battle => OpenBattle(screen, battle);
            screen.SetupChosen += battle => OpenBattleSetup(battle);
            Push(screen.Root, LevelsScreen.PosterGroup, screen);
        }

        // game.level(key): a battle with a duel's card goes to its start screen; every other battle card is fought live (lane B4c: its entry,
        // the host's one path), the red side's general played until the setup screen (U-SETUP) picks the side.
        private void OpenBattle(WarScreen screen, string key)
        {
            if (BattleRoutes.For(key) == BattleRoute.LiveDuel) { OpenDuel(key); return; }
            GameRequest request = GameRequest.Battle(key);
            if (_catalog.Battles.TryGetValue(key, out Battle battle))
            {
                request.Title = _strings.Name(battle.Title);
                LoadInfo.ForBattle(request, battle, _strings);   // the loading card's place and date and blurb (levelLoadInfo)
            }
            AskSide(request, null, TryBriefs(() => Desk.Battle(key)));
        }

        // The two sides' lead, faction and men of a setup, for the side pick (main.js labelSides); null when the setup cannot be made (the pick then shows the buttons alone).
        private static SideBrief[] TryBriefs(Func<MusterSheet> sheet)
        {
            try { return BriefsOf(sheet()); }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        private static SideBrief[] BriefsOf(MusterSheet sheet) => sheet == null ? null : new[] { sheet.Brief("red"), sheet.Brief("blue") };

        // A side's line on its button, as the page writes it: the faction, then how many men where there are several (fight.fighters).
        private string BriefLine(SideBrief brief)
        {
            var parts = new List<string>();
            if (brief.Faction.Length > 0) parts.Add(_strings.Name(brief.Faction));
            if (brief.Count > 1) parts.Add(_strings.T("fight.fighters", new Dictionary<string, string> { ["n"] = brief.Count.ToString() }));
            return string.Join(" · ", parts);
        }

        // main.js askSide: before a battle card starts, Play red / Play blue / Just watch; the answer is the request's PlayAs (the side the player controls, or none).
        // The side pick's buttons in the menu's own dress: dark ground, a thin gold rule, warm text.
        private static void SideButtonLook(Button button)
        {
            button.style.backgroundColor = new Color(0.09f, 0.08f, 0.065f, 0.95f);
            button.style.color = new Color(0.93f, 0.86f, 0.7f);
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.72f, 0.58f, 0.32f, 0.8f);
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopLeftRadius = button.style.borderTopRightRadius = button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 2;
            button.style.paddingTop = button.style.paddingBottom = 10;
            button.style.paddingLeft = button.style.paddingRight = 18;
        }

        private void AskSide(GameRequest request, Func<SideChoice, GameRequest> build = null, SideBrief[] briefs = null)
        {
            if (document == null) { StartGame(request); return; }
            _overlay?.RemoveFromHierarchy();
            _overlay = new VisualElement { name = "side-pick", pickingMode = PickingMode.Position }.Pad(PadMarks.Modal);
            _overlay.StretchToParentSize();
            _overlay.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 0.9f);
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.alignItems = Align.Center;
            var head = new Label(request.Title ?? "") { name = "overlay-title" };
            head.style.fontSize = 30;
            head.style.color = new Color(0.93f, 0.86f, 0.7f);
            var line = new Label(_strings.T("fight.pickSide")) { name = "overlay-line" };
            line.style.fontSize = 15;
            line.style.color = new Color(0.75f, 0.72f, 0.66f);
            line.style.marginBottom = 14;
            _overlay.Add(head);
            _overlay.Add(line);
            if (briefs != null && (briefs[0]?.Count > 1 || briefs[1]?.Count > 1))
            {
                var lead = new Label(HudWords.Of(_strings.Lang, "side.lead")) { name = "side-lead" };
                lead.style.fontSize = 14;
                lead.style.color = line.style.color;
                lead.style.marginTop = -8;
                lead.style.marginBottom = 14;
                _overlay.Add(lead);
            }
            // the two armies face to face, each in its colour; to watch is the smaller thing under them
            var armies = new VisualElement { name = "side-armies" };
            armies.style.flexDirection = FlexDirection.Row;
            armies.style.flexWrap = Wrap.Wrap;
            armies.style.justifyContent = Justify.Center;
            _overlay.Add(armies);
            // (a battle offered to a newcomer is offered on its good side)
            _firstSide = request.Mode == GameModeKeys.Battle && request.Key == Newcomer.Offered ? SideChoice.Blue : SideChoice.Red;
            foreach (SideChoice choice in SidePick.Choices)
            {
                SideChoice picked = choice;
                bool watch = choice == SideChoice.Watch;
                var button = new Button(() =>
                {
                    _overlay?.RemoveFromHierarchy();
                    _overlay = null;
                    StartGame(build != null ? build(picked) : SidePick.Apply(request, picked));
                }) { name = "side-" + choice.ToString().ToLowerInvariant() };
                SideButtonLook(button);
                button.style.marginTop = 6;
                if (watch)
                {
                    button.text = _strings.T(SidePick.WordKey(choice));
                    button.style.fontSize = 16;
                    button.style.minWidth = 220;
                    _overlay.Add(button);
                    continue;
                }
                ArmyCard(button, choice, briefs != null ? briefs[choice == SideChoice.Red ? 0 : 1] : null);
                armies.Add(button);
            }
            var cancel = new Button(CloseOverlay) { name = "side-cancel", text = SetupWords.Of(_strings, "back") }.Pad(PadMarks.Back);
            cancel.style.marginTop = 14;
            SideButtonLook(cancel);
            cancel.style.minWidth = 120;
            _overlay.Add(cancel);
            document.rootVisualElement.Add(_overlay);
        }

        private SideChoice _firstSide;

        /// <summary>A battle offered to a newcomer, on its good side, with its card's words.</summary>
        public static GameRequest OfferedBattle(string key, MenuCatalog catalog, Strings strings)
        {
            GameRequest request = GameRequest.Battle(key);
            if (catalog != null && strings != null && catalog.Battles.TryGetValue(key, out Battle battle))
            {
                request.Title = strings.Name(battle.Title);
                LoadInfo.ForBattle(request, battle, strings);
            }
            return SidePick.Apply(request, SideChoice.Blue);
        }

        // One side's card: its emblem, "Play red", who leads it, his faction and its men (main.js labelSides).
        private void ArmyCard(Button card, SideChoice choice, SideBrief brief)
        {
            Color colour = choice == SideChoice.Red ? new Color(0.85f, 0.33f, 0.28f) : new Color(0.36f, 0.56f, 0.9f);
            card.style.width = 300;
            card.style.minHeight = 170;
            card.style.marginLeft = card.style.marginRight = 8;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.style.borderTopWidth = 4;
            card.style.borderTopColor = colour;
            if (choice == _firstSide) card.Pad(PadMarks.First);
            VisualElement emblem = brief != null && brief.People.Length > 0 ? EmblemMarks.Make(brief.People, null, 52f) : null;
            if (emblem != null) { emblem.style.marginRight = 0; emblem.style.marginBottom = 8; card.Add(emblem); }
            void Say(string text, float size, Color tint, bool bold)
            {
                if (string.IsNullOrEmpty(text)) return;
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.style.fontSize = size;
                label.style.color = tint;
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
                card.Add(label);
            }
            Say(_strings.T(SidePick.WordKey(choice)), 15, colour, true);
            if (brief == null || brief.Count == 0) return;
            Say(_strings.Name(brief.Lead), 21, new Color(0.93f, 0.86f, 0.7f), false);
            Say(BriefLine(brief), 14, new Color(0.75f, 0.72f, 0.66f), false);
        }

        // ---- The battle setup and the custom battle (slices S3, S4) -------------------------------------------------------------------------------

        private SetupDesk _desk;

        // The setup content, made at the first need from the sim's data files (the editor's project folder; a player's copy under its data folder).
        private SetupDesk Desk => _desk ??= SetupDesk.Open(name => File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Sim", "Data", name)));

        // The saved sides and fighters (SavedSetupStore) and the custom battle kept last (LastCustomBattle) live in PlayerPrefs, handed in as text.
        private static string ReadSaved() => PlayerPrefs.GetString(SavedSetupStore.StorageKey, "");

        private static void WriteSaved(string text)
        {
            PlayerPrefs.SetString(SavedSetupStore.StorageKey, text);
            PlayerPrefs.Save();
        }

        private static readonly LastCustomBattle LastCustom = new LastCustomBattle(
            () => PlayerPrefs.GetString(LastCustomBattle.StorageKey, ""),
            text => { PlayerPrefs.SetString(LastCustomBattle.StorageKey, text); PlayerPrefs.Save(); });

        // A battle card's setup: the floor from above, the armies as the card has them, to be changed; Fight starts the battle with the men as put.
        private void OpenBattleSetup(string key)
        {
            try
            {
                string title = _catalog.Battles.TryGetValue(key, out Battle battle) ? _strings.Name(battle.Title) : key;
                MusterSheet sheet = Desk.Battle(key);
                ShowSetup(new BattleSetupScreen(sheet, _strings, title, Desk.SideSavesFor(sheet, ReadSaved, WriteSaved), Sheets()), title);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowRefusal(_catalog.Battles.TryGetValue(key, out Battle card) ? _strings.Name(card.Title) : key, HudWords.Of(_strings.Lang, "fail.open"));
            }
        }

        // The custom battle (a new entry beside the battle cards): ground and factions are picked, then the same setup screen is shown on them.
        private void OpenCustomPicker()
        {
            try
            {
                var picker = new CustomPickerScreen(Desk, _strings, LastCustom.Exists, _images, LastCustom.Read(), json => LastCustom.Keep(json));
                picker.Back += Back;
                picker.LastChosen += () =>
                {
                    MusterSheet last = Desk.CustomFromFile(LastCustom.Read());
                    if (last == null) { ShowRefusal(SetupWords.Of(_strings, "custom"), SetupWords.Of(_strings, "failed")); return; }
                    ShowSetup(new BattleSetupScreen(last, _strings, SetupWords.Of(_strings, "custom"), Desk.SideSavesFor(last, ReadSaved, WriteSaved), Sheets()), SetupWords.Of(_strings, "custom"));
                };
                picker.FightAsIs += sheet =>
                {
                    int seed = Environment.TickCount & 0xFFFFF;
                    GameRequest request = sheet.Request(seed);
                    request.Title = SetupWords.Of(_strings, "custom");
                    LoadInfo.ForCustom(request, sheet.PlaceName, sheet.Blurb, _strings);
                    // the same side pick as a battle card's; the sheet takes the answer first (the file's lead follows the side played), and the fight is kept for the next visit
                    AskSide(request, choice =>
                    {
                        sheet.PlayAs = SidePick.PlayAs(choice);
                        LastCustom.Keep(sheet.Save());
                        GameRequest asked = sheet.Request(seed);
                        asked.Title = request.Title;
                        asked.Kicker = request.Kicker;
                        asked.Line = request.Line;
                        return asked;
                    }, BriefsOf(sheet));
                };
                picker.Chosen += sheet =>
                {
                    try
                    {
                        ShowSetup(new BattleSetupScreen(sheet, _strings, SetupWords.Of(_strings, "custom"), Desk.SideSavesFor(sheet, ReadSaved, WriteSaved), Sheets()), SetupWords.Of(_strings, "custom"));
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        ShowRefusal(SetupWords.Of(_strings, "custom"), HudWords.Of(_strings.Lang, "fail.open"));
                    }
                };
                Push(picker.Root, LevelsScreen.PosterGroup, picker);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowRefusal(SetupWords.Of(_strings, "custom"), HudWords.Of(_strings.Lang, "fail.open"));
            }
        }

        // The setup's fighter editor: the creator's panel over the desk's own fighters.
        private VersusCreatorPanel SetupEditor()
        {
            VersusFighters fighters = Desk.Fighters;
            VersusPicker peoples = VersusPicker.Of(fighters);
            return new VersusCreatorPanel(_strings, fighters, fighters.Creator(fighters.Saves(ReadSaved, WriteSaved)))
            {
                ArmourOf = peoples.ArmourOf, Portraits = Sheets(), Peoples = peoples, FactionColour = key => peoples.Faction(key)?.Colour,
            };
        }

        private void ShowSetup(BattleSetupScreen screen, string title)
        {
            screen.MakeEditor = SetupEditor;
            screen.EditFace = EditFace;
            screen.Back += Back;
            screen.Fight += sheet =>
            {
                GameRequest request = sheet.Request(Environment.TickCount & 0xFFFFF);
                if (sheet.IsCustom) LastCustom.Keep(sheet.Save()); // the custom battle is remembered for the next visit (custombattle.js writeCustomBattle)
                request.Title = title;
                if (sheet.IsCustom) LoadInfo.ForCustom(request, sheet.PlaceName, sheet.Blurb, _strings);
                else if (_catalog.Battles.TryGetValue(sheet.Title, out Battle card)) LoadInfo.ForBattle(request, card, _strings);
                StartGame(request);
            };
            Push(screen.Root, LevelsScreen.PosterGroup, screen);
        }

        // A duel's start screen (slice LS5): who plays, then Start hands the duel to the live scene.
        private void OpenDuel(string key)
        {
            Duel duel = Duels.Find(key);
            if (duel == null || !duel.Live) return;
            var screen = new DuelScreen(duelLayout, _strings, duel);
            screen.Back += Back;
            screen.Started += (chosen, playAs) => StartDuel(chosen, playAs);
            Push(screen.Root, LevelsScreen.PosterGroup);
        }

        /// <summary>Starts a duel in the live game: the request is left for the live scene, which is loaded (slice LS5).</summary>
        public static void StartDuel(string key, int playAs)
        {
            Duel duel = Duels.Find(key);
            if (duel == null || !duel.Live) return;
            StartGame(GameRequest.OfDuel(duel, playAs));
        }

        /// <summary>
        /// (mac/phone-controls) On a phone the menu is drawn at the web's CSS pixels, as the HUD is (HudPanelScale.WebScale): its device pixels over
        /// round(dpi / 160), an iPhone 16 Pro's 1179 by 2556 being 393 by 852, where the breakpoints' narrow layout takes over. At the panel's scale 1
        /// a phone drew the desk's menu a third of its size. Off a phone it is left as it is (ConstantPixelSize at 1).
        /// </summary>
        private static void PhoneScale(PanelSettings settings)
        {
            if (settings == null || !Application.isMobilePlatform) return;
            float dpi = Screen.dpi;
            settings.scale = dpi > 0f ? Mathf.Clamp(Mathf.Round(dpi / 160f), 1f, 4f) : 3f;
        }

        private static void SetBreakpoints(VisualElement root, float width, float height)
        {
            root.EnableInClassList("narrow", Breakpoints.Narrow(width, height));
            root.EnableInClassList("short", Breakpoints.Short(width, height));
            root.EnableInClassList("very-short", Breakpoints.VeryShort(width, height));
        }
    }
}
