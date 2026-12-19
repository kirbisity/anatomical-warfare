using System;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The versus screen's "how it is played" panel (lane DW-A): who is played (Watch, Play red, Play blue) and the place the bout is fought in
    /// (the places the sandbox stages). It edits a <see cref="VersusStage"/>; the screen places it above Fight and calls <see cref="Bind"/> when the language changes.
    /// </summary>
    public sealed class VersusStagePanel
    {
        private static readonly Color Gold = new Color(0.93f, 0.86f, 0.7f);
        private static readonly Color Dim = new Color(0.75f, 0.72f, 0.66f);

        private readonly Strings _strings;
        private readonly VersusStage _stage;
        private readonly Label _placeTitle;
        private readonly Button[] _play = new Button[3];
        private readonly Button[] _places;
        private readonly Button _auto;

        public VersusStagePanel(Strings strings, VersusStage stage)
        {
            _strings = strings;
            _stage = stage;
            Root = new VisualElement { name = "versus-stage" };
            Root.style.marginTop = 12;

            var playRow = Row("play-row");
            string[] playNames = { "watch", "play-red", "play-blue" };
            for (int i = 0; i < 3; i++)
            {
                int side = i - 1;
                _play[i] = Choice(playNames[i], () => { _stage.SetPlayAs(side); Show(); });
                playRow.Add(_play[i]);
            }
            Root.Add(playRow);

            _placeTitle = Title("place-title");
            Root.Add(_placeTitle);
            var placeRow = Row("place-row");
            _auto = Choice("place-auto", () => { _stage.ClearPlace(); Show(); });
            placeRow.Add(_auto);
            _places = new Button[VersusStage.PlaceKeys.Count];
            for (int i = 0; i < _places.Length; i++)
            {
                int at = i;
                _places[i] = Choice("place-" + VersusStage.PlaceKeys[i], () => { _stage.SetPlace(at); Show(); });
                placeRow.Add(_places[i]);
            }
            Root.Add(placeRow);
        }

        public VisualElement Root { get; }

        /// <summary>Sets the side played (what pressing Watch, Play red or Play blue does).</summary>
        public void SetPlayAs(int side)
        {
            _stage.SetPlayAs(side);
            Show();
        }

        /// <summary>Sets the place by its key (what pressing its button does).</summary>
        public void SetPlace(string key)
        {
            _stage.SetPlace(key);
            Show();
        }

        public void Bind()
        {
            _placeTitle.text = _strings.T("page.scene");
            _play[0].text = _strings.T("page.watch");
            _play[1].text = _strings.T("page.playRed");
            _play[2].text = _strings.T("page.playBlue");
            _auto.text = PickerWords.Of(_strings, "autoPlace");
            for (int i = 0; i < _places.Length; i++) _places[i].text = _strings.T("page.place." + VersusStage.PlaceKeys[i]);
            Show();
        }

        private void Show()
        {
            for (int i = 0; i < _play.Length; i++) Mark(_play[i], _stage.PlayAs == i - 1);
            Mark(_auto, !_stage.PlaceChosen);   // while the fighters pick the place, no place is claimed
            for (int i = 0; i < _places.Length; i++) Mark(_places[i], _stage.PlaceChosen && _stage.PlaceIndex == i);
        }

        private static void Mark(Button button, bool on) =>
            button.style.backgroundColor = on ? new Color(0.93f, 0.86f, 0.7f, 0.25f) : new Color(0, 0, 0, 0.3f);

        private static Label Title(string name)
        {
            var title = new Label { name = name };
            title.style.color = Dim;
            title.style.fontSize = 12;
            title.style.marginTop = 6;
            return title;
        }

        private static VisualElement Row(string name)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        private static Button Choice(string name, Action pressed)
        {
            var button = new Button(pressed) { name = name };
            button.RemoveFromClassList(Button.ussClassName);
            button.style.color = Gold;
            button.style.fontSize = 13;
            button.style.paddingTop = button.style.paddingBottom = 4;
            button.style.paddingLeft = button.style.paddingRight = 10;
            button.style.marginLeft = button.style.marginTop = 0;
            button.style.marginRight = button.style.marginBottom = 4;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = new Color(0.93f, 0.86f, 0.7f, 0.4f);
            return button;
        }
    }
}
