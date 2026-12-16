// Slice P-PLACE: the recording header carries the level's real place name for every place (the viewer stands up its own place from it),
// where the web's header sent '' for any place the page does not draw itself.
using Hacs.Game.Frames;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Frames
{
    [TestFixture]
    public class HeaderPlaceTests
    {
        private static HrplArena Header(string level) => HrplHeaderRecords.Arena(LevelWorld0Tests.Run(level, 1).World, new HrplSpec { Title = level, Key = level });

        [TestCase("agincourt")]
        [TestCase("carrhae")]
        [TestCase("mobei")]
        public void AnOpenPlaceNamesItselfInTheHeader(string level)
        {
            Assert.That(Header(level).Place, Is.EqualTo(level));
        }

        [Test]
        public void ADrawnPlaceStillDropsItsFeatures()
        {
            HrplArena sarhu = Header("sarhu");
            Assert.That(sarhu.Place, Is.EqualTo("sarhu"));
            Assert.That(sarhu.Features, Is.Empty);
        }

        [Test]
        public void ANamedPlaceKeepsItsRecordedFeatures()
        {
            Assert.That(Header("carrhae").Features, Is.Not.Empty);
        }
    }
}
