using System;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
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
            Apply();
        }

        /// <summary>The kept choices put in force: the mouse, the screen's size.</summary>
        public static void Apply()
        {
            LiveMouse.Strikes = PlayerPrefs.GetString(PrefKeys.MouseStrikes, "on") != "off";
            HudPanelScale.UserScale = Size() / 100f;
        }

        private static int Size() => int.TryParse(PlayerPrefs.GetString(PrefKeys.HudSize, "100"), out int kept) && kept >= 70 && kept <= 150 ? kept : 100;

        /// <summary>The section: <paramref name="screen"/> with the mouse's and the size's rows over the keys.</summary>
        public static VisualElement Build(Lang lang, bool screen)
        {
            var section = new VisualElement { name = "row-keys" };
            section.AddToClassList("row-block");
            if (screen) foreach (VisualElement row in Screen(lang)) section.Add(row);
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
            return section;
        }

        private static VisualElement Row(Lang lang, KeyAction action, List<(string, Button)> caps)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0.93f, 0.9f, 0.83f, 0.12f);
            row.style.paddingTop = row.style.paddingBottom = 3;
            row.Add(new Label(HudWords.Of(lang, action.Word)) { pickingMode = PickingMode.Ignore });
            var cap = new Button { name = "key-" + action.Id, focusable = false };
            cap.RemoveFromClassList(Button.ussClassName);
            cap.AddToClassList("option");
            cap.style.minHeight = 24;
            cap.style.minWidth = 56;
            cap.style.unityTextAlign = TextAnchor.MiddleCenter;
            cap.style.marginRight = 0;
            cap.style.paddingTop = cap.style.paddingBottom = 2;
            cap.style.paddingLeft = cap.style.paddingRight = 8;
            cap.text = KeyBook.Cap(BattleHud.Book.KeyOf(action.Id), lang);
            cap.clicked += () => Listen(lang, action.Id, cap, caps);
            row.Add(cap);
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
            _listening?.Pause();
            Draw(lang, caps);
            cap.text = HudWords.Of(lang, "keys.press");
            cap.EnableInClassList("on", true);
            _listening = cap.schedule.Execute(() =>
            {
                string key = LiveKeyboard.PressedNow();
                if (key == null) return;
                _listening?.Pause();
                _listening = null;
                Waiting = false;
                if (key != "escape" && BattleHud.Book.Bind(id, key)) BattleHud.KeepBook();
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
