// B-CEN: ai.js:3054-3058 couchedCharge's backing off, the stop at AiFns.Feet.cs turned into what the source does (the census' Couching,
// `fighter.couched` a JsValue since B-CEN: shape-overrides PLACE_TYPES and ADDED). A lancer on foot (STYLES.lance: couchedCharge
// { move: 'lanceCharge', pointBand: 0.6, couchFrom: 1.5, backFor: 1.5 }) who finds his man inside his point backs off for room under
// `{ backUntil: time + backFor }`, made once; past it he runs in and couches the lance anyway; from beyond `couchFrom` he runs in. And the
// path the lead met on X1's trajectories (corpus-scenario-pavia step 1380): a rider, lance in hand, his man come inside his point.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class CouchedChargeTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static World Lancer()
        {
            BodyInputs lancer = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            lancer.Style = "lance";
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = lancer, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            Assert.That(world.Fighters[0].Weapon?.Held == true && world.Fighters[0].Weapon.Kind == "lance", Is.True, "a lancer, his lance in hand");
            return world;
        }

        private static StyleSpec Lance => T.Moves.Styles["lance"];

        [Test]
        public void InsideHisPointHeBacksOffForRoom_UnderOneWhileMadeOnce()
        {
            World world = Lancer();
            Fighter red = world.Fighters[0];
            Assert.That(red.Couched.IsNullish, Is.True, "createFighter: couched undefined");
            world.Time = 2;
            Assert.That(AiFns.CouchedCharge(D, world, red, world.Fighters[1], Lance, 0.1), Is.True, "the charge has him");
            var couching = red.Couched.Object as Couching;
            Assert.That(couching, Is.Not.Null, "fighter.couched ??= { backUntil }");
            Assert.That(couching.BackUntil, Is.EqualTo(2 + 1.5), "world.time + charge.backFor");
            Assert.That((red.Move, red.Strafe), Is.EqualTo((-1.0, (double?)0.0)), "backing off: move -1, strafe 0");
            Assert.That(red.Punch, Is.Null, "no lance couched while he backs off");

            world.Time = 3;
            Assert.That(AiFns.CouchedCharge(D, world, red, world.Fighters[1], Lance, 0.1), Is.True);
            Assert.That(red.Couched.Object, Is.SameAs(couching), "`??=`: the while is his first one, not made afresh");
            Assert.That(red.Move, Is.EqualTo(-1.0), "still within it: backing off");
        }

        [Test]
        public void HisWhileOverHeRunsInAndCouchesItAnyway()
        {
            World world = Lancer();
            Fighter red = world.Fighters[0];
            world.Time = 2;
            AiFns.CouchedCharge(D, world, red, world.Fighters[1], Lance, 0.1);
            world.Time = 3.5;
            Assert.That(AiFns.CouchedCharge(D, world, red, world.Fighters[1], Lance, 0.1), Is.True);
            Assert.That((red.Move, red.Running, red.Strafe), Is.EqualTo((1.0, (bool?)true, (double?)0.0)), "past backUntil: in at the run");
            Assert.That(red.Punch?.TypeValue, Is.EqualTo("lanceCharge"), "within couchFrom of the reach: the couched blow thrown");
            Assert.That(red.Couched, Is.EqualTo(JsValue.Of("striking")), "fighter.couched = 'striking'");
        }

        [Test]
        public void ARiderWithHisManInsideHisPointBacksOffUnderTheSameWhile()
        {
            BodyInputs knight = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("mounted", true), ("style", "lance"));
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = knight, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
            Fighter rider = world.Fighters[0];
            Assert.That(rider.Mount, Is.Not.Null, "on his horse");
            Assert.That(rider.Weapon?.Held == true && rider.Weapon.Kind == "lance", Is.True, "his lance in hand");
            world.Time = 4;
            Assert.That(AiFns.CouchedCharge(D, world, rider, world.Fighters[1], Lance, 0.1), Is.True, "the charge has him");
            Assert.That((rider.Couched.Object as Couching)?.BackUntil, Is.EqualTo(4 + 1.5), "`fighter.couched ??= { backUntil }`, ai.js:3054");
            Assert.That(rider.Move, Is.EqualTo(-1.0), "backing off for room");
            world.Time = 6;
            Assert.That(AiFns.CouchedCharge(D, world, rider, world.Fighters[1], Lance, 0.1), Is.True);
            Assert.That(rider.Move, Is.EqualTo(1.0), "his while over: in at the run");
        }

        [Test]
        public void FromBeyondCouchFromHeRunsIn_TheLanceNotYetCouched()
        {
            World world = Lancer();
            Fighter red = world.Fighters[0];
            Assert.That(AiFns.CouchedCharge(D, world, red, world.Fighters[1], Lance, 30), Is.True);
            Assert.That((red.Move, red.Running), Is.EqualTo((1.0, (bool?)true)));
            Assert.That(red.Punch, Is.Null, "too far to couch it");
            Assert.That(red.Couched.Object, Is.InstanceOf<Couching>(), "the while is made on his first run in, as the source's `??=` stands before the test");
        }
    }
}
