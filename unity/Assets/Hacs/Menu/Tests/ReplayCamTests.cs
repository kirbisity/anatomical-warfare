using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>Photo mode's replay camera: winding, running slow, the keys put down and the shot they make.</summary>
    public class ReplayCamTests
    {
        private static ReplayCam Of(double last)
        {
            var cam = new ReplayCam();
            cam.Begin(0, last);
            return cam;
        }

        private static void WindTo(ReplayCam cam, double at) => cam.Turn(at < cam.At ? -1 : 1, false, System.Math.Abs(at - cam.At) / ReplayCam.Wind);

        [Test]
        public void ItBeginsAtTheEnd_WindsBack_AndKeepsWithinTheFight()
        {
            ReplayCam cam = Of(30);
            Assert.That(cam.At, Is.EqualTo(30));
            cam.Turn(-1, false, 2);
            Assert.That(cam.At, Is.EqualTo(30 - 2 * ReplayCam.Wind).Within(1e-9));
            cam.Turn(-1, true, 100);
            Assert.That(cam.At, Is.Zero);
            cam.Turn(1, true, 100);
            Assert.That(cam.At, Is.EqualTo(30));
        }

        [Test]
        public void Run_GoesAtItsSpeed_StopsAtTheEnd_AndBeginsAgainFromThere()
        {
            ReplayCam cam = Of(4);
            cam.Run();
            cam.Faster(-5);
            for (int i = 0; i < 60; i++) cam.Frame(1 / 60.0);
            Assert.That(cam.At, Is.EqualTo(0.25).Within(1e-6));
            cam.Faster(5);
            for (int i = 0; i < 600; i++) cam.Frame(1 / 60.0);
            Assert.That(cam.At, Is.EqualTo(4));
            Assert.That(cam.Running, Is.False);
        }

        [Test]
        public void TheKeys_MakeAShot_ThatIsAtEachKeyWhenTheFightIs()
        {
            ReplayCam cam = Of(20);
            WindTo(cam, 5);
            cam.Key(new ShotKey { A = 1, Fov = 40 });
            Assert.That(cam.Made("a"), Is.Null, "one key is no shot");
            WindTo(cam, 7);
            cam.Faster(-2);
            cam.Key(new ShotKey { A = 9, Fov = 30 });
            WindTo(cam, 6);
            cam.Key(new ShotKey { A = 4, Fov = 35 });   // (put down between the two: the moment's order, not the hand's)
            Shot shot = cam.Made("a");
            Assert.That(shot.Keys.ConvertAll(k => k.A), Is.EqualTo(new[] { 1.0, 4.0, 9.0 }));
            Assert.That(shot.Start, Is.EqualTo(5).Within(1e-9));
            Assert.That(shot.FightAt(shot.Keys[1].T), Is.EqualTo(6).Within(2e-3));
            Assert.That(shot.FightAt(shot.Length), Is.EqualTo(7).Within(2e-3));
            Assert.That(shot.Length, Is.EqualTo(1 / 0.625 + 4).Within(1e-9), "the last second at a quarter speed");
        }

        [Test]
        public void AKeyAtTheSameMoment_TakesTheOldOnesPlace_AndOneIsTakenUpAgain()
        {
            ReplayCam cam = Of(20);
            cam.Key(new ShotKey { A = 1 });
            cam.Key(new ShotKey { A = 2 });
            Assert.That(cam.Keys, Is.EqualTo(1));
            Assert.That(cam.Follow("number 0"), Is.False, "the keys' frame does not change under them");
            Assert.That(cam.TakeUp(), Is.True);
            Assert.That(cam.Follow("number 0"), Is.True);
            Assert.That(cam.TakeUp(), Is.False);
        }

        [Test]
        public void PlayingAShot_MovesTheFight_AndLetsGoAtItsEnd()
        {
            ReplayCam cam = Of(20);
            WindTo(cam, 5);
            cam.Key(new ShotKey());
            WindTo(cam, 7);
            cam.Key(new ShotKey { A = 1 });
            Shot shot = cam.Made("a");
            cam.Play(shot, 1);
            Assert.That(cam.At, Is.EqualTo(4).Within(1e-9), "the second before it is run through");
            for (int i = 0; i < 120; i++) cam.Frame(1 / 60.0);
            Assert.That(cam.At, Is.EqualTo(6).Within(2e-3));
            for (int i = 0; i < 61; i++) cam.Frame(1 / 60.0);
            Assert.That(cam.Film, Is.Null);
            Assert.That(cam.At, Is.EqualTo(7).Within(2e-3));
        }
    }
}
