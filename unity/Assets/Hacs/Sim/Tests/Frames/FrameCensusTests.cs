// Slice B2's census tripwire (D19): the keys the frame producer's source reads that the census never saw (unity/Docs~/lead/needs/b2.md).
// Each reads as the source's absent value in EventCensusGap (Core/Game/Frames/HrplEvents.cs). When the census gains one, the generated type
// lists it in its [JsKeys] and this fails, naming the stand-in to swap for the field.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hacs.Game.Frames;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Frames
{
    public sealed class FrameCensusTests
    {
        /// <summary>A generated type, a key it binds today (so a renamed type cannot pass by binding nothing), and the stand-ins.</summary>
        private static (Type type, string path, string known, string[] standIns, string swap)[] Kinds() => new[]
        {
            // (`big`: SimEvent's since E4c, read by EventCensusGap.Big: TheStandInsReadTheSourcesAbsentValue below.)
            (typeof(SimEvent), "world.events[]", "kind", new[] { "trunk" }, "Game/Frames/HrplEvents.cs EventCensusGap.Trunk"),
            (typeof(Horse), "world.horses[]", "breed", new[] { "caparison" }, "Game/Frames/HrplRecords.cs MountCensusGap.Caparison"),
            // (part 2: the face's, EXPR's: command.js orderOver and faceexpr.js orderGiven read the side's and the arms' orders, chargeShare his arm)
            (typeof(World), "world", "time", new[] { "commands", "groupCommands" }, "Game/Frames/HrplFace.cs FaceCensusGap.OrderOverKind, .OrderGiven"),
            (typeof(Fighter), "world.fighters[]", "id", new[] { "commandArm" }, "Game/Frames/HrplFace.cs FaceCensusGap.CommandArm"),
        };

        private static HashSet<string> KeysOf(Type type)
        {
            var attribute = type.GetCustomAttribute<JsKeysAttribute>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            if (attribute != null) foreach (string key in attribute.Keys.Split(',')) keys.Add(key);
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) keys.Add(char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1));
            return keys;
        }

        [Test]
        public void TheCensusHasNoneOfTheKeysTheProducerStandsInFor()
        {
            var gained = new List<string>();
            foreach (var kind in Kinds())
            {
                HashSet<string> keys = KeysOf(kind.type);
                Assert.That(keys, Does.Contain(kind.known), kind.path + ": the type no longer binds " + kind.known);
                foreach (string key in kind.standIns) if (keys.Contains(key)) gained.Add(kind.path + "." + key + ": swap " + kind.swap);
            }
            Assert.That(gained, Is.Empty, "the census gained keys B2 stands in for");
        }

        [Test]
        public void TheStandInsReadTheSourcesAbsentValue()
        {
            var e = new SimEvent { Kind = "severed", Joint = "elbow", Side = "l" };
            Assert.That(EventCensusGap.Big(e), Is.False);
            Assert.That(EventCensusGap.Big(new SimEvent { Kind = "deflect", Big = true }), Is.True, "event.big (deflect.js:96): SimEvent.Big since E4c");
            Assert.That(EventCensusGap.Trunk(e), Is.False);
            // dressrecord.mjs dressEventText on an event without `trunk`: 'joint:side'.
            Assert.That(HrplEvents.DressText(e), Is.EqualTo("elbow:l"));
            // command.js orderOver of a world without orders: null; faceexpr.js orderGiven: null; fighter.commandArm: undefined.
            Assert.That(FaceCensusGap.OrderOverKind(null, "red", "foot"), Is.Null);
            Assert.That(FaceCensusGap.OrderGiven(null, null, out _, out _), Is.False);
            Assert.That(FaceCensusGap.CommandArm(null), Is.Null);
        }
    }
}
