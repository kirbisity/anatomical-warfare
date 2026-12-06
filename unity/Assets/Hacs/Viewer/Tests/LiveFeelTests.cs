using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice LS3, the page's pace (Live/LiveFeel.cs) against Tests/Golden/feel.json (unity/Tools~/golden/feel.mjs): drama.js, hitfeel.js and artdrama.js run on
    /// scripted fights, the product of their paces (main.js fightPace) sampled every 1/60 s, and the knockout's 0.15x for 2.8 s at the page's numbers.
    /// </summary>
    public class LiveFeelTests
    {
        [Serializable] private class Golden { public Run[] runs; }
        [Serializable] private class Run { public string name; public int player, fighters, frames; public Step[] steps; public double[] samples, lens; }
        [Serializable] private class Step { public double now; public FeelEvent[] events; }

        private static readonly Golden G = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", "feel.json")));

        [Test]
        public void The_pace_frame_for_frame_as_the_JS()
        {
            Assert.AreEqual(2, G.runs.Length);
            foreach (Run run in G.runs)
            {
                var feel = new LiveFeel();
                int at = 0;
                double least = 1;
                for (int f = 0; f < run.frames; f++)
                {
                    double now = f / 60.0;
                    if (at < run.steps.Length && Math.Abs(run.steps[at].now - now) < 1e-9)
                    {
                        foreach (FeelEvent e in run.steps[at].events) feel.Hear(e, run.player, run.fighters, now);
                        at++;
                    }
                    double scale = feel.TimeScale(now), hit = feel.HitPace(now), art = feel.ArtPace(now);
                    if (run.player >= 0) feel.Frame(now);
                    int s = f * 5;
                    Assert.AreEqual(run.samples[s], now, 1e-12, run.name);
                    Assert.AreEqual(run.samples[s + 2], scale, 1e-12, run.name + " drama at frame " + f);
                    Assert.AreEqual(run.samples[s + 3], hit, 1e-12, run.name + " hit feel at frame " + f);
                    Assert.AreEqual(run.samples[s + 4], art, 1e-12, run.name + " art drama at frame " + f);
                    Assert.AreEqual(run.samples[s + 1], scale * hit * art, 1e-12, run.name + " fight pace at frame " + f);
                    double[] focus;
                    feel.Lens(now, (fighter, particle) => new[] { 1 + 0.5 * Math.Sin(now), 1.2 + particle * 0.01, 2 + fighter }, out double amount, out _, out focus, out _);
                    int l = f * 4;
                    Assert.AreEqual(run.lens[l], amount, 1e-12, run.name + " lens at frame " + f);
                    if (amount > 0) for (int a = 0; a < 3; a++) Assert.AreEqual(run.lens[l + 1 + a], focus[a], 1e-12, run.name + " focus " + a + " at frame " + f);
                    least = Math.Min(least, scale * hit * art);
                }
                Assert.AreEqual(run.steps.Length, at, run.name + ": every step heard");
                Assert.Less(least, 0.2, run.name + " had slow motion");
            }
        }

        [Test]
        public void A_knockout_gives_015x_for_28_seconds_at_the_pages_numbers()
        {
            var feel = new LiveFeel();
            feel.StartMoment(new FeelMoment { kind = "knockout", fighter = 1, particle = 0 }, 10.0);
            Assert.AreEqual(1.0, feel.TimeScale(10.0), 1e-12, "the slide in starts at full pace");
            Assert.AreEqual(0.15, feel.TimeScale(10.18), 1e-12, "slowest after the 0.18 s ease in");
            Assert.AreEqual(0.15, feel.TimeScale(11.5), 1e-12, "held through 55% of 2.8 s");
            Assert.IsTrue(feel.MomentPlaying(12.7));
            Assert.AreEqual(1.0, feel.TimeScale(12.8), 1e-12, "gone at 2.8 s");
            Assert.IsFalse(feel.MomentPlaying(12.81));
        }

        [Test]
        public void A_tree_between_the_camera_and_the_man_pulls_the_follow_camera_in()
        {
            // the follow camera stands behind him (his facing 0: the camera at -x); trunks 2.5 m round him are in its way, as cameraarm.js's arm and occluders.js's posts say
            LivePlayer me() => new LivePlayer { Fighter = 0, MeX = 0, MeY = 1, MeZ = 0, Facing = 0, IntentX = double.NaN, IntentZ = double.NaN, FoeX = double.NaN, FoeY = double.NaN, FoeZ = double.NaN };
            var open = new LivePad();
            open.Begin(0);
            var shut = new LivePad();
            var grid = new OccluderGrid();
            // (a ring of trunks round him, 2.5 m out: whichever way the camera stands, one is between it and him)
            for (int k = 0; k < 16; k++) grid.AddPost(2.5 * Math.Cos(k * Math.PI / 8), 2.5 * Math.Sin(k * Math.PI / 8), 0.45, 0, 9);
            shut.World = grid;
            shut.Begin(0);
            for (int f = 0; f < 120; f++) { open.Step(me(), f / 60.0, 1 / 60.0); shut.Step(me(), f / 60.0, 1 / 60.0); }
            float free = Vector3.Distance(open.Eye, open.Target), near = Vector3.Distance(shut.Eye, shut.Target);
            Assert.Greater(free, 2f, "the open camera stands back");
            Assert.Greater(shut.Pulled, 0.5, "the arm pulled it in");
            Assert.Less(near, free - 0.5f, "the camera is nearer him with a tree in the way");
            Assert.Less(shut.Room, 1.0, "and the follow camera is told it is hemmed in");
        }

        [Test]
        public void A_smaller_moment_does_not_cut_a_bigger_short()
        {
            var feel = new LiveFeel();
            feel.StartMoment(new FeelMoment { kind = "severed" }, 0);
            feel.StartMoment(new FeelMoment { kind = "staggered" }, 0.5);
            Assert.AreEqual("severed", feel.Active.Kind);
        }
    }
}
