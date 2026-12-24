using System;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The start of a live duel (slice LS5): the bout's words, who plays (Watch, or one of the two corners: the HUD's Watch / Play red / Play blue,
    /// picked before the fight now) and Start. The router puts it over Battle Mode; `Started` carries the duel and the man played (-1: watched).
    /// </summary>
    public sealed class DuelScreen
    {
        private readonly Duel _duel;
        private readonly ScreenHead _head;
        private readonly Button[] _modes = new Button[3];
        private readonly Label _note;
        private readonly Strings _strings;
        private int _playAs = -1;

        public DuelScreen(VisualTreeAsset layout, Strings strings, Duel duel)
        {
            _duel = duel;
            _strings = strings;
            Root = layout.CloneTree();
            Root.StretchToParentSize();
            _head = new ScreenHead(Root.Q("head"), strings);
            _head.Back += () => Back?.Invoke();
            _head.Bind(duel.TitleIn(strings), duel.NoteIn(strings));
            foreach (Button button in Root.Query<Button>().ToList()) button.RemoveFromClassList(Button.ussClassName);
            Root.Q<CornerBrackets>().GrowOn(Root.Q("setup"), 24f);
            Root.Q<Label>("duel-kicker").text = duel.KickerIn(strings);
            Root.Q<Label>("duel-name").text = duel.TitleIn(strings);
            Root.Q<Label>("duel-note").text = duel.NoteIn(strings);
            Root.Q<Label>("who").text = strings.T("duel.who");
            _note = Root.Q<Label>("mode-note");
            string[] names = { "mode-watch", "mode-red", "mode-blue" };
            string[] words = { strings.T("duel.watch"), Play(duel.ManIn(strings, 0)), Play(duel.ManIn(strings, 1)) };
            for (int i = 0; i < 3; i++)
            {
                int player = i - 1;
                _modes[i] = Root.Q<Button>(names[i]);
                _modes[i].Q<Label>().text = words[i];
                _modes[i].clicked += () => Pick(player);
            }
            Root.Q("modes").Pad(PadMarks.Tabs);
            Root.Q<Button>("start").Pad(PadMarks.Start, PadMarks.First);
            Root.Q<Button>("start").Q<Label>().text = strings.T("menu.levels.tutorial.start");
            Root.Q<Button>("start").clicked += () => Started?.Invoke(_duel.Key, _playAs);
            Root.RegisterCallback<GeometryChangedEvent>(e =>
            {
                _head.Layout(e.newRect.width, e.newRect.height);
                Root.Q("body").style.marginTop = ScreenLayout.Gap(e.newRect.width, e.newRect.height);
            });
            Pick(-1);
        }

        public VisualElement Root { get; }

        public event Action Back;

        /// <summary>Start was pressed: the duel's key and the man played (-1: watch).</summary>
        public event Action<string, int> Started;

        /// <summary>Who plays now (-1: nobody, the fight is watched).</summary>
        public int PlayAs => _playAs;

        /// <summary>Watch (-1), or play the red corner (0) or the blue (1).</summary>
        public void Pick(int player)
        {
            _playAs = player;
            for (int i = 0; i < 3; i++) _modes[i].EnableInClassList("on", player == i - 1);
            _note.text = player < 0 ? _strings.T("duel.watchNote")
                : _strings.T("duel.playNote", new System.Collections.Generic.Dictionary<string, string> { ["name"] = _duel.ManIn(_strings, player) });
        }

        private string Play(string name) => _strings.T("duel.play", new System.Collections.Generic.Dictionary<string, string> { ["name"] = name });
    }
}
