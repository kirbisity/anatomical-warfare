using System;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The face customiser: the player's own face as sliders, colours and a face of the game's set, with a live 3D head (<see cref="FacePreview"/>) beside
    /// them. It is not the web's 2000-line screen: the head the game draws takes a made face as a face of the 232, three proportions, five skin details and a
    /// few colours (<see cref="CustomFace"/>), and this shows exactly those. Every change is kept at once (<see cref="CustomFaceStore"/>), so leaving the
    /// screen loses nothing; "Use my face in fights" makes the router hand it to every run (MenuRouter.StartGame), where the man played wears it.
    /// Built in code in the menus' own colours (no layout asset), and drawn again in the other language when the menu's changes.
    /// </summary>
    public sealed class FaceScreen : IDisposable
    {
        private static readonly Localized Title = new Localized("My face", "我的面孔");
        private static readonly Localized BackLabel = new Localized("Back", "返回");
        private static readonly Localized FaceHead = new Localized("Face", "面孔");
        private static readonly Localized PeopleHead = new Localized("People", "族群");
        private static readonly Localized ShapeHead = new Localized("Proportions", "比例");
        private static readonly Localized SkinHead = new Localized("Skin", "皮肤");
        private static readonly Localized LookHead = new Localized("Look", "外貌");
        private static readonly Localized SkinToneHead = new Localized("Skin tone", "肤色");
        private static readonly Localized HairColourHead = new Localized("Hair colour", "发色");
        private static readonly Localized EyesHead = new Localized("Eyes", "眼睛");
        private static readonly Localized BeardHead = new Localized("Facial hair", "胡须");
        private static readonly Localized HairHead = new Localized("Hair style", "发型");
        private static readonly Localized ExpressionHead = new Localized("Expression", "表情");
        private static readonly Localized Randomize = new Localized("Randomize", "随机");
        private static readonly Localized Reset = new Localized("Reset", "重置");
        private static readonly Localized Wear = new Localized("Use my face in fights", "战斗中使用我的面孔");
        private static readonly Localized WearNote = new Localized("The man you play wears it. The fight is fought the same.", "你操控的人物会戴上它，战斗结果不受影响。");
        private static readonly Localized NoHead = new Localized("The head preview is not in this build.", "此版本没有头像预览。");
        private static readonly Dictionary<string, Localized> PoseWords = new Dictionary<string, Localized>
        {
            { "neutral", new Localized("Calm", "平静") }, { "smirk", new Localized("Smirk", "冷笑") }, { "fury", new Localized("Fury", "愤怒") },
            { "shout", new Localized("Shout", "呐喊") }, { "pain", new Localized("Pain", "痛苦") }, { "fear", new Localized("Fear", "恐惧") },
        };

        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Muted = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color Plate = new Color(0.1f, 0.09f, 0.075f, 0.92f);
        private static readonly Color Line = new Color(0.45f, 0.37f, 0.22f, 0.8f);

        private readonly Strings _strings;
        private readonly CustomFaceStore _store;
        private readonly FacePreview _preview;
        private readonly IVisualElementScheduledItem _redraw;
        private readonly List<string> _faceIds = new List<string>();
        private readonly List<string> _sets = new List<string>();
        private CustomFace _face;
        private bool _worn;
        private string _pose = "neutral";
        private IVisualElementScheduledItem _rebuild;
        private Image _picture;
        private VisualElement _panel;
        private bool _dragging;
        private float _dragFrom;
        private string _setShown;

        public FaceScreen(Strings strings, CustomFaceStore store, FacePreview preview)
        {
            _strings = strings;
            _store = store;
            _preview = preview;
            _face = store.Load();
            _worn = store.Worn;
            if (preview?.Data != null)
            {
                foreach (string id in preview.Data.FaceIds) _faceIds.Add(id); // js-for-of
                foreach (string set in preview.Data.FaceSets) if (!_sets.Contains(set)) _sets.Add(set); // js-for-of
            }
            if (!_faceIds.Contains(_face.FaceId) && _faceIds.Count > 0) _face.FaceId = _faceIds[0];
            _setShown = SetOf(_face.FaceId);
            Root = new VisualElement { name = "face-screen" };
            Root.StretchToParentSize();
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.paddingLeft = Root.style.paddingRight = 28;
            Root.style.paddingTop = 20;
            Root.style.paddingBottom = 16;
            _strings.LangChanged += Bind;
            Bind();
            _redraw = Root.schedule.Execute(() => { if (_dragging) _preview?.Render(); }).Every(33);
        }

        public VisualElement Root { get; }

        public event Action Back;

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            _redraw?.Pause();
            _rebuild?.Pause();
            Keep();
            _preview?.Dispose();
        }

        private string SetOf(string faceId)
        {
            int at = _preview?.Data != null ? _preview.Data.IndexOf(faceId) : -1;
            return at >= 0 ? _preview.Data.FaceSets[at] : "";
        }

        private void Keep() => _store.Keep(_face, _worn);

        // A change: kept at once, and the head drawn again a moment after the last (building a head is not a frame's work).
        private void Changed()
        {
            Keep();
            _rebuild?.Pause();
            _rebuild = Root.schedule.Execute(ShowHead);
            _rebuild.ExecuteLater(120);
        }

        private void ShowHead() => _preview?.Show(_face, _pose);

        private void Bind()
        {
            Lang lang = _strings.Lang;
            Root.Clear();
            Root.Add(Header(lang));
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.marginTop = 12;
            Root.Add(body);
            body.Add(PreviewColumn(lang));
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "face-controls" };
            scroll.style.flexGrow = 1;
            scroll.style.marginLeft = 20;
            _panel = scroll.contentContainer;
            body.Add(scroll);
            Controls(lang);
            ShowHead();
        }

        private VisualElement Header(Lang lang)
        {
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            var back = Chip(BackLabel.Pick(lang), false, () => Back?.Invoke());
            back.name = "face-back";
            head.Add(back);
            var title = new Label(Title.Pick(lang).ToUpperInvariant()) { name = "face-title" };
            title.style.fontSize = 26;
            title.style.color = Gold;
            title.style.marginLeft = 18;
            head.Add(title);
            return head;
        }

        private VisualElement PreviewColumn(Lang lang)
        {
            var column = new VisualElement();
            column.style.width = 440;
            column.style.flexShrink = 0;
            if (_preview == null)
            {
                column.Add(Note(NoHead.Pick(lang)));
                return column;
            }
            _picture = new Image { image = _preview.Texture, scaleMode = ScaleMode.ScaleToFit, name = "face-preview" };
            _picture.style.width = 440;
            _picture.style.height = 440;
            _picture.style.borderTopWidth = _picture.style.borderBottomWidth = _picture.style.borderLeftWidth = _picture.style.borderRightWidth = 1;
            _picture.style.borderTopColor = _picture.style.borderBottomColor = _picture.style.borderLeftColor = _picture.style.borderRightColor = Line;
            // dragging across the head turns it
            _picture.RegisterCallback<PointerDownEvent>(e => { _dragging = true; _dragFrom = e.position.x; _picture.CapturePointer(e.pointerId); });
            _picture.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_dragging) return;
                _preview.Yaw = Mathf.Clamp(_preview.Yaw + (e.position.x - _dragFrom) * 0.4f, -100f, 100f);
                _dragFrom = e.position.x;
            });
            _picture.RegisterCallback<PointerUpEvent>(e => { _dragging = false; _picture.ReleasePointer(e.pointerId); _preview.Render(); });
            column.Add(_picture);
            column.Add(Heading(ExpressionHead.Pick(lang)));
            var poses = new VisualElement();
            poses.style.flexDirection = FlexDirection.Row;
            poses.style.flexWrap = Wrap.Wrap;
            foreach (string pose in FacePreview.PoseNames) // js-for-of
            {
                string key = pose;
                poses.Add(Chip(PoseWords[key].Pick(lang), key == _pose, () => { _pose = key; Bind(); }));
            }
            column.Add(poses);
            return column;
        }

        private void Controls(Lang lang)
        {
            // presets: a people, then one of its faces
            _panel.Add(Heading(PeopleHead.Pick(lang)));
            var peoples = Row();
            foreach (string set in _sets) // js-for-of
            {
                string chosen = set;
                peoples.Add(Chip(SetWord(set), set == _setShown, () =>
                {
                    _setShown = chosen;
                    string first = FirstFaceOf(chosen);
                    if (first != null) _face.FaceId = first;
                    Changed();
                    Bind();
                }));
            }
            _panel.Add(peoples);
            _panel.Add(Heading(FaceHead.Pick(lang)));
            var faces = Row();
            for (int i = 0; i < _faceIds.Count; i++)
            {
                if (_preview.Data.FaceSets[i] != _setShown) continue;
                string id = _faceIds[i];
                faces.Add(Thumb(i, id == _face.FaceId, () => { _face.FaceId = id; Changed(); Bind(); }));
            }
            _panel.Add(faces);

            _panel.Add(Heading(ShapeHead.Pick(lang)));
            foreach (FaceSlider slider in CustomFace.Sliders) if (slider.Group == "shape") _panel.Add(SliderRow(slider, lang)); // js-for-of
            _panel.Add(Heading(SkinHead.Pick(lang)));
            foreach (FaceSlider slider in CustomFace.Sliders) if (slider.Group == "skin") _panel.Add(SliderRow(slider, lang)); // js-for-of

            _panel.Add(Heading(SkinToneHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.SkinTones, _face.Skin, v => _face.Skin = v, lang, colours: true));
            _panel.Add(Heading(HairColourHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.HairColors, _face.Hair, v => _face.Hair = v, lang, colours: true));
            _panel.Add(Heading(EyesHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.EyeColors, _face.EyeColor, v => _face.EyeColor = v, lang, colours: true));
            _panel.Add(Heading(BeardHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.FacialHairs, _face.FacialHair, v => _face.FacialHair = v, lang, colours: false));
            _panel.Add(Heading(HairHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.HairStyles, _face.HairStyle, v => _face.HairStyle = v, lang, colours: false));

            var actions = Row();
            actions.style.marginTop = 16;
            actions.Add(Chip(Randomize.Pick(lang), false, () =>
            {
                _face = CustomFace.Made(Environment.TickCount, _faceIds);
                _setShown = SetOf(_face.FaceId);
                Changed();
                Bind();
            }));
            actions.Add(Chip(Reset.Pick(lang), false, () =>
            {
                _face = new CustomFace();
                if (_faceIds.Count > 0 && !_faceIds.Contains(_face.FaceId)) _face.FaceId = _faceIds[0];
                _setShown = SetOf(_face.FaceId);
                Changed();
                Bind();
            }));
            _panel.Add(actions);

            var wear = new Toggle(Wear.Pick(lang)) { value = _worn, name = "face-wear" };
            wear.style.marginTop = 14;
            wear.labelElement.style.color = Gold;
            wear.RegisterValueChangedCallback(e => { _worn = e.newValue; Keep(); });
            _panel.Add(wear);
            _panel.Add(Note(WearNote.Pick(lang)));
        }

        private VisualElement SliderRow(FaceSlider slider, Lang lang)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 4;
            var label = new Label(slider.Title.Pick(lang));
            label.style.width = 130;
            label.style.color = Muted;
            row.Add(label);
            var control = new Slider((float)slider.Min, (float)slider.Max) { value = (float)_face.Get(slider.Key), name = "face-slider-" + slider.Key };
            control.style.flexGrow = 1;
            control.RegisterValueChangedCallback(e => { _face.Set(slider.Key, e.newValue); Changed(); });
            row.Add(control);
            return row;
        }

        private VisualElement Swatches(IReadOnlyList<FaceChoice> choices, string held, Action<string> pick, Lang lang, bool colours)
        {
            var row = Row();
            foreach (FaceChoice choice in choices) // js-for-of
            {
                FaceChoice c = choice;
                VisualElement chip = Chip(choice.Title.Pick(lang), choice.Value == held, () => { pick(c.Value); Changed(); Bind(); });
                if (colours && choice.Swatch.Length > 0)
                {
                    var dot = new VisualElement();
                    dot.style.width = dot.style.height = 12;
                    dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 6;
                    dot.style.backgroundColor = ColorOf(choice.Swatch);
                    dot.style.marginRight = 6;
                    chip.style.flexDirection = FlexDirection.Row;
                    chip.style.alignItems = Align.Center;
                    chip.Insert(0, dot);
                }
                row.Add(chip);
            }
            return row;
        }

        private static Color ColorOf(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.grey;

        // A face's thumbnail (the data's little RGB picture of it) as a button.
        private VisualElement Thumb(int index, bool on, Action pick)
        {
            var button = new Button(pick) { name = "face-" + _faceIds[index] };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.width = 64;
            button.style.height = 64;
            button.style.marginRight = 6;
            button.style.marginTop = 6;
            button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = button.style.paddingBottom = 0;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = on ? 3 : 1;
            Color edge = on ? Gold : Line;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = edge;
            Texture2D picture = ThumbOf(index);
            if (picture != null) button.style.backgroundImage = new StyleBackground(picture);
            button.tooltip = _faceIds[index];
            return button;
        }

        private readonly Dictionary<int, Texture2D> _thumbs = new Dictionary<int, Texture2D>();

        private Texture2D ThumbOf(int index)
        {
            if (_thumbs.TryGetValue(index, out Texture2D made)) return made;
            FaceData data = _preview.Data;
            int w = data.ThumbWidth, h = data.ThumbHeight;
            byte[] raw = data.Thumbs[index];
            if (raw == null || raw.Length < w * h * 3) return _thumbs[index] = null;
            // (the file's rows run top down; a texture's run bottom up)
            var flipped = new byte[raw.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(raw, (h - 1 - y) * w * 3, flipped, y * w * 3, w * 3);
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.LoadRawTextureData(flipped);
            texture.Apply();
            return _thumbs[index] = texture;
        }

        private string FirstFaceOf(string set)
        {
            for (int i = 0; i < _faceIds.Count; i++) if (_preview.Data.FaceSets[i] == set) return _faceIds[i];
            return null;
        }

        // A set's name as a person reads it: "westAfrican" -> "West African".
        private static string SetWord(string set)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < set.Length; i++)
            {
                if (i > 0 && char.IsUpper(set[i])) text.Append(' ');
                text.Append(i == 0 ? char.ToUpperInvariant(set[i]) : set[i]);
            }
            return text.ToString();
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        private static Label Heading(string text)
        {
            var label = new Label(text.ToUpperInvariant());
            label.style.color = Gold;
            label.style.fontSize = 13;
            label.style.marginTop = 14;
            label.style.marginBottom = 4;
            return label;
        }

        private static Label Note(string text)
        {
            var label = new Label(text);
            label.style.color = Muted;
            label.style.fontSize = 12;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 4;
            return label;
        }

        private static Button Chip(string text, bool on, Action click)
        {
            var chip = new Button(click) { text = text };
            chip.RemoveFromClassList(Button.ussClassName);
            chip.style.marginRight = 6;
            chip.style.marginTop = 6;
            chip.style.paddingLeft = chip.style.paddingRight = 10;
            chip.style.paddingTop = chip.style.paddingBottom = 4;
            chip.style.color = on ? new Color(0.1f, 0.08f, 0.05f) : Gold;
            chip.style.backgroundColor = on ? Gold : Plate;
            chip.style.borderTopWidth = chip.style.borderBottomWidth = chip.style.borderLeftWidth = chip.style.borderRightWidth = 1;
            chip.style.borderTopColor = chip.style.borderBottomColor = chip.style.borderLeftColor = chip.style.borderRightColor = Line;
            return chip;
        }
    }
}
