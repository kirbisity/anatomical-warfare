using System;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Menu.UI;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The face customiser: the web's editor (src/faceui) as one screen. The face is a <see cref="FaceSculpt"/> (ancestry, sex, 38 shape and 5 surface sliders, makeup),
    /// every change of it goes through <see cref="FaceEditor"/> and is kept at once (<see cref="CustomFaceStore"/>, as <see cref="CustomFace.Sculpt"/>), so the fight is handed it
    /// and leaving the screen loses nothing. Beside the sculpt the hair style and colours, eyes and facial hair stay the fields of <see cref="CustomFace"/> (the web keeps hair
    /// beside the face). A live 3D head (<see cref="FacePreview"/>) is drawn from the face's photo or ancestry pick; the sculpt's own deformation of that head is the head side's
    /// (docs: FACE-SCREEN.md). Opened from Settings it edits the player's own face; opened with a start face and a callback (<c>edit</c>) from a fighter's creator it edits that
    /// fighter's face and hands it back with "Use this face". Built in code in the menus' own colours, drawn again in the other language when the menu's changes.
    /// This part: the state, the layout (a row on a wide screen, a column on a phone) and the left side (the head, its views and expressions); the controls are in FaceScreen.Controls.cs.
    /// </summary>
    public sealed partial class FaceScreen : IDisposable
    {
        private static readonly Localized Title = new Localized("My face", "我的面孔");
        private static readonly Localized BackLabel = new Localized("Back", "返回");
        private static readonly Localized SkinToneHead = new Localized("Skin tone", "肤色");
        private static readonly Localized HairColourHead = new Localized("Hair colour", "发色");
        private static readonly Localized EyesHead = new Localized("Eyes", "眼睛");
        private static readonly Localized BeardHead = new Localized("Facial hair", "胡须");
        private static readonly Localized ExpressionHead = new Localized("Expression", "表情");
        private static readonly Localized WearNote = new Localized("The man you play wears it. The fight is fought the same.", "你操控的人物会戴上它，战斗结果不受影响。");
        private static readonly Localized NoHead = new Localized("The head preview is not in this build.", "此版本没有头像预览。");
        private static readonly Dictionary<string, Localized> PoseWords = new Dictionary<string, Localized>
        {
            { "neutral", new Localized("Calm", "平静") }, { "smirk", new Localized("Smirk", "冷笑") }, { "fury", new Localized("Fury", "愤怒") },
            { "shout", new Localized("Shout", "呐喊") }, { "pain", new Localized("Pain", "痛苦") }, { "fear", new Localized("Fear", "恐惧") },
        };

        /// <summary>The three views (face.view.*): the head's turn about the vertical, degrees.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, float>> Views = new[]
        {
            new KeyValuePair<string, float>("front", 0f), new KeyValuePair<string, float>("threeQuarter", 35f), new KeyValuePair<string, float>("side", 90f),
        };

        /// <summary>A screen narrower than this (in panel pixels) stacks the head over the controls (a phone held upright or a small window).</summary>
        public const float NarrowWidth = 820f;

        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Muted = new Color(0.75f, 0.72f, 0.66f);
        private static readonly Color Plate = new Color(0.1f, 0.09f, 0.075f, 0.92f);
        private static readonly Color Line = new Color(0.45f, 0.37f, 0.22f, 0.8f);
        private static readonly Color Dark = new Color(0.1f, 0.08f, 0.05f);

        private readonly Strings _strings;
        private readonly CustomFaceStore _store;
        private readonly FacePreview _preview;
        private readonly IVisualElementScheduledItem _redraw;
        private readonly List<string> _faceIds = new List<string>();
        private readonly List<string> _sets = new List<string>();
        private readonly Action<CustomFace> _handBack;   // set where the screen edits a fighter's face (it opened with a start face): "Use this face" calls it
        private readonly HashSet<string> _open = new HashSet<string>();   // the groups shown open
        private CustomFace _face;
        private FaceSculpt _sculpt;
        private bool _worn;
        private bool _dirty;
        private string _pose = "neutral";
        private float _yaw = 20f;
        private IVisualElementScheduledItem _rebuild;
        private Image _picture;
        private VisualElement _panel, _body, _previewColumn;
        private ScrollView _scroll;
        private bool _dragging;
        private float _dragFrom;
        private string _setShown;

        /// <param name="start">The face to edit when the screen is opened for a fighter, or null for the player's own (kept in <paramref name="store"/>).</param>
        /// <param name="handBack">Called with the face when "Use this face" is pressed (the fighter's creator keeps it); null for the player's own face.</param>
        public FaceScreen(Strings strings, CustomFaceStore store, FacePreview preview, CustomFace start = null, Action<CustomFace> handBack = null)
        {
            _strings = strings;
            _store = store;
            _preview = preview;
            _handBack = handBack;
            _face = start != null ? start.Copy() : store.Load();
            _worn = store.Worn;
            _sculpt = _face.Sculpt != null ? _face.Sculpt.Copy() : FaceSculpt.Default();
            if (preview?.Data != null)
            {
                foreach (string id in preview.Data.FaceIds) _faceIds.Add(id); // js-for-of
                foreach (string set in preview.Data.FaceSets) if (!_sets.Contains(set)) _sets.Add(set); // js-for-of
            }
            if (!_faceIds.Contains(_face.FaceId) && _faceIds.Count > 0) _face.FaceId = _faceIds[0];
            _setShown = SetOf(_face.FaceId);
            _open.Add(FaceSculpt.Groups[0]);
            Root = new VisualElement { name = "face-screen" };
            Root.StretchToParentSize();
            Root.style.flexDirection = FlexDirection.Column;
            Root.style.paddingLeft = Root.style.paddingRight = 28;
            Root.style.paddingTop = 20;
            Root.style.paddingBottom = 16;
            _strings.LangChanged += Bind;
            Bind();
            Root.RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            _redraw = Root.schedule.Execute(() => { if (_dragging) { if (_preview != null) _preview.Yaw = _yaw; _preview?.Render(); } }).Every(33);
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>"Copy to a new fighter" was pressed: the face the player now has, for the router to open Deadliest Warrior's creator wearing it.</summary>
        public event Action<CustomFace> NewFighterRequested;

        /// <summary>True where the screen edits a fighter's face (opened from a creator), not the player's own.</summary>
        public bool EditsFighter => _handBack != null;

        /// <summary>The face as it stands (a copy), with its sculpt.</summary>
        public CustomFace Face => _face.Copy();

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            _redraw?.Pause();
            _rebuild?.Pause();
            if (_dirty) Keep();
            _preview?.Dispose();
        }

        private string SetOf(string faceId)
        {
            int at = _preview?.Data != null ? _preview.Data.IndexOf(faceId) : -1;
            return at >= 0 ? _preview.Data.FaceSets[at] : "";
        }

        // The player's own face is kept at once; a fighter's is kept only when the screen hands it back.
        private void Keep()
        {
            if (!EditsFighter) _store.Keep(_face, _worn);
        }

        // A change: kept at once, and the head drawn again a moment after the last (building a head is not a frame's work).
        private void Changed()
        {
            _dirty = true;
            Keep();
            _rebuild?.Pause();
            _rebuild = Root.schedule.Execute(ShowHead);
            _rebuild.ExecuteLater(120);
        }

        /// <summary>
        /// A new sculpt: the face of it (its face id, from the photo or ancestry; the hair, eyes, beard and colours stay as they were), kept and shown. `redraw` builds the controls
        /// again (a preset or a reset changes every row); a slider's own drag does not.
        /// </summary>
        private void Use(FaceSculpt next, bool redraw)
        {
            CustomFace old = _face;
            _sculpt = next;
            _face = CustomFace.FromSculpt(next);
            _face.Skin = old.Skin;
            _face.Hair = old.Hair;
            _face.EyeColor = old.EyeColor;
            _face.FacialHair = old.FacialHair;
            _face.HairStyle = old.HairStyle;
            if (_faceIds.Count > 0 && !_faceIds.Contains(_face.FaceId)) _face.FaceId = _faceIds[0];
            _setShown = SetOf(_face.FaceId);
            Changed();
            if (redraw) Redraw();
        }

        // Builds the controls again where the scroll stood (a rebuild would put it back to the top).
        private void Redraw()
        {
            float at = _scroll != null ? _scroll.scrollOffset.y : 0f;
            Bind();
            if (_scroll != null) _scroll.schedule.Execute(() => _scroll.scrollOffset = new Vector2(0f, at)).ExecuteLater(1);
        }

        private void ShowHead() => _preview?.Show(_face, _pose);

        private void Bind()
        {
            Lang lang = _strings.Lang;
            Root.Clear();
            Root.Add(Header(lang));
            _body = new VisualElement();
            _body.style.flexGrow = 1;
            _body.style.marginTop = 12;
            Root.Add(_body);
            _previewColumn = PreviewColumn(lang);
            _body.Add(_previewColumn);
            _scroll = new ScrollView(ScrollViewMode.Vertical) { name = "face-controls" };
            _scroll.style.flexGrow = 1;
            _scroll.style.flexShrink = 1;
            _panel = _scroll.contentContainer;
            _body.Add(_scroll);
            Controls(lang);
            Arrange();
            ShowHead();
        }

        // Wide: the head left, the controls right. Narrow (a phone): the head over the controls, smaller.
        private void Arrange()
        {
            if (_body == null) return;
            float width = Root.resolvedStyle.width;
            float height = Root.resolvedStyle.height;
            bool narrow = !float.IsNaN(width) && width > 0f && width < NarrowWidth;
            _body.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            float side = 440f;
            if (narrow) side = Mathf.Clamp(Mathf.Min(width - 56f, float.IsNaN(height) || height <= 0f ? 300f : height * 0.38f), 160f, 440f);
            if (narrow) _previewColumn.style.width = StyleKeyword.Auto; else _previewColumn.style.width = side;
            _scroll.style.marginLeft = narrow ? 0 : 20;
            _scroll.style.marginTop = narrow ? 8 : 0;
            if (_picture != null) _picture.style.width = _picture.style.height = side;
        }

        private VisualElement Header(Lang lang)
        {
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            var back = Chip(BackLabel.Pick(lang), false, () => Back?.Invoke());
            back.name = "face-back";
            back.Pad(PadMarks.Back);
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
            column.style.flexShrink = 0;
            if (_preview == null)
            {
                _picture = null;
                column.Add(Note(NoHead.Pick(lang)));
                return column;
            }
            _preview.Yaw = _yaw;
            _picture = new Image { image = _preview.Texture, scaleMode = ScaleMode.ScaleToFit, name = "face-preview" };
            _picture.style.borderTopWidth = _picture.style.borderBottomWidth = _picture.style.borderLeftWidth = _picture.style.borderRightWidth = 1;
            _picture.style.borderTopColor = _picture.style.borderBottomColor = _picture.style.borderLeftColor = _picture.style.borderRightColor = Line;
            // dragging across the head turns it; so does the pad's right stick
            _picture.PadTurn(by => { _yaw = Mathf.Clamp(_yaw + by, -100f, 100f); _preview.Yaw = _yaw; _preview.Render(); });
            _picture.RegisterCallback<PointerDownEvent>(e => { _dragging = true; _dragFrom = e.position.x; _picture.CapturePointer(e.pointerId); });
            _picture.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_dragging) return;
                _yaw = Mathf.Clamp(_yaw + (e.position.x - _dragFrom) * 0.4f, -100f, 100f);
                _dragFrom = e.position.x;
            });
            _picture.RegisterCallback<PointerUpEvent>(e => { _dragging = false; _picture.ReleasePointer(e.pointerId); _preview.Yaw = _yaw; _preview.Render(); });
            column.Add(_picture);
            // the three views (front, three-quarter, side)
            column.Add(Heading(_strings.T("face.views")));
            var views = Row().Pad(PadMarks.Tabs);
            foreach (KeyValuePair<string, float> view in Views) // js-for-of
            {
                float turn = view.Value;
                views.Add(Chip(_strings.T("face.view." + view.Key), Mathf.Abs(_yaw - turn) < 1f, () => { _yaw = turn; _preview.Yaw = turn; _preview.Render(); Bind(); }));
            }
            column.Add(views);
            column.Add(Heading(ExpressionHead.Pick(lang)));
            var poses = Row();
            foreach (string pose in FacePreview.PoseNames) // js-for-of
            {
                string key = pose;
                poses.Add(Chip(PoseWords[key].Pick(lang), key == _pose, () => { _pose = key; Bind(); }));
            }
            column.Add(poses);
            return column;
        }

        // ---- widgets ------------------------------------------------------------------------------------------------------

        private static Color ColorOf(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.grey;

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
            chip.EnableInClassList(PadMarks.On, on);
            chip.style.marginRight = 6;
            chip.style.marginTop = 6;
            chip.style.paddingLeft = chip.style.paddingRight = 10;
            chip.style.paddingTop = chip.style.paddingBottom = 4;
            chip.style.color = on ? Dark : Gold;
            chip.style.backgroundColor = on ? Gold : Plate;
            chip.style.borderTopWidth = chip.style.borderBottomWidth = chip.style.borderLeftWidth = chip.style.borderRightWidth = 1;
            chip.style.borderTopColor = chip.style.borderBottomColor = chip.style.borderLeftColor = chip.style.borderRightColor = Line;
            return chip;
        }
    }
}
