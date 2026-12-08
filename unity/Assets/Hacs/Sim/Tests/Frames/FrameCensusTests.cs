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
            // (part 2, the face's, EXPR's: world.commands and world.groupCommands (command.js orderOver, faceexpr.js orderGiven) and fighter.commandArm
            // (chargeShare's arm) are World's and Fighter's since CENSUS-3c, read by FaceCensusGap through the contract since B2-3:
            // TheStandInsReadTheSourcesAbsentValue below reads them on a world without orders.)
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

        /// <summary>
        /// The orders the face reads (B2-3, the stand-ins swapped): the census's world.commands, world.groupCommands and fighter.commandArm through
        /// the contract (IBoutView.Orders, IFighterView.CommandArm), as command.js orderOver and faceexpr.js orderGiven read them. No replay's chosen
        /// frame has an order in the face's reach, so EXPR's bytes cannot tell; a world of orders made here does.
        /// </summary>
        [Test]
        public void TheOrdersAreReadThroughTheContract()
        {
            var world = new World { Commands = new Hacs.Sim.Foundation.OrderedMap<string, Command>(), GroupCommands = new Hacs.Sim.Foundation.OrderedMap<string, GroupCommand>() };
            world.Commands["red"] = new Command { Kind = "hold", By = 3, Serial = 4, Since = 1.5 };
            world.Commands["blue"] = new Command { Kind = "advance", By = 5, Serial = 2, Since = 0.5 };
            world.GroupCommands["red"] = new GroupCommand
            {
                Foot = new Command { Kind = "charge", By = 3, Serial = 6, Since = 2.5 }, Horse = new Command { Kind = "wheel", By = 7, Serial = 9, Since = 3 },
            };
            IBoutView bout = world;
            // command.js orderOver: the arm's order over the side's; the side's for an arm without one, and for 'all'; null for none
            Assert.That(FaceCensusGap.OrderOverKind(bout, "red", "foot"), Is.EqualTo("charge"));
            Assert.That(FaceCensusGap.OrderOverKind(bout, "red", "shot"), Is.EqualTo("hold"));
            Assert.That(FaceCensusGap.OrderOverKind(bout, "red", "all"), Is.EqualTo("hold"));
            Assert.That(FaceCensusGap.OrderOverKind(new World(), "red", "foot"), Is.Null);
            // faceexpr.js orderGiven: his side's order if he gave it, an arm's he gave of a higher serial over it (the horse's is another man's)
            Assert.That(FaceCensusGap.OrderGiven(bout, new Fighter { Id = 3, Corner = "red" }, out double serial, out double since), Is.True);
            Assert.That(new[] { serial, since }, Is.EqualTo(new[] { 6, 2.5 }));
            Assert.That(FaceCensusGap.OrderGiven(bout, new Fighter { Id = 5, Corner = "blue" }, out serial, out since), Is.True);
            Assert.That(new[] { serial, since }, Is.EqualTo(new[] { 2, 0.5 }));
            Assert.That(FaceCensusGap.OrderGiven(bout, new Fighter { Id = 4, Corner = "red" }, out _, out _), Is.False);
            Assert.That(FaceCensusGap.CommandArm(new Fighter { CommandArm = "horse" }), Is.EqualTo("horse"));
        }
    }
}
