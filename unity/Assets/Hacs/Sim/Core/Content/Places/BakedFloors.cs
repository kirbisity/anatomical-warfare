// The levels that fight on a baked floor (P-WIRE, BAKED-PLACE.md section 9): the content pack's `tables/bakedfloors.json` names, for a level, the
// baked place and floor it is fought on. A level named here takes its Arena from the pack's baked place (BakedPlace.ArenaOf) instead of the
// level's generated tables (scenarios.js `arena`, the place's lie); a level not named keeps its tables, as before. One BakedPlace is read a
// place, one Arena made a floor, so a level's floor is one object as in the source.
//
// The floor's size is the FOUGHT size (the size battleOf draws the armies apart to: scenarios.js:1021 drawnApart widens the level's arena for
// its armies and caps it by SPREAD.room[scene]); an author cannot know it, so Scenarios.FoughtSize gives it for a level, and a baked floor
// whose half sizes are not the fought size is not used (the armies are laid for the fought size), and a test refuses such a pack by name.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public sealed class BakedFloors
    {
        /// <summary>The content pack's file of the levels' baked floors.</summary>
        public const string File = "tables/bakedfloors.json";

        private readonly DataFolder _content;
        private readonly DataNode _levels;
        private readonly OrderedMap<string, BakedPlace> _places = new OrderedMap<string, BakedPlace>();
        private readonly OrderedMap<string, Arena> _levelArenas = new OrderedMap<string, Arena>();

        private BakedFloors(DataFolder content, DataNode levels)
        {
            _content = content;
            _levels = levels;
        }

        /// <summary>The levels' baked floors of the game's content pack (DataFolder.Content()).</summary>
        public static BakedFloors Load() => From(DataFolder.Content());

        /// <summary>The levels' baked floors of <paramref name="content"/>: tables/bakedfloors.json, and its places/ files.</summary>
        public static BakedFloors From(DataFolder content)
        {
            DataNode root = content.Parse(File);
            if (root["version"].Int() != 1) throw new FormatException(root.Path + ": version " + root["version"].Int() + ", this reads 1");
            if (root["kind"].Text() != "baked-floors") throw new FormatException(root.Path + ".kind is \"" + root["kind"].Text() + "\"");
            return new BakedFloors(content, root["levels"]);
        }

        /// <summary>Whether the level <paramref name="level"/> is fought on a baked floor.</summary>
        public bool Has(string level) => level != null && _levels.Has(level);

        /// <summary>The levels fought on a baked floor, in the file's order.</summary>
        public List<string> Levels()
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in _levels.Members) keys.Add(member.Key); // js-for-of
            return keys;
        }

        /// <summary>The baked place the level is fought at (read once).</summary>
        public BakedPlace PlaceOf(string level)
        {
            string name = _levels[level]["place"].Text();
            if (_places.TryGetValue(name, out BakedPlace made)) return made;
            BakedPlace place = BakedPlace.Of(_content, name) ?? throw new FormatException(File + ": level " + level + " names the place " + name + ", whose file " + BakedPlace.PathOf(BakedPlace.KeyOf(name)) + " the pack does not hold");
            _places[name] = place;
            return place;
        }

        /// <summary>The name of the floor the level is fought on.</summary>
        public string FloorOf(string level) => _levels[level]["floor"].Text();

        /// <summary>
        /// The level's Arena from its baked floor (the same object every call), or null where the floor is not of the size <paramref name="halfX"/> x <paramref name="halfZ"/>, the
        /// level is fought at (Scenarios.FoughtSize): the level then keeps its generated tables (a mustered army's wider floor). A test holds each named level to its size.
        /// <paramref name="own"/> is the level's own works (the hand-built level's Arena.Works, null where it has none): the level lays them on the baked
        /// floor (BakedPlace.ArenaOf(floor, config, own), BAKED-PLACE.md section 9), so a walled level keeps its walls, stakes, ditches and breach; where it
        /// has none to lay, the floor's own object is returned, as before. One Arena a level: made once, then the same object.
        /// </summary>
        public Arena ArenaOf(string level, double halfX, double halfZ, Config config, Works own = null)
        {
            if (!FitsLevel(level, halfX, halfZ)) return null;
            if (_levelArenas.TryGetValue(level, out Arena made)) return made;
            Arena arena = PlaceOf(level).ArenaOf(FloorOf(level), config, own);
            _levelArenas[level] = arena;
            return arena;
        }

        /// <summary>Whether the level's baked floor is of the size <paramref name="halfX"/> x <paramref name="halfZ"/> the level is fought at (Scenarios.FoughtSize).</summary>
        public bool FitsLevel(string level, double halfX, double halfZ)
        {
            BakedPlace place = PlaceOf(level);
            string floor = FloorOf(level);
            if (!place.Floors.ContainsKey(floor)) throw new FormatException(File + ": level " + level + " names the floor " + floor + ", which " + place.Place + " does not offer");
            return Fits(place, floor, halfX, halfZ);
        }

        /// <summary>Whether the baked floor is of the size given (a floor serves the size it was baked for: the armies are laid for it).</summary>
        public static bool Fits(BakedPlace place, string floor, double halfX, double halfZ) => place.Floors[floor].HalfX == halfX && place.Floors[floor].HalfZ == halfZ;
    }
}
