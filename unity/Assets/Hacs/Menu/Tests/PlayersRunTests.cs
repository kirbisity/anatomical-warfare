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
            // (a fight of `seconds` at these frames a second by the step it stands at)
            string Fight(ref string kept, double high, double medium, double low, double first = 0, double seconds = 90)
            {
                var watch = new AutoQuality.Watch(kept, AutoQuality.High);
                string begun = watch.Step;
                for (double t = 0; t < seconds;)
                {
                    // (low is drawn only by a fight begun at it)
                    string drawn = watch.Step == AutoQuality.Low ? begun : watch.Step;
                    double fps = t < AutoQuality.Watch.Skip && first > 0 ? first : drawn == AutoQuality.High ? high : drawn == AutoQuality.Medium ? medium : low;
                    t += 1 / fps;
                    if (watch.Frame(1 / fps) && (!watch.OnTrial || watch.Step == AutoQuality.Low)) kept = watch.Kept;
                }
                return watch.Step;
            }
            string mind = null;
            Assert.That(Fight(ref mind, 60, 60, 60, first: 15) + mind, Is.EqualTo("high"), "quick, and nothing to remember; the first seconds are the loading's last");
            Assert.That(Fight(ref mind, 32, 48, 60) + " " + mind, Is.EqualTo("medium medium"), "slow, and a step down helps");
            Assert.That(Fight(ref mind, 32, 48, 60) + " " + mind, Is.EqualTo("medium medium"));
            mind = null;
            Assert.That(Fight(ref mind, 30, 30, 30) + " " + mind, Is.EqualTo("high high!"), "held at thirty by a screen or a battery: the picture is given back");
            Assert.That(Fight(ref mind, 30, 30, 30) + " " + mind, Is.EqualTo("high high!"));
            mind = null;
            Assert.That(Fight(ref mind, 32, 60, 60, seconds: 28), Is.EqualTo("medium"));
            Assert.That(mind, Is.Null, "over too soon to tell");
            mind = null;
            Assert.That(Fight(ref mind, 15, 25, 38) + " " + mind, Is.EqualTo("low low?25.0"), "still slow: low, from the next fight");
            Assert.That(Fight(ref mind, 15, 25, 38) + " " + mind, Is.EqualTo("low low"));
            mind = "low?25.0";
            Assert.That(Fight(ref mind, 15, 25, 25) + " " + mind, Is.EqualTo("medium medium!"), "low did not help");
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
