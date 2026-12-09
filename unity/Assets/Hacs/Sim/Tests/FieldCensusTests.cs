using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5d's census tripwires, retired. A kind the census never saw was held typed in the engine's JsValue field and one loaded untyped
    /// refused. (The E4a merge: siegeLadders, climbing, ladderPost, ladderQueue, caught and jump are typed fields now; CENSUS-3's dog:hurdle:
    /// world.horses[].hurdle is the census' HorseHurdle, so FieldWorks.cs's stand-in Hurdle is gone. No untyped value can be held there.)
    /// </summary>
    public class FieldCensusTests
    {
        [Test]
        public void TheHurdleIsTheCensusKindNow() =>
            Assert.That(typeof(Horse).GetProperty("Hurdle").PropertyType, Is.EqualTo(typeof(HorseHurdle)), "world.horses[].hurdle: Horse binds it as HorseHurdle (CENSUS-3)");
    }
}
