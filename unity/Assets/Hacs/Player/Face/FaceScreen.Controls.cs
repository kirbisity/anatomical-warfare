using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Menu;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Menu.UI;

namespace Hacs.Player.FaceMaker
{
    // The controls of the face screen (the right side): ancestry and sex, random and similar faces, the photo faces, the slider groups, the makeup, the hair and colours,
    // the face as text and as a file, and the hand-offs. Every change of the face is FaceEditor's answer put through FaceScreen.Use.
    public sealed partial class FaceScreen
    {
        /// <summary>The file Download writes and Upload reads (the same text as Copy).</summary>
        public const string FileName = "face-preset.json";

        private static readonly string[] Palette =
        {
            "#c28076", "#a86a5a", "#8a5a58", "#7e4048", "#e04a4a", "#ef8a96", "#d88a80", "#b86a5a",
            "#caa08e", "#d9a892", "#d8b060", "#5a3022", "#2c2828", "#140e12", "#6a3a40", "#9a7a6a",
        };

        private List<FaceSculpt> _similar;
        private string _codeText = "";
        private string _message = "";

        private void Controls(Lang lang)
        {
            // ancestry and sex
            _panel.Add(Heading(_strings.T("face.preset")));
            var ancestry = Row();
            foreach (SculptPreset preset in FaceSculpt.Presets) // js-for-of
            {
                string id = preset.Id;
                Button chip = Chip(preset.Title.Pick(lang), id == _sculpt.Preset, () => Use(_sculpt.WithPreset(id, _sculpt.Sex), true));
                chip.name = "face-preset-" + id;
                ancestry.Add(chip);
            }
            _panel.Add(ancestry);
            _panel.Add(Heading(_strings.T("face.sex")));
            var sexes = Row();
            sexes.Add(SexChip("male", _strings.T("face.male")));
            sexes.Add(SexChip("female", _strings.T("face.female")));
            _panel.Add(sexes);

            // random, similar, reset
            var actions = Row();
            actions.style.marginTop = 6;
            Button random = Chip(_strings.T("face.randomize"), false, () => Use(FaceEditor.KeepMakeup(FaceSculpt.Random(() => UnityEngine.Random.value), _sculpt), true));
            random.name = "face-random";
            random.Pad(PadMarks.Y);
            actions.Add(random);
            Button similar = Chip(_strings.T("face.similar"), _similar != null, () => { _similar = MakeSimilar(); Redraw(); });
            similar.name = "face-similar";
            similar.Pad(PadMarks.X);
            actions.Add(similar);
            Button reset = Chip(_strings.T("face.reset"), false, () => { _similar = null; Use(FaceEditor.KeepMakeup(FaceSculpt.Default(_sculpt.Preset, _sculpt.Sex), _sculpt), true); });
            reset.name = "face-reset";
            actions.Add(reset);
            _panel.Add(actions);
            if (_similar != null) _panel.Add(SimilarGrid());

            Photos(lang);

            // the slider groups (shape, then the surface)
            foreach (SliderGroup group in FaceEditor.SlidersByGroup()) // js-for-of
                _panel.Add(Group(group.Id, _strings.T("face.group." + group.Id), () => GroupBody(group, lang)));
            _panel.Add(Group("makeup", _strings.T("face.group.makeup"), () => MakeupBody(lang)));

            // hair, eyes, beard and the skin tone the head is drawn in
            _panel.Add(Heading(SkinToneHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.SkinTones, _face.Skin, v => _face.Skin = v, lang, colours: true));
            _panel.Add(Heading(HairColourHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.HairColors, _face.Hair, v => _face.Hair = v, lang, colours: true));
            _panel.Add(Heading(EyesHead.Pick(lang)));
            _panel.Add(Swatches(CustomFace.EyeColors, _face.EyeColor, v => _face.EyeColor = v, lang, colours: true));
            if (_sculpt.Sex == "male")
            {
                _panel.Add(Heading(BeardHead.Pick(lang)));
                _panel.Add(Swatches(CustomFace.FacialHairs, _face.FacialHair, v => _face.FacialHair = v, lang, colours: false));
            }
            _panel.Add(Heading(_strings.T("face.hairStyle")));
            _panel.Add(Swatches(CustomFace.HairStyles, _face.HairStyle, v => _face.HairStyle = v, lang, colours: false));

            FileSection();
            HandOffs(lang);
        }

        private Button SexChip(string sex, string text)
        {
            Button chip = Chip(text, _sculpt.Sex == sex, () => Use(_sculpt.WithPreset(_sculpt.Preset, sex), true));
            chip.name = "face-sex-" + sex;
            return chip;
        }

        private List<FaceSculpt> MakeSimilar() => _sculpt.Similar(() => UnityEngine.Random.value, FaceEditor.SimilarCount, FaceEditor.SimilarSpread);

        // A 3 by 3 of variations of this face: a button each (the head is one head, so they are not drawn as heads), and "New set" for another nine.
        private VisualElement SimilarGrid()
        {
            var grid = Row();
            for (int i = 0; i < _similar.Count; i++)
            {
                FaceSculpt variation = _similar[i];
                Button take = Chip((i + 1).ToString(CultureInfo.InvariantCulture), false, () => { _similar = null; Use(variation, true); });
                take.name = "face-similar-" + (i + 1);
                take.tooltip = _strings.T("face.similarPick", Vars("n", (i + 1).ToString(CultureInfo.InvariantCulture)));
                grid.Add(take);
            }
            Button more = Chip(_strings.T("face.similarMore"), false, () => { _similar = MakeSimilar(); Redraw(); });
            more.name = "face-similar-more";
            grid.Add(more);
            return grid;
        }

        private static Dictionary<string, string> Vars(string key, string value) => new Dictionary<string, string> { { key, value } };

        // ---- the photo faces ----------------------------------------------------------------------------------------------

        private void Photos(Lang lang)
        {
            if (_preview?.Data == null || _faceIds.Count == 0) return;
            _panel.Add(Heading(_strings.T("face.photoSet")));
            var peoples = Row();
            foreach (string set in _sets) // js-for-of
            {
                string chosen = set;
                peoples.Add(Chip(SetWord(set), set == _setShown, () => { _setShown = chosen; Redraw(); }));
            }
            _panel.Add(peoples);
            _panel.Add(Heading(_strings.T("face.photo")));
            var faces = Row();
            bool female = _sculpt.Sex == "female";
            int n = 0;
            for (int i = 0; i < _faceIds.Count; i++)
            {
                if (_preview.Data.FaceSets[i] != _setShown || _preview.Data.FaceFemale[i] != female) continue;
                n++;
                string id = _faceIds[i];
                Button thumb = Thumb(i, id == _face.FaceId, () => Use(_sculpt.WithPhoto(id), true));
                thumb.tooltip = _strings.T("face.photoPick", new Dictionary<string, string>
                {
                    { "set", SetWord(_setShown) }, { "sex", _strings.T(female ? "face.female" : "face.male") }, { "n", n.ToString(CultureInfo.InvariantCulture) },
                });
                faces.Add(thumb);
            }
            _panel.Add(faces);
        }

        // ---- the slider groups --------------------------------------------------------------------------------------------

        // A group: a header that opens and closes it, its body drawn when open, and a reset of the group.
        private VisualElement Group(string id, string title, Func<VisualElement> body)
        {
            var box = new VisualElement { name = "face-group-" + id };
            bool open = _open.Contains(id);
            Button head = Chip((open ? "- " : "+ ") + title, open, () => { if (!_open.Add(id)) _open.Remove(id); Redraw(); });
            head.name = "face-group-head-" + id;
            head.style.marginTop = 10;
            box.Add(head);
            if (open) box.Add(body());
            return box;
        }

        private VisualElement GroupBody(SliderGroup group, Lang lang)
        {
            var body = new VisualElement();
            foreach (SculptSlider slider in group.Sliders) body.Add(SculptRow(slider, lang)); // js-for-of
            Button reset = Chip(_strings.T("face.resetGroup"), false, () => Use(FaceEditor.ResetGroup(_sculpt, group.Id), true));
            reset.name = "face-reset-group-" + group.Id;
            body.Add(reset);
            return body;
        }

        /// <summary>
        /// A slider row's name, in a column of its own: it wraps onto a second line where it is longer than the column ("Masculine-Feminine Balance" ran
        /// one line on under its slider), and the slider keeps a gap from it.
        /// </summary>
        private static Label RowLabel(string text)
        {
            var label = new Label(text);
            label.style.width = 130;
            label.style.flexShrink = 0;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.overflow = Overflow.Hidden;
            label.style.marginRight = 8;
            label.style.color = Muted;
            return label;
        }

        private VisualElement SculptRow(SculptSlider slider, Lang lang)
        {
            string name = slider.Title.Pick(lang);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 4;
            row.Add(RowLabel(name));
            var control = new SliderInt(FaceSculpt.Min, FaceSculpt.Max) { value = _sculpt.Get(slider.Id), name = "face-slider-" + slider.Id, tooltip = _strings.T("face.value", Vars("name", name)) };
            control.style.flexGrow = 1;
            control.style.flexShrink = 1;
            control.style.minWidth = 80;
            row.Add(control);
            var number = new Label(control.value.ToString(CultureInfo.InvariantCulture));
            number.style.width = 34;
            number.style.flexShrink = 0;
            number.style.color = Gold;
            number.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(number);
            control.RegisterValueChangedCallback(e =>
            {
                Use(FaceEditor.WithSlider(_sculpt, slider.Id, e.newValue), false);
                number.text = _sculpt.Get(slider.Id).ToString(CultureInfo.InvariantCulture);
            });
            Button reset = Chip("×", false, () =>
            {
                Use(FaceEditor.ResetSlider(_sculpt, slider.Id), false);
                control.SetValueWithoutNotify(_sculpt.Get(slider.Id));
                number.text = _sculpt.Get(slider.Id).ToString(CultureInfo.InvariantCulture);
            });
            reset.name = "face-reset-" + slider.Id;
            reset.Pad(PadMarks.X);   // (X on the slider beside it: left and right there move it)
            reset.tooltip = _strings.T("face.resetSlider", Vars("name", name));
            reset.style.marginTop = 0;
            reset.style.marginLeft = 6;
            reset.style.marginRight = 0;
            row.Add(reset);
            return row;
        }

        // ---- the makeup ---------------------------------------------------------------------------------------------------

        private VisualElement MakeupBody(Lang lang)
        {
            var body = new VisualElement();
            body.Add(Heading(_strings.T("face.makeup.look")));
            var looks = Row();
            foreach (MakeupLook look in FaceMakeup.Looks) // js-for-of
            {
                string id = look.Id;
                Button chip = Chip(look.Title.Pick(lang), id == _sculpt.Makeup.Look, () => Use(FaceEditor.WithMakeupLook(_sculpt, id), true));
                chip.name = "face-look-" + id;
                looks.Add(chip);
            }
            body.Add(looks);
            body.Add(NumberRow(_strings.T("face.makeup.strength"), "face-makeup-strength", 0, 100, (int)Math.Round(_sculpt.Makeup.Strength * 100),
                v => Use(FaceEditor.WithMakeupStrength(_sculpt, v / 100.0), false)));
            foreach (MakeupControl control in FaceEditor.MakeupControls) // js-for-of
            {
                MakeupControl each = control;
                string title = _strings.T("face.makeup." + each.Id);
                if (each.IsColour) body.Add(ColourRow(title, each));
                else body.Add(NumberRow(title, "face-makeup-" + each.Id, each.SpanMin, each.SpanMax, FaceEditor.MakeupControlValue(_sculpt, each),
                    v => Use(FaceEditor.WithMakeupControl(_sculpt, each, v), false)));
            }
            Button reset = Chip(_strings.T("face.makeup.reset"), false, () => Use(FaceEditor.ResetMakeup(_sculpt), true));
            reset.name = "face-makeup-reset";
            body.Add(reset);
            return body;
        }

        private VisualElement NumberRow(string title, string name, int min, int max, int value, Action<int> set)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 4;
            row.Add(RowLabel(title));
            var control = new SliderInt(min, max) { value = value, name = name };
            control.style.flexGrow = 1;
            control.style.flexShrink = 1;
            control.style.minWidth = 80;
            control.RegisterValueChangedCallback(e => set(e.newValue));
            row.Add(control);
            return row;
        }

        // A makeup colour: the swatches of the palette and a field for any '#rrggbb'.
        private VisualElement ColourRow(string title, MakeupControl control)
        {
            var box = new VisualElement();
            var label = new Label(title);
            label.style.color = Muted;
            label.style.marginTop = 6;
            box.Add(label);
            string held = FaceEditor.MakeupControlColour(_sculpt, control);
            var row = Row();
            row.style.alignItems = Align.Center;
            foreach (string hex in Palette) // js-for-of
            {
                string each = hex;
                var dot = new Button(() => { Use(FaceEditor.WithMakeupColour(_sculpt, control, each), true); }) { name = "face-colour-" + control.Id + "-" + each.Substring(1) };
                dot.RemoveFromClassList(Button.ussClassName);
                dot.style.width = dot.style.height = 22;
                dot.style.marginRight = 4;
                dot.style.marginTop = 4;
                dot.style.backgroundColor = ColorOf(each);
                dot.style.borderTopWidth = dot.style.borderBottomWidth = dot.style.borderLeftWidth = dot.style.borderRightWidth = held == each ? 3 : 1;
                dot.style.borderTopColor = dot.style.borderBottomColor = dot.style.borderLeftColor = dot.style.borderRightColor = held == each ? Gold : Line;
                row.Add(dot);
            }
            var field = new TextField { value = held ?? "", name = "face-colour-hex-" + control.Id, maxLength = 7 };
            field.style.width = 90;
            field.style.marginTop = 4;
            void Taken()
            {
                string hex = FaceMakeup.HexOf(field.value);
                if (hex != null && hex != held) Use(FaceEditor.WithMakeupColour(_sculpt, control, hex), true);
                else field.SetValueWithoutNotify(held ?? "");
            }
            field.RegisterCallback<FocusOutEvent>(_ => Taken());
            field.PadSettled(Taken);   // (written on the pad's board, it never has the focus)
            row.Add(field);
            box.Add(row);
            return box;
        }

        // ---- the colours and styles of the look ---------------------------------------------------------------------------

        private VisualElement Swatches(IReadOnlyList<FaceChoice> choices, string held, Action<string> pick, Lang lang, bool colours)
        {
            var row = Row();
            foreach (FaceChoice choice in choices) // js-for-of
            {
                FaceChoice c = choice;
                Button chip = Chip(choice.Title.Pick(lang), choice.Value == held, () => { pick(c.Value); Changed(); Redraw(); });
                if (colours && choice.Swatch.Length > 0)
                {
                    // A colour is shown as its swatch, its name as the tooltip.
                    chip.tooltip = chip.text;
                    chip.text = "";
                    chip.style.width = 30;
                    chip.style.height = 30;
                    chip.style.flexShrink = 0;
                    chip.style.backgroundColor = ColorOf(choice.Swatch);
                }
                row.Add(chip);
            }
            return row;
        }

        // A face's thumbnail (the data's little RGB picture of it) as a button.
        private Button Thumb(int index, bool on, Action pick)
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
            return button;
        }

        private readonly Dictionary<int, Texture2D> _thumbs = new Dictionary<int, Texture2D>();

        private Texture2D ThumbOf(int index)
        {
            if (_thumbs.TryGetValue(index, out Texture2D made)) return made;
            // (face polish: the data's thumbnail is the face's texture map at 16-odd pixels, flattened about the neutral grey: a blank tile with two dots. The
            // face is drawn instead from its albedo map's face, which the photo is laid on front-on, times the face's skin as the head's paint takes it)
            Hacs.Viewer.FaceData data = _preview.Data;
            var albedo = Resources.Load<Texture2D>("Faces/" + _faceIds[index] + "-albedo");
            if (albedo == null) return _thumbs[index] = null;
            const int size = 96;
            RenderTexture target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            // (the face's square on the map: u 0.345..0.655, v 0.13..0.75 from the foot, eyes to chin)
            Graphics.Blit(albedo, target, new Vector2(0.31f, 0.62f), new Vector2(0.345f, 0.13f));
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(target);
            Color skin = SkinOf(_faceIds[index]);
            float neutral = (float)Math.Max(0.05, data.Neutral);
            Color32[] pixels = texture.GetPixels32();
            for (int k = 0; k < pixels.Length; k++)
            {
                Color32 c = pixels[k];
                pixels[k] = new Color32(Scale(c.r, skin.r / neutral), Scale(c.g, skin.g / neutral), Scale(c.b, skin.b / neutral), 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return _thumbs[index] = texture;
        }

        private static byte Scale(byte value, float by) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * by), 0, 255);

        // The skin the manifest gives a photo face (sRGB), a middling skin where it gives none.
        private Color SkinOf(string id)
        {
            string hex = _preview.Manifest?.Of(id)?.Skin;
            return hex != null && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out Color c) ? c : new Color(0.78f, 0.6f, 0.48f);
        }

        // A set's name as a person reads it: "westAfrican" -> "West African", in the language in force.
        private string SetWord(string set) => _strings.Name(MoveNames.Spaced(set, true));

        // ---- the face as text and as a file --------------------------------------------------------------------------------

        /// <summary>The path Download and Upload use (the player's data folder).</summary>
        public static string FilePath() => Path.Combine(Application.persistentDataPath, FileName);

        private void FileSection()
        {
            _panel.Add(Heading(_strings.T("face.file")));
            var field = new TextField { multiline = true, value = _codeText, name = "face-code" };
            field.style.minHeight = 70;
            field.style.whiteSpace = WhiteSpace.Normal;
            field.RegisterValueChangedCallback(e => _codeText = e.newValue);
            _panel.Add(field);
            var buttons = Row();
            buttons.Add(Named(Chip(_strings.T("face.copy"), false, () => { GUIUtility.systemCopyBuffer = _sculpt.ToJson(); _codeText = _sculpt.ToJson(); field.SetValueWithoutNotify(_codeText); Say("face.copied"); }), "face-copy"));
            buttons.Add(Named(Chip(_strings.T("face.paste"), false, () => LoadText(GUIUtility.systemCopyBuffer)), "face-paste"));
            buttons.Add(Named(Chip(_strings.T("face.load"), false, () => LoadText(_codeText)), "face-load"));
            buttons.Add(Named(Chip(_strings.T("face.download"), false, Download), "face-download"));
            buttons.Add(Named(Chip(_strings.T("face.upload"), false, Upload), "face-upload"));
            _panel.Add(buttons);
            _panel.Add(Note(_strings.T("face.codeHolder") + " - " + FilePath()));
            var message = Note(_message);
            message.name = "face-message";
            _panel.Add(message);
        }

        private static Button Named(Button button, string name) { button.name = name; return button; }

        private void Say(string key)
        {
            _message = _strings.T(key);
            Label label = Root.Q<Label>("face-message");
            if (label != null) label.text = _message;
        }

        /// <summary>Reads text as a face (a pasted or loaded preset): a face of it, or the error word's message. True where it was a face.</summary>
        public bool LoadText(string text)
        {
            FaceParse parsed = FaceEditor.ParseText(text);
            if (!parsed.Ok)
            {
                _message = _strings.T(FaceEditor.ErrorKey(parsed.Error));
                Redraw();
                return false;
            }
            _message = _strings.T("face.loaded");
            _codeText = "";
            Use(parsed.Face, true);
            return true;
        }

        private void Download()
        {
            try
            {
                File.WriteAllText(FilePath(), _sculpt.ToJson());
                _message = _strings.T("face.fileSaved", Vars("path", FilePath()));
            }
            catch (Exception e) { Debug.LogWarning("[face] " + e.Message); _message = HudWords.Of(_strings.Lang, "fail.file"); }
            Redraw();
        }

        private void Upload()
        {
            string path = FilePath();
            if (!File.Exists(path)) { _message = _strings.T("face.fileNone", Vars("path", path)); Redraw(); return; }
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception e) { Debug.LogWarning("[face] " + e.Message); _message = HudWords.Of(_strings.Lang, "fail.file"); Redraw(); return; }
            LoadText(text);
        }

        // ---- the hand-offs ------------------------------------------------------------------------------------------------

        private void HandOffs(Lang lang)
        {
            var row = Row();
            row.style.marginTop = 16;
            if (EditsFighter)
            {
                Button use = Chip(_strings.T("face.useHere"), true, () => { _handBack(_face.Copy()); Back?.Invoke(); });
                use.name = "face-use";
                row.Add(use);
            }
            else
            {
                Button copy = Chip(_strings.T("face.copyFighter"), false, () => NewFighterRequested?.Invoke(_face.Copy()));
                copy.name = "face-copy-fighter";
                copy.tooltip = _strings.T("face.copyFighterTitle");
                row.Add(copy);
            }
            _panel.Add(row);
            if (EditsFighter) return;
            var wear = new Toggle(_strings.T("face.wear")) { value = _worn, name = "face-wear" };
            wear.style.marginTop = 14;
            wear.labelElement.style.color = Gold;
            wear.RegisterValueChangedCallback(e => { _worn = e.newValue; _dirty = true; Keep(); });
            _panel.Add(wear);
            _panel.Add(Note(WearNote.Pick(lang)));
        }
    }
}
