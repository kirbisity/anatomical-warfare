using System;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>Photo mode's free camera (Menu's PhotoCam): it goes where it looks, stays over the ground and within reach, and its lens has ends.</summary>
    public class PhotoCamTests
    {
        private static PhotoCam At(double forwardX, double forwardY, double forwardZ)
        {
            var cam = new PhotoCam();
            cam.Begin(1, 2, 3, forwardX, forwardY, forwardZ, 40);
            return cam;
        }

        private static void Fly(PhotoCam cam, double ahead, double right, double up, double seconds, bool fast = false, Func<double, double, double> ground = null)
        {
            for (int i = 0; i < seconds * 60; i++) cam.Fly(ahead, right, up, fast, 1.0 / 60, ground);
        }

        [Test]
        public void BegunFromACamera_ItLooksTheSameWay()
        {
            PhotoCam cam = At(0.6, -0.3, -0.5);
            cam.Forward(out double x, out double y, out double z);
            double length = Math.Sqrt(0.36 + 0.09 + 0.25);
            Assert.That(x, Is.EqualTo(0.6 / length).Within(1e-9));
            Assert.That(y, Is.EqualTo(-0.3 / length).Within(1e-9));
            Assert.That(z, Is.EqualTo(-0.5 / length).Within(1e-9));
            Assert.That(cam.Fov, Is.EqualTo(40));
        }

        [Test]
        public void Ahead_GoesTheWayItLooks_AndRightToItsRight_LevelHoweverItIsTilted()
        {
            PhotoCam cam = At(1, -1, 0);   // (looking along +x, down)
            Fly(cam, 1, 0, 0, 1);
            Assert.That(cam.X, Is.GreaterThan(3));
            Assert.That(cam.Y, Is.EqualTo(2).Within(1e-9), "a step ahead does not sink");
            Assert.That(cam.Z, Is.EqualTo(3).Within(1e-6));
            cam = At(0, 0, 1);
            Fly(cam, 0, 1, 0, 1);
            Assert.That(cam.X, Is.GreaterThan(3), "the right of +z is +x");
            double slow = cam.X;
            cam = At(0, 0, 1);
            Fly(cam, 0, 1, 0, 1, true);
            Assert.That(cam.X, Is.GreaterThan(slow * 2));
        }

        [Test]
        public void ItStaysOverTheGround_AndWithinReachOfWhereItBegan()
        {
            PhotoCam cam = At(0, 0, 1);
            Fly(cam, 1, 0, -1, 60, true, (x, z) => 1 + 0.02 * z);
            Assert.That(cam.Z, Is.EqualTo(3 + PhotoCam.Reach).Within(1e-6));
            Assert.That(cam.Y, Is.EqualTo(1 + 0.02 * cam.Z + PhotoCam.Over).Within(1e-6));
            Fly(cam, 0, 0, 1, 60, true, (x, z) => 0);
            Assert.That(cam.Y, Is.EqualTo(PhotoCam.Over + PhotoCam.Highest).Within(1e-6));
        }

        [Test]
        public void TheLensHasEnds_AndALongOneTurnsSlower()
        {
            PhotoCam cam = At(0, 0, 1);
            for (int i = 0; i < 200; i++) cam.Zoom(1.1);
            Assert.That(cam.Fov, Is.EqualTo(PhotoCam.FovLeast));
            cam.Turn(1, 0);
            double narrow = cam.Yaw;
            for (int i = 0; i < 200; i++) cam.Zoom(0.9);
            Assert.That(cam.Fov, Is.EqualTo(PhotoCam.FovMost));
            cam.Yaw = 0;
            cam.Turn(1, 9);
            Assert.That(cam.Yaw, Is.GreaterThan(narrow * 3));
            Assert.That(cam.Pitch, Is.EqualTo(PhotoCam.PitchMost), "never past straight up");
        }

        [Test]
        public void LetGo_ItComesToRest()
        {
            PhotoCam cam = At(0, 0, 1);
            Fly(cam, 1, 0, 0, 1);
            Fly(cam, 0, 0, 0, 2);
            double z = cam.Z;
            Fly(cam, 0, 0, 0, 1);
            Assert.That(cam.Z, Is.EqualTo(z).Within(1e-4));
        }
    }
}
