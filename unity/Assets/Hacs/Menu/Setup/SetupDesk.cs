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
                    if (Hacs.Menu.Grounds.IsOld(key)) continue;   // (12-22: the old water town: the canal town is offered in its place)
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

        /// <summary>The fighters of the desk's content (what the setup's fighter editor starts others from).</summary>
        public VersusFighters Fighters => VersusFighters.Of(_content);

        /// <summary>A ground's name as the content gives it (its key where it has none).</summary>
        public string MapLabel(string key)
        {
            var ground = _content.Custom.GroundOf(key);
            return ground != null && ground.Has("label") ? ground["label"].Text() : key;
        }

        /// <summary>A ground's icon (an icons.json key) as the content gives it; null where it has none.</summary>
        public string MapIcon(string key)
        {
            var ground = _content.Custom.GroundOf(key);   // (pyongyang is made in code from the web's customPyongyang, icon 'castle', so it is not in the table file)
            return ground != null && ground.Has("icon") && !ground["icon"].IsNull ? ground["icon"].Text() : null;
        }

        /// <summary>The setup of the battle card <paramref name="key"/> (each side as the card has it).</summary>
        public MusterSheet Battle(string key) => MusterSheet.ForBattle(_content, key);

        /// <summary>The store of saved sides and fighters over this content (the router hands PlayerPrefs in as <paramref name="read"/> and <paramref name="write"/>).</summary>
        public SavedSetupStore Saves(Func<string> read, Action<string> write) => new SavedSetupStore(_content, read, write);

        /// <summary>The saved sides of a setup sheet over this content's store (what the battle setup screen is handed).</summary>
        public SideSaves SideSavesFor(MusterSheet sheet, Func<string> read, Action<string> write) => new SideSaves(sheet, Saves(read, write));

        /// <summary>
        /// A kept battle's file with its ground by the name it goes by now (12-22: a battle kept on the old water town opens on the canal town), all else in it as it was: the sides,
        /// their men, factions, allies, the man played. The two courts are the same 18 by 9 m.
        /// </summary>
        private LevelPlain Kept(string battleJson)
        {
            LevelPlain file = LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(battleJson, "battle"));
            string map = file["map"].Kind == LevelPlain.Kinds.String ? file["map"].Text() : null;
            if (Hacs.Menu.Grounds.IsOld(map)) file = file.With(("map", LevelPlain.Of(Hacs.Menu.Grounds.Of(map))));
            return _content.Custom.SettleBattle(file);
        }

        /// <summary>The setup of a custom battle from its file as <see cref="MusterSheet.Save"/> wrote it (the one kept last); null where the file will not read.</summary>
        public MusterSheet CustomFromFile(string battleJson)
        {
            try
            {
                LevelPlain file = Kept(battleJson);
                return MusterSheet.OfCustom(_content, file);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// What a kept custom battle's file picked: its ground, weather, each side's faction and allies (the picker opens on these). False for a file that cannot be read.
        /// </summary>
        public bool ReadPicks(string battleJson, out string map, out string weather, out string red, out string blue, out List<string> redAllies, out List<string> blueAllies)
        {
            map = weather = red = blue = null;
            redAllies = new List<string>();
            blueAllies = new List<string>();
            try
            {
                LevelPlain file = Kept(battleJson);
                map = file["map"].Text();
                if (file["weather"].Kind == LevelPlain.Kinds.String) weather = file["weather"].Text();
                red = file["factions"]["red"].Text();
                blue = file["factions"]["blue"].Text();
                foreach (LevelPlain ally in file["allies"]["red"].Items) redAllies.Add(ally.Text()); // js-for-of
                foreach (LevelPlain ally in file["allies"]["blue"].Items) blueAllies.Add(ally.Text()); // js-for-of
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The setup of a custom battle on <paramref name="map"/> between the two factions.</summary>
        public MusterSheet Custom(string map, string red, string blue) => MusterSheet.ForCustom(_content, Hacs.Menu.Grounds.Of(map), red, blue);

        /// <summary>
        /// The setup of a custom battle on <paramref name="map"/> in <paramref name="weather"/> (one of <see cref="WeathersOf"/>; null: the content's default), the two
        /// factions each with allies fighting beside them (at most <see cref="MaxAllies"/> a side; their men are in the side's army).
        /// </summary>
        public MusterSheet Custom(string map, string red, string blue, string weather, IReadOnlyList<string> redAllies, IReadOnlyList<string> blueAllies) =>
            MusterSheet.ForCustom(_content, Hacs.Menu.Grounds.Of(map), red, blue, weather, redAllies, blueAllies);

        /// <summary>The weathers the ground <paramref name="map"/> offers (none where it has no weathers of its own), the content's default first.</summary>
        public CustomWeathers WeathersOf(string map) => CustomWeathers.Of(_content, map);

        /// <summary>The most allies a side may have (custombattle.js CUSTOM_BATTLE.allies).</summary>
        public int MaxAllies => (int)_content.Custom.C["allies"].Number();
    }
}
