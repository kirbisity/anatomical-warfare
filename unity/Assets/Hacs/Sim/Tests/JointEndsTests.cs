using Hacs.Sim.Body;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The ends of the joints the viewer's seam tests pose a man at (Viewer/Tests/SeamSight.cs), which names no inner module of the engine: the numbers it holds
    /// are the engine's. Where one of these changes, change it there too.
    /// </summary>
    public class JointEndsTests
    {
        [Test]
        public void TheSeamTestsPoseHimAtTheEnginesOwnEnds()
        {
            foreach ((double fore, double side) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0) }) Assert.That(Anatomy.NeckReach(fore, side), Is.EqualTo(1.2).Within(1e-9));
            Assert.That(Anatomy.ShoulderAcrossLimit(0), Is.EqualTo(0.9).Within(1e-9));
            Assert.That(Anatomy.ShoulderAcrossLimit(-0.9), Is.EqualTo(0.6708).Within(1e-4));
        }
    }
}
