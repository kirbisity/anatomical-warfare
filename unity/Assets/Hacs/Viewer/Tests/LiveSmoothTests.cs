using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Lane smooth-near: the live playhead run on between the sim's answers (<see cref="LiveSmooth"/>) and the man played read where he is drawn
    /// (<see cref="PlayerTrail"/>). The answers are made up by a small model of the watch and the host: one tick in flight, each answer
    /// coming the tick's stepping later, steps of 1/60 s, at most 6 a tick, past 45 ms the time left dropped (SimHost.Tick).
    /// </summary>
    public sealed class LiveSmoothTests
    {
        private sealed class Model
        {
            public readonly System.Collections.Generic.List<double> Plain = new System.Collections.Generic.List<double>(), Smooth = new System.Collections.Generic.List<double>();
            public readonly System.Collections.Generic.List<int> Newest = new System.Collections.Generic.List<int>();
            public LiveSmooth Smoothing = new LiveSmooth();

            public Model(double displayDt, double stepMs, int seconds, int seed)
            {
                var random = new Random(seed);
                const double step = 1.0 / 60;
                double acc = 0, now = 0, owed = 0, answerAt = -1, since = 0, pendingSince = 0;
                int sent = 1, statuses = 1, pending = 0, newest = 0;
                bool inFlight = false;
                for (int f = 0; f < seconds / displayDt; f++)
                {
                    now += displayDt;
                    if (inFlight && now >= answerAt) { inFlight = false; statuses++; newest = pending - 1; since = pendingSince; }
                    owed += displayDt;
                    if (!inFlight)
                    {
                        acc += Math.Min(0.25, owed);
                        owed = 0;
                        int due = (int)Math.Min(6, Math.Floor(acc / step));
                        double cost = 0;
                        for (int s = 0; s < due; s++)
                        {
                            acc -= step;
                            cost += stepMs * (0.7 + 0.6 * random.NextDouble());
                            sent++;
                            if (cost > 45) { acc = Math.Min(acc, step * 0.999); break; }
                        }
                        pending = sent;
                        pendingSince = acc / step;
                        inFlight = true;
                        answerAt = now + Math.Max(cost / 1000, 0.0005);
                    }
                    Plain.Add(Math.Clamp(newest - 1 + since, 0, newest));
                    Smooth.Add(Smoothing.Frame(displayDt, 1 / step, statuses, newest, since));
                    Newest.Add(newest);
                }
            }

            /// <summary>The share of display frames (after the first second) whose playhead moved.</summary>
            public static double MovedShare(System.Collections.Generic.List<double> at)
            {
                int moved = 0, n = 0;
                for (int i = 61; i < at.Count; i++, n++) if (at[i] != at[i - 1]) moved++;
                return (double)moved / n;
            }
        }

        [Test]
        public void ASimThatAnswersEveryFrameIsDrawnExactlyAsBefore()
        {
            var duel = new Model(1 / 60.0, 2, 20, 1);
            for (int i = 0; i < duel.Plain.Count; i++) Assert.That(duel.Smooth[i], Is.EqualTo(duel.Plain[i]), "frame " + i);
            Assert.That(duel.Smoothing.Lead, Is.EqualTo(0));
        }

        [Test]
        public void ASlowSimIsDrawnMovingEveryFrameNeverPastItsNewestNorBackwards()
        {
            foreach (double stepMs in new[] { 20.0, 43.0 })
            {
                var big = new Model(1 / 60.0, stepMs, 20, 2);
                Assert.That(Model.MovedShare(big.Plain), Is.LessThan(0.5), "the plain playhead holds still between answers (" + stepMs + " ms a step)");
                Assert.That(Model.MovedShare(big.Smooth), Is.GreaterThan(0.95), "the smoothed one moves nearly every frame (" + stepMs + " ms a step)");
                for (int i = 1; i < big.Smooth.Count; i++)
                {
                    Assert.That(big.Smooth[i], Is.LessThanOrEqualTo(big.Newest[i]), "never past the newest frame");
                    Assert.That(big.Smooth[i], Is.GreaterThanOrEqualTo(big.Smooth[i - 1]), "never backwards");
                }
                // (it keeps the sim's own pace: over the run it is no further behind than the plain playhead's worst)
                int last = big.Smooth.Count - 1;
                Assert.That(big.Plain[last] - big.Smooth[last], Is.LessThan(8), "how far behind the plain playhead it ends");
            }
        }

        [Test]
        public void ANewBoutStartsFromThePlainPlayhead()
        {
            var smooth = new LiveSmooth();
            for (int i = 0; i < 10; i++) smooth.Frame(1 / 60.0, 60, 1 + i / 3, 100 + (i / 3) * 3, 0.5);
            double at = smooth.Frame(1 / 60.0, 60, 1, 0, 0.25);
            Assert.That(at, Is.EqualTo(0), "frame 0 of the new bout");
        }

        [Test]
        public void TheManPlayedIsReadBetweenTwoAnswers()
        {
            var trail = new PlayerTrail();
            trail.Add(10, new LivePlayer { Fighter = 3, MeX = 0, MeY = 1, MeZ = 0, Facing = Math.PI - 0.1, FoeX = double.NaN, IntentX = double.NaN });
            trail.Add(14, new LivePlayer { Fighter = 3, MeX = 4, MeY = 1, MeZ = -2, Facing = -Math.PI + 0.1, FoeX = double.NaN, IntentX = double.NaN });
            LivePlayer mid = trail.At(12);
            Assert.That(mid.MeX, Is.EqualTo(2).Within(1e-9));
            Assert.That(mid.MeZ, Is.EqualTo(-1).Within(1e-9));
            Assert.That(Math.Abs(Math.IEEERemainder(mid.Facing - Math.PI, 2 * Math.PI)), Is.LessThan(1e-9), "turned the short way round, through pi");
            Assert.That(trail.At(20).MeX, Is.EqualTo(4), "past the newest: the newest");
            Assert.That(trail.At(0).MeX, Is.EqualTo(0), "before the oldest: the oldest");
            trail.Add(30, new LivePlayer { Fighter = 5, MeX = 9, FoeX = double.NaN, IntentX = double.NaN });
            Assert.That(trail.At(20).Fighter, Is.EqualTo(5), "another man played: not blended with the one before");
        }
    }
}
