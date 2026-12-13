// P-WIRE (PARITY D57; unity/Docs~/lead/BAKED-PLACE.md sections 9-10): the game reads baked places.
// - A level named in tables/bakedfloors.json takes its Arena from the pack's baked place: Scenarios.ArenaOf is the baked floor's own object, and
//   the level's world made from it has the hand-built world's worldHash at world 0 and after each of 60 think-then-step steps (the three baked
//   places: thirty at the field, pyongyang at the town, byeokjegwan at Sarhu). Nothing moves.
// - The floor's fought size is readable (Scenarios.FoughtSize): each named level's baked floor is that size; a floor of another size is not used.
// - The soft-ground presets are the levels' own numbers (Sarhu's mud, Agincourt's ploughed mud, Nagashino's ford), key by key.
// - Format version 2: a preset area and a capsule read, write and read again as the same text and data; a version 1 file may hold neither.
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
    public class BakedWiringTests
    {
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private const int Steps = 60;
        private const double Dt = 1.0 / 60;

        private static Scenarios Baked(out BakedFloors floors)
        {
            Tables t = FactionsTests.T;
            floors = BakedFloors.Load();
            return new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()), floors);
        }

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

        private static readonly string[] Levels = { "thirty", "pyongyang", "byeokjegwan" };

        [TestCaseSource(nameof(Levels))]
        public void ALevelOnABakedFloorFightsAsTheHandBuiltOne(string level)
        {
            Scenarios scenarios = Baked(out BakedFloors floors);
            Assert.That(floors.Has(level), Is.True, level + " is named in " + BakedFloors.File);
            LevelWorld0Tests.LevelRun hand = LevelWorld0Tests.Run(level, 1);
            LevelWorld0Tests.LevelRun baked = LevelWorld0Tests.Run(level, 1, scenarios);
            BakedPlace place = floors.PlaceOf(level);
            Assert.That(baked.Call.Arena, Is.SameAs(place.ArenaOf(floors.FloorOf(level), baked.World.Tables.Config)), level + ": the level's floor is the baked place's floor, one object");
            Assert.That(hand.Call.Arena, Is.Not.SameAs(baked.Call.Arena), "(the hand-built level's floor is the tables')");
            Assert.That(BakedPlaceExport.SameFloor(hand.World.Arena, baked.World.Arena), Is.Null, level + ": the world's floor is the hand-built one by value");
            List<string> want = Hashes(hand.World);
            List<string> got = Hashes(baked.World);
            TestContext.Progress.WriteLine("wired " + level + ": world 0 " + got[0] + ", step " + Steps + " " + got[Steps] + "; hand-built " + want[0] + ", " + want[Steps]);
            for (int k = 0; k <= Steps; k++) Assert.That(got[k], Is.EqualTo(want[k]), level + ": worldHash after step " + k + " (0: world 0)");
        }

        [Test]
        public void ALevelNotNamedKeepsItsTables()
        {
            Scenarios scenarios = Baked(out BakedFloors floors);
            Assert.That(floors.Has("agincourt"), Is.False);
            Scenarios plain = new Scenarios(FactionsTests.T, new CastMakers(FactionsTests.T, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(FactionsTests.T, ArmyThemesTables.Load()));
            ScenarioLevel level = scenarios.BattleOf("agincourt");
            Assert.That(BakedPlaceExport.SameFloor(scenarios.ArenaOf(level), plain.ArenaOf(plain.BattleOf("agincourt"))), Is.Null, "the same floor, from the tables");
        }

        [Test]
        public void EveryNamedLevelsBakedFloorIsItsFoughtSize()
        {
            Scenarios scenarios = Baked(out BakedFloors floors);
            foreach (string level in floors.Levels()) // js-for-of
            {
                (double halfX, double halfZ) = scenarios.FoughtSize(level);
                BakedFloor floor = floors.PlaceOf(level).Floors[floors.FloorOf(level)];
                Assert.That(floor.HalfX, Is.EqualTo(halfX), level + ": the baked floor's halfX is the fought size");
                Assert.That(floor.HalfZ, Is.EqualTo(halfZ), level + ": the baked floor's halfZ is the fought size");
            }
            (double fx, double fz) = scenarios.FoughtSize("thirty");
            Assert.That(fx, Is.EqualTo(22.25), "thirty's 16 x 9 widened for its armies");
            Assert.That(fz, Is.EqualTo(9));
        }

        [Test]
        public void AFloorOfAnotherSizeIsNotUsed()
        {
            Baked(out BakedFloors floors);
            Config config = FactionsTests.T.Config;
            Assert.That(floors.ArenaOf("thirty", 22.25, 9, config), Is.Not.Null);
            Assert.That(floors.ArenaOf("thirty", 30, 9, config), Is.Null, "a wider mustered floor keeps the tables'");
            Assert.That(floors.ArenaOf("thirty", 22.25, 10, config), Is.Null);
        }

        [TestCase("mud", "byeokjegwan")]
        [TestCase("ploughed-mud", "agincourt")]
        [TestCase("ford", "nagashino")]
        public void APresetIsTheLevelsOwnSoftGround(string preset, string level)
        {
            DataNode own = ScenariosTables.Load().Tables["SCENARIOS"][level]["arena"]["works"]["soft"][0];
            SoftPresets presets = SoftPresets.Load();
            Soft soft = presets.Of(preset, new[] { -1.0, 1.0 }, new[] { -2.0, 2.0 });
            Assert.That(soft.Depth, Is.EqualTo(own["depth"].Number()));
            Assert.That(soft.Firm, Is.EqualTo(own["firm"].Number()));
            Assert.That(soft.Viscosity, Is.EqualTo(own["viscosity"].Number()));
            Assert.That(soft.Footing, Is.EqualTo(own["footing"].Number()));
            Assert.That(soft.Surface, Is.EqualTo(own["surface"].Text()));
            Assert.That(soft.Edge, Is.EqualTo(own["edge"].Number()));
            Assert.That(soft.Water, Is.EqualTo(own["water"].Number()));
            Assert.That(soft.X, Is.EqualTo(new[] { -1.0, 1.0 }));
            Assert.That(soft.Z, Is.EqualTo(new[] { -2.0, 2.0 }));
            Assert.That(own.Has("shape") || own.Has("murk") || own.Has("bare"), Is.False, "(the level's area holds no other key the preset would drop)");
            Assert.That(presets.Names(), Is.EquivalentTo(new[] { "mud", "ploughed-mud", "ford" }));
        }

        [Test]
        public void AnUnknownPresetIsRefusedByName()
        {
            var ex = Assert.Throws<ArgumentException>(() => SoftPresets.Load().Of("lava", new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 }));
            Assert.That(ex.Message, Does.Contain("lava"));
        }

        // ---- format version 2 ----------------------------------------------------------------------------------------------------------

        private const string PlaceV2 = @"{""version"":2,""kind"":""place"",""place"":""fordtest"",""floors"":{""main"":{""at"":[0,0],""halfX"":20,""halfZ"":10,
            ""soft"":[{""preset"":""ford"",""x"":[-1.5,1.5],""z"":[-10,10]}]}},
            ""soft"":[{""preset"":""mud"",""x"":[-5,5],""z"":[-5,5]},{""x"":[6,7],""z"":[0,1],""depth"":0.1,""firm"":0.2,""viscosity"":1,""footing"":0.5,""surface"":""mud"",""edge"":0.3,""water"":0.01}],
            ""solids"":[{""kind"":""slab"",""at"":[0,0],""size"":[2,2],""top"":0.5},{""kind"":""capsule"",""at"":[3,4],""radius"":0.4,""top"":2,""bottom"":0,""style"":""fence""}]}";

        [Test]
        public void APresetAndACapsuleReadWriteReadAsTheSameTextAndData()
        {
            DataFolder pack = DataFolder.Content();
            BakedPlace first = BakedPlace.Parse(Data.ParseJson(PlaceV2, "fordtest"), pack);
            Assert.That(first.SoftNames, Is.EqualTo(new List<string> { "mud", null }));
            Assert.That(first.Floors["main"].SoftNames, Is.EqualTo(new List<string> { "ford" }));
            Assert.That(first.Floors["main"].Soft[0].Depth, Is.EqualTo(0.12), "the sim's numbers under the file's extent");
            Assert.That(first.Floors["main"].Soft[0].X, Is.EqualTo(new[] { -1.5, 1.5 }));
            Assert.That(first.Soft[0].Footing, Is.EqualTo(0.7));
            Assert.That(first.Soft[1].Depth, Is.EqualTo(0.1), "an area with numbers is the file's");
            Assert.That(first.SolidRadius, Is.EqualTo(new List<double?> { null, 0.4 }));
            SolidSpec capsule = first.Solids[1];
            Assert.That(capsule.Kind, Is.EqualTo("wall"), "a capsule is held as its bounding box: an upright wall");
            Assert.That(capsule.Size, Is.EqualTo(new[] { 0.8, 0.8 }));
            Assert.That(capsule.At, Is.EqualTo(new[] { 3.0, 4.0 }));
            Assert.That(capsule.Top, Is.EqualTo(2.0));
            Assert.That(capsule.Bottom, Is.EqualTo(0.0));
            Assert.That(capsule.Style, Is.EqualTo("fence"));

            string text = first.Text();
            Assert.That(text, Does.Contain("\"version\": 2"));
            BakedPlace second = BakedPlace.Parse(Data.ParseJson(text, "fordtest"), pack);
            Assert.That(second.Text(), Is.EqualTo(text), "read again and written: the same text");
            Config config = FactionsTests.T.Config;
            Assert.That(BakedPlaceExport.SameFloor(first.ArenaOf("main", config), second.ArenaOf("main", config)), Is.Null);
            Arena arena = first.ArenaOf("main", config);
            Assert.That(arena.Terrain, Is.Not.Null, "the capsule's box is a solid of the compiled terrain");
        }

        [Test]
        public void APlaceOfNeitherStaysVersionOne()
        {
            BakedPlace place = BakedPlace.Read(DataFolder.Content(), "field");
            Assert.That(place.Text(), Does.Contain("\"version\": 1"));
            Assert.That(place.SoftNames, Is.Null);
            Assert.That(place.SolidRadius, Is.Null);
        }

        [Test]
        public void VersionOneHoldsNeitherAPresetNorACapsule()
        {
            DataFolder pack = DataFolder.Content();
            string preset = PlaceV2.Replace("\"version\":2", "\"version\":1");
            var ex = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.ParseJson(preset, "fordtest"), pack));
            Assert.That(ex.Message, Does.Contain("preset").Or.Contain("capsule"));
            string capsuleOnly = @"{""version"":1,""kind"":""place"",""place"":""capsuletest"",""floors"":{""main"":{""at"":[0,0],""halfX"":20,""halfZ"":10}},
                ""solids"":[{""kind"":""capsule"",""at"":[3,4],""radius"":0.4,""top"":2}]}";
            var capsule = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.ParseJson(capsuleOnly, "capsuletest"), pack));
            Assert.That(capsule.Message, Does.Contain("capsule"));
        }

        [Test]
        public void ABadPresetOrCapsuleIsRefusedByName()
        {
            DataFolder pack = DataFolder.Content();
            var unknown = Assert.Throws<ArgumentException>(() => BakedPlace.Parse(Data.ParseJson(PlaceV2.Replace("\"ford\"", "\"lava\""), "p"), pack));
            Assert.That(unknown.Message, Does.Contain("lava"));
            var extra = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.ParseJson(PlaceV2.Replace("\"preset\":\"mud\",", "\"preset\":\"mud\",\"depth\":1,"), "p"), pack));
            Assert.That(extra.Message, Does.Contain("depth"));
            var flat = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.ParseJson(PlaceV2.Replace("\"radius\":0.4", "\"radius\":0"), "p"), pack));
            Assert.That(flat.Message, Does.Contain("radius"));
            var noFolder = Assert.Throws<FormatException>(() => BakedPlace.Parse(Data.ParseJson(PlaceV2, "p"), null));
            Assert.That(noFolder.Message, Does.Contain("preset"));
        }
    }
}
