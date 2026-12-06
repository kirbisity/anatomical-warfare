using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5d's census tripwires. A kind the census never saw is held typed (Hurdle: FieldWorks.cs) in the engine's JsValue field; one
    /// loaded untyped (an OrderedMap, as the codec reads an object it has no type for) is refused with a "census:" NotPortedException, never
    /// read as if it were typed. (The E4a merge: siegeLadders, climbing, ladderPost, ladderQueue, caught and jump are typed fields now, so
    /// their tripwires fired and are retired: no untyped value can be held there.)
    /// </summary>
    public class FieldCensusTests
    {
        private static JsValue UntypedObject()
        {
            var map = new OrderedMap<string, JsValue>();
            map["index"] = JsValue.Of(0);
            return JsValue.OfObject(map);
        }

        private static void Refused(TestDelegate read, string place)
        {
            var refused = Assert.Throws<NotPortedException>(read);
            Assert.That(refused.Message, Does.StartWith("not ported: census: " + place));
        }

        [Test]
        public void AnUntypedHurdleIsRefused() => Refused(() => FieldWorks.HurdleOf(new Horse { Hurdle = UntypedObject() }), "world.horses[].hurdle");
    }
}
