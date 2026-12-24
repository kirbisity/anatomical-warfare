using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using static Hacs.Menu.UI.CreatorWidgets;

namespace Hacs.Menu.UI
{
    // Look, hair and ready (menu.js stepLook, stepHair, stepReady): a face shaped (the face customiser's own record), origin, skin, eyes; hair, its colour, facial hair;
    // and the summary with the weight, fat, origin and headgear.
    public sealed partial class VersusCreatorPanel
    {
        // ---- look ----

        private void DrawLook()
        {
            CreatorLook look = _creator.Look;
            CustomFace face = _creator.Face;
            _body.Add(Heading(_strings.T("face.title")));
            VisualElement chips = Row();
            // (two buttons said "Shape the face": where the face screen is there, that is the one)
            if (face != null || EditFace == null) chips.Add(Chip("face-custom", face != null ? _strings.T("face.customOn") : _strings.T("face.custom"), face != null, () => { if (face == null) _creator.ShapeFace(); Draw(); }));
            if (face != null) chips.Add(Chip("face-custom-off", _strings.T("face.customOff"), false, () => { _creator.DropFace(); Draw(); }));
            // the web's full editor (sliders, ancestry, makeup) on this fighter's face: the screen hands the face shaped back
            if (EditFace != null) chips.Add(Chip("face-edit", _strings.T("face.edit"), false, () => EditFace(face ?? _creator.ShapeFace(), shaped => { _creator.SetFace(shaped); Draw(); })));
            _body.Add(chips);
            if (face != null) DrawFaceEditor(face);

            if (look.HasOrigin)
            {
                _body.Add(Heading(Wiz("origin")));
                var words = new List<string>();
                var keys = new List<string>();
                foreach (CreatorGroup group in _creator.Origins()) // js-for-of
                    foreach (CreatorChoice choice in group.Choices) // js-for-of
                    {
                        words.Add(_strings.Name(group.Name) + " · " + _strings.Name(choice.Name));
                        keys.Add(choice.Key);
                    }
                int at = keys.IndexOf(look.Origin);
                _body.Add(Drop("look-origin", words, at < 0 ? 0 : at, picked => { _creator.SetOrigin(keys[picked]); Draw(); }));
            }

            _body.Add(Heading(Wiz("skin")));
            var line = Row();
            line.style.alignItems = Align.Center;
            var tone = new Label(Opt(FighterCreator.SkinTones[(int)Math.Max(0, Math.Min(FighterCreator.SkinTones.Count - 1, Math.Round(look.Shade)))])) { name = "skin-value" };
            tone.style.color = Dim;
            tone.style.minWidth = 150;
            var slider = new Slider((float)look.ShadeLeast, (float)look.ShadeMost) { name = "skin", value = (float)look.Shade };
            slider.style.flexGrow = 1;
            slider.style.minWidth = 240;
            slider.RegisterValueChangedCallback(e =>
            {
                _creator.SetShade(Math.Round(e.newValue * 20) / 20); // (the web's step: 0.05 of a tone)
                tone.text = Opt(FighterCreator.SkinTones[(int)Math.Max(0, Math.Min(FighterCreator.SkinTones.Count - 1, Math.Round(_creator.Look.Shade)))]);
            });
            line.Add(slider);
            line.Add(tone);
            _body.Add(line);

            _body.Add(Heading(Wiz("eyes")));
            VisualElement eyes = Row();
            foreach (string eye in FighterCreator.EyeColours) // js-for-of
            {
                string each = eye;
                eyes.Add(Choice("eyes-" + each, Opt(each), each == look.Eyes, () => _creator.SetEyes(each)));
            }
            _body.Add(eyes);
        }

        /// <summary>The face being shaped (the customiser's: a face of the game's set, three proportions, five skin details): kept at once with him.</summary>
        private void DrawFaceEditor(CustomFace face)
        {
            IReadOnlyList<string> ids = _creator.FaceIds();
            if (ids.Count > 1)
            {
                _body.Add(Heading(W("faceId")));
                VisualElement faces = Row();
                for (int i = 0; i < ids.Count; i++)
                {
                    string id = ids[i];
                    faces.Add(Chip("face-id-" + id, (i + 1).ToString(CultureInfo.InvariantCulture), id == face.FaceId, () => { face.FaceId = id; _creator.SetFace(face); Draw(); }));
                }
                _body.Add(faces);
            }
            foreach (string group in new[] { "shape", "skin" }) // js-for-of
            {
                _body.Add(Heading(W(group == "shape" ? "faceShape" : "faceSkin")));
                foreach (FaceSlider slider in CustomFace.Sliders) // js-for-of
                {
                    if (slider.Group != group) continue;
                    FaceSlider each = slider;
                    var line = Row();
                    line.style.alignItems = Align.Center;
                    var title = new Label(_strings.Name(each.Title)) { };
                    title.style.color = Dim;
                    title.style.minWidth = 110;
                    var control = new Slider((float)each.Min, (float)each.Max) { name = "face-" + each.Key, value = (float)face.Get(each.Key) };
                    control.style.flexGrow = 1;
                    control.style.minWidth = 200;
                    control.RegisterValueChangedCallback(e => { face.Set(each.Key, e.newValue); _creator.SetFace(face); HeadSoon(); });
                    line.Add(title);
                    line.Add(control);
                    _body.Add(line);
                }
            }
        }

        // ---- hair ----

        private void DrawHair()
        {
            CreatorLook look = _creator.Look;
            _body.Add(Heading(Wiz("hair")));
            IReadOnlyList<string> styles = _creator.HairStyles;
            var words = new List<string>();
            foreach (string style in styles) words.Add(_strings.T("builder.hair." + style)); // js-for-of
            int at = -1;
            for (int i = 0; i < styles.Count; i++) if (styles[i] == look.HairStyle) at = i;
            _body.Add(Drop("hair-style", words, at, picked => { _creator.SetHairStyle(styles[picked]); Draw(); }));

            _body.Add(Heading(Wiz("hairColour")));
            VisualElement colours = Row();
            foreach (FaceChoice colour in CustomFace.HairColors) // js-for-of
            {
                if (colour.Value.Length == 0) continue;
                string hex = colour.Value;
                colours.Add(Swatch("hair-colour-" + hex.Substring(1), hex, _strings.Name(colour.Title), hex == look.HairColour, () => { _creator.SetHairColour(hex); Draw(); }));
            }
            _body.Add(colours);

            if (look.Sex == "male")
            {
                _body.Add(Heading(Wiz("facialHair")));
                VisualElement beards = Row();
                foreach (string hair in FighterCreator.FacialHairs) // js-for-of
                {
                    string each = hair;
                    beards.Add(Choice("facial-" + each, Opt(each), each == look.FacialHair, () => _creator.SetFacialHair(each)));
                }
                _body.Add(beards);
            }
        }

        // ---- ready ----

        private string StyleWords(string key)
        {
            foreach (CreatorGroup group in _creator.StyleGroups()) // js-for-of
                foreach (CreatorChoice choice in group.Choices) // js-for-of
                    if (choice.Key == key) return _strings.Name(choice.Name);
            return key ?? "";
        }

        private string OriginWords(string key)
        {
            foreach (CreatorGroup group in _creator.Origins()) // js-for-of
                foreach (CreatorChoice choice in group.Choices) // js-for-of
                    if (choice.Key == key) return _strings.Name(choice.Name);
            return key ?? "";
        }

        private void DrawReady()
        {
            CreatorStats stats = _creator.Stats();
            CreatorLook look = _creator.Look;
            CreatorGear gear = _creator.Gear;
            var lines = new List<(string, string)>
            {
                (Wiz("name"), _creator.Name),
                (Wiz("style.label"), StyleWords(_creator.Style)),
                (Wiz("body.label"), Wiz("bodyLine", ("sex", look.Sex == "male" ? Wiz("man") : Wiz("woman")), ("age", Num(_creator.Age)), ("height", Num(_creator.HeightCm)),
                    ("weight", Num(stats.Weight)), ("fat", Num(stats.BodyFat * 100)))),
            };
            if (look.HasOrigin) lines.Add((Wiz("origin"), OriginWords(look.Origin)));
            string worn = _strings.Name(gear.SetName);
            if (gear.Headgear != "none")
            {
                foreach (CreatorChoice item in gear.Headgears) // js-for-of
                    if (item.Key == gear.Headgear) worn += (_strings.Lang == Lang.En ? ", " : "，") + _strings.Name(item.Name);
            }
            lines.Add((Wiz("wearing"), worn));
            var sum = new VisualElement { name = "creator-summary" };
            foreach ((string name, string text) in lines) // js-for-of
            {
                VisualElement line = Row();
                line.style.flexWrap = Wrap.NoWrap;
                var key = new Label(name);
                key.style.color = Dim;
                key.style.minWidth = 110;
                var value = new Label(text);
                value.style.color = Gold;
                value.style.fontSize = 16;
                value.style.whiteSpace = WhiteSpace.Normal;
                value.style.flexShrink = 1;
                line.Add(key);
                line.Add(value);
                sum.Add(line);
            }
            _body.Add(sum);
            VisualElement buttons = Row();
            buttons.style.marginTop = 12;
            buttons.Add(SaveButton("save-red", W("saveRed"), 0));
            buttons.Add(SaveButton("save-blue", W("saveBlue"), 1));
            _body.Add(buttons);
        }
    }
}
