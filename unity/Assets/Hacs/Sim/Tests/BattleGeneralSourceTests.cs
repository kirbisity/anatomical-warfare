using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5s: test/battlegeneral.test.js at 515af919, its 24 cases with their sides, seeds, asserts and bounds, over C#'s createSim
    /// (SimSetup.CreateSim, its armGenerals Game/SimGenerals.cs). The guards' ring (:69) is AiPortedTests' (C8a). A custom battle's cases
    /// (custombattle.js settleBattle, customSetup; sim.js:57 customLevel) are written whole and wait on B6d's custom battle: their
    /// <see cref="CustomBattle"/> throws until it lands.
    /// </summary>
    public class BattleGeneralSourceTests
    {
        private const string WaitsOnCustomBattle = "waits on B6d's custombattle";
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly PlaceArenas Places = new PlaceArenas(ArenaSizeTables.Load(name => SimFiles.Read("Data", name)));

        private static BattleGeneralTable Spec => Ai.BattleGeneral.BattleGeneral;

        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(At(a)[0] - At(b)[0], At(a)[1] - At(b)[1]);

        private static List<Fighter> SideOf(World world, string corner) => world.Fighters.FindAll(fighter => fighter.Corner == corner);

        private static Fighter Commander(World world, string corner) => world.Fighters[(int)world.Commanders[corner].Value];

        private static OrderedSet<double> Played(double? id) => new OrderedSet<double> { id.Value };

        private static void ThinkOnce(World world, double? played) => Hacs.Sim.AI.Think.ThinkAll(Ai, world, 1.0 / 60, Played(played));

        /// <summary>`fighter.guardOf === undefined`: the key never set (a guard let go holds null).</summary>
        private static bool NoGuardOf(Fighter fighter) => fighter.GuardOf == null && ((IJsKeyLogged)fighter).KeyLog?.Has("guardOf") != true;

        /// <summary>The man who bears his side's flag: by his general as his guards are, and not one of their number.</summary>
        private static bool BearsFlag(Fighter fighter) => !string.IsNullOrEmpty(fighter.Weapon?.Spec.Flag);

        /// <summary>`fighter.guardOf === id` (null: a guard let go).</summary>
        private static bool GuardOfIs(Fighter fighter, double? id) => id == null ? fighter.GuardOf == null && !NoGuardOf(fighter) : fighter.GuardOf == id;

        /// <summary>sim.js:77 createSim(setup, level) over HACS's content.</summary>
        private static World CreateSim(BoutSetup setup, IBoutLevel level) =>
            SimSetup.CreateSim(setup, level, Places, call => SimWorld.CreateWorld(T, call, Content), SimGenerals.Of(Ai, Content));

        /// <summary>
        /// A custom battle's setup, `count` a side (knights against ashigaru spears), each side in a block of its own, as the setup screen draws
        /// one; the red general (the first red man, played) on horse, behind his block, if `mounted` (custombattle.js settleBattle,
        /// customSetup; sim.js simLevel, the level's cast): B6d's.
        /// </summary>
        private static (BoutSetup Setup, IBoutLevel Level) CustomBattle(int count, bool battleMode = true, int seed = 4, bool mounted = false) =>
            throw new NotPortedException("battlegeneral.test.js:23 customBattle: custombattle.js settleBattle and customSetup, sim.js:57 customLevel (B6d's custom battle)");

        /// <summary>
        /// battlegeneral.test.js:136-142's custom battle: 20 a side in two-wide blocks, red's first man a Ming garrison spearman and the rest the
        /// Ming elite's guandao men, against ashigaru spears; mode 'level', seed 4, the field, red's first man played, Battle Mode: B6d's.
        /// </summary>
        private static (BoutSetup Setup, IBoutLevel Level) GarrisonBattle() =>
            throw new NotPortedException("battlegeneral.test.js:136 the garrison man's custom battle: custombattle.js settleBattle and customSetup, sim.js:57 customLevel (B6d's custom battle)");

        /// <summary>That custom battle's world.</summary>
        private static World CustomWorld(int count, bool battleMode = true, int seed = 4, bool mounted = false)
        {
            (BoutSetup setup, IBoutLevel level) = CustomBattle(count, battleMode, seed, mounted);
            return CreateSim(setup, level);
        }

        /// <summary>A man stood at (x, z), on foot or on his horse.</summary>
        private static void StandAt(World world, Fighter fighter, double x, double z)
        {
            if (fighter.Mount != null) Mounted.PlaceMounted(world, fighter, x, z, fighter.Yaw);
            else Engine.Sim.PlaceFighter(fighter, x, z);
        }

        /// <summary>Where a man is on the floor: his horse's place if he rides.</summary>
        private static double[] Ground(Fighter fighter) => fighter.Mount != null ? fighter.Mount.At : At(fighter);

        /// <summary>A guard's own place round his general (guardSlot).</summary>
        private static double[] SlotOf(Fighter general, Fighter guard) =>
            BattleGeneralFns.GuardSlot(Ai, Ground(general), general.Mount != null ? general.Mount.Yaw : general.Yaw, guard.GuardIndex.Value, guard.GuardRing);

        /// <summary>Whether a guard's way (goTo) is to his own place round his general.</summary>
        private static bool ToHisPlace(Fighter general, Fighter guard) =>
            guard.GoTo != null && JsMath.Hypot(guard.GoTo[0] - SlotOf(general, guard)[0], guard.GoTo[2] - SlotOf(general, guard)[1]) < 0.5;

        /// <summary>The red general of a custom battle and his first guard.</summary>
        private static (Fighter General, Fighter Guard) GeneralAndGuard(World world)
        {
            Fighter general = Commander(world, "red");
            return (general, SideOf(world, "red").Find(fighter => fighter.GuardOf == general.Id));
        }

        /// <summary>A set battle's world (scenarios.js), the first red man played, in Battle Mode or not (a level the content lacks: skipped, OrdersTool.MadeOrWaits).</summary>
        private static World SetBattle(string key, bool battleMode = true, int seed = 2) => MadeOrWaits(() => SetBattleWorld(key, battleMode, seed));

        private static World SetBattleWorld(string key, bool battleMode, int seed)
        {
            ScenarioLevel level = Levels.BattleOf(key);
            CastSides cast = level.Cast(Rng.Seeded(seed));
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (flatMap)
                foreach (BodyInputs inputs in cast[corner]) entries.Add(new BoutEntry { Inputs = inputs, Corner = corner }); // js-for-of (map)
            var setup = new BoutSetup { Mode = "level", Scenario = key, Muster = null, Entries = entries, Seed = seed, Place = level.Scene, General = new BoutGeneral { Corner = "red", Index = 0 }, BattleMode = battleMode };
            return CreateSim(setup, new SimSetup.ScenarioBoutLevel(level, Levels));
        }

        /// <summary>battlegeneral.js armGenerals(world, options) as createSim's call makes it (its noBetterKit the content's).</summary>
        private static void ArmGenerals(World world, string playerCorner = null, double playerIndex = 0) => SimGenerals.Of(Ai, Content)(world, playerCorner, playerIndex, false, null);

        /// <summary>Whether `guard` is no better equipped than `general` (armycost.js kitLevel, within its slack).</summary>
        private static bool NoBetter(World world, Fighter guard, Fighter general) => Content.Cost.NoBetterKit(world.Memo, guard.Body.Inputs, general.Body.Inputs);

        private static BodyModel BuildBody(World world, BodyInputs inputs) => Bodies.BuildBody(T, T.Moves, world.Memo, inputs);

        /// <summary>assert.deepEqual (strict) of two table records (a look): the same own keys holding the same values.</summary>
        private static bool DeepEqual(object a, object b)
        {
            if (a is JsValue u) a = u.Kind == JsKind.Undefined || u.Kind == JsKind.Null ? null : TableRead.Unwrap(u);
            if (b is JsValue v) b = v.Kind == JsKind.Undefined || v.Kind == JsKind.Null ? null : TableRead.Unwrap(v);
            if (a == null || b == null) return a == b;
            if (a is double x && b is double y) return x.Equals(y) && (x != 0 || 1 / x == 1 / y);
            if (a is string || a is bool) return a.Equals(b);
            if (a is TableRecord r && b is TableRecord s)
            {
                if (r.Keys.Count != s.Keys.Count) return false;
                foreach (string key in r.Keys) // js-for-of
                    if (!s.Has(key) || r.IsUndefined(key) != s.IsUndefined(key) || !DeepEqual(r.Get(key), s.Get(key))) return false;
                return true;
            }
            if (a is IList p && b is IList q)
            {
                if (p.Count != q.Count) return false;
                for (int i = 0; i < p.Count; i++) if (!DeepEqual(p[i], q[i])) return false;
                return true;
            }
            return ReferenceEquals(a, b);
        }

        // ---- the guards' number; their ring is AiPortedTests' (battlegeneral.test.js:69) -------------------------------------------------

        [Test]
        public void AGeneralHasAGuardAtTenMenOneMoreEachTimeHisSideDoublesFiveAtMost()
        {
            double[] sides = { 5, 9, 10, 19, 20, 30, 35, 39, 40, 79, 80, 159, 160, 500, 5000 };
            Assert.That(sides.Select(men => BattleGeneralFns.GuardCount(Ai, men)).ToList(), Is.EqualTo(new List<double> { 0, 0, 1, 1, 2, 2, 2, 2, 3, 3, 4, 4, 5, 5, 5 }));
            Assert.That(Spec.GuardsMost, Is.EqualTo(5));
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void ACustomBattleEachGeneralBumpedHisGuardsAddedOnTopOfHisMenInARingRoundHim()
        {
            World world = CustomWorld(20);
            Assert.That(world.BattleMode, Is.EqualTo(true));
            List<Fighter> red = SideOf(world, "red");
            Assert.That(world.Commanders["red"], Is.EqualTo(red[0].Id), "the man played commands his side");
            Assert.That(world.Commanders["blue"], Is.EqualTo(world.Generals["blue"].Id), "the AI side, its general");
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                Fighter bearer = world.Fighters[(int)world.Standards[corner].Leader];
                Assert.That(bearer.Id, Is.Not.EqualTo(world.Commanders[corner]), corner + ": another man bears the flag");
                Assert.That(GuardOfIs(bearer, world.Commanders[corner]) && !string.IsNullOrEmpty(bearer.Weapon?.Spec.Flag), corner + ": it is in his hands, and he keeps by his general");
                Assert.That(string.IsNullOrEmpty(Commander(world, corner).Weapon?.Spec.Flag) && Commander(world, corner).Weapon != null, corner + ": the general has his own weapon");
            }
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                List<Fighter> men = SideOf(world, corner);
                Assert.That(men.Count, Is.EqualTo(22), corner + ": 20 men and 2 guards");
                List<Fighter> guards = men.FindAll(fighter => GuardOfIs(fighter, world.Commanders[corner]) && !BearsFlag(fighter));
                Assert.That(guards.Count, Is.EqualTo(2), corner);
                Fighter general = Commander(world, corner);
                foreach (Fighter guard in guards) // js-for-of
                {
                    Assert.That(Math.Abs(Apart(guard, general) - Spec.Ring) < 0.6, corner + ": a guard " + Apart(guard, general) + " m from his general");
                    foreach (Fighter other in guards) if (!ReferenceEquals(other, guard)) Assert.That(Apart(guard, other) > Spec.Ring - 0.3, corner + ": guards " + Apart(guard, other) + " m apart"); // js-for-of
                    Assert.That(guard.Slot, Is.Null, "no place in the ranks");
                    Assert.That(guard.Body.Inputs.Leads != true, "a guard leads nobody");
                    Assert.That(guard.Body.Inputs.Name, Is.Not.EqualTo(general.Body.Inputs.Name), "a name of his own");
                }
                Assert.That(world.Fighters.Select(fighter => fighter.Id).Distinct().Count(), Is.EqualTo(world.Fighters.Count));
                Assert.That(world.Fighters.Select((fighter, index) => fighter.Id == index).All(same => same), "ids are places in the list");
                // The bump: his skill half as much again (at most 1), his muscles a tenth stronger; nobody else's.
                BodyModel based = BuildBody(world, general.Body.Inputs);
                Assert.That(general.Body.Skill, Is.EqualTo(Js.Min(1, based.Skill.Value * Spec.Skill)));
                Assert.That(Math.Abs(general.Body.MuscleForce[P.RHand] - based.MuscleForce[P.RHand] * Spec.Strength) < 1e-9);
                Fighter man = men.Find(fighter => !ReferenceEquals(fighter, general) && NoGuardOf(fighter));
                Assert.That(man.Body.Skill, Is.EqualTo(BuildBody(world, man.Body.Inputs).Skill), "a man of the ranks as he was");
                foreach (Fighter guard in guards) Assert.That(guard.Body.Skill, Is.EqualTo(BuildBody(world, guard.Body.Inputs).Skill), "a guard unbumped"); // js-for-of
            }
            // The world thinks with them in it.
            for (int step = 0; step < 30; step += 1) ThinkOnce(world, world.Commanders["red"]);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void ACustomBattlesGuardsAreHisFactionsRetainersInHisSidesColoursPlateForTheKnightNeverBetterThanHim()
        {
            World world = CustomWorld(20);
            List<Fighter> GuardsOf(string corner) => SideOf(world, corner).FindAll(fighter => GuardOfIs(fighter, world.Commanders[corner]));
            foreach (Fighter guard in GuardsOf("red")) // js-for-of
            {
                Assert.That(guard.Body.Inputs.RankUnit, Is.EqualTo("lords.knightFoot.longsword"));
                Assert.That(guard.Body.Inputs.Outfit.Theme, Is.EqualTo(Commander(world, "red").Body.Inputs.Outfit.Theme), "his general's colours");
            }
            // The Japanese side's general is one of its ashigaru (its standard leader): the daimyō's samurai would be better
            // equipped than he is, so his guards are ashigaru as he is.
            Fighter blue = Commander(world, "blue");
            foreach (Fighter guard in GuardsOf("blue")) // js-for-of
            {
                Assert.That(guard.Body.Inputs.RankUnit, Is.EqualTo(blue.Body.Inputs.RankUnit));
                Assert.That(NoBetter(world, guard, blue));
            }
            List<Fighter> red = GuardsOf("red");
            Assert.That(DeepEqual(red[0].Body.Inputs.Look, red[1].Body.Inputs.Look), Is.False, "two men, not one twice");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AGarrisonManPickedAsGeneralHisGuardsAreGarrisonMenOrWorseNeverTheElite()
        {
            // The player's general a Ming garrison spearman, the rest of his side the Ming elite (whose retainer, the guandao men, is better kit):
            // settleBattle({ map: 'field', factions: { red: 'ming', blue: 'japanese' }, ... }), customSetup, simLevel, its cast (B6d's).
            (BoutSetup setup, IBoutLevel level) = GarrisonBattle();
            World world = CreateSim(setup, level);
            Fighter general = Commander(world, "red");
            Assert.That(general.Body.Inputs.RankUnit, Is.EqualTo("ming.garrison.spear"));
            List<Fighter> guards = SideOf(world, "red").FindAll(fighter => fighter.GuardOf == general.Id);
            Assert.That(guards.Count, Is.EqualTo(2));
            foreach (Fighter guard in guards) // js-for-of
            {
                Assert.That(NoBetter(world, guard, general), guard.Body.Inputs.RankUnit + ": " + Content.Cost.KitLevel(world.Memo, guard.Body.Inputs) + " against " + Content.Cost.KitLevel(world.Memo, general.Body.Inputs));
                Assert.That(guard.Body.Inputs.RankUnit, Is.EqualTo("ming.garrison.spear"), "a garrison man as he is");
            }
            Assert.That(DeepEqual(guards[0].Body.Inputs.Look, guards[1].Body.Inputs.Look), Is.False, "fresh men, not copies of him");
        }

        [Test]
        public void ASetBattlesDefaultGeneralIsItsBestEquippedManAndHisGuardsNoBetterEquippedThanHeIs()
        {
            // (Nobody played: each side's standard leader commands; the made-up legion against the Han names no commander, so each side's is its best equipped.)
            World world = SetBattle("legion", battleMode: false);
            ArmGenerals(world);
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                Fighter general = Commander(world, corner);
                Assert.That(SideOf(world, corner).All(fighter => NoBetter(world, fighter, general)), corner + ": nobody better equipped than his general");
                foreach (Fighter guard in SideOf(world, corner).FindAll(fighter => fighter.GuardOf == general.Id)) Assert.That(NoBetter(world, guard, general), corner); // js-for-of
            }
        }

        [Test]
        public void ASetBattleItsMenUnchangedInNumberTheGuardsDrawnFromThem()
        {
            World plain = SetBattle("agincourt", battleMode: false);
            World world = SetBattle("agincourt");
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                List<Fighter> men = SideOf(world, corner);
                Assert.That(men.Count, Is.EqualTo(SideOf(plain, corner).Count), corner + ": no man added");
                List<Fighter> guards = men.FindAll(fighter => GuardOfIs(fighter, world.Commanders[corner]) && !BearsFlag(fighter));
                Assert.That(guards.Count, Is.EqualTo(BattleGeneralFns.GuardCount(Ai, men.Count)), corner);
                Assert.That(guards.All(guard => guard.Slot == null), "out of the ranks");
                double? leader = world.Standards != null && world.Standards.TryGetValue(corner, out Standard standard) && standard != null ? standard.Leader : (double?)null;
                Assert.That(!guards.Any(guard => guard.Id == leader), "not the standard");
                Formation formation = world.Formations != null && world.Formations.TryGetValue(corner, out Formation found) ? found : null;
                if (formation != null) Assert.That(guards.All(guard => Array.IndexOf(formation.Members, guard.Id) < 0));
            }
        }

        [Test]
        public void ThePeasantRisingTheLordsFourHaveNoGuardsNothingThrows()
        {
            World world = SetBattle("rebellion");
            Assert.That(SideOf(world, "red").Count, Is.EqualTo(4));
            Assert.That(SideOf(world, "red").All(NoGuardOf), "a side under ten: just the lord");
            Assert.That(world.Commanders["red"], Is.EqualTo(SideOf(world, "red")[0].Id));
            // (The twenty rebels are a side of twenty, and their leader has his two, drawn from them.)
            Assert.That(SideOf(world, "blue").Count(fighter => !NoGuardOf(fighter) && !BearsFlag(fighter)), Is.EqualTo(BattleGeneralFns.GuardCount(Ai, SideOf(world, "blue").Count)));
            for (int step = 0; step < 30; step += 1) ThinkOnce(world, world.Commanders["red"]);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void OnlyTheCommanderCommandsTheManPlayedOnceHisGeneralIsNot()
        {
            World world = CustomWorld(20);
            Fighter general = Commander(world, "red");
            Assert.That(BattleGeneralFns.IsCommander(world, general));
            Assert.That(CommandFns.CanCommand(Ai, world, general));
            Fighter next = BattleGeneralFns.HandOffTarget(world, general);
            Assert.That(next != null && next.Corner == "red" && !ReferenceEquals(next, general), "the nearest of his side");
            Assert.That(BattleGeneralFns.IsCommander(world, next), Is.False);
            Assert.That(CommandFns.CanCommand(Ai, world, next), Is.False, "an ordinary soldier has no orders");
            BattleGeneralFns.Demote(world, "red");
            Assert.That(world.Commanders["red"], Is.Null);
            Assert.That(CommandFns.CanCommand(Ai, world, general), Is.False);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void TheGeneralFallsDemotedForGoodHisGuardsFightOnLooseTheManPlayedAfterHimNeverLeads()
        {
            World world = CustomWorld(20);
            Fighter general = Commander(world, "red");
            List<Fighter> guards = SideOf(world, "red").FindAll(fighter => fighter.GuardOf == general.Id);
            general.Player = true;
            ThinkOnce(world, general.Id);
            Assert.That(world.Generals["red"].Id, Is.EqualTo(general.Id));
            general.State = "out";
            Fighter next = BattleGeneralFns.HandOffTarget(world, general);
            next.Player = true;
            general.Player = false;
            ThinkOnce(world, next.Id);
            Assert.That(world.Commanders["red"], Is.Null, "demoted");
            Assert.That(guards.All(guard => GuardOfIs(guard, null)), "his guards let go");
            Assert.That(world.Generals["red"].Id, Is.Not.EqualTo(next.Id), "the side led by an AI successor, not the man played");
            Assert.That(world.Generals["red"].Id, Is.Not.EqualTo(general.Id));
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AGuardKeepsByHisGeneralBackToHimFromAfarStandingByHimWithNothingToDo()
        {
            World world = CustomWorld(20);
            Fighter general = Commander(world, "red");
            Fighter guard = SideOf(world, "red").Find(fighter => fighter.GuardOf == general.Id);
            // Far from him, before anyone is near: he goes back to him.
            Engine.Sim.PlaceFighter(guard, general.Root[0] - 9, general.Root[1]);
            ThinkOnce(world, general.Id);
            Assert.That(guard.Move, Is.EqualTo(1));
            Assert.That(guard.Running == true, "at a run from past keep");
            Assert.That(ToHisPlace(general, guard), "to his place by him");
            // At his place, nobody near: he stands there, his way back dropped.
            double[] slot = SlotOf(general, guard);
            Engine.Sim.PlaceFighter(guard, slot[0], slot[1]);
            ThinkOnce(world, general.Id);
            Assert.That(guard.Move, Is.EqualTo(0));
            Assert.That(guard.GoTo, Is.Null);
            // A man of the ranks as far off is not called back to him.
            Fighter man = SideOf(world, "red").Find(fighter => !ReferenceEquals(fighter, general) && NoGuardOf(fighter));
            Engine.Sim.PlaceFighter(man, general.Root[0] - 9, general.Root[1] + 3);
            ThinkOnce(world, general.Id);
            Assert.That(man.GoTo == null || JsMath.Hypot(man.GoTo[0] - At(general)[0], man.GoTo[2] - At(general)[1]) > 0.5);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void WithoutBattleModeNoCommandersNoBumpNoGuards()
        {
            World world = CustomWorld(20, battleMode: false);
            Assert.That(world.Commanders, Is.Null);
            Assert.That(world.BattleMode, Is.Null);
            Assert.That(SideOf(world, "red").Count, Is.EqualTo(20));
            Assert.That(world.Fighters.All(NoGuardOf));
            foreach (Fighter fighter in world.Fighters) Assert.That(fighter.Body.Skill, Is.EqualTo(BuildBody(world, fighter.Body.Inputs).Skill)); // js-for-of
        }

        /// <summary>
        /// :244's second half (review-b5s.md 4: it needs no custom battle), split from the case above so that it runs once the level does:
        /// setBattle('agincourt') without Battle Mode, then armGenerals on that same world.
        /// </summary>
        [Test]
        public void WithoutBattleModeArmGeneralsOnThePlainLevelMakesItsCommandersBumpAndGuards()
        {
            World plain = SetBattle("agincourt", battleMode: false);
            Assert.That(plain.Commanders, Is.Null);
            Assert.That(BattleGeneralFns.IsCommander(plain, plain.Fighters[0]), "anyone may command outside Battle Mode");
            // armGenerals is what makes a fight Battle Mode's: on the same world, its commanders, bump and guards.
            List<Fighter> red = SideOf(plain, "red");
            double? skill = red[0].Body.Skill;
            ArmGenerals(plain, "red", 0);
            Assert.That(plain.Commanders["red"], Is.EqualTo(red[0].Id));
            Assert.That(red[0].Body.Skill, Is.EqualTo(Js.Min(1, skill.Value * Spec.Skill)));
            Assert.That(red.Count(fighter => fighter.GuardOf == red[0].Id && !BearsFlag(fighter)), Is.EqualTo(BattleGeneralFns.GuardCount(Ai, red.Count)));
            Assert.That(BattleGeneralFns.IsCommander(plain, red[1]), Is.False);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AGuardGoesForAnEnemyUponHisGeneralFirstWhereverThatTakesHim()
        {
            World world = CustomWorld(20);
            (Fighter general, Fighter guard) = GeneralAndGuard(world);
            Fighter foe = SideOf(world, "blue")[0];
            // (The guard past keep on the far side, out of the foe's reach: only the threat sends him on rather than back.)
            StandAt(world, foe, general.Root[0] + 2, general.Root[1]);
            StandAt(world, guard, general.Root[0] - (Spec.Keep + 1), general.Root[1]);
            ThinkOnce(world, general.Id);
            Assert.That(world.Generals["red"].Threat, Is.EqualTo(foe.Id), "the man within AI.general threat of him");
            Assert.That(Array.IndexOf(world.Generals["red"].Guards, guard.Id) >= 0, "his own guard first");
            Assert.That(guard.Focus, Is.EqualTo(foe.Id));
            Assert.That(guard.Move > 0, "he goes at him");
            Assert.That(guard.GuardWay, Is.Null, "not merely called back to his general");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AGuardGoesInWhenHisGeneralChargesAndIsCalledBackPastKeep()
        {
            World world = CustomWorld(20);
            (Fighter general, Fighter guard) = GeneralAndGuard(world);
            // At his place and idle: he stands.
            double[] slot = SlotOf(general, guard);
            StandAt(world, guard, slot[0], slot[1]);
            ThinkOnce(world, general.Id);
            Assert.That(guard.Move, Is.EqualTo(0), "idle by him");
            // The general at a run: the guard goes in with him, on his own footwork.
            general.Running = true;
            general.Move = 1;
            ThinkOnce(world, general.Id);
            Assert.That(guard.Move > 0, "he charges with him");
            Assert.That(guard.GuardWay, Is.Null);
            // Charging, but past keep: back to him at a run.
            StandAt(world, guard, general.Root[0] - (Spec.Keep + 2), general.Root[1]);
            ThinkOnce(world, general.Id);
            Assert.That(ToHisPlace(general, guard), "to his place by him");
            Assert.That(guard.Running == true);
            // His Charge given (standing still himself): they go in as well.
            general.Running = false;
            general.Move = 0;
            Assert.That(CommandFns.GiveOrder(Ai, world, general, "charge", new double[] { 1, 0 }), Is.Not.Null);
            StandAt(world, guard, general.Root[0] - 1.5, general.Root[1] + 1);
            ThinkOnce(world, general.Id);
            Assert.That(guard.Move > 0, "on his Charge");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AGuardWithAManOnHimFightsWhereHeIsButNoFurtherThanKeepFromHisGeneral()
        {
            World world = CustomWorld(20);
            (Fighter general, Fighter guard) = GeneralAndGuard(world);
            Fighter foe = SideOf(world, "blue")[0];
            // (The foe beyond AI.general threat of the general: on the guard, not on him.)
            StandAt(world, guard, general.Root[0] - 4.3, general.Root[1]);
            StandAt(world, foe, general.Root[0] - 5.3, general.Root[1]);
            guard.Focus = foe.Id;
            ThinkOnce(world, general.Id);
            Assert.That(world.Generals["red"].Threat, Is.Null);
            Assert.That(guard.GuardWay, Is.Null, "within keep: he fights him");
            StandAt(world, guard, general.Root[0] - (Spec.Keep + 1.5), general.Root[1]);
            StandAt(world, foe, general.Root[0] - (Spec.Keep + 2.5), general.Root[1]);
            guard.Focus = foe.Id;
            ThinkOnce(world, general.Id);
            Assert.That(ToHisPlace(general, guard), "past keep: back to him");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AMountedGeneralsGuardsRideAndRideBackToHim()
        {
            World world = CustomWorld(20, mounted: true);
            (Fighter general, Fighter guard) = GeneralAndGuard(world);
            Assert.That(general.Mount, Is.Not.Null, "the general rides");
            Assert.That(guard.Mount, Is.Not.Null, "his guard rides as he does");
            Assert.That(world.Horses.Count, Is.EqualTo(SideOf(world, "red").Count(fighter => fighter.Mount != null)));
            // Far off: his horse's goal is toward his place by the general, at a canter.
            double[] there = Ground(general);
            StandAt(world, guard, there[0] - 10, there[1] + 4);
            ThinkOnce(world, general.Id);
            Horse horse = guard.Mount;
            double[] place = SlotOf(general, guard);
            double[] way = { place[0] - horse.At[0], place[1] - horse.At[1] };
            double length = JsMath.Hypot(way[0], way[1]);
            // (A heading's way on the floor is [cos, -sin].)
            double along = (Math.Cos(horse.Goal.Heading) * way[0] - Math.Sin(horse.Goal.Heading) * way[1]) / length;
            Assert.That(along > 0.99, "heading toward his place (" + along + ")");
            Assert.That(horse.Goal.Speed, Is.EqualTo(horse.Paces.Canter));
            // At his place by him: reined in.
            double[] slot = SlotOf(general, guard);
            StandAt(world, guard, slot[0], slot[1]);
            ThinkOnce(world, general.Id);
            Assert.That(guard.Mount.Goal.Speed, Is.EqualTo(0));
        }

        /// <summary>
        /// The run of a recorded custom battle (sim.js stepSim with newCommand's level-mode commands, as battlegeneral.test.js steps it). Its
        /// recording and replay (sim.js createRecorder, replayRecording) are the test's second half: C# replays a recording in the session tests
        /// (SessionRecording.Replay, of a session's file), not of a setup; that half waits with the custom battle.
        /// </summary>
        private static SimCommand LevelCommand(int player, List<string> keys) => new SimCommand
        {
            Mode = "level",
            Player = player,
            Stick = new SimStick { Keys = keys, Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Running = false, Throttle = 0 },
        };

        [Test, Ignore(WaitsOnCustomBattle)]
        public void ABattleModeCustomBattleGuardsAddedHorsesAndAllReplaysBitForBitFromItsRecording()
        {
            (BoutSetup setup, IBoutLevel level) = CustomBattle(20, mounted: true, seed: 9);
            World world = CreateSim(setup, level);
            ControlOrders orders = ControlFns.NewOrders();
            int player = (int)world.Commanders["red"].Value;
            for (int index = 0; index < 120; index += 1)
            {
                if (index == 60) SimStep.ApplyAction(Play, world, new SimAction { Kind = "order", Fighter = player, Order = "charge", Dir = new double[] { 1, 0 } }, orders);
                SimStep.StepSim(Play, world, LevelCommand(player, index % 60 < 30 ? new List<string> { "w" } : new List<string>()), orders);
            }
            Assert.That(setup.BattleMode, Is.True);
            throw new NotPortedException("battlegeneral.test.js:325-331 the recording (createRecorder, hashEvery 30) and its replay (replayRecording: parted [], the hash, the men, the commanders)");
        }

        /// <summary>The red side of a 20-a-side custom battle drawn off to an open corner: `fallen` there, the men named at `distances` m east of him, the rest far off.</summary>
        private static (World World, Fighter Fallen, List<Fighter> Near, List<Fighter> Red) HandOffField(params double[] distances)
        {
            World world = CustomWorld(20);
            List<Fighter> red = SideOf(world, "red");
            Fighter fallen = red[0];
            StandAt(world, fallen, 40, 40);
            var near = new List<Fighter>();
            for (int index = 0; index < distances.Length; index++)
            {
                Fighter man = red[index + 1];
                StandAt(world, man, 40 + distances[index], 40);
                near.Add(man);
            }
            return (world, fallen, near, red);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void TheHandOffTheNearestOfHisSideStillOnHisFeetNeverTheFledTheCrawlingOrTheOutNoneLeftNobody()
        {
            (World world, Fighter fallen, List<Fighter> near, List<Fighter> red) = HandOffField(1, 1.5, 2, 2.5, 3);
            fallen.State = "out";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[0]), "the nearest");
            near[0].Fled = true;
            near[1].Crawling = true;
            near[2].State = "out";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[3]), "past the fled, the crawling and the out");
            near[3].State = "down";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[4]), "nor one lying down");
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen).Corner, Is.Not.EqualTo("blue"));
            foreach (Fighter man in red) if (!ReferenceEquals(man, fallen)) man.State = "out"; // js-for-of
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.Null, "his whole side gone: nobody to wake as");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void TheHandOffOfAManWhoBeganAsAnOrdinaryFighterTheNearestTheSameWayNeverHisLivingGeneral()
        {
            (World world, _, List<Fighter> near, _) = HandOffField(1, 2, 4);
            Fighter general = Commander(world, "red");
            // (He plays the man 2 m east of the corner; his general stands half a metre from him, the next man 1 m off, the last 2 m.)
            Fighter played = near[1];
            StandAt(world, general, 42.5, 40);
            Assert.That(BattleGeneralFns.IsCommander(world, played), Is.False);
            played.State = "out";
            Fighter next = BattleGeneralFns.HandOffTarget(world, played);
            Assert.That(next != null && !ReferenceEquals(next, general) && next.Corner == "red", "an ordinary soldier, not the general");
            Assert.That(next, Is.SameAs(near[0]), "the nearest after the general");
            Assert.That(BattleGeneralFns.IsCommander(world, next), Is.False);
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void TheHandOffAfterTheCommanderFellNeverTheAiSuccessorLeadingTheSideThoughHeStandsNearest()
        {
            (World world, Fighter fallen, List<Fighter> near, _) = HandOffField(1, 2, 3);
            // The commander (the man played) fell and is demoted; the AI appointed the man nearest him as its general (ai.js keepGenerals).
            fallen.State = "out";
            BattleGeneralFns.Demote(world, "red");
            world.Generals = new OrderedMap<string, General>(jsObjectKeys: true) { ["red"] = new General { Id = near[0].Id, FellAt = null, FellWhere = null, Threat = null, Guards = new double[0] } };
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[1]), "the nearest who is not the AI general");
        }

        /// <summary>
        /// handOffField on command.test.js's legion() (OrdersTool.Legion: 12 a side, seed 3) where the custom battle waits on B6d (review-b5s.md
        /// 5): red's first man `fallen` at (40, 40), the men named at `distances` m east of him, the rest of the side some 50 m off in its ranks;
        /// world.battleMode and world.commanders as armGenerals leaves a Battle Mode custom battle (battlegeneral.js:196-204: Battle Mode, red's
        /// general its first man), the field the three hand-off cases below read.
        /// </summary>
        private static (World World, Fighter Fallen, List<Fighter> Near, List<Fighter> Red) LegionHandOffField(params double[] distances)
        {
            (World world, _, _) = Legion();
            List<Fighter> red = SideOf(world, "red");
            world.BattleMode = true;
            world.Commanders = new OrderedMap<string, double?>(jsObjectKeys: true) { ["red"] = red[0].Id, ["blue"] = null };
            Fighter fallen = red[0];
            StandAt(world, fallen, 40, 40);
            var near = new List<Fighter>();
            for (int index = 0; index < distances.Length; index++)
            {
                Fighter man = red[index + 1];
                StandAt(world, man, 40 + distances[index], 40);
                near.Add(man);
            }
            return (world, fallen, near, red);
        }

        /// <summary>:392 on legion()'s field (LegionHandOffField), its assertions the case's.</summary>
        [Test]
        public void TheHandOffOnLegionTheNearestOfHisSideStillOnHisFeetNeverTheFledTheCrawlingOrTheOutNoneLeftNobody()
        {
            (World world, Fighter fallen, List<Fighter> near, List<Fighter> red) = LegionHandOffField(1, 1.5, 2, 2.5, 3);
            fallen.State = "out";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[0]), "the nearest");
            near[0].Fled = true;
            near[1].Crawling = true;
            near[2].State = "out";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[3]), "past the fled, the crawling and the out");
            near[3].State = "down";
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[4]), "nor one lying down");
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen).Corner, Is.Not.EqualTo("blue"));
            foreach (Fighter man in red) if (!ReferenceEquals(man, fallen)) man.State = "out"; // js-for-of
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.Null, "his whole side gone: nobody to wake as");
        }

        /// <summary>:407 on legion()'s field (LegionHandOffField), its assertions the case's.</summary>
        [Test]
        public void TheHandOffOnLegionOfAManWhoBeganAsAnOrdinaryFighterTheNearestTheSameWayNeverHisLivingGeneral()
        {
            (World world, _, List<Fighter> near, _) = LegionHandOffField(1, 2, 4);
            Fighter general = Commander(world, "red");
            // (He plays the man 2 m east of the corner; his general stands half a metre from him, the next man 1 m off, the last 2 m.)
            Fighter played = near[1];
            StandAt(world, general, 42.5, 40);
            Assert.That(BattleGeneralFns.IsCommander(world, played), Is.False);
            played.State = "out";
            Fighter next = BattleGeneralFns.HandOffTarget(world, played);
            Assert.That(next != null && !ReferenceEquals(next, general) && next.Corner == "red", "an ordinary soldier, not the general");
            Assert.That(next, Is.SameAs(near[0]), "the nearest after the general");
            Assert.That(BattleGeneralFns.IsCommander(world, next), Is.False);
        }

        /// <summary>:421 on legion()'s field (LegionHandOffField), its assertions the case's.</summary>
        [Test]
        public void TheHandOffOnLegionAfterTheCommanderFellNeverTheAiSuccessorLeadingTheSideThoughHeStandsNearest()
        {
            (World world, Fighter fallen, List<Fighter> near, _) = LegionHandOffField(1, 2, 3);
            // The commander (the man played) fell and is demoted; the AI appointed the man nearest him as its general (ai.js keepGenerals).
            fallen.State = "out";
            BattleGeneralFns.Demote(world, "red");
            world.Generals = new OrderedMap<string, General>(jsObjectKeys: true) { ["red"] = new General { Id = near[0].Id, FellAt = null, FellWhere = null, Threat = null, Guards = new double[0] } };
            Assert.That(BattleGeneralFns.HandOffTarget(world, fallen), Is.SameAs(near[1]), "the nearest who is not the AI general");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void TheOrderBarBarredForAManOfASideBigEnoughForOrdersWhoIsNotItsGeneralNotForTheGeneralNorOutsideBattleMode()
        {
            World world = CustomWorld(20);
            Fighter general = Commander(world, "red");
            Fighter man = BattleGeneralFns.HandOffTarget(world, general);
            Assert.That(CommandFns.OrdersBarred(Ai, world, general), Is.False, "the general commands");
            Assert.That(CommandFns.OrdersBarred(Ai, world, man), Is.True, "an ordinary man of a big side is barred");
            man.State = "out";
            Assert.That(CommandFns.OrdersBarred(Ai, world, man), Is.False, "nor a man out of the fight (no bar at all)");
            World plain = CustomWorld(20, battleMode: false);
            Assert.That(CommandFns.OrdersBarred(Ai, plain, SideOf(plain, "red")[3]), Is.False, "outside Battle Mode anyone commands");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void ABattleModeBattleWhoseManPlayedIsKilledAndHandedOffAtAFixedStepReplaysBitForBit()
        {
            (BoutSetup setup, IBoutLevel level) = CustomBattle(20, seed: 5);
            World world = CreateSim(setup, level);
            ControlOrders orders = ControlFns.NewOrders();
            // (The death is the test's, at the same step in both runs: the hand-off is what is recorded.)
            const int KillAt = 40, WakeAt = 70;
            void Kill(World into, int steps)
            {
                if (steps == KillAt) Wounding.KnockOut(into, Commander(into, "red"), new SimEvent { Time = into.Time, Effects = new List<string>() }, "is struck down", "killed");
            }
            int general = (int)world.Commanders["red"].Value;
            int player = general;
            Fighter woke = null;
            for (int index = 0; index < 120; index += 1)
            {
                if (index == WakeAt)
                {
                    // (As main.js wakes him: the nearest of his side, and his orders begun afresh.)
                    woke = BattleGeneralFns.HandOffTarget(world, world.Fighters[general]);
                    player = (int)woke.Id;
                    orders = ControlFns.NewOrders();
                }
                SimStep.StepSim(Play, world, LevelCommand(player, index % 40 < 20 ? new List<string> { "w" } : new List<string> { "a" }), orders);
                Kill(world, index + 1);
            }
            Assert.That(woke != null && woke.Id != general && woke.Corner == "red");
            Assert.That(world.Fighters[general].State, Is.EqualTo("out"));
            Assert.That(world.Commanders["red"], Is.Null, "the fallen general demoted");
            Assert.That(world.Fighters[(int)woke.Id].Player, Is.EqualTo(true), "the man woken as is the one played");
            throw new NotPortedException("battlegeneral.test.js:494-498 the recording (createRecorder, hashEvery 20) and its replay with the kill (replayRecording onStep: parted [], the hash, the commanders)");
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void AnOrdinaryManOfBattleModeIsRefusedEveryOrderTheNewOriginalTooHisGeneralIsNot()
        {
            World world = CustomWorld(20);
            Fighter general = Commander(world, "red");
            Fighter man = BattleGeneralFns.HandOffTarget(world, general);
            foreach (string kind in new[] { "hold", "original" }) // js-for-of
            {
                Assert.That(CommandFns.GiveOrder(Ai, world, man, kind), Is.Null, kind + " refused");
                Assert.That(world.Commands == null || !world.Commands.ContainsKey("red"));
                Assert.That(man.Rally, Is.Null, "no gesture");
            }
            Assert.That(CommandFns.GiveOrder(Ai, world, general, "original"), Is.Not.Null);
            Assert.That(world.Commands["red"].Kind, Is.EqualTo("original"));
        }

        [Test, Ignore(WaitsOnCustomBattle)]
        public void ArmedForTheSidePlayedAWorldMadeForRedsPlayerIsNotArmedForBluesAndOneMadeForBlueIs()
        {
            World red = CustomWorld(20);
            Assert.That(BattleGeneralFns.ArmedFor(Ai, red, "red", 0), Is.True);
            int other = SideOf(red, "blue").FindIndex(fighter => fighter.Id != red.Commanders["blue"]);
            Assert.That(BattleGeneralFns.ArmedFor(Ai, red, "blue", other), Is.False, "blue led by its standard leader, not the man the player would take");
            (BoutSetup setup, IBoutLevel level) = CustomBattle(20);
            setup.General = new BoutGeneral { Corner = "blue", Index = 0 };
            World blue = CreateSim(setup, level);
            Assert.That(BattleGeneralFns.ArmedFor(Ai, blue, "blue", 0), Is.True);
            Assert.That(blue.Commanders["blue"], Is.EqualTo(SideOf(blue, "blue")[0].Id));
            Assert.That(BattleGeneralFns.ArmedFor(Ai, CustomWorld(20, battleMode: false), "blue", 0), Is.True, "outside Battle Mode there is nothing to arm");
        }
    }
}
