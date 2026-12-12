using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B1a (D35: player control held to behaviour parity): the source's own tests of the functions B1a ports, with their cases, assertions and
    /// tolerances as they are. control.test.js "the stick: ..." and "the attack pad: ..."; controls.test.js "the movement keys: ...", "attack names: ..."
    /// and "how a strike went: ..."; runsteer.test.js "wall steer: the bend fades ...", "wall steer: a bend that would run him off an edge ...", "wall
    /// steer: off in a world with no terrain ..." and "stair steer: ..."; gaitwalk.test.js "the stick's speed is continuous: ..."; ridelock.test.js
    /// "circleStick: ...". Deferred to B1b (they drive a world through directFighter, thinkAll and advance, or the camera, the gestures, the tutorial):
    /// the other cases of those files, lowstrike.test.js whole, and the other importers of control.js (B1b's list, scratchpad b1a/census.md).
    /// </summary>
    public class ControlPortedTests
    {
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = Tables.Load(ReadData);
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly ControlTables C = ControlTables.Load(ReadData);
        private static readonly RunSteerTable RunSteer = RunSteerTables.Load(ReadData).RunSteer;
        private static readonly AiData Ai = AiData.Load(ReadData);

        private static MoveSpec Move(string name) => T.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        // ---- test/control.test.js -----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheStick_ADeadCentreAWalkFullPaceThenARun()
        {
            Assert.That(ControlFns.StickPace(C, 0.05).Pace, Is.EqualTo(0));
            StickPace walk = ControlFns.StickPace(C, 0.25);
            Assert.That(walk.Pace > 0.3 && walk.Pace < 0.7 && !walk.Running, Is.True);
            Assert.That(ControlFns.StickPace(C, C.Control.Stick.FullFrom).Pace, Is.EqualTo(1));
            Assert.That(ControlFns.StickPace(C, C.Control.Stick.RunFrom).Running, Is.True);
            Assert.That(ControlFns.StickPace(C, C.Control.Stick.RunFrom).Run, Is.EqualTo(0), "a jog at the threshold");
            Assert.That(ControlFns.StickPace(C, 1).Run, Is.EqualTo(1), "his sprint at full throw");
        }

        [Test]
        public void TheAttackPad_EveryAttackOfEveryStyleHasItsOwnPlaceWhereATapThrowsIt()
        {
            foreach (KeyValuePair<string, StyleSpec> entry in T.Moves.Styles)
            {
                string key = entry.Key;
                List<PadPlace> pad = ControlFns.AttackLayout(C, T, key);
                // (With the blows from the other side made for the player: moves.js TAP_MOVES.)
                var wanted = new List<string>();
                if (entry.Value.Attacks != null) foreach (KeyValuePair<string, double> attack in entry.Value.Attacks) wanted.Add(attack.Key);
                if (T.Moves.TapMoves.TryGetValue(key, out List<string> taps)) wanted.AddRange(taps);
                wanted = wanted.Where(name => Move(name) != null && Move(name).Kind != "clinch").ToList();
                // (JS's default sort: by UTF-16 code units.)
                List<string> have = pad.Select(place => place.Move).ToList();
                have.Sort(string.CompareOrdinal);
                wanted.Sort(string.CompareOrdinal);
                Assert.That(have, Is.EqualTo(wanted), key + ": every attack but the clinch is on the pad");
                foreach (PadPlace place in pad) Assert.That(ControlFns.AttackAt(C, T, key, place.X, place.Y).Move, Is.EqualTo(place.Move), key + ": a tap on " + place.Move + "'s place throws it");
            }
            // Seen from behind (his +z on the screen's right): the lead (+z) hand's jab on the right, the cross on the left, the hook
            // out wide, the uppercut low; a katana's overhead cut on top, its forehand cut (from his −z shoulder) from the left.
            Dictionary<string, PadPlace> boxing = ByMove(ControlFns.AttackLayout(C, T, "boxing"));
            Assert.That(boxing["jab"].X > 0 && boxing["cross"].X < 0 && Math.Abs(boxing["hook"].X) > Math.Abs(boxing["jab"].X) && boxing["uppercut"].Y < boxing["cross"].Y, Is.True);
            Assert.That(ControlFns.AttackLayout(C, T, "katana").First(place => place.Move == "kesagiri").X < 0, Is.True);
            Dictionary<string, PadPlace> katana = ByMove(ControlFns.AttackLayout(C, T, "katana"));
            Assert.That(katana["shomen"].Y > 0.7 && Math.Abs(katana["shomen"].X) < 0.2 && katana["kiriage"].Y < 0, Is.True);
            // The height of the tap picks the zone: a cross high is at the head, lower at the body.
            Assert.That(ControlFns.AttackAt(C, T, "boxing", 0.3, 0.6).Zone, Is.EqualTo("head"));
            Assert.That(ControlFns.AttackAt(C, T, "boxing", 0.3, 0.05).Zone, Is.EqualTo("body"));
        }

        /// <summary>Object.fromEntries(pad.map((place) => [place.move, place])): the last place of a move wins.</summary>
        private static Dictionary<string, PadPlace> ByMove(List<PadPlace> pad)
        {
            var by = new Dictionary<string, PadPlace>();
            foreach (PadPlace place in pad) by[place.Move] = place;
            return by;
        }

        // ---- test/controls.test.js ----------------------------------------------------------------------------------------------------------

        [Test]
        public void TheMovementKeys_AStickTheWayTheCameraLooks_OppositeKeysCancel_ShiftRuns()
        {
            double[] ahead = { 1, 0 }, right = { 0, 1 };
            Assert.That(ControlFns.KeyStick(C, new[] { "w" }, ahead, right).Dir, Is.EqualTo(new double[] { 1, 0 }));
            Assert.That(ControlFns.KeyStick(C, new[] { "arrowright" }, ahead, right).Dir, Is.EqualTo(new double[] { 0, 1 }));
            double[] diagonal = ControlFns.KeyStick(C, new[] { "w", "a" }, ahead, right).Dir;
            const double SQRT1_2 = 0.7071067811865476;
            Assert.That(Math.Abs(diagonal[0] - SQRT1_2) < 1e-9 && Math.Abs(diagonal[1] + SQRT1_2) < 1e-9, Is.True);
            Assert.That(ControlFns.KeyStick(C, new[] { "w", "s" }, ahead, right), Is.Null);
            Assert.That(ControlFns.KeyStick(C, new string[0], ahead, right), Is.Null);
            Assert.That(ControlFns.KeyStick(C, new[] { "w" }, ahead, right, true).Amount > ControlFns.KeyStick(C, new[] { "w" }, ahead, right).Amount, Is.True);
        }

        [Test]
        [Ignore("source test fails at the frozen commit: STYLES.jeetKuneDo's attack straightLead (moves.js:1456) has no MOVE_NAMES entry (`node --test test/controls.test.js`: 'straightLead has a name of its own'); the C# fails the same assertion")]
        public void AttackNames_EveryAttackOfEveryStyleHasANameToShow_TheKatanasByTheirOwnNames()
        {
            foreach (StyleSpec style in T.Moves.Styles.Select(entry => entry.Value))
            {
                if (style.Attacks == null) continue;
                foreach (KeyValuePair<string, double> attack in style.Attacks)
                {
                    string name = ControlFns.MoveName(C, T, attack.Key).Name;
                    Assert.That(!string.IsNullOrEmpty(name) && name.Length < 20, Is.True, attack.Key + ": \"" + name + "\"");
                    Assert.That(C.MoveNames.ContainsKey(attack.Key), Is.True, attack.Key + " has a name of its own");
                }
            }
            AssertNaming(ControlFns.MoveName(C, T, "kesagiri"), "Kesagiri", "diagonal cut");
            AssertNaming(ControlFns.MoveName(C, T, "spearThrust"), "Spear thrust", "");
            AssertNaming(ControlFns.MoveName(C, T, "someNewMove"), "Some new move", "", "an unnamed move: its key in words");
            AssertWhere(ControlFns.AttackWhere("head", -0.6), "high", "left", "↖");
            AssertWhere(ControlFns.AttackWhere("legs", 0.1), "low", "centre", "↓");
            // The pad's own place of a move gives its side when no tap asked for it.
            PadPlace shomen = ControlFns.AttackLayout(C, T, "katana").First(place => place.Move == "shomen");
            Assert.That(ControlFns.AttackWhere("head", shomen.X).Side, Is.EqualTo("centre"));
        }

        private static void AssertNaming(MoveNaming named, string name, string gloss, string message = null)
        {
            Assert.That(named.Name, Is.EqualTo(name), message);
            Assert.That(named.Gloss, Is.EqualTo(gloss), message);
        }

        private static void AssertWhere(AttackWhereWords words, string height, string side, string arrow)
        {
            Assert.That(words.Height, Is.EqualTo(height));
            Assert.That(words.Side, Is.EqualTo(side));
            Assert.That(words.Arrow, Is.EqualTo(arrow));
        }

        private static SimEvent Event(double time, string kind, double attacker, double? defender = null, params string[] effects) =>
            new SimEvent { Time = time, Kind = kind, Attacker = attacker, Defender = defender, Effects = effects == null ? null : effects.ToList() };

        [Test]
        public void HowAStrikeWent_HitGlancedBlockedParriedOrMissedOnceItIsOver()
        {
            var events = new List<SimEvent>
            {
                Event(1, "landed", 0, 1),
                Event(3, "landed", 1, 0),
                Event(3.1, "blocked", 0, 1),
                Event(5, "landed", 0, 1, "glanced off the plate"),
                Event(7, "bladeBlock", 1, 0),
            };
            Assert.That(ControlFns.StrikeOutcome(events.Take(1).ToList(), 0, 0.9), Is.EqualTo("hit"));
            Assert.That(ControlFns.StrikeOutcome(events.Take(3).ToList(), 0, 2.9), Is.EqualTo("blocked"), "his own blow on me is not my hit");
            Assert.That(ControlFns.StrikeOutcome(events.Take(4).ToList(), 0, 4.9), Is.EqualTo("glance"));
            Assert.That(ControlFns.StrikeOutcome(events, 0, 6.9), Is.EqualTo("parried"), "my arm met his blade");
            Assert.That(ControlFns.StrikeOutcome(events, 0, 8), Is.Null, "nothing yet");
            Assert.That(ControlFns.StrikeOutcome(events, 0, 8, true), Is.EqualTo("miss"), "over, and nothing: a miss");
            var firstWord = new List<SimEvent> { new SimEvent { Time = 2, Kind = "blocked", Attacker = 0 }, Event(2.2, "landed", 0) };
            Assert.That(ControlFns.StrikeOutcome(firstWord, 0, 1.9), Is.EqualTo("blocked"), "the first word counts");
        }

        // ---- test/runsteer.test.js ----------------------------------------------------------------------------------------------------------

        private static double[] V(params double[] a) => a;

        private static double[] Fan()
        {
            var fan = new List<double> { 0 };
            fan.AddRange(RunSteer.Fan);
            fan.AddRange(RunSteer.Fan.Select(a => -a));
            return fan.ToArray();
        }

        [Test]
        public void WallSteer_TheBendFadesToNothingAsTheStickPointsStraightIntoTheWall_AndIsFullAtAGlance()
        {
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new[] { Terrain.SlabOf(V(0, 0), V(40, 40), 0), Terrain.WallOf(V(0, 0), V(20, 0.4), 0, 3) });
            double BendAt(double degrees)
            {
                double angle = degrees * Math.PI / 180;
                // (Heading up at the wall from the south, z < 0, `degrees` off its face.)
                double[] way = { JsMath.Cos(angle), JsMath.Sin(angle) };
                List<Feeler> felt = Terrain.Feelers(T.Config, terrain, V(0, -1.2), way, 0, Fan(), new FeelerOptions { Reach = 3 });
                return Math.Abs(RunSteerFns.WantedBend(felt, way, RunSteer, 2.4).Bend);
            }
            Assert.That(BendAt(90) < 0.05, Is.True, "head on: " + BendAt(90).ToString("F3") + " rad");
            Assert.That(BendAt(80) < BendAt(40), Is.True, "less as he comes in nearer to the normal");
            Assert.That(BendAt(25) > 0.1, Is.True, "glancing: " + BendAt(25).ToString("F2") + " rad");
        }

        private static Fighter Runner() => new Fighter { Root = V(4.2, -1.6), Lift = 0, RootVelocity = V(3, 3), Air = false };

        [Test]
        public void WallSteer_ABendThatWouldRunHimOffAnEdgeIsNotMade()
        {
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new[] { Terrain.SlabOf(V(-5, -5), V(20, 10), 0), Terrain.WallOf(V(0, 0), V(20, 0.4), 0, 3) });
            var world = new World(T) { Arena = new Arena { Terrain = terrain } };
            double[] way = { JsMath.Cos(1.1), JsMath.Sin(1.1) };
            double[] free = RunSteerFns.RunSteer(RunSteer, world, Runner(), new RunSteerState { Bend = 0 }, way, 1.0 / 60, _ => false);
            Assert.That(free[0] > way[0], Is.True, "on the flat he is bent along the wall");
            var state = new RunSteerState { Bend = -0.3 };
            double[] held = RunSteerFns.RunSteer(RunSteer, world, Runner(), state, way, 1.0 / 60, dir => dir[0] > way[0] + 1e-9);
            Assert.That(held, Is.EqualTo(way), "but not towards the drop");
            Assert.That(state.Bend, Is.EqualTo(0));
        }

        [Test]
        public void WallSteer_OffInAWorldWithNoTerrain_AndForAManInTheAir()
        {
            double[] way = { 1, 0 };
            Assert.That(RunSteerFns.RunSteer(RunSteer, new World(T) { Arena = new Arena() }, new Fighter { Root = V(0, 0), RootVelocity = V(0, 0) }, new RunSteerState { Bend = 0.4 }, way, 1.0 / 60), Is.EqualTo(way));
            TerrainData terrain = Terrain.CreateTerrain(T.Config, new[] { Terrain.SlabOf(V(0, 0), V(20, 20), 0), Terrain.WallOf(V(1, 0), V(0.4, 10), 0, 3) });
            Assert.That(RunSteerFns.RunSteer(RunSteer, new World(T) { Arena = new Arena { Terrain = terrain } }, new Fighter { Root = V(0, 0), RootVelocity = V(0, 0), Lift = 0, Air = true }, new RunSteerState { Bend = 0 }, way, 1.0 / 60), Is.EqualTo(way));
        }

        [Test]
        public void StairSteer_PushingAlongAStairBendsTheHeadingToItsLine_AcrossItNot()
        {
            var along = new SteerStairLine { Way = V(0, 1), Steep = 0.3 };
            double up = RunSteerFns.StairBend(along, V(0.5, 0.87), RunSteer);
            Assert.That(up > 0.3 && up < 0.6, Is.True, "pushing up and a little to the side of the stair's line: turned back to it (" + up.ToString("F2") + " rad)");
            Assert.That(Math.Abs(RunSteerFns.StairBend(along, V(1, 0), RunSteer)) < 1e-6, Is.True, "straight across the stair: left alone");
            double down = RunSteerFns.StairBend(along, V(0.3, -0.95), RunSteer);
            Assert.That(down != 0 && Math.Sign(down) == Math.Sign(JsMath.Atan2(-1, 0) - JsMath.Atan2(-0.95, 0.3)), Is.True, "pushing down, it bends towards down the stair");
            Assert.That(RunSteerFns.StairBend(null, V(1, 0), RunSteer), Is.EqualTo(0));
        }

        // ---- test/gaitwalk.test.js ----------------------------------------------------------------------------------------------------------

        private static readonly (string Key, BodyInputs Inputs)[] Builds =
        {
            ("athletic", Build("male", 182, "medium", 24, 0.9, 0.1)),
            ("obese", Build("male", 176, "large", 42, 0.1, 0.38)),
            ("woman", Build("female", 160, "small", 26, 0.45, 0.24)),
            ("old", Build("male", 172, "medium", 80, 0.15, 0.24)),
        };

        private static BodyInputs Build(string sex, double heightCm, string frame, double age, double exercise, double bodyFat) =>
            BodyInputs.JsLiteral(("sex", sex), ("heightCm", heightCm), ("frame", frame), ("age", age), ("exercise", exercise), ("bodyFat", bodyFat), ("style", "boxing"));

        /// <summary>gaitwalk.test.js man(key): the first of a world of him (red) and the athletic man (blue), seed 1.</summary>
        private static (World World, Fighter Me) Man(BodyInputs inputs)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(inputs), Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(Builds[0].Inputs), Corner = "blue" } };
            // (armycost.js kitLevel is the content's and not ported: each side here is one man, so sidegeneral.js picks him whatever his level.)
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            return (world, world.Fighters[0]);
        }

        [Test]
        public void TheSticksSpeedIsContinuous_ASlowWalkHisEasyWalkAtTheKeysThrowHisFastestWalkWhereTheJogTakesOverToHisSprint()
        {
            foreach ((string key, BodyInputs inputs) in Builds)
            {
                (World world, Fighter me) = Man(inputs);
                ControlStick stick = C.Control.Stick;
                double last = 0;
                for (double amount = stick.DeadZone; amount < stick.RunFrom; amount += 0.02)
                {
                    double pace = ControlFns.WalkPace(C, world, me, amount);
                    Assert.That(pace >= last - 1e-9, Is.True, key + ": no slower further out");
                    last = pace;
                }
                Assert.That(Math.Abs(ControlFns.WalkPace(C, world, me, stick.FullFrom) - Math.Max(0.35, GaitFns.PreferredWalk(world, me))) < 1e-6, Is.True, key + ": the keys walk at his ease");
                double fastestWalk = ControlFns.WalkPace(C, world, me, stick.RunFrom);
                double slowestRun = ControlFns.RunShare(world, me, 0) * GaitFns.RunSpeed(world, me, true);
                Assert.That(Math.Abs(fastestWalk - slowestRun) < 0.05, Is.True, key + ": the walk meets the jog (" + fastestWalk.ToString("F2") + " and " + slowestRun.ToString("F2") + " m/s)");
                Assert.That(Math.Abs(fastestWalk - Math.Max(0.35, GaitFns.JogSpeed(world, me))) < 0.05, Is.True);
            }
        }

        // ---- test/ridelock.test.js ----------------------------------------------------------------------------------------------------------

        private static double Wrap(double angle) => JsMath.Atan2(JsMath.Sin(angle), JsMath.Cos(angle));

        [Test]
        public void CircleStick_TheRingIsTakenUpAtHisDistance_TheStickAcrossPicksTheWayRound_AlongItTightensOrWidens()
        {
            ControlRideCircle spec = C.Control.Ride.Circle;
            ControlOrders orders = ControlFns.NewOrders();
            // Man 20 m along +x; the stick straight across (+z: the way round with him on the left, heading −π/2).
            double heading = ControlFns.CircleStick(C, Ai, orders, 1, V(0, 0), V(20, 0), V(0, 1), 0, 1.0 / 60);
            Assert.That(orders.Circle.Radius, Is.EqualTo(20));
            Assert.That(orders.Circle.Turn, Is.EqualTo(1));
            Assert.That(Math.Abs(Wrap(heading + Math.PI / 2)) < 0.05, Is.True, "on the ring: a quarter turn off the way to him");
            heading = ControlFns.CircleStick(C, Ai, orders, 1, V(0, 0), V(20, 0), V(0, -1), 0, 1.0 / 60);
            Assert.That(orders.Circle.Turn, Is.EqualTo(-1), "the stick the other way across: round the other way");
            Assert.That(Math.Abs(Wrap(heading - Math.PI / 2)) < 0.05, Is.True);
            // Pushed at him for a second: the ring tightens by `rate`; away, it widens; never past its bounds.
            double before = orders.Circle.Radius;
            for (int i = 0; i < 60; i += 1) ControlFns.CircleStick(C, Ai, orders, 1, V(0, 0), V(20, 0), V(1, 0), 0, 1.0 / 60);
            Assert.That(Math.Abs(before - orders.Circle.Radius - spec.Rate) < 0.01, Is.True, "tightened " + (before - orders.Circle.Radius).ToString("F2") + " m");
            Assert.That(orders.Circle.Turn, Is.EqualTo(-1), "straight at him keeps the way round");
            for (int i = 0; i < 600; i += 1) ControlFns.CircleStick(C, Ai, orders, 1, V(0, 0), V(20, 0), V(-1, 0), 0, 1.0 / 60);
            Assert.That(orders.Circle.Radius, Is.EqualTo(spec.Most));
            // A new man: taken up afresh, at his distance held between `from` and `to`.
            ControlFns.CircleStick(C, Ai, orders, 2, V(0, 0), V(5, 0), V(0, -1), 0, 1.0 / 60);
            Assert.That(orders.Circle.Radius, Is.EqualTo(spec.From));
            ControlFns.CircleStick(C, Ai, orders, 3, V(0, 0), V(60, 0), V(0, -1), 0, 1.0 / 60);
            Assert.That(orders.Circle.Radius, Is.EqualTo(spec.To));
        }
    }
}
