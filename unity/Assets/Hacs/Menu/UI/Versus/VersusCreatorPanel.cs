using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The Deadliest Warrior character creator (menu.js wizard, the basic Unity version): a panel over the versus screen with the steps of
    /// <see cref="FighterCreator"/> (who he is, his body, his kit, ready), Back and Next, and at the end Save into the red or the blue corner. The first step
    /// also lists the fighters made, each with Edit and Delete. Built in code like the screen it sits in; each step is drawn again whenever a choice changes it,
    /// except the sliders, which only move their own word. Words are the web's `wizard.*` strings where it has them, <see cref="CreatorWords"/> otherwise.
    /// </summary>
    public sealed class VersusCreatorPanel : IDisposable
    {
        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color On = new Color(0.93f, 0.86f, 0.7f, 0.25f);
        private static readonly Color Off = new Color(0, 0, 0, 0.2f);

        private readonly Strings _strings;
        private readonly VersusFighters _fighters;
        private readonly FighterCreator _creator;
        private readonly Label _title, _count, _note;
        private readonly VisualElement _body, _dots;
        private readonly Button _back, _next;
        private int _step;

        public VersusCreatorPanel(Strings strings, VersusFighters fighters, FighterCreator creator)
        {
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
            _creator = creator ?? throw new ArgumentNullException(nameof(creator));
            Root = new VisualElement { name = "creator" };
            Root.StretchToParentSize();
            Root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 0.96f);
            Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 24;
            Root.style.display = DisplayStyle.None;

            _title = new Label { name = "creator-title" };
            _title.style.color = Gold;
            _title.style.fontSize = 24;
            _count = new Label { name = "creator-step" };
            _count.style.color = Dim;
            _count.style.fontSize = 13;
            _note = new Label { name = "creator-note" };
            _note.style.color = Dim;
            _note.style.fontSize = 13;
            _note.style.minHeight = 18;
            _dots = new VisualElement { name = "creator-dots" };
            _dots.style.flexDirection = FlexDirection.Row;
            _dots.style.marginTop = 6;
            _dots.style.marginBottom = 10;
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "creator-body" };
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.flexBasis = 0;
            _body = scroll.contentContainer;
            var nav = new VisualElement { name = "creator-nav" };
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.justifyContent = Justify.SpaceBetween;
            nav.style.marginTop = 10;
            _back = Flat("creator-back");
            _back.clicked += Back;
            _next = Flat("creator-next");
            _next.clicked += Next;
            nav.Add(_back);
            nav.Add(_next);
            Root.Add(_title);
            Root.Add(_count);
            Root.Add(_dots);
            Root.Add(scroll);
            Root.Add(_note);
            Root.Add(nav);
            _strings.LangChanged += Draw;
        }

        public VisualElement Root { get; }

        /// <summary>The step shown (an index of <see cref="FighterCreator.Steps"/>).</summary>
        public int Step => _step;

        public bool IsOpen => Root.style.display != DisplayStyle.None;

        /// <summary>A fighter was kept: his name, and the corner (0 red, 1 blue) he is to fight in.</summary>
        public event Action<string, int> Saved;

        /// <summary>The panel was closed (Cancel on the first step, or after a save).</summary>
        public event Action Closed;

        /// <summary>The fighters made were changed (one was deleted or kept): the screen's lists are to be shown again.</summary>
        public event Action MineChanged;

        public void Dispose() => _strings.LangChanged -= Draw;

        /// <summary>Opens the creator on a new fighter, or on the fighter kept under <paramref name="editing"/> (false, and a new fighter, for a name not kept).</summary>
        public bool Open(string editing = null)
        {
            bool found = false;
            _creator.Start();
            if (editing != null) found = _creator.Editing(editing);
            _step = 0;
            _note.text = "";
            Root.style.display = DisplayStyle.Flex;
            Draw();
            return editing == null || found;
        }

        public void Close()
        {
            Root.style.display = DisplayStyle.None;
            Closed?.Invoke();
        }

        /// <summary>Goes to a step of <see cref="FighterCreator.Steps"/> (what a press on its dot does).</summary>
        public void GoTo(int step)
        {
            if (step < 0 || step >= FighterCreator.Steps.Count) return;
            _step = step;
            _note.text = "";
            Draw();
        }

        private void Back()
        {
            if (_step == 0) Close();
            else GoTo(_step - 1);
        }

        private void Next()
        {
            if (_step < FighterCreator.Steps.Count - 1) GoTo(_step + 1);
        }

        private string W(string key) => CreatorWords.Of(_strings, key);

        private string Wiz(string key, params (string, string)[] vars)
        {
            var map = new Dictionary<string, string>();
            foreach ((string k, string v) in vars) map[k] = v; // js-for-of
            return _strings.T("wizard." + key, map);
        }

        private static string Num(double n) => n.ToString("0", CultureInfo.InvariantCulture);

        private static Button Flat(string name)
        {
            var button = new Button { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.backgroundColor = new Color(0, 0, 0, 0.35f);
            button.style.color = Gold;
            button.style.fontSize = 15;
            button.style.paddingTop = button.style.paddingBottom = 8;
            button.style.paddingLeft = button.style.paddingRight = 18;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = 0;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.5f);
            return button;
        }

        private static Button Chip(string name, string text, bool on, Action pressed)
        {
            Button chip = Flat(name);
            chip.text = text;
            chip.style.fontSize = 13;
            chip.style.paddingTop = chip.style.paddingBottom = 4;
            chip.style.paddingLeft = chip.style.paddingRight = 10;
            chip.style.marginRight = 6;
            chip.style.marginBottom = 4;
            chip.style.backgroundColor = on ? On : Off;
            chip.clicked += pressed;
            return chip;
        }

        private Label Heading(string text)
        {
            var label = new Label(text);
            label.style.color = Gold;
            label.style.fontSize = 14;
            label.style.marginTop = 10;
            label.style.marginBottom = 4;
            return label;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        private static string StepKey(string step)
        {
            switch (step)
            {
                case "who": return "who";
                case "body": return "body";
                case "kit": return "gear";
                default: return "ready";
            }
        }

        private void Draw()
        {
            if (!IsOpen) return;
            _title.text = Wiz("label");
            _count.text = Wiz("step", ("at", (_step + 1).ToString(CultureInfo.InvariantCulture)), ("of", FighterCreator.Steps.Count.ToString(CultureInfo.InvariantCulture)));
            _dots.Clear();
            for (int i = 0; i < FighterCreator.Steps.Count; i++)
            {
                int at = i;
                Button dot = Chip("creator-dot-" + FighterCreator.Steps[i], Wiz(StepKey(FighterCreator.Steps[i])), i == _step, () => GoTo(at));
                _dots.Add(dot);
            }
            _back.text = _step == 0 ? Wiz("cancel") : _strings.T("common.back");
            _next.text = W("next");
            _next.style.display = _step == FighterCreator.Steps.Count - 1 ? DisplayStyle.None : DisplayStyle.Flex;
            _body.Clear();
            switch (FighterCreator.Steps[_step])
            {
                case "who": DrawWho(); break;
                case "body": DrawBody(); break;
                case "kit": DrawKit(); break;
                default: DrawReady(); break;
            }
        }

        // ---- who ----

        private void DrawWho()
        {
            _body.Add(Heading(Wiz("name")));
            var name = new TextField { name = "creator-name", value = _creator.Name, maxLength = FighterCreator.NameMost };
            name.RegisterValueChangedCallback(e => _creator.Name = e.newValue);
            _body.Add(name);

            _body.Add(Heading(Wiz("origin")));
            VisualElement cultures = Row();
            foreach (CreatorCulture culture in _creator.Cultures) // js-for-of
            {
                string key = culture.Key;
                cultures.Add(Chip("culture-" + key, _strings.Name(culture.Label), key == _creator.CultureKey, () => { _creator.UseCulture(key); Draw(); }));
            }
            _body.Add(cultures);
            VisualElement men = Row();
            foreach (CreatorCulture culture in _creator.Cultures) // js-for-of
            {
                if (culture.Key != _creator.CultureKey) continue;
                foreach (int index in culture.Fighters) // js-for-of
                {
                    int at = index;
                    FighterOption option = _fighters.Fighters[at];
                    men.Add(Chip("base-" + option.Key, _strings.Name(option.Name), at == _creator.Base, () => { _creator.UseBase(at); Draw(); }));
                }
            }
            _body.Add(men);

            _body.Add(Heading(W("made")));
            IReadOnlyList<string> mine = _creator.Mine();
            if (mine.Count == 0) { var none = new Label(W("madeNone")); none.style.color = Dim; _body.Add(none); }
            foreach (string kept in mine) // js-for-of
            {
                string each = kept;
                VisualElement line = Row();
                line.style.alignItems = Align.Center;
                var label = new Label(_strings.Name(each)) { name = "made-" + each };
                label.style.color = each == _creator.EditingName ? Gold : Dim;
                label.style.marginRight = 10;
                line.Add(label);
                line.Add(Chip("edit-" + each, W("edit"), false, () => { _creator.Editing(each); _step = 0; _note.text = ""; Draw(); }));
                line.Add(Chip("delete-" + each, W("delete"), false, () => { _creator.Delete(each); MineChanged?.Invoke(); Draw(); }));
                _body.Add(line);
            }
        }

        // ---- body ----

        private void DrawBody()
        {
            _body.Add(Heading(Wiz("body")));
            AddSlider("age", Wiz("age"), FighterCreator.AgeLeast, FighterCreator.AgeMost, _creator.Age, _creator.SetAge, v => Wiz("years", ("n", Num(v))));
            AddSlider("height", Wiz("height"), FighterCreator.HeightLeast, FighterCreator.HeightMost, _creator.HeightCm, _creator.SetHeight, v => Num(v) + " cm");
            _body.Add(Heading(Wiz("frame")));
            VisualElement frames = Row();
            foreach (string frame in FighterCreator.Frames) // js-for-of
            {
                string each = frame;
                frames.Add(Chip("frame-" + each, Wiz("frame." + each), each == _creator.Frame, () => { _creator.SetFrame(each); Draw(); }));
            }
            _body.Add(frames);
            AddSlider("exercise", Wiz("training.label"), 0, 1, _creator.Exercise, _creator.SetExercise, v => Num(v * 100) + "%");
            AddSlider("calories", Wiz("eating"), FighterCreator.CaloriesLeast, FighterCreator.CaloriesMost, _creator.Calories, _creator.SetCalories, v => Wiz("kcal", ("n", Num(v))));
        }

        private void AddSlider(string name, string title, double least, double most, double value, Action<double> set, Func<double, string> show)
        {
            _body.Add(Heading(title));
            var line = Row();
            line.style.alignItems = Align.Center;
            var word = new Label(show(value)) { name = name + "-value" };
            word.style.color = Dim;
            // (the creator's panel is ~345 px wide on a phone upright: a 240 px slider and a 150 px word did not fit side by side, so the line wraps and the minimums are what fits)
            line.style.flexWrap = Wrap.Wrap;
            word.style.minWidth = 96;
            var slider = new Slider((float)least, (float)most) { name = name, value = (float)value };
            slider.style.flexGrow = 1;
            slider.style.minWidth = 160;
            slider.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                word.text = show(e.newValue);
            });
            line.Add(slider);
            line.Add(word);
            _body.Add(line);
        }

        // ---- kit ----

        private void DrawKit()
        {
            KitLook kit = _creator.Kit;
            if (kit.CanRide && !kit.Bolted)
            {
                _body.Add(Chip("ride", W(kit.Mounted ? "onFoot" : "ride"), kit.Mounted, () => { _creator.Ride(!kit.Mounted); Draw(); }));
            }
            _body.Add(Heading(Wiz("wearing")));
            VisualElement armours = Row();
            foreach (KitArmour armour in kit.Armours) // js-for-of
            {
                KitArmour each = armour;
                armours.Add(Chip("armour-" + each.Kind + "-" + each.Key, _strings.Name(each.Name), kit.Worn != null && each.Is(kit.Worn.Kind, kit.Worn.Key), () => { _creator.Wear(each); Draw(); }));
            }
            _body.Add(armours);
            _body.Add(Heading(Wiz("first")));
            VisualElement styles = Row();
            foreach (KitArm style in kit.Styles) // js-for-of
            {
                string key = style.Key;
                styles.Add(Chip("style-" + key, _strings.Name(style.Name), key == kit.Style, () => { _creator.SetStyle(key); Draw(); }));
            }
            _body.Add(styles);
            if (kit.Seconds.Count > 0)
            {
                _body.Add(Heading(Wiz("second")));
                VisualElement seconds = Row();
                foreach (KitArm second in kit.Seconds) // js-for-of
                {
                    string key = second.Key;
                    seconds.Add(Chip("second-" + key, key == "none" ? Wiz("nothing") : _strings.Name(second.Name), key == kit.Second, () => { _creator.SetSecond(key); Draw(); }));
                }
                _body.Add(seconds);
            }
        }

        // ---- ready ----

        private void DrawReady()
        {
            var sum = new Label { name = "creator-summary" };
            sum.style.color = Gold;
            sum.style.fontSize = 18;
            sum.style.whiteSpace = WhiteSpace.Normal;
            KitLook kit = _creator.Kit;
            string name = _creator.Name.Length == 0 ? "?" : _creator.Name;
            sum.text = name + "\n" + Num(_creator.Age) + ", " + Num(_creator.HeightCm) + " cm, " + Wiz("frame." + _creator.Frame)
                + "\n" + (kit.Worn == null ? "" : _strings.Name(kit.Worn.Name));
            _body.Add(sum);
            if (!_creator.Ready) { var need = new Label(W("needName")) { name = "creator-need" }; need.style.color = Dim; _body.Add(need); }
            VisualElement buttons = Row();
            buttons.style.marginTop = 12;
            buttons.Add(SaveButton("save-red", W("saveRed"), 0));
            buttons.Add(SaveButton("save-blue", W("saveBlue"), 1));
            _body.Add(buttons);
        }

        private Button SaveButton(string name, string text, int corner)
        {
            Button button = Flat(name);
            button.text = text;
            button.style.marginRight = 10;
            button.clicked += () => Keep(corner);
            return button;
        }

        /// <summary>Keeps the fighter made and puts him in a corner (what Save does); the panel closes. A fighter with no name, or one the store will not keep, says so and stays open.</summary>
        public bool Keep(int corner)
        {
            string name = _creator.Save();
            if (name == null)
            {
                _note.text = W(_creator.Ready ? "saveFailed" : "needName");
                return false;
            }
            Root.style.display = DisplayStyle.None;
            MineChanged?.Invoke();
            Saved?.Invoke(name, corner);
            Closed?.Invoke();
            return true;
        }
    }
}
