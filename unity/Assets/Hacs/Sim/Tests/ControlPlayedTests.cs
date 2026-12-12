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
    /// Slice B1b (D35: player control held to behaviour parity): test/control.test.js's played cases, their assertions and tolerances as they are
    /// (B1a's ControlPortedTests holds "the stick" and "the attack pad"; the two "gestures" cases wait on gesture.js, the page's). A bout with red
    /// played: the AI thinks for blue only (or for nobody: `still`), the orders drive red. (The source's `{ distance }` to createWorld is an option
    /// createWorld does not read: physics.js:2321; the men stand where createWorld puts them, here as there.)
    /// </summary>
    public class ControlPlayedTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        // (The content's measures createWorld reads, the ported armycost.js kitLevel among them: B-CEN, as B3-T's tests take them.)
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Played
        {
            public World World;
            public ControlOrders Orders;
            public Fighter Me;
            public Fighter Him;
            public ControlPlay K;
            public Action<double> Step;
        }

        private static BodyInputs Preset(string key) => T.Body.Presets[key];

        /// <summary>`Object.values(PRESETS).find((preset) => preset.style === style)`.</summary>
        private static BodyInputs PresetOfStyle(string style)
        {
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int i = 0; i < presets.Count; i++)
                if (presets.ValueAt(i).Style == style) return presets.ValueAt(i);
            return null;
        }

        private static Played PlayedBout(BodyInputs red, BodyInputs blue, uint seed = 1, bool still = false)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(red), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(blue), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = seed }));
            var orders = new ControlOrders();
            ControlPlay k = Play.Fresh();
            var thinking = still ? new OrderedSet<double> { 0, 1 } : new OrderedSet<double> { 0 };
            var bout = new Played { World = world, Orders = orders, Me = world.Fighters[0], Him = world.Fighters[1], K = k };
            bout.Step = seconds => Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, thinking);
                ControlFns.DirectFighter(k, current, current.Fighters[0], orders, dt);
            });
            return bout;
        }

        private static double Apart(Fighter a, Fighter b) => JsMath.Hypot(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2]);

        private static double[] PointOf(Fighter f, int index) => Fighters.Point(f.X, index);

        private static string F2(double x) => Js.ToFixed(x, 2);

        [Test]
        public void LockedOnAndLeftAloneHeHoldsHisOwnRangeABoxerCloseASpearmanOutAtHisPointAGunmanBack()
        {
            foreach (var (key, near, far) in new[] { ("heavy", 0.6, 1.3), ("mingSpear", 1.6, 2.8), ("handgun", 2.6, 4.5) }) // js-for-of
            {
                Played b = PlayedBout(Preset(key), Preset("light"), still: true);
                b.Orders.Lock = (int)b.Him.Id;
                b.Step(4);
                double distance = Apart(b.Me, b.Him);
                Assert.That(distance > near && distance < far, Is.True, key + ": " + F2(distance) + " m (holds " + F2(ControlFns.HoldDistance(Play.C, T, b.Me, b.Him)) + ")");
                Assert.That(b.Me.Focus, Is.EqualTo((double?)b.Him.Id), "his man is the one locked");
                Assert.That(b.World.Time > 3.9, Is.True);
            }
        }

        [Test]
        public void TheStickMovesHimTheWayItPointsFasterTheFurtherItGoesUnlockedHeTurnsThatWay()
        {
            Played b = PlayedBout(Preset("heavy"), Preset("light"), still: true);
            double[] start = PointOf(b.Me, P.Pelvis);
            // (A slow walk: the walk's range is now the stick's first 0.55, and 0.5 nearly its full pace.)
            b.Orders.Stick = new ControlStickInput { Dir = new double[] { 0, 1 }, Amount = 0.3 };
            b.Step(1.5);
            double walked = PointOf(b.Me, P.Pelvis)[2] - start[2];
            b.Orders.Stick = new ControlStickInput { Dir = new double[] { 0, 1 }, Amount = 1 };
            double middle = PointOf(b.Me, P.Pelvis)[2];
            b.Step(1.5);
            double ran = PointOf(b.Me, P.Pelvis)[2] - middle;
            Assert.That(walked > 0.3, Is.True, "walked " + F2(walked) + " m along +z");
            Assert.That(ran > walked * 1.3, Is.True, "the full stick goes further (" + F2(ran) + " m)");
            Assert.That(Math.Abs(JsMath.Sin(b.Me.Yaw) + 1) < 0.3, Is.True, "faces the way he goes (+z is yaw −π/2)");
        }

        [Test]
        public void AnAttackLinePicksAMoveOfHisOwnStyleThatFitsIt()
        {
            Played b = PlayedBout(Preset("light"), Preset("heavy"));
            AttackChoice high = ControlFns.ChooseAttack(b.World, b.Me, b.Him, "high");
            Assert.That(T.Moves.All[high.Move].Zones.Contains("head") && high.Zone == "head", Is.True, high.Move);
            AttackChoice low = ControlFns.ChooseAttack(b.World, b.Me, b.Him, "low");
            Assert.That(low.Zone, Is.EqualTo("legs"), "a kickboxer kicks low (" + low.Move + ")");
            AttackChoice heavy = ControlFns.ChooseAttack(b.World, b.Me, b.Him, "mid", "heavy");
            Assert.That(heavy.Heavy, Is.True);
            AttackChoice combo = ControlFns.ChooseAttack(b.World, b.Me, b.Him, "high", "combo");
            Assert.That(combo.Combo != null && combo.Combo.Length >= 1, Is.True, "a combination follows the opener");
            Played sword = PlayedBout(Preset("samurai"), Preset("heavy"));
            AttackChoice cut = ControlFns.ChooseAttack(sword.World, sword.Me, sword.Him, "high");
            Assert.That(T.Moves.All[cut.Move].Reach, Is.EqualTo("weapon"), "a swordsman uses the sword (" + cut.Move + ")");
            AttackChoice lunge = ControlFns.ChooseAttack(sword.World, sword.Me, sword.Him, "lunge");
            Assert.That((T.Moves.All[lunge.Move].Step ?? 0) > 0 || T.Moves.All[lunge.Move].Kind == "rush", Is.True, "the edge of the screen lunges (" + lunge.Move + ")");
        }

        [Test]
        public void ATapAlwaysStrikesAtOnceTheWayItPointsAtEmptyAirOrAtTheManStandingThere()
        {
            Played b = PlayedBout(Preset("samurai"), Preset("light"), still: true);
            double[] hips = PointOf(b.Me, P.Pelvis);
            // Off to his side, nobody there: a swing anyway, and he turns to it.
            double[] air = { hips[0], 1.3, hips[2] + 1 };
            b.Orders.Requests.Add(new ControlRequest { Point = air, Strength = "quick", At = b.World.Time });
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch, Is.Not.Null, "thrown the moment it was asked");
            Assert.That(b.Me.Punch.Target, Is.Null, "at nobody");
            Assert.That(T.Moves.All[b.Me.Punch.TypeValue].Reach, Is.EqualTo("weapon"), "a swordsman swings his sword");
            b.Step(0.5);
            double[] facing = { JsMath.Cos(b.Me.Yaw), -JsMath.Sin(b.Me.Yaw) };
            Assert.That(facing[1] > 0.5, Is.True, "he turned to the place (" + F2(facing[0]) + "," + F2(facing[1]) + ")");
            b.Step(1);
            // At the man's head: aimed at him, high.
            b.Orders.Requests.Add(new ControlRequest { Point = PointOf(b.Him, P.Head), Strength = "quick", At = b.World.Time });
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch?.Target, Is.EqualTo((double?)b.Him.Id));
        }

        [Test]
        public void PressAndHoldAShoveAtAManStandingAManOnTheFloorIsHeldDown()
        {
            Played b = PlayedBout(PresetOfStyle("sumo"), Preset("light"), still: true);
            b.Orders.Lock = (int)b.Him.Id;
            b.Step(3);
            b.Orders.Holds = new List<double[]> { PointOf(b.Him, P.Pelvis) };
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch != null && T.Moves.All[b.Me.Punch.TypeValue].Push == true, Is.True, "a shove (" + b.Me.Punch?.TypeValue + ")");
            b.Step(1);
            b.Him.State = "down";
            b.Him.MotorScale = 0;
            b.Him.DownTimer = 10;
            b.Orders.Holds = new List<double[]> { PointOf(b.Him, P.Pelvis) };
            b.Step(2);
            Assert.That(b.Me.Pin != null && b.Me.Pin.Target == b.Him.Id, Is.True, "he went to him and took hold");
            Assert.That(b.World.Time > 5, Is.True);
        }

        [Test]
        public void TheGuardHeldStaysUpATapOfItGetsOutOfTheWay()
        {
            Played b = PlayedBout(Preset("samurai"), Preset("light"), still: true);
            b.Orders.Guard = true;
            b.Step(0.6);
            Assert.That(b.Me.Defence?.Name, Is.EqualTo("weaponBlock"), "a swordsman blocks with his sword");
            // (Held on past WORLD.deflect holdFor, a weapon's guard gives: physics/deflect.js.)
            b.Step(T.Config.World.Deflect.HoldFor);
            Assert.That(b.Me.Defence?.Name, Is.Not.EqualTo("weaponBlock"), "held past its time, his arms come down");
            b.Orders.Guard = false;
            b.Step(1);
            b.Orders.Evasions = new List<double> { 1 };
            b.Step(1.0 / 60);
            Assert.That(b.Me.Defence?.Name, Is.EqualTo("stepBack"));
        }

        [Test]
        public void TheSpecialButtonReloadAnEmptyGunFireALoadedOnePickUpAWeaponAtHisFeetClinchUpClose()
        {
            Played gun = PlayedBout(Preset("matchlock"), Preset("light"), still: true);
            gun.Orders.Lock = (int)gun.Him.Id;
            gun.Step(0.2);
            Assert.That(ControlFns.ContextAction(gun.K, gun.World, gun.Me), Is.EqualTo("fire"));
            gun.Me.Weapon.Loaded = false;
            Assert.That(ControlFns.ContextAction(gun.K, gun.World, gun.Me), Is.EqualTo("reload"));
            Assert.That(ControlFns.DoAction(gun.K, gun.World, gun.Me, "reload") && gun.Me.Reloading == true, Is.True);
            Played sumo = PlayedBout(PresetOfStyle("sumo"), Preset("light"), still: true);
            Assert.That(ControlFns.ContextAction(sumo.K, sumo.World, sumo.Me), Is.Null, "nothing to do from across the ring");
            sumo.Orders.Lock = (int)sumo.Him.Id;
            sumo.Step(4.5);
            Assert.That(ControlFns.ContextAction(sumo.K, sumo.World, sumo.Me), Is.EqualTo("clinch"), "up close, a clinch");
            Assert.That(ControlFns.DoAction(sumo.K, sumo.World, sumo.Me, "clinch"), Is.True);
            string held = null;
            for (int tick = 0; tick < 60 && held == null; tick += 1)
            {
                sumo.Step(1.0 / 60);
                if (sumo.Me.Clinch != null) held = ControlFns.ContextAction(sumo.K, sumo.World, sumo.Me);
            }
            Assert.That(held, Is.EqualTo("throw"), "he stepped in and took hold; a sumo holding on can throw");
            Played disarmed = PlayedBout(Preset("samurai"), Preset("light"), still: true);
            double[] feet = PointOf(disarmed.Me, P.Pelvis).Select((value, axis) => axis == 1 ? 0.03 : value + 0.6).ToArray();
            var laid = new Debris { Id = disarmed.World.Debris.Count, Kind = "weapon", Weapon = "katana", X = feet, Resting = true, Taken = false };
            laid.JsKeysFrom("id", "kind", "weapon", "x", "resting", "taken");
            disarmed.World.Debris.Add(laid);
            disarmed.Me.Weapon.Held = false;
            Assert.That(ControlFns.ContextAction(disarmed.K, disarmed.World, disarmed.Me), Is.EqualTo("pickUp"));
            Assert.That(Play.C.Control.PickupFrom > 1, Is.True);
            // His weapon lost, he draws his sidearm; his own weapon on the floor is still offered, and taken up the sidearm goes back in its sheath.
            Played knight = PlayedBout(Preset("knight"), Preset("light"), still: true);
            Arms.DropWeapon(knight.World, knight.Me, "dropped", new double[] { 0.5, 0, 0 });
            Assert.That(knight.Me.Weapon?.Kind, Is.EqualTo("dagger"), "the dagger drawn");
            string offered = null;
            for (int tick = 0; tick < 40 && offered != "pickUp"; tick += 1)
            {
                knight.Step(0.1);
                offered = ControlFns.ContextAction(knight.K, knight.World, knight.Me);
            }
            Assert.That(offered, Is.EqualTo("pickUp"), "his sword on the floor, offered over the dagger");
            Assert.That(ControlFns.DoAction(knight.K, knight.World, knight.Me, "pickUp"), Is.True);
            for (int tick = 0; tick < 40 && knight.Me.Weapon?.Kind == "dagger"; tick += 1) knight.Step(0.1);
            Assert.That(knight.Me.Weapon?.Kind, Is.EqualTo("longsword"), "the sword taken up again");
            Assert.That(knight.World.Debris.Count(debris => debris.Weapon == "dagger"), Is.EqualTo(0), "the dagger sheathed, not thrown down");
        }

        [Test]
        public void APadAttackGoesAtHisManInReachAndIntoTheAirBeforeHimWhenNobodyIsThere()
        {
            Played b = PlayedBout(Preset("heavy"), Preset("light"), still: true);
            b.Orders.Requests.Add(new ControlRequest { Move = "cross", Zone = "head", Strength = "quick", At = b.World.Time });
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch?.TypeValue, Is.EqualTo("cross"));
            Assert.That(b.Me.Punch.Target, Is.Null, "across the ring: at the air");
            b.Step(1);
            b.Orders.Lock = (int)b.Him.Id;
            b.Step(3);
            b.Orders.Requests.Add(new ControlRequest { Move = "uppercut", Zone = "head", Strength = "quick", At = b.World.Time });
            b.Step(1.0 / 60);
            Assert.That(b.Me.Punch?.TypeValue, Is.EqualTo("uppercut"));
            Assert.That(b.Me.Punch.Target, Is.EqualTo((double?)b.Him.Id), "in reach: at him");
        }
    }
}
