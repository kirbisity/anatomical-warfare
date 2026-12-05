using System;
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
    public sealed class HomeScreen
    {
        /// <summary>The backdrop's group of posters for this screen (menubackdrop.js SCREEN_POSTERS: home).</summary>
        public const string PosterGroup = "home";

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

        private readonly Strings _strings;
        private readonly MenuCatalog _catalog;

        public HomeScreen(VisualTreeAsset layout, Strings strings, MenuCatalog catalog)
        {
            _strings = strings;
            _catalog = catalog;

            Root = layout.CloneTree();
            Root.StretchToParentSize();
            // #home.screen: linear-gradient(180deg, pit 0.94 at 0, 0.88 at 30%, 0.6 at 58%, 0.82 at 100%)
            Root.Q("home").style.backgroundImage = Gradients.Vertical(new[]
            {
                (0f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.94f)), (0.3f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.88f)),
                (0.58f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.6f)), (1f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.82f)),
            });

            // The theme's own button look is not wanted: the plates and links are styled by HomeScreen.uss alone.
            foreach (Button button in Root.Query<Button>().ToList()) button.RemoveFromClassList(Button.ussClassName);

            foreach (var plate in Plates) Wire(plate.Name, plate.Action);
            foreach (var link in Links) Wire(link.Name, link.Action);
            foreach (VisualElement plate in Root.Query(className: "choice").ToList())
            {
                CornerBrackets corners = plate.Q<CornerBrackets>();
                float rest = corners.length;
                plate.RegisterCallback<PointerEnterEvent>(_ => Corners(corners, HoverCornerLength));
                plate.RegisterCallback<FocusInEvent>(_ => Corners(corners, HoverCornerLength));
                plate.RegisterCallback<PointerLeaveEvent>(_ => Corners(corners, rest));
                plate.RegisterCallback<FocusOutEvent>(_ => Corners(corners, rest));
            }

            Root.RegisterCallback<GeometryChangedEvent>(e => Layout(e.newRect.width, e.newRect.height));
            _strings.LangChanged += Bind;
            Bind();
        }

        /// <summary>The element the router shows; it fills the panel.</summary>
        public VisualElement Root { get; }

        /// <summary>A plate or a link was pressed.</summary>
        public event Action<HomeAction> Chosen;

        // The text, from Strings. text-transform: uppercase (the title, the kickers, the links) is done here: USS has none.
        private void Bind()
        {
            Root.Q<Label>("title").text = HomeLayout.Balanced(_strings.T("game.title").ToUpperInvariant());
            Root.Q<Label>("lede").text = _strings.T("menu.home.lede");
            // the CSS ::before content; USS letter-spacing is ~1/20 of CSS strength here, so the 0.5em tracking is rich text
            Root.Q<Label>("initials").text ="<cspace=6.5px>H · A · C · S</cspace>";

            for (int i = 0; i < Plates.Length; i++)
            {
                var (name, _, key) = Plates[i];
                Button plate = Root.Q<Button>(name);
                plate.Q<Label>(className: "kicker").text = _strings.T(key + ".kicker").ToUpperInvariant();
                // The last gate's plate is named by the game's own title for it (tname(LAST_GATE.title)), the others by their string.
                plate.Q<Label>(className: "name").text = name == "gate" ? _strings.Name(_catalog.LastGateTitle) : _strings.T(key + ".title");
                string note = _strings.T(key + ".text");
                plate.Q<Label>(className: "note").text = note;
                plate.Q<Label>(className: "numeral").text = HomeLayout.Numeral(i, _strings.Lang);
                plate.tooltip = note;   // the plate's `title` attribute
            }

            foreach (var (name, _, key) in Links) Root.Q<Button>(name).Q<Label>(className: "link-label").text = _strings.T(key).ToUpperInvariant();
            Root.Q<Button>("sandbox").tooltip = _strings.T("menu.home.sandbox.text");
        }

        // The sizes that follow the viewport: boxer.css clamp(), here HomeLayout's.
        private void Layout(float width, float height)
        {
            Label title = Root.Q<Label>("title");
            float size = HomeLayout.TitleSize(width, height);
            title.style.fontSize = size;
            title.style.letterSpacing = 0.045f * size;
            Root.Q<Label>("lede").style.fontSize = HomeLayout.LedeSize(width, height);

            VisualElement titles = Root.Q("titles");
            titles.style.paddingLeft = titles.style.paddingRight = HomeLayout.TitlePaddingX(width, height);
            Corners(titles.Q<CornerBrackets>(), HomeLayout.TitleCornerLength(width, height));
            Root.Q("body").style.marginTop = HomeLayout.ScreenGap(width, height);
        }

        private void Wire(string name, HomeAction action) => Root.Q<Button>(name).clicked += () => Chosen?.Invoke(action);

        private static void Corners(CornerBrackets corners, float length)
        {
            corners.length = length;
            corners.MarkDirtyRepaint();
        }
    }
}
