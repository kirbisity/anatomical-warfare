using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>A load in steps: all at once or a piece a frame it goes the same way in the same order; what waits for a worker does not hold the frame; left off, nothing of it goes on.</summary>
    public class LoadStepsTests
    {
        private static IEnumerator Inner(List<string> log, bool worker)
        {
            log.Add("inner 1");
            yield return "inner 1";
            if (worker) yield return Task.Run(() => { Thread.Sleep(80); lock (log) log.Add("worker"); });
            log.Add("inner 2 " + LoadSteps.Stepping);
            yield return "inner 2";
        }

        private static IEnumerator All(List<string> log, bool worker = false)
        {
            using var held = new Held(log);
            log.Add("a");
            yield return "a";
            yield return Inner(log, worker);
            LoadSteps.Mark(0.5f);
            for (int i = 0; i < 5; i++) { Thread.Sleep(4); log.Add("b" + i); yield return "b"; }
        }

        private sealed class Held : IDisposable
        {
            private readonly List<string> _log;
            public Held(List<string> log) { _log = log; log.Add("held"); }
            public void Dispose() => _log.Add("let go");
        }

        [Test]
        public void AllAtOnceAndAPieceAFrameGoTheSameWay()
        {
            var once = new List<string>();
            LoadSteps.Drain(All(once, true));
            var slowly = new List<string>();
            var steps = new LoadSteps(All(slowly, true));
            int frames = 0;
            while (!steps.Run(3)) { frames++; Assert.That(LoadSteps.Stepping, Is.False, "between two steps it is nobody's"); Thread.Sleep(1); }
            Assert.That(slowly, Is.EqualTo(once));
            Assert.That(once[^1], Is.EqualTo("let go"));
            Assert.That(once, Does.Contain("inner 2 True"));
            Assert.That(frames, Is.GreaterThan(5), "the frames went on");
            Assert.That(LoadSteps.Share, Is.EqualTo(1f));
        }

        [Test]
        public void AFrameWaitsForNoWorker()
        {
            var steps = new LoadSteps(All(new List<string>(), true));
            double longest = 0;
            while (true)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                bool over = steps.Run(5);
                longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds);
                if (over) break;
                Thread.Sleep(2);
            }
            Assert.That(longest, Is.LessThan(60), "a worker of 80 ms does not hold the frame");
        }

        [Test]
        public void LeftOffItLetsGoAtOnceAndTheNextLoadWaitsForItsWorker()
        {
            var log = new List<string>();
            var steps = new LoadSteps(All(log, true));
            steps.Run(0);
            steps.Run(0);
            steps.Run(0);
            steps.Run(0);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            steps.Abandon();
            Assert.That(clock.Elapsed.TotalMilliseconds, Is.LessThan(40));
            Assert.That(log, Does.Contain("let go").And.Not.Contain("b0"));
            Assert.That(steps.Over, Is.True);
            LoadSteps.Drain(All(log));
            Assert.That(log.IndexOf("worker"), Is.InRange(0, log.LastIndexOf("held")), "the worker's end first");
        }

        [Test]
        public void EachPieceDoneIsCountedAndAFailedLoadSaysWhereItWas()
        {
            int before = LoadSteps.Pieces;
            var steps = new LoadSteps(All(new List<string>()));
            Assert.That(steps.Where(), Does.Contain("none"));
            int was = before, frames = 0;
            while (!steps.Run(0)) { frames++; Assert.That(LoadSteps.Pieces, Is.GreaterThanOrEqualTo(was)); was = LoadSteps.Pieces; }
            Assert.That(LoadSteps.Pieces - before, Is.EqualTo(steps.Done).And.EqualTo(8));
            IEnumerator Bad() { yield return "the well"; throw new InvalidOperationException("no"); }
            var bad = new LoadSteps(Bad());
            Assert.Throws<InvalidOperationException>(() => bad.Finish());
            Assert.That(bad.Where(), Does.Contain("1 steps").And.Contain("the well"));
        }

        [Test]
        public void WhatIsThrownComesOutOfTheFrameThatHadIt()
        {
            IEnumerator Bad() { yield return "well"; throw new InvalidOperationException("no"); }
            Assert.Throws<InvalidOperationException>(() => LoadSteps.Drain(Bad()));
            Assert.That(LoadSteps.Stepping, Is.False);
            IEnumerator Worse() { yield return Task.Run(() => throw new InvalidOperationException("worker")); }
            Assert.Throws<InvalidOperationException>(() => LoadSteps.Drain(Worse()));
        }
    }
}
