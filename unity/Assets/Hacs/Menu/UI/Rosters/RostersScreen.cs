using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>Which roster a page lists (the home screen's three bottom links).</summary>
    public enum RosterKind { Armour, Weapons, Units }

    /// <summary>
    /// The roster pages (src/rosterview.js with armourrosterview.js, weaponrosterview.js, unitrosterview.js): a list of cards, a select per filter over it, and an
    /// entry's full card in a pop-up with a Test button, which hands the entry's id back (the bench, `TestChosen`). Browsing only: the picker mode the builders use
    /// (`onPick`) comes with those builders. One class for the three rosters; each is data from Menu.Setup (RosterView) and its own card.
    /// </summary>
    public sealed class RostersScreen : IDisposable
    {
        private readonly Strings _strings;
        private readonly MenuRosters _rosters;
        private readonly RosterKind _kind;
        private readonly PortraitSheets _portraits;
        private readonly ScreenHead _head;
        private readonly VisualElement _filters, _list;
        private readonly Label _count;
        private Action _fill;

        public RostersScreen(VisualTreeAsset layout, Strings strings, MenuRosters rosters, RosterKind kind, PortraitSheets portraits)
        {
            _strings = strings;
            _rosters = rosters;
            _kind = kind;
            _portraits = portraits;
            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _filters = Root.Q("filters");
            _list = Root.Q("list");
            _count = new Label();
            _count.AddToClassList("roster-count");
            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _head.Layout(e.newRect.width, e.newRect.height);
                Root.Q("body").style.marginTop = ScreenLayout.Gap(e.newRect.width, e.newRect.height);
            });
            _strings.LangChanged += Bind;
            Bind();
        }

        public VisualElement Root { get; }

        /// <summary>Back was pressed.</summary>
        public event Action Back;

        /// <summary>The Test button of an entry's pop-up was pressed: the entry's id, which the bench (GameRequest.Bench) takes.</summary>
        public event Action<string> TestChosen;

        /// <summary>The number of entries listed now (rosterview.js' count).</summary>
        public int Shown => _list.Query(className: "roster-entry").ToList().Count;

        public void Dispose()
        {
            _strings.LangChanged -= Bind;
            InfoPop.Close();
        }

        private string T(string key, params string[] vars)
        {
            if (vars.Length == 0) return _strings.T(key);
            var map = new Dictionary<string, string>();
            for (int i = 0; i < vars.Length; i += 2) map[vars[i]] = vars[i + 1];
            return _strings.T(key, map);
        }

        private string Title => _strings.T(_kind == RosterKind.Armour ? "roster.armour.title" : _kind == RosterKind.Weapons ? "roster.weapons.title" : "roster.units.title");
        private string Lede => _strings.T(_kind == RosterKind.Armour ? "roster.armour.lede" : _kind == RosterKind.Weapons ? "roster.weapons.lede" : "roster.units.lede");

        private void Bind()
        {
            InfoPop.Close();
            _head.Bind(Title, Lede);
            _filters.Clear();
            _list.Clear();
            switch (_kind)
            {
                case RosterKind.Armour: Build(_rosters.Armour, ArmourCardElement, card => T("builder.storyOf", "name", _strings.Name(card.Name)), "bench.armour", "bench.armourTitle"); break;
                case RosterKind.Weapons: Build(_rosters.Weapons, WeaponCardElement, card => _strings.Name(card.Name), "bench.weapon", "bench.weaponTitle"); break;
                default: Build(_rosters.Units, UnitCardElement, card => card.DisplayName(_strings), "bench.unit", "bench.unitTitle"); break;
            }
        }

        // rosterview.js openRoster: a select per filter ('all' first), the count, then the entries that pass every filter, each a button that opens its details.
        private void Build<T2>(RosterView<T2> view, Func<T2, bool, VisualElement> card, Func<T2, string> label, string testKey, string testTitleKey) where T2 : RosterEntry
        {
            var picked = new Dictionary<string, string>();
            foreach (RosterFilter filter in view.Filters)
            {
                picked[filter.Key] = "all";
                string what = _strings.T(filter.LabelKey);
                var values = new List<string> { "all" };
                var choices = new List<string> { T("roster.all", "what", what) };
                foreach (RosterOption option in filter.Options)
                {
                    values.Add(option.Value);
                    choices.Add(option.UiKey != null ? _strings.T(option.UiKey) : _strings.Name(option.Name));
                }
                var select = new DropdownField(choices, 0);
                select.tooltip = what;
                select.AddToClassList("roster-select");
                string key = filter.Key;
                select.RegisterValueChangedCallback(_ => { picked[key] = values[Mathf.Max(0, select.index)]; _fill(); });
                var holder = new VisualElement();
                holder.AddToClassList("roster-filter");
                var name = new Label(what);
                name.AddToClassList("roster-filter-name");
                holder.Add(name);
                holder.Add(select);
                _filters.Add(holder);
            }
            _filters.Add(_count);
            _fill = () =>
            {
                List<T2> shown = view.Filtered(picked);
                _count.text = T("roster.count", "n", shown.Count.ToString());
                _list.Clear();
                foreach (T2 entry in shown)
                {
                    T2 each = entry;
                    var button = new Button { name = "entry-" + each.Id };
                    button.RemoveFromClassList(Button.ussClassName);
                    button.AddToClassList("roster-entry");
                    if (_list.childCount == 0) button.Pad(PadMarks.First);
                    button.Add(card(each, true));
                    button.clicked += () => Details(each, card, label, testKey, testTitleKey);
                    _list.Add(button);
                }
                if (shown.Count == 0)
                {
                    var none = new Label(_strings.T("roster.none"));
                    none.AddToClassList("roster-empty");
                    _list.Add(none);
                }
            };
            _fill();
        }

        // The pop-up of an entry (rosterview.js open): its full card and, browsing, a Test button at the foot of its text.
        private void Details<T2>(T2 entry, Func<T2, bool, VisualElement> card, Func<T2, string> label, string testKey, string testTitleKey) where T2 : RosterEntry
        {
            VisualElement full = card(entry, false);
            var test = new Button { name = "test", text = _strings.T(testKey), tooltip = _strings.T(testTitleKey) };
            test.RemoveFromClassList(Button.ussClassName);
            test.AddToClassList("roster-test");
            test.Pad(PadMarks.First, PadMarks.Y);
            test.clicked += () =>
            {
                InfoPop.Close();
                TestChosen?.Invoke(entry.Id);
            };
            (full.Q(className: "set-text") ?? full).Add(test);
            InfoPop.Open(Root, full, label(entry), _strings.T("cards.close"));
        }

        // ---- cards ------------------------------------------------------------------------------------------------------------------------------

        private static Label Text(string className, string text)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        // A card: the picture frame, then its text column; `compact` for the list's, else the pop-up's.
        private VisualElement Card(string className, bool compact, VisualElement picture, VisualElement text)
        {
            var card = new VisualElement();
            card.AddToClassList("set-card");
            card.AddToClassList(className);
            if (compact) card.AddToClassList("compact");
            card.pickingMode = PickingMode.Ignore;
            if (picture != null) card.Add(picture);
            text.AddToClassList("set-text");
            card.Add(text);
            return card;
        }

        private VisualElement Portrait(string key, bool compact, float wide = 0f)
        {
            var frame = new VisualElement();
            frame.AddToClassList("set-portrait");
            frame.pickingMode = PickingMode.Ignore;
            float width = wide > 0f ? wide : compact ? 64f : 84f;
            frame.style.width = width;
            frame.style.height = width * 80f / 64f;
            _portraits?.Show(frame, key, width);
            return frame;
        }

        private static string Join(IEnumerable<string> parts, string separator)
        {
            var list = new List<string>();
            foreach (string part in parts) if (!string.IsNullOrEmpty(part)) list.Add(part);
            return string.Join(separator, list);
        }

        private static string[] Lines(Localized? text, Lang lang)
        {
            if (!text.HasValue) return new string[0];
            return text.Value.Pick(lang).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // ---- armour -------------------------------------------------------------------------------------------------------------------------

        private string MoveWord(string movement) =>
            movement == "excellent" || movement == "good" || movement == "limited" || movement == "slow" ? _strings.T("cards.move." + movement) : movement;

        private VisualElement ArmourCardElement(ArmourCard card, bool compact)
        {
            var text = new VisualElement();
            text.Add(Text("set-name", _strings.Name(card.Name)));
            string[] lines = Lines(card.Blurb, _strings.Lang);
            int shown = compact ? Math.Min(1, lines.Length) : lines.Length;
            for (int i = 0; i < shown; i++)
            {
                Label line = Text("set-blurb", lines[i]);
                if (shown > 1 && i == shown - 1) line.AddToClassList("set-epigram");
                text.Add(line);
            }
            string axisMove = _strings.T("cards.axisMove"), axisLight = _strings.T("cards.axisLight");
            string[] axes = { _strings.T("cards.blunt"), _strings.T("cards.cut"), _strings.T("cards.pierce"), _strings.T("cards.head"), axisMove, axisLight };
            if (compact)
            {
                var mini = new VisualElement();
                mini.AddToClassList("set-mini");
                mini.Add(new RadarElement(card.Radar, null, true));
                string weight = card.ShortWeightText;
                mini.Add(Text("set-sum", (weight != null ? weight + " · " : "") + MoveWord(card.Movement)));
                text.Add(mini);
            }
            else
            {
                string helmet = !string.IsNullOrEmpty(card.Helm) ? _strings.Name(card.Helm) + ", " + card.HelmetKgText + " kg"
                    : card.HelmetKg >= 0.5 ? T("cards.helmetKg", "kg", card.HelmetKgText) : "";
                var line = new VisualElement();
                line.AddToClassList("set-line");
                line.Add(new Label(card.WeightText ?? _strings.T("cards.noWeight")));
                line.Add(new Label(T("cards.movement", "move", MoveWord(card.Movement))));
                line.Add(new Label(_strings.T("cards.face." + card.Face) + (helmet.Length > 0 ? " · " + helmet : "")));
                text.Add(line);
                var charts = new VisualElement();
                charts.AddToClassList("set-charts");
                charts.Add(new RadarElement(card.Radar, axes, false));
                text.Add(charts);
            }
            // armourrosterview.js armourMetaLine: its tier, people, period and price
            text.Add(Meta(_strings.T(card.TierKey), _strings.Name(card.FactionLabel), _strings.T("roster.armour.era." + card.Era), T("roster.armour.price", "n", card.Price)));
            if (!compact) text.Add(Text("roster-note", _strings.T("roster.armour.priceNote")));
            return Card("armour-card", compact, Portrait(card.PortraitKey, compact), text);
        }

        private static VisualElement Meta(params string[] bits)
        {
            // (the last bit is the price, in bold)
            var meta = new VisualElement();
            meta.AddToClassList("roster-meta");
            for (int i = 0; i < bits.Length; i++)
            {
                if (string.IsNullOrEmpty(bits[i])) continue;
                meta.Add(Text(i == bits.Length - 1 ? "roster-price" : "roster-meta-bit", bits[i]));
            }
            return meta;
        }

        // ---- weapons ------------------------------------------------------------------------------------------------------------------------

        private VisualElement WeaponCardElement(WeaponCard card, bool compact)
        {
            string[] lines = Lines(card.Blurb, _strings.Lang);
            var text = new VisualElement();
            text.Add(Text("set-name", _strings.Name(card.Name)));
            int shown = compact ? Math.Min(1, lines.Length) : lines.Length;
            for (int i = 0; i < shown; i++) text.Add(Text("set-blurb", lines[i]));
            // weaponrosterview.js weaponSizeLine: its length (a shield's across) and reach, its weight, its hands
            string size = card.Shield ? T("roster.weapons.across", "m", card.LengthText) : T("roster.weapons.length", "m", card.LengthText);
            text.Add(Text("set-sum", Join(new[]
            {
                size, card.ReachText != null ? T("roster.weapons.reach", "m", card.ReachText) : null, T("roster.weapons.kg", "kg", card.KgText), _strings.T("roster.weapons.hands." + card.Hands),
            }, " · ")));
            if (!compact)
            {
                if (card.Harm.Count > 0) text.Add(HarmTable(card));
                if (card.RoundsText != null) text.Add(Text("set-sum", T("roster.weapons.rounds", "n", card.RoundsText, "s", card.ReloadText)));
                if (card.Styles.Count > 0)
                {
                    var names = new List<string>();
                    foreach (string style in card.Styles) names.Add(_strings.Name(style));
                    text.Add(Text("set-sum", T("roster.weapons.styles", "list", string.Join(" · ", names))));
                }
            }
            text.Add(Meta(_strings.T(card.KindKey), _strings.Name(card.FactionLabel), _strings.T("roster.armour.era." + card.Era), T("roster.armour.price", "n", card.Price)));
            if (!compact) text.Add(Text("roster-note", _strings.T("roster.weapons.priceNote")));
            // (its own picture, from its own mesh; its kind's sign where the sheet has none)
            string key = PortraitIndex.WeaponKey(card.Id);
            VisualElement picture;
            if (_portraits != null && _portraits.Show(new VisualElement(), key, 84f)) picture = Portrait(key, compact, compact ? 84f : 170f);
            else
            {
                picture = new IconElement { icon = card.Glyph };
                picture.AddToClassList("set-portrait");
                picture.AddToClassList("weapon-glyph");
            }
            return Card("weapon-card", compact, picture, text);
        }

        // weaponrosterview.js weaponHarmTable: the share of cut, pierce and blunt harm of a swing and of a thrust
        private VisualElement HarmTable(WeaponCard card)
        {
            var table = new VisualElement();
            table.AddToClassList("weapon-harm");
            VisualElement Row(string head, string cut, string pierce, string blunt, bool header)
            {
                var row = new VisualElement();
                row.AddToClassList("harm-row");
                if (header) row.AddToClassList("harm-head");
                row.Add(Text("harm-name", head));
                row.Add(Text("harm-cell", cut));
                row.Add(Text("harm-cell", pierce));
                row.Add(Text("harm-cell", blunt));
                return row;
            }
            table.Add(Row("", _strings.T("cards.cut"), _strings.T("cards.pierce"), _strings.T("cards.blunt"), true));
            foreach (BlowHarm blow in card.Harm)
                table.Add(Row(_strings.T("roster.weapons." + blow.Blow), BlowHarm.Text(blow.Cut), BlowHarm.Text(blow.Pierce), BlowHarm.Text(blow.Blunt), false));
            return table;
        }

        // ---- units --------------------------------------------------------------------------------------------------------------------------

        private VisualElement UnitCardElement(UnitCard card, bool compact)
        {
            var text = new VisualElement();
            text.Add(Text("set-name", card.DisplayName(_strings)));
            text.Add(Text("set-sum", card.Line(_strings)));
            string blurb = card.Blurb.HasValue ? card.Blurb.Value.Pick(_strings.Lang) : "";
            if (blurb.Length > 0) text.Add(Text("set-blurb", blurb));
            if (!compact)
            {
                // unitrosterview.js unitKitList: his armour's set, his weapons and shield
                var kit = new VisualElement();
                kit.AddToClassList("unit-kit");
                if (!string.IsNullOrEmpty(card.KitArmour)) kit.Add(KitLine(_strings.T("roster.units.kit"), _strings.Name(card.KitArmour)));
                var weapons = new List<string>();
                foreach (string weapon in card.KitWeapons) weapons.Add(_strings.Name(weapon));
                if (!string.IsNullOrEmpty(card.KitShield)) weapons.Add(_strings.Name(card.KitShield));
                if (weapons.Count > 0) kit.Add(KitLine(_strings.T("roster.units.weapons"), string.Join(" · ", weapons)));
                text.Add(kit);
                text.Add(Text("set-sum", card.PeriodWords(_strings)));
            }
            string rating = card.Rating.HasValue && card.Rating.Value != 0 ? T("roster.units.rating", "n", RatingText(card.Rating.Value)) : null;
            text.Add(Meta(_strings.T(card.TypeKey), _strings.Name(card.FactionLabel), _strings.T(card.EraKey), rating, T("roster.units.price", "n", card.Price)));
            if (!compact) text.Add(Text("roster-note", _strings.T("roster.units.priceNote")));
            return Card("unit-card", compact, Portrait(card.PortraitKey, compact), text);
        }

        private static string RatingText(double rating) => rating.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        private static VisualElement KitLine(string head, string value)
        {
            var line = new VisualElement();
            line.AddToClassList("kit-line");
            line.Add(Text("kit-head", head + ": "));
            line.Add(Text("kit-value", value));
            return line;
        }
    }
}
