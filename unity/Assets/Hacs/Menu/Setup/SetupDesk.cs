using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Engine;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The one door the menu's screens reach the sim's setup content by (so Hacs.Menu.UI names no sim type): made once from the sim's data files
    /// (<paramref name="readData"/>: a file of Assets/Hacs/Sim/Data by its name), it lists the custom battle's grounds and factions and opens a
    /// <see cref="MusterSheet"/> for a battle card or a custom battle. Nothing in its face is a sim type.
    /// </summary>
    public sealed class SetupDesk
    {
        private readonly GameContent _content;

        private SetupDesk(GameContent content)
        {
            _content = content;
            Maps = CustomMaps.Of(content);
            Factions = CustomFactions.Of(content);
        }

        /// <summary>The desk over the sim's content, made from <paramref name="readData"/> (as the live host makes it).</summary>
        public static SetupDesk Open(Func<string, string> readData)
        {
            return new SetupDesk(GameContents.Load(readData));
        }

        /// <summary>Over a content already made (the tests').</summary>
        public static SetupDesk Over(GameContent content) => new SetupDesk(content ?? throw new ArgumentNullException(nameof(content)));

        public CustomMaps Maps { get; }

        /// <summary>The grounds a custom battle can be fought on here: <see cref="Maps"/> but those the engine has not ported (a ground made of a place the port lacks is skipped).</summary>
        public IReadOnlyList<string> Grounds
        {
            get
            {
                if (_grounds != null) return _grounds;
                var list = new List<string>();
                foreach (string key in Maps.Keys)
                {
                    try
                    {
                        _content.Custom.CustomWeathersOf(key);
                        list.Add(key);
                    }
                    catch (NotPortedException)
                    {
                    }
                }
                return _grounds = list;
            }
        }

        private List<string> _grounds;

        public CustomFactions Factions { get; }

        /// <summary>A ground's name as the content gives it (its key where it has none).</summary>
        public string MapLabel(string key)
        {
            var maps = _content.Custom.C["maps"];
            return maps.Has(key) && maps[key].Has("label") ? maps[key]["label"].Text() : key;
        }

        /// <summary>A ground's icon (an icons.json key) as the content gives it; null where it has none.</summary>
        public string MapIcon(string key)
        {
            var maps = _content.Custom.C["maps"];
            return maps.Has(key) && maps[key].Has("icon") && !maps[key]["icon"].IsNull ? maps[key]["icon"].Text() : null;
        }

        /// <summary>The setup of the battle card <paramref name="key"/> (each side as the card has it).</summary>
        public MusterSheet Battle(string key) => MusterSheet.ForBattle(_content, key);

        /// <summary>The store of saved sides and fighters over this content (the router hands PlayerPrefs in as <paramref name="read"/> and <paramref name="write"/>).</summary>
        public SavedSetupStore Saves(Func<string> read, Action<string> write) => new SavedSetupStore(_content, read, write);

        /// <summary>The saved sides of a setup sheet over this content's store (what the battle setup screen is handed).</summary>
        public SideSaves SideSavesFor(MusterSheet sheet, Func<string> read, Action<string> write) => new SideSaves(sheet, Saves(read, write));

        /// <summary>The setup of a custom battle from its file as <see cref="MusterSheet.Save"/> wrote it (the one kept last); null where the file will not read.</summary>
        public MusterSheet CustomFromFile(string battleJson)
        {
            try
            {
                LevelPlain file = _content.Custom.SettleBattle(LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(battleJson, "battle")));
                return MusterSheet.OfCustom(_content, file);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The setup of a custom battle on <paramref name="map"/> between the two factions.</summary>
        public MusterSheet Custom(string map, string red, string blue) => MusterSheet.ForCustom(_content, map, red, blue);

        /// <summary>
        /// The setup of a custom battle on <paramref name="map"/> in <paramref name="weather"/> (one of <see cref="WeathersOf"/>; null: the content's default), the two
        /// factions each with allies fighting beside them (at most <see cref="MaxAllies"/> a side; their men are in the side's army).
        /// </summary>
        public MusterSheet Custom(string map, string red, string blue, string weather, IReadOnlyList<string> redAllies, IReadOnlyList<string> blueAllies) =>
            MusterSheet.ForCustom(_content, map, red, blue, weather, redAllies, blueAllies);

        /// <summary>The weathers the ground <paramref name="map"/> offers (none where it has no weathers of its own), the content's default first.</summary>
        public CustomWeathers WeathersOf(string map) => CustomWeathers.Of(_content, map);

        /// <summary>The most allies a side may have (custombattle.js CUSTOM_BATTLE.allies).</summary>
        public int MaxAllies => (int)_content.Custom.C["allies"].Number();
    }
}
