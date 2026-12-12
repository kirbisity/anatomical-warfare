// Slice B3-L2: the source's tests of levelmode/stage.js and the stage harness, case for case with their assertions and tolerances:
// test/stage.test.js (19), dunnottarlane (6), stairs (10 sites, 16 cases), botnav (3), dunnottarground (4), dunnottarentrances (2),
// dunnottarscenery (6), dunnottar (10). TESTYARD and DUNNOTTAR are the recorded defs (LevelHarness) until B3-T's tables merge. A case that reaches
// what is not ported is Ignored by LevelHarness.Pending, naming it: the awareness (createStageWorld's default, B3-A1..A3), the level cast's inputs
// (levelPreset, B3-T), the stage registry (STAGES, B3-T), level.js and team.js (B3-L4a), landform.js (no lane).
using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.LevelHarness;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class StageTests
    {
        private static readonly Lazy<AiData> AiOnce = new Lazy<AiData>(() => AiData.Load(name => SimFiles.Read("Data", name)));

        private static void ThinkAll(World world, double dt) => Hacs.Sim.AI.Think.ThinkAll(AiOnce.Value, world, dt);

        /// <summary>levelmode/stages.js STAGES[key]: the registry is B3-T's.</summary>
        private static Def Stages(string key) => throw new NotPortedException("levelmode/stages.js STAGES['" + key + "'] (B3-T: the stage registry)");

        /// <summary>levelmode/level.js createLevelWorld (B3-L4a).</summary>
        private static World CreateLevelWorld(Def stage, BodyInputs inputs, uint seed) => throw new NotPortedException("levelmode/level.js createLevelWorld (B3-L4a)");

        private static BodyInputs Hero() => Preset("ronin");

        /// <summary>stage.test.js:19 QUIET: the yard (no practice men, no ladder) and the hall; no vault; the watch without the chase.</summary>
        private static Def Quiet() => QuietYard();

        private static World Yard() => StageWorld(Quiet(), Hero(), 3);

        private static double[] Where(Fighter fighter) => (double[])fighter.X.Clone();

        private static List<string> Asleep(World world)
        {
            var ids = new List<string>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Dormant == true) ids.Add(world.Fighters[i].Spawn.Id);
            return ids;
        }

        private static List<string> Ids(List<StageMechanism> list)
        {
            var ids = new List<string>();
            for (int i = 0; i < list.Count; i++) ids.Add(list[i].Id);
            return ids;
        }

        private static List<double[]> Pts(params double[][] points) => new List<double[]>(points);

        private static double[] Pt(double x, double z) => new[] { x, z };

        private static void ThinkStage(World world, double dt) => StageFns.StageThink(world, dt, ThinkAll);

        // ---- test/stage.test.js -----------------------------------------------------------------------------------------------------------

        // (One case of the source, in two: its first line needs the registry, STAGES (B3-T), and waits; the rest of it runs now.)
        [Test]
        public void StageRegistryHoldsTheTestYard() => Pending(() =>
        {
            Assert.That(Stages("testyard"), Is.SameAs(Testyard));
        });

        [Test]
        public void StageTheTestYardsDataIsSound()
        {
            Assert.That(StageFns.CheckStage(T, Testyard, Presets), Is.Empty);
            var got = new List<string>();
            foreach (StageMechanism m in StageFns.MechanismsOf(Testyard)) got.Add(m.Id + " " + m.Section + " " + m.State); // js-for-of
            Assert.That(got, Is.EqualTo(new[] { "gate1 yard closed", "ladder1 yard up", "gate2 vault closed", "cell1 vault closed" }));
            Assert.That(StageFns.CheckStage(T, Quiet(), Presets), Is.Empty);
            Assert.That(Ids(StageFns.MechanismsOf(Quiet())), Is.EqualTo(new[] { "gate1" }));
        }

        [Test]
        public void StageTheTestYardHasMenToPractiseOnAndAPlaceWhereFollowersStop() => Pending(() =>
        {
            var spawns = new List<string>();
            foreach (LevelSpawnDef spawn in Testyard.Sections[0].Spawns) spawns.Add(spawn.Id + " " + spawn.Role); // js-for-of
            Assert.That(spawns, Is.EqualTo(new[] { "sentry1 enemy", "sentry2 enemy", "roamer enemy", "gardener civilian", "stray prisoner", "fallen enemy" }));
            Assert.That(StageFns.RegionContains(Testyard.FollowStopsAt, 12.5, 7, 1.2), Is.True);
            Assert.That(StageWorld(Testyard, Hero(), 3).Awake, Is.EqualTo(7), "the player and the six of the yard (five to practise on, and a fallen knight)");
        });

        [Test]
        public void StageCheckStageNamesWhatIsWrong() => Pending(() =>
        {
            Def broken = Load("testyard");
            broken.Sections[1].Id = "yard";
            broken.Sections[0].Portals[0].To = "cellar";
            broken.Sections[0].Levers[0].Target = "drawbridge";
            broken.Sections[1].Spawns[0].Role = "king";
            broken.Sections[1].Spawns[1].Preset = "nobody";
            broken.Sections[1].Spawns[2].Post = new double[] { 1, 2 };
            broken.Start.Section = "moat";
            string problems = string.Join(" | ", StageFns.CheckStage(T, broken, Presets));
            foreach (string fragment in new[] { "two sections are called yard", "portal to cellar", "works drawbridge", "role king", "preset nobody", "needs a post", "section moat" }) // js-for-of
                Assert.That(problems.Contains(fragment), Is.True, fragment + " in " + problems);
            var thrown = Assert.Throws<InvalidOperationException>(() => StageWorld(broken, Hero()));
            Assert.That(thrown.Message, Does.Contain("stage testyard"));
        });

        [Test]
        public void StageRegionsRectanglesTurnedPolygonsHeightsAndUnions()
        {
            var rect = new StageRegion { At = new double[] { 0, 0 }, Size = new double[] { 4, 2 }, Yaw = Math.PI / 2 };
            // Turned a quarter: 2 along x, 4 along z.
            Assert.That(StageFns.RegionContains(rect, 0.9, 1.9), Is.True);
            Assert.That(StageFns.RegionContains(rect, 1.9, 0.9), Is.False);
            var triangle = new StageRegion { Polygon = Pts(Pt(0, 0), Pt(10, 0), Pt(0, 10)) };
            Assert.That(StageFns.RegionContains(triangle, 2, 2), Is.True);
            Assert.That(StageFns.RegionContains(triangle, 8, 8), Is.False);
            var vault = new StageRegion { At = new double[] { 0, 0 }, Size = new double[] { 10, 10 }, Y = new double[] { -4, 1 } };
            Assert.That(StageFns.RegionContains(vault, 1, 1, 0.5), Is.True);
            Assert.That(StageFns.RegionContains(vault, 1, 1, 3), Is.False, "a courtyard above the vault is not the vault");
            Assert.That(StageFns.RegionContains(vault, 1, 1), Is.True, "no height given: any");
            Assert.That(StageFns.RegionContains(new List<StageRegion> { rect, triangle }, 8, 1), Is.True, "a union");
            Assert.That(StageFns.RegionContains(new List<StageRegion> { rect, triangle }, 8, 8), Is.False);
            Assert.That(StageFns.RegionContains(null, 0, 0), Is.False);
        }

        [Test]
        public void StageActiveSectionsTheSectionHeIsInAndThoseWhosePortalAreaHeStandsIn()
        {
            Def y = Testyard;
            Assert.That(StageFns.ActiveSections(y, new double[] { -18, 0, -3 }), Is.EqualTo(new[] { "yard" }));
            Assert.That(StageFns.ActiveSections(y, new double[] { -18, -3 }), Is.EqualTo(new[] { "yard" }), "a floor point has no height");
            Assert.That(StageFns.ActiveSections(y, new double[] { 10, 0, 0 }), Is.EqualTo(new[] { "yard" }));
            Assert.That(StageFns.ActiveSections(y, new double[] { 22, 0, 0 }), Is.EqualTo(new[] { "yard" }), "the corridor before its portal");
            Assert.That(StageFns.ActiveSections(y, new double[] { 26, 0, 0 }), Is.EqualTo(new[] { "yard", "hall" }), "the corridor, in the portal");
            Assert.That(StageFns.ActiveSections(y, new double[] { 31, 0, 0 }), Is.EqualTo(new[] { "yard", "hall" }), "the hall, at its mouth");
            Assert.That(StageFns.ActiveSections(y, new double[] { 40, 0, 0 }), Is.EqualTo(new[] { "hall" }));
            Assert.That(StageFns.ActiveSections(y, new double[] { 90, 0, 0 }), Is.Empty, "outside any section");
            Assert.That(StageFns.ActiveSections(y, new double[] { 0, 0, 40 }), Is.Empty);
        }

        [Test]
        public void StageCreateStageWorldThePlayerIsFighter0AndTheSpawnsFollowInOrder() => Pending(() =>
        {
            World world = Yard();
            Assert.That(world.Fighters.Count, Is.EqualTo(6));
            for (int i = 0; i < 6; i++) Assert.That(world.Fighters[i].Id, Is.EqualTo(i));
            Assert.That(world.Fighters.ConvertAll(f => f.Corner), Is.EqualTo(new[] { "red", "blue", "blue", "blue", "grey", "grey" }));
            Assert.That(world.Fighters.GetRange(1, 5).ConvertAll(f => f.Spawn.Id), Is.EqualTo(new[] { "guard1", "guard2", "guard3", "clerk", "captive" }));
            Assert.That(world.Fighters.GetRange(1, 5).ConvertAll(f => f.Spawn.Role), Is.EqualTo(new[] { "enemy", "enemy", "enemy", "civilian", "prisoner" }));
            Assert.That(world.Fighters[0].Spawn, Is.Null);
            Assert.That(world.Fighters[0].Walking, Is.True);
            Assert.That(world.Arena.Open, Is.True);
            Assert.That(world.Arena.Terrain, Is.Not.Null);
            Assert.That(world.Stage.Active, Is.EqualTo(new[] { "yard" }));
            Assert.That(world.Stage.Mechanisms.Count, Is.EqualTo(1));
            Assert.That(world.Stage.Mechanisms["gate1"], Is.EqualTo("closed"));
            Assert.That(world.Standards, Is.Not.Null);
            Assert.That(world.Standards.Count, Is.EqualTo(0), "no standards raised");
            // Everyone on his post, on the floor.
            Assert.That(JsMath.Hypot(world.Fighters[0].Root[0] - -18, world.Fighters[0].Root[1] - -3) < 1e-9, Is.True);
            Assert.That(Math.Abs(world.Fighters[1].Root[0] - 44) < 1e-9 && Math.Abs(world.Fighters[1].Root[1] + 3) < 1e-9, Is.True);
            Assert.That(world.Fighters[1].Lift, Is.EqualTo(0));
        });

        [Test]
        public void StageTheMenOfSectionsNotActiveAreDormantAndTheCountAwakeIsKept() => Pending(() =>
        {
            World world = Yard();
            Assert.That(Asleep(world), Is.EqualTo(new[] { "guard1", "guard2", "guard3", "clerk", "captive" }));
            Assert.That(world.Awake, Is.EqualTo(1));
            Assert.That(IntentFns.FightTier(world), Is.EqualTo(1));
            Assert.That(world.Fighters[1].Dormant, Is.True);
            Assert.That(world.Fighters[0].Dormant, Is.Null);
        });

        [Test]
        public void StageDormantMenDoNotMoveThinkOrTakePart() => Pending(() =>
        {
            World world = Yard();
            List<double[]> before = world.Fighters.GetRange(1, 5).ConvertAll(Where);
            var clocks = world.Fighters.GetRange(1, 5).ConvertAll(f => (Stamina: f.Stamina, Cooldown: f.Cooldown, Root: (double[])f.Root.Clone()));
            Sim.Engine.Sim.Advance(world, 6, ThinkStage);
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                Assert.That(Where(fighter), Is.EqualTo(before[i - 1]), fighter.Spawn.Id + " has not moved");
                Assert.That(fighter.Stamina, Is.EqualTo(clocks[i - 1].Stamina), fighter.Spawn.Id + " has not aged");
                Assert.That(fighter.Cooldown, Is.EqualTo(clocks[i - 1].Cooldown), fighter.Spawn.Id + " has not aged");
                Assert.That(fighter.Root, Is.EqualTo(clocks[i - 1].Root), fighter.Spawn.Id + " has not aged");
            }
            Assert.That(world.Fighters[0].State, Is.EqualTo("up"));
            // Nobody in the yard is anyone's enemy to find: the dormant do not count.
            Assert.That(RiderReach.NearestOpponent(world, world.Fighters[0]), Is.Null);
            Assert.That(Arms.OpponentFor(world, world.Fighters[0]), Is.Null);
            Assert.That(world.Fighters[0].Punch, Is.Null);
        });

        [Test]
        public void StageADormantManIsKeptAsHeIs() => Pending(() =>
        {
            World world = Yard();
            Fighter guard = world.Fighters[1];
            guard.BloodLost = 0.3;
            guard.Damage["head"] = 0.4;
            double[] head = new[] { guard.X[P.Head * 3], guard.X[P.Head * 3 + 1], guard.X[P.Head * 3 + 2] };
            Sim.Engine.Sim.Advance(world, 3, ThinkStage);
            Assert.That(guard.BloodLost, Is.EqualTo(0.3));
            Assert.That(new[] { guard.X[P.Head * 3], guard.X[P.Head * 3 + 1], guard.X[P.Head * 3 + 2] }, Is.EqualTo(head));
            // The player to the portal, the gate open: the hall wakes.
            StageFns.SetMechanism(world, "gate1", "open");
            WalkResult result = Walk(world, world.Fighters[0], Pts(Pt(-5, -3), Pt(21, 0), Pt(26, 0)), within: 0.5, seconds: 150);
            Assert.That(result.Reached, Is.EqualTo(3));
            Assert.That(world.Stage.Active, Is.EqualTo(new[] { "yard", "hall" }));
            Assert.That(Asleep(world), Is.Empty);
            Assert.That(world.Awake, Is.EqualTo(6));
            Assert.That(guard.Dormant, Is.Null);
            Assert.That(guard.BloodLost >= 0.3, Is.True);
            Assert.That(guard.Damage["head"], Is.EqualTo(0.4));
        });

        [Test]
        public void StageTheMenWakeWhenHeEntersThePortalFightOnAndSleepAgainAsHeGoesBack() => Pending(() =>
        {
            World world = Yard();
            StageFns.SetMechanism(world, "gate1", "open");
            List<Fighter> guards = world.Fighters.GetRange(1, 3);
            List<double[]> start = guards.ConvertAll(HipsAt);
            Fighter me = world.Fighters[0];
            Walk(world, me, Pts(Pt(-5, -3), Pt(21, 0), Pt(27, 0)), within: 0.5, seconds: 150);
            Assert.That(guards.TrueForAll(g => g.Dormant == null), Is.True, "awake");
            Sim.Engine.Sim.Advance(world, 5, (current, dt) =>
            {
                StageFns.StageThink(current, dt, ThinkAll);
                for (int i = 0; i < guards.Count; i++) guards[i].Cooldown = 1;
            });
            var moved = new List<double>();
            for (int i = 0; i < guards.Count; i++) moved.Add(JsMath.Hypot(HipsAt(guards[i])[0] - start[i][0], HipsAt(guards[i])[1] - start[i][1]));
            Assert.That(moved.Exists(d => d > 1), Is.True, "moved: " + string.Join(",", moved));
            for (int i = 0; i < guards.Count; i++)
            {
                guards[i].Move = 0;
                guards[i].Running = false;
                guards[i].GoTo = null;
            }
            for (double waited = 0; waited < 20 && me.State != "up"; waited += 0.5) Sim.Engine.Sim.Advance(world, 0.5);
            Walk(world, me, Pts(Pt(18, 0), Pt(10, 0)), within: 0.5, seconds: 100);
            Assert.That(world.Stage.Active, Is.EqualTo(new[] { "yard" }));
            List<Fighter> hallMen = world.Fighters.FindAll(f => f.Spawn?.Section == "hall");
            Assert.That(hallMen.Count >= 3, Is.True, "the clerk, the captive, at least one guard stayed");
            Assert.That(hallMen.TrueForAll(f => f.Dormant == true), Is.True);
            Assert.That(world.Fighters.FindAll(f => f.Spawn?.Section == "yard").TrueForAll(f => f.Dormant == null), Is.True);
            List<double[]> stopped = hallMen.ConvertAll(Where);
            Sim.Engine.Sim.Advance(world, 2, ThinkStage);
            for (int i = 0; i < hallMen.Count; i++) Assert.That(Where(hallMen[i]), Is.EqualTo(stopped[i]));
        });

        [Test]
        public void StageTheTerrainIsRebuiltOnlyWhenTheActiveSectionsOrAMechanismChange() => Pending(() =>
        {
            World world = Yard();
            TerrainData first = world.Arena.Terrain;
            Sim.Engine.Sim.Advance(world, 1, (current, dt) => StageFns.UpdateStage(current));
            Assert.That(world.Arena.Terrain, Is.SameAs(first), "standing still: the same terrain");
            Assert.That(StageFns.UpdateStage(world), Is.False);
            world.Fighters[0].Walking = true;
            Walk(world, world.Fighters[0], Pts(Pt(-10, -3)), seconds: 100);
            Assert.That(world.Arena.Terrain, Is.SameAs(first), "walking about in the yard: the same terrain");
            StageFns.SetMechanism(world, "gate1", "open");
            Assert.That(world.Arena.Terrain, Is.Not.SameAs(first), "a gate opened: the terrain follows");
            Assert.That(StageFns.SetMechanism(world, "gate1", "open"), Is.True);
        });

        [Test]
        public void StageTheActiveTerrainIsTheUnionOfTheActiveSections() => Pending(() =>
        {
            World world = Yard();
            Assert.That(Terrain.FloorAt(world.Arena.Terrain, 40, 0, 0.3), Is.EqualTo(double.NegativeInfinity));
            Assert.That(StageFns.StageFloor(world, 40, 0, 0), Is.EqualTo(double.NegativeInfinity));
            Assert.That(Terrain.FloorAt(world.Arena.Terrain, 0, 0, 0.3), Is.EqualTo(0));
            TerrainData both = StageFns.StageTerrain(T.Config, Quiet(), new List<string> { "yard", "hall" }, world.Stage.Mechanisms);
            Assert.That(Terrain.FloorAt(both, 40, 0, 0.3), Is.EqualTo(0));
            Assert.That(both.Solids.Count > world.Arena.Terrain.Solids.Count, Is.True);
            Assert.That(world.Arena.Terrain.Sea, Is.EqualTo(-8));
        });

        [Test]
        public void StageAGateStopsBlockingWhenItOpensAndTheLeverOpensIt() => Pending(() =>
        {
            World world = Yard();
            Fighter me = world.Fighters[0];
            WalkResult held = Walk(world, me, Pts(Pt(-5, -3), Pt(20, 0), Pt(28, 0)), seconds: 150);
            Assert.That(held.Reached, Is.EqualTo(2), "held at the gate");
            Assert.That(HipsAt(me)[0] > 21 && HipsAt(me)[0] < 21.9, Is.True, "at the gate, x " + Js.ToFixed(HipsAt(me)[0], 2));
            Assert.That(Terrain.RayBlocked(world.Arena.Terrain, new double[] { 18, 0 }, new double[] { 26, 0 }, 1.5), Is.True, "it blocks sight too");
            int closed = world.Arena.Terrain.Solids.Count;
            Assert.That(StageFns.PullLever(world, "lever1"), Is.True);
            Assert.That(world.Stage.Mechanisms["gate1"], Is.EqualTo("open"));
            Assert.That(world.Arena.Terrain.Solids.Count, Is.EqualTo(closed - 1), "its solid is gone");
            Assert.That(Terrain.RayBlocked(world.Arena.Terrain, new double[] { 18, 0 }, new double[] { 26, 0 }, 1.5), Is.False);
            Assert.That(world.Events.Exists(e => e.Kind == "mechanism" && e.Mechanism == "gate1" && e.State == "open"), Is.True);
            WalkResult through = Walk(world, me, Pts(Pt(28, 0), Pt(34, 0)), seconds: 100);
            Assert.That(through.Reached, Is.EqualTo(2));
            Assert.That(StageFns.SetMechanism(world, "gate1", "closed"), Is.True);
            Assert.That(StageFns.SetMechanism(world, "gate1", "ajar"), Is.False);
            Assert.That(StageFns.SetMechanism(world, "drawbridge", "open"), Is.False);
            Assert.That(StageFns.PullLever(world, "nothing"), Is.False);
        });

        private static SectionTerrain AsTerrain(SolidSpec s) => new SectionTerrain { Kind = s.Kind, At = s.At, Size = s.Size, Yaw = s.Yaw ?? 0, Top = s.Top, Bottom = s.Bottom, Id = s.Id, Steps = s.Steps, From = s.From, Rise = s.Rise, To = s.To, Style = s.Style };

        [Test]
        public void StageALadderKickedDownBecomesARamp() => Pending(() =>
        {
            SolidSpec ramp = Terrain.RampOf(new double[] { 3, 0 }, new double[] { 4, 2 }, 0, 2);
            var stage = new Def
            {
                Id = "ladders", Title = "Ladders", Sea = -5, Start = new Start { Section = "wall", At = new double[] { 0, 0, 0 }, Facing = 0 },
                Sections = new List<Section>
                {
                    new Section
                    {
                        Id = "wall", Name = "The wall", Bounds = JsValue.OfObject(new Bounds { At = new double[] { 0, 0 }, Size = new double[] { 40, 20 } }),
                        Terrain = new List<SectionTerrain> { AsTerrain(Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 40, 20 }, 0)), AsTerrain(Terrain.SlabOf(new double[] { 8, 0 }, new double[] { 6, 10 }, 2, bottom: 0)) },
                        Levers = new List<Lever> { new Lever { Id = "kick", At = new double[] { 5, 0, 0 }, Target = "ladder1", State = "down" } },
                        Ladders = new List<Ladder> { new Ladder { Id = "ladder1", At = new double[] { 4.5, 0, 0 }, State = "up", States = new LadderStates { Up = new List<Up>(), Down = new List<Down> { new Down { Kind = ramp.Kind, At = ramp.At, Size = ramp.Size, Yaw = ramp.Yaw ?? 0, From = ramp.From.Value, To = ramp.To, Bottom = ramp.Bottom, Id = ramp.Id } } } } },
                        Spawns = new List<LevelSpawnDef>(), Items = new List<Item>(), Portals = new List<Portal>(),
                    },
                },
            };
            Assert.That(StageFns.CheckStage(T, stage, Presets), Is.Empty);
            World world = StageWorld(stage, Hero(), 1);
            Fighter me = world.Fighters[0];
            // Up, a 2 m face: a wall to him.
            WalkResult before = Walk(world, me, Pts(Pt(7, 0)), within: 0.5, seconds: 15);
            Assert.That(before.Reached, Is.EqualTo(0));
            Assert.That(HipsAt(me)[0] < 5.2, Is.True, "at the foot of it: " + Js.ToFixed(HipsAt(me)[0], 2));
            Assert.That(Terrain.FloorAt(world.Arena.Terrain, 3, 0, 5), Is.EqualTo(0));
            Walk(world, me, Pts(Pt(-2, 0)), within: 0.5, seconds: 60);
            StageFns.PullLever(world, "kick");
            Assert.That(world.Stage.Mechanisms["ladder1"], Is.EqualTo("down"));
            Assert.That(Math.Abs(Terrain.FloorAt(world.Arena.Terrain, 3, 0, 5) - 1) < 1e-9, Is.True, "a ramp now");
            WalkResult climb = Walk(world, me, Pts(Pt(3, 0), Pt(7, 0)), within: 0.5, seconds: 120);
            Assert.That(climb.Reached, Is.EqualTo(2), "climbed it");
            Assert.That(me.X[P.Pelvis * 3 + 1] > 2.7, Is.True, "on top: hips at " + Js.ToFixed(me.X[P.Pelvis * 3 + 1], 2));
        });

        [Test]
        public void StageCiviliansAndPrisonersAreNeutral() => Pending(() =>
        {
            World world = Yard();
            Fighter player = world.Fighters[0], guard = world.Fighters[1], clerk = world.Fighters[4], captive = world.Fighters[5];
            Assert.That(IntentFns.Hostile(player, guard), Is.True);
            Assert.That(IntentFns.Hostile(guard, player), Is.True);
            Assert.That(IntentFns.Hostile(player, clerk), Is.False);
            Assert.That(IntentFns.Hostile(clerk, guard), Is.False);
            Assert.That(IntentFns.Hostile(clerk, captive), Is.False);
            for (int i = 0; i < world.Fighters.Count; i++) world.Fighters[i].Dormant = null;
            Assert.That(RiderReach.NearestOpponent(world, guard)?.Corner, Is.Not.EqualTo("grey"));
            Assert.That(RiderReach.NearestOpponent(world, guard), Is.SameAs(player));
            Assert.That(RiderReach.NearestOpponent(world, clerk), Is.Null, "and they choose nobody");
            double[] before = Where(clerk);
            double cooldown = clerk.Cooldown;
            Sim.Engine.Sim.Advance(world, 2, ThinkAll);
            Assert.That(clerk.Move, Is.EqualTo(0));
            // (`before[1]`, his cooldown, is taken and not compared, as in the source.)
            Assert.That(clerk.Focus, Is.Null);
            Assert.That(clerk.Punch, Is.Null);
            Assert.That(before.Length, Is.EqualTo(Where(clerk).Length));
        });

        [Test]
        public void StageAManWalkedIntoAnotherSectionBelongsToIt() => Pending(() =>
        {
            World world = Yard();
            StageFns.SetMechanism(world, "gate1", "open");
            Fighter me = world.Fighters[0];
            Walk(world, me, Pts(Pt(-5, -3), Pt(21, 0), Pt(27, 0)), within: 0.5, seconds: 150);
            Fighter guard = world.Fighters[1];
            Assert.That(guard.Spawn.Section, Is.EqualTo("hall"));
            // Carry him into the yard (as a chase would): a few steps and he is of the yard.
            double dx = 10 - guard.X[P.Pelvis * 3];
            for (int index = 0; index < guard.X.Length; index += 3)
            {
                guard.X[index] += dx;
                guard.Prev[index] += dx;
            }
            guard.Root[0] += dx;
            Sim.Engine.Sim.Advance(world, 0.5, (current, dt) => StageFns.UpdateStage(current));
            Assert.That(guard.Spawn.Section, Is.EqualTo("yard"));
            Assert.That(guard.Spawn.Home, Is.EqualTo("hall"), "where he began is kept");
        });

        [Test]
        public void StageWeaponsLyingInASectionThatGoesQuietStayWhereTheyLie() => Pending(() =>
        {
            World world = Yard();
            Fighter me = world.Fighters[0];
            // A sword in the air over the yard.
            var piece = new Debris { Id = 0, Kind = "weapon", Weapon = "katana", Owner = 1, X = new double[] { 0, 3, 0 }, V = new double[] { 0, 0, 0 }, Q = new double[] { 0, 0, 0, 1 }, Spin = new double[] { 0, 0, 0 }, Radius = 0.02, Axis = new double[] { 0, 1, 0 }, Half = 0.5, Resting = false };
            world.Debris.Add(piece);
            // The player gone to the hall in one step: the yard is quiet.
            Fighters.PlaceOnFloor(me, 40, 0, 0, 0);
            Assert.That(StageFns.UpdateStage(world), Is.True);
            Assert.That(world.Stage.Active, Is.EqualTo(new[] { "hall" }));
            Assert.That(piece.Resting, Is.True);
            Sim.Engine.Sim.Advance(world, 2, (current, dt) => StageFns.UpdateStage(current));
            Assert.That(piece.X, Is.EqualTo(new double[] { 0, 3, 0 }), "still in the air, where it was");
            // And back: it falls on to the yard's floor.
            Fighters.PlaceOnFloor(me, 0, 4, 0, 0);
            Assert.That(StageFns.UpdateStage(world), Is.True);
            Assert.That(piece.Resting, Is.False);
            Sim.Engine.Sim.Advance(world, 2, (current, dt) => StageFns.UpdateStage(current));
            Assert.That(piece.X[1] < 0.5, Is.True, "on the floor: " + piece.X[1]);
        });

        [Test]
        public void StageAWorldWithoutAStageIsUntouched() => Pending(() =>
        {
            // (Seed 2: in seed 5 the light man, quick on his feet, knocks the heavy out inside the two seconds.)
            World world = Sim.Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = Preset("heavy"), Corner = "red" }, new WorldEntry { Inputs = Preset("light"), Corner = "blue" } }, new WorldOptions { Seed = 2 });
            Sim.Engine.Sim.Advance(world, 2, ThinkAll);
            Assert.That(world.Arena.Terrain, Is.Null);
            Assert.That(world.Awake, Is.Null);
            Assert.That(world.Fighters[0].Dormant, Is.Null);
            Assert.That(IntentFns.FightTier(world), Is.EqualTo(1));
            Assert.That(world.Fighters.TrueForAll(f => f.X[P.Pelvis * 3 + 1] > 0.5), Is.True);
        });

        [Test]
        public void StageTheWallsOfTheTestYard() => Pending(() =>
        {
            World world = Yard();
            TerrainData terrain = world.Arena.Terrain;
            Assert.That(Terrain.RayBlocked(terrain, new double[] { -5, 0 }, new double[] { 15, 0 }, 1.7), Is.False, "across the open yard");
            Assert.That(Terrain.RayBlocked(terrain, new double[] { 3, -7.5 }, new double[] { 12, -7.5 }, 1.7), Is.True, "into the maze, through its wall");
            Assert.That(Terrain.RayBlocked(terrain, new double[] { -15, -9 }, new double[] { 3, -9 }, 1.7), Is.True, "through the ledges");
            Assert.That(Terrain.RayBlocked(terrain, new double[] { -15, -9 }, new double[] { 3, -9 }, 7.5), Is.False, "over them");
            Assert.That(Terrain.RayBlocked(terrain, new double[] { 21, 1.9 }, new double[] { 29, 1.9 }, 1.7), Is.True, "through the corridor wall");
            Assert.That(Terrain.RayBlocked(terrain, new double[] { 20, 0 }, new double[] { 30, 0 }, 1.7), Is.True, "the gate");
        });
    }
}
