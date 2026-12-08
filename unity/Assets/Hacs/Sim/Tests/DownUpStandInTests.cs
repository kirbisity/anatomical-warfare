// Slice C7.5a's tripwire: the keys its code reads or writes that the field census never saw (needs/c7-5a.md). Each is stood in for in
// C7.5a's own files (read as undefined, or a CensusGap throw where the source writes it). When the census gains any of these keys, a
// generated field binds it (the codec's rule: [Js] key, else the field's name in lower camel case) and this fails, naming the stand-in to
// swap for it. E4a's census gained nausea, stench, steeped, coldHarm, diveRoll, clinch.biteAt, rush.shoot, rise.fromRoll, cold.groundUntil,
// cold.ground, world.groundChill and world.ear (and the interim NauseaState, DiveRollState, DiveRollModel are its types now): those
// stand-ins read the fields (TheStandInsE4aTypedReadTheirFields), and SimEvent's key order for throwFailed, which DownUpGoldenTests pinned
// until then, is the source's (ThrowFailedHasTheSourcesKeyOrder). A6's census gained fighter.kneel (F5): Quadruped.cs Kneel reads it.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class DownUpStandInTests
    {
        /// <summary>A generated type, a key it binds today (so a renamed type cannot pass by binding nothing), and the stand-in keys.</summary>
        private static (Type type, string path, string known, string[] standIns, string swap)[] Kinds() => new[]
        {
            // (clinch.art: the census' since B1b-2's arts:judo and arts:grapple; Grappling.cs HoldClinch reads the field.)
            (typeof(Clinch), "world.fighters[].clinch", "locked", new string[0], "Grappling.cs HoldClinch"),
            (typeof(BodyModel), "world.fighters[].body", "gear", new[] { "quadruped" }, "DiveRoll.cs WantsDiveRoll (body.quadruped)"),
            (typeof(BodyInputs), "world.fighters[].body.inputs", "name", new[] { "wader" }, "Afflictions.cs Wader"),
        };

        [Test]
        public void TheCensusHasNoneOfTheKeysThisSliceStandsInFor()
        {
            var gained = new List<string>();
            var kinds = Kinds();
            for (int k = 0; k < kinds.Length; k++)
            {
                var kind = kinds[k];
                var keys = new HashSet<string>(StringComparer.Ordinal);
                FieldInfo[] fields = kind.type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int f = 0; f < fields.Length; f++)
                {
                    if (fields[f].IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                    var js = (JsAttribute)fields[f].GetCustomAttribute(typeof(JsAttribute), false);
                    keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1));
                }
                Assert.That(keys, Does.Contain(kind.known), kind.type.Name + " no longer binds " + kind.path + "." + kind.known + ": point this test at the type that does");
                for (int s = 0; s < kind.standIns.Length; s++)
                    if (keys.Contains(kind.standIns[s]))
                        gained.Add(kind.path + "." + kind.standIns[s] + " is now " + kind.type.Name + "'s: swap the stand-in for it (" + kind.swap + ") and drop the key here");
            }
            Assert.That(gained, Is.Empty, string.Join("\n", gained));
        }

        /// <summary>The stand-ins whose keys E4a typed read the fields: each answers what the field holds.</summary>
        [Test]
        public void TheStandInsE4aTypedReadTheirFields()
        {
            var nausea = new NauseaState();
            Assert.That(Accessor(typeof(Afflictions), "NauseaStateOf", new Fighter { Nausea = nausea }), Is.SameAs(nausea), "fighter.nausea");
            Assert.That(Accessor(typeof(Afflictions), "Stench", new Fighter { Stench = 0.5 }), Is.EqualTo(0.5), "fighter.stench");
            Assert.That(Accessor(typeof(Afflictions), "Steeped", new Fighter { Steeped = 0.25 }), Is.EqualTo(0.25), "fighter.steeped");
            Assert.That(Accessor(typeof(Afflictions), "ColdHarm", new Fighter { ColdHarm = 0.125 }), Is.EqualTo(0.125), "fighter.coldHarm");
            Assert.That(Accessor(typeof(Afflictions), "GroundChill", new World { GroundChill = true }), Is.EqualTo(true), "world.groundChill");
            Assert.That(Accessor(typeof(Afflictions), "GroundUntil", new Cold { GroundUntil = 4.0 }), Is.EqualTo(4.0), "fighter.cold.groundUntil");
            var roll = new DiveRollState();
            Assert.That(Accessor(typeof(DiveRoll), "DiveRollOf", new Fighter { DiveRoll = roll }), Is.SameAs(roll), "fighter.diveRoll");
            Assert.That(Accessor(typeof(Grappling), "RushShoot", new Rush { Shoot = 1.5 }), Is.EqualTo(1.5), "fighter.rush.shoot");
            System.Type placeholders = typeof(Grappling).Assembly.GetType("Hacs.Sim.Physics.DownUpPlaceholders", true);
            Assert.That(Accessor(placeholders, "HasEar", new World { Ear = new Ear() }), Is.EqualTo(true), "world.ear");
            // A6's census gained fighter.kneel (F5): Quadruped.cs Kneel reads its truth (quadruped.js:130).
            Assert.That(Accessor(typeof(Quadruped), "Kneel", new Fighter { Kneel = new KneelState { Share = 1 } }), Is.EqualTo(true), "fighter.kneel");
            Assert.That(Accessor(typeof(Quadruped), "Kneel", new Fighter()), Is.EqualTo(false), "no fighter.kneel");
        }

        /// <summary>
        /// SimEvent's [JsKeyOrders] orders throwFailed as the source writes it (grappling.js:357): DownUpGoldenTests holds the two shoulderThrow
        /// ops that push one strictly (ShoulderThrowLeavesTheSourcesWorld), with no pin.
        /// </summary>
        [Test]
        public void ThrowFailedHasTheSourcesKeyOrder()
        {
            var orders = (JsKeyOrdersAttribute)typeof(SimEvent).GetCustomAttribute(typeof(JsKeyOrdersAttribute), false);
            Assert.That(orders, Is.Not.Null, "SimEvent has no [JsKeyOrders]: point this test at what orders events now");
            Assert.That(orders.Discriminator, Is.EqualTo("kind"));
            string order = null;
            for (int i = 0; i + 1 < orders.KindsAndOrders.Length; i += 2)
                if (orders.KindsAndOrders[i] == "throwFailed") order = orders.KindsAndOrders[i + 1];
            Assert.That(order, Is.EqualTo("time,kind,attacker,defender,effects"));
        }

        /// <summary>The static accessor `name` of `on` (public or not) called with `argument`.</summary>
        private static object Accessor(Type on, string name, object argument)
        {
            MethodInfo method = on.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { argument.GetType() }, null);
            Assert.That(method, Is.Not.Null, on.Name + "." + name + "(" + argument.GetType().Name + ")");
            return method.Invoke(null, new[] { argument });
        }
    }
}
