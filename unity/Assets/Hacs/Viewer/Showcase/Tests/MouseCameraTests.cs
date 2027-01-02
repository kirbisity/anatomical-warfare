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
            // (in page px, whatever this display's scale: LiveMouse's DragFromPx is 14 of them)
            float k = LiveMouse.DisplayScale;
            var m = new MouseCamera { PagePixel = k };
            Assert.That(m.Step(Down(100, 100), 0f).Any, Is.False);
            // (20 page px right, 10 down the screen: Unity's y falls)
            MouseCamera.Gesture g = m.Step(Down(100 + 20 * k, 100 - 10 * k), 0.05f);
            Assert.That(g.Yaw, Is.EqualTo(-20 * MouseCamera.YawPerPixel).Within(1e-6f));
            Assert.That(g.Pitch, Is.EqualTo(10 * MouseCamera.PitchPerPixel).Within(1e-6f));
            Assert.That(m.Dragging, Is.True);
            Assert.That(m.Step(Up(100 + 20 * k, 100 - 10 * k), 0.1f).Tap, Is.EqualTo(0));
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
            float k = LiveMouse.DisplayScale;
            MouseCamera.Gesture g = m.Step(Down(100 + 10 * k, 100 - 5 * k), 0.1f);
            Assert.That(g.Yaw, Is.EqualTo(0f));
            Assert.That(m.Step(Up(100 + 10 * k, 100 - 5 * k), 0.2f).Tap, Is.EqualTo(1));
        }

        [Test]
        public void TwoFingersZoomWithoutTurningAndTheOneLeftDragsOnWithoutAJump()
        {
            MouseCamera.Pointer Two(float apart) => new MouseCamera.Pointer { Down = true, Position = new Vector2(100, 100), Apart = apart };
            var m = new MouseCamera();
            m.Step(Down(100, 100), 0f);
            Assert.That(m.Step(Two(100), 0.02f).Any, Is.False);
            MouseCamera.Gesture g = m.Step(Two(200), 0.04f);
            Assert.That(g.Zoom, Is.EqualTo(0.5f));
            Assert.That(g.Yaw, Is.EqualTo(0f));
            Assert.That(m.Step(Down(300, 100), 0.06f).Any, Is.False, "the other finger is left: no jump");
            Assert.That(m.Step(Down(310, 100), 0.08f).Yaw, Is.EqualTo(-10 * MouseCamera.YawPerPixel).Within(1e-6f));
            Assert.That(m.Step(Up(310, 100), 0.1f).Tap, Is.EqualTo(0));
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
            // (this display: both read LiveMouse.DragFromPx)
            float px = LiveMouse.DragFromPx;
            Assert.That(px, Is.EqualTo(LiveMouse.DragFrom * LiveMouse.DisplayScale).Within(1e-5f));
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(px, 0f)), Is.False);
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(px + 0.5f, 0f)), Is.True);
            // (a 150% display, 144 dpi: 14 web px are 21 screen px)
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(21f, 0f), 1.5f), Is.False);
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(21.5f, 0f), 1.5f), Is.True);
            Assert.That(MouseCamera.IsDrag(Vector2.zero, new Vector2(15f, 0f), 1.5f), Is.False);
        }
    }
}
