using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Game.Tutorial;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Hacs.Player.Tutorial
{
    /// <summary>
    /// The tutorial's guidance on screen (slice S10, D61): a UI Toolkit card over the live game, for the run of a tutorial mode. It reads the card the bout's
    /// host publishes (<see cref="TutorialLink"/> on the sim's data: the step's words in both languages and hands, its place among the steps, the finish,
    /// the battle's mistake) and shows the step's title and instruction, a progress bar with its count, a Skip button (Next once the step is done), and at
    /// the end a done card (Again: the part run afresh; Next: the battle after the basics, a first battle after that; Back to menu). Each lesson finished is kept
    /// (NewcomerPath), which moves the Levels screen's card on to the next. A Skip tutorial button is on screen all through, and a battle mistake offers
    /// Try again (the host's: the fire held again, or the part begun again at the fire step for a late volley). The card is made when the live scene loads for a tutorial run (a hook on <see cref="SceneManager.sceneLoaded"/>, as
    /// <see cref="LiveGameFlow"/>'s: no scene is edited); only its buttons take the pointer, so the game's own controls are untouched. The ground's guides
    /// (rings, arrows) are the viewer's.
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        // The card's few words are HudWords' (en, zh); the step's own are the tutorial's.

        private static readonly Regex Icon = new Regex(@"\{icon:[^}]*\}\s?", RegexOptions.Compiled);

        private UIDocument _document;
        private PanelSettings _settings;
        private VisualElement _card, _finish, _bar;
        private Label _title, _body, _count, _mistakeTitle, _mistakeBody;
        private Label _padSkip;
        private VisualElement _mistake;
        private Button _skip, _dismiss, _skipAll, _again, _next;
        private TutorialView _shown;
        // (_didOne: a step was really done; a lesson only skipped through is not called training complete)
        private bool _kept, _didOne;
        private Lang _lang;
        private bool _touch, _phone;
        private Vector2 _fitted;
        private string _fittedTo;
        private VisualElement _head;

        /// <summary>The overlay of the run under way, null with none.</summary>
        public static TutorialOverlay Running { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != LiveLaunch.LiveScene || Running != null) return;
            GameRequest request = GameSession.Current.Request;
            if (request == null || request.Mode != GameModeKeys.Tutorial) return;
            new GameObject("Anatomical Warfare tutorial card").AddComponent<TutorialOverlay>();
        }

        private void Awake()
        {
            Running = this;
            PadDevice.Changed += PadChanged;
            _lang = LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString());
            _touch = LiveTouch.Wanted;
            // (on a phone at the size of the fight's other screens: a desk's card shrunk onto it had buttons of half a finger, one of them under the island)
            _phone = HudPanelScale.Phone;
            if (_phone) _settings = HudPanelScale.Load(gameObject);
            else
            {
                _settings = ScriptableObject.CreateInstance<PanelSettings>();
                _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _settings.referenceResolution = new Vector2Int(1280, 720);
                _settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _settings.match = 0.5f;
            }
            _settings.sortingOrder = 50;
            CjkFonts.Install(_settings);
            _document = gameObject.AddComponent<UIDocument>();
            _document.panelSettings = _settings;
            Build(_document.rootVisualElement);
            gameObject.AddComponent<Hacs.Viewer.Guides.TutorialGuides>(); // the ground's guides (mac/tutorial-guides)
        }

        /// <summary>The card a pad works now: the finish, or a mistake held; null: none (a step is skipped from the pause).</summary>
        public VisualElement PadPanel => _finish == null ? null : _finish.style.display == DisplayStyle.Flex ? _finish : _card.style.display == DisplayStyle.Flex && _mistake.style.display == DisplayStyle.Flex ? _mistake : null;

        private void PadChanged() => _shown = null;

        private void OnDestroy()
        {
            PadDevice.Changed -= PadChanged;
            if (Running == this) Running = null;
            if (_settings != null) Destroy(_settings);
        }

        private string Say(string key) => HudWords.Of(_lang, key);

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.TutorialOverlay.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            FrameBytes.Mark("between the parts");
            Step();
            FrameBytes.Mark("tutorial card");
        }

        private void Step()
        {
            GameSession session = GameSession.Current;
            TutorialView view = session.Phase == GamePhase.Playing || session.Phase == GamePhase.Ended ? Link()?.Current : null;
            // (away while a screen of the battle's own is open: the pause has a Skip of its own, and on a phone this card's lay on its Resume; there also the wheel and the list of what
            // happened stand where the card does)
            BattleHud hud = BattleHud.Running;
            bool away = hud != null && (hud.PauseOpen || hud.EndOpen || _phone && (hud.LogOpen || hud.WheelOpen));
            _card.style.display = view == null || view.Finished || away ? DisplayStyle.None : DisplayStyle.Flex;
            _skipAll.style.display = view == null || view.Finished || away || PadDevice.Using ? DisplayStyle.None : DisplayStyle.Flex;
            _finish.style.display = view != null && view.Finished ? DisplayStyle.Flex : DisplayStyle.None;
            if (view != null && !view.Finished) { if (_phone) Stand(); else KeepAboveBars(); }
            // (the language may be changed in the pause)
            Lang lang = Hacs.Viewer.Showcase.LiveTouch.Language();
            if (lang != _lang) { _lang = lang; _shown = null; }
            if (view == null || ReferenceEquals(view, _shown)) return;
            _shown = view; // (a view is a new object with each change; the serial restarts with a new part's guide, so it is not compared)
            Show(view);
        }

        // On a phone the card stands under the bar and the arms' cards, on its side between the thumbs' controls, inside the safe area.
        private void Stand()
        {
            Rect whole = _document.rootVisualElement.layout;
            var size = new Vector2(whole.width, whole.height);
            string scheme = LiveTouch.SchemeNow;
            if (!(size.x > 0) || size == _fitted && scheme == _fittedTo) return;
            _fitted = size;
            _fittedTo = scheme;
            TouchLayout.Insets safe = LiveTouch.SafeOverride ?? TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), size);
            bool side = size.y <= 480f;
            float left = safe.Left + 12f, top = safe.Top + (side ? 64f : 136f), right = Mathf.Min(size.x - safe.Right - 12f, left + (side ? 448f : 520f));
            // (no wider than leaves free what a step may ask for: the sidearm and the horse upright, the special action on its side)
            foreach (KeyValuePair<TouchPart, Rect> part in TouchLayout.Place(size.x, size.y, safe, scheme == TouchControls.Buttons))
                if ((part.Key == TouchPart.Swap || part.Key == TouchPart.Horse || part.Key == TouchPart.Action || part.Key == TouchPart.Jump) && part.Value.yMin < top + (side ? 112f : 170f) && part.Value.yMax > top)
                    right = Mathf.Min(right, part.Value.xMin - 6f);
            // (upright the title has a line of its own)
            if (side) _head.Add(_title); else _card.Insert(1, _title);
            _title.style.marginLeft = side ? 12 : 0;
            _title.style.flexGrow = side ? 1 : 0;
            _card.style.bottom = StyleKeyword.Auto;
            _card.style.marginLeft = 0;
            _card.style.width = Mathf.Max(232f, right - left);
            _card.style.left = left;
            _card.style.top = top;
        }

        private const float CardBottom = 24f, CardWidth = 640f;
        private readonly List<Rect> _zones = new List<Rect>();

        /// <summary>
        /// The card stands above the HUD's bars along the bottom (the battle's orders and the buttons under them, <see cref="HudKeepOut"/>'s zones at least a fifth
        /// of the screen wide in its lower third, under the card's width): over them it hid the orders the battle part's steps ask for.
        /// </summary>
        private void KeepAboveBars()
        {
            VisualElement root = _document.rootVisualElement;
            Rect whole = root.worldBound;
            if (!(whole.width > 0) || !(whole.height > 0)) return;
            HudKeepOut.Collect(_zones);
            float half = CardWidth / 2f / whole.width, top = 1f;
            foreach (Rect z in _zones)
                if (z.width >= 0.2f && z.y > 0.67f && z.xMin < 0.5f + half && z.xMax > 0.5f - half) top = Mathf.Min(top, z.y);
            float bottom = top < 1f ? Mathf.Max(CardBottom, (1f - top) * whole.height + 8f) : CardBottom;
            if (Mathf.Abs(_card.resolvedStyle.bottom - bottom) > 0.5f) _card.style.bottom = bottom;
        }

        /// <summary>The sim's data's card link (the data is made by the run's start; read here only once the run is playing).</summary>
        private static TutorialLink Link() => CSharpSim.Data.Tutorial;

        private void Build(VisualElement root)
        {
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;
            var gold = new Color(0.847f, 0.698f, 0.369f);
            var ink = new Color(0.925f, 0.898f, 0.827f);

            // The step's card: along the bottom, over the fight.
            _card = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(_card, bottom: CardBottom, width: CardWidth);
            Plate(_card, gold);
            _count = Text(new Label(), 13, new Color(0.72f, 0.69f, 0.61f), false);
            _title = Text(new Label(), 22, gold, true);
            _body = Text(new Label(), 16, ink, false);
            _body.enableRichText = true;
            _body.style.whiteSpace = WhiteSpace.Normal;
            _card.Add(_count);
            _card.Add(_title);
            _card.Add(_body);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.height = 4;
            track.style.marginTop = 10;
            track.style.backgroundColor = new Color(0.925f, 0.898f, 0.827f, 0.14f);
            _bar = new VisualElement { pickingMode = PickingMode.Ignore };
            _bar.style.height = 4;
            _bar.style.backgroundColor = gold;
            track.Add(_bar);
            _card.Add(track);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.FlexEnd;
            row.style.marginTop = 10;
            _skip = Pill(new Button(() => Link()?.RequestSkip()), gold);
            row.Add(_skip);
            _padSkip = Text(new Label { name = "tutorial-pad-skip" }, 14, new Color(0.72f, 0.69f, 0.61f), false);
            row.Add(_padSkip);
            _card.Add(row);
            _mistake = new VisualElement { name = "tutorial-mistake", pickingMode = PickingMode.Ignore };
            _mistake.style.display = DisplayStyle.None;
            _mistake.style.marginTop = 10;
            _mistakeTitle = Text(new Label(), 18, new Color(0.84f, 0.27f, 0.18f), true);
            _mistakeBody = Text(new Label(), 15, ink, false);
            _mistakeBody.enableRichText = true;
            _mistakeBody.style.whiteSpace = WhiteSpace.Normal;
            _dismiss = Pill(new Button(() => Link()?.RequestRetry()), gold);
            _dismiss.name = "tutorial-retry";
            _dismiss.Pad(PadMarks.First);
            _dismiss.style.alignSelf = Align.FlexEnd;
            _mistake.Add(_mistakeTitle);
            _mistake.Add(_mistakeBody);
            _mistake.Add(_dismiss);
            _card.Add(_mistake);
            root.Add(_card);

            // Out of the tutorial to the menu at any moment (the page's tutorial-skip): in the corner, always there while a part is on.
            _skipAll = Pill(new Button(SkipTutorial) { name = "tutorial-skip-all" }, gold);
            _skipAll.style.position = Position.Absolute;
            _skipAll.style.top = 16;
            _skipAll.style.right = 16;
            root.Add(_skipAll);
            if (_phone)
            {
                // (the way out beside Skip, at the card's top: the corner is the battle screen's, and lower down are the thumbs' controls)
                _skipAll.style.position = Position.Relative;
                _skipAll.style.top = _skipAll.style.right = 0;
                _skipAll.style.marginLeft = 8;
                row.Add(_skipAll);
                row.Remove(_padSkip);
                _card.Add(_padSkip);
                // (and the title beside them: on its side the card has to end over the thumbs' controls, which its steps ask for)
                _title.style.flexShrink = 1;
                _title.style.flexGrow = 1;
                _title.style.marginLeft = 12;
                _title.style.whiteSpace = WhiteSpace.Normal;
                row.Add(_title);
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.FlexStart;
                row.style.marginTop = 0;
                row.style.marginBottom = 4;
                _card.Insert(0, row);
                _head = row;
                _card.style.paddingTop = _card.style.paddingBottom = 8;
                _card.style.paddingLeft = _card.style.paddingRight = 10;
                track.style.marginTop = 5;
                track.style.height = _bar.style.height = 3;
                foreach (Button each in new[] { _skip, _skipAll }) each.style.paddingLeft = each.style.paddingRight = 12;
                foreach (Button each in new[] { _skip, _skipAll, _dismiss }) each.style.minHeight = 44;
                _title.style.fontSize = 16;
                _body.style.fontSize = 13;
            }

            // The done card: over the middle, the one way on.
            _finish = new VisualElement { name = "tutorial-finish", pickingMode = PickingMode.Position };
            _finish.style.position = Position.Absolute;
            _finish.style.left = _finish.style.right = _finish.style.top = _finish.style.bottom = 0;
            _finish.style.alignItems = Align.Center;
            _finish.style.justifyContent = Justify.Center;
            _finish.style.backgroundColor = new Color(0.047f, 0.043f, 0.035f, 0.82f);
            _finish.style.display = DisplayStyle.None;
            var plate = new VisualElement { name = "finish-plate" };
            Plate(plate, gold);
            plate.style.width = 520;
            plate.style.maxWidth = Length.Percent(94);
            plate.style.alignItems = Align.Center;
            plate.Add(Text(new Label { name = "finish-title" }, 28, gold, true));
            var line = Text(new Label { name = "finish-line" }, 16, ink, false);
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.marginTop = 10;
            plate.Add(line);
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.justifyContent = Justify.Center;
            buttons.style.marginTop = 18;
            _again = Pill(new Button(Again) { name = "finish-again" }, gold);
            _next = Pill(new Button(NextPart) { name = "finish-next" }, gold);
            var back = Pill(new Button(BackToMenu) { name = "finish-back" }, gold).Pad(PadMarks.Back);
            _next.Pad(PadMarks.First);
            foreach (Button button in new[] { _again, _next, back })
            {
                button.style.marginLeft = button.style.marginRight = 6;
                button.style.marginBottom = 6;
                if (_phone) button.style.minHeight = 44;
                buttons.Add(button);
            }
            plate.Add(buttons);
            _finish.Add(plate);
            root.Add(_finish);
            Retext();
        }

        private void Retext()
        {
            _skip.text = Say("skip");
            _dismiss.text = Say("tryAgain");
            _skipAll.text = Say("skipAll");
            _again.text = Say("tutAgain");
            _finish.Q<Label>("finish-title").text = Say("doneTitle");
            _finish.Q<Button>("finish-back").text = Say("backToMenu");
        }

        private static NewcomerPath Newcomer => MenuRouter.Newcomer;

        private string _lesson;

        private void KeepDone(string lesson)
        {
            if (_kept) return;
            _kept = true;
            Newcomer.Finish(lesson);
            PlayerPrefs.Save();
        }

        /// <summary>What comes after the lesson: the battle's after the basics, a first battle after that, the second lesson once a battle is fought; null: nothing more.</summary>
        private static string After(string lesson)
        {
            if (lesson == TutorialGuide.Basics) return NewcomerPath.BattleLesson;
            if (lesson != TutorialGuide.Battle) return null;
            return !Newcomer.Fought ? NewcomerPath.FirstBattle : !Newcomer.Done(NewcomerPath.Arms) ? NewcomerPath.Arms : null;
        }

        private void Show(TutorialView view)
        {
            Retext();
            _lesson = view.Part;
            if (view.Index == 0 && !view.Done && !view.Finished) _didOne = false;
            _didOne |= view.Done;
            string lang = _lang == Lang.Zh ? "zh" : "en";
            if (view.Finished)
            {
                KeepDone(view.Part);
                _finish.Q<Label>("finish-title").text = Say(_didOne ? "doneTitle" : "skippedTitle");
                string after = After(view.Part);
                _next.style.display = after != null ? DisplayStyle.Flex : DisplayStyle.None;
                _next.text = Say(after == NewcomerPath.FirstBattle ? "nextFirst" : after == NewcomerPath.Arms ? "nextArms" : "nextBattle");
                _finish.Q<Label>("finish-line").text = Say(view.Part == TutorialGuide.Basics ? "yardDone" : view.Part != TutorialGuide.Battle ? "armsDone" : after == NewcomerPath.FirstBattle ? "battleDone" : "battleDoneAgain");
                return;
            }
            _count.text = Say("step") + " " + (view.Index + 1) + " / " + view.Count + (view.Fell ? "  \u00b7  " + Say(view.Part == TutorialGuide.Battle ? "tut.lost" : "tut.fell") : "");
            _title.text = (_phone ? (view.Index + 1) + "/" + view.Count + "  " : "") + view.TitleIn(lang);
            if (_phone) _count.style.display = view.Fell ? DisplayStyle.Flex : DisplayStyle.None;
            // (said for the hand he has: a finger, the keys, or a pad with his own buttons)
            string pad = PadDevice.Using ? PadLessons.Of(view.Key, _lang) : null;
            _body.text = pad != null ? PadDevice.Say(pad, _lang) : KeyLessons.Fill(Words(view.BodyIn(lang, _touch)), _touch ? null : BattleHud.Book, _lang);
            // (the keys that strike, in few words: thrust, from above, from the right, from the left)
            if (pad == null && !_touch && view.Key == "strike") _body.text += " " + Say("tut.strikeKeys").Replace("{keys}", KeyLessons.Caps(BattleHud.Book, _lang, "thrust", "above", "fromRight", "fromLeft"));
            _bar.style.width = Length.Percent(100f * (view.Done ? view.Index + 1 : view.Index) / view.Count);
            _skip.text = Say(view.Done ? "next" : "skip");
            // (a pad has its own work in the fight and cannot reach the card's buttons: the pause has them, and the card says so)
            _skip.style.display = PadDevice.Using ? DisplayStyle.None : DisplayStyle.Flex;
            _padSkip.style.display = PadDevice.Using && view.Mistake == null ? DisplayStyle.Flex : DisplayStyle.None;
            _padSkip.text = PadDevice.Say(Say("pad.skipStep"), _lang);
            bool mistake = view.Mistake != null;
            _mistake.style.display = mistake ? DisplayStyle.Flex : DisplayStyle.None;
            _mistake.pickingMode = mistake ? PickingMode.Position : PickingMode.Ignore;
            _skip.SetEnabled(!mistake);
            if (mistake)
            {
                _mistakeTitle.text = view.MistakeTitleIn(lang);
                _mistakeBody.text = Words(view.MistakeTextIn(lang));
            }
        }

        /// <summary>A step's words as the label shows them: its icon marks ({icon:blade}) taken out (the menu's icon set is not the card's).</summary>
        public static string Words(string text) => string.IsNullOrEmpty(text) ? "" : Icon.Replace(text, "");

        /// <summary>Again: this part run afresh (a new bout of the same request; the card follows the new guide's first step).</summary>
        private void Again()
        {
            LiveWatch watch = LiveGameFlow.Running != null ? LiveGameFlow.Running.Watch : null;
            if (watch == null) return;
            _shown = null;
            watch.NewBout(watch.Seed);
        }

        /// <summary>Next, after the yard: the battle tutorial begun.</summary>
        private void NextPart()
        {
            string after = After(_lesson);
            if (LiveGameFlow.Running != null && after != null)
                LiveGameFlow.Running.Replace(after == NewcomerPath.FirstBattle ? MenuRouter.OfferedBattle(after, LiveLaunch.Catalog, LiveLaunch.Words) : GameRequest.Tutorial(after));
            else BackToMenu();
        }

        // Skipped: offered no more on the first screen (it stays in the menu).
        private void SkipTutorial()
        {
            if (_lesson == TutorialGuide.Basics) { Newcomer.Finish(NewcomerPath.Basics); PlayerPrefs.Save(); }
            BackToMenu();
        }

        private void BackToMenu()
        {
            if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
            else SceneManager.LoadScene(LiveLaunch.MenuScene);
        }

        // ---- small builders ---------------------------------------------------------------------------------------------------------------

        private static void Place(VisualElement element, float bottom, float width)
        {
            element.style.position = Position.Absolute;
            element.style.bottom = bottom;
            element.style.left = new StyleLength(Length.Percent(50));
            element.style.width = width;
            element.style.marginLeft = -width / 2;
        }

        private static void Plate(VisualElement element, Color edge)
        {
            element.style.backgroundColor = new Color(0.094f, 0.082f, 0.063f, 0.9f);
            element.style.paddingTop = element.style.paddingBottom = 14;
            element.style.paddingLeft = element.style.paddingRight = 20;
            element.style.borderTopWidth = element.style.borderBottomWidth = element.style.borderLeftWidth = element.style.borderRightWidth = 1;
            element.style.borderTopColor = element.style.borderBottomColor = element.style.borderLeftColor = element.style.borderRightColor = new Color(edge.r, edge.g, edge.b, 0.45f);
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius = element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = 4;
        }

        private static Label Text(Label label, int size, Color color, bool bold)
        {
            label.pickingMode = PickingMode.Ignore;
            label.style.fontSize = size;
            label.style.color = color;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginBottom = 2;
            return label;
        }

        private static Button Pill(Button button, Color gold)
        {
            button.style.paddingLeft = button.style.paddingRight = 18;
            button.style.paddingTop = button.style.paddingBottom = 6;
            button.style.fontSize = 15;
            button.style.color = new Color(0.047f, 0.043f, 0.035f);
            button.style.backgroundColor = gold;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 0;
            button.style.borderTopLeftRadius = button.style.borderTopRightRadius = button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius = 3;
            return button;
        }
    }
}
