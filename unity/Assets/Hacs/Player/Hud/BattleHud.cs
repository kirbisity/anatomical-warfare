using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The Battle Mode HUD (slice S5, D61), in UI Toolkit beside the duel's <c>LiveHud</c> (which it leaves as it is): shown only for a battle (a side of
    /// more than one man). (1) The strength bar: each side's men still fit over its start, the front where the two fits meet (battlebar.js). (2) The
    /// orders bar: the side orders the C# host takes (HostPad: OrderSide, ToggleFire, OrderFinalCharge, ChooseOrderGroup), each a button that sends its
    /// key as the keyboard would, the standing order lit; it answers only while the man played commands his side. The keys work as ever (LiveKeyboard
    /// reads them into the same pad); the buttons show them. (3) At the end the summary: who won, each side's men, still fit, killed, fled and the rest
    /// lost, with Again and Menu. What it shows is <see cref="LiveHostData.Battle"/> (CSharpSim.Data, the process's one): a reading the sim's worker publishes after each tick (no live packet,
    /// no touch of the world from this thread). Made beside <see cref="LiveGameFlow"/>, which it reads the watch from.
    /// </summary>
    public sealed class BattleHud : MonoBehaviour
    {
        private static readonly Color Red = new Color(0.78f, 0.24f, 0.2f), Blue = new Color(0.24f, 0.44f, 0.82f), Ink = new Color(0.93f, 0.88f, 0.76f);
        private static readonly Color Idle = new Color(0.12f, 0.1f, 0.08f, 0.85f), Lit = new Color(0.55f, 0.4f, 0.12f, 0.95f);

        private UIDocument _doc;
        private VisualElement _root, _bar, _fillMine, _fillTheirs, _orders, _summary, _rows;
        private Label _mineText, _theirsText, _title, _sub;
        private Button _group, _fire, _charge;
        private readonly List<KeyValuePair<string, Button>> _kinds = new List<KeyValuePair<string, Button>>();
        private BattleReading _drawn;
        private bool _summaryShown;
        private Lang _lang;

        private string W(string key) => HudWords.Of(_lang, key);

        private void OnEnable()
        {
            _lang = LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString());
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = Hacs.Viewer.Showcase.HudPanelScale.Load(gameObject);   // (round 31: its scale kept by HudPanelScale, not asked of the screen every frame)
            CjkFonts.Install(_doc.panelSettings);   // Chinese words need the font
            _doc.sortingOrder = 12;
            Build();
        }

        private void OnDisable()
        {
            if (_root != null) Hacs.Viewer.Showcase.LiveHud.OtherRoots.Remove(_root);
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); }
            Hacs.Viewer.Showcase.HudKeepOut.Clear(this);
            _doc = null;
        }

        // ---- building -------------------------------------------------------------------------------------------------------------

        private static VisualElement Box(VisualElement parent, bool pick = false)
        {
            var e = new VisualElement();
            e.pickingMode = pick ? PickingMode.Position : PickingMode.Ignore;
            parent.Add(e);
            return e;
        }

        private static Label Words(VisualElement parent, string text, int size = 13)
        {
            var l = new Label(text);
            l.pickingMode = PickingMode.Ignore;
            l.style.color = Ink;
            l.style.fontSize = size;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(l);
            return l;
        }

        /// <summary>
        /// (mac/hud-legible) The army counts over the field: on a dark plate with a rim, the words outlined and shadowed, so they read on any ground
        /// (Carrhae's bright sand, snow, dark grass). The plate's left or right edge takes the side's colour in <see cref="Update"/>.
        /// </summary>
        public static readonly Color CountPlate = new Color(0.06f, 0.05f, 0.04f, 0.8f);

        private static Label Legible(Label l)
        {
            l.style.backgroundColor = CountPlate;
            l.style.paddingLeft = l.style.paddingRight = 8;
            l.style.paddingTop = l.style.paddingBottom = 2;
            l.style.borderTopLeftRadius = l.style.borderTopRightRadius = l.style.borderBottomLeftRadius = l.style.borderBottomRightRadius = 3;
            l.style.unityTextOutlineWidth = 0.5f;
            l.style.unityTextOutlineColor = new Color(0f, 0f, 0f, 0.9f);
            l.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.85f) };
            return l;
        }

        private static void SideEdge(Label l, Color side, bool left)
        {
            l.style.borderLeftWidth = left ? 3 : 0;
            l.style.borderRightWidth = left ? 0 : 3;
            l.style.borderLeftColor = l.style.borderRightColor = side;
        }

        private static Button Pill(VisualElement parent, string text, Action click)
        {
            var b = new Button(click) { text = text };
            b.style.marginLeft = b.style.marginRight = 2;
            b.style.paddingLeft = b.style.paddingRight = 8;
            b.style.paddingTop = b.style.paddingBottom = 3;
            b.style.fontSize = 12;
            b.style.color = Ink;
            b.style.backgroundColor = Idle;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = new Color(0.5f, 0.42f, 0.28f);
            parent.Add(b);
            return b;
        }

        private void Build()
        {
            VisualElement top = _doc.rootVisualElement;
            top.Clear();
            top.pickingMode = PickingMode.Ignore;
            if (_root != null) Hacs.Viewer.Showcase.LiveHud.OtherRoots.Remove(_root);
            _root = Box(top);
            Hacs.Viewer.Showcase.LiveHud.OtherRoots.Add(_root);   // (a click on an order is the order's, no blow)
            _root.style.position = Position.Absolute;
            _root.style.left = _root.style.top = _root.style.right = _root.style.bottom = 0;
            _root.style.display = DisplayStyle.None;

            // (1) the strength bar, top centre under the duel HUD's cards
            _bar = Box(_root);
            _bar.style.position = Position.Absolute;
            _bar.style.top = 78;
            _bar.style.left = Length.Percent(30);
            _bar.style.right = Length.Percent(30);
            VisualElement labels = Box(_bar);
            labels.style.flexDirection = FlexDirection.Row;
            labels.style.justifyContent = Justify.SpaceBetween;
            _mineText = Legible(Words(labels, "", 14));
            _theirsText = Legible(Words(labels, "", 14));
            labels.style.marginBottom = 3;
            VisualElement strip = Box(_bar);
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.height = 12;
            strip.style.backgroundColor = new Color(0.1f, 0.09f, 0.08f, 0.85f);
            // (mac/hud-legible: a dark rim so the bar's edge reads on bright sand and on snow)
            strip.style.borderTopWidth = strip.style.borderBottomWidth = strip.style.borderLeftWidth = strip.style.borderRightWidth = 1;
            strip.style.borderTopColor = strip.style.borderBottomColor = strip.style.borderLeftColor = strip.style.borderRightColor = new Color(0.04f, 0.035f, 0.03f, 0.9f);
            _fillMine = Box(strip);
            _fillTheirs = Box(strip);
            _fillMine.style.height = _fillTheirs.style.height = Length.Percent(100);

            // (2) the orders bar, bottom centre above the duel HUD's controls
            _orders = Box(_root);
            _orders.style.position = Position.Absolute;
            _orders.style.bottom = 64;
            _orders.style.left = 0;
            _orders.style.right = 0;
            _orders.style.flexDirection = FlexDirection.Row;
            _orders.style.justifyContent = Justify.Center;
            _orders.style.flexWrap = Wrap.Wrap;
            _group = Pill(_orders, W("group") + ": " + W("all") + Key("[ ]"), () => SendKey("]"));
            for (int i = 0; i < HostSpec.CommandOrderCount; i++)
            {
                string kind = HostSpec.CommandOrderKind(i), key = HostSpec.CommandOrderKey(i);
                // (Formation and Original are the placed squads' own: nothing to show without places)
                if (kind == "form" || kind == "original") continue;
                Button b = Pill(_orders, HudWords.Order(_lang, kind) + Key(key.ToUpperInvariant()), () => SendKey(key));
                _kinds.Add(new KeyValuePair<string, Button>(kind, b));
            }
            _fire = Pill(_orders, W("holdFire") + Key(HostSpec.FireOrderKey.ToUpperInvariant()), () => SendKey(HostSpec.FireOrderKey));
            _charge = Pill(_orders, W("lastCharge") + Key(HostSpec.FinalChargeKey), () => SendKey(HostSpec.FinalChargeKey));

            // (3) the end's summary, centre
            _summary = Box(_root, true);
            _summary.style.position = Position.Absolute;
            _summary.style.left = Length.Percent(32);
            _summary.style.right = Length.Percent(32);
            _summary.style.top = Length.Percent(22);
            _summary.style.paddingTop = _summary.style.paddingBottom = 16;
            _summary.style.paddingLeft = _summary.style.paddingRight = 20;
            _summary.style.backgroundColor = new Color(0.07f, 0.06f, 0.05f, 0.94f);
            _summary.style.alignItems = Align.Center;
            _summary.style.display = DisplayStyle.None;
            _title = Words(_summary, "", 26);
            _sub = Words(_summary, "", 13);
            _rows = Box(_summary);
            _rows.style.marginTop = 10;
            _rows.style.marginBottom = 12;
            _rows.style.alignSelf = Align.Stretch;
            VisualElement buttons = Box(_summary, true);
            buttons.style.flexDirection = FlexDirection.Row;
            Pill(buttons, W("again"), GoAgain).name = "battle-again";
            Pill(buttons, W("menu"), GoMenu).name = "battle-menu";

            if (Touch) TouchOrders();

            // (mac/hud-legible: the hit badges are kept off the strength bar, the orders and the summary)
            Hacs.Viewer.Showcase.HudKeepOut.Set(this, new Hacs.Viewer.Showcase.HudKeepOut.Zone(_bar), new Hacs.Viewer.Showcase.HudKeepOut.Zone(_orders, true),
                new Hacs.Viewer.Showcase.HudKeepOut.Zone(_summary));
        }

        // ---- the touch screen's orders (mac/phone-controls) ----------------------------------------------------------------------------

        /// <summary>
        /// On a touch screen the web's orders (fightui/command.js, fightui.css .fu-orders): a small column of buttons at the top left, out of the
        /// fight's way, each a finger's size (52 by 44), its word over no key; upright under the clock and the strength bar, on its side at the top
        /// left beside the bar. The strength bar spans the screen upright (the 30% margins left it 118 px on a phone).
        /// </summary>
        private static bool Touch => Hacs.Viewer.Showcase.LiveTouch.Wanted;

        private Vector2 _touchFor;

        private void TouchOrders()
        {
            _orders.style.bottom = StyleKeyword.Auto;
            _orders.style.right = StyleKeyword.Auto;
            _orders.style.justifyContent = Justify.FlexStart;
            foreach (Button b in _orders.Query<Button>().ToList())
            {
                b.style.width = 52; b.style.minHeight = 44;
                b.style.marginLeft = b.style.marginRight = b.style.marginTop = b.style.marginBottom = 2;
                b.style.paddingLeft = b.style.paddingRight = 2;
                b.style.fontSize = 8.5f;
                b.style.whiteSpace = WhiteSpace.Normal;
                b.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            _group.style.width = 108;
            _fire.style.width = 108;
        }

        /// <summary>The bar and the orders placed for the panel's size now, under the safe area (an iPhone's island upright, its sides on its side).</summary>
        private void TouchPlace()
        {
            Rect panel = _root.layout;
            var size = new Vector2(panel.width, panel.height);
            if (!(size.x > 0) || size == _touchFor) return;
            _touchFor = size;
            Hacs.Viewer.Showcase.TouchLayout.Insets safe = Hacs.Viewer.Showcase.LiveTouch.SafeOverride
                ?? Hacs.Viewer.Showcase.TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), size);
            bool side = size.y <= 480f;
            if (side)
            {
                _bar.style.top = safe.Top + 56; _bar.style.left = Length.Percent(32); _bar.style.right = Length.Percent(22);
                _orders.style.top = safe.Top + 10; _orders.style.left = safe.Left + 10;
                _orders.style.maxWidth = size.x * 0.32f - safe.Left - 16;
            }
            else
            {
                _bar.style.top = safe.Top + 56; _bar.style.left = 12; _bar.style.right = 12;
                _orders.style.top = safe.Top + 100; _orders.style.left = safe.Left + 8;
                _orders.style.maxWidth = size.x - safe.Left - safe.Right - 16;
            }
        }

        private string Key(string key) => Touch ? "" : "  " + key;

        // ---- the buttons ----------------------------------------------------------------------------------------------------------

        private static LiveWatch Watch => LiveGameFlow.Running != null ? LiveGameFlow.Running.Watch : null;

        /// <summary>A key as the keyboard sends it: pressed and let go on the player's clock, read into the pad's next tick (the pad ignores it unless the man commands).</summary>
        private static void SendKey(string key)
        {
            LiveWatch watch = Watch;
            if (watch == null || !watch.Played) return;
            double now = watch.Now;
            watch.Pad.Keys.Press(key, now);
            watch.Pad.Keys.Release(key, now);
        }

        private static void GoAgain()
        {
            LiveWatch watch = Watch;
            if (watch != null) watch.NewBout(watch.Seed + 1);
        }

        private static void GoMenu()
        {
            if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
        }

        // ---- drawing --------------------------------------------------------------------------------------------------------------

        private static bool Ended(LiveWatch watch) =>
            watch.Shown != null && LiveGameFlow.Decided(watch.Shown.Banner) && !watch.MomentPlaying;

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.BattleHud.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            LiveWatch watch = Watch;
            BattleReading r = watch != null && watch.Sim is CSharpSim ? CSharpSim.Data.Battle : null;
            GamePhase phase = GameSession.Current.Phase;
            bool live = r != null && r.Battle && watch != null && (phase == GamePhase.Playing || phase == GamePhase.Ended);
            _root.style.display = live ? DisplayStyle.Flex : DisplayStyle.None;
            if (!live) return;
            if (Touch) TouchPlace();
            bool over = r.Over && Ended(watch);
            if (ReferenceEquals(r, _drawn) && over == _summaryShown) return;
            _drawn = r;
            _summaryShown = over;
            // (a watched battle has no side of the watcher's: the corner the reading counts from may be either, so the sides are shown red on the left and blue on the
            // right by their colours' names, never "your side" and "enemy")
            bool watched = !watch.Played;
            bool flip = watched && r.Corner != "red";
            BattleCount left = flip ? r.Theirs : r.Mine, right = flip ? r.Mine : r.Theirs;
            Color mine = r.Corner == "red" ^ flip ? Red : Blue, theirs = r.Corner == "red" ^ flip ? Blue : Red;

            // the front: where the two sides' fit meet (battlebar.js barLayout)
            int fitBoth = left.Fit + right.Fit, total = left.Start + right.Start;
            float front = fitBoth > 0 ? 100f * left.Fit / fitBoth : total > 0 ? 100f * left.Start / total : 50f;
            _fillMine.style.width = Length.Percent(front);
            _fillMine.style.backgroundColor = mine;
            _fillTheirs.style.width = Length.Percent(100f - front);
            _fillTheirs.style.backgroundColor = theirs;
            _mineText.text = (watched ? W("red") : W("yourSide")) + "  " + left.Fit + " / " + left.Start;
            _theirsText.text = right.Fit + " / " + right.Start + "  " + (watched ? W("blue") : W("enemy"));
            SideEdge(_mineText, mine, true);
            SideEdge(_theirsText, theirs, false);

            // the orders: live only while he commands; the standing one lit
            _orders.style.display = watch.Played && !over ? DisplayStyle.Flex : DisplayStyle.None;
            _group.text = W("group") + ": " + (r.Group == "all" ? W("all") : r.Group) + Key("[ ]");
            for (int i = 0; i < _kinds.Count; i++) Light(_kinds[i].Value, r.CanCommand, _kinds[i].Key == r.Standing);
            Light(_fire, r.CanCommand && r.CanFire, r.HoldingFire);
            _fire.text = (r.HoldingFire ? W("fireAtWill") : W("holdFire")) + Key(HostSpec.FireOrderKey.ToUpperInvariant());
            Light(_charge, r.CanCommand && r.CanFinalCharge, false);
            Light(_group, r.CanCommand, false);

            _summary.style.display = over ? DisplayStyle.Flex : DisplayStyle.None;
            if (over) Summarize(r, watched, left, right);
        }

        private static void Light(Button b, bool enabled, bool lit)
        {
            b.SetEnabled(enabled);
            b.style.backgroundColor = lit ? Lit : Idle;
        }

        private void Summarize(BattleReading r, bool watched, BattleCount mine, BattleCount theirs)
        {
            bool draw = r.Winner == "draw";
            bool won = r.Winner == r.Corner;
            // (watched: the winner by its colour, "Red wins", in its colour; played: victory or defeat for the player's side)
            string winner = W(r.Winner == "red" ? "red" : "blue");
            _title.text = draw ? W("draw") : watched ? winner + (_lang == Lang.Zh ? "" : " ") + W("wins") : won ? W("victory") : W("defeat");
            _title.style.color = draw ? Ink : watched ? (r.Winner == "red" ? Red : Blue) : won ? new Color(0.9f, 0.75f, 0.3f) : new Color(0.8f, 0.35f, 0.3f);
            int whole = (int)Math.Max(0, Math.Round(r.Time));
            _sub.text = (draw ? W("neitherWon") : W(r.Winner == "red" ? "red" : "blue") + (_lang == Lang.Zh ? "" : " ") + W("holdsField")) + (string.IsNullOrEmpty(r.How) ? "" : "  -  " + r.How)
                + "  -  " + (whole / 60).ToString(CultureInfo.InvariantCulture) + ":" + (whole % 60).ToString("00", CultureInfo.InvariantCulture);
            _rows.Clear();
            Row("", watched ? W("red") : W("yourSide"), watched ? W("blue") : W("enemy"), true);
            Row(W("men"), mine.Start, theirs.Start);
            Row(W("standing"), mine.Fit, theirs.Fit);
            Row(W("killed"), mine.Dead, theirs.Dead);
            Row(W("fled"), mine.Fled, theirs.Fled);
            Row(W("wounded"), mine.Lost - mine.Dead - mine.Fled, theirs.Lost - theirs.Dead - theirs.Fled);
        }

        private void Row(string label, int mine, int theirs) =>
            Row(label, mine.ToString(CultureInfo.InvariantCulture), theirs.ToString(CultureInfo.InvariantCulture), false);

        private void Row(string label, string mine, string theirs, bool head)
        {
            VisualElement row = Box(_rows);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            Label l = Words(row, mine, head ? 14 : 15);
            l.style.minWidth = 70;
            Label c = Words(row, label, 13);
            c.style.color = new Color(0.7f, 0.65f, 0.55f);
            c.style.flexGrow = 1;
            c.style.unityTextAlign = TextAnchor.MiddleCenter;
            Label t = Words(row, theirs, head ? 14 : 15);
            t.style.minWidth = 70;
            t.style.unityTextAlign = TextAnchor.MiddleRight;
        }
    }
}
