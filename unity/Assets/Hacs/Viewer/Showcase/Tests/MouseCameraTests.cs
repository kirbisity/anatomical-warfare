using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// (round 21) <see cref="MouseCamera"/>'s gestures as the page's (main.js 3266-3345, watchcam.js createTapper): a drag turns by the page's rates and is
    /// never a tap; a press that moves less than the drag threshold never turns and is a tap; two taps close in time and place are a double; the wheel's zoom.
    /// </summary>
    public class MouseCameraTests
    {
        private static MouseCamera.Pointer Down(float x, float y) => new MouseCamera.Pointer { Down = true, Position = new Vector2(x, y) };
        private static MouseCamera.Pointer Up(float x, float y) => new MouseCamera.Pointer { Down = false, Position = new Vector2(x, y) };

        [Test]
        public void DragTurnsByThePagesRatesAndIsNoTap()
        {
            var m = new MouseCamera();
            Assert.That(m.Step(Down(100, 100), 0f).Any, Is.False);
            // (20 px right, 10 px down the screen: Unity's y falls)
            MouseCamera.Gesture g = m.Step(Down(120, 90), 0.05f);
            Assert.That(g.Yaw, Is.EqualTo(-20 * MouseCamera.YawPerPixel).Within(1e-6f));
            Assert.That(g.Pitch, Is.EqualTo(10 * MouseCamera.PitchPerPixel).Within(1e-6f));
            Assert.That(m.Dragging, Is.True);
            Assert.That(m.Step(Up(120, 90), 0.1f).Tap, Is.EqualTo(0));
        }

        [Test]
        public void ClickUnderTheThresholdNeverTurnsAndIsATap()
        {
            var m = new MouseCamera();
            m.Step(Down(100, 100), 0f);
            MouseCamera.Gesture g = m.Step(Down(102, 101), 0.05f);
            Assert.That(g.Yaw, Is.EqualTo(0f));
            Assert.That(g.Pitch, Is.EqualTo(0f));
            Assert.That(MouseCamera.IsDrag(new Vector2(100, 100), new Vector2(102, 101)), Is.False);
            Assert.That(m.Step(Up(102, 101), 0.1f).Tap, Is.EqualTo(1));
        }

        [Test]
        public void TwoQuickTapsAreADoubleAndASlowPressIsNoTap()
        {
            var m = new MouseCamera();
            m.Step(Down(50, 50), 0f);
            Assert.That(m.Step(Up(50, 50), 0.1f).Tap, Is.EqualTo(1));
            m.Step(Down(60, 55), 0.2f);
            Assert.That(m.Step(Up(60, 55), 0.3f).Tap, Is.EqualTo(2));
            m.Step(Down(60, 55), 1f);
            Assert.That(m.Step(Up(60, 55), 1f + MouseCamera.TapSeconds + 0.1f).Tap, Is.EqualTo(0));
        }

        [Test]
        public void ALeftPressUnderFourteenPixelsNeverTurns()
        {
            var m = new MouseCamera();
            m.Step(Down(100, 100), 0f);
            MouseCamera.Gesture g = m.Step(Down(110, 95), 0.1f);
            Assert.That(g.Yaw, Is.EqualTo(0f));
            Assert.That(m.Step(Up(110, 95), 0.2f).Tap, Is.EqualTo(1));
        }

        [Test]
        public void TheRightButtonTurnsFromTheFirstMoveAndIsNeverATap()
        {
            var m = new MouseCamera();
            m.Step(new MouseCamera.Pointer { View = true, Position = new Vector2(100, 100) }, 0f);
            MouseCamera.Gesture g = m.Step(new MouseCamera.Pointer { View = true, Position = new Vector2(103, 100) }, 0.05f);
            Assert.That(g.Yaw, Is.EqualTo(-3 * MouseCamera.YawPerPixel).Within(1e-6f));
            Assert.That(m.Dragging, Is.True);
            Assert.That(m.Step(new MouseCamera.Pointer { Position = new Vector2(103, 100) }, 0.1f).Tap, Is.EqualTo(0));
        }

        [Test]
        public void TheWheelZoomsAsThePage()
        {
            var m = new MouseCamera();
            Assert.That(m.Step(new MouseCamera.Pointer { Wheel = 100f }, 0f).Zoom, Is.EqualTo(Mathf.Exp(0.2f)).Within(1e-5f));
            Assert.That(m.Step(new MouseCamera.Pointer { Wheel = -10f, Ctrl = true }, 0f).Zoom, Is.EqualTo(Mathf.Exp(-0.15f)).Within(1e-5f));
        }

        [Test]
        public void TheRuleIsLiveMousesOwn()
        {
            Assert.That(MouseCamera.DragPixels, Is.EqualTo(LiveMouse.DragFrom));
            Assert.That(MouseCamera.TapSeconds, Is.EqualTo(LiveMouse.HoldFrom));
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(14f, 0f)), Is.False);
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(14.5f, 0f)), Is.True);
        }
    }
}
