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
    /// Slice B1b (D35: player control held to behaviour parity): test/yardkit-control.test.js whole, its cases and assertions as they are. The
    /// training yard's things to take: a bow laid out to be taken (physics.js layWeapon, `offered`) is offered whatever is in his hands, and taken
    /// by the special button; a harness on its frame (world.kitStands) is put on by it; a lesson may offer the wrestle (fighter.offerWrestle) to
    /// let the weapon fall. The census' keys since B1b-2 (yard:bow, yard:harness, yard:wrestle).
    /// </summary>
    public class YardKitControlTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private sealed class Yard
        {
            public World World;
            public ControlPlay K;
            public ControlOrders Orders;
            public Fighter Me;
            public Fighter Him;
            public void Step(double seconds)
            {
                Fighter me = Me;
                ControlPlay k = K;
                ControlOrders orders = Orders;
                Engine.Sim.Advance(World, seconds, (current, dt) =>
                {
                    Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, new OrderedSet<double> { 0, 1 });
                    ControlFns.DirectFighter(k, current, current.Fighters[0], orders, dt);
                });
            }
        }

        /// <summary>yardkit-control.test.js:11-12 the trainee (a ronin with a katana, no accessories) and his partner (a knight with a staff), :14-22 yard.</summary>
        private static Yard YardOf(double distance = 4)
        {
            BodyInputs trainee = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["ronin"]), ("style", "katana"), ("accessories", new string[0]));
            BodyInputs partner = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("style", "staff"));
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = trainee, Corner = "red" }, new WorldEntry { Inputs = partner, Corner = "blue" } };
            // (`distance`: physics.js:2321 createWorld takes no such option, so the source's is ignored; kept in the signature as the test has it.)
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 3, KitLevel = _ => 0 });
            return new Yard { World = world, K = Play.Fresh(), Orders = new ControlOrders(), Me = world.Fighters[0], Him = world.Fighters[1] };
        }

        private static double[] Feet(Fighter fighter) => Fighters.Point(fighter.X, P.Pelvis);

        [Test]
        public void ABowLaidOutToBeTaken_OfferedWithAKatanaInHandAPlainLooseBowIsNot_AndTakenTheKatanaLetFall()
        {
            Yard plain = YardOf();
            double[] at = Feet(plain.Me);
            RiderReach.LayWeapon(plain.World, "yumi", new[] { at[0] + 0.5, at[2] + 0.3 });
            plain.Step(1);
            Assert.That(ControlFns.ContextAction(plain.K, plain.World, plain.Me), Is.Not.EqualTo("pickUp"), "a lesser weapon than the katana is not wanted");

            Yard lit = YardOf();
            double[] here = Feet(lit.Me);
            Debris bow = RiderReach.LayWeapon(lit.World, "yumi", new[] { here[0] + 0.5, here[2] + 0.3 }, offered: true);
            lit.Step(1);
            Assert.That(bow.Resting, Is.True, "it has settled on the floor");
            Assert.That(ControlFns.ContextAction(lit.K, lit.World, lit.Me), Is.EqualTo("pickUp"));
            Assert.That(ControlFns.DoAction(lit.K, lit.World, lit.Me, "pickUp"), Is.True);
            lit.Step(3);
            Assert.That(lit.Me.Weapon != null && lit.Me.Weapon.Held && lit.Me.Weapon.Spec.Bow != null, Is.True, "the bow in his hands");
            Assert.That(lit.World.Debris.Any(debris => debris.Weapon == "katana" && debris.Taken != true), Is.True, "the katana on the floor");
            Assert.That(new[] { "fire", "drawSidearm" }, Does.Contain(ControlFns.ContextAction(lit.K, lit.World, lit.Me)), "the bow's actions now");
        }

        [Test]
        public void AHarnessOnItsFrameWithinReach_PutOnOnce_TheEventTellsThePageToDressHim()
        {
            Yard yard = YardOf();
            World world = yard.World;
            Fighter me = yard.Me;
            double[] at = Feet(me);
            world.KitStands = new List<KitStand> { new KitStand { Id = 0, X = new[] { at[0] + 6, 0, at[2] }, Taken = false } };
            yard.Step(0.2);
            Assert.That(ControlFns.ContextAction(yard.K, world, me), Is.Not.EqualTo("putOn"), "too far");
            world.KitStands[0].X = new[] { at[0] + 0.6, 0, at[2] };
            Assert.That(ControlFns.ContextAction(yard.K, world, me), Is.EqualTo("putOn"));
            Assert.That(ControlFns.DoAction(yard.K, world, me, "putOn"), Is.True);
            Assert.That(world.KitStands[0].Taken, Is.EqualTo(true));
            Assert.That(world.Events.Any(e => e.Kind == "putOn" && e.Fighter == me.Id), Is.True);
            Assert.That(ControlFns.ContextAction(yard.K, world, me), Is.Not.EqualTo("putOn"), "it is on him now");
            Assert.That(ControlFns.DoAction(yard.K, world, me, "putOn"), Is.EqualTo(false));
        }

        [Test]
        public void TheBrawlsOffer_WrestleUpCloseWhenTheLessonAsksIt_AndHisWeaponIsLetFallForHisFists()
        {
            Yard yard = YardOf(1.4);
            World world = yard.World;
            Fighter me = yard.Me;
            yard.Step(0.3);
            me.OfferWrestle = true;
            Assert.That(ControlFns.ContextAction(yard.K, world, me), Is.EqualTo("wrestle"));
            Assert.That(ControlFns.DoAction(yard.K, world, me, "wrestle"), Is.True);
            Assert.That(me.Weapon?.Held ?? false, Is.EqualTo(false), "his hands empty");
            Assert.That(me.Style, Is.EqualTo("ringen"));
        }
    }
}
