#if !UNITY_5_3_OR_NEWER // dotnet-sim only: it links the viewer's LiveSmooth (Hacs.Sim.Tests.csproj), which Unity's Hacs.Sim.Tests assembly does not see
using System;
using System.Collections.Generic;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane smooth-near: the live playhead run on between the sim's answers (<see cref="LiveSmooth"/>; the man played read where he is drawn is
    /// Viewer/Tests/PlayerTrailTests). The answers are made up by a small model of the watch and the host: one tick in flight, each answer coming
    /// the tick's stepping later, steps of 1/60 s, at most 6 a tick, past 45 ms the time left dropped (SimHost.Tick).
    /// </summary>
    public sealed class LiveSmoothTests
    {
        private sealed class Model
        {
            public readonly List<double> Plain = new List<double>(), Smooth = new List<double>();
            public readonly List<int> Newest = new List<int>();
            public readonly LiveSmooth Smoothing = new LiveSmooth();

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
            public static double MovedShare(List<double> at)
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
                // (it keeps the sim's own pace: it ends no further behind the plain playhead than a few frames)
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
    }
}
#endif
