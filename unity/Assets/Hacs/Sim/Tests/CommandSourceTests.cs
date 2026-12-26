using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5s: test/command.test.js at 515af919, its 25 cases ported with their men, seeds, levels, orders, asserts and bounds, over C#'s own
    /// worlds (OrdersTool: tools/orders.js orderBattle, runOrders, towardEnemy; scenarios.js legionSides through Scenarios.LegionPending.cs):
    /// a side's orders end to end in the legion's ranks, Sekigahara's, the wokou raiders' and the Catalaunian Plains' arms. D47: each case's
    /// claim, held at the source's bounds; the C#'s steps are its own. The crescent's layout (:419) and the blocks (:456) are AiPortedTests'
    /// (C8a): 23 cases here, 25 with those.
    /// </summary>
    public class CommandSourceTests
    {
        /// <summary>The reason a case is skipped whose own assertion fails in the JS at 515af919, the C# failing it the same way (findings/b5s.md).</summary>
        private const string FailsInTheSource = "fails in the source at 515af919";

        private static CommandTable C => Ai.Command.Command;

        private static List<Fighter> Hearing(IEnumerable<Fighter> men) => men.Where(fighter => fighter.State == "up" && fighter.Panicked != true && fighter.Crawling != true).ToList();

        private static Command Give(World world, Fighter by, string kind, double[] dir = null, string group = "all") => CommandFns.GiveOrder(Ai, world, by, kind, dir, group);

        private static string Standing(World world, string corner, string group = "all") => CommandFns.StandingOrder(world, corner, group);

        [Test]
        public void OrdersAreForASideOfFourOrMoreNotAOneOnOneEveryBattleBeginsFree()
        {
            var duelEntries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = Levels.LegionSidesOf(Rng.Seeded(1), 1)["red"][0], Corner = "red" },
                new WorldEntry { Inputs = Levels.LegionSidesOf(Rng.Seeded(1), 1)["blue"][0], Corner = "blue" },
            };
            World duel = Engine.Sim.CreateWorld(T, duelEntries, WorldContent.Load(T).Given(new WorldOptions()));
            Assert.That(CommandFns.CanCommand(Ai, duel, duel.Fighters[0]), Is.False);
            (World world, Fighter player, _) = Legion();
            Assert.That(CommandFns.CanCommand(Ai, world, player), Is.True);
            Assert.That(Standing(world, "red"), Is.EqualTo("free"));
            Assert.That(C.MinSide, Is.EqualTo(4));
        }

        /// <summary>The spread (m, rms) of each man's displacement since `from` about their mean displacement, and that mean ([x, z]).</summary>
        private static (double[] Middle, double Spread) Displacement(List<Fighter> men, Dictionary<Fighter, double[]> from)
        {
            List<double[]> moved = men.Where(from.ContainsKey).Select(fighter => new[] { At(fighter)[0] - from[fighter][0], At(fighter)[1] - from[fighter][1] }).ToList();
            double[] middle = { Mean(moved.Select(move => move[0])), Mean(moved.Select(move => move[1])) };
            double spread = Math.Sqrt(Mean(moved.Select(move => Math.Pow(move[0] - middle[0], 2) + Math.Pow(move[1] - middle[1], 2))));
            return (middle, spread);
        }

        /// <summary>(On foot: the horse are not marched.)</summary>
        private static Dictionary<Fighter, double[]> PlacesNow(List<Fighter> men) => Hearing(men).Where(fighter => fighter.Mount == null).ToDictionary(fighter => fighter, At);

        [Test]
        public void ToMeWithAFormationItComesToHimWholeAndFollowsHimAsHeGoesEveryManMovedAlike()
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            Give(world, player, "rally");
            Assert.That(Standing(world, "red"), Is.EqualTo("rally"));
            Assert.That(world.Commands["red"].Offset, Is.Not.Null, "a march, not rings");
            RunOrders(world, player, 2);
            Dictionary<Fighter, double[]> from = PlacesNow(men);
            double[] playerFrom = At(player);
            // He walks off across the field (+z); the ranks come after him.
            WalkPlayer(world, player, -Math.PI / 2, 6);
            (double[] middle, double spread) = Displacement(Hearing(men), from);
            double walked = Apart(At(player), playerFrom);
            Assert.That(middle[1] > walked * 0.5, "the ranks followed: " + middle[1] + " m (he walked " + walked + ")");
            Assert.That(spread < 0.5, "the shape kept: each man's displacement within " + spread + " m of the rest");
            // The formation's own anchor went with them (taken back, they stand where they are).
            Assert.That(Math.Abs(world.Formations["red"].Anchor[1] - world.Commands["red"].Anchor[1] - world.Commands["red"].Offset[1]) < 1e-9);
        }

        [Test]
        public void ToMeFromAfarTheFormationIsBroughtUpToHimItsNearestManAFewStepsOff()
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            // He walks away behind his ranks first (red faces +x), then calls them.
            WalkPlayer(world, player, Math.PI, 12);
            double before = Hearing(men).Select(fighter => Apart(At(fighter), At(player))).Aggregate(double.PositiveInfinity, Js.Min);
            Give(world, player, "rally");
            RunOrders(world, player, 10);
            double nearest = Hearing(men).Select(fighter => Apart(At(fighter), At(player))).Aggregate(double.PositiveInfinity, Js.Min);
            Assert.That(before > 5 && nearest < C.March.Near + 1.5, "nearest man " + before + " -> " + nearest + " m");
        }

        [Test]
        public void OnTheMarchEveryManWalksUprightNoneSinksToTheGround()
        {
            // (Moved by the fight's footwork under the walk's pose, men's feet dragged and they went down with nothing touching them, their state still "up".)
            (World world, Fighter player, List<Fighter> men) = OrderBattle("legion", 1);
            Give(world, player, "advance");
            var low = new List<string>();
            int marching = 0;
            for (int second = 1; second <= 6; second++)
            {
                RunOrders(world, player, 1);
                foreach (Fighter fighter in Hearing(men))
                {
                    // (no horseman: in the saddle, or getting down from it, his knees bent as he lands, he is not on the march)
                    if (fighter.Mount != null || world.Events.Exists(e => e.Kind == "unhorsed" && e.Fighter == fighter.Id && world.Time - e.Time < 2) || !(fighter.WalkSpeed > 0) || fighter.State != "up") continue;
                    marching++;
                    double foot = Js.Min(fighter.X[P.LFoot * 3 + 1], fighter.X[P.RFoot * 3 + 1]);
                    if (fighter.X[P.Head * 3 + 1] - foot < 0.7 * fighter.Body.HeightM) low.Add(fighter.Id + " at " + second + " s");
                }
            }
            Assert.That(marching, Is.GreaterThan(60), "men marching at ease");
            Assert.That(low, Is.Empty, string.Join(", ", low));
        }

        /// <summary>On the march at ease no two men go alike: not in step, not in line, each at his own changing pace; and the march goes at the order's.</summary>
        [Test]
        public void OnTheMarchNoTwoMenAreInStepOrInLineAndThePaceIsTheOrders()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("legion", 1);
            Command command = Give(world, player, "advance");
            RunOrders(world, player, 3);
            double[] from = (double[])command.Offset.Clone(), way = (double[])command.Heading.Clone();
            var feet = new Dictionary<Fighter, List<double>>();
            var paces = new Dictionary<Fighter, List<double>>();
            var aside = new Dictionary<Fighter, List<double>>();
            var turned = new List<double>();
            const int times = 40;
            for (int k = 0; k < times; k++)
            {
                RunOrders(world, player, 0.1);
                foreach (Fighter man in Hearing(men))
                {
                    if (man.State != "up" || !(man.WalkSpeed > 0)) continue;
                    double Along(int p) => man.X[p * 3] * way[0] + man.X[p * 3 + 2] * way[1];
                    if (!feet.ContainsKey(man)) { feet[man] = new List<double>(); paces[man] = new List<double>(); aside[man] = new List<double>(); }
                    feet[man].Add(Along(P.LFoot) - Along(P.RFoot));
                    paces[man].Add(man.WalkSpeed.Value);
                    aside[man].Add(man.X[P.Pelvis * 3 + 2] * way[0] - man.X[P.Pelvis * 3] * way[1]);
                    turned.Add(System.Math.Abs(JsMath.Sin(man.Yaw + System.Math.Atan2(way[1], way[0]))));
                    Assert.That(man.X[P.Head * 3 + 1] - Js.Min(man.X[P.LFoot * 3 + 1], man.X[P.RFoot * 3 + 1]), Is.GreaterThan(0.7 * man.Body.HeightM), "man " + man.Id + " has sunk");
                }
            }
            List<Fighter> whole = feet.Keys.Where(man => feet[man].Count == times).ToList();
            Assert.That(whole.Count, Is.GreaterThan(8), "men marching all the while");
            int same = 0, pairs = 0;
            for (int i = 0; i < whole.Count; i++)
                for (int j = 0; j < i; j++, pairs++)
                {
                    double ab = 0, aa = 0, bb = 0;
                    for (int k = 0; k < times; k++) { double a = feet[whole[i]][k], b = feet[whole[j]][k]; ab += a * b; aa += a * a; bb += b * b; }
                    if (ab > 0.95 * System.Math.Sqrt(aa * bb)) same++;
                }
            Assert.That(same, Is.LessThan(pairs * 0.1), "pairs of men in step, of " + pairs);
            Assert.That(whole.Count(man => paces[man].Max() - paces[man].Min() > 0.05), Is.GreaterThan(whole.Count / 2), "men whose pace changes");
            Assert.That(whole.Select(man => paces[man].Average()).Max() - whole.Select(man => paces[man].Average()).Min(), Is.GreaterThan(0.05), "the men's own paces");
            Assert.That(whole.Count(man => aside[man].Max() - aside[man].Min() > 0.05), Is.GreaterThan(whole.Count / 2), "men who drift in their file");
            Assert.That(turned.Average(), Is.InRange(0.01, 0.15), "a few degrees off the way");
            double gone = Apart(command.Offset, from) / (times * 0.1);
            Assert.That(gone, Is.InRange(0.6, C.March.Advance + 0.05), "the march's pace, m/s");
        }

        [Test]
        public void AdvanceTheFormationWalksTowardTheEnemyAsOneBodyThenChargesHome()
        {
            // (The level's own legion, its lines some 40 m apart: room for a long walk before the charge.)
            (World world, Fighter player, List<Fighter> men) = OrderBattle("legion", 1);
            Command command = Give(world, player, "advance");
            Assert.That(Standing(world, "red"), Is.EqualTo("advance"));
            RunOrders(world, player, 3);
            Dictionary<Fighter, double[]> from = PlacesNow(men);
            double[] offset = (double[])command.Offset.Clone();
            RunOrders(world, player, 5);
            Assert.That(Standing(world, "red"), Is.EqualTo("advance"));
            (double[] middle, double spread) = Displacement(Hearing(men), from);
            double[] way = TowardEnemy(world, player);
            double along = middle[0] * way[0] + middle[1] * way[1];
            // At the march's walk, or (dressing on the slowest) as fast as men in armour step facing the enemy.
            Assert.That(along / 5 > 0.6 && along / 5 <= C.March.Advance + 0.05, "at a steady walk: " + along / 5 + " m/s");
            Assert.That(Apart(middle, new[] { command.Offset[0] - offset[0], command.Offset[1] - offset[1] }) < 0.6, "with the offset: " + middle[0] + ", " + middle[1] + " against " + (command.Offset[0] - offset[0]));
            // (Held to 0.4 m once: 29 of the 34 are struck by the Han's bolts in these eight seconds, and since plate turns a bolt by its slope and no longer three times in four by chance,
            // more of them check and fall a step behind.)
            Assert.That(spread < 1, "the shape kept: " + spread + " m");
            // Near the enemy (Sekigahara's lines start some 25 m apart) the advance becomes a charge that way.
            (World nearWorld, Fighter nearPlayer, List<Fighter> nearMen) = OrderBattle("sekigahara", 1);
            Command given = Give(nearWorld, nearPlayer, "advance");
            Command charged = null;
            for (double t = 0; t < 12 && charged == null; t += 0.5)
            {
                RunOrders(nearWorld, nearPlayer, 0.5);
                if (Standing(nearWorld, "red") == "charge") charged = nearWorld.Commands["red"];
            }
            Assert.That(charged, Is.Not.Null, "it became a charge");
            Assert.That(charged.FromAdvance, Is.EqualTo(given.Serial));
            List<Fighter> foes = nearWorld.Fighters.FindAll(fighter => fighter.Corner == "blue" && fighter.State == "up" && fighter.Mount == null);
            double gap = Hearing(nearMen).Where(fighter => fighter.Mount == null)
                .Select(fighter => foes.Select(foe => Apart(At(foe), At(fighter))).Aggregate(double.PositiveInfinity, Js.Min)).Aggregate(double.PositiveInfinity, Js.Min);
            Assert.That(gap < C.March.ChargeAt + 3, "charged from " + gap + " m");
            Assert.That(charged.Dir[0] * TowardEnemy(nearWorld, nearPlayer)[0] > 0.8, "at the enemy");
        }

        /// <summary>
        /// The owner's word (2026-11-28, src/command.js): falling back is slower than going forward. The source's own reasons beside it, "well under half the advance" and "still facing them", held it to
        /// under half the advance and every face to an enemy 17 m off. The lead decided on 12-25 (told the owner; CommandFns.TheyTurnAndWalk is the switch back): with the enemy near they step back facing
        /// him, clear of him they turn round and walk, for at that pace nobody ever came away from men who follow at a walk. In one body either way.
        /// </summary>
        [TestCase(6.0, true)]
        [TestCase(17.0, false)]
        public void FallBackTheFormationGoesBackAsOneBodySlowerThanItAdvancesFacingTheEnemyWhereHeIsNear(double enemy, bool near)
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            // (The enemy stand where they are, so many m before the front.)
            List<Fighter> foes = world.Fighters.FindAll(fighter => fighter.Corner == "blue");
            double front = men.Max(fighter => At(fighter)[0]), theirs = foes.Min(fighter => At(fighter)[0]);
            foreach (Fighter foe in foes) Engine.Sim.PlaceFighter(foe, At(foe)[0] - theirs + front + enemy, At(foe)[1]);
            var stand = new OrderedSet<double> { player.Id };
            foreach (Fighter foe in foes) stand.Add(foe.Id);
            void Run(double seconds) => Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, stand);
                foreach (Fighter still in current.Fighters) if (stand.Contains(still.Id)) { still.Move = 0; still.Strafe = 0; }
            });
            Command command = Give(world, player, "fallback");
            Run(2);
            Dictionary<Fighter, double[]> from = PlacesNow(men);
            Run(5);
            (double[] middle, double spread) = Displacement(Hearing(men), from);
            double[] way = command.Heading;
            double back = -(middle[0] * way[0] + middle[1] * way[1]) / 5;
            Assert.That(back, Is.GreaterThan(0.2), "it goes back (m/s)");
            Assert.That(back, Is.LessThan(C.March.Advance * (near ? 0.8 : 1)), "slower than the advance (m/s)");
            Assert.That(spread < 0.4, "the shape kept: " + spread + " m");
            Assert.That(Standing(world, "red"), Is.EqualTo("fallback"));
            if (!near) return;
            // Still facing them: each man's facing within a right angle of the way to the enemy.
            List<Fighter> facing = Hearing(men).FindAll(fighter => Math.Cos(fighter.Yaw) * way[0] - Math.Sin(fighter.Yaw) * way[1] > 0);
            Assert.That(facing.Count >= Hearing(men).Count - 2, facing.Count + " of " + Hearing(men).Count + " facing the enemy");
        }

        [Test]
        public void FallBackAtTheFieldsEdgeStopsWhoCanGoNoFurtherAndOnlyHim()
        {
            // The raiders of the wokou level stand near the end of their floor. (Unity's own, 12-25: the source halted all of them where one man's way was shut.)
            (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
            Command command = Give(world, player, "fallback");
            double[] Place(Fighter man) => CommandFns.PlaceFor(Ai, world, OrderGiven.Of(command), man);
            double first = double.NaN, firstGone = 0;
            for (int second = 0; second < 60 && world.Refused == null; second++)
            {
                player.Player = true;
                RunOrders(world, player, 1);
                if (double.IsNaN(first) && command.Stopped != null) { first = world.Time; firstGone = Math.Sqrt(command.Offset[0] * command.Offset[0] + command.Offset[1] * command.Offset[1]); }
            }
            double gone = Math.Sqrt(command.Offset[0] * command.Offset[0] + command.Offset[1] * command.Offset[1]);
            TestContext.Out.WriteLine("edge: the first stops at " + first.ToString("0.0") + " s, " + firstGone.ToString("0.00") + " m back; the last at " + world.Time.ToString("0.0") + " s, " + gone.ToString("0.00") + " m back; "
                + (command.Stopped?.Count ?? 0) + " of " + men.Count + " stopped, told: " + (world.Refused?.Why ?? "nothing"));
            Assert.That(gone, Is.GreaterThan(firstGone + 0.3), "the others went on");
            Assert.That(world.Refused?.Why, Is.EqualTo("noRoom"), "told when nobody can go further");
            double edge = world.Arena.HalfX - C.March.Edge;
            List<double[]> places = Hearing(men).ConvertAll(Place);
            foreach (double[] place in places) Assert.That(Math.Abs(place[0]), Is.LessThanOrEqualTo(edge + C.March.Look));
            // Another order: nobody's place lies off the field.
            Command advance = Give(world, player, "advance");
            foreach (Fighter man in Hearing(men)) Assert.That(Math.Abs(CommandFns.PlaceFor(Ai, world, OrderGiven.Of(advance), man)[0]), Is.LessThanOrEqualTo(edge + C.March.Look));
        }

        [Test]
        public void TheMarchByArmsAdvanceToTheShotLeavesTheFootFreeTheHorseAreNotWalkedFreeTakesItBack()
        {
            (World world, Fighter player, _) = OrderBattle("catalaunian", 1);
            Assert.That(Give(world, player, "advance", group: "horse"), Is.Null);
            Give(world, player, "advance", group: "shot");
            Assert.That(Standing(world, "red", "shot"), Is.EqualTo("advance"));
            Assert.That(Standing(world, "red", "foot"), Is.EqualTo("free"));
            // An order to the shot does not move the foot's ranks.
            Assert.That(world.GroupCommands["red"].Shot.Anchor, Is.Null);
            Give(world, player, "free");
            Assert.That(Standing(world, "red", "shot"), Is.EqualTo("free"));
        }

        [Test]
        public void ToMeInALooseCrowdNoDrillTheRaidersGatherRoundTheirMan()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
            Give(world, player, "rally");
            RunOrders(world, player, 6);
            List<double> after = Hearing(men).ConvertAll(fighter => Apart(At(fighter), At(player)));
            Assert.That(Mean(after) < 4, "mean " + Mean(after) + " m");
        }

        [Test]
        public void ChargeHisMenGoTheWayHeGaveFarFurtherThanTheyWouldHave()
        {
            var ordered = Legion();
            var free = Legion();
            double[] way = TowardEnemy(ordered.World, ordered.Player);
            var starts = new Dictionary<Fighter, double[]>();
            foreach (Fighter fighter in ordered.Men.Concat(free.Men)) starts[fighter] = At(fighter); // js-for-of
            double Along(List<Fighter> men) => Mean(men.Select(fighter => (At(fighter)[0] - starts[fighter][0]) * way[0] + (At(fighter)[1] - starts[fighter][1]) * way[1]));
            Give(ordered.World, ordered.Player, "charge", way);
            RunOrders(ordered.World, ordered.Player, 6);
            RunOrders(free.World, free.Player, 6);
            Assert.That(Along(ordered.Men) > Along(free.Men) + 4, "charged " + Along(ordered.Men) + " m, free " + Along(free.Men) + " m");
            // Each goes for a man in that way.
            foreach (Fighter fighter in Hearing(ordered.Men)) // js-for-of
            {
                if (fighter.Order?.Target == null) continue;
                Fighter target = ordered.World.Fighters[(int)fighter.Order.Target.Value];
                double[] offset = { At(target)[0] - ordered.World.Commands["red"].At[0], At(target)[1] - ordered.World.Commands["red"].At[1] };
                Assert.That(offset[0] * way[0] + offset[1] * way[1] > -C.Charge.Behind, "his man is ahead, the way given");
            }
        }

        [Test]
        public void ChargeWithNobodyInTheWayEachHaltsWhereHeGotToAndHoldsThere()
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            // Away from the enemy altogether.
            double[] way = TowardEnemy(world, player);
            Give(world, player, "charge", new[] { -way[0], -way[1] });
            RunOrders(world, player, 1);
            List<Fighter> halted = Hearing(men).FindAll(fighter => fighter.Order?.Halted == true);
            Assert.That(halted.Count >= men.Count - 1, halted.Count + " of " + men.Count + " halted");
            Dictionary<Fighter, double[]> starts = halted.ToDictionary(fighter => fighter, At);
            RunOrders(world, player, 3);
            double moved = Mean(halted.Select(fighter => Apart(At(fighter), starts[fighter])));
            Assert.That(moved < 0.6, "held: " + moved + " m");
        }

        [Test]
        public void HoldTheFormationStopsWhereItIsAndHisMenStandInTheirRanksLooseMenStandOnTheirGround()
        {
            var ranks = Legion();
            Give(ranks.World, ranks.Player, "hold");
            double[] anchor = (double[])ranks.World.Formations["red"].Anchor.Clone();
            RunOrders(ranks.World, ranks.Player, 6);
            Assert.That(Apart(anchor, ranks.World.Formations["red"].Anchor) < 1e-9, "the anchor held");
            foreach (Fighter fighter in Hearing(ranks.Men)) // js-for-of
            {
                Assert.That(fighter.Order.Ranks, Is.True);
                // In his place (closed up in the testudo as the ranks are).
                double off = Apart(At(fighter), FormationFns.SlotAt(ranks.World.Formations["red"], fighter.Slot));
                Assert.That(off < 1, "in his place: " + off + " m");
            }
            var loose = OrderBattle("wokou", 2);
            Give(loose.World, loose.Player, "hold");
            Dictionary<Fighter, double[]> starts = loose.Men.ToDictionary(fighter => fighter, At);
            RunOrders(loose.World, loose.Player, 4);
            double moved = Mean(Hearing(loose.Men).Select(fighter => Apart(At(fighter), starts[fighter])));
            Assert.That(moved < 0.5, "held their ground: " + moved + " m");
        }

        [Test]
        public void FreeTheOrderTakenBackTheSideGoesItsOwnWayAgainBackToTheRanks()
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            // Drawn up in a wedge, out of their ranks.
            Give(world, player, "wedge", TowardEnemy(world, player));
            RunOrders(world, player, 5);
            Formation formation = world.Formations["red"];
            double FromSlots() => Mean(Hearing(men).Select(fighter => Apart(At(fighter), FormationFns.SlotAt(formation, fighter.Slot))));
            double rallied = FromSlots();
            Give(world, player, "free");
            Assert.That(Standing(world, "red"), Is.EqualTo("free"));
            Assert.That(men.All(fighter => !CommandFns.OrderKeepsPlace(Ai, world, fighter)));
            RunOrders(world, player, 5);
            Assert.That(FromSlots() < rallied * 0.5, "back toward their places: " + rallied + " -> " + FromSlots() + " m");
        }

        [Test]
        public void ABrokenCrawlingOrFledManHearsNoOrderTheOrderLapsesWithItsGiverOut()
        {
            (World world, Fighter player, List<Fighter> men) = Legion();
            Give(world, player, "rally");
            Fighter broken = men[0], crawling = men[1], fled = men[2], steady = men[3];
            broken.Panicked = true;
            crawling.Crawling = true;
            fled.Fled = true;
            Fighter foe = world.Fighters.Find(fighter => fighter.Corner == "blue");
            var style = new StyleSpec { Attacks = new OrderedMap<string, double>() };
            foreach (Fighter fighter in new[] { broken, crawling, fled }) // js-for-of
            {
                Assert.That(CommandFns.ObeyOrder(Ai, world, fighter, foe, style, 1.0 / 60), Is.Null);
                Assert.That(CommandFns.OrderKeepsPlace(Ai, world, fighter), Is.False);
            }
            Assert.That(CommandFns.ObeyOrder(Ai, world, steady, foe, style, 1.0 / 60), Is.EqualTo("obeyed"));
            player.State = "out";
            CommandFns.KeepOrders(Ai, world);
            Assert.That(Standing(world, "red"), Is.EqualTo("free"));
        }

        // Arms (command.js COMMAND_GROUPS): the foot, the shot and the horse ordered apart.
        [Test]
        public void ArmsAnOrderToTheShotLeavesTheFootFreeAnOrderToAllTakesBackEveryArms()
        {
            (World world, Fighter player, _) = OrderBattle("catalaunian", 1);
            Assert.That(CommandFns.GroupsFor(Ai, world, player), Is.EqualTo(new List<string> { "all", "foot", "shot", "horse" }));
            Give(world, player, "hold", group: "shot");
            Assert.That(Standing(world, "red", "shot"), Is.EqualTo("hold"));
            Assert.That(Standing(world, "red", "foot"), Is.EqualTo("free"));
            Fighter shooter = world.Fighters.Find(fighter => fighter.Corner == "red" && !ReferenceEquals(fighter, player) && CommandFns.GroupOf(fighter) == "shot");
            Fighter footman = world.Fighters.Find(fighter => fighter.Corner == "red" && !ReferenceEquals(fighter, player) && CommandFns.GroupOf(fighter) == "foot");
            // (A shooter held in his rank keeps it: orderKeepsPlace is false for him too. What tells is whether the order reached him.)
            CommandFns.OrderKeepsPlace(Ai, world, shooter);
            CommandFns.OrderKeepsPlace(Ai, world, footman);
            Assert.That(shooter.Order?.Serial, Is.EqualTo(world.GroupCommands["red"].Shot.Serial));
            Assert.That(footman.Order, Is.Null);
            // The horse take only what a rider can be told.
            Assert.That(Give(world, player, "rally", group: "horse"), Is.Null);
            Give(world, player, "charge");
            Assert.That(Standing(world, "red", "shot"), Is.EqualTo("charge"));
            // (assert.deepEqual(world.groupCommands.red, {}): no arm's order, and no key)
            GroupCommand arms = world.GroupCommands["red"];
            Assert.That(arms.Foot == null && arms.Shot == null && arms.Horse == null, Is.True);
            Assert.That(((IJsKeyLogged)arms).KeyLog.Count, Is.EqualTo(0));
        }

        [Test]
        public void ArmsTheHorseHeldByHisOrderStayOnTheirWingPastTheTimeItWouldHaveGoneChargeLetsThemGo()
        {
            (World world, Fighter player, _) = OrderBattle("catalaunian", 1);
            Give(world, player, "hold", group: "horse");
            world.Wings.By = 0;
            RunOrders(world, player, 1);
            List<Fighter> riders = world.Fighters.FindAll(fighter => fighter.Corner == "red" && fighter.Mount != null && fighter.State == "up");
            Assert.That(riders.Count > 0 && riders.All(fighter => fighter.Wing?.Held == true), "all held");
            Give(world, player, "charge", group: "horse");
            Assert.That(riders.All(fighter => !fighter.Wing.Held), "all let go");
        }

        [Test, Ignore(FailsInTheSource + " (node --test test/command.test.js: '5 a side: 2.45 m from the middle (nearest man 0.85)'; the C# 2.4538, 0.8545)")]
        public void TheGeneralPlayedStandsInTheMiddleOfHisArmHoweverManyHisSide()
        {
            foreach (int count in new[] { 5, 20, 60 }) // js-for-of
            {
                CastSides sides = Levels.LegionSidesOf(Rng.Seeded(2), count);
                ScenarioLevel level = SourceLevel("legion");
                var entries = new List<WorldEntry>();
                foreach (BodyInputs inputs in sides["red"]) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" }); // js-for-of (map)
                foreach (BodyInputs inputs in sides["blue"]) entries.Add(new WorldEntry { Inputs = inputs, Corner = "blue" }); // js-for-of (map)
                World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions
                {
                    Seed = 2,
                    Arena = Levels.ArenaOf(level),
                    Formation = LevelWorld.FormationOf(level.Formation, "legion")?.Orders,
                    General = new WorldGeneral { Corner = "red", Index = 0 },
                }));
                List<Fighter> red = world.Fighters.FindAll(fighter => fighter.Corner == "red");
                Fighter me = red[0];
                List<Fighter> arm = red.FindAll(fighter => (fighter.Mount != null) == (me.Mount != null));
                double[] middle = { Mean(arm.Select(fighter => At(fighter)[0])), Mean(arm.Select(fighter => At(fighter)[1])) };
                double nearest = arm.Select(fighter => Apart(At(fighter), middle)).Aggregate(double.PositiveInfinity, Js.Min);
                Assert.That(Apart(At(me), middle) <= nearest + 1e-6, count + " a side: " + Apart(At(me), middle) + " m from the middle (nearest man " + nearest + ")");
            }
        }

        [Test]
        public void LineWedgeSquareHisMenDrawnUpInTheShapeWhereHeStandsEachInHisPlaceShoulderToShoulder()
        {
            CommandShape shape0 = CommandFns.ShapeRoom(Ai, T.Config.Spacing.Foot);
            foreach (string shape in Ai.Command.OrderShapes) // js-for-of
            {
                (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
                Command command = Give(world, player, shape, TowardEnemy(world, player));
                Assert.That(Standing(world, "red"), Is.EqualTo(shape));
                RunOrders(world, player, 8);
                List<Fighter> placed = Hearing(men).FindAll(fighter => PlaceOf(command, fighter) != null);
                Assert.That(placed.Count >= men.Count - 3, shape + ": " + placed.Count + " placed of " + men.Count);
                List<double> off = placed.ConvertAll(fighter => Apart(At(fighter), PlaceOf(command, fighter)));
                Assert.That(Mean(off) < 0.5, shape + ": " + Mean(off) + " m off their places");
                // Close order: the room a man keeps out of the ranks is not kept (each a file's room from the next, not ~2 m). (The
                // median man: the wokou's arrows may already have left a hole or two in the ranks, whose neighbours stand further off.)
                List<double> nearest = placed.ConvertAll(fighter => placed.Where(other => !ReferenceEquals(other, fighter)).Select(other => Apart(At(fighter), At(other))).Aggregate(double.PositiveInfinity, Js.Min));
                Js.StableSort(nearest, (a, b) => a - b);
                double median = nearest[nearest.Count / 2];
                // (The Original order's places are the side's own start, spaced as its battle drew it up: their own spacing is the bound.)
                List<double[]> ownPlaces = placed.ConvertAll(fighter => PlaceOf(command, fighter));
                List<double> placeGaps = ownPlaces.ConvertAll(place => ownPlaces.Where(other => !ReferenceEquals(other, place)).Select(other => Apart(place, other)).Aggregate(double.PositiveInfinity, Js.Min));
                Js.StableSort(placeGaps, (a, b) => a - b);
                double close = shape == "original" ? Js.Max(shape0.File, placeGaps[placeGaps.Count / 2]) : shape0.File;
                Assert.That(median < close * 1.25, shape + ": nearest comrade " + median + " m");
                Assert.That(placed.All(fighter => CommandFns.OrderKeepsPlace(Ai, world, fighter)));
            }
        }

        /// <summary>`command.places[fighter.id]`: his place, or null (undefined).</summary>
        private static double[] PlaceOf(Command command, Fighter fighter) =>
            command.Places != null && command.Places.TryGetValue(Js.NumberToString(fighter.Id), out double[] place) ? place : null;

        /// <summary>`Object.values(places)`: the places in the map's key order.</summary>
        private static List<double[]> ValuesOf(OrderedMap<string, double[]> places)
        {
            var values = new List<double[]>();
            foreach (KeyValuePair<string, double[]> entry in places) values.Add(entry.Value); // js-for-of (Object.values)
            return values;
        }

        [Test]
        public void TheShapesALineWithHimInItsFrontRankAWedgeWithItsPointBeforeHimASquareRoundHim()
        {
            (World world, Fighter player, _) = OrderBattle("wokou", 2);
            double[] toward = TowardEnemy(world, player);
            double[] way = { toward[0] / JsMath.Hypot(toward[0], toward[1]), toward[1] / JsMath.Hypot(toward[0], toward[1]) };
            double Ahead(double[] place) => (place[0] - At(player)[0]) * way[0] + (place[1] - At(player)[1]) * way[1];
            List<double[]> PlacesOf(string shape) => ValuesOf(Give(world, player, shape, way).Places);
            List<double[]> line = PlacesOf("line");
            Assert.That(line.All(place => Ahead(place) < 0.05) && line.Count(place => Math.Abs(Ahead(place)) < 0.05) >= line.Count / 4.0);
            List<double[]> wedge = PlacesOf("wedge");
            Assert.That(wedge.Select(Ahead).Aggregate(double.NegativeInfinity, Js.Max) > 1);
            List<double[]> square = PlacesOf("square");
            double[] middle = { Mean(square.Select(place => place[0])), Mean(square.Select(place => place[1])) };
            Assert.That(Apart(middle, At(player)) < 1, "the square round him (" + Apart(middle, At(player)) + " m off)");
        }

        /// <summary>command.test.js 'Hold fire': a samurai and five archers against five samurai (or five archers), 28 m apart, seed 4.</summary>
        private static World Bows(string blue)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["samurai"]), Corner = "red" } };
            for (int i = 0; i < 5; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["archerYumi"]), Corner = "red" });
            for (int i = 0; i < 5; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[blue]), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 40, HalfZ = 40 } }));
            Fighter player = world.Fighters[0];
            player.Player = true;
            for (int index = 0; index < world.Fighters.Count; index++)
            {
                Fighter fighter = world.Fighters[index];
                fighter.Root[0] = fighter.Corner == "red" ? -14 : 14;
                fighter.Root[1] = (index % 6) * 1.5 - 4;
            }
            return world;
        }

        /// <summary>:340 shots(hold) by man: each of red's bowmen's stats.thrown after 8 s of the bows world, Hold fire given or not.</summary>
        private static double[] ThrownByMan(bool hold)
        {
            World world = Bows("samurai");
            Fighter player = world.Fighters[0];
            CommandFns.GiveFireOrder(Ai, world, player, hold);
            Assert.That(CommandFns.HoldingFire(world, "red"), Is.EqualTo(hold));
            var players = new OrderedSet<double> { player.Id };
            Engine.Sim.Advance(world, 8, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, players));
            return world.Fighters.Where(fighter => fighter.Corner == "red" && !ReferenceEquals(fighter, player)).Select(fighter => fighter.Stats.Thrown).ToArray();
        }

        [Test, Ignore(FailsInTheSource + " (node --test test/command.test.js: 'Hold fire': shots(true) is 5, not 0: red's bowmen threw 0, 1, 3, 1, 0, each"
            + " holdFire true; shots(false) 6, 7, 6, 6, 3. What the C# keeps to is HoldFireHisBowsLooseFarFewerThanAtWill)")]
        public void HoldFireHisBowsLooseNothingTillFireAtWill()
        {
            double Shots(bool hold)
            {
                double sum = 0;
                foreach (double thrown in ThrownByMan(hold)) sum = sum + thrown; // js-for-of (reduce)
                return sum;
            }
            Assert.That(Shots(true), Is.EqualTo(0));
            Assert.That(Shots(false) > 5);
        }

        /// <summary>Not the source's: :340's run fails in the JS (above), and who looses how many goes with every change to a man's pace, so only the order's effect is held to.</summary>
        [Test]
        public void HoldFireHisBowsLooseFarFewerThanAtWill()
        {
            double held = ThrownByMan(true).Sum(), free = ThrownByMan(false).Sum();
            Assert.That(free, Is.GreaterThan(5), "Fire at will: they shoot");
            // (12-24: 11 held against 22 at will, 7 against 27 before the draw came back to the ear: a longer draw, fewer shafts in the 8 s.)
            Assert.That(held, Is.LessThanOrEqualTo(free / 2), "Hold fire given: a man pressed close still strikes, but few are loosed");
        }

        [Test]
        public void TheFightsFirstSecondsNobodyButTheManPlayedLoosesHoldFireGivenOrNotThenTheBowsGo()
        {
            World world = Bows("archerYumi");
            Fighter player = world.Fighters[0];
            double Loosed()
            {
                double sum = 0;
                foreach (Fighter fighter in world.Fighters) if (!ReferenceEquals(fighter, player)) sum = sum + fighter.Stats.Thrown; // js-for-of (reduce)
                return sum;
            }
            var players = new OrderedSet<double> { player.Id };
            Engine.Sim.Advance(world, T.Config.World.OpeningHold - 0.05, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, players));
            Assert.That(Loosed(), Is.EqualTo(0));
            Engine.Sim.Advance(world, 6, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, players));
            Assert.That(Loosed() > 5);
        }

        [Test]
        public void OriginalAfterAWedgeTheMenHeadBackToThePlacesTheyBeganInHalvingTheirDistanceToThemWithin6S()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
            // The layout the world began with is recorded, one starting offset per man of each side.
            Assert.That(world.StartPlaces["red"].Count, Is.EqualTo(world.Fighters.Count(fighter => fighter.Corner == "red")));
            Dictionary<double, double[]> start = world.Fighters.ToDictionary(fighter => (double)fighter.Id, At);
            double[] way = TowardEnemy(world, player);
            Give(world, player, "wedge", way);
            RunOrders(world, player, 8);
            Command command = Give(world, player, "original", way);
            Assert.That(Standing(world, "red"), Is.EqualTo("original"));
            List<Fighter> placed = Hearing(men).FindAll(fighter => PlaceOf(command, fighter) != null);
            Assert.That(placed.Count >= men.Count - 3, placed.Count + " placed of " + men.Count);
            // He stands in his own starting place, and the others stand about him as they did: the same spacing as at the start.
            double Spacing(Fighter a, Fighter b) => Apart(PlaceOf(command, a), PlaceOf(command, b)) - Apart(start[a.Id], start[b.Id]);
            Assert.That(placed.All(fighter => Math.Abs(Spacing(fighter, placed[0])) < 1e-6), "the starting layout, only moved and turned");
            double Off() => Mean(placed.Select(fighter => Apart(At(fighter), PlaceOf(command, fighter))));
            double before = Off();
            RunOrders(world, player, 6);
            Assert.That(Off() < before * 0.5, "back toward their starting places: " + before + " -> " + Off() + " m");
        }

        [Test]
        public void OriginalGivenToAnArmOnlyThatArmGoesTheRallyGestureComesWithItInBattleModeOnly()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
            Assert.That(CommandFns.OrdersFor(Ai, world, "red").Any(entry => entry.Kind == "original"));
            // Every other man of the shot (kept: groupOf reads it back), the rest of the foot.
            for (int index = 0; index < men.Count; index++) men[index].CommandArm = index % 2 != 0 ? "shot" : "foot";
            Command command = Give(world, player, "original", group: "shot");
            // (A set battle's world here, not Battle Mode: the order goes, the gesture is Battle Mode's alone, rally.test.js.)
            Assert.That(command, Is.Not.Null, "given");
            Assert.That(player.Rally != null, Is.EqualTo(world.BattleMode == true), "the weapon raised only in Battle Mode");
            foreach (Fighter fighter in men) Assert.That(PlaceOf(command, fighter) != null, Is.EqualTo(fighter.CommandArm == "shot" && fighter.Mount == null), "fighter " + fighter.Id + " (" + fighter.CommandArm + ")"); // js-for-of
            Assert.That(Standing(world, "red", "foot"), Is.EqualTo("free"), "the foot not told");
        }

        [Test]
        public void TheCrescentInTheFieldHisMenInTheirPlacesRoundTheBowBeforeHimTheHornsTowardTheEnemy()
        {
            (World world, Fighter player, _) = OrderBattle("wokou", 2);
            double[] toward = TowardEnemy(world, player);
            double[] way = { toward[0] / JsMath.Hypot(toward[0], toward[1]), toward[1] / JsMath.Hypot(toward[0], toward[1]) };
            double Ahead(double[] place) => (place[0] - At(player)[0]) * way[0] + (place[1] - At(player)[1]) * way[1];
            List<double[]> places = ValuesOf(Give(world, player, "crescent", way).Places);
            Assert.That(Standing(world, "red"), Is.EqualTo("crescent"));
            Assert.That(places.All(place => Ahead(place) > 0.5), "all before him");
            double nearest = places.Select(Ahead).Aggregate(double.PositiveInfinity, Js.Min);
            Assert.That(places.Select(Ahead).Aggregate(double.NegativeInfinity, Js.Max) > nearest + 1, "the horns forward of the middle");
        }
    }
}
