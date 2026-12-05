using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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
        [SerializeField] private UIDocument document;
        [SerializeField] private StyleSheet theme;
        [SerializeField] private VisualTreeAsset homeLayout;
        [SerializeField] private TextAsset uiStrings;
        [SerializeField] private TextAsset names;
        [SerializeField] private TextAsset catalog;
        [SerializeField] private TextAsset icons;
        [SerializeField] private TextAsset posters;
        [SerializeField] private Texture2D[] posterImages;

        private readonly Stack<(VisualElement Root, string Group)> _stack = new Stack<(VisualElement, string)>();
        private Strings _strings;
        private MenuCatalog _catalog;
        private VisualElement _stage;
        private HomeScreen _home;
        private Texture2D _ground;   // the ground of the screens that have none of their own (Gradients.ScreenGround)
        private float _start;

        /// <summary>The picture behind the screens; null until Open.</summary>
        public MenuBackdrop Backdrop { get; private set; }

        private void Start() => Open(Environment.TickCount);

        private void Update() => Backdrop?.Seek(Time.unscaledTime - _start);

        private void OnDestroy() => Release();

        /// <summary>Loads the data, builds the backdrop and shows the home screen. `backdropSeed` fixes the backdrop's random picks.</summary>
        public void Open(int backdropSeed)
        {
            Release();
            _strings = Strings.FromJson(uiStrings.text, names.text, Lang.En);
            _catalog = MenuCatalog.FromJson(catalog.text);
            IconElement.Icons = IconSet.FromJson(icons.text);
            var images = posterImages.ToDictionary(image => image.name);

            VisualElement root = document.rootVisualElement;
            root.Clear();
            root.styleSheets.Add(theme);
            root.RegisterCallback<GeometryChangedEvent>(e => SetBreakpoints(root, e.newRect.width, e.newRect.height));
            Backdrop = new MenuBackdrop(Posters.FromJson(posters.text), images, backdropSeed);
            root.Add(Backdrop);
            _stage = new VisualElement();
            _stage.StretchToParentSize();
            root.Add(_stage);

            _start = Time.unscaledTime;
            _ground = Gradients.ScreenGround();
            _home = new HomeScreen(homeLayout, _strings, _catalog);
            _home.Chosen += OnHomeChosen;
            _stack.Clear();
            Push(_home.Root, HomeScreen.PosterGroup);
        }

        // Frees what the router baked: the screens' textures, the backdrop's, and the home's subscription to the language.
        private void Release()
        {
            _home?.Dispose();
            Backdrop?.Dispose();
            Gradients.Release(_ground);
            _home = null;
            Backdrop = null;
            _ground = null;
        }

        /// <summary>Shows a screen over the one before, drawing its group of posters behind it.</summary>
        public void Push(VisualElement screen, string posterGroup)
        {
            _stack.Push((screen, posterGroup));
            Show(screen, posterGroup);
        }

        /// <summary>Back to the screen before; the first screen stays.</summary>
        public void Back()
        {
            if (_stack.Count < 2) return;
            _stack.Pop();
            var (screen, group) = _stack.Peek();
            Show(screen, group);
        }

        private void Show(VisualElement screen, string posterGroup)
        {
            _stage.Clear();
            _stage.Add(screen);
            Backdrop.SetGroup(posterGroup);
        }

        // Battle Mode is the one target of the pilot, and its screen is the next slice's; the rest are logged.
        private void OnHomeChosen(HomeAction action)
        {
            if (action == HomeAction.Battle) Push(Placeholder("menu.home.battle.title"), "battles");
            else Debug.Log("[menu] " + action + ": no screen yet");
        }

        // A stand-in for a screen not built yet: its name and a Back button.
        private VisualElement Placeholder(string titleKey)
        {
            var screen = new VisualElement();
            screen.StretchToParentSize();
            screen.style.backgroundImage = _ground;   // body[data-game="home"] .screen (boxer.css L2624)
            screen.style.alignItems = Align.Center;
            screen.style.justifyContent = Justify.Center;
            screen.Add(new Label(_strings.T(titleKey)) { style = { fontSize = 40, color = Color.white } });
            var back = new Button(Back) { text = _strings.T("common.back") };
            screen.Add(back);
            return screen;
        }

        private static void SetBreakpoints(VisualElement root, float width, float height)
        {
            root.EnableInClassList("narrow", Breakpoints.Narrow(width, height));
            root.EnableInClassList("short", Breakpoints.Short(width, height));
            root.EnableInClassList("very-short", Breakpoints.VeryShort(width, height));
        }
    }
}
