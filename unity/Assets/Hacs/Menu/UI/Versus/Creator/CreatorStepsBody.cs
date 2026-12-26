using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using static Hacs.Menu.UI.CreatorWidgets;

namespace Hacs.Menu.UI
{
    // The first four steps: who he is, his body, what he eats, how he trains (menu.js stepWho, stepBody, stepEating, stepTraining).
    public sealed partial class VersusCreatorPanel
    {
        private VisualElement _statsBox;

        // ---- who ----

        private void DrawWho()
        {
            if (_was == null) _body.Add(Heading(Wiz("name")));
            var name = new TextField { name = "creator-name", value = _creator.Name, maxLength = FighterCreator.NameMost };
            name.RegisterValueChangedCallback(e => { _creator.Name = e.newValue; RefreshPreview(); });
            if (_was == null) _body.Add(name);

            _body.Add(Heading(Wiz("sex")));
            VisualElement sexes = Row();
            foreach (string sex in new[] { "male", "female" }) // js-for-of
            {
                string each = sex;
                sexes.Add(Choice("sex-" + each, each == "male" ? Wiz("man") : Wiz("woman"), each == _creator.Sex, () => _creator.SetSex(each)));
            }
            _body.Add(sexes);

            AddSlider("age", Wiz("age"), FighterCreator.AgeLeast, FighterCreator.AgeMost, _creator.Age, _creator.SetAge, v => Wiz("years", ("n", Num(v))));

            // The unit roster as a picker: a unit's build copied into him (only those who fight in a style a fighter may).
            _body.Add(PickField("browse-units", _strings.T("roster.units.browse"), _strings.T("roster.units.browse"), _creator.UnitPicks(), null, id => _creator.UseUnit(id)));

            // The fighter he is made from, found as the corners find theirs: region, people, then the people's own fighters in their pictures. Turning them changes nothing
            // of him till the button says so.
            if (Peoples != null) DrawPeoples();
            Button deal = Browse("deal-another", W("randomise"), () => { _creator.Start(); WearKeptFace(); Draw(); });
            if (_was == null) _body.Add(deal);

            _body.Add(Heading(W("made")));
            IReadOnlyList<string> mine = _creator.Mine();
            if (mine.Count == 0) _body.Add(Note(W("madeNone")));
            foreach (string kept in mine) // js-for-of
            {
                string each = kept;
                VisualElement line = Row();
                line.style.alignItems = Align.Center;
                var label = new Label(_strings.Name(each)) { name = "made-" + each };
                label.style.color = each == _creator.EditingName ? Gold : Dim;
                label.style.marginRight = 10;
                line.Add(label);
                if (_was != null)
                {
                    line.Add(Chip("use-" + each, W("useMade"), false, () => { _creator.UseMade(each); Draw(); }));
                    _body.Add(line);
                    continue;
                }
                line.Add(Chip("edit-" + each, W("edit"), false, () => { _creator.Editing(each); _step = 0; _note.text = ""; Draw(); }));
                line.Add(Chip("delete-" + each, W("delete"), false, () => { _creator.Delete(each); MineChanged?.Invoke(); Draw(); }));
                _body.Add(line);
            }
        }

        private PickerCorner _from;

        private void DrawPeoples()
        {
            _from ??= new PickerCorner(Peoples, Peoples.Faction(_creator.CultureKey) != null ? _creator.CultureKey : Peoples.StartFactions[0]);
            _body.Add(Heading(W("startFrom")));
            var tabs = new CornerPicker(_strings, Peoples, _from, Portraits);
            tabs.Root.name = "creator-peoples";
            tabs.Root.style.maxWidth = 760;
            _body.Add(tabs.Root);
            var name = new Label { name = "from-name" };
            name.style.color = Gold;
            name.style.fontSize = 20;
            Label line = Note("", "from-line");
            Button use = Flat("use-from");
            use.style.alignSelf = Align.FlexStart;
            use.style.marginTop = 6;
            use.style.marginBottom = 6;
            use.clicked += () => { _creator.UseFighter(_from.Choice); Draw(); };
            _body.Add(name);
            _body.Add(line);
            _body.Add(use);
            void Say()
            {
                name.text = _strings.Name(_from.Card.Title);
                line.text = _strings.NameLine(_from.Card.Line);
                use.text = W("useFrom").Replace("{name}", _strings.Name(_from.Card.Title));
            }
            tabs.Changed += Say;
            tabs.Refresh();
            Say();
        }

        // ---- body ----

        private void DrawBody()
        {
            AddSlider("height", Wiz("height"), FighterCreator.HeightLeast, FighterCreator.HeightMost, _creator.HeightCm, _creator.SetHeight, v => Num(v) + " cm", RefreshStats);
            _body.Add(Heading(Wiz("frame")));
            VisualElement frames = Row();
            foreach (string frame in FighterCreator.Frames) // js-for-of
            {
                string each = frame;
                frames.Add(Chip("frame-" + each, Wiz("frame." + each), each == _creator.Frame, () => { _creator.SetFrame(each); Draw(); }));
            }
            _body.Add(frames);
            AddStats();
        }

        /// <summary>The stats his body makes (menu.js stats()): weight, body fat, bench and sprint, drawn again as a slider moves.</summary>
        private void AddStats()
        {
            _statsBox = new VisualElement { name = "creator-stats" };
            _statsBox.style.marginTop = 10;
            _body.Add(_statsBox);
            RefreshStats();
        }

        private void RefreshStats()
        {
            if (_statsBox == null) return;
            _statsBox.Clear();
            CreatorStats stats;
            try { stats = _creator.Stats(); }
            catch (Exception) { return; }
            foreach ((string name, string text) in new[]
            {
                (Wiz("weight"), Num(stats.Weight) + " kg"), (Wiz("bodyFat"), Num(stats.BodyFat * 100) + "%"),
                (Wiz("bench"), Num(stats.Bench) + " kg"), (Wiz("sprint"), stats.Sprint.ToString("0.00", CultureInfo.InvariantCulture) + " s"),
            }) // js-for-of
            {
                VisualElement line = Row();
                line.style.justifyContent = Justify.SpaceBetween;
                var left = new Label(name) { };
                left.style.color = Dim;
                var right = new Label(text);
                right.style.color = Gold;
                line.Add(left);
                line.Add(right);
                _statsBox.Add(line);
            }
        }

        // ---- eating ----

        private void DrawEating()
        {
            _body.Add(Note(Wiz("fatHint")));
            _body.Add(Heading(Wiz("eating")));
            EatingScale scale = _creator.Eating;
            var line = Row();
            line.style.alignItems = Align.Center;
            var word = new Label(Wiz("kcal", ("n", Grouped(_creator.Calories)))) { name = "calories-value" };
            word.style.color = Dim;
            word.style.minWidth = 150;
            var slider = new SliderInt(0, EatingScale.Positions) { name = "calories", value = scale.ToPosition(_creator.Calories) };
            slider.style.flexGrow = 1;
            slider.style.minWidth = 240;
            slider.RegisterValueChangedCallback(e =>
            {
                double kcal = scale.ToValue(e.newValue);
                _creator.SetCalories(kcal);
                word.text = Wiz("kcal", ("n", Grouped(_creator.Calories)));
                RefreshCost();
                RefreshStats();
            });
            line.Add(slider);
            line.Add(word);
            _body.Add(line);
            AddStats();
        }

        // ---- training ----

        private void DrawTraining()
        {
            var curve = new CurveElement { name = "training-curve" };
            AddSlider("exercise", Wiz("training.label"), 0, 1, _creator.Exercise, _creator.SetExercise, v => Wiz("hours", ("n", Num(_creator.Hours(v)))), () => ShowCurve(curve));
            _body.Add(Heading(Wiz("curve.title")));
            _body.Add(curve);
            var legend = Row();
            legend.Add(Tag(Wiz("curve.bench"), new Color(0.93f, 0.78f, 0.4f)));
            legend.Add(Tag(Wiz("curve.fat"), new Color(0.85f, 0.4f, 0.35f)));
            legend.Add(Tag(Wiz("curve.past"), new Color(0.85f, 0.4f, 0.35f, 0.5f)));
            _body.Add(legend);
            var hint = Note("", "curve-hint");
            _body.Add(hint);
            curveHint = hint;
            ShowCurve(curve);
        }

        private Label curveHint;

        private static Label Tag(string text, Color colour)
        {
            var tag = new Label(text);
            tag.style.color = colour;
            tag.style.fontSize = 12;
            tag.style.marginRight = 12;
            return tag;
        }

        private void ShowCurve(CurveElement curve)
        {
            IReadOnlyList<CurvePoint> points;
            try { points = _creator.TrainingCurve(); }
            catch (Exception) { return; }
            curve.Show(points, _creator.Exercise);
            CurvePoint peak = CurveElement.Peak(points);
            string hours = Num(_creator.Hours(peak.Exercise));
            if (curveHint != null) curveHint.text = _creator.Exercise > peak.Exercise + 0.02 ? Wiz("curve.over", ("hours", hours)) : Wiz("curve.under");
        }
    }
}
