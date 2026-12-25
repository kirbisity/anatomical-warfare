using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>When the fight waits for a player who has gone to another window.</summary>
    public class PlayersRunTests
    {
        [Test]
        public void APersonsFightWaits_AnAutomatedOneGoesOn()
        {
            Assert.That(PlayersRun.Of(new[] { "Anatomical Warfare.exe" }), Is.True);
            Assert.That(PlayersRun.Of(new[] { "Anatomical Warfare.exe", "-screen-fullscreen", "0", "-hacsDev" }), Is.True);
            foreach (string arg in new[] { "-mute", "-batchmode", "-hacsProof", "-hacsWalk", "-hacsShots", "-hacsPlay" })
                Assert.That(PlayersRun.Of(new[] { "Anatomical Warfare.exe", arg }), Is.False, arg);
            Assert.That(PlayersRun.PausesAway(focused: false, players: true, fighting: true, paused: false), Is.True);
            Assert.That(PlayersRun.PausesAway(true, true, true, false), Is.False, "he is there");
            Assert.That(PlayersRun.PausesAway(false, false, true, false), Is.False, "nobody plays it");
            Assert.That(PlayersRun.PausesAway(false, true, false, false), Is.False, "the fight is over");
            Assert.That(PlayersRun.PausesAway(false, true, true, true), Is.False, "paused already: only he goes on with it");
        }

        [Test]
        public void TheQualityByItself_BeginsByTheCard_AndGoesDownOnlyForAStretchOfSlowPlay()
        {
            Assert.That(AutoQuality.Guess("NVIDIA GeForce RTX 4070 Laptop GPU", 8000), Is.EqualTo(AutoQuality.High));
            Assert.That(AutoQuality.Guess("Intel(R) UHD Graphics 620", 8100), Is.EqualTo(AutoQuality.Low));
            Assert.That(AutoQuality.Guess("AMD Radeon(TM) Graphics", 2000), Is.EqualTo(AutoQuality.Medium));
            Assert.That(AutoQuality.Guess("NVIDIA GeForce GTX 1050", 2048), Is.EqualTo(AutoQuality.Medium));
            Assert.That(AutoQuality.Guess(null, 0), Is.EqualTo(AutoQuality.High), "nothing known: measured");
            Assert.That(AutoQuality.Lower(AutoQuality.High), Is.EqualTo(AutoQuality.Medium));
            Assert.That(AutoQuality.Lower(AutoQuality.Medium), Is.EqualTo(AutoQuality.Low));
            AutoQuality.Meter Played(double first, double then, double stall = 0)
            {
                var meter = new AutoQuality.Meter();
                for (double t = 0; t < AutoQuality.Meter.Skip; t += first) meter.Frame(first);
                if (stall > 0) meter.Frame(stall);
                for (int i = 0; i < 5000 && !meter.Done; i++) meter.Frame(then);
                return meter;
            }
            Assert.That(Played(1 / 60.0, 1 / 60.0).Slow, Is.False);
            Assert.That(Played(1 / 60.0, 1 / 30.0).Slow, Is.True);
            Assert.That(Played(1 / 15.0, 1 / 60.0).Slow, Is.False, "the first seconds are the loading's last");
            Assert.That(Played(1 / 60.0, 1 / 55.0, 3).Slow, Is.False, "a window dragged is no slow picture");
        }

        [Test]
        public void APc_IsNotOfferedThePhonesPicture()
        {
            Assert.That(DisplaySettings.Offered(DisplaySettings.Quality, false, "auto"), Does.Not.Contain("phonelow").And.Contain("high"));
            Assert.That(DisplaySettings.Offered(DisplaySettings.Quality, true, "auto"), Does.Contain("phonelow"));
            Assert.That(DisplaySettings.Offered(DisplaySettings.Quality, false, "phonelow"), Does.Contain("phonelow"), "what stands is shown");
        }

        [Test]
        public void WhatIsSaidOfAFailedFight_IsThereInBothLanguages()
        {
            foreach (string key in new[] { "fail.start", "fail.stopped", "load.leave", "load.leavePad" })
                Assert.That(HudWords.Of(Lang.Zh, key), Is.Not.EqualTo(key).And.Not.EqualTo(HudWords.Of(Lang.En, key)));
        }
    }
}
