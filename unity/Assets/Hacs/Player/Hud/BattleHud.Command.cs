using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The man played (his plate: name, body by part, health, stamina, what ails him) and the orders to his side: the strip of orders with the standing one lit, and a card for each
    /// arm he may order apart (its men, its mood, its order). A button sends its key as the keyboard would (HostPad), so the sim's input path is one.
    /// </summary>
    public sealed partial class BattleHud
    {
        private VisualElement _me, _army, _orders, _cards, _shapes;
        private Label _meName, _meBadge, _meTag, _meLine, _barred;
        private BodyFigure _body;
        private float _meNeeded;
        private HealthFill _health;
        private VisualElement _stamina, _debt, _adrenaline, _nauseaBar, _nausea, _chillBar, _chill;
        private readonly Dictionary<string, Button> _order = new Dictionary<string, Button>();
        private readonly List<ArmCard> _arms = new List<ArmCard>();
        private Button _formation, _fire, _final;
        private bool _shapesOpen;
        private double _serial = double.NaN;
        // (the readings the plate and the strip were drawn from: nothing is said again until the sim has said something new)
        private BattleReading _meDrawn, _armyDrawn;
        private bool _shapedNow;
        private HudIcon _fireIcon;

        /// <summary>The orders of the strip, in its order; the shapes stand behind Formation.</summary>
        private static readonly string[] Strip = { "advance", "charge", "hold", "fallback", "rally", "free" };
        private static readonly string[] Shapes = { "line", "wedge", "square", "crescent", "original", "form" };

        private sealed class ArmCard
        {
            public string Standing;
            public VisualElement Root, Fill;
            public Label Men, Mood, Order;
            public string Key;
            public int Fit = -1;
        }

        private static string KeyOf(string kind)
        {
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) if (HostSpec.CommandOrderKind(i) == kind) return HostSpec.CommandOrderKey(i);
            return null;
        }

        private static string Cap(string key) => Touch || key == null ? null : KeyBook.Cap(key);

        private void BuildCommand()
        {
            _me = HudKit.Box(_root, "me plate");
            _body = new BodyFigure();
            _me.Add(_body);
            VisualElement rest = HudKit.Box(_me, "me-rest");
            _meName = HudKit.Text(rest, "name");
            VisualElement second = HudKit.Box(rest, "row spread");
            _meBadge = HudKit.Text(second, "badge");
            _meTag = HudKit.Text(second, "warn");
            VisualElement health = HudKit.Box(rest, "bar");
            _health = new HealthFill();
            health.Add(_health);
            VisualElement stamina = HudKit.Box(rest, "bar slim");
            _stamina = HudKit.Box(stamina, "fill stamina");
            _debt = HudKit.Box(stamina, "fill debt");
            _adrenaline = HudKit.Box(HudKit.Box(rest, "bar hair"), "fill adrenaline");
            _nauseaBar = HudKit.Box(rest, "bar hair");
            _nausea = HudKit.Box(_nauseaBar, "fill nausea");
            _chillBar = HudKit.Box(rest, "bar hair");
            _chill = HudKit.Box(_chillBar, "fill chill");
            _meLine = HudKit.Text(rest, "line");
            HudKit.Show(_me, false);

            _army = HudKit.Box(_root, "army");
            _barred = HudKit.Text(_army, "barred plate");
            _shapes = HudKit.Box(_army, "orders plate");
            foreach (string kind in Shapes) OrderButton(_shapes, kind);
            _orders = HudKit.Box(_army, "orders plate");
            foreach (string kind in Strip) OrderButton(_orders, kind);
            HudKit.Box(_orders, "divide");
            _formation = OrderFace(_orders, "order-formation", "formation", W("order.formation"), Cap(Book.KeyOf("formation")), () => ShapesOpen = !ShapesOpen);
            _fire = OrderFace(_orders, "order-fire", "holdFire", W("order.holdFire"), Cap(Book.KeyOf("fire")), () => SendKey(HostSpec.FireOrderKey));
            _fireIcon = _fire.Q<HudIcon>();
            _final = OrderFace(_orders, "order-finalCharge", "finalCharge", W("order.finalCharge"), Cap(Book.KeyOf("finalCharge")), null);
            _final.tooltip = W("order.finalChargeTitle");
            _cards = HudKit.Box(_army, "row");
            _arms.Clear();
            HudKit.Show(_army, false);
            HudKit.Show(_shapes, _shapesOpen);
        }

        private void OrderButton(VisualElement into, string kind)
        {
            string word = W(kind == "form" ? "order.places" : "order." + kind);
            _order[kind] = OrderFace(into, "order-" + kind, kind, word, Cap(Book.KeyOf("order." + kind)), () => { SendKey(KeyOf(kind)); ShapesOpen = false; });
        }

        private static Button OrderFace(VisualElement into, string name, string icon, string word, string key, System.Action press)
        {
            Button b = HudKit.Press(into, name, null, press, "order");
            var drawn = new HudIcon(icon);
            drawn.AddToClassList("order-icon");
            b.Add(drawn);
            HudKit.Text(b, "press-word", word);
            if (key != null) HudKit.Text(b, "order-key", key);
            return b;
        }

        /// <summary>The shapes are open over the strip (the Formation button, or G).</summary>
        public bool ShapesOpen { get => _shapesOpen; set { _shapesOpen = value; if (_shapes == null) return; HudKit.Show(_shapes, value); _formation.EnableInClassList("on", value || _shapedNow); } }

        /// <summary>Something of the orders is open and was closed by this (Esc asks it before the pause).</summary>
        private bool CloseCommand()
        {
            if (WheelOpen) { WheelCancel(); return true; }
            if (!_shapesOpen) return false;
            ShapesOpen = false;
            return true;
        }

        private void NewBoutCommand()
        {
            ShapesOpen = false;
            _serial = double.NaN;
            WheelCancel();
            NewBoutFight();
        }

        /// <summary>A key as the keyboard sends it: pressed and let go on the player's clock, read into the pad's next tick (the pad ignores it unless the man commands).</summary>
        private static void SendKey(string key)
        {
            LiveWatch watch = Watch;
            if (watch == null || !watch.Played || key == null) return;
            double now = watch.Now;
            watch.Pad.Keys.Press(key, now);
            watch.Pad.Keys.Release(key, now);
        }

        private void DrawCommand(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool over)
        {
            int man = watch.Pad.Player;
            bool played = watch.Played && man >= 0 && man < bout.Status.Men.Length && man < bout.FighterCount;
            // (in a story his plate is away while he is whole and has his breath, and stays some seconds after he is so again)
            if (played && InStory)
            {
                LiveMan me = bout.Status.Men[man];
                if (me.Health < 0.995f || me.Stamina < 0.85f || Told?.Hunted == true || Tag(me) != null) _meNeeded = Time.unscaledTime + 4f;
            }
            HudKit.Show(_me, played && !over && !PauseOpen && !Touch && (!InStory || Time.unscaledTime < _meNeeded));
            if (played) DrawMe(bout, bout.Status.Men[man], man, r);
            bool army = played && !over && !PauseOpen && r != null && r.Battle && (r.CanCommand || r.Barred != null);
            HudKit.Show(_army, army && !WheelOpen);
            if (_touch != null) _touch.Veiled = army && WheelOpen;
            if (army) DrawArmy(r);
            DrawWheel(watch, bout, r, army);
            DrawFight(watch, bout, r, over);
        }

        private void DrawMe(LiveJsFrames bout, LiveMan man, int id, BattleReading r)
        {
            string name = ShortOf(bout.Fighter(id).Name);
            if (_meName.text != name)
            {
                _meName.text = name;
                _meName.style.fontSize = Mathf.Floor(HudNames.Fit(name, 196f, 19f, 12f));
            }
            HudKit.Set(_meBadge, bout.Hud.IsGeneral(id) ? W("general") : "");
            string tag = Tag(man);
            HudKit.Set(_meTag, tag ?? "");
            _health.Set(man.Health, man.HealthDue);
            LookMe look = bout.Me;
            float debt = look != null ? Mathf.Clamp01((float)look.debt) : 0f;
            _stamina.style.width = Length.Percent(Mathf.Clamp01(man.Stamina) * 100);
            _debt.style.width = Length.Percent(debt * 100);
            _adrenaline.style.width = Length.Percent(Mathf.Clamp01(man.Adrenaline) * 100);
            bout.Hud.Afflictions(id, out float sick, out float cold);
            HudKit.Show(_nauseaBar, sick >= 0.01f);
            HudKit.Show(_chillBar, cold >= 0.01f);
            _nausea.style.width = Length.Percent(sick * 100);
            _chill.style.width = Length.Percent(cold * 100);
            if (r == null || r.Body == null || ReferenceEquals(r, _meDrawn)) return;
            _meDrawn = r;
            _body.Set(r.Body.Health, r.Body.Broken, r.Body.Severed);
            HudKit.Set(_meLine, BodyWords.Line(_lang, r.Body.Health, r.Body.Broken, r.Body.Severed) ?? "");
        }

        private void DrawArmy(BattleReading r)
        {
            if (ReferenceEquals(r, _armyDrawn)) return;
            _armyDrawn = r;
            bool can = r.CanCommand;
            HudKit.Show(_barred, !can);
            HudKit.Show(_orders, can && !Touch);   // (on a touch screen the wheel has them all)
            HudKit.Show(_cards, can && r.Arms.Length > 0);
            if (!can) { HudKit.Set(_barred, W(r.Barred)); ShapesOpen = false; return; }
            ArmReading arm = null;
            foreach (ArmReading each in r.Arms) if (each.Key == r.Group) arm = each;
            if (arm == null) return;
            bool shaped = false, anyShape = false;
            foreach (KeyValuePair<string, Button> each in _order)
            {
                bool offered = System.Array.IndexOf(arm.Orders, each.Key) >= 0, on = arm.Standing == each.Key, shape = System.Array.IndexOf(Shapes, each.Key) >= 0;
                HudKit.Show(each.Value, offered);
                each.Value.EnableInClassList("on", on);
                each.Value.SetEnabled(!r.FinalMade);
                if (shape) { shaped |= on; anyShape |= offered; }
            }
            HudKit.Show(_formation, anyShape);
            _shapedNow = shaped;
            _formation.EnableInClassList("on", shaped || _shapesOpen);
            _formation.SetEnabled(!r.FinalMade);
            if (!anyShape && _shapesOpen) ShapesOpen = false;
            HudKit.Show(_fire, r.CanFire);
            _fire.EnableInClassList("on", r.HoldingFire);
            _fire.SetEnabled(!r.FinalMade);
            HudKit.Say(_fire, W(r.HoldingFire ? "order.fireAtWill" : "order.holdFire"));
            _fireIcon.Icon = r.HoldingFire ? "fire" : "holdFire";
            _final.SetEnabled(r.CanFinalCharge);
            DrawArms(r);
            // (a new order is said as news, however it was given: command.js's call)
            if (!double.IsNaN(_serial) && r.OrderSerial > _serial && !r.FinalMade) _desk.Add(r.Time, W("order.call." + r.Standing), 2);
            _serial = r.OrderSerial;
        }

        private void DrawArms(BattleReading r)
        {
            bool same = _arms.Count == r.Arms.Length;
            for (int i = 0; same && i < _arms.Count; i++) same = _arms[i].Key == r.Arms[i].Key;
            if (!same)
            {
                _cards.Clear();
                _arms.Clear();
                for (int i = 0; i < r.Arms.Length; i++) _arms.Add(MakeArm(r.Arms[i].Key, i));
            }
            for (int i = 0; i < _arms.Count; i++)
            {
                ArmReading arm = r.Arms[i];
                ArmCard card = _arms[i];
                if (card.Fit != arm.Fit) { card.Fit = arm.Fit; card.Men.text = arm.Fit.ToString(); }
                card.Fill.style.width = Length.Percent(arm.Start > 0 ? 100f * arm.Fit / arm.Start : 0f);
                card.Fill.style.backgroundColor = HudKit.Side(r.Corner == "red");
                string mood = Hacs.Menu.Mood.Key(arm.Fear, arm.Broken, arm.Fit + arm.Broken);
                HudKit.Set(card.Mood, W(mood));
                card.Mood.EnableInClassList("warn", mood == "mood.wavering");
                card.Mood.EnableInClassList("bad", mood == "mood.breaking");
                if (card.Standing != arm.Standing) { card.Standing = arm.Standing; card.Order.text = W(arm.Standing == "form" ? "order.places" : "order." + arm.Standing); }
                card.Root.EnableInClassList("chosen", arm.Key == r.Group);
            }
        }

        private ArmCard MakeArm(string key, int index)
        {
            var card = new ArmCard { Key = key };
            Button b = HudKit.Press(_cards, "arm-" + key, null, () => ChooseArm(key), "arm plate");
            card.Root = b;
            VisualElement head = HudKit.Box(b, "row spread arm-row");
            VisualElement name = HudKit.Box(head, "row");
            var icon = new HudIcon(key);
            icon.AddToClassList("arm-icon");
            icon.style.width = icon.style.height = 15;
            icon.style.marginRight = 6;
            name.Add(icon);
            HudKit.Text(name, "", W("order.group." + key));
            card.Men = HudKit.Text(head, "arm-men");
            VisualElement bar = HudKit.Box(b, "bar slim arm-row");
            card.Fill = HudKit.Box(bar, "fill");
            VisualElement foot = HudKit.Box(b, "row spread arm-row arm-foot");
            card.Mood = HudKit.Text(foot, "soft");
            card.Order = HudKit.Text(foot, "muted");
            if (!Touch) HudKit.Text(b, "cap arm-key", KeyBook.Cap(Book.KeyOf("arm" + (index + 1))));
            return card;
        }

        /// <summary>The orders go to the arm <paramref name="key"/> from now: the pad's step key as many times as it stands from the one chosen (command.js chooseGroup).</summary>
        public void ChooseArm(string key)
        {
            if (_read == null) return;
            int now = -1, want = -1;
            for (int i = 0; i < _read.Arms.Length; i++)
            {
                if (_read.Arms[i].Key == _read.Group) now = i;
                if (_read.Arms[i].Key == key) want = i;
            }
            if (now < 0 || want < 0) return;
            for (int i = now; i < want; i++) SendKey("]");
            for (int i = now; i > want; i--) SendKey("[");
        }
    }
}
