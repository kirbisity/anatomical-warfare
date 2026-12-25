using System;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using PadKey = Hacs.Menu.PadKey;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The fight's keys and the battle screen's own settings, as the menu's Settings and the pause show them: each action with its key on a cap, pressed to give it another (the next key
    /// pressed; Escape leaves it; a key another action has changes places with it), all of them back as at first, whether the mouse strikes, and the size of the battle screen.
    /// </summary>
    public static class KeySettingsRows
    {
        private static readonly string[] Groups = { "move", "fight", "arms", "orders" };
        private static readonly string[] Sizes = { "85", "100", "115", "130" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SettingsScreen.KeysSection = strings => Build(strings.Lang, true);
            if (!Application.isMobilePlatform) SettingsScreen.AutoNow = Hacs.Viewer.Showcase.Fx.ShowcaseQuality.AutoNow;
            Apply();
        }

        /// <summary>The kept choices put in force: the mouse, the screen's size.</summary>
        public static void Apply()
        {
            LiveMouse.Strikes = PlayerPrefs.GetString(PrefKeys.MouseStrikes, "on") != "off";
            HudPanelScale.UserScale = Size() / 100f;
            BattleHud.ReadMarks();
        }

        private static int Size() => int.TryParse(PlayerPrefs.GetString(PrefKeys.HudSize, "100"), out int kept) && kept >= 70 && kept <= 150 ? kept : 100;

        /// <summary>The section: <paramref name="screen"/> with the mouse's and the size's rows over the keys.</summary>
        public static VisualElement Build(Lang lang, bool screen)
        {
            var section = new VisualElement { name = "row-keys" };
            section.AddToClassList("row-block");
            if (screen) foreach (VisualElement row in Screen(lang)) section.Add(row);
            // (the pad's own first with the pad in hand; under the keys while they are)
            VisualElement pad = PadDevice.Present ? Pad(lang) : null;
            if (pad != null && PadDevice.Using) section.Add(pad);
            var title = new Label(HudWords.Of(lang, "hud.controls").ToUpperInvariant());
            title.AddToClassList("row-title");
            section.Add(title);
            var note = new Label(HudWords.Of(lang, "keys.change"));
            note.AddToClassList("row-note");
            section.Add(note);
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexWrap = Wrap.Wrap;
            section.Add(columns);
            var caps = new List<(string Id, Button Cap)>();
            foreach (string group in Groups)
            {
                var column = new VisualElement();
                column.style.width = 270;
                column.style.marginRight = 28;
                column.style.marginBottom = 14;
                var head = new Label(HudWords.Of(lang, "keys.group." + group));
                head.AddToClassList("gold");
                head.AddToClassList("row-title");
                column.Add(head);
                foreach (KeyAction action in KeyBook.All)
                    if (action.Group == group) column.Add(Row(lang, action, caps));
                columns.Add(column);
            }
            var reset = new Button { text = HudWords.Of(lang, "keys.reset"), name = "keys-reset" };
            reset.RemoveFromClassList(Button.ussClassName);
            reset.AddToClassList("option");
            reset.clicked += () => { BattleHud.Book.Reset(); BattleHud.KeepBook(); Draw(lang, caps); };
            section.Add(reset);
            if (pad != null && !PadDevice.Using) section.Add(pad);
            return section;
        }

        // ---- the gamepad -----------------------------------------------------------------------------------------------------------

        private static readonly string[] Switch = { "on", "off" };

        /// <summary>The pad's part: vibration, the sticks, then each action with its button's picture, pressed to give it another.</summary>
        private static VisualElement Pad(Lang lang)
        {
            string W(string key) => HudWords.Of(lang, key);
            var part = new VisualElement { name = "row-pad" };
            part.style.marginBottom = 18;
            var title = new Label(W("pad.controller").ToUpperInvariant());
            title.AddToClassList("row-title");
            part.Add(title);
            HitFeelSettings feel = HitFeelPrefs.Current;
            PadSettings sticks = PadDevice.Settings;
            string[] words = { W("pad.on"), W("pad.off") };
            var first = new VisualElement();
            first.style.flexDirection = FlexDirection.Row;
            first.style.flexWrap = Wrap.Wrap;
            void One(VisualElement row) { row.style.marginRight = 34; first.Add(row); }
            One(Choice(lang, "row-rumble", "pad.rumble", Switch, words, feel.On("haptic") ? "on" : "off", v =>
            {
                feel.SetOn("haptic", v == "on");
                HitFeelPrefs.Save();
                if (v == "on") PadDevice.Rumble(PadRumble.Of("landed", false, 0.6f));
            }));
            string[] deads = Texts(PadSettings.Deads), looks = Texts(PadSettings.Looks);
            One(Choice(lang, "row-dead", "pad.dead", deads, Array.ConvertAll(deads, d => W("pad.dead." + d)), sticks.Dead.ToString(), v => { sticks.Dead = int.Parse(v); PadDevice.Keep(); }));
            One(Choice(lang, "row-look", "pad.look", looks, Array.ConvertAll(looks, l => l + "%"), sticks.Look.ToString(), v => { sticks.Look = int.Parse(v); PadDevice.Keep(); }));
            One(Choice(lang, "row-invert", "pad.invert", new[] { "off", "on" }, new[] { W("pad.invert.off"), W("pad.invert.on") }, sticks.Invert ? "on" : "off", v => { sticks.Invert = v == "on"; PadDevice.Keep(); }));
            part.Add(first);
            var note = new Label(PadDevice.Say(W("pad.changeNote"), lang));
            note.AddToClassList("row-note");
            _map = new PadMap(lang);
            // (in the pause's narrow half there is no room for it: the list says the same)
            _map.RegisterCallback<GeometryChangedEvent>(_ => { if (part.layout.width > 0f && part.layout.width < 860f) part.Q("pad-map").style.display = DisplayStyle.None; });
            part.Add(_map);
            part.Add(note);
            var columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexWrap = Wrap.Wrap;
            part.Add(columns);
            var caps = new List<(string Id, Button Cap)>();
            VisualElement column = null;
            for (int i = 0; i < PadBook.All.Count; i++)
            {
                if (i % 5 == 0)
                {
                    column = new VisualElement();
                    column.style.width = 270;
                    column.style.marginRight = 28;
                    column.style.marginBottom = 14;
                    columns.Add(column);
                }
                PadAction action = PadBook.All[i];
                Button cap = Cap("pad-" + action.Id);
                Picture(cap, PadDevice.Book.KeyOf(action.Id));
                cap.clicked += () => ListenPad(lang, action.Id, cap, caps);
                column.Add(Line(W(action.Word), cap));
                caps.Add((action.Id, cap));
            }
            var reset = new Button { text = W("pad.reset"), name = "pad-reset" };
            reset.RemoveFromClassList(Button.ussClassName);
            reset.AddToClassList("option");
            reset.clicked += () => { PadDevice.Book.Reset(); PadDevice.Keep(); DrawPad(caps); };
            part.Add(reset);
            return part;
        }

        private static string[] Texts(IReadOnlyList<int> numbers)
        {
            var texts = new string[numbers.Count];
            for (int i = 0; i < texts.Length; i++) texts[i] = numbers[i].ToString();
            return texts;
        }

        private static void Picture(Button cap, PadKey key)
        {
            cap.text = "";
            cap.Clear();
            cap.style.alignItems = Align.Center;
            cap.style.justifyContent = Justify.Center;
            var picture = new PadGlyph(key, PadDevice.Family, 20f);
            picture.style.marginRight = 0;
            cap.Add(picture);
        }

        private static PadMap _map;

        private static void DrawPad(List<(string Id, Button Cap)> caps)
        {
            _map?.Refresh();
            foreach ((string id, Button cap) in caps)
            {
                cap.EnableInClassList("on", false);
                Picture(cap, PadDevice.Book.KeyOf(id));
            }
        }

        /// <summary>The next button pressed is the action's; Menu, or a key, leaves it as it is.</summary>
        private static void ListenPad(Lang lang, string id, Button cap, List<(string Id, Button Cap)> caps)
        {
            Stop();
            DrawPad(caps);
            cap.Clear();
            cap.text = HudWords.Of(lang, "pad.press");
            cap.EnableInClassList("on", true);
            // (the press that chose the cap is not its answer: asked from the next frame, once that is let go)
            bool free = false;
            _listening = cap.schedule.Execute(() =>
            {
                PadDevice.Poll();
                PadReader pad = PadDevice.Reader;
                if (!free) { free = pad.Now.Buttons == 0; if (LiveKeyboard.PressedNow() == null) return; }
                PadKey key = pad.First();
                if (key == PadKey.None && LiveKeyboard.PressedNow() == null) return;
                Stop();
                if (PadDevice.Book.Bind(id, key)) PadDevice.Keep();
                DrawPad(caps);
            }).Every(0);
            Waiting = true;
            cap.RegisterCallback<DetachFromPanelEvent>(_ => Waiting = false);
        }

        private static void Stop()
        {
            _listening?.Pause();
            _listening = null;
            Waiting = false;
        }

        private static VisualElement Line(string words, Button cap)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0.93f, 0.9f, 0.83f, 0.12f);
            row.style.paddingTop = row.style.paddingBottom = 3;
            var label = new Label(words) { pickingMode = PickingMode.Ignore };
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.flexShrink = 1;
            row.Add(label);
            row.Add(cap);
            return row;
        }

        private static Button Cap(string name)
        {
            var cap = new Button { name = name, focusable = false };
            cap.RemoveFromClassList(Button.ussClassName);
            cap.AddToClassList("option");
            cap.style.minHeight = 24;
            cap.style.minWidth = 56;
            cap.style.unityTextAlign = TextAnchor.MiddleCenter;
            cap.style.marginRight = 0;
            cap.style.paddingTop = cap.style.paddingBottom = 2;
            cap.style.paddingLeft = cap.style.paddingRight = 8;
            return cap;
        }

        private static VisualElement Row(Lang lang, KeyAction action, List<(string, Button)> caps)
        {
            Button cap = Cap("key-" + action.Id);
            cap.text = KeyBook.Cap(BattleHud.Book.KeyOf(action.Id), lang);
            cap.clicked += () => Listen(lang, action.Id, cap, caps);
            VisualElement row = Line(HudWords.Of(lang, action.Word), cap);
            caps.Add((action.Id, cap));
            return row;
        }

        private static void Draw(Lang lang, List<(string Id, Button Cap)> caps)
        {
            foreach ((string id, Button cap) in caps)
            {
                cap.EnableInClassList("on", false);
                cap.text = KeyBook.Cap(BattleHud.Book.KeyOf(id), lang);
            }
        }

        private static IVisualElementScheduledItem _listening;

        /// <summary>The next key pressed is the action's (asked of the keyboard each frame while the cap waits).</summary>
        private static void Listen(Lang lang, string id, Button cap, List<(string, Button)> caps)
        {
            Stop();
            Draw(lang, caps);
            bool free = false;
            cap.text = HudWords.Of(lang, "keys.press");
            cap.EnableInClassList("on", true);
            _listening = cap.schedule.Execute(() =>
            {
                string key = LiveKeyboard.PressedNow();
                PadDevice.Poll();
                free |= PadDevice.Reader.Now.Buttons == 0;
                if (key == null && !(free && PadDevice.Reader.First() != PadKey.None)) return;
                Stop();
                if (key != null && key != "escape" && BattleHud.Book.Bind(id, key)) BattleHud.KeepBook();
                Draw(lang, caps);
            }).Every(0);
            Waiting = true;
            cap.RegisterCallback<DetachFromPanelEvent>(_ => Waiting = false);
        }

        /// <summary>A cap waits for its key: Escape leaves it alone, and closes nothing.</summary>
        public static bool Waiting { get; private set; }

        /// <summary>The battle screen's own choices: the mouse's strikes, its size.</summary>
        public static IEnumerable<VisualElement> Screen(Lang lang)
        {
            yield return Choice(lang, "row-mouse", "keys.mouse", new[] { "on", "off" }, new[] { HudWords.Of(lang, "keys.mouse.on"), HudWords.Of(lang, "keys.mouse.off") },
                PlayerPrefs.GetString(PrefKeys.MouseStrikes, "on"), v => { PlayerPrefs.SetString(PrefKeys.MouseStrikes, v); Apply(); });
            yield return Choice(lang, "row-hudsize", "keys.size", Sizes, Array.ConvertAll(Sizes, s => s + "%"), Size().ToString(), v => { PlayerPrefs.SetString(PrefKeys.HudSize, v); Apply(); });
            string[] onOff = { "on", "off" }, said = { HudWords.Of(lang, "pad.on"), HudWords.Of(lang, "pad.off") };
            yield return Choice(lang, "row-generals", "marks.generals", onOff, said, BattleHud.GeneralsMarked ? "on" : "off", v => { PlayerPrefs.SetString(PrefKeys.GeneralMarks, v); Apply(); });
            yield return Choice(lang, "row-rings", "marks.rings", onOff, said, BattleHud.RingsShown ? "on" : "off", v => { PlayerPrefs.SetString(PrefKeys.SideRings, v); Apply(); });
            yield return Blows(lang);
        }

        /// <summary>What the colours of the blows say (fightui/kit.js fightUiLegend): each kind's colour beside its name, as the mark on the man and the blow's name are edged.</summary>
        private static VisualElement Blows(Lang lang)
        {
            var row = new VisualElement { name = "row-blows", pickingMode = PickingMode.Ignore };
            row.style.marginBottom = 14;
            var head = new Label(HudWords.Of(lang, "blows.colours").ToUpperInvariant());
            head.AddToClassList("row-title");
            row.Add(head);
            var kinds = new VisualElement();
            kinds.style.flexDirection = FlexDirection.Row;
            kinds.style.flexWrap = Wrap.Wrap;
            row.Add(kinds);
            foreach (KeyValuePair<string, Color> each in BattleHud.BlowColour)
            {
                var kind = new VisualElement();
                kind.style.flexDirection = FlexDirection.Row;
                kind.style.alignItems = Align.Center;
                kind.style.marginRight = 18;
                kind.style.marginBottom = 4;
                var patch = new VisualElement();
                patch.style.width = patch.style.height = 12;
                patch.style.marginRight = 7;
                patch.style.backgroundColor = each.Value;
                patch.style.borderTopLeftRadius = patch.style.borderTopRightRadius = patch.style.borderBottomLeftRadius = patch.style.borderBottomRightRadius = 6;
                kind.Add(patch);
                kind.Add(new Label(HudWords.Of(lang, "blows." + each.Key)));
                kinds.Add(kind);
            }
            return row;
        }

        /// <summary>A row of one choice among a few, in the Settings' own classes.</summary>
        public static VisualElement Choice(Lang lang, string name, string title, string[] values, string[] words, string held, Action<string> pick)
        {
            var row = new VisualElement { name = name };
            row.style.marginBottom = 14;
            var head = new Label(HudWords.Of(lang, title).ToUpperInvariant());
            head.AddToClassList("row-title");
            row.Add(head);
            var options = new VisualElement();
            options.AddToClassList("options");
            row.Add(options);
            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i];
                var b = new Button { text = words[i], name = name + "-" + value, focusable = false };
                b.RemoveFromClassList(Button.ussClassName);
                b.AddToClassList("option");
                b.EnableInClassList("on", value == held);
                b.clicked += () =>
                {
                    pick(value);
                    foreach (VisualElement each in options.Children()) each.EnableInClassList("on", each == b);
                };
                options.Add(b);
            }
            return row;
        }
    }
}
