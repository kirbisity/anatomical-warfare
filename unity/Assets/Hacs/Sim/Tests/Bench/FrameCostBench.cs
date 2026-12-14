using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Perf lane (u-perf-frame): what the live host writes around each sim step, part by part. Explicit. It steps a big custom battle as the live
    /// host does and, after each step, times the parts of the frame write on its own encoder over the same world (the encoder's state is its own,
    /// so its bytes are the host's): events collected, frame encoded, the packet copies, the wounds log, the recorder's entries, the world hash.
    /// Run: <c>dotnet test unity/dotnet-sim -c Release --filter Name~FrameWriteIsTimed</c> with DOTNET_TieredCompilation=0. HACS_BENCH_OUT appends
    /// the table to a file; HACS_BENCH_WIRE picks the HRPL version (default 14, the viewer's).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class FrameCostBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        [TestCase(60), TestCase(510), Timeout(1800000)]
        public void FrameWriteIsTimed(int n)
        {
            int warm = Env("HACS_BENCH_WARM", 10), measured = Env("HACS_BENCH_STEPS", 120), wire = Env("HACS_BENCH_WIRE", 14);
            BigBattleBench.Run run = BigBattleBench.Start(n, wire);
            SimHost host = run.Host.Host;
            World world = run.Host.World;
            LiveHostData data = BigBattleBench.HostData.Value;
            var encoder = new LiveEncoder(data.T, world, new HrplSpec { Title = "bench", Key = "bench", Place = null, Stride = 1 }, data.Faces, wire, wire >= HrplEra.Version ? data.Era : null);
            var wounds = new LiveWounds(data.T, world);
            var recorder = new HostRecorder(host.Orders, world, 60);
            BigBattleBench.Tick(run, 0);
            string[] parts = { "collect events", "encode frame", "packet copies", "wounds log", "recorder Step", "recorder StepDone", "world hash" };
            var ms = new double[parts.Length];
            var kb = new long[parts.Length];
            long frameBytes = 0;
            uint sum = 2166136261u;
            var buffer = new HrplWriter();
            int frame = 0;
            long b = 0, t = 0;
            for (int s = 0; s < warm + measured; s++)
            {
                SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                Stepping.Step(world, SimStep.Step, null);
                bool counted = s >= warm;
                var kept = new List<SimEvent>();
                Mark(ref b, ref t);
                encoder.Collect(frame, kept);
                Lap(counted, 0, b, t, ms, kb);
                buffer.Reset();
                Mark(ref b, ref t);
                encoder.WriteFrame(frame, buffer, false);
                Lap(counted, 1, b, t, ms, kb);
                Mark(ref b, ref t);
                byte[] done = buffer.Done();
                var o = new HrplWriter(128);
                o.U32(frame); o.U8(0); o.Bytes(done);
                byte[] packet = o.Done();
                Lap(counted, 2, b, t, ms, kb);
                if (counted) frameBytes += packet.Length;
                for (int k = 0; k < packet.Length; k++) sum = (sum ^ packet[k]) * 16777619u;
                Mark(ref b, ref t);
                wounds.Frame();
                Lap(counted, 3, b, t, ms, kb);
                Mark(ref b, ref t);
                recorder.Step(host.Command);
                Lap(counted, 4, b, t, ms, kb);
                Mark(ref b, ref t);
                recorder.StepDone(world);
                Lap(counted, 5, b, t, ms, kb);
                Mark(ref b, ref t);
                WorldHash.Of(world);
                Lap(counted, 6, b, t, ms, kb);
                frame++;
            }
            double per = 1.0 / measured;
            var sb = new StringBuilder();
            sb.Append("### frame write, ").Append(world.Fighters.Count).Append(" fighters, HRPL ").Append(wire).Append(", ").Append(measured).Append(" steps after ").Append(warm)
                .Append(" warm-up; frame packet ").Append(F(frameBytes * per / 1024)).Append(" KB/step\n");
            sb.Append("frames checksum (FNV of every frame packet, warm-up too) ").Append(sum.ToString("x8")).Append("\n");
            sb.Append("| part | ms/step | KB allocated/step |\n|---|---:|---:|\n");
            double tot = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                sb.Append("| ").Append(parts[i]).Append(" | ").Append(F(ms[i] * per)).Append(" | ").Append(F(kb[i] * per / 1024)).Append(" |\n");
                tot += ms[i] * per;
            }
            sb.Append("| total of the parts | ").Append(F(tot)).Append(" | |\n");
            Emit(sb.ToString());
        }


        /// <summary>The encode's own parts, as LiveEncoder.WriteFrame does them (on this test's encoder), per section: head, the five channel sections, the writes, the face block.</summary>
        [TestCase(510), Timeout(1800000)]
        public void FrameEncodeIsTimedBySection(int n)
        {
            int warm = Env("HACS_BENCH_WARM", 10), measured = Env("HACS_BENCH_STEPS", 120), wire = Env("HACS_BENCH_WIRE", 14);
            BigBattleBench.Run run = BigBattleBench.Start(n, wire);
            SimHost host = run.Host.Host;
            World world = run.Host.World;
            LiveHostData data = BigBattleBench.HostData.Value;
            var encoder = new LiveEncoder(data.T, world, new HrplSpec { Title = "bench", Key = "bench", Place = null, Stride = 1 }, data.Faces, wire, wire >= HrplEra.Version ? data.Era : null);
            IBoutView bout = world;
            string[] names = { "head", "particles", "held", "shield", "horse", "arms", "write" };
            var ms = new double[names.Length];
            var kb = new long[names.Length];
            BigBattleBench.Tick(run, 0);
            var buffer = new HrplWriter();
            for (int s = 0; s < warm + measured; s++)
            {
                SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                Stepping.Step(world, SimStep.Step, null);
                bool counted = s >= warm;
                buffer.Reset();
                long b = 0, t = 0;
                for (int index = 0; index < bout.Men.Count; index++)
                {
                    Mark(ref b, ref t);
                    HrplHead head = HrplFrames.Head(bout, encoder.State, index);
                    Lap(counted, 0, b, t, ms, kb);
                    double[][] sections = new double[5][];
                    for (int sec = 0; sec < 5; sec++)
                    {
                        Mark(ref b, ref t);
                        sections[sec] = HrplFrames.Channels(bout, encoder.State, index, (HrplSection)sec);
                        Lap(counted, 1 + sec, b, t, ms, kb);
                    }
                    Mark(ref b, ref t);
                    var all = new List<double>();
                    for (int sec = 0; sec < 5; sec++) all.AddRange(sections[sec]);
                    HrplFrames.WriteHead(buffer, head);
                    HrplFrames.WriteChannels(buffer, all.ToArray(), encoder.State.Previous[index], 0, s == 0);
                    Lap(counted, 6, b, t, ms, kb);
                }
            }
            double per = 1.0 / measured;
            var sb = new StringBuilder("### frame encode by section, " + world.Fighters.Count + " fighters, HRPL " + wire + "\n| section | ms/step | KB/step |\n|---|---:|---:|\n");
            for (int i = 0; i < names.Length; i++) sb.Append("| ").Append(names[i]).Append(" | ").Append(F(ms[i] * per)).Append(" | ").Append(F(kb[i] * per / 1024)).Append(" |\n");
            Emit(sb.ToString());
        }


        /// <summary>The live host's tick against the steps in it, and what a tick adds beside the frames (the status packet with every man's HUD numbers, the look and the feel), called by name.</summary>
        [TestCase(510), Timeout(1800000)]
        public void TickTailIsTimed(int n)
        {
            int measured = Env("HACS_BENCH_STEPS", 120), wire = Env("HACS_BENCH_WIRE", 14);
            BigBattleBench.Run live = BigBattleBench.Start(n, wire);
            for (int i = 0; i < 3; i++) BigBattleBench.Tick(live, i);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var status = typeof(LiveHost).GetMethod("Status", flags);
            var look = typeof(LiveHost).GetMethod("LookPacket", flags);
            int steps0 = live.Host.Host.Steps;
            double tickMs = 0, statusMs = 0, lookMs = 0;
            long statusKb = 0;
            int tick = 3, ticks = 0;
            while (live.Host.Host.Steps - steps0 < measured)
            {
                long t = Stopwatch.GetTimestamp();
                BigBattleBench.Tick(live, tick++);
                tickMs += Ms(Stopwatch.GetTimestamp() - t);
                ticks++;
                long b = GC.GetAllocatedBytesForCurrentThread();
                t = Stopwatch.GetTimestamp();
                status.Invoke(live.Host, new object[] { 1, false, 0.0, 0.0, 0.0 });
                statusMs += Ms(Stopwatch.GetTimestamp() - t);
                statusKb += GC.GetAllocatedBytesForCurrentThread() - b;
                t = Stopwatch.GetTimestamp();
                look.Invoke(live.Host, new object[] { live.Host.World });
                lookMs += Ms(Stopwatch.GetTimestamp() - t);
            }
            int steps = live.Host.Host.Steps - steps0;
            var sb = new StringBuilder("### live tick, " + live.Host.World.Fighters.Count + " fighters, HRPL " + wire + ": " + ticks + " ticks, " + steps + " steps\n");
            sb.Append("tick ms/step ").Append(F(tickMs / steps)).Append("; per tick: status ").Append(F(statusMs / ticks)).Append(" ms, ").Append(F(statusKb / ticks / 1024.0)).Append(" KB; look ").Append(F(lookMs / ticks)).Append(" ms; steps per tick ").Append(F((double)steps / ticks)).Append("\n");
            Emit(sb.ToString());
        }

        private static void Mark(ref long b, ref long t) { b = GC.GetAllocatedBytesForCurrentThread(); t = Stopwatch.GetTimestamp(); }

        private static void Lap(bool counted, int i, long b, long t, double[] ms, long[] kb)
        {
            if (!counted) return;
            ms[i] += Ms(Stopwatch.GetTimestamp() - t);
            kb[i] += GC.GetAllocatedBytesForCurrentThread() - b;
        }

        private static void Emit(string text)
        {
            Console.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text + "\n");
        }
    }
}
