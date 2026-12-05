// Slice C7.5a's tripwire: the keys its code reads or writes that the field census never saw (needs/c7-5a.md). Each is stood in for in
// C7.5a's own files (read as undefined, or a CensusGap throw where the source writes it), and its interim shapes (NauseaState,
// DiveRollState, DiveRollModel) stand for types the census does not have. When the census gains any of these keys, a generated field
// binds it (the codec's rule: [Js] key, else the field's name in lower camel case) and this fails, naming the stand-in to swap for it.
// Likewise SimEvent's key order for throwFailed, which DownUpGoldenTests pins as the one difference of two ops.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class DownUpStandInTests
    {
        /// <summary>A generated type, a key it binds today (so a renamed type cannot pass by binding nothing), and the stand-in keys.</summary>
        private static (Type type, string path, string known, string[] standIns, string swap)[] Kinds() => new[]
        {
            (typeof(Fighter), "world.fighters[]", "state",
                new[] { "nausea", "stench", "steeped", "coldHarm", "kneel", "diveRoll" },
                "Afflictions.cs NauseaStateOf/SetNausea (NauseaState), Stench, Steeped, ColdHarm; Quadruped.cs Kneel; DiveRoll.cs DiveRollOf/SetDiveRoll (DiveRollState, DiveRollModel)"),
            (typeof(Clinch), "world.fighters[].clinch", "locked", new[] { "art", "biteAt" }, "Grappling.cs HoldClinch (clinch.art), BiteWhileHolding (clinch.biteAt)"),
            (typeof(Rush), "world.fighters[].rush", "t", new[] { "shoot" }, "Grappling.cs RushShoot"),
            (typeof(Rise), "world.fighters[].rise", "stage", new[] { "fromRoll" }, "DiveRoll.cs SetFromRoll"),
            (typeof(Cold), "world.fighters[].cold", "hands", new[] { "groundUntil", "ground" }, "Afflictions.cs GroundUntil, GroundContactOf"),
            (typeof(World), "world", "fighters", new[] { "groundChill", "ear" }, "Afflictions.cs GroundChill; DownUpPlaceholders.cs HasEar"),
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

        /// <summary>
        /// DownUpGoldenTests pins two shoulderThrow ops to their one difference, a throwFailed event written in declaration order because
        /// SimEvent's [JsKeyOrders] has no order for that kind. When the census gains it, this fails: swap the pin for the strict check.
        /// </summary>
        [Test]
        public void SimEventHasNoKeyOrderForThrowFailed()
        {
            var orders = (JsKeyOrdersAttribute)typeof(SimEvent).GetCustomAttribute(typeof(JsKeyOrdersAttribute), false);
            Assert.That(orders, Is.Not.Null, "SimEvent has no [JsKeyOrders]: point this test at what orders events now");
            Assert.That(orders.Discriminator, Is.EqualTo("kind"));
            var kinds = new List<string>();
            for (int i = 0; i + 1 < orders.KindsAndOrders.Length; i += 2) kinds.Add(orders.KindsAndOrders[i]);
            Assert.That(kinds, Does.Contain("pinning"), "SimEvent's [JsKeyOrders] lost a kind it had: point this test at what orders events now");
            Assert.That(kinds, Does.Not.Contain("throwFailed"),
                "SimEvent's [JsKeyOrders] now orders throwFailed: drop DownUpGoldenTests' throwFailed pin (PinnedToThrowFailedOrder, "
                + "ShoulderThrowLeavesTheSourcesWorldButThrowFailedsKeyOrder) for the strict check, and this test");
        }
    }
}
