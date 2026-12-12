// test/runstance.test.js (night-r2 515af919) whole (slice B3-T: its `field` takes a man of body.js PRESETS or, for 'forger', of
// levelmode/presets.js LEVEL_PRESETS: LevelPresets.Inputs), its seven cases, assertions and tolerances as they are: a man on a wide open floor,
// a foe far off, driven through control's directFighter, the AI's thinkAll and the engine's advance.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class RunStancePortedTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent HacsContent = WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private const double Deg = 180 / Math.PI;
        private static double[] At(Fighter fighter, int index) => new[] { fighter.X[index * 3], fighter.X[index * 3 + 1], fighter.X[index * 3 + 2] };
        private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double Length(double[] a) => JsMath.Hypot(a[0], a[1], a[2]);
        private static double Angle(double[] a, double[] b) => JsMath.Acos(Js.Max(-1, Js.Min(1, Dot(a, b) / (Length(a) * Length(b))))) * Deg;

        /// <summary>P[`${side}${part}`].</summary>
        private static int Pt(string side, string part)
        {
            switch (part)
            {
                case "Knee": return side == "l" ? P.LKnee : P.RKnee;
                case "Foot": return side == "l" ? P.LFoot : P.RFoot;
                case "Elbow": return side == "l" ? P.LElbow : P.RElbow;
                case "Shoulder": return side == "l" ? P.LShoulder : P.RShoulder;
                case "Hand": return side == "l" ? P.LHand : P.RHand;
                default: throw new ArgumentException(part);
            }
        }

        private sealed class Game
        {
            public World World;
            public Fighter Me;
            public Fighter Him;
            public ControlOrders Orders;
            public ControlPlay K;

            public void Step(double seconds, Action<World, double> each = null) => Engine.Sim.Advance(World, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, new OrderedSet<double> { 0, 1 });
                ControlFns.DirectFighter(K, current, Me, Orders, dt);
                each?.Invoke(current, dt);
            });
        }

        /// <summary>A man (a preset of either list) on a wide open floor, a foe far off standing still; `foe` near him instead if asked.</summary>
        private static Game Field(string key, string foe = null)
        {
            BodyInputs inputs = T.Body.Presets.ContainsKey(key) ? BodyInputsClone.Of(T.Body.Presets[key]) : LevelPresets.Inputs(key);
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = inputs, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[foe ?? "light"]), Corner = "blue" },
            };
            // (createWorld's content, as the JS's imports it: armycost.js:253 kitLevel, which sidegeneral.js defaultGeneralIndex asks of each
            // side's men, and env/config.js PLACE_ENV; WorldContent.Given.)
            World world = Engine.Sim.CreateWorld(T, entries, HacsContent.Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 80, HalfZ = 80 } }));
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            Engine.Sim.PlaceFighter(me, -60, 0);
            Engine.Sim.PlaceFighter(him, 60, 70);
            me.Yaw = 0;
            return new Game { World = world, Me = me, Him = him, Orders = ControlFns.NewOrders(), K = Play.Fresh() };
        }

        /// <summary>In his own frame: forward, up, left.</summary>
        private static double[] Local(Fighter fighter, double[] offset)
        {
            double[] forward = { JsMath.Cos(fighter.Yaw), 0, -JsMath.Sin(fighter.Yaw) };
            double[] left = { JsMath.Sin(fighter.Yaw), 0, JsMath.Cos(fighter.Yaw) };
            return new[] { Dot(offset, forward), offset[1], Dot(offset, left) };
        }

        private sealed class Worst
        {
            public double Knee, Foot, StepWidth, Elbow, Abduct, ElbowLeast = 180, ElbowMost;
            public override string ToString() => "{knee: " + Knee.ToString("F2") + ", foot: " + Foot.ToString("F2") + ", stepWidth: " + StepWidth.ToString("F2") + ", elbow: " + Elbow.ToString("F2")
                + ", abduct: " + Abduct.ToString("F2") + ", elbowLeast: " + ElbowLeast.ToString("F2") + ", elbowMost: " + ElbowMost.ToString("F2") + "}";
        }

        /// <summary>The worst of his run's spread over `seconds`: how far a knee, a foot, an elbow and a hand get out from his middle, the arms' abduction, the elbows' bend.</summary>
        private static Worst Spread(Game game, double seconds = 1.5)
        {
            var worst = new Worst();
            game.Step(seconds, (w, dt) =>
            {
                Fighter me = game.Me;
                double[] pelvis = At(me, P.Pelvis);
                foreach (string side in new[] { "l", "r" }) // js-for-of
                {
                    double sign = side == "l" ? 1 : -1;
                    double Out(int index) => sign * Local(me, Sub(At(me, index), pelvis))[2];
                    worst.Knee = Js.Max(worst.Knee, Out(Pt(side, "Knee")));
                    worst.Foot = Js.Max(worst.Foot, Out(Pt(side, "Foot")));
                    if (me.Weapon != null && me.Weapon.Held && (me.Intent.WeaponArms ?? new List<string>()).Contains(side)) continue;
                    if (me.Shield != null && side == "l") continue;
                    worst.Elbow = Js.Max(worst.Elbow, Out(Pt(side, "Elbow")));
                    double[] upper = Local(me, Sub(At(me, Pt(side, "Elbow")), At(me, Pt(side, "Shoulder"))));
                    worst.Abduct = Js.Max(worst.Abduct, JsMath.Atan2(sign * upper[2], JsMath.Hypot(upper[0], upper[1])) * Deg);
                    double bend = 180 - Angle(Sub(At(me, Pt(side, "Shoulder")), At(me, Pt(side, "Elbow"))), Sub(At(me, Pt(side, "Hand")), At(me, Pt(side, "Elbow"))));
                    worst.ElbowLeast = Js.Min(worst.ElbowLeast, bend);
                    worst.ElbowMost = Js.Max(worst.ElbowMost, bend);
                }
                worst.StepWidth = Js.Max(worst.StepWidth, Math.Abs(Local(me, Sub(At(me, P.LFoot), At(me, P.RFoot)))[2]));
            });
            return worst;
        }

        private static double RunPose(Fighter fighter) => fighter.RunPose ?? double.NaN;

        /// <summary>runstance.test.js:72.</summary>
        [Test]
        public void TheRunIsNotSpreadWide()
        {
            var cases = new (string Key, double Amount)[] { ("light", 1), ("light", 0.75), ("contender", 1), ("heavy", 1), ("samurai", 1), ("forger", 1), ("yari", 1), ("amateur", 0.7) };
            foreach (var (key, amount) in cases) // js-for-of
            {
                Game game = Field(key);
                game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = amount };
                game.Step(2.5);
                Assert.That(game.Me.RunMode, Is.EqualTo(true), key + ": running");
                Worst worst = Spread(game);
                double h = game.Me.Body.HeightM.Value;
                string label = key + " at " + amount + ": " + worst;
                Assert.That(worst.Knee < 0.15, Is.True, label + ": a knee no more than 15 cm out from his middle");
                Assert.That(worst.Foot < 0.12, Is.True, label + ": a foot no more than 12 cm out");
                Assert.That(worst.StepWidth < 0.15, Is.True, label + ": the step width a runner's");
                if (worst.ElbowMost > 0)
                {
                    Assert.That(worst.Elbow < 0.17 * h, Is.True, label + ": the elbows by his sides");
                    Assert.That(worst.Abduct < 22, Is.True, label + ": the arms not out from his sides");
                    Assert.That(worst.ElbowLeast > 50 && worst.ElbowMost < 130, Is.True, label + ": the elbows bent about a right angle, never straight");
                }
            }
            // The AI's run (no run mode: a man running to his place with no foe near) is the same run.
            Game ai = Field("light");
            ai.Step(0.3);
            void Run()
            {
                ai.Me.Running = true;
                ai.Me.Move = 1;
                ai.Me.GoTo = new[] { ai.Me.X[P.Pelvis * 3] + 10, 0, ai.Me.X[P.Pelvis * 3 + 2] };
            }
            ai.Step(2.5, (w, dt) => Run());
            Assert.That(RunPose(ai.Me) > 0.9, Is.True, "the AI man is in the run pose");
            double knee = 0;
            ai.Step(1, (w, dt) =>
            {
                Run();
                double[] pelvis = At(ai.Me, P.Pelvis);
                foreach (var (side, sign) in new[] { ("l", 1.0), ("r", -1.0) }) knee = Js.Max(knee, sign * Local(ai.Me, Sub(At(ai.Me, Pt(side, "Knee")), pelvis))[2]); // js-for-of
            });
            Assert.That(knee < 0.15, Is.True, "the AI runner's knees under him (" + knee.ToString("F2") + " m)");
        }

        /// <summary>runstance.test.js:107.</summary>
        [Test]
        public void TheStickPushedFurtherRunsHimFaster()
        {
            ControlStick stick = Play.C.Control.Stick;
            var speeds = new List<(double Amount, double Speed, bool? Run, Fighter Me, World World)>();
            foreach (double amount in new[] { 0.2, 0.4, stick.FullFrom, stick.RunFrom, 0.75, 0.9, 1 }) // js-for-of
            {
                Game game = Field("forger");
                game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = amount };
                game.Step(3);
                double from = At(game.Me, P.Pelvis)[0];
                game.Step(1.5);
                speeds.Add((amount, (At(game.Me, P.Pelvis)[0] - from) / 1.5, game.Me.RunMode, game.Me, game.World));
            }
            string all = string.Join(", ", speeds.ConvertAll(s => s.Amount + ": " + s.Speed.ToString("F2")));
            for (int index = 1; index < speeds.Count; index += 1)
                Assert.That(speeds[index].Speed > speeds[index - 1].Speed + 0.1, Is.True, "faster further out: " + all + " m/s");
            Fighter me = speeds[0].Me;
            World world = speeds[0].World;
            Assert.That(speeds[0].Speed < 0.8, Is.True, "a slight push is a slow walk (" + speeds[0].Speed.ToString("F2") + " m/s)");
            Assert.That(speeds[2].Run, Is.EqualTo(false), "the walk is a walk");
            Assert.That(speeds[3].Run, Is.EqualTo(true), "past the threshold, a run");
            Assert.That(Math.Abs(speeds[3].Speed / GaitFns.JogSpeed(world, me) - 1) < 0.15, Is.True, "at the threshold, a jog (" + speeds[3].Speed.ToString("F2") + " against " + GaitFns.JogSpeed(world, me).ToString("F2") + " m/s)");
            Assert.That(Math.Abs(speeds[speeds.Count - 1].Speed / GaitFns.RunSpeed(world, me, true) - 1) < 0.1, Is.True, "full throw, his sprint (" + speeds[speeds.Count - 1].Speed.ToString("F2") + " against " + GaitFns.RunSpeed(world, me, true).ToString("F2") + " m/s)");
            // The keys: W a walk at the walk's full pace, Shift his sprint, as before.
            ControlStickInput keys = ControlFns.KeyStick(Play.C, new[] { "w" }, new double[] { 1, 0 }, new double[] { 0, 1 });
            Assert.That(keys.Amount, Is.EqualTo(stick.FullFrom));
            Assert.That(ControlFns.KeyStick(Play.C, new[] { "w" }, new double[] { 1, 0 }, new double[] { 0, 1 }, true).Amount, Is.EqualTo(1));
        }

        /// <summary>runstance.test.js:132.</summary>
        [Test]
        public void AJogCostsLessBreathThanASprint()
        {
            double Used(double amount)
            {
                Game game = Field("forger");
                game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = amount };
                game.Step(4);
                return 1 - game.Me.Stamina;
            }
            double jog = Used(0.7);
            double sprint = Used(1);
            Assert.That(jog < sprint * 0.7, Is.True, "a jog " + jog.ToString("F4") + ", a sprint " + sprint.ToString("F4"));
        }

        /// <summary>runstance.test.js:144.</summary>
        [Test]
        public void ASwordIsCarriedAtTheWaistInARun()
        {
            foreach (string key in new[] { "samurai", "forger", "knight" }) // js-for-of
            {
                Game game = Field(key, "heavy");
                Fighter me = game.Me, him = game.Him;
                Assert.That(WeaponIntentFns.CarryKind(T, me.Weapon.Spec), Is.EqualTo("waist"), key + ": " + me.Weapon.Spec.Label + " is carried at the waist");
                // The enemy stands 0.9 m beside the line he runs, 5 m on.
                Engine.Sim.PlaceFighter(him, -54, 0.9);
                him.Yaw = Math.PI;
                game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = 1 };
                bool stopped = false;
                double worstHand = double.NegativeInfinity, worstTip = double.NegativeInfinity, nearest = double.PositiveInfinity;
                game.Step(2.2, (w, dt) =>
                {
                    if (me.RunMode != true) stopped = true;
                    double[] pelvis = At(me, P.Pelvis);
                    nearest = Js.Min(nearest, JsMath.Hypot(him.X[P.Pelvis * 3] - pelvis[0], him.X[P.Pelvis * 3 + 2] - pelvis[2]));
                    if (RunPose(me) > 0.9)
                    {
                        double[] hand = At(me, Pt(me.Weapon.Main, "Hand"));
                        worstHand = Js.Max(worstHand, hand[1] - pelvis[1]);
                        worstTip = Js.Max(worstTip, me.Weapon.Tip[1] - hand[1]);
                    }
                });
                Assert.That(nearest < 1.3, Is.True, key + ": he passed the enemy (" + nearest.ToString("F2") + " m)");
                Assert.That(stopped, Is.EqualTo(false), key + ": the run went on past the enemy");
                Assert.That(Math.Abs(JsMath.Sin(me.Yaw)) < 0.2, Is.True, key + ": still facing his way, not turned to the enemy");
                Assert.That(worstHand < 0.08, Is.True, key + ": the sword hand at the waist (" + worstHand.ToString("F2") + " m above the hips at most)");
                Assert.That(worstTip < -0.2, Is.True, key + ": the blade down along the thigh (tip " + worstTip.ToString("F2") + " m from the hand)");
                if (me.Weapon.Spec.Hands != "one") Assert.That(me.Intent.TwoHanded, Is.EqualTo(false), key + ": a two-hander carried in the one hand");
                // Let go of the stick: he stops, and the weapon comes up to the guard.
                double Hand() => At(me, Pt(me.Weapon.Main, "Hand"))[1] - At(me, P.Pelvis)[1];
                double low = Hand();
                game.Orders.Stick = null;
                // (The stop is the gait's, sitting back into the brake until he has stopped, physics.js brakesFromGait; then the guard.)
                game.Step(2);
                Assert.That(me.RunMode, Is.EqualTo(false));
                Assert.That(RunPose(me) < 0.05, Is.True, key + ": out of the run pose");
                Assert.That(Hand() > low + 0.1, Is.True, key + ": the weapon up in the guard (" + low.ToString("F2") + " -> " + Hand().ToString("F2") + " m over the hips)");
            }
        }

        /// <summary>runstance.test.js:185.</summary>
        [Test]
        public void ASpearIsCarriedAtTheReadyInARun()
        {
            foreach (string key in new[] { "yari", "mingSpear", "naginata" }) // js-for-of
            {
                Game game = Field(key);
                Fighter me = game.Me;
                Assert.That(WeaponIntentFns.CarryKind(T, me.Weapon.Spec), Is.EqualTo("pole"));
                game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = 1 };
                game.Step(2.5);
                var rise = new List<double>();
                game.Step(1, (w, dt) =>
                {
                    double[] dir = Local(me, me.Weapon.Dir);
                    rise.Add(JsMath.Atan2(dir[1], JsMath.Hypot(dir[0], dir[2])) * Deg);
                    Assert.That(dir[0] > 0.6, Is.True, key + ": the point forward (" + dir[0].ToString("F2") + "," + dir[1].ToString("F2") + "," + dir[2].ToString("F2") + ")");
                });
                double least = double.PositiveInfinity, most = double.NegativeInfinity;
                foreach (double r in rise) { least = Js.Min(least, r); most = Js.Max(most, r); } // js-for-of
                Assert.That(least > 15 && most < 45, Is.True, key + ": the shaft " + least.ToString("F0") + "-" + most.ToString("F0") + " degrees up");
                Assert.That(most - least < 12, Is.True, key + ": it rides steady, not swung with the stride");
                double[] pelvis = At(me, P.Pelvis);
                double[] hand = At(me, Pt(me.Weapon.Main, "Hand"));
                double handle = me.Weapon.Spec.Handle ?? double.NaN;
                double[] butt = Sub(hand, new[] { me.Weapon.Dir[0] * handle, me.Weapon.Dir[1] * handle, me.Weapon.Dir[2] * handle });
                Assert.That(Local(me, Sub(butt, pelvis))[0] < 0.1, Is.True, key + ": the butt at or behind his hips");
            }
        }

        /// <summary>runstance.test.js:209.</summary>
        [Test]
        public void HowWeaponsAreCarried()
        {
            var kinds = new OrderedMap<string, string>();
            foreach (string kind in new[] { "katana", "armingSword", "longsword", "dagger", "gladius", "saber", "pistol", "bat", "yari", "naginata", "spear", "staff", "trident", "matchlock", "banner", "odachi", "kanabo", "yumi", "compositeBow" }) // js-for-of
                kinds[kind] = WeaponIntentFns.CarryKind(T, T.Weapons.Weapons[kind]);
            var expected = new OrderedMap<string, string>
            {
                ["katana"] = "waist", ["armingSword"] = "waist", ["longsword"] = "waist", ["dagger"] = "waist", ["gladius"] = "waist", ["saber"] = "waist", ["pistol"] = "waist", ["bat"] = "waist",
                ["yari"] = "pole", ["naginata"] = "pole", ["spear"] = "pole", ["staff"] = "pole", ["trident"] = "pole",
                ["matchlock"] = "shoulder", ["banner"] = "shoulder", ["odachi"] = "shoulder", ["kanabo"] = "shoulder", ["yumi"] = "shoulder", ["compositeBow"] = "waist",
            };
            Assert.That(kinds, Is.EqualTo(expected));
        }

        /// <summary>runstance.test.js:218.</summary>
        [Test]
        public void HisRunIsHisLegs()
        {
            // (Each fed to the same share of fat: what differs is the muscle the training has put on him, or the fat on the same muscle.)
            double TopAt(double exercise, double fat)
            {
                BodyInputs inputs = BodyInputs.JsWith(BodyInputsClone.Of(BodyFixture.T.Body.Presets["amateur"]), ("exercise", exercise));
                BodyModel body = BodyFixture.Build(BodyInputs.JsWith(inputs, ("calories", Physiology.CaloriesForBodyFat(BodyFixture.T, inputs, fat))));
                return GaitFns.GaitBodyOf(BodyFixture.T.Config, body).Top;
            }
            double trained = TopAt(0.9, 0.15);
            double idle = TopAt(0.1, 0.15);
            Assert.That(trained > idle * 1.1, Is.True, "trained " + trained.ToString("F2") + " against idle " + idle.ToString("F2") + " m/s");
            double fat = TopAt(0.5, 0.35);
            double lean = TopAt(0.5, 0.15);
            Assert.That(fat < lean * 0.95, Is.True, "more fat: " + fat.ToString("F2") + " against " + lean.ToString("F2") + " m/s");
        }
    }
}
