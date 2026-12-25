using System.Collections.Generic;
using System.Linq;
using Hacs.Viewer.Audio;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>What a fight was heard as, kept and found again by the moment (SoundMemory).</summary>
    public class SoundMemoryTests
    {
        private static SoundEvent Step(double t, int who) => new SoundEvent { Type = "step", T = t, Who = who };
        private static List<AudioFighter> Men(double x) { var man = new AudioFighter { Id = 0, State = "up" }; man.Head[0] = x; return new List<AudioFighter> { man }; }

        [Test]
        public void EachEventIsHeardOnceAtItsOwnMomentHoweverTheMomentGoesBy()
        {
            var memory = new SoundMemory();
            // (the simulation's clock runs 3 s before the frames')
            for (int tick = 1; tick <= 100; tick++) memory.Add(tick / 60.0, 3 + tick / 60.0, new List<SoundEvent> { Step(3 + (tick - 0.5) / 60.0, tick) }, 0, Men(tick));
            Assert.That(memory.Count, Is.EqualTo(100));
            var heard = new List<SoundEvent>();
            for (double at = 0; at < 2; at += 0.013) memory.Between(at, at + 0.013, heard);
            Assert.That(heard.Select(e => e.Who), Is.EqualTo(Enumerable.Range(1, 100)));
            heard.Clear();
            memory.Between(0.5, 0.6, heard);
            Assert.That(heard.Count, Is.EqualTo(6));
            memory.Between(0.6, 0.5, heard);
            Assert.That(heard.Count, Is.EqualTo(6), "nothing backwards");
        }

        [Test]
        public void TheMenAreAsTheyWereThen()
        {
            var memory = new SoundMemory();
            List<AudioFighter> men = Men(0);
            for (int tick = 0; tick <= 60; tick++) { men[0].Head[0] = tick; memory.Add(tick / 60.0, tick / 60.0, new List<SoundEvent>(), 0, men); }
            var then = new List<AudioFighter>();
            memory.MenAt(0.5, then);
            Assert.That(then[0].Head[0], Is.InRange(23, 30));
            memory.MenAt(-1, then);
            Assert.That(then[0].Head[0], Is.EqualTo(0));
            memory.Clear();
            memory.MenAt(0.5, then);
            Assert.That(then, Is.Empty);
        }

        [Test]
        public void ASoundRunSlowlyIsLongerAndDeeper()
        {
            var cue = new AudioCue { When = 10, Rate = 1, Seconds = 0.4, Fade = 0.1, FadeAt = 10.3, Stop = 10.405 };
            cue.RunAt(0.5);
            Assert.That(cue.Rate, Is.EqualTo(0.5));
            Assert.That(cue.Seconds, Is.EqualTo(0.8).Within(1e-9));
            Assert.That(cue.FadeAt, Is.EqualTo(10.6).Within(1e-9));
            Assert.That(cue.Stop, Is.EqualTo(10.81).Within(1e-9));
        }
    }
}
