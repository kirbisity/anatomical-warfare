using Hacs.Viewer.Showcase;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    public class TouchLookTests
    {
        [Test]
        public void AFingerTurnsTheViewAsThePageDoes()
        {
            // src/touch.js: hooks.look(event.dx * TOUCH.lookYaw, event.dy * TOUCH.lookPitch), y down the glass
            Assert.That(TouchLook.Turn(100f, 0f).Yaw, Is.EqualTo(0.8f).Within(1e-6f), "right: the yaw grows");
            Assert.That(TouchLook.Turn(0f, 100f).Pitch, Is.EqualTo(0.5f).Within(1e-6f), "down: the camera rises");
            Assert.That(TouchLook.Turn(-100f, -100f), Is.EqualTo((-0.8f, -0.5f)));
        }
    }
}
