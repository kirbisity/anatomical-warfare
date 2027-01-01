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
        private readonly Label _weatherTitle, _hourTitle;
        private readonly VisualElement _weathers, _hours;
        private readonly Func<string, CustomWeathers> _weathersOf;
        private string _skyFor;

        public VersusStagePanel(Strings strings, VersusStage stage, Func<string, CustomWeathers> weathersOf = null)
        {
            _strings = strings;
            _stage = stage;
            _weathersOf = weathersOf;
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
            // (the chosen place's weathers and hours, where it has them: Pyongyang's snow, the canal town's mist)
            Root.Add(_weatherTitle = Title("weather-title"));
            Root.Add(_weathers = Row("weather-row"));
            Root.Add(_hourTitle = Title("hour-title"));
            Root.Add(_hours = Row("hour-row"));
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
            _weatherTitle.text = _strings.T("battle.weather");
            _hourTitle.text = _strings.T("battle.hour");
            _skyFor = null;
            for (int i = 0; i < _places.Length; i++) _places[i].text = _strings.T("page.place." + VersusStage.PlaceKeys[i]);
            Show();
        }

        private void Show()
        {
            for (int i = 0; i < _play.Length; i++) Mark(_play[i], _stage.PlayAs == i - 1);
            Mark(_auto, !_stage.PlaceChosen);   // while the fighters pick the place, no place is claimed
            for (int i = 0; i < _places.Length; i++) Mark(_places[i], _stage.PlaceChosen && _stage.PlaceIndex == i);
            Sky();
        }

        private void Sky()
        {
            string place = _stage.PlaceChosen ? _stage.Place : "";
            if (_skyFor != place)
            {
                _skyFor = place;
                _weathers.Clear();
                _hours.Clear();
                CustomWeathers weathers = place.Length > 0 ? _weathersOf?.Invoke(place) : null;
                if (weathers != null)
                    foreach (WeatherOption option in weathers.Options)
                    {
                        string key = option.Key;
                        Button one = Choice("weather-" + key, () => { _stage.Weather = key; Show(); });
                        one.text = _strings.Name(option.Label);
                        _weathers.Add(one);
                    }
                // (12-25: the shared weather's storm, on the grounds it is offered on; a duel's weather is the picture's alone already)
                if (Hacs.Prefs.BattleSky.OffersStorm(place) && (weathers == null || !weathers.Has(Hacs.Prefs.BattleSky.StormKey)))
                {
                    Button storm = Choice("weather-" + Hacs.Prefs.BattleSky.StormKey, () => { _stage.Weather = Hacs.Prefs.BattleSky.StormKey; Show(); });
                    storm.text = _strings.T("weather.storm");
                    _weathers.Add(storm);
                }
                if (Hacs.Prefs.BattleSky.Offers(place))
                    for (int i = -1; i < Hacs.Prefs.BattleSky.Hours.Length; i++)
                    {
                        string key = i < 0 ? null : Hacs.Prefs.BattleSky.Hours[i];
                        Button one = Choice("hour-" + (key ?? "any"), () => { _stage.Hour = key; Show(); });
                        one.text = _strings.T("hour." + (key ?? "any"));
                        _hours.Add(one);
                    }
                _weatherTitle.style.display = _weathers.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _hourTitle.style.display = _hours.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            for (int i = 0; i < _weathers.childCount; i++)
            {
                var one = (Button)_weathers[i];
                Mark(one, one.name == "weather-" + _stage.Weather || _stage.Weather == null && i == 0);
            }
            for (int i = 0; i < _hours.childCount; i++)
            {
                var one = (Button)_hours[i];
                Mark(one, one.name == "hour-" + (_stage.Hour ?? "any"));
            }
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
