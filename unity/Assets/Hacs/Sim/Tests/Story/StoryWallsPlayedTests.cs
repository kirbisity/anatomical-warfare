using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source tests that stand on a story wall (src/story/ground/walls.js wallWorks, slice B3-S1's StoryWalls): test/climbing.test.js, its
    /// nine cases whole (every one is played on wallWorld), with the same men, works, steps, assertions and tolerances. The world is createWorld's
    /// (its side's general by the content's kit level, armycost.js kitLevel, as the source's createWorld picks him).
    /// </summary>
    public class StoryWallsPlayedTests
    {
        private static Tables T => StoryLifeTests.T;
        private static readonly Lazy<CastMakers> Cast = new Lazy<CastMakers>(() => new CastMakers(T, CastTables.Load()));
        private static readonly Lazy<ArmyCost> Cost = new Lazy<ArmyCost>(() => new ArmyCost(T, ArmyCostTables.Load()));

        /// <summary>
        /// `{ tint: {} }`, the side sengokuWarrior is given. Its `banner` is undefined there and null here: CastMakers.SengokuWarrior reads a side
        /// that has the key (a table's), and the sim reads the banner only through `??` (physics.js:2734), where the two are one.
        /// </summary>
        private static DataNode NoTint() => Data.ParseJson("{\"tint\":{},\"banner\":null}", "side");

        internal static World CreateWorld(List<WorldEntry> men, double seed, Works works, double halfX = 15, double halfZ = 9)
        {
            var arena = new Arena { HalfX = halfX, HalfZ = halfZ };
            if (works != null) arena.Works = works;
            return Engine.Sim.CreateWorld(T, men, new WorldOptions { Seed = (uint)seed, Arena = arena, KitLevel = inputs => Cost.Value.KitLevel(new MemoTables(), inputs) });
        }

        private sealed class WallWorld
        {
            public World World;
            public double[] Walk;

            public void At(Fighter fighter, double x, double z) =>
                Fighters.PlaceOnFloor(fighter, x, z, FieldWorks.ReliefAt(FieldWorks.WorksOf(World.Memo, World.Arena), x, z), fighter.Yaw);
        }

        /// <summary>climbing.test.js:22 wallWorld: a wall along z at x = 1 (its walk on +x), one ladder at z = 0; a Japanese defender and Ming attackers.</summary>
        private static WallWorld Wall(int attackers = 1, bool bare = false, double seed = 3, Func<int, string> style = null)
        {
            StoryWallWorks wall = StoryWalls.WallWorks(1, new double[] { -9, 9 }, 4.5, ladders: new double[] { 0 });
            Rng random = Rng.Seeded(seed);
            var men = new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.SengokuWarrior(random, NoTint(), "yari", "ashigaru"), Corner = "blue" } };
            for (int k = 0; k < attackers; k += 1) men.Add(new WorldEntry { Inputs = Cast.Value.MingSoldier(random, style == null ? "dao" : style(k)), Corner = "red" });
            // (Bare: the rampart's sheer face alone, no wall line, no ladder: nothing but the relief to stop him.)
            Works works = bare ? new Works { Ditches = wall.Works.Ditches } : wall.Works;
            var made = new WallWorld { World = CreateWorld(men, seed, works), Walk = wall.Walk };
            // The defender well along the walk, out of the way.
            made.At(made.World.Fighters[0], wall.Walk[0] + 2, 6);
            made.World.Fighters[0].Dormant = true;
            for (int k = 0; k < attackers; k += 1) made.At(made.World.Fighters[1 + k], -3 - 1.5 * k, 0.3 * k);
            return made;
        }

        /// <summary>climbing.test.js:42 toTheWall: each man to his post at a lying ladder's foot to raise it, else to his place in its order; on along the walk.</summary>
        private static void ToTheWall(World world, double dt)
        {
            Fighter enemy = world.Fighters[0];
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Climbing != null || (man.LadderPost != null && Ladders.RaiseLadder(world, man)) || Ladders.LadderApproach(world, man, enemy)) continue;
                man.GoTo = new double[] { 4, 0, 0 };
                man.Move = 1;
            }
        }

        private static double HipsUp(Fighter fighter) => Fighters.Point(fighter.X, P.Pelvis)[1];

        private static double Hurt(Fighter man)
        {
            double sum = 0;
            var keys = new List<string>();
            man.Damage.KeysInto(keys);
            foreach (string key in keys) sum += man.Damage[key];
            return sum;
        }

        private static IEnumerable<SimEvent> Onto(World world) => world.Events.Where(e => e.Kind == "ladder" && e.Onto == true);

        [Test]
        public void ASheerFaceStopsAManWalkingIntoItHeIsNeverThrownUpIt()
        {
            // On main before the face rule, the man walking into the bare 4.5 m face (15 : 1) was lifted onto it part by part and
            // thrown 13 m into the air.
            foreach ((double z, double toward) in new[] { (0.0, 0.0), (-2.0, 0.0), (0.4, 3.0) })
            {
                World world = Wall(bare: true).World;
                Fighter man = world.Fighters[1];
                Fighters.PlaceOnFloor(man, -3, z, 0, 0);
                double highest = 0;
                for (double t = 0; t < 10; t += 1.0 / 30)
                {
                    Engine.Sim.Advance(world, 1.0 / 30, (w, dt) =>
                    {
                        man.GoTo = new[] { 4, 0, toward };
                        man.Move = 1;
                    });
                    highest = Math.Max(highest, HipsUp(man));
                }
                Assert.That(highest < 1.3, Is.True, "his hips no higher than a man standing (" + highest.ToString("F2") + " m)");
                Assert.That(man.State, Is.EqualTo("up"), "still on his feet at the face");
                Assert.That((man.Lift ?? 0) < 0.45, Is.True, "his stance at the face's foot (" + (man.Lift ?? 0).ToString("F2") + " m)");
                Assert.That(man.Root[0] < 1.05, Is.True, "stopped at it (x " + man.Root[0].ToString("F2") + ")");
            }
        }

        [Test]
        public void AStoryWallsLadderLiesAtItsFootItsGapClosedUntilTwoMenAtItsFootRaiseIt()
        {
            World world = Wall(attackers: 2).World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Assert.That(ladder.Up, Is.EqualTo(false), "lying");
            Assert.That(ladder.Tilt, Is.EqualTo(1));
            Assert.That(FieldWorks.WorksStateOf(world).Closed.Contains(ladder.Piece), Is.True, "its gap shut");
            double? raisedAt = null;
            for (double t = 0; t < 30 && raisedAt == null; t += 0.05)
            {
                Engine.Sim.Advance(world, 0.05, ToTheWall);
                if (ladder.Up) raisedAt = world.Time;
            }
            Assert.That(raisedAt != null, Is.True, "raised");
            Assert.That(raisedAt >= LaddersSpec.RaiseSeconds, Is.True, "in the time it takes (" + raisedAt?.ToString("F1") + " s)");
            Assert.That(!FieldWorks.WorksStateOf(world).Closed.Contains(ladder.Piece), Is.True, "its gap open");
        }

        [Test]
        public void MenClimbALadderTwoAbreastAtAStairsPaceOneToEverySpacingOfEachLaneOntoTheWalkAtItsHead()
        {
            World world = Wall(attackers: 4).World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            // Its foot out at its lean: the ladder's line from its foot to its head at 65 degrees from the ground.
            Assert.That(Math.Abs(JsMath.Atan2(ladder.Height, ladder.FootOut + ladder.Run) - (Math.PI / 2 - LaddersSpec.Lean)) < 1e-6, Is.True, "at its slope");
            List<Fighter> men = world.Fighters.Skip(1).ToList();
            var ups = men.ToDictionary(man => man, man => new List<double[]>());
            var lanes = new HashSet<double>();
            double closest = double.PositiveInfinity;
            for (double t = 0; t < 40; t += 0.05)
            {
                Engine.Sim.Advance(world, 0.05, ToTheWall);
                foreach (Fighter man in men)
                {
                    if (man.Climbing == null) continue;
                    ups[man].Add(new[] { world.Time, man.Climbing.Up });
                    lanes.Add(man.Climbing.Lane);
                    foreach (Fighter other in men)
                    {
                        if (other != man && other.Climbing != null && other.Climbing.Lane == man.Climbing.Lane && other.Climbing.Up > man.Climbing.Up)
                            closest = Math.Min(closest, (other.Climbing.Up - man.Climbing.Up) / JsMath.Cos(LaddersSpec.Lean));
                    }
                }
            }
            Assert.That(lanes.OrderBy(x => x).ToArray(), Is.EqualTo(new double[] { 0, 1 }), "both lanes climbed");
            // The first man's pace while climbing clear of anyone above him: its pace along it, so much up.
            double firstOn = men.Where(each => ups[each].Count > 0).Min(each => ups[each][0][0]);
            Fighter first = men.First(man => ups[man].Count > 0 && ups[man][0][0] == firstOn);
            List<double[]> climbing = ups[first].Where(e => e[1] > 0.2 && e[1] < ladder.Height - 0.2).ToList();
            double pace = (climbing[climbing.Count - 1][1] - climbing[0][1]) / (climbing[climbing.Count - 1][0] - climbing[0][0]);
            double rise = LaddersSpec.Climb.Pace * JsMath.Cos(LaddersSpec.Lean);
            Assert.That(Math.Abs(pace - rise) < 0.05, Is.True, pace.ToString("F2") + " m/s up it (" + rise.ToString("F2") + ")");
            Assert.That(closest >= LaddersSpec.Climb.Spacing - 0.05, Is.True, "a man a spacing below the man above in his lane (" + closest.ToString("F2") + " m of ladder)");
            List<double> onto = Onto(world).Select(e => e.Fighters[0]).ToList();
            Assert.That(new HashSet<double>(onto).Count, Is.EqualTo(men.Count), "all up onto the walk (" + onto.Count + ")");
            Assert.That(Math.Abs((first.Lift ?? 0) - 4.5) < 0.05, Is.True, "standing on the walk");
        }

        /// <summary>climbing.test.js:120 offRung: how far (m) a point is from the nearest of a ladder's rungs.</summary>
        private static double OffRung(SiegeLadder ladder, double[] at)
        {
            double length = JsMath.Hypot(ladder.Head[0] - ladder.Foot[0], ladder.Height, ladder.Head[2] - ladder.Foot[1]);
            double[] along = { (ladder.Head[0] - ladder.Foot[0]) / length, ladder.Height / length, (ladder.Head[2] - ladder.Foot[1]) / length };
            double[] r = { at[0] - ladder.Foot[0], at[1] - ladder.Base, at[2] - ladder.Foot[1] };
            double s = r[0] * along[0] + r[1] * along[1] + r[2] * along[2];
            double across = r[0] * ladder.U[0] + r[2] * ladder.U[1];
            double off = JsMath.Hypot(r[0] - along[0] * s - ladder.U[0] * across, r[1] - along[1] * s, r[2] - along[2] * s - ladder.U[1] * across);
            double rung = Js.Max(1, Js.Round(s / LaddersSpec.Rung)) * LaddersSpec.Rung;
            return JsMath.Hypot(s - rung, off);
        }

        [Test]
        public void OnALadderHisFeetAndHandsAreOnItsRungsAFootStandingOnOneWhileTheOtherComesUpHeClimbsFromOverItsFoot()
        {
            World world = Wall(attackers: 2).World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            // The second man starts under the ladder, by the wall: he goes out to its foot and gets on there.
            Fighter first = world.Fighters[1], under = world.Fighters[2];
            Fighters.PlaceOnFloor(under, 0.6, -0.4, 0, 0);
            var feet = new List<double>();
            var hands = new List<double>();
            int footless = 0, samples = 0;
            double worstOff = 0;
            var switched = new Dictionary<string, int> { ["l"] = 0, ["r"] = 0 };
            var last = new Dictionary<string, double>();
            for (double t = 0; t < 30; t += 0.05)
            {
                Engine.Sim.Advance(world, 0.05, ToTheWall);
                foreach (Fighter man in new[] { first, under })
                {
                    LadderClimb climbing = man.Climbing;
                    if (climbing == null || man.State != "up") continue;
                    // Never up off the ground beside it: his stance on his place on its line (over the balls of his feet) once he climbs.
                    if (climbing.Up > 0.05)
                    {
                        double[] place = Ladders.LadderPlace(ladder, climbing.Up, climbing.Lane);
                        worstOff = Math.Max(worstOff, JsMath.Hypot(place[0] + ladder.Out[0] * LaddersSpec.Climb.Heel - man.Root[0], place[1] + ladder.Out[1] * LaddersSpec.Climb.Heel - man.Root[1]));
                    }
                    if (climbing.Up < 0.5 || climbing.Up > ladder.Height - 0.5) continue;
                    samples += 1;
                    Sided<LadderLimb> limbs = Ladders.LadderLimbs(ladder, man);
                    int standing = 0;
                    foreach (string side in new[] { "l", "r" })
                    {
                        // The place it is set (its ankle, `heel` out from the rung and its ankle's height over it) and where it is.
                        double[] foot = Fighters.Point(man.X, side == "l" ? P.LFoot : P.RFoot);
                        feet.Add(OffRung(ladder, foot));
                        hands.Add(OffRung(ladder, Fighters.Point(man.X, side == "l" ? P.LHand : P.RHand)));
                        double[] set = (side == "l" ? limbs.L : limbs.R).Foot;
                        // (Set on a rung, not on its way between two: the ball of the foot, `heel` in from its ankle, on it.)
                        if (OffRung(ladder, new[] { set[0] - ladder.Out[0] * LaddersSpec.Climb.Heel, set[1], set[2] - ladder.Out[1] * LaddersSpec.Climb.Heel }) < 0.01) standing += 1;
                        double rung = Js.Round((set[1] - ladder.Base) / (LaddersSpec.Rung * JsMath.Cos(LaddersSpec.Lean)));
                        if (man == first && last.ContainsKey(side) && rung != last[side]) switched[side] += 1;
                        if (man == first) last[side] = rung;
                        Assert.That(foot[1] > ladder.Base - 0.2, Is.True, "no foot through the ground");
                    }
                    if (standing == 0) footless += 1;
                }
            }
            double Median(List<double> values) => values.OrderBy(v => v).ElementAt(values.Count / 2);
            double Share(List<double> values, double within) => (double)values.Count(v => v < within) / values.Count;
            Assert.That(samples > 50, Is.True, "watched on it (" + samples + ")");
            // A foot on its rung: its ankle the ball-to-ankle and the ankle's height from the rung (~0.13 m).
            Assert.That(Median(feet) < 0.16, Is.True, "feet on the rungs (median " + Median(feet).ToString("F2") + " m off one)");
            Assert.That(Share(feet, 0.2) > 0.75, Is.True, "most of the time (" + (Share(feet, 0.2) * 100).ToString("F0") + "% within 0.2 m)");
            // His hands gripping rungs.
            Assert.That(Median(hands) < 0.12, Is.True, "hands on the rungs (median " + Median(hands).ToString("F2") + " m off one)");
            Assert.That(footless, Is.EqualTo(0), "a foot on a rung at every moment");
            Assert.That(switched["l"] > 2 && switched["r"] > 2, Is.True, "each foot goes up rung by rung, by turns (" + switched["l"] + ", " + switched["r"] + ")");
            Assert.That(worstOff < 0.3, Is.True, "never climbing beside it (" + worstOff.ToString("F2") + " m off his place)");
            Assert.That(Onto(world).Any(e => e.Fighters[0] == under.Id), Is.True, "the man from under it up it and onto the walk");
        }

        [Test]
        public void ThePlayerIsNotPutOnALadderAsHePassesItsFootHeGetsOnWalkingAtTheWallHoldsAndClimbsBackDown()
        {
            World world = Wall(attackers: 1).World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            Fighter man = world.Fighters[1];
            man.Player = true;
            Think Along(double z) => (w, dt) =>
            {
                man.GoTo = new[] { man.Root[0], 0, z };
                man.Move = 0.6;
            };
            // Along the wall across its foot: not on it.
            Fighters.PlaceOnFloor(man, ladder.Foot[0] + 0.2, -3, 0, 0);
            for (double t = 0; t < 4; t += 0.05) Engine.Sim.Advance(world, 0.05, Along(3));
            Assert.That(man.Climbing == null, Is.True, "walked past its foot");
            // Standing at its foot: not on it.
            Fighters.PlaceOnFloor(man, ladder.Foot[0] - 0.2, 0.3, 0, 0);
            for (double t = 0; t < 1; t += 0.05) Engine.Sim.Advance(world, 0.05, (w, dt) => { man.GoTo = null; man.Move = 0; });
            Assert.That(man.Climbing == null, Is.True, "stood at its foot");
            // At the wall: on it and up.
            for (double t = 0; t < 2; t += 0.05) Engine.Sim.Advance(world, 0.05, (w, dt) => { man.GoTo = new[] { 4, 0, 0.3 }; man.Move = 0.6; });
            Assert.That(man.Climbing != null, Is.True, "on it");
            double up = man.Climbing.Up;
            Assert.That(up > 0.3, Is.True, "going up (" + up.ToString("F2") + " m)");
            // Let go of the stick: he holds his rung.
            for (double t = 0; t < 1; t += 0.05) Engine.Sim.Advance(world, 0.05, (w, dt) => { man.GoTo = null; man.Move = 0; });
            Assert.That(man.Climbing != null && Math.Abs(man.Climbing.Up - up) < 0.05, Is.True, "holding");
            // Away from the wall: down, and off at its foot.
            for (double t = 0; t < 8 && man.Climbing != null; t += 0.05) Engine.Sim.Advance(world, 0.05, (w, dt) => { man.GoTo = new[] { -6, 0, 0.3 }; man.Move = 0.6; });
            Assert.That(man.Climbing == null, Is.True, "off it at its foot");
            Assert.That(man.State, Is.EqualTo("up"), "on his feet");
            Assert.That(Fighters.Point(man.X, P.Pelvis)[1] < 1.3, Is.True, "on the ground");
        }

        [Test]
        public void KnockedOffALadderHeFallsFromHisRungsHeightAndIsHurtByTheGroundALadderWithAManOnItIsShovedOff()
        {
            WallWorld made = Wall(attackers: 1);
            World world = made.World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            Fighter man = world.Fighters[1];
            double[] place = Ladders.LadderPlace(ladder, 3);
            Fighters.PlaceOnFloor(man, place[0], place[1], 3, man.Yaw);
            Ladders.BoardLadder(world, man, ladder, 3);
            // Held there a moment: his stance on the rungs, 3 m up.
            Engine.Sim.Advance(world, 0.5, (w, dt) => { });
            Assert.That(man.Climbing != null && HipsUp(man) > 3.4, Is.True, "on his rung (" + HipsUp(man).ToString("F2") + " m)");
            double before = Hurt(man);
            Balance.Fall(world, man, "struck");
            Engine.Sim.Advance(world, 2.5, (w, dt) => { });
            Assert.That(man.Climbing, Is.Null, "off the ladder");
            Assert.That(HipsUp(man) < 0.6, Is.True, "down on the ground (" + HipsUp(man).ToString("F2") + " m)");
            Assert.That(Hurt(man) > before || man.State == "out", Is.True, "hurt by a 3 m fall (" + before.ToString("F3") + " -> " + Hurt(man).ToString("F3") + ")");

            // The defender at its head, a man 1 m up it: shoved off with him on it.
            World second = Wall(attackers: 1, seed: 5).World;
            SiegeLadder ladder2 = second.SiegeLadders[0];
            Ladders.StandLadder(second, ladder2);
            Fighter defender = second.Fighters[0];
            defender.Dormant = false;
            Fighters.PlaceOnFloor(defender, made.Walk[0] + 0.45, 0.3, 4.5, Math.PI);
            Fighter climber = second.Fighters[1];
            double[] place2 = Ladders.LadderPlace(ladder2, 1);
            Fighters.PlaceOnFloor(climber, place2[0], place2[1], 1, climber.Yaw);
            Ladders.BoardLadder(second, climber, ladder2, 1);
            for (double t = 0; t < Ladders.LadderPushSeconds(ladder2) + 0.3 && ladder2.Up; t += 1.0 / 60) Engine.Sim.Advance(second, 1.0 / 60, (w, dt) => { });
            Assert.That(ladder2.Up, Is.EqualTo(false), "pushed off");
            Assert.That(ladder2.PushedLoaded, Is.EqualTo(1), "with a man on it");
            Assert.That(climber.Climbing, Is.Null);
            Assert.That(climber.State, Is.Not.EqualTo("up"), "he goes over with it");
        }

        [Test]
        public void AtItsStairsSlopeALadderIsHarderToPushOffOneManCannotShoveItWithAManAtItsTopTwoCan()
        {
            World world = Wall(attackers: 2).World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            Fighter man = world.Fighters[1];
            double[] place = Ladders.LadderPlace(ladder, ladder.Height - 0.5);
            Fighters.PlaceOnFloor(man, place[0], place[1], ladder.Height - 0.5, man.Yaw);
            Ladders.BoardLadder(world, man, ladder, ladder.Height - 0.5);
            double torque = Ladders.LadderLoadOf(world, ladder).Torque;
            Assert.That(torque > LaddersSpec.Push * ladder.Height, Is.True, "one man's push short of it (" + (torque / ladder.Height).ToString("F0") + " N needed)");
            Assert.That(torque < LaddersSpec.Pushers * LaddersSpec.Push * ladder.Height, Is.True, "two men's enough");
            // With the four-to-one rule's lean (14 degrees), one man shoved it off with that man on it.
            double steep = JsMath.Tan(JsMath.Atan(0.25)) / JsMath.Tan(LaddersSpec.Lean);
            Assert.That(torque * steep < LaddersSpec.Push * ladder.Height, Is.True, "at 14 degrees one man could");
            Assert.That(Ladders.LadderPushSeconds(ladder) > 2, Is.True, "the push takes its head out past the upright (" + Ladders.LadderPushSeconds(ladder).ToString("F1") + " s)");
        }

        [Test]
        public void MenBoundForTheWallWaitTheirTurnInAFileBehindEachLaneAtItsFootClearOfTheFaceAndStepOntoItFromThere()
        {
            const int count = 14;
            WallWorld made = Wall(attackers: count, style: k => k % 2 != 0 ? "swordShield" : "dao");
            World world = made.World;
            SiegeLadder ladder = world.SiegeLadders[0];
            List<Fighter> men = world.Fighters.Skip(1).ToList();
            // Spread over the field before it as they come up, not filed.
            for (int k = 0; k < men.Count; k++) made.At(men[k], -6 - 1.6 * (k % 5), -4 + 2.4 * Math.Floor(k / 5.0));
            double Out(double[] root) => (root[0] - ladder.X) * ladder.Out[0] + (root[1] - ladder.Z) * ladder.Out[1];
            double PlaceOff(Fighter man, double lane, double depth)
            {
                double[] place = Ladders.LadderQueuePlace(ladder, lane, depth);
                return JsMath.Hypot(man.Root[0] - place[0], man.Root[1] - place[1]);
            }
            const double dt = 0.05;
            int pressed = 0, settledPairs = 0, inversions = 0, roofs = 0, coveredClimbing = 0, heldBack = 0;
            double worstGap = 0, worstStep = 0, worstLift = 0, farthestBoard = 0;
            var last = new Dictionary<Fighter, (double[] Root, double Lift, bool Climbing, double? Since)>();
            for (double t = 0; t < 80; t += dt)
            {
                Engine.Sim.Advance(world, dt, ToTheWall);
                foreach (Fighter man in men)
                {
                    if (man.State != "up") continue;
                    bool had = last.TryGetValue(man, out var before);
                    double? since = man.Climbing != null ? (had && before.Climbing ? before.Since : t) : (double?)null;
                    last[man] = ((double[])man.Root.Clone(), man.Lift ?? 0, man.Climbing != null, since);
                    if (man.Climbing != null)
                    {
                        if (man.ShieldPose != null) coveredClimbing += 1;
                        if (!had) continue;
                        // On at its foot, from where his walk brought him; neither his stance nor its height jumping as he gets on.
                        if (!before.Climbing)
                        {
                            double[] foot = Ladders.LadderQueuePlace(ladder, man.Climbing.Lane, 0, true);
                            farthestBoard = Math.Max(farthestBoard, JsMath.Hypot(before.Root[0] - foot[0], before.Root[1] - foot[1]));
                        }
                        if (t - since < 1.5)
                        {
                            worstStep = Math.Max(worstStep, JsMath.Hypot(man.Root[0] - before.Root[0], man.Root[1] - before.Root[1]));
                            worstLift = Math.Max(worstLift, Math.Abs((man.Lift ?? 0) - before.Lift));
                        }
                        continue;
                    }
                    // On the ground before the wall (not come up onto the walk), within half a metre of its face.
                    if ((man.Lift ?? 0) < 1 && Out(man.Root) < 0.5) pressed += 1;
                    if (man.LadderQueue?.Cover == "roof" && man.ShieldPose == "roof") roofs += 1;
                    // (Held back: past the last place of the files.)
                    if (man.LadderQueue != null && man.LadderQueue.Lane == null && Out(man.Root) > Out(Ladders.LadderQueuePlace(ladder, 0, 3))) heldBack += 1;
                }
                // Each file, of the men come to their places: one behind another, `apart` m apart, outward from the foot.
                for (int lane = 0; lane < ladder.Queue.Count; lane++)
                {
                    List<double> file = ladder.Queue[lane];
                    for (int k = 1; k < file.Count; k += 1)
                    {
                        Fighter a = world.Fighters[(int)file[k - 1]], b = world.Fighters[(int)file[k]];
                        if (a.LadderQueue == null || b.LadderQueue == null || PlaceOff(a, lane, k - 1) > 0.3 || PlaceOff(b, lane, k) > 0.3) continue;
                        settledPairs += 1;
                        if (Out(b.Root) <= Out(a.Root)) inversions += 1;
                        worstGap = Math.Max(worstGap, Math.Abs(Out(b.Root) - Out(a.Root) - LaddersSpec.Queue.Apart));
                    }
                }
            }
            Assert.That(ladder.Raised >= 1, Is.True, "raised by the heads of its files");
            Assert.That(pressed, Is.EqualTo(0), "nobody pressed against the face");
            Assert.That(settledPairs > 200, Is.True, "files formed (" + settledPairs + " pairs watched)");
            Assert.That(inversions, Is.EqualTo(0), "each file in its order");
            Assert.That(worstGap < 0.6, Is.True, "a man to every " + LaddersSpec.Queue.Apart + " m of a file (off by " + worstGap.ToString("F2") + " m at worst)");
            Assert.That(heldBack > 0, Is.True, "the men with no place in its order held back behind it");
            Assert.That(roofs > 0, Is.True, "shields up over the heads waiting under the wall");
            Assert.That(coveredClimbing, Is.EqualTo(0), "down on the ladder");
            Assert.That(farthestBoard < LaddersSpec.Climb.From + 0.15, Is.True, "on from its foot (a step of his walk before) (" + farthestBoard.ToString("F2") + " m from his place on it)");
            Assert.That(worstStep < (LaddersSpec.Climb.Board + LaddersSpec.Climb.Pace) * dt + 0.01, Is.True, "no snap as he gets on (" + worstStep.ToString("F3") + " m in a step)");
            Assert.That(worstLift < LaddersSpec.Climb.Pace * dt + 0.01, Is.True, "nor a jump (" + worstLift.ToString("F3") + " m up in a step)");
            var onto = new HashSet<double>(Onto(world).Select(e => e.Fighters[0]));
            Assert.That(onto.Count, Is.EqualTo(count), "every man up it and onto the walk (" + onto.Count + ")");
        }

        [Test]
        public void AShooterIsNotPutInALaddersOrderNorAManWithAnEnemyOnHisOwnGroundAtHimTheOrderIsForTheWall()
        {
            WallWorld made = Wall(attackers: 1);
            World world = made.World;
            SiegeLadder ladder = world.SiegeLadders[0];
            Ladders.StandLadder(world, ladder);
            Fighter enemy = world.Fighters[0], man = world.Fighters[1];
            made.At(man, -6, 0);
            Assert.That(Ladders.LadderApproach(world, man, enemy, shoots: true), Is.EqualTo(false), "he shoots up at the walk");
            Assert.That(man.LadderQueue, Is.Null);
            Assert.That(Ladders.LadderApproach(world, man, enemy), Is.EqualTo(true), "bound for the wall");
            Assert.That(man.LadderQueue != null && man.LadderQueue.Lane != null, Is.True, "in a file");
            // An enemy on his own ground (come down off the wall), at him: he fights, out of the order.
            made.At(enemy, -5, 0.5);
            Assert.That(Ladders.LadderApproach(world, man, enemy), Is.EqualTo(false), "a man at his own height is fought, not climbed to");
            Assert.That(man.LadderQueue, Is.Null);
        }

        // ---- test/artillery.test.js: its four cases on a story wall (:84, :111, :156, :187) ---------------------------------------------------

        /// <summary>artillery.test.js:22 stand: a man stood at (x, z) on the works' ground there (on a rampart, its height).</summary>
        private static void Stand(World world, Fighter fighter, double x, double z) =>
            Fighters.PlaceOnFloor(fighter, x, z, FieldWorks.ReliefAt(FieldWorks.WorksOf(world.Memo, world.Arena), x, z), fighter.Yaw);

        private static ScreenMissile Missile(double area, double joules) => new ScreenMissile { Area = area, Joules = joules };

        private static double Matchlock => T.Weapons.Matchlock.Energy.Value;

        [Test]
        public void AStoneParapetStopsABallAnArrowAndAMatchlockBallADaubScreenStopsAnArrowButNotABall()
        {
            Works works = StoryWalls.WallWorks(1, new double[] { -9, 9 }, 4.5, ladders: new double[] { 0 }).Works;
            Rng random = Rng.Seeded(1);
            World world = CreateWorld(new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.MingSoldier(random, "dao"), Corner = "red" } }, 1, works);
            // From the field below to a man's chest on the walk: into the parapet.
            double[] from = { -10, 1.4, 3 };
            double[] chest = { 1.8, 5.8 - 0.5, 3 };
            GunPieceSpec folangji = T.Artillery.Pieces["folangji"];
            double ballArea = Math.PI * JsMath.Pow(JsMath.Cbrt((3 * folangji.BallKg) / (4 * Math.PI * T.Artillery.Iron)), 2);
            foreach (ScreenMissile missile in new[] { Missile(ballArea, 0.5 * folangji.BallKg * JsMath.Pow(folangji.Velocity, 2)), Missile(T.Shot.Cover.ArrowArea, T.Weapons.Arrow.Joules), Missile(T.Shot.Cover.BallArea, Matchlock) })
            {
                ScreenHit screen = CoverFns.ScreenOnPath(world, from, chest, missile);
                Assert.That(screen?.Stops == true, Is.True, "stopped by the stone (" + missile.Joules + " J against " + Js.Round(screen?.Cost ?? 0) + ")");
            }
            // His head over the parapet: clear.
            Assert.That(CoverFns.ScreenOnPath(world, from, new[] { 1.8, 6.3, 3 }, Missile(T.Shot.Cover.BallArea, Matchlock)), Is.Null);
            // Under the walk in the ladder's gap the face is still stone; above the walk, the gap is open (the crenel).
            Assert.That(CoverFns.ScreenOnPath(world, new double[] { -5, 2, 0 }, new double[] { 3, 2, 0 }, Missile(T.Shot.Cover.BallArea, Matchlock))?.Stops == true, Is.True);
            var daub = new Works { Walls = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new double[] { 0, -5 }, new double[] { 0, 5 } }, Height = 1.5, Kind = "palisade", Cover = new WallCover { Material = "earth", Thick = 0.1 } } } };
            World field = CreateWorld(new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.MingSoldier(random, "dao"), Corner = "red" } }, 1, daub);
            Assert.That(CoverFns.ScreenOnPath(field, new double[] { -8, 1.2, 0 }, new double[] { 8, 1.2, 0 }, Missile(T.Shot.Cover.ArrowArea, T.Weapons.Arrow.Joules)).Stops, Is.True, "an arrow stops in the daub");
            ScreenHit ball = CoverFns.ScreenOnPath(field, new double[] { -8, 1.2, 0 }, new double[] { 8, 1.2, 0 }, Missile(T.Shot.Cover.BallArea, Matchlock));
            Assert.That(!ball.Stops && ball.Left < Matchlock && ball.Left > 0.5 * Matchlock, Is.True, "a ball comes through slower (" + Js.Round(ball.Left) + " J)");
            // A palisade of rails (no cover) stops nothing.
            var railWorks = new Works { Walls = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new double[] { 0, -5 }, new double[] { 0, 5 } }, Height = 1.8, Kind = "palisade" } } };
            World rails = CreateWorld(new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.MingSoldier(random, "dao"), Corner = "red" } }, 1, railWorks);
            Assert.That(CoverFns.ScreenOnPath(rails, new double[] { -8, 1.2, 0 }, new double[] { 8, 1.2, 0 }, Missile(T.Shot.Cover.ArrowArea, T.Weapons.Arrow.Joules)), Is.Null);
        }

        [Test]
        public void AManBehindTheParapetIsLessExposedToTheEnemyThanOneInTheOpenBeforeIt()
        {
            StoryWallWorks wall = StoryWalls.WallWorks(1, new double[] { -9, 9 }, 4.5, ladders: new double[] { 0 });
            Rng random = Rng.Seeded(2);
            var men = new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.SengokuWarrior(random, NoTint(), "matchlock", "ashigaru"), Corner = "blue" } };
            for (int k = 0; k < 4; k++) men.Add(new WorldEntry { Inputs = Cast.Value.MingSoldier(random, "matchlock"), Corner = "red" });
            World world = CreateWorld(men, 2, wall.Works);
            Stand(world, world.Fighters[0], wall.Walk[0] + 0.5, 4);
            for (int k = 0; k < 4; k += 1) Engine.Sim.PlaceFighter(world.Fighters[1 + k], -13.5, -3 + 2 * k);
            Engine.Sim.Advance(world, 0.5, (w, dt) => { });
            double behind = CoverFns.ExposureOf(world, world.Fighters[0]);
            double open = CoverFns.ExposureOf(world, world.Fighters[1]);
            Assert.That(behind < 0.6, Is.True, "behind the parapet (" + behind.ToString("F2") + ")");
            Assert.That(open > behind, Is.True, "in the open (" + open.ToString("F2") + ") more than behind it");
        }

        /// <summary>artillery.test.js:124 ladderWorld: a wall with one ladder, a defender on the walk and attackers at its foot.</summary>
        private static StoryWallWorks LadderWorld(out World world, double seed = 3, int climbers = 1, bool atHead = false, double defenderAt = 0.3)
        {
            StoryWallWorks wall = StoryWalls.WallWorks(1, new double[] { -9, 9 }, 4.5, ladders: new double[] { 0 });
            Rng random = Rng.Seeded(seed);
            var men = new List<WorldEntry> { new WorldEntry { Inputs = Cast.Value.SengokuWarrior(random, NoTint(), "yari", "ashigaru"), Corner = "blue" } };
            for (int k = 0; k < climbers + 2 + (atHead ? 1 : 0); k += 1) men.Add(new WorldEntry { Inputs = Cast.Value.MingSoldier(random, "dao"), Corner = "red" });
            world = CreateWorld(men, seed, wall.Works);
            Stand(world, world.Fighters[0], wall.Walk[0] + 0.45, defenderAt);
            // Two at the foot, out from it; the climbers in its line behind them.
            Stand(world, world.Fighters[1], -0.8, -0.7);
            Stand(world, world.Fighters[2], -0.8, 0.7);
            for (int k = 0; k < climbers; k += 1) Stand(world, world.Fighters[3 + k], 0.5 - 0.7 * k, 0);
            if (atHead) Stand(world, world.Fighters[3 + climbers], wall.Walk[0] + 0.15, -0.3);
            return wall;
        }

        /// <summary>artillery.test.js:140 onLadder: the ladder stood against the wall, and climbers on it, `up` m above its foot each.</summary>
        private static void OnLadder(World world, int[] ids, double[] ups)
        {
            SiegeLadder ladder = world.SiegeLadders[0];
            if (!ladder.Up) Ladders.StandLadder(world, ladder);
            for (int k = 0; k < ids.Length; k++)
            {
                Fighter fighter = world.Fighters[ids[k]];
                double[] place = Ladders.LadderPlace(ladder, ups[k]);
                Fighters.PlaceOnFloor(fighter, place[0], place[1], ups[k], fighter.Yaw);
                Ladders.BoardLadder(world, fighter, ladder, ups[k]);
            }
        }

        [Test]
        public void ALadderItsLoadIsItsOwnAndItsClimbersPushedOffWithNobodyAtItsHeadItsManFallsRaisedAgain()
        {
            LadderWorld(out World world, climbers: 1);
            SiegeLadder ladder = world.SiegeLadders[0];
            Assert.That(ladder.Attackers, Is.EqualTo("red"));
            Fighter climber = world.Fighters[3];
            OnLadder(world, new[] { 3 }, new[] { 2.5 });
            LadderLoad load = Ladders.LadderLoadOf(world, ladder);
            Assert.That(load.Climbers.Count, Is.EqualTo(1), "the man on the face is on it");
            Assert.That(load.Torque < LaddersSpec.Push * ladder.Height, Is.True, "one man can shove it with one man on it");
            for (double t = 0; t < Ladders.LadderPushSeconds(ladder) + 0.2 && ladder.Up; t += 1.0 / 60) Ladders.StepLadders(world, 1.0 / 60);
            Assert.That(ladder.Up, Is.EqualTo(false), "pushed off");
            Assert.That(ladder.PushedOff, Is.EqualTo(1));
            Assert.That(climber.State, Is.EqualTo("down"), "the man on it falls with it");
            SimEvent fell = world.Events.First(e => e.Kind == "ladder" && e.Up != true);
            Assert.That(fell.Fighters, Is.EqualTo(new[] { climber.Id }));
            // Out from the face, he falls to the ground at the wall's foot, hurt by it.
            Assert.That(Fighters.Point(climber.X, P.Pelvis)[0] < 1, Is.True, "out from the face");
            double before = Hurt(climber);
            Engine.Sim.Advance(world, 2, (w, dt) => { });
            Assert.That(Fighters.Point(climber.X, P.Pelvis)[1] < 0.6, Is.True, "on the ground (" + Fighters.Point(climber.X, P.Pelvis)[1].ToString("F2") + ")");
            Assert.That(Hurt(climber) > before || climber.State == "out", Is.True, "hurt by the fall (" + before.ToString("F3") + " -> " + Hurt(climber).ToString("F3") + ")");
            // The gap is shut while it lies.
            Assert.That(world.WorksState.Closed.Count, Is.EqualTo(1));
            // Raised by the two at its foot.
            world.Fighters[0].State = "out";
            for (double t = 0; t < LaddersSpec.RaiseSeconds + 1; t += 0.1) Ladders.StepLadders(world, 0.1);
            Assert.That(ladder.Up, Is.EqualTo(true), "raised again");
            Assert.That(world.WorksState.Closed.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// artillery.test.js:187, up to its last assertion: that one sets LADDERS.push for the test (`LADDERS.push = ...`, restored in a finally),
        /// and LaddersSpec.Push is a constant here (the generated tables'); the "too heavy to shove" assertion waits on a seam for it (reported).
        /// </summary>
        [Test]
        public void ALadderHeldAtItsHeadByAnAttackerIsNotPushedOffOneTooHeavyForThePushStands()
        {
            LadderWorld(out World held, climbers: 1, atHead: true);
            OnLadder(held, new[] { 3 }, new[] { 2.0 });
            for (double t = 0; t < 3; t += 0.1) Ladders.StepLadders(held, 0.1);
            Assert.That(held.SiegeLadders[0].Up, Is.EqualTo(true), "held");
            LadderWorld(out World heavy, climbers: 3);
            OnLadder(heavy, new[] { 3, 4, 5 }, new[] { 1.0, 2.0, 3.0 });
            SiegeLadder ladder = heavy.SiegeLadders[0];
            LadderLoad load = Ladders.LadderLoadOf(heavy, ladder);
            Assert.That(load.Climbers.Count, Is.EqualTo(3));
            Assert.That(load.Torque > Ladders.LadderLoadOf(held, held.SiegeLadders[0]).Torque, Is.True, "three men weigh it to the wall more than one");
        }
    }
}
