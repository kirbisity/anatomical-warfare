// P-BAKE-R (PARITY D57; unity/Docs~/lead/BAKED-PLACE.md): the baked place format and its reader, proven C# against C#.
// - TheBakedFloorFightsAsTheHandBuilt: three hand-built places, each baked by BakedPlaceExport from the Battle Mode levels' worlds 0 that
//   tables/bakedfloors.json names a floor of there (every named floor, so a place may carry more than `main`; the field
//   under `thirty`, its land the lie; Pyongyang's town under `pyongyang`, its 931 solids; Sarhu under `byeokjegwan`, its land levelled
//   under the mud), are the committed files `Content/places/<key>.json` (the exporter's text, so the files are the sim's data, not typed);
//   the level's world made again with the floor read from that file has the hand-built floor by value and the same worldHash at world 0
//   and after each of 60 think-then-step steps.
// - Round trips: each committed file read, written and read again is the same text and the same floors; a field cut into chunk files
//   reads back the same; a broken chunk edge, a missing chunk, a wrong corner count and an unknown key are refused by name.
// - Export (explicit): writes the three files from the sim's data (run once by name; the files are committed).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Places
{
    public class BakedPlaceTests
    {
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private const string Floor = "main";
        private const int Steps = 60;
        private const double Dt = 1.0 / 60;

        /// <summary>(level, its place): an open field, a town of solids, a field with soft ground.</summary>
        private static readonly object[] Places =
        {
            new object[] { "thirty", "field" },
            new object[] { "pyongyang", "pyongyangtown" },
            new object[] { "byeokjegwan", "sarhu" },
        };

        /// <summary>The place's floor <paramref name="floor"/> baked from the level's world 0 (seed 1): its fought floor, the place's solids where it has any.</summary>
        private static BakedPlace Export(string place, string floor, LevelWorld0Tests.LevelRun run)
        {
            Tables t = run.World.Tables;
            Assert.That(run.World.Place, Is.EqualTo(place), "the level is fought at " + place);
            string surface = t.Surface.PlaceSurface[place];
            // (the file holds the place's plan: the fought floor turned back)
            Arena plan = SimSpace.True ? TurnedGround.Of(t.Config, run.World.Arena) : run.World.Arena;
            if (place == "pyongyangtown")
            {
                var town = new PyongyangTown(PyongyangTables.Load());
                return BakedPlaceExport.Of(t.Config, place, floor, plan, town.TownFightAt, town.Solids(), surface);
            }
            return BakedPlaceExport.Of(t.Config, place, floor, plan, null, null, surface);
        }

        /// <summary>
        /// The place baked from the worlds of every level the pack names a floor of at the place (tables/bakedfloors.json): each named floor once, in
        /// the order the levels are named (a floor two levels share is the first level's). A place file holds exactly the floors some level names.
        /// </summary>
        private static BakedPlace Export(string place, out List<string> named)
        {
            BakedFloors floors = BakedFloors.Load();
            BakedPlace all = null;
            named = new List<string>();
            foreach (string level in floors.Levels()) // js-for-of
            {
                if (floors.PlaceOf(level).Place != place) continue;
                string floor = floors.FloorOf(level);
                if (named.Contains(floor)) continue;
                named.Add(floor);
                BakedPlace one = Export(place, floor, LevelWorld0Tests.Run(level, 1));
                if (all == null) all = one;
                else all.Floors[floor] = one.Floors[floor];
            }
            Assert.That(all, Is.Not.Null, "some level is fought at " + place);
            return all;
        }

        private static WorldCall WithArena(WorldCall call, Arena arena) => new WorldCall
        {
            Entries = call.Entries, Seed = call.Seed, Arena = arena, Rules = call.Rules, Formation = call.Formation, Place = call.Place, Climate = call.Climate,
            General = call.General,
        };

        /// <summary>World 0's worldHash and the hash after each of <see cref="Steps"/> think-then-step steps.</summary>
        private static List<string> Hashes(World world)
        {
            var hashes = new List<string> { WorldHash.Of(world) };
            for (int k = 1; k <= Steps; k++)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, Dt);
                Stepping.Step(world, Dt);
                hashes.Add(WorldHash.Of(world));
            }
            return hashes;
        }

        [TestCaseSource(nameof(Places))]
        public void TheBakedFloorFightsAsTheHandBuilt(string level, string place)
        {
            // The place file is held to an export of every floor the pack names at the place (so a place may carry more floors than `main`).
            LevelWorld0Tests.LevelRun hand = LevelWorld0Tests.Run(level, 1);
            BakedPlace exported = Export(place, out List<string> named);
            BakedFloors floors = BakedFloors.Load();
            Assert.That(floors.Has(level), Is.True, level + " is named in " + BakedFloors.File);
            string floorName = floors.FloorOf(level);
            DataFolder pack = DataFolder.Content();
            string path = BakedPlace.PathOf(BakedPlace.KeyOf(place));
            Assert.That(pack.Has(path), Is.True, path + " is committed (run Export by name to write it)");
            Assert.That(pack.Read(path).Replace("\r\n", "\n"), Is.EqualTo(exported.Text()), path + " is the exporter's text from the sim's own data (every floor the pack names at the place: " + string.Join(", ", named) + ")");

            BakedPlace read = BakedPlace.Of(pack, place);
            Assert.That(read.Floors.Count, Is.EqualTo(named.Count), "the file holds the floors the levels name and no other");
            Assert.That(read.DefaultFloor, Is.EqualTo(named[0]));
            LevelWorld0Tests.LevelRun again = LevelWorld0Tests.Run(level, 1);
            Arena floor = read.ArenaOf(floorName, again.World.Tables.Config);
            Assert.That(read.ArenaOf(floorName, again.World.Tables.Config), Is.SameAs(floor), "a floor's Arena is made once");
            World baked = SimWorld.CreateWorld(again.World.Tables, WithArena(again.Call, floor), again.Content);
            Assert.That(BakedPlaceExport.SameFloor(hand.World.Arena, baked.Arena), Is.Null, "the world's floor from the baked file is the hand-built one by value");

            List<string> want = Hashes(hand.World);
            List<string> got = Hashes(baked);
            TestContext.Progress.WriteLine("baked " + place + " (" + level + ", seed 1): world 0 " + got[0] + ", step " + Steps + " " + got[Steps] + "; hand-built " + want[0] + ", " + want[Steps]);
            for (int k = 0; k <= Steps; k++) Assert.That(got[k], Is.EqualTo(want[k]), place + ": worldHash after step " + k + " (0: world 0)");
        }

        private static IEnumerable<string> Committed()
        {
            foreach (string key in BakedPlace.Keys(DataFolder.Content())) yield return key; // js-for-of
        }

        [Test]
        public void ThePackHoldsTheThreeProofPlaces()
        {
            Assert.That(BakedPlace.Keys(DataFolder.Content()), Is.SupersetOf(new[] { "field", "pyongyangtown", "sarhu" }));
        }

        [TestCaseSource(nameof(Committed))]
        public void ReadWriteReadIsTheSameTextAndData(string key)
        {
            DataFolder pack = DataFolder.Content();
            string text = pack.Read(BakedPlace.PathOf(key)).Replace("\r\n", "\n"); // (a checkout with core.autocrlf writes CRLF)
            BakedPlace first = BakedPlace.Read(pack, key);
            string written = first.Text();
            Assert.That(written, Is.EqualTo(text), "written again: the file's text");
            BakedPlace second = BakedPlace.Parse(Data.ParseJson(written, key), pack);
            Assert.That(second.Text(), Is.EqualTo(text), "read again and written: the same text");
            Config config = Tables.Load(name => SimFiles.Read("Data", name)).Config;
            foreach (KeyValuePair<string, BakedFloor> floor in first.Floors) // js-for-of
                Assert.That(BakedPlaceExport.SameFloor(first.ArenaOf(floor.Key, config), second.ArenaOf(floor.Key, config)), Is.Null, key + " floor " + floor.Key);
        }

        /// <summary>The field's land, every floor's, cut into chunks of 16 cells (its file as chunk files in memory), and the folder that holds them.</summary>
        private static BakedPlace Chunked(out DataFolder folder)
        {
            BakedPlace place = BakedPlace.Read(DataFolder.Content(), "field");
            foreach (KeyValuePair<string, BakedFloor> floor in place.Floors) // js-for-of
                for (int i = 0; i < floor.Value.Ground.Count; i++) floor.Value.Ground[i].Chunks = new[] { 16, 16 };
            folder = DataFolder.OfTexts(new OrderedMap<string, string>());
            place.Write(folder);
            return place;
        }

        [Test]
        public void AFieldInChunkFilesReadsBackTheSame()
        {
            BakedPlace whole = BakedPlace.Read(DataFolder.Content(), "field");
            BakedPlace place = Chunked(out DataFolder folder);
            OrderedMap<string, string> chunks = place.ChunkTexts();
            Assert.That(chunks.Count, Is.GreaterThan(1), "the land is cut into several chunks");
            Assert.That(folder.Read("places/field.json"), Does.Contain("\"chunks\": [16, 16]").And.Not.Contain("\"heights\""));
            BakedPlace back = BakedPlace.Read(folder, "field");
            Config config = Tables.Load(name => SimFiles.Read("Data", name)).Config;
            Assert.That(BakedPlaceExport.SameFloor(whole.ArenaOf(Floor, config), back.ArenaOf(Floor, config)), Is.Null, "the chunked land is the whole land");
            Assert.That(back.Text(), Is.EqualTo(folder.Read("places/field.json")));
            foreach (KeyValuePair<string, string> chunk in back.ChunkTexts()) Assert.That(chunk.Value, Is.EqualTo(folder.Read(chunk.Key)), chunk.Key); // js-for-of
        }

        [Test]
        public void ABrokenOrMissingChunkIsRefused()
        {
            Chunked(out DataFolder folder);
            string path = BakedPlace.ChunkPath("field", Floor + "-ground0", 1, 0);
            string text = folder.Read(path);
            // The chunk's first corner is on the edge it shares with chunk (0, 0): a different height there is refused.
            int open = text.IndexOf("\"heights\": [", StringComparison.Ordinal) + "\"heights\": [".Length;
            int end = text.IndexOf(',', open);
            folder.Write(path, text.Substring(0, open) + "1234.5" + text.Substring(end));
            var broken = Assert.Throws<FormatException>(() => BakedPlace.Read(folder, "field"));
            Assert.That(broken.Message, Does.Contain("in the chunk beside"));

            var texts = new OrderedMap<string, string> { ["places/field.json"] = folder.Read("places/field.json") };
            var missing = Assert.Throws<System.IO.FileNotFoundException>(() => BakedPlace.Read(DataFolder.OfTexts(texts), "field"));
            Assert.That(missing.Message, Does.Contain("main-ground0-0-0.json"));
        }

        [Test]
        public void AWrongCornerCountOrAnUnknownKeyIsRefused()
        {
            string text = DataFolder.Content().Read("places/field.json");
            int open = text.IndexOf("\"heights\": [", StringComparison.Ordinal) + "\"heights\": [".Length;
            int end = text.IndexOf(',', open);
            string shorter = text.Substring(0, open) + text.Substring(end + 2);
            var count = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.Parse(shorter, "field"), null));
            Assert.That(count.Message, Does.Contain("corners"));

            string unknown = text.Replace("\"halfX\": ", "\"spawn\": 1,\n      \"halfX\": ");
            var key = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.Parse(unknown, "field"), null));
            Assert.That(key.Message, Does.Contain("spawn"));
        }

        [Test]
        public void KeysAreFileNamesWithoutCapitals()
        {
            Assert.That(BakedPlace.KeyOf("coastFort"), Is.EqualTo("coast-fort"));
            Assert.That(BakedPlace.PathOf(BakedPlace.KeyOf("pyongyangtown")), Is.EqualTo("places/pyongyangtown.json"));
            Assert.Throws<ArgumentException>(() => BakedPlace.KeyOf("Field"));
            Assert.Throws<ArgumentException>(() => BakedPlace.PathOf("coastFort"));
        }

        [Test, Explicit("writes the proof places into the content pack from the sim's own data; run by name, then commit the files")]
        public void Export()
        {
            DataFolder pack = DataFolder.Content();
            for (int i = 0; i < Places.Length; i++)
            {
                var c = (object[])Places[i];
                Export((string)c[1], out List<string> named).Write(pack);
            }
        }
    }
}
