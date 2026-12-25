using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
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
    /// Slice B1b (D35: player control held to behaviour parity): test/playercombat.test.js whole, its cases, assertions and tolerances as they are.
    /// The player's combat controls (control.js), driven as the on-screen buttons drive them: the stick (`orders.stick`), a tap of the attack pad
    /// (`orders.requests`, as fightui/kit.js throwMove) and the guard held (`orders.guard`, as touch.js).
    /// </summary>
    public class PlayerCombatTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Game
        {
            public World World;
            public ControlOrders Orders;
            public Fighter Me;
            public Fighter Him;
            public Action<double, Action> StepEach;
            public void Step(double seconds) => StepEach(seconds, null);
        }

        /// <summary>Red played (at `skill`, else his own), blue (`blue`) still or (`fights`) left to the AI, `distance` m apart.</summary>
        private static Game Bout(string red, double distance, string blue = "light", bool fights = false, uint seed = 4, double? skill = null)
        {
            BodyInputs played = BodyInputsClone.Of(T.Body.Presets[red]);
            if (skill != null)
            {
                played.Skill = skill.Value;
                played.SetKey("skill");
            }
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = played, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[blue]), Corner = "blue" },
            };
            // (armycost.js kitLevel is the content's and not ported: each side here is one man, so sidegeneral.js picks him whatever his level.)
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = seed }));
            Engine.Sim.PlaceFighter(world.Fighters[0], -distance / 2);
            Engine.Sim.PlaceFighter(world.Fighters[1], distance / 2);
            var orders = new ControlOrders();
            Fighter me = world.Fighters[0];
            ControlPlay k = Play.Fresh();
            var still = fights ? new OrderedSet<double> { 0 } : new OrderedSet<double> { 0, 1 };
            var game = new Game { World = world, Orders = orders, Me = me, Him = world.Fighters[1] };
            game.StepEach = (seconds, each) => Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                each?.Invoke();
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, still);
                ControlFns.DirectFighter(k, current, me, orders, dt);
            });
            return game;
        }

        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2]);

        private static void Tap(Game game, string move, string zone = "body") =>
            game.Orders.Requests.Add(new ControlRequest { Move = move, Zone = zone, Strength = "quick", At = game.World.Time });

        private static SimEvent Struck(Game game) =>
            game.World.Events.FirstOrDefault(e => e.Attacker == game.Me.Id && (e.Kind == "landed" || e.Kind == "blocked"));

        private static string F2(double x) => Js.ToFixed(x, 2);

        private sealed class RunningThrust
        {
            public Punch ReadiedPunch;
            public bool? ReadiedRunning;
            public SimEvent Hit;
            public bool? RunningAtHit;
        }

        /// <summary>Run at him across the ring, the thrust tapped half a second into the run; the blow and whether he was running when it met him.</summary>
        private static RunningThrust Run()
        {
            Game game = Bout("spear", 12);
            game.Step(0.5);
            game.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = 1 };
            game.Step(0.5);
            Assert.That(game.Me.RunMode == true && Apart(game.Me, game.Him) > 3.5, Is.True, "running, his man " + F2(Apart(game.Me, game.Him)) + " m off");
            Tap(game, "spearThrust");
            game.Step(1.0 / 60);
            var result = new RunningThrust { ReadiedPunch = game.Me.Punch, ReadiedRunning = game.Me.RunMode };
            for (int index = 0; index < 180 && result.Hit == null; index += 1)
            {
                game.Step(1.0 / 60);
                result.Hit = Struck(game);
                result.RunningAtHit = game.Me.RunMode;
            }
            return result;
        }

        [Test]
        public void ARunningStrikeTappedInARunIsReadiedTheRunGoesOnAndItIsMadeAsHeComesIntoReach()
        {
            RunningThrust run = Run();
            Assert.That(run.ReadiedPunch, Is.Null, "out of reach it waits: not thrown at once into the air");
            Assert.That(run.ReadiedRunning, Is.EqualTo(true), "and the run goes on");
            Assert.That(run.Hit, Is.Not.Null, "the thrust meets him");
            Assert.That(run.RunningAtHit, Is.EqualTo(true), "still running as it lands");
        }

        [Test]
        public void ARunningStrikeCarriesTheRunTheThrustMeetsHimFasterThanTheSameThrustStanding()
        {
            SimEvent hit = Run().Hit;
            Game standing = Bout("spear", 2.2);
            standing.Step(0.5);
            Tap(standing, "spearThrust");
            SimEvent still = null;
            for (int index = 0; index < 90 && still == null; index += 1)
            {
                standing.Step(1.0 / 60);
                still = Struck(standing);
            }
            Assert.That(still, Is.Not.Null, "standing, the thrust meets him too");
            Assert.That(hit.Speed > 1.5 * still.Speed, Is.True, "running " + F2(hit.Speed ?? double.NaN) + " m/s against standing " + F2(still.Speed ?? double.NaN) + " m/s");
        }

        [Test]
        public void TheBladeCarriesTheBodyTheArmsOwnSpeedIsCappedTheRunsIsOnTopOfIt()
        {
            Fighter me = Bout("spear", 3).Me;
            int hand = P.RHand;
            double top = me.Body.TopSpeed[hand] * 1.15;
            me.RootVelocity = new double[] { 5, 0 };
            me.V[hand * 3] = 5 + 0.5 * top;
            me.V[hand * 3 + 1] = 0;
            me.V[hand * 3 + 2] = 0;
            Assert.That(Math.Abs(WeaponPose.HandVelocityOf(me, hand)[0] - (5 + 0.5 * top)) < 1e-9, Is.True, "under the cap: all of it");
            me.V[hand * 3] = 5 + 2 * top;
            Assert.That(Math.Abs(WeaponPose.HandVelocityOf(me, hand)[0] - (5 + top)) < 1e-9, Is.True, "over it: the arm capped, the run added");
        }

        [Test]
        public void ALongWeaponGivesGroundToKeepHisManOutAtItsHeadUnlessTheStickIsPushedAtHimASwordDoesNot()
        {
            double Inside(Game game) => (game.Me.Body.Reach ?? double.NaN) + (game.Me.Weapon.Spec.StrikeFrom ?? double.NaN) + game.Him.Body.Lengths.HeadRadius;
            Game idle = Bout("naginata", 1.3);
            Assert.That(Apart(idle.Me, idle.Him) < Inside(idle), Is.True, "he starts inside the naginata's blade");
            idle.Step(1.5);
            Assert.That(Apart(idle.Me, idle.Him) >= Inside(idle), Is.True, "the stick idle, he stepped back out to it (" + F2(Apart(idle.Me, idle.Him)) + " m)");
            Game locked = Bout("naginata", 1.3);
            locked.Orders.Lock = 1;
            locked.Step(1.5);
            Assert.That(Apart(locked.Me, locked.Him) >= Inside(locked), Is.True, "locked on, the same");
            Game pushed = Bout("naginata", 1.6);
            pushed.Orders.Stick = new ControlStickInput { Dir = new double[] { 1, 0 }, Amount = 0.4 };
            pushed.Step(1.5);
            Assert.That(Apart(pushed.Me, pushed.Him) < 1.2, Is.True, "the stick pushed at him: he closes, as the player asks");
            Game sword = Bout("samurai", 1.3);
            sword.Step(1.5);
            Assert.That(Math.Abs(Apart(sword.Me, sword.Him) - 1.3) < 0.15, Is.True, "a katana (its edge from the hilt) stays where it is");
        }

        [Test]
        public void TheGuardHeldCostsBreathLetDownHeGetsItBack()
        {
            Game game = Bout("samurai", 3);
            game.Step(0.5);
            double fresh = game.Me.Stamina;
            game.Orders.Guard = true;
            game.Step(5);
            double held = game.Me.Stamina;
            Assert.That(held < fresh - 0.03, Is.True, "5 s of guard: " + Js.ToFixed(fresh, 3) + " to " + Js.ToFixed(held, 3));
            Assert.That(game.Me.GuardHeld, Is.EqualTo(true));
            game.Orders.Guard = false;
            game.Step(2);
            Assert.That(game.Me.Stamina > held, Is.True, "down again, he recovers");
            Assert.That(game.Me.GuardHeld, Is.EqualTo(false));
        }

        [Test]
        public void EachBlowTakenOnTheGuardCostsBreathByItsEnergy()
        {
            Game game = Bout("samurai", 3);
            game.Orders.Guard = true;
            game.Step(1);
            double before = game.Me.Stamina;
            var blocked = new SimEvent { Time = game.World.Time, Kind = "blocked", Attacker = 1, Defender = 0, Energy = 100, Effects = new List<string>() };
            blocked.JsKeysFrom("time", "kind", "attacker", "defender", "energy", "effects");
            game.World.Events.Add(blocked);
            game.Step(1.0 / 60);
            ControlGuard guard = Play.C.Control.Guard;
            double aerobic = game.Me.Body.Aerobic ?? double.NaN;
            double hold = guard.StaminaPerSecond / 60 / aerobic;
            double blow = 100 * guard.PerJoule / aerobic;
            double lost = before - game.Me.Stamina;
            Assert.That(Math.Abs(lost - hold - blow) < 0.003, Is.True, "a 100 J blow: " + Js.ToFixed(lost, 4) + " lost, " + Js.ToFixed(hold + blow, 4) + " expected (less a little recovery)");
        }

        [Test]
        public void TheGuardHeldStopsMostBlowsItGoesOntoTheLineOfEachOneAsWellAsHeIsTrainedToReadIt()
        {
            // (Shares of the blows thrown at him: open, one that lands may end it.)
            (double Share, int Blocked) Landed(bool guard, double skill)
            {
                int blows = 0;
                int count = 0;
                int blocked = 0;
                // (Eight bouts each way: over four the shares moved by more than the rule's margin with any change in how the bouts went.)
                foreach (uint seed in new uint[] { 1, 2, 3, 4, 5, 6, 7, 8 }) // js-for-of
                {
                    Game game = Bout("samurai", 2.5, blue: "samurai", fights: true, seed: seed, skill: skill);
                    game.Orders.Lock = 1;
                    game.Orders.Guard = guard;
                    var thrown = new HashSet<Punch>(new ByReference<Punch>());
                    // (Put up and let down again, as a man does: a weapon's guard held on gives at WORLD.deflect holdFor, physics/deflect.js.)
                    game.StepEach(12, () =>
                    {
                        if (guard) game.Orders.Guard = game.World.Time % 1.3 < 0.9;
                        if (game.Him.Punch?.Target == 0) thrown.Add(game.Him.Punch);
                    });
                    blows += thrown.Count;
                    count += game.World.Events.Count(e => e.Kind == "landed" && e.Defender == 0);
                    blocked += game.World.Events.Count(e => (e.Kind == "parry" || e.Kind == "deflect") && e.Fighter == 0 || e.Kind == "bladeBlock" && e.Attacker == 0 || e.Kind == "blocked" && e.Defender == 0);
                }
                return ((double)count / blows, blocked);
            }
            var open = Landed(false, 0.9);
            var guarded = Landed(true, 0.9);
            var untrained = Landed(true, 0.1);
            string shares = "landed on him: " + F2(open.Share) + " open, " + F2(guarded.Share) + " guarded at skill 0.9, " + F2(untrained.Share) + " at 0.1";
            Assert.That(guarded.Share * 2.5 <= open.Share, Is.True, shares);
            Assert.That(guarded.Blocked > open.Blocked, Is.True, "met on the guard: " + guarded.Blocked.ToString(CultureInfo.InvariantCulture) + ", against " + open.Blocked.ToString(CultureInfo.InvariantCulture) + " open");
            // (Raised again and again, the man played has his deflect windows, and a blow in one is turned however well his character
            // reads it (the press is the player's reading); the reading still puts the trained man's blade where the rest come.)
            Assert.That(untrained.Share + 0.02 >= guarded.Share, Is.True, shares);   // (within 0.02 since the big deflect holds the foe still: 0.15 against 0.14, owner 12-18 "dash")
        }

        [Test]
        public void SpentTheGuardIsNoLongerBroughtOntoTheBlowItIsHeldWhereItIs()
        {
            HashSet<double?> Watch(bool spent)
            {
                Game game = Bout("samurai", 2.5, blue: "samurai", fights: true, seed: 1);
                game.Orders.Lock = 1;
                game.Orders.Guard = true;
                var froms = new HashSet<double?>();
                game.StepEach(8, () =>
                {
                    if (spent) game.Me.Stamina = Play.C.Control.Guard.SpentBelow - 0.2;
                    if (game.Him.Punch != null && game.Me.Defence != null) froms.Add(game.Me.Defence.From);
                });
                return froms;
            }
            Assert.That(Watch(false).Contains(1), Is.True, "with breath, the block goes to meet his blows");
            Assert.That(!Watch(true).Contains(1), Is.True, "spent, it does not");
        }

        [Test]
        public void HeStrikesFromTheGuardAndTheGuardIsBackUpAfter()
        {
            Game game = Bout("samurai", 1.8);
            game.Orders.Lock = 1;
            game.Orders.Guard = true;
            game.Step(1);
            Assert.That(game.Me.Defence?.Name, Is.EqualTo("weaponBlock"));
            Tap(game, "kesagiri");
            game.Step(1.0 / 60);
            Assert.That(game.Me.Punch?.TypeValue, Is.EqualTo("kesagiri"), "the cut is made with the guard held");
            game.Step(1.2);
            Assert.That(game.Me.Punch, Is.Null);
            Assert.That(Struck(game), Is.Not.Null, "and it met him");
            Assert.That(game.Me.Defence?.Name, Is.EqualTo("weaponBlock"), "the guard is back up");
            Assert.That(T.Config.World.GuardHeld.Recovery < 1, Is.EqualTo(true));
        }

        /// <summary>A JS Set of objects: by identity.</summary>
        private sealed class ByReference<TItem> : IEqualityComparer<TItem> where TItem : class
        {
            public bool Equals(TItem a, TItem b) => ReferenceEquals(a, b);
            public int GetHashCode(TItem item) => RuntimeHelpers.GetHashCode(item);
        }
    }
}
