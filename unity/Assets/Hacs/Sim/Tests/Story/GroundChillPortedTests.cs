// test/groundchill.test.js (slice B3-S2, with B3-L2's stage), its thirteen cases: the same men, floors, poses, seconds, assertions and tolerances.
// `everywhere` (AFFLICT.cold.ground.everywhere flipped for a run) is a const in C# (AfflictCold.GroundEverywhere); groundChills(world) is
// `everywhere || Boolean(world.groundChill)`, so a world made inside `everywhere` is the same world with its groundChill set (EverywhereOf): the one
// reader of the switch is groundChills. What waits on another lane is Inconclusive naming it: levelPreset('pyFather'|'pyDaughter') (B3-T,
// Content/Levels/LevelPresets) and the Pyongyang battle's setup (B7).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Physics.Afflictions;

namespace Hacs.Sim.Tests
{
    public class GroundChillPortedTests
    {
        private static Tables T => StoryBattleFixture.T;

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static Climate ClimateNamed(string name) => (Climate)T.Config.World.Heat.Climates.Held(name);

        /// <summary>The world as `everywhere(() => ...)` makes it: the ground chilling in this world (groundChills = everywhere || world.groundChill).</summary>
        private static World EverywhereOf(World world)
        {
            world.GroundChill = true;
            return world;
        }

        private static World Made(BodyInputs inputs, string place, Arena arena) =>
            Hacs.Sim.Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = inputs, Corner = null } },
                StoryBattleFixture.Content.Value.Given(new WorldOptions { Seed = 1, Place = place, Arena = arena }));

        private sealed class Down
        {
            public World World;
            public Fighter Fighter;
            public double Harm;
            public double Hands;
        }

        /// <summary>:34 downInBattle: a man of `preset` held lying (or crawling) on a flat battle's open ground (earth) at `place` for `seconds`, the ground chilling everywhere: his harm.</summary>
        private static Down DownInBattle(string preset, string place, string pose, double seconds, bool ear = false)
        {
            World world = EverywhereOf(Made(Preset(preset), place, new Arena { HalfX = 50, HalfZ = 50 }));
            if (ear) world.Ear = new Ear { X = 0, Y = 1.6, Z = 0, Radius = 20 };
            Fighter fighter = world.Fighters[0];
            for (double t = 0; t < seconds; t += 0.1)
            {
                fighter.Crawling = pose == "crawl";
                fighter.State = pose == "lying" ? "down" : "up";
                fighter.RootVelocity[0] = pose == "crawl" ? 0.5 : 0;
                HeatFns.StepHeat(world, fighter, 0.1);
                HeatFns.HeatMark(fighter);
            }
            return new Down { World = world, Fighter = fighter, Harm = fighter.ColdHarm ?? 0, Hands = fighter.Cold.Hands };
        }

        private static SectionTerrain AsTerrain(SolidSpec s, string style) =>
            new SectionTerrain { Kind = s.Kind, At = s.At, Size = s.Size, Yaw = s.Yaw ?? 0, Top = s.Top, Bottom = s.Bottom, Id = s.Id, Steps = s.Steps, From = s.From, Rise = s.Rise, To = s.To, Style = style };

        /// <summary>:51 yard: a flat yard floored with `style`, in `climate`'s air, its ground chilling a man down on it (`groundChill`); `who` at its middle (the starved rebel, in rags).</summary>
        private static World Yard(string style, string climate = "pyongyangNight", bool groundChill = true, BodyInputs who = null)
        {
            var section = new Section
            {
                Id = "a", Name = "A", Bounds = JsValue.OfObject(new Bounds { At = new double[] { 0, 0 }, Size = new double[] { 60, 60 } }),
                Terrain = new List<SectionTerrain> { AsTerrain(Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 60, 60 }, 0, id: "floor"), style) },
                Portals = new List<Portal>(), Spawns = new List<LevelSpawnDef>(), Items = new List<Item>(), Levers = new List<Lever>(), Gates = new List<Gate>(), Ladders = new List<Ladder>(),
            };
            var stage = new Def
            {
                Id = "yard", Title = "Yard", Sea = -8, Climate = climate, GroundChill = groundChill, Start = new Start { Section = "a", At = new double[] { 0, 0, 0 }, Facing = 0 },
                Sections = new List<Section> { section },
            };
            return StageFns.CreateStageWorld(T, stage, who ?? Preset("starved"), new StageWorldOptions { Seed = 3, Awareness = false });
        }

        private sealed class Chilled
        {
            public World World;
            public Fighter Fighter;
            public double Chill;
            public double Harm;
            public double? NumbAt;
            public double? HarmAt;
        }

        /// <summary>:67 chilled: the man held in a pose ('stand', 'crawl', 'lying') at `speed` m/s, drawing `draw` stamina a second, for `seconds`.</summary>
        private static Chilled ChilledOn(string style, string pose, double seconds, double speed = 0, double draw = 0, string climate = "pyongyangNight", bool groundChill = true, BodyInputs who = null)
        {
            World world = Yard(style, climate, groundChill, who);
            Fighter fighter = world.Fighters[0];
            double dt = 0.1;
            double? numbAt = null, harmAt = null;
            for (double t = 0; t < seconds; t += dt)
            {
                fighter.Crawling = pose == "crawl";
                fighter.State = pose == "lying" ? "down" : "up";
                fighter.RootVelocity[0] = speed;
                fighter.RootVelocity[1] = 0;
                fighter.Stamina = 0.8 - draw * dt;
                HeatFns.StepHeat(world, fighter, dt);
                fighter.Stamina = 0.8;
                HeatFns.HeatMark(fighter);
                if (numbAt == null && Afflictions.ChillOf(fighter) >= 1) numbAt = t;
                if (harmAt == null && (fighter.ColdHarm ?? 0) > 0) harmAt = t;
            }
            return new Chilled { World = world, Fighter = fighter, Chill = Afflictions.ChillOf(fighter), Harm = fighter.ColdHarm ?? 0, NumbAt = numbAt, HarmAt = harmAt };
        }

        /// <summary>:92 the night's air: pyongyangNight, colder and damper than the day's Pyongyang; a stage names its own (temperate if none).</summary>
        [Test]
        public void TheNightsAirPyongyangNightColderAndDamperThanTheDaysPyongyangAStageNamesItsOwnTemperateIfNone()
        {
            Climate night = ClimateNamed("pyongyangNight"), day = ClimateNamed("pyongyang");
            Assert.That(night.Air <= -8 && night.Air >= -11, Is.True, "" + night.Air);
            Assert.That(night.Air < day.Air && night.Humidity > day.Humidity, Is.True);
            Assert.That(Yard("snow").Climate.Air, Is.EqualTo(night.Air));
            Assert.That(Yard("snow", null).Climate.Air, Is.EqualTo(ClimateNamed("temperate").Air));
        }

        /// <summary>:98 what he touches: only crawling or lying, by the floor's material; earth and mud freeze in a frost, mud is never under water's cold.</summary>
        [Test]
        public void WhatHeTouchesOnlyCrawlingOrLyingByTheFloorsMaterialEarthAndMudFreezeInAFrostMudIsNeverUnderWatersCold()
        {
            ColdGround Contact(string style, string pose, double air = -9)
            {
                World world = Yard(style);
                Fighter fighter = world.Fighters[0];
                fighter.Cold = new Engine.Cold { Hands = 0, Harm = 0 };
                fighter.Crawling = pose == "crawl";
                fighter.State = pose == "lying" ? "down" : "up";
                return Afflictions.GroundContactOf(world, fighter, air);
            }
            Assert.That(Contact("snow", "stand"), Is.Null);
            ColdGround snow = Contact("snow", "crawl");
            Assert.That(snow.Share, Is.EqualTo(AfflictCold.GroundPoseCrawl));
            Assert.That(snow.Tau, Is.EqualTo(AfflictCold.GroundKindOf("snow").Tau));
            Assert.That(snow.At, Is.EqualTo(-9));
            Assert.That(snow.Frozen, Is.True);
            Assert.That(Contact("snow", "crawl", 4).At, Is.EqualTo(0), "snow is never above freezing");
            Assert.That(Contact("snow", "lying").Share, Is.EqualTo(AfflictCold.GroundPoseLying));
            Assert.That(Contact("earth", "crawl").Tau, Is.EqualTo(AfflictCold.GroundKindOf("frozen").Tau), "frozen earth");
            Assert.That(Contact("earth", "crawl", 10).Tau, Is.EqualTo(AfflictCold.GroundKindOf("earth").Tau), "earth in a thaw");
            Assert.That(Contact("mud", "crawl", 0.2).At, Is.EqualTo(AfflictCold.GroundKindOf("mud").Least));
            Assert.That(Contact("flags", "crawl").Tau, Is.EqualTo(AfflictCold.GroundKindOf("stone").Tau), "a stage's flags are stone");
            // Faster than the air, slower than water: every kind between.
            foreach (string name in new[] { "snow", "ice", "frozen", "stone", "earth", "mud", "wood" })
            {
                GroundKind kind = AfflictCold.GroundKindOf(name);
                Assert.That(kind.Tau > 1 && kind.Tau <= AfflictCold.WetTau, Is.True, name);
            }
        }

        /// <summary>:120 crawling on snow at the night's air in rags numbs his hands in a few minutes and, lingering, harms him; standing chills him slower.</summary>
        [Test]
        public void CrawlingOnSnowAtTheNightsAirInRagsNumbsHisHandsInAFewMinutesAndLingeringHarmsHimStandingChillsHimSlower()
        {
            Chilled crawl = ChilledOn("snow", "crawl", 600, speed: 0.5);
            Chilled stand = ChilledOn("snow", "stand", 600);
            Assert.That(crawl.NumbAt != null && crawl.NumbAt < 240, Is.True, "crawling: numb at " + crawl.NumbAt + " s");
            // (`stand.numbAt > crawl.numbAt * 1.5`: a null (never numb) reads as 0 in JS's comparison, null > x false for x > 0.)
            Assert.That(stand.NumbAt != null && stand.NumbAt > crawl.NumbAt * 1.5, Is.True, "standing: numb at " + stand.NumbAt + " s");
            Assert.That(crawl.HarmAt < stand.HarmAt, Is.True, "harm from " + crawl.HarmAt + " s crawling, " + stand.HarmAt + " s standing");
            Assert.That(crawl.Harm, Is.GreaterThan(2 * stand.Harm), "ten minutes: " + crawl.Harm.ToString("0.00") + " crawling, " + stand.Harm.ToString("0.00") + " standing");
            // Lying on it as well; stone and ice draw harder than snow (snow conducts little).
            Assert.That(ChilledOn("snow", "lying", 600).Harm, Is.GreaterThan(stand.Harm));
            Assert.That(ChilledOn("flags", "crawl", 120, speed: 0.5).Chill, Is.GreaterThan(ChilledOn("snow", "crawl", 120, speed: 0.5).Chill));
        }

        /// <summary>:132 walking keeps him no colder than standing, and warmer than crawling; a run, the sprint's work, keeps his hands warm.</summary>
        [Test]
        public void WalkingKeepsHimNoColderThanStandingAndWarmerThanCrawlingARunTheSprintsWorkKeepsHisHandsWarm()
        {
            Chilled walk = ChilledOn("snow", "stand", 300, speed: 1.3);
            Chilled stand = ChilledOn("snow", "stand", 300);
            Chilled crawl = ChilledOn("snow", "crawl", 300, speed: 0.5);
            Chilled run = ChilledOn("snow", "stand", 300, speed: 4, draw: 0.02);
            Assert.That(walk.Chill <= stand.Chill + 1e-9 && walk.Chill < crawl.Chill, Is.True, "walk " + walk.Chill.ToString("0.00") + ", stand " + stand.Chill.ToString("0.00") + ", crawl " + crawl.Chill.ToString("0.00"));
            Assert.That(run.Chill, Is.EqualTo(0));
        }

        /// <summary>:140 on the ground the harm can reach all of him, and he freezes to death; on his feet it stops at the hands' half, and is kept.</summary>
        [Test]
        public void OnTheGroundTheHarmCanReachAllOfHimAndHeFreezesToDeathOnHisFeetItStopsAtTheHandsHalfAndIsKept()
        {
            Chilled stand = ChilledOn("snow", "stand", 3000);
            Assert.That(stand.Harm, Is.LessThanOrEqualTo(AfflictCold.HarmMost + 1e-9), "" + stand.Harm);
            Chilled crawl = ChilledOn("snow", "crawl", 1500, speed: 0.5);
            Assert.That(crawl.Harm, Is.GreaterThanOrEqualTo(AfflictCold.Fatal), crawl.Harm + " after 25 minutes crawling");
            World world = crawl.World;
            Fighter fighter = crawl.Fighter;
            fighter.Crawling = false;
            fighter.State = "up";
            Hacs.Sim.Engine.Sim.Advance(world, 1.0 / 60);
            Assert.That(fighter.State, Is.EqualTo("out"));
            Assert.That(world.Events.Exists(e => e.Kind == "killed" && e.Fighter == fighter.Id), Is.True, "froze to death");
            // Harm taken on the ground is not given back standing up.
            Chilled back = ChilledOn("snow", "crawl", 700, speed: 0.5);
            double before = back.Harm;
            Assert.That(before, Is.GreaterThan(AfflictCold.HarmMost), "" + before);
            back.Fighter.Crawling = false;
            for (double t = 0; t < 30; t += 0.1)
            {
                HeatFns.StepHeat(back.World, back.Fighter, 0.1);
                HeatFns.HeatMark(back.Fighter);
            }
            Assert.That(back.Fighter.ColdHarm, Is.GreaterThanOrEqualTo(before), "kept");
        }

        /// <summary>:167 standing still makes no work heat: a man shuffling under WORLD.heat.still warms no more than one stood still; walking does.</summary>
        [Test]
        public void StandingStillMakesNoWorkHeatAManShufflingUnderWorldHeatStillWarmsNoMoreThanOneStoodStillWalkingDoes()
        {
            double Core(double speed)
            {
                World world = Made(Preset("starved"), "carrhae", null);
                Fighter fighter = world.Fighters[0];
                for (double t = 0; t < 300; t += 0.1)
                {
                    fighter.RootVelocity[0] = speed;
                    HeatFns.StepHeat(world, fighter, 0.1);
                    HeatFns.HeatMark(fighter);
                }
                return fighter.Heat.Core;
            }
            Assert.That(Core(T.Config.World.Heat.Still * 0.9), Is.EqualTo(Core(0)));
            Assert.That(Core(1.3), Is.GreaterThan(Core(0) + 0.01), Core(1.3) + " walking, " + Core(0) + " still");
        }

        /// <summary>:182 the ground is the world's own from its making: the same chill heard or not, drawn or headless.</summary>
        [Test]
        public void TheGroundIsTheWorldsOwnFromItsMakingTheSameChillHeardOrNotDrawnOrHeadless()
        {
            Down quiet = DownInBattle("starved", "pyongyang", "lying", 300);
            Down heard = DownInBattle("starved", "pyongyang", "lying", 300, ear: true);
            Assert.That(quiet.World.Place, Is.EqualTo("pyongyang"));
            Assert.That(heard.Hands, Is.EqualTo(quiet.Hands));
            Assert.That(heard.Harm, Is.EqualTo(quiet.Harm));
            // (The ear does not write the place: the audio engine only reads the world.)
            string engine = FindSource("src/audio/engine.js");
            if (engine == null) Assert.Inconclusive("src/audio/engine.js is not found from the test's folder: the source's own file is what the last assertion reads");
            Assert.That(Regex.IsMatch(File.ReadAllText(engine), @"world\.place\s*="), Is.False);
        }

        private static string FindSource(string relative)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 12 && dir != null; i++)
            {
                string path = Path.Combine(dir, relative);
                if (File.Exists(path)) return path;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }

        /// <summary>:194 a battle's ground chills no one unless the world asks (a stage's groundChill) or the setting says every world.</summary>
        [Test]
        public void ABattlesGroundChillsNoOneUnlessTheWorldAsksAStagesGroundChillOrTheSettingSaysEveryWorld()
        {
            World world = Made(Preset("starved"), "pyongyang", new Arena { HalfX = 50, HalfZ = 50 });
            Fighter fighter = world.Fighters[0];
            fighter.Cold = new Engine.Cold { Hands = 0, Harm = 0, Shell = 0 };
            fighter.State = "down";
            Assert.That(AfflictCold.GroundEverywhere, Is.False, "the default: only stages that ask");
            Assert.That(Afflictions.GroundContactOf(world, fighter, -4), Is.Null);
            EverywhereOf(world);
            Assert.That(Afflictions.GroundContactOf(world, fighter, -4)?.Frozen, Is.True, "frozen earth at -4 °C");
            Assert.That(ChilledOn("snow", "lying", 1, groundChill: false).World.GroundChill, Is.EqualTo(false));
        }

        /// <summary>:205 no one freezes to death above freezing or on ground that is not frozen: there the harm stops at the hands' half.</summary>
        [Test]
        public void NoOneFreezesToDeathAboveFreezingOrOnGroundThatIsNotFrozenThereTheHarmStopsAtTheHandsHalf()
        {
            // (Sarhu's spring, +5 °C, an hour crawling on its earth in rags; Pyongyang's -4 °C on stone flags; the night's -9 °C on snow kills.)
            Down spring = DownInBattle("starved", "abdali1619", "crawl", 3600);
            Assert.That(spring.Harm, Is.LessThanOrEqualTo(AfflictCold.HarmMost + 1e-9), "+5 °C: " + spring.Harm);
            Chilled flags = ChilledOn("flags", "crawl", 3600, speed: 0.5, climate: "pyongyang");
            Assert.That(flags.Harm, Is.LessThanOrEqualTo(AfflictCold.HarmMost + 1e-9), "stone at -4 °C: " + flags.Harm);
            Assert.That(ChilledOn("snow", "crawl", 1500, speed: 0.5).Harm, Is.GreaterThanOrEqualTo(AfflictCold.Fatal));
        }

        /// <summary>:213 a starved small body chills faster: the daughter (29.7 kg) before her father (45.5 kg).</summary>
        [Test]
        public void AStarvedSmallBodyChillsFasterTheDaughterBeforeHerFatherByHerShellsHeatStoreAndHerTissue()
        {
            Assert.Inconclusive("waits on B3-T: Content/Levels/LevelPresets (levelPreset('pyFather'), levelPreset('pyDaughter'): groundchill.test.js:214-215)");
        }

        /// <summary>:228 the hanbok in winter: every layer, unpadded and worn, warmer than rags, short of ordinary dress.</summary>
        [Test]
        public void TheHanbokInWinterEveryLayerUnpaddedAndWornWarmerThanRagsShortOfOrdinaryDress()
        {
            double hanbok = AfflictCold.Dress("joseonCivilian").Value;
            Assert.That(hanbok > AfflictCold.Dress("rags").Value && hanbok < 1, Is.True, "" + hanbok);
            Assert.Inconclusive("waits on B3-T: Content/Levels/LevelPresets (levelPreset('pyFather').outfit.kind == 'joseonCivilian': groundchill.test.js:232)");
        }

        /// <summary>:234 a man frozen to death while crawling is no one's knockdown, his own least of all.</summary>
        [Test]
        public void AManFrozenToDeathWhileCrawlingIsNoOnesKnockdownHisOwnLeastOfAll()
        {
            Chilled frozen = ChilledOn("snow", "crawl", 1500, speed: 0.5);
            World world = frozen.World;
            Fighter fighter = frozen.Fighter;
            fighter.Crawling = true;
            fighter.State = "up";
            Hacs.Sim.Engine.Sim.Advance(world, 1.0 / 60);
            Assert.That(fighter.State, Is.EqualTo("out"));
            Assert.That(fighter.Stats.KnockdownsScored, Is.EqualTo(0));
            SimEvent killed = world.Events.Find(e => e.Kind == "killed" && e.Fighter == fighter.Id);
            Assert.That(killed.Attacker, Is.EqualTo(-1));
        }

        /// <summary>:244 a battle's length on cold ground freezes no one to death: ten minutes of Pyongyang, every man down on its frozen earth.</summary>
        [Test]
        public void ABattlesLengthOnColdGroundFreezesNoOneToDeathTenMinutesOfPyongyangEveryManDownOnItsFrozenEarth()
        {
            try
            {
                Hacs.Game.Story.StoryBattle battle = StoryBattleFixture.Battle("pyongyang");
                battle.Setup(StoryBattleFixture.North.Value.Life(battle, "soldier", "front"), 1);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive("waits on B7: places/pyongyang.js pyongyangPlan().outside and the SCENARIOS.pyongyang ground table (pyongyangBattle.setup(storyNewLife(1), 1)): " + e.Message);
            }
            Assert.Fail("pyongyang's setup is made now: port groundchill.test.js:244's body (ten minutes down on its frozen earth) here");
        }
    }
}
