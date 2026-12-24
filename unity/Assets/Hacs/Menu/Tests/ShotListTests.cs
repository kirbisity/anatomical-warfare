using System;
using System.IO;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The film recorder's lists of shots (Menu's ShotList): what a file says, what a mistake in one says, and the camera's way through the keys.</summary>
    public class ShotListTests
    {
        private const string One = "fps 60\nsize 1080x1920\n# a comment\nshot riders-1\n level tumu\n seed 3\n start 24\n length 4\n man first blue\n speed 0 1, 1.5 0.3, 3 1\n fov 35\n"
            + " key 0 turn 60 5 1.2 aim 0 1.4 0\n key 2 turn 90 4 1 aim 0 1.4 0\n key 4 turn 120 4 0.8 aim 0 1.4 0 fov 28\n";

        [Test]
        public void AFile_SaysItsShots()
        {
            ShotList list = ShotList.Parse(One);
            Assert.That((list.Fps, list.Width, list.Height), Is.EqualTo((60, 1080, 1920)));
            Shot s = list.Shots[0];
            Assert.That((s.Name, s.Level, s.Seed, s.Start, s.Man, s.Frame, s.Turned), Is.EqualTo(("riders-1", "tumu", 3, 24.0, "first blue", "man", true)));
            Assert.That(s.Frames(60), Is.EqualTo(240));
            Assert.That(s.Keys[1].Fov, Is.EqualTo(35), "the shot's lens where a key names none");
            Assert.That(s.Keys[2].Fov, Is.EqualTo(28));
        }

        [TestCase("shot a\n level tumu\n key 0 eye 1 2 aim 0 1 0", "line 3")]
        [TestCase("level tumu", "before the first shot")]
        [TestCase("shot a\n level tumu", "no key")]
        [TestCase("shot a\n key 0 eye 0 1 2 aim 0 1 0", "level")]
        [TestCase("shot a\n level tumu\n key 1 eye 0 1 2 aim 0 1 0\n key 1 eye 0 1 2 aim 0 1 0", "comes after")]
        [TestCase("shot a\n level tumu\n frame man\n key 0 eye 0 1 2 aim 0 1 0", "no 'man'")]
        [TestCase("shot a\n level tumu\nshot a\n level tumu", "two shots")]
        [TestCase("shot ../a\n level tumu", "a folder's")]
        [TestCase("shot a\n level tumu\n order advance\n key 0 eye 0 1 2 aim 0 1 0", "a battle's")]
        [TestCase("shot a\n battle x.json\n order dance", "an order is")]
        [TestCase("shot a\n dance", "no such word")]
        public void AMistake_IsSaid(string text, string says) => Assert.That(Assert.Throws<FormatException>(() => ShotList.Parse(text)).Message, Does.Contain(says));

        [Test]
        public void TheCamera_PassesEveryKey_WithoutACorner()
        {
            Shot s = ShotList.Parse(One.Replace(" fov 35\n", " fov 35\n even\n")).Shots[0];
            foreach (ShotKey k in s.Keys) Assert.That(s.At(k.T).A, Is.EqualTo(k.A).Within(1e-9));
            double before = (s.At(2).A - s.At(1.99).A) / 0.01, after = (s.At(2.01).A - s.At(2).A) / 0.01;
            Assert.That(after, Is.EqualTo(before).Within(0.5), "the same pace either side of a key");
            Assert.That(s.At(-1).A, Is.EqualTo(60));
            Assert.That(s.At(9).A, Is.EqualTo(120));
        }

        [Test]
        public void Eased_ItLeavesAndStopsSoftly_AndNeverTurnsBack()
        {
            Shot s = ShotList.Parse(One).Shots[0];
            Assert.That(s.At(0.05).A - s.At(0).A, Is.LessThan(0.2));
            Assert.That(s.At(4).A - s.At(3.95).A, Is.LessThan(0.2));
            for (double t = 0; t < 4; t += 0.05) Assert.That(s.At(t + 0.05).A, Is.GreaterThanOrEqualTo(s.At(t).A - 1e-9));
        }

        [Test]
        public void TheFightsSpeed_IsEasedBetweenItsMoments_WithinWhatTheViewerPlays()
        {
            Shot s = ShotList.Parse(One).Shots[0];
            Assert.That(s.SpeedAt(0), Is.EqualTo(1));
            Assert.That(s.SpeedAt(1.5), Is.EqualTo(0.3).Within(1e-9));
            Assert.That(s.SpeedAt(0.75), Is.EqualTo(0.65).Within(1e-9));
            Assert.That(s.SpeedAt(10), Is.EqualTo(1));
            Assert.That(ShotList.Parse(One.Replace("speed 0 1, 1.5 0.3, 3 1", "speed 0.1")).Shots[0].SpeedAt(1), Is.EqualTo(0.25), "a quarter is the slowest");
        }

        [Test]
        public void TheFightsTime_RunsByTheSpeeds_AndAShotReadsBackFromItsOwnText()
        {
            Shot s = ShotList.Parse(One).Shots[0];
            Assert.That(s.FightAt(0), Is.EqualTo(24));
            Assert.That(s.FightAt(1.5), Is.EqualTo(24 + 1.5 * 0.65).Within(1e-3), "eased from one to three tenths: their mean");
            Assert.That(s.FightAt(4) - s.FightAt(3), Is.EqualTo(1).Within(1e-3));
            Shot back = ShotList.Parse(s.Text()).Shots[0];
            Assert.That(back.Text(), Is.EqualTo(s.Text()));
            for (double t = 0; t <= 4; t += 0.5) Assert.That(back.At(t).A, Is.EqualTo(s.At(t).A).Within(1e-3));
        }

        [Test]
        public void TheGamesOwnLists_Read()
        {
            string folder = Path.Combine(TestData.Directory, "..", "..", "..", "StreamingAssets", "Film");
            int shots = 0;
            foreach (string file in Directory.GetFiles(folder, "*.txt"))
                try { shots += ShotList.Parse(File.ReadAllText(file)).Shots.Count; }
                catch (FormatException e) { Assert.Fail(Path.GetFileName(file) + ": " + e.Message); }
            Assert.That(shots, Is.GreaterThan(4));
        }
    }
}
