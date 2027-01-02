using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>What a press on the home screen asks for (the handlers of menu.js home()).</summary>
    public enum HomeAction { Story, Battle, Versus, Gate, Tutorial, BattleTutorial, Sandbox, Armour, Weapons, Units, Settings }

    /// <summary>
    /// The home screen (src/menu.js home()): the title block, the four ways to play as numbered plates and the small links.
    /// The pattern of a screen: built from its UXML, text bound from Strings, a `Root` for the router to show, a `PosterGroup`
    /// for the backdrop, and events for what the router should do. It sets what USS cannot (see HomeScreen.uss).
    /// </summary>
    public sealed class HomeScreen : IDisposable
    {
        /// <summary>The backdrop's group of posters for this screen (menubackdrop.js SCREEN_POSTERS: home).</summary>
        public const string PosterGroup = "home";

        /// <summary>Whether a mode on hold (the story, Last Stand Squad) keeps its dimmed plate on the front page. False: the modes that can be played take the page, and those to come
        /// are one small line at its foot. This one word turns it back.</summary>
        public static bool ParkedOnFront = false;

        // The plates in order, each by its element's name, what it asks for and its strings (menu.home.<key>.kicker/.title/.text).
        private static readonly (string Name, HomeAction Action, string Key)[] Plates =
        {
            ("story", HomeAction.Story, "menu.home.story"), ("battle", HomeAction.Battle, "menu.home.battle"),
            ("versus", HomeAction.Versus, "menu.home.versus"), ("gate", HomeAction.Gate, "menu.home.gate"),
        };

        // The small links in order: element name, what it asks for, its label's string.
        private static readonly (string Name, HomeAction Action, string Key)[] Links =
        {
            ("tutorial", HomeAction.Tutorial, "menu.home.tutorial"), ("battleTutorial", HomeAction.BattleTutorial, "menu.home.battleTutorial"),
            ("sandbox", HomeAction.Sandbox, "menu.home.sandbox.title"), ("armour", HomeAction.Armour, "roster.armour.title"),
            ("weapons", HomeAction.Weapons, "roster.weapons.title"), ("units", HomeAction.Units, "roster.units.title"),
            ("settings", HomeAction.Settings, "menu.home.settings"),
        };

        private const float HoverCornerLength = 24f;   // .choice:hover { --corner-len: 24px }

        // CSS letter-spacing in em of the labels that have it (applied as Tracking; the kicker's depends on the window, see Layout).
        private const float InitialsEm = 0.5f, LinkEm = 0.12f;

        private readonly Strings _strings;
        private readonly MenuCatalog _catalog;
        private readonly Texture2D _ground;
        private readonly Label _initials;
        private readonly GradientTitle _title;
        private readonly Label[] _kickers, _linkLabels;
        private float _kickerEm, _width, _height;
        private string _titleText = "";

        public HomeScreen(VisualTreeAsset layout, Strings strings, MenuCatalog catalog)
        {
            _strings = strings;
            _catalog = catalog;

            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _initials = Root.Q<Label>("initials");
            _title = Root.Q<GradientTitle>("title");
            _kickers = Root.Query<Label>(className: "kicker").ToList().ToArray();
            _linkLabels = Root.Query<Label>(className: "link-label").ToList().ToArray();
            // body[data-game="home"] #home.screen (boxer.css L2625), which wins over L1976 while the backdrop shows:
            // linear-gradient(180deg, pit 0.84 at 0, 0.7 at 30%, 0.38 at 58%, 0.7 at 100%)
            _ground = Gradients.Vertical(new[]
            {
                (0f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.84f)), (0.3f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.7f)),
                (0.58f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.38f)), (1f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.7f)),
            });
            Root.Q("home").style.backgroundImage = _ground;

            // The theme's own button look is not wanted: the plates and links are styled by HomeScreen.uss alone.
            foreach (Button button in Root.Query<Button>().ToList()) button.RemoveFromClassList(Button.ussClassName);

            SeatPlates();
            SeatLanguages();
            _plates[Learn].clicked += () => Chosen?.Invoke(HomeAction.Tutorial);
            foreach (var plate in Plates)
            {
                if (!OnFront(plate.Action)) continue;
                if (!Parked(plate.Action)) { Wire(plate.Name, plate.Action); continue; }
                // ON HOLD (D53, D55): shown dimmed with "coming later", not a live button that refuses
                Button parked = _plates[plate.Name];
                parked.AddToClassList("parked");
                parked.style.opacity = 0.45f;
                parked.SetEnabled(false);
            }
            foreach (var link in Links) Wire(link.Name, link.Action);
            // (the page has a browser's window to close; the game needs a way out of its own. A phone's games have none)
            _quit = Root.Q<Button>("quit");
            _quit.clicked += () => QuitAsked?.Invoke();
            _quit.style.display = Application.isMobilePlatform ? DisplayStyle.None : DisplayStyle.Flex;
            _quit.Pad(PadMarks.Back);
            Root.Q("battle").Pad(PadMarks.First);
            Root.Q("settings").Pad(PadMarks.Y);
            Root.Q("tutorial").Pad(PadMarks.X);
            foreach (VisualElement plate in Root.Query(className: "choice").ToList()) plate.Q<CornerBrackets>().GrowOn(plate, HoverCornerLength);

            Root.RegisterCallback<GeometryChangedEvent>(e => Layout(e.newRect.width, e.newRect.height));
            _strings.LangChanged += Bind;
            Bind();
        }

        private const string Learn = "learn";
        private readonly Dictionary<string, Button> _plates = new Dictionary<string, Button>();

        // The plates shown, two to a row, in their order (a newcomer's: the lessons first, Battle Mode beside them); the line for the rest.
        private void SeatPlates()
        {
            VisualElement body = Root.Q("body");
            if (_plates.Count == 0)
            {
                _plates.Add(Learn, Root.Q<Button>(Learn));
                foreach (var plate in Plates) _plates.Add(plate.Name, Root.Q<Button>(plate.Name));
                _later = new Label { name = "coming-later", pickingMode = PickingMode.Ignore };
                _later.AddToClassList("coming-later");
                body.Add(_later);
            }
            var rows = body.Query(className: "row").ToList();
            var shown = new List<Button>();
            foreach (var plate in Plates) if (OnFront(plate.Action)) shown.Add(_plates[plate.Name]);
            int parked = Plates.Length - shown.Count;
            if (_newcomer) { shown.Remove(_plates["battle"]); shown.Insert(0, _plates["battle"]); shown.Insert(0, _plates[Learn]); }
            foreach (Button button in _plates.Values) button.RemoveFromHierarchy();
            while (rows.Count * 2 < shown.Count)
            {
                var more = new VisualElement();
                more.AddToClassList("row");
                more.AddToClassList("second");
                body.Insert(body.IndexOf(rows[rows.Count - 1]) + 1, more);
                rows.Add(more);
            }
            for (int i = 0; i < shown.Count; i++)
            {
                rows[i / 2].Add(shown[i]);
                shown[i].EnableInClassList("right", i % 2 == 1);
                shown[i].EnableInClassList("gold", i < 2);
            }
            for (int i = 0; i < rows.Count; i++) rows[i].style.display = i * 2 < shown.Count ? DisplayStyle.Flex : DisplayStyle.None;
            _later.style.display = parked > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // English and Chinese, in the corner: each in its own words, one press, wherever the game's language came from.
        private void SeatLanguages()
        {
            var corner = new VisualElement { name = "languages", pickingMode = PickingMode.Ignore };
            corner.style.position = Position.Absolute;
            corner.style.top = 14;
            corner.style.right = 18;
            corner.style.flexDirection = FlexDirection.Row;
            foreach (Lang lang in new[] { Lang.En, Lang.Zh })
            {
                Lang each = lang;
                var button = new Button(() => LangAsked?.Invoke(each)) { name = "lang-" + each.ToString().ToLowerInvariant(), text = each == Lang.En ? "English" : "中文" };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("lang");
                corner.Add(button);
            }
            Root.Add(corner);
        }

        /// <summary>A language was picked in the corner.</summary>
        public event Action<Lang> LangAsked;

        private static bool OnFront(HomeAction action) => ParkedOnFront || !Parked(action);

        private Label _later;

        /// <summary>The element the router shows; it fills the panel.</summary>
        public VisualElement Root { get; }

        private readonly Button _quit;

        private bool _newcomer;

        /// <summary>The tutorial is neither done nor skipped yet: it is the first of the plates and where a pad starts; after it Battle Mode is.</summary>
        public bool Newcomer
        {
            get => _newcomer;
            set
            {
                _newcomer = value;
                SeatPlates();
                _plates["battle"].EnableInClassList(PadMarks.First, !value);
                _plates[Learn].EnableInClassList(PadMarks.First, value);
                Bind();
            }
        }

        /// <summary>Quit was pressed.</summary>
        public event Action QuitAsked;

        /// <summary>A plate or a link was pressed.</summary>
        public event Action<HomeAction> Chosen;

        /// <summary>Stops following the language and frees the ground texture; the screen is not used after.</summary>
        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            Gradients.Release(_ground);
        }

        // The text, from Strings. text-transform: uppercase (the title, the kickers, the links) is done here: USS has none.
        // The tracked labels keep their plain text in userData and get it wrapped by Track.
        private void Bind()
        {
            _titleText = _strings.T("game.title").ToUpperInvariant();   // text-transform: uppercase (Chinese has no case)
            Root.Q<Label>("lede").text = _strings.T("menu.home.lede");
            _initials.userData = "A · W";   // (the web's were its old name's)

            foreach (Lang lang in new[] { Lang.En, Lang.Zh }) Root.Q<Button>("lang-" + lang.ToString().ToLowerInvariant()).EnableInClassList("on", lang == _strings.Lang);
            Button learn = _plates[Learn];
            learn.Q<Label>(className: "kicker").userData = HudWords.Of(_strings.Lang, "learn.kicker").ToUpperInvariant();
            learn.Q<Label>(className: "name").text = HudWords.Of(_strings.Lang, "learn.title");
            learn.Q<Label>(className: "note").text = learn.tooltip = HudWords.Of(_strings.Lang, "learn.text");
            learn.Q<Label>(className: "numeral").text = HomeLayout.Numeral(0, _strings.Lang);

            int seat = _newcomer ? 1 : 0;
            string later = "";
            for (int i = 0; i < Plates.Length; i++)
            {
                var (name, _, key) = Plates[i];
                string title = name == "gate" ? _strings.Name(_catalog.LastGateTitle) : _strings.T(key + ".title");
                if (!OnFront(Plates[i].Action)) { later += (later.Length > 0 ? _strings.Lang == Lang.Zh ? "、" : ", " : "") + title; continue; }
                Button plate = _plates[name];
                plate.Q<Label>(className: "kicker").userData = _strings.T(Parked(Plates[i].Action) ? "menu.home.parked" : Plates[i].Action == HomeAction.Story ? "menu.home.making" : key + ".kicker").ToUpperInvariant();
                // The last gate's plate is named by the game's own title for it (tname(LAST_GATE.title)), the others by their string.
                plate.Q<Label>(className: "name").text = title;
                string note = _strings.T(key + ".text");
                plate.Q<Label>(className: "note").text = note;
                plate.Q<Label>(className: "numeral").text = HomeLayout.Numeral(seat++, _strings.Lang);
                plate.tooltip = note;   // the plate's `title` attribute
            }

            _later.text = HudWords.Of(_strings.Lang, "home.later").Replace("{modes}", later);
            foreach (var (name, _, key) in Links) Root.Q<Button>(name).Q<Label>(className: "link-label").userData = _strings.T(key).ToUpperInvariant();
            _quit.Q<Label>(className: "link-label").userData = HudWords.Of(_strings.Lang, "quit.link").ToUpperInvariant();
            Root.Q<Button>("sandbox").tooltip = _strings.T("menu.home.sandbox.text");
            Track();
            if (_width > 0f) Layout(_width, _height);
        }

        // The tracked labels' text with its letter-spacing, at the font size they have now.
        private void Track()
        {
            Spread(_initials, InitialsEm, _initials.resolvedStyle.fontSize);
            foreach (Label kicker in _kickers) if (kicker.userData != null) Spread(kicker, _kickerEm, kicker.resolvedStyle.fontSize);
            foreach (Label link in _linkLabels) Spread(link, LinkEm, link.resolvedStyle.fontSize);
        }

        private static void Spread(Label label, float em, float fontSize) => label.text = Tracking.Apply((string)label.userData, em, fontSize);

        // The sizes that follow the viewport: boxer.css clamp(), here HomeLayout's.
        private void Layout(float width, float height)
        {
            _width = width;
            _height = height;
            _kickerEm = HomeLayout.KickerTracking(width, height);
            Track();
            Root.Q<Label>("lede").style.fontSize = HomeLayout.LedeSize(width, height);

            VisualElement titles = Root.Q("titles");
            titles.style.paddingLeft = titles.style.paddingRight = HomeLayout.TitlePaddingX(width, height);
            DrawTitle(width, height);
            Corners(titles.Q<CornerBrackets>(), HomeLayout.TitleCornerLength(width, height));
            Root.Q("body").style.marginTop = HomeLayout.ScreenGap(width, height);
        }

        // The title (boxer.css L2129): its size, line-height and tracking by the window and the language; its lines balanced (`text-wrap: balance`, as the browser
        // computes it: TextBalance) within the block's width less its side padding; drawn as GradientTitle draws it. In Chinese it takes the bold face.
        private void DrawTitle(float width, float height)
        {
            Lang lang = _strings.Lang;
            float size = HomeLayout.TitleSize(width, height, lang), em = HomeLayout.TitleTracking(lang);
            FontDefinition? font = lang == Lang.Zh ? CjkFonts.Bold : null;
            float room = Mathf.Min(width, 1240f) - 2f * 16f - 2f * HomeLayout.TitlePaddingX(width, height);   // the head's width (min(1240px, 100%)) less the page's padding and the block's
            var lines = TextBalance.Lines(_titleText, text => _title.Measure(text, size, em, font), Mathf.Max(room, size));
            _title.Set(lines, size, HomeLayout.TitleLineHeight(width, height, lang), em, HomeLayout.TitleIndent(lang), font);
        }

        /// <summary>A plate whose mode is on hold (the story, Last Stand Squad): shown parked.</summary>
        public static bool Parked(HomeAction action) =>
            action == HomeAction.Story ? GameModeKeys.OnHold(GameModeKeys.Story) && GameModeKeys.StoryDoor == null : action == HomeAction.Gate && GameModeKeys.OnHold(GameModeKeys.LastGate);

        private void Wire(string name, HomeAction action) => Root.Q<Button>(name).clicked += () => Chosen?.Invoke(action);

        private static void Corners(CornerBrackets corners, float length)
        {
            corners.length = length;
            corners.MarkDirtyRepaint();
        }
    }
}
