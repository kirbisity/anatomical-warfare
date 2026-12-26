using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A custom battle's own tools on the setup screen (custombattle.js): the weather of the ground, a random army by tier (Random: the side picked rolled afresh,
    /// the enemy matched to it by the budget) and the unit editor (fed, armour, women of every man of the unit picked). It only drives the
    /// <see cref="MusterSheet"/> (what each does is the sheet's, and tested there); `Changed` says the men or their cost moved, for the screen to draw again.
    /// </summary>
    public sealed class CustomTools : VisualElement
    {
        private readonly MusterSheet _sheet;
        private readonly Strings _strings;
        private readonly Func<string> _corner, _unit;
        private readonly VisualElement _host;
        private readonly PortraitSheets _portraits;
        private readonly Label _tierWord, _budgetWord, _note;
        private readonly Button _edit;
        private readonly VisualElement _editor;
        private readonly Dictionary<string, Button> _weathers = new Dictionary<string, Button>();

        /// <param name="corner">The side picked ("red" or "blue").</param>
        /// <param name="unit">The unit picked on that side (its key), or null.</param>
        /// <param name="host">The screen the armour picker opens over.</param>
        public CustomTools(MusterSheet sheet, Strings strings, Func<string> corner, Func<string> unit, VisualElement host, PortraitSheets portraits)
        {
            _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            _strings = strings ?? throw new ArgumentNullException(nameof(strings));
            _corner = corner;
            _host = host;
            _portraits = portraits;
            _unit = unit;
            style.flexDirection = FlexDirection.Column;
            style.marginBottom = 6;

            CustomWeathers weathers = sheet.Weathers;
            if (weathers.Options.Count > 0)
            {
                Add(SetupKit.Text(strings.T("battle.weather"), 12f, true, SetupKit.Gold));
                VisualElement row = SetupKit.Row();
                foreach (WeatherOption option in weathers.Options) // js-for-of
                {
                    string key = option.Key;
                    Button button = SetupKit.Pill(strings.Name(option.Label), () => { _sheet.SetWeather(key); MarkWeather(); }, 12f);
                    _weathers[key] = button;
                    row.Add(button);
                }
                Add(row);
                MarkWeather();
            }

            // a random army: the tier (levies to elite) and, for the enemy, its budget against the player's cost
            Add(SetupKit.Text(strings.T("muster.random"), 12f, true, SetupKit.Gold));
            _tierWord = SetupKit.Text("", 12f, false, SetupKit.Muted);
            Add(_tierWord);
            var tier = new Slider(0f, 1f) { value = (float)sheet.Tier };
            tier.RegisterValueChangedCallback(e => { _sheet.SetTier(e.newValue); ShowWords(); });
            Add(tier);
            _budgetWord = SetupKit.Text("", 12f, false, SetupKit.Muted);
            Add(_budgetWord);
            (double least, double most) = sheet.BudgetRange;
            // (the web's slider runs over the log2 of the scale, so a quarter to four times sits evenly about 1)
            var budget = new Slider((float)Math.Log(least, 2), (float)Math.Log(most, 2)) { value = (float)Math.Log(sheet.BudgetScale, 2) };
            budget.RegisterValueChangedCallback(e => { _sheet.SetBudgetScale(Math.Pow(2, e.newValue)); ShowWords(); });
            // (let go: a game-rolled enemy is rolled again at the new budget now; one the player built is his, kept until the next Random)
            budget.RegisterCallback<PointerUpEvent>(_ => BudgetSet(), TrickleDown.TrickleDown);
            budget.PadSettled(BudgetSet);
            Add(budget);
            VisualElement tools = SetupKit.Row();
            tools.Add(SetupKit.Pill(strings.T("muster.random"), RollSide, 13f));
            _edit = SetupKit.Pill("", OpenEditor, 13f);
            tools.Add(_edit);
            Add(tools);
            _note = SetupKit.Text(strings.T("muster.tierNext"), 11f, false, SetupKit.Muted);
            Add(_note);

            _editor = SetupKit.Column();
            _editor.style.display = DisplayStyle.None;
            SetupKit.Border(_editor, SetupKit.Line);
            SetupKit.Pad(_editor, 8);
            Add(_editor);
            ShowWords();
            Update();
        }

        /// <summary>The men or their cost changed (a roll, an edit).</summary>
        public event Action Changed;

        /// <summary>The side or the unit picked changed: the Edit button names the unit now picked and the editor is closed.</summary>
        public void Update()
        {
            _editor.style.display = DisplayStyle.None;
            string unit = _unit();
            UnitEditView view = unit == null ? null : _sheet.EditView(_corner(), unit);
            _edit.SetEnabled(view != null);
            _edit.text = unit == null ? _strings.T("muster.editUnit", Vars("unit", "")) : _strings.T("muster.editUnit", Vars("unit", UnitName(unit)));
        }

        private string UnitName(string key)
        {
            foreach (UnitOption option in _sheet.Units(_corner())) if (option.Key == key) return _strings.Name(option.Name); // js-for-of
            return key;
        }

        private static Dictionary<string, string> Vars(string key, string value) => new Dictionary<string, string> { [key] = value };

        private void MarkWeather()
        {
            foreach (KeyValuePair<string, Button> each in _weathers) SetupKit.Mark(each.Value, each.Key == _sheet.Weather); // js-for-of
        }

        private void ShowWords()
        {
            _tierWord.text = _strings.T("muster.tier") + ": " + Math.Round(_sheet.Tier * 100) + "%  (" + _strings.T("muster.levies") + " - " + _strings.T("muster.elite") + ")";
            _budgetWord.text = _strings.T("muster.budget") + ": x" + _sheet.BudgetScale.ToString("0.00") + "  "
                + _strings.T("muster.oz", new Dictionary<string, string> { ["n"] = Math.Round(_sheet.EnemyBudget).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) });
            _budgetWord.tooltip = _strings.T("muster.ppp");
        }

        private void BudgetSet()
        {
            string enemy = _sheet.PlayerCorner == "red" ? "blue" : "red";
            if (_sheet.IsGenerated(enemy)) { _sheet.Roll(enemy); Changed?.Invoke(); }
            else _note.text = _strings.T("muster.budgetNext");
            ShowWords();
        }

        /// <summary>The player's cost moved (men placed or taken away): the budget line says what the enemy would be given.</summary>
        public void Refresh() => ShowWords();

        private void RollSide()
        {
            _sheet.Roll(_corner());
            Update();
            Changed?.Invoke();
        }

        // ---- the unit editor: fed, armour, women (muster.ed.*) ----

        private void OpenEditor()
        {
            string corner = _corner(), unit = _unit();
            UnitEditView view = unit == null ? null : _sheet.EditView(corner, unit);
            if (view == null) return;
            _editor.Clear();
            _editor.style.display = DisplayStyle.Flex;
            _editor.Add(SetupKit.Text(_strings.T("muster.editUnit", Vars("unit", UnitName(unit))), 13f, true, SetupKit.Gold));

            _editor.Add(SetupKit.Text(_strings.T("muster.ed.fed") + ": " + _strings.T("muster.ed.starving") + " - " + _strings.T("muster.ed.fat"), 12f, false, SetupKit.Muted));
            var fed = new Slider((float)view.FedMin, (float)view.FedMax) { value = (float)view.Fed };
            _editor.Add(fed);

            _editor.Add(SetupKit.Text(_strings.T("muster.ed.women"), 12f, false, SetupKit.Muted));
            var women = new Slider(0f, 1f) { value = (float)view.Women };
            Label share = SetupKit.Text(_strings.T("muster.ed.share", Vars("n", Math.Round(view.Women * 100).ToString())), 12f, false, SetupKit.Ink);
            women.RegisterValueChangedCallback(e => share.text = _strings.T("muster.ed.share", Vars("n", Math.Round(e.newValue * 100).ToString())));
            _editor.Add(women);
            _editor.Add(share);

            _editor.Add(SetupKit.Text(_strings.T("muster.ed.armour"), 12f, false, SetupKit.Muted));
            PickList list = _sheet.ArmourPicks(view);
            string worn = view.ArmourKind + "/" + view.ArmourKey;
            Button armour = null;
            string Word() => list.Entry(worn)?.Name(_strings) ?? "—";
            armour = PickSheet.Field("unit-armour", Word(), () => PickSheet.Open(_host, _strings, _strings.T("muster.ed.armour"), list, worn, id => { worn = id; armour.text = Word(); }, _portraits));
            _editor.Add(armour);
            _editor.Add(SetupKit.Text(_strings.T("muster.ed.onField", new Dictionary<string, string> { ["arm"] = UnitName(unit), ["n"] = view.OnField.ToString() }), 11f, false, SetupKit.Muted));

            VisualElement buttons = SetupKit.Row();
            buttons.Add(SetupKit.Pill(_strings.T("muster.ed.apply"), () =>
            {
                _sheet.SetEdit(corner, unit, fed.value, view.Armour(worn), women.value);
                _editor.style.display = DisplayStyle.None;
                Changed?.Invoke();
            }, 13f));
            buttons.Add(SetupKit.Pill(_strings.T("muster.reset"), () =>
            {
                _sheet.ClearEdit(corner, unit);
                _editor.style.display = DisplayStyle.None;
                Changed?.Invoke();
            }, 13f));
            buttons.Add(SetupKit.Pill(_strings.T("muster.ed.cancel"), () => _editor.style.display = DisplayStyle.None, 13f));
            _editor.Add(buttons);
        }
    }
}
