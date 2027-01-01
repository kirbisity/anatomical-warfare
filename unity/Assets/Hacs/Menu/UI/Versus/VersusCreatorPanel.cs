using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using static Hacs.Menu.UI.CreatorWidgets;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The Deadliest Warrior character creator (menu.js wizard, ten steps like the web's): a panel over the versus screen with the steps of
    /// <see cref="FighterCreator"/> (who, body, eating, training, style, arms, gear, look, hair, ready), Back and Next, the man's cost and his code (Copy) on every
    /// step, and at the end Save into the red or the blue corner. The first step also lists the fighters made, each with Edit and Delete. Built in code like the
    /// screen it sits in; each step is drawn again whenever a choice changes it, except the sliders, which only move their own words. Words are the web's `wizard.*`
    /// strings where it has them, <see cref="CreatorWords"/> otherwise. The steps are in <c>Creator/</c> (partial: CreatorStepsBody, CreatorStepsKit, CreatorStepsLook).
    /// </summary>
    public sealed partial class VersusCreatorPanel : IDisposable
    {
        private readonly Strings _strings;
        private readonly VersusFighters _fighters;
        private readonly FighterCreator _creator;
        private readonly Label _title, _count, _note, _cost, _copied;
        private readonly VisualElement _body, _dots;
        private readonly ScrollView _dotRow;
        private readonly Button _back, _next;
        private readonly GeneratedPortrait _preview = new GeneratedPortrait();
        private int _step;
        private IReadOnlyList<string> _steps = FighterCreator.Steps;

        // A man of a battle being set up, taken up to be changed there (OpenOn): as he was, what Apply and the original do; null: a fighter being made.
        private static readonly string[] BattleSteps = { "gear", "arms", "style", "body", "eating", "training", "who", "look", "hair" };
        private FighterPick _was;
        private string _whose;
        private Action<FighterPick, FighterPick, IReadOnlyCollection<string>> _apply;
        private Action _asMade;
        private readonly Button _original;
        private bool _gearMoreOpen;

        public VersusCreatorPanel(Strings strings, VersusFighters fighters, FighterCreator creator)
        {
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
            _creator = creator ?? throw new ArgumentNullException(nameof(creator));
            Root = new VisualElement { name = "creator" };
            Root.StretchToParentSize();
            Root.style.backgroundColor = new Color(0.04f, 0.035f, 0.03f, 1f);   // (solid: the screen behind read through its words)
            Root.style.paddingTop = Root.style.paddingBottom = Root.style.paddingLeft = Root.style.paddingRight = 24;
            Root.style.display = DisplayStyle.None;
            Root.Pad(PadMarks.Modal);

            _title = new Label { name = "creator-title" };
            _title.style.color = Gold;
            _title.style.fontSize = 24;
            _count = new Label { name = "creator-step" };
            _count.style.color = Dim;
            _count.style.fontSize = 13;
            _cost = new Label { name = "creator-cost" };
            _cost.style.color = Gold;
            _cost.style.fontSize = 14;
            _cost.style.marginRight = 12;
            var copy = Flat("creator-copy");
            copy.clicked += CopyCode;
            copy.style.paddingTop = copy.style.paddingBottom = 2;
            copy.style.fontSize = 13;
            _copyButton = copy;
            var bar = new VisualElement { name = "creator-bar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.SpaceBetween;
            var left = new VisualElement();
            left.style.flexDirection = FlexDirection.Row;
            left.style.alignItems = Align.Center;
            left.Add(_cost);
            left.Add(copy);
            bar.Add(_count);
            bar.Add(left);
            _copied = new Label { name = "creator-copied" };
            _copied.style.color = Dim;
            _copied.style.fontSize = 12;
            _copied.style.whiteSpace = WhiteSpace.Normal;
            _copied.style.display = DisplayStyle.None;
            _note = new Label { name = "creator-note" };
            _note.style.color = Dim;
            _note.style.fontSize = 13;
            _note.style.minHeight = 18;
            _dots = new VisualElement { name = "creator-dots" }.Pad(PadMarks.Tabs);
            _dots.style.flexDirection = FlexDirection.Row;
            // (one row, that scrolls where it is longer than the screen)
            _dotRow = new ScrollView(ScrollViewMode.Horizontal) { name = "creator-dot-row", horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            _dotRow.style.flexShrink = 0;
            _dotRow.style.marginTop = 6;
            _dotRow.style.marginBottom = 8;
            _dotRow.Add(_dots);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "creator-body" };
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.flexBasis = 0;
            _body = scroll.contentContainer;
            var nav = new VisualElement { name = "creator-nav" };
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.justifyContent = Justify.SpaceBetween;
            nav.style.marginTop = 10;
            _back = Flat("creator-back").Pad(PadMarks.Back);
            _back.clicked += Back;
            _next = Flat("creator-next").Pad(PadMarks.Start);
            _next.clicked += Next;
            _original = Flat("creator-original").Pad(PadMarks.Y);
            _original.clicked += () => { Action asMade = _asMade; Close(); asMade?.Invoke(); };
            nav.style.flexWrap = Wrap.Wrap;
            nav.Add(_back);
            nav.Add(_original);
            nav.Add(_next);
            Root.Add(bar);
            Root.Add(_copied);
            Root.Add(_title);
            Root.Add(_dotRow);
            // the fighter as the picker shows a made man (GeneratedPortrait: his people's colour, his name's initial), beside the step, drawn again as he changes
            var middle = new VisualElement { name = "creator-middle" };
            middle.style.flexDirection = FlexDirection.Row;
            middle.style.flexGrow = 1;
            middle.style.flexShrink = 1;
            middle.style.flexBasis = 0;
            middle.style.minHeight = 0;
            middle.style.overflow = Overflow.Hidden;
            _preview.name = "creator-preview";
            _preview.style.flexShrink = 0;
            _preview.style.marginLeft = 12;
            _preview.style.alignSelf = Align.FlexStart;
            _preview.style.borderTopWidth = _preview.style.borderBottomWidth = _preview.style.borderLeftWidth = _preview.style.borderRightWidth = 2;
            _preview.style.borderTopColor = _preview.style.borderBottomColor = _preview.style.borderLeftColor = _preview.style.borderRightColor = Gold;
            middle.Add(scroll);
            // (his own head, drawn live where his face is shaped, over the picture of what he wears: the one the armour roster shows)
            _man = new VisualElement { name = "creator-man" };
            _man.style.flexShrink = 0;
            _man.style.marginLeft = 12;
            _man.style.alignSelf = Align.FlexStart;
            _head = new Image { name = "creator-head", scaleMode = ScaleMode.ScaleToFit };
            _head.style.display = DisplayStyle.None;
            _head.style.marginBottom = 6;
            Frame(_head);
            _head.RegisterCallback<PointerDownEvent>(e => { _turnFrom = e.position.x; _head.CapturePointer(e.pointerId); });
            _head.RegisterCallback<PointerMoveEvent>(e => { if (!_head.HasPointerCapture(e.pointerId)) return; TurnHead((e.position.x - _turnFrom) * 0.5f); _turnFrom = e.position.x; });
            _head.RegisterCallback<PointerUpEvent>(e => _head.ReleasePointer(e.pointerId));
            _head.PadTurn(TurnHead);
            _worn = new VisualElement { name = "creator-worn", pickingMode = PickingMode.Ignore };
            Frame(_worn);
            _wornName = new Label { name = "creator-worn-name" };
            _wornName.style.color = Dim;
            _wornName.style.fontSize = 13;
            _wornName.style.whiteSpace = WhiteSpace.Normal;
            _wornName.style.marginTop = 4;
            _preview.style.marginLeft = 0;
            _man.Add(_head);
            _man.Add(_worn);
            _man.Add(_preview);
            _man.Add(_wornName);
            middle.Add(_man);
            middle.RegisterCallback<GeometryChangedEvent>(e =>
            {
                // (his picture and his armour's name under it inside the height there is, clear of the buttons)
                float width = Mathf.Round(Mathf.Clamp((e.newRect.height - 44f) / 1.27f, 64f, e.newRect.width < 640f ? PreviewWidth : WideWidth));
                float edge = Root.layout.height <= 460f ? 10f : 24f;
                Root.style.paddingTop = Root.style.paddingBottom = edge;
                if (width == _manWidth) return;
                _manWidth = width;
                if (IsOpen) RefreshPreview();
            });
            Root.Add(middle);
            Root.Add(_note);
            Root.Add(nav);
            _strings.LangChanged += Draw;
        }

        private readonly Button _copyButton;

        public VisualElement Root { get; }

        /// <summary>The step shown (an index of <see cref="FighterCreator.Steps"/>).</summary>
        public int Step => _step;

        /// <summary>The colour ("#rrggbb") of a people's key, for the preview's portrait (the screen hands it in from the picker's factions); null or unanswered: a neutral tone.</summary>
        public Func<string, string> FactionColour;

        /// <summary>What a fighter wears, as the armour roster has it (the screen's picker), and the sheets its picture is in; null: a drawn bust in its place.</summary>
        public Func<FighterPick, ArmourCard> ArmourOf;
        public PortraitSheets Portraits;
        /// <summary>The regions, peoples and fighters he may be started from (the screen's own picker).</summary>
        public VersusPicker Peoples;

        /// <summary>A shaped face's head drawn live, turned by so many degrees (the player's, FaceLauncher: the face screen's own head); null where this build has none.</summary>
        public static Func<CustomFace, float, Texture> HeadPicture;
        /// <summary>The live head is no longer looked at: what draws it may be freed.</summary>
        public static Action HeadDone;

        private const float PreviewWidth = 96f, WideWidth = 200f;
        private readonly VisualElement _man, _worn;
        private readonly Image _head;
        private readonly Label _wornName;
        private float _manWidth = WideWidth, _headYaw = 20f, _turnFrom;

        private static void Frame(VisualElement e)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 2;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = Gold;
        }

        private void TurnHead(float degrees)
        {
            _headYaw = Mathf.Clamp(_headYaw + degrees, -100f, 100f);
            ShowHead();
        }

        private IVisualElementScheduledItem _headSoon;

        // The head again shortly: a slider dragged asks for it many times a frame's length apart, and a head takes a moment to build.
        private void HeadSoon()
        {
            _headSoon ??= _head.schedule.Execute(ShowHead);
            _headSoon.ExecuteLater(80);
        }

        private void ShowHead()
        {
            CustomFace face = _manWidth > PreviewWidth ? _creator.Face : null;
            Texture head = face != null ? HeadPicture?.Invoke(face, _headYaw) : null;
            _head.style.display = head != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (head == null) return;
            _head.style.width = _head.style.height = _manWidth;
            _head.image = head;
            _head.MarkDirtyRepaint();
        }

        /// <summary>Draws the man again as he now stands: his head where his face is shaped, and what he wears.</summary>
        public void RefreshPreview()
        {
            ArmourCard card = null;
            try { card = ArmourOf?.Invoke(_creator.Build()); }
            catch (Exception e) { Debug.LogWarning("[creator] what he wears: " + e.Message); }
            bool pictured = card != null && Portraits != null && Portraits.Show(_worn, card.PortraitKey, _manWidth);
            _worn.style.display = pictured ? DisplayStyle.Flex : DisplayStyle.None;
            _preview.style.display = pictured ? DisplayStyle.None : DisplayStyle.Flex;
            if (!pictured) _preview.Show(_creator.Name, FactionColour?.Invoke(_creator.CultureKey), _manWidth);
            _wornName.text = card != null ? _strings.Name(card.Name) : "";
            _wornName.style.width = _manWidth;
            ShowHead();
        }

        public bool IsOpen => Root.style.display != DisplayStyle.None;

        /// <summary>
        /// The face the player keeps (the face customiser's), if any: a new fighter starts wearing it, as the web's creator starts a made man in the kept face. The screen hands
        /// it in (the router holds the store); left null, a new man has his own face.
        /// </summary>
        public Func<CustomFace> KeptFace;

        /// <summary>
        /// Opens the face customiser on a face and hands back the face shaped (the router holds the screen stack): the face now, and what to call with the result. Left null, the Look step offers no
        /// "Shape the face" button.
        /// </summary>
        public Action<CustomFace, Action<CustomFace>> EditFace;

        /// <summary>A fighter was kept: his name, and the corner (0 red, 1 blue) he is to fight in.</summary>
        public event Action<string, int> Saved;

        /// <summary>The panel was closed (Cancel on the first step, or after a save).</summary>
        public event Action Closed;

        /// <summary>The fighters made were changed (one was deleted or kept): the screen's lists are to be shown again.</summary>
        public event Action MineChanged;

        public void Dispose()
        {
            _strings.LangChanged -= Draw;
            HeadDone?.Invoke();
        }

        /// <summary>Opens the creator on a new fighter (a man dealt at random, in the kept face), or on the fighter kept under <paramref name="editing"/> (false, and a new fighter, for a name not kept).</summary>
        public bool Open(string editing = null)
        {
            bool found = false;
            _creator.Start();
            if (editing != null) found = _creator.Editing(editing);
            else WearKeptFace();
            Show();
            return editing == null || found;
        }

        /// <summary>Opens the creator on a new fighter wearing <paramref name="face"/> (the face screen's "Copy to a new fighter").</summary>
        public void OpenWith(CustomFace face)
        {
            _creator.Start();
            if (face != null) _creator.WearFace(face);
            Show();
        }

        /// <summary>Opens the creator on a new fighter made from <paramref name="pick"/> as he stands (the corner's Copy: his body, style, kit and look, to change).</summary>
        public void OpenFrom(FighterPick pick)
        {
            _creator.Copy(pick);
            Show();
        }

        /// <summary>
        /// Opens on a man of the battle being set up (<see cref="MusterSheet.BuildOf"/>): his armour, arms, body and look, each a tab of its own name, any order; Apply hands him back
        /// as he was taken up and as he now is, Cancel changes nothing. <paramref name="asMade"/>: puts him back as his preset has him; null where he is.
        /// </summary>
        public void OpenOn(FighterPick man, string whose, Action<FighterPick, FighterPick, IReadOnlyCollection<string>> apply, Action asMade)
        {
            FighterPick was = _creator.Adjusting(man);
            Show();
            _was = was;
            _whose = whose;
            _apply = apply;
            _asMade = asMade;
            _steps = BattleSteps;
            Draw();
        }

        private void WearKeptFace()
        {
            CustomFace kept = KeptFace?.Invoke();
            if (kept != null) _creator.WearFace(kept);
        }

        private void Show()
        {
            _was = null;
            _apply = null;
            _asMade = null;
            _steps = FighterCreator.Steps;
            _step = 0;
            _from = null;
            _note.text = "";
            _copied.style.display = DisplayStyle.None;
            PickSheet.Close();
            Root.style.display = DisplayStyle.Flex;
            Draw();
        }

        public void Close()
        {
            PickSheet.Close();
            Root.style.display = DisplayStyle.None;
            HeadDone?.Invoke();
            Closed?.Invoke();
        }

        /// <summary>Goes to a step of <see cref="FighterCreator.Steps"/> (what a press on its dot does).</summary>
        public void GoTo(int step)
        {
            if (step < 0 || step >= _steps.Count) return;
            _step = step;
            _note.text = "";
            Draw();
            Root.Q<ScrollView>("creator-body").scrollOffset = Vector2.zero;   // (a step opens at its top)
        }

        private void Back()
        {
            if (_step == 0 || _was != null) Close();
            else GoTo(_step - 1);
        }

        private void Next()
        {
            if (_was != null)
            {
                FighterPick was = _was;
                Action<FighterPick, FighterPick, IReadOnlyCollection<string>> apply = _apply;
                Close();
                apply(was, _creator.Build(), _creator.Said);
                return;
            }
            if (_step < _steps.Count - 1) GoTo(_step + 1);
        }

        private string W(string key) => CreatorWords.Of(_strings, key);

        private string Wiz(string key, params (string, string)[] vars)
        {
            var map = new Dictionary<string, string>();
            foreach ((string k, string v) in vars) map[k] = v; // js-for-of
            return _strings.T("wizard." + key, map);
        }

        private string Opt(string key) => CreatorWords.Option(_strings, key);

        private static string Num(double n) => n.ToString("0", CultureInfo.InvariantCulture);

        private static string Grouped(double n) => n.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>The words of a step's title (menu.js steps: the web's `wizard.*` strings).</summary>
        private string StepTitle(string step)
        {
            switch (step)
            {
                case "who": return Wiz("who");
                case "body": return Wiz("body");
                case "eating": return Wiz("training");
                case "training": return Wiz("trainingStep");
                case "style": return Wiz("style");
                case "arms": return Wiz("weaponsStep");
                case "gear": return Wiz("gear");
                case "look": return Wiz("look");
                case "hair": return Wiz("hairStep");
                default: return Wiz("ready");
            }
        }

        private void Draw()
        {
            if (!IsOpen) return;
            string step = _steps[_step];
            _title.text = StepTitle(step);
            _title.style.display = _was != null ? DisplayStyle.None : DisplayStyle.Flex;   // (his tabs say it)
            _count.text = Wiz("step", ("at", (_step + 1).ToString(CultureInfo.InvariantCulture)), ("of", _steps.Count.ToString(CultureInfo.InvariantCulture)));
            _copyButton.text = Wiz("copy");
            _copyButton.tooltip = Wiz("copyTitle");
            _cost.tooltip = _strings.T("muster.ppp");
            RefreshCost();
            RefreshPreview();
            _dots.Clear();
            for (int i = 0; i < _steps.Count; i++)
            {
                int at = i;
                Button dot = Chip("creator-dot-" + _steps[i], _was != null ? StepTitle(_steps[i]) : (i + 1).ToString(CultureInfo.InvariantCulture), i == _step, () => GoTo(at));
                dot.EnableInClassList(PadMarks.On, i == _step);
                dot.Pad(PadMarks.Skip);   // (the shoulders go through the steps)
                dot.style.flexShrink = 0;
                dot.style.whiteSpace = WhiteSpace.NoWrap;
                dot.tooltip = StepTitle(_steps[i]);
                if (_was != null) dot.style.minHeight = 36;
                _dots.Add(dot);
            }
            Button tab = (Button)_dots[_step];
            tab.RegisterCallbackOnce<GeometryChangedEvent>(_ => { if (tab.panel != null) _dotRow.ScrollTo(tab); });
            _back.text = _step == 0 ? Wiz("cancel") : _strings.T("common.back");
            _next.text = W("next");
            _next.style.display = _was == null && _step == _steps.Count - 1 ? DisplayStyle.None : DisplayStyle.Flex;
            _original.style.display = _asMade == null ? DisplayStyle.None : DisplayStyle.Flex;
            _original.text = W("asMade");
            if (_was != null)
            {
                _count.text = _whose;
                _back.text = Wiz("cancel");
                _next.text = _strings.T("muster.ed.apply");
            }
            _body.Clear();
            switch (step)
            {
                case "who": DrawWho(); break;
                case "body": DrawBody(); break;
                case "eating": DrawEating(); break;
                case "training": DrawTraining(); break;
                case "style": DrawStyle(); break;
                case "arms": DrawArms(); break;
                case "gear": DrawGear(); break;
                case "look": DrawLook(); break;
                case "hair": DrawHair(); break;
                default: DrawReady(); break;
            }
        }

        /// <summary>The man's cost (what Battle Mode's setup shows for him), as he now stands (menu.js refreshCost).</summary>
        private void RefreshCost()
        {
            try { _cost.text = Wiz("cost", ("n", Grouped(Math.Round(_creator.CostSilver())))); }
            catch (Exception) { _cost.text = ""; }
        }

        /// <summary>Puts his fighter's code on the clipboard (menu.js copyBuild); where it will not take it, the code is shown to copy by hand.</summary>
        private void CopyCode()
        {
            string code = _creator.Code();
            _copied.style.display = DisplayStyle.Flex;
            try
            {
                GUIUtility.systemCopyBuffer = code;
                _copied.text = _strings.T("muster.set.copied");
            }
            catch (Exception)
            {
                _copied.text = W("copiedBy") + "\n" + code;
            }
        }

        // ---- the controls every step shares ----

        private Button Choice(string name, string text, bool on, Action pressed) => Chip(name, text, on, () => { pressed(); Draw(); });

        /// <summary>A slider with its words; moving it moves only its own words (and the cost), the step is not drawn again. <paramref name="moved"/> is told after each move.</summary>
        private void AddSlider(string name, string title, double least, double most, double value, Action<double> set, Func<double, string> show, Action moved = null)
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
                RefreshCost();
                moved?.Invoke();
            });
            line.Add(slider);
            line.Add(word);
            _body.Add(line);
        }

        /// <summary>A choice of the two-step picker (<see cref="PickSheet"/>): the button says what is chosen, a press opens the picker on it.</summary>
        private Button PickField(string name, string title, string now, PickList list, string chosen, Action<string> set, IReadOnlyList<(string, string)> plain = null) =>
            PickSheet.Field(name, now, () => PickSheet.Open(Root, _strings, title, list, chosen, id => { set(id); Draw(); }, Portraits, plain));

        /// <summary>The roster's browse button (menu.js browse-armour): opens a picker over a roster.</summary>
        private Button Browse(string name, string text, Action open)
        {
            Button button = Flat(name);
            button.text = text;
            button.style.marginTop = 6;
            button.style.alignSelf = Align.FlexStart;
            button.clicked += open;
            return button;
        }

        // ---- the end ----

        private Button SaveButton(string name, string text, int corner)
        {
            Button button = Flat(name);
            button.text = text;
            button.style.marginRight = 10;
            button.clicked += () => Keep(corner);
            return button;
        }

        /// <summary>Keeps the fighter made and puts him in a corner (what Save does); the panel closes. A fighter the store will not keep says so and stays open.</summary>
        public bool Keep(int corner)
        {
            string name = _creator.Save();
            if (name == null)
            {
                _note.text = W("saveFailed");
                return false;
            }
            PickSheet.Close();
            Root.style.display = DisplayStyle.None;
            HeadDone?.Invoke();
            MineChanged?.Invoke();
            Saved?.Invoke(name, corner);
            Closed?.Invoke();
            return true;
        }
    }
}
