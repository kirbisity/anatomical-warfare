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
        public void WhatIsSaidOfAFailedFight_IsThereInBothLanguages()
        {
            foreach (string key in new[] { "fail.start", "fail.stopped", "load.leave", "load.leavePad" })
                Assert.That(HudWords.Of(Lang.Zh, key), Is.Not.EqualTo(key).And.Not.EqualTo(HudWords.Of(Lang.En, key)));
        }
    }
}
