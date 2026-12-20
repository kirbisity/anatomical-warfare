using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Lane smooth-near: how often the men near the man played move in the frames the live host writes, and what the sim sustains. Explicit: a
    /// measurement. It plays the red general of the big custom battle (BigBattleBench's file, <c>playAs</c> 0) and
    /// <list type="bullet">
    /// <item>ticks the live host as the player does (frames written) with the poses' blend off and on: the steps a second it sustains;</item>
    /// <item>steps the world and, after each step, reads every man's pelvis as stepped and as the frame draws it (LiveProxyBlend), and counts, for
    /// the men up within <see cref="Near"/> m of the man played and for the rest, the share of steps in which each moved: a man posed only on his
    /// beat (a proxy) stands still between beats as stepped.</item>
    /// </list>
    /// Run: <c>dotnet test unity/dotnet-sim -c Release --filter Name~NearMenMoveEveryFrame</c>; HACS_BENCH_OUT appends the lines to a file.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class SmoothNearBench
    {
        /// <summary>The reach (m) counted as near the man played (WORLD.tiers.unseen.far: what he watches exchanges within).</summary>
        public const double Near = 15;
        /// <summary>A pelvis moved by less than this (m) in a step stood still.</summary>
        public const double Still = 1e-6;

        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string F(double v, string format = "0.00") => v.ToString(format, CultureInfo.InvariantCulture);

        private static BigBattleBench.Run StartPlayed(int n)
        {
            var run = new BigBattleBench.Run();
            run.Host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(n / 2) + "},\"seed\":1,\"playAs\":0}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(run.Errors, Is.Empty, "the start");
            return run;
        }

        private sealed class Share
        {
            public long Moved, Seen;
            public double Of => Seen > 0 ? (double)Moved / Seen : 0;
        }

        [TestCase(510), TestCase(120), Timeout(1800000)]
        public void NearMenMoveEveryFrame(int n)
        {
            int warm = Env("HACS_BENCH_WARM", 30), measured = Env("HACS_BENCH_STEPS", 240);
            var o = new StringBuilder();
            o.Append("### smooth-near, custom").Append(n).Append(", the red general played; ").Append(measured).Append(" steps after ").Append(warm).Append('\n');

            // 1. the steps a second the live host sustains (each step's frame written), the poses' blend off and on, twice each in turn (the first run warms the JIT)
            foreach (bool blend in new[] { false, true, false, true })
            {
                BigBattleBench.Run live = StartPlayed(n);
                live.Host.SmoothProxies = blend;
                int tick = 0;
                while (live.Host.Host.Steps < warm) BigBattleBench.Tick(live, tick++, BigBattleBench.CameraView);
                int steps0 = live.Host.Host.Steps;
                var sw = Stopwatch.StartNew();
                while (live.Host.Host.Steps - steps0 < measured) BigBattleBench.Tick(live, tick++, BigBattleBench.CameraView);
                double ms = sw.Elapsed.TotalMilliseconds / (live.Host.Host.Steps - steps0);
                Assert.That(live.Errors, Is.Empty);
                o.Append("live host, poses blended ").Append(blend ? "on " : "off").Append(": ").Append(F(ms)).Append(" ms a step, so ").Append(F(1000 / ms, "0.0"))
                    .Append(" steps/s sustained (60 is real time); poses blended in the last frame ").Append(live.Host.ProxiesBlended).Append('\n');
            }

            // 2. who moves in each step, as stepped and as drawn
            BigBattleBench.Run run = StartPlayed(n);
            SimHost host = run.Host.Host;
            World world = run.Host.World;
            LiveHostData data = BigBattleBench.HostData.Value;
            int player = host.Command.Player ?? -1;
            Assert.That(player, Is.GreaterThanOrEqualTo(0), "a man played");
            BigBattleBench.Tick(run, 0, BigBattleBench.CameraView);
            var blendOf = new LiveProxyBlend();
            int men = world.Fighters.Count, pelvis = P.Pelvis * 3;
            var steppedWas = new double[men * 3];
            var drawnWas = new double[men * 3];
            Share nearStepped = new Share(), nearDrawn = new Share(), farStepped = new Share(), farDrawn = new Share(), nearProxyStepped = new Share(), nearProxyDrawn = new Share();
            var nearDetail = new SortedDictionary<string, long>();
            long blendTicks = 0;
            int blendSteps = 0;
            for (int s = 0; s < warm + measured; s++)
            {
                SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                Stepping.Step(world, SimStep.Step, null);
                double[] me = world.Fighters[player].X;
                double meX = me[pelvis], meZ = me[pelvis + 2];
                var detail = new string[men];
                var stepped = new double[men * 3];
                for (int i = 0; i < men; i++)
                {
                    detail[i] = world.Fighters[i].Detail;
                    for (int a = 0; a < 3; a++) stepped[i * 3 + a] = world.Fighters[i].X[pelvis + a];
                }
                long t0 = Stopwatch.GetTimestamp();
                blendOf.Apply(world, 0);
                long t1 = Stopwatch.GetTimestamp();
                var drawn = new double[men * 3];
                for (int i = 0; i < men; i++) for (int a = 0; a < 3; a++) drawn[i * 3 + a] = world.Fighters[i].X[pelvis + a];
                long t2 = Stopwatch.GetTimestamp();
                blendOf.Restore();
                long t3 = Stopwatch.GetTimestamp();
                if (s >= warm) { blendTicks += (t1 - t0) + (t3 - t2); blendSteps++; }
                if (s > warm)
                {
                    for (int i = 0; i < men; i++)
                    {
                        Fighter f = world.Fighters[i];
                        if (i == player || f.State != FighterStates.Up || f.Dormant == true) continue;
                        double dx = stepped[i * 3] - meX, dz = stepped[i * 3 + 2] - meZ;
                        bool near = dx * dx + dz * dz < Near * Near;
                        bool movedStepped = Moved(stepped, steppedWas, i), movedDrawn = Moved(drawn, drawnWas, i);
                        Count(near ? nearStepped : farStepped, movedStepped);
                        Count(near ? nearDrawn : farDrawn, movedDrawn);
                        if (near && detail[i] == FighterDetails.Proxy) { Count(nearProxyStepped, movedStepped); Count(nearProxyDrawn, movedDrawn); }
                        if (near) nearDetail[detail[i] ?? "none"] = (nearDetail.TryGetValue(detail[i] ?? "none", out long c) ? c : 0) + 1;
                    }
                }
                Array.Copy(stepped, steppedWas, stepped.Length);
                Array.Copy(drawn, drawnWas, drawn.Length);
            }
            o.Append("men up within ").Append(F(Near, "0")).Append(" m of the man played, the share of steps each moved: as stepped ").Append(F(100 * nearStepped.Of, "0.0"))
                .Append("%, as the frame draws them ").Append(F(100 * nearDrawn.Of, "0.0")).Append("% (").Append(nearStepped.Seen).Append(" man-steps)\n");
            o.Append("  of them the poses (proxies): as stepped ").Append(F(100 * nearProxyStepped.Of, "0.0")).Append("%, drawn ").Append(F(100 * nearProxyDrawn.Of, "0.0"))
                .Append("% (").Append(nearProxyStepped.Seen).Append(" man-steps); near men by detail:");
            foreach (KeyValuePair<string, long> kv in nearDetail) o.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
            o.Append('\n');
            o.Append("the blend and the putting back: ").Append(F(blendTicks * 1000.0 / Stopwatch.Frequency / blendSteps, "0.000")).Append(" ms a step\n");
            o.Append("men up farther: as stepped ").Append(F(100 * farStepped.Of, "0.0")).Append("%, drawn ").Append(F(100 * farDrawn.Of, "0.0")).Append("% (").Append(farStepped.Seen).Append(" man-steps)\n");
            Console.WriteLine(o.ToString());
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, o.ToString());
        }

        private static bool Moved(double[] now, double[] was, int i)
        {
            double dx = now[i * 3] - was[i * 3], dy = now[i * 3 + 1] - was[i * 3 + 1], dz = now[i * 3 + 2] - was[i * 3 + 2];
            return dx * dx + dy * dy + dz * dz > Still * Still;
        }

        private static void Count(Share share, bool moved)
        {
            share.Seen++;
            if (moved) share.Moved++;
        }
    }
}
