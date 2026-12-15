using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Perf lane (u-simprof): where a big custom battle's step goes. Explicit: it is a measurement, not a check. It builds the world the player's
    /// proof builds (<c>-hacsBattle customN</c>: Player/BigBattle.cs's file, England against Japan, through the host's own start packet), then steps
    /// it with the live host's step (SimStep.ThinkStep then Stepping.Step, as SimHost.Tick does) under a probe that times every phase and counts the
    /// bytes the thread allocated in it. Run: <c>dotnet test unity/dotnet-sim -c Release --filter Name~StepsAreTimedByPhase</c>. Output goes to the
    /// test's console and, when HACS_BENCH_OUT is set, is appended to that file.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class BigBattleBench
    {
        private static readonly int Warm = Env("HACS_BENCH_WARM", 10), Measured = Env("HACS_BENCH_STEPS", 120);

        private static readonly bool Camera = Environment.GetEnvironmentVariable("HACS_BENCH_CAMERA") == "1";

        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        internal static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        // ---- the world: BigBattle.cs's custom file (copied: the Menu/Player code is not in this project), through the host's start ----

        private static readonly string[] RedUnits = { "commons.rebel.pitchfork", "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "commons.rebel.bow", "england.archer.shortSword" };
        private static readonly string[] BlueUnits = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };

        internal static string CustomFile(int perSide)
        {
            var o = new StringBuilder("{\"version\":1,\"map\":\"field\",\"weather\":null,\"factions\":{\"red\":\"england\",\"blue\":\"japanese\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{");
            Side(o, "red", perSide, -1, RedUnits, "plate@england");
            o.Append(',');
            Side(o, "blue", perSide, 1, BlueUnits, "nanban");
            return o.Append("},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}").ToString();
        }

        private static void Side(StringBuilder o, string corner, int men, int dir, string[] units, string general)
        {
            const int perRow = 37;
            const double columnStep = 1.5, rowStep = 1.8, nearest = 4;
            o.Append('"').Append(corner).Append("\":{\"men\":[");
            for (int i = 0; i < men; i++)
            {
                int row = i / perRow, col = i % perRow;
                double x = dir * (nearest + row * rowStep), z = (col - (perRow - 1) / 2.0) * columnStep;
                if (i > 0) o.Append(',');
                o.Append("{\"unit\":\"").Append(i == 0 ? general : units[i % units.Length]).Append("\",\"at\":[")
                    .Append(x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',').Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(']');
                if (i == 0) o.Append(",\"leads\":true");
                o.Append('}');
            }
            o.Append("],\"formation\":\"hand\",\"generated\":true}");
        }

        internal sealed class Run
        {
            public LiveHost Host;
            public readonly List<string> Errors = new List<string>();
        }

        internal static Run Start(int n, int wire = HrplHeaderRecords.Version)
        {
            var run = new Run();
            run.Host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            }, wire);
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + CustomFile(n / 2) + "},\"seed\":1,\"playAs\":-1}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(run.Errors, Is.Empty, "the start");
            return run;
        }

        /// <summary>One tick of the live host's most steps, as GameEntriesTests ticks it.</summary>
        internal static void Tick(Run run, int i) => Tick(run, i, Camera ? CameraView : "{}");

        /// <summary>The pad's view of a watching camera, as the live viewer sends it with a tick (LivePad.Watch), in JS axes.</summary>
        internal const string CameraView = "{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}}";

        /// <summary>One tick with <paramref name="json"/> as its JSON (a watching camera's view, or none).</summary>
        internal static void Tick(Run run, int i, string json)
        {
            var o = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            // (HACS_BENCH_CAMERA=1: the watching camera's view goes with the tick as the viewer's does, the host putting it in the command; else none, as a headless watch.)
            byte[] view = Encoding.UTF8.GetBytes(json);
            o.F64(dt);
            o.F64(1);
            o.F64(i * dt);
            o.U8(0);
            o.Bytes(view);
            byte[] payload = o.Done();
            run.Host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        // ---- the probe ----

        private sealed class Probe : IPhaseProbe
        {
            public readonly double[] StepMs = new double[Stepping.StepPhaseCount];
            public readonly long[] StepBytes = new long[Stepping.StepPhaseCount];
            public readonly double[] SubMs = new double[Stepping.SubstepPhaseCount];
            public readonly long[] SubBytes = new long[Stepping.SubstepPhaseCount];
            private long _t, _b, _st, _sb;

            public void Reset()
            {
                Array.Clear(StepMs, 0, StepMs.Length); Array.Clear(StepBytes, 0, StepBytes.Length);
                Array.Clear(SubMs, 0, SubMs.Length); Array.Clear(SubBytes, 0, SubBytes.Length);
            }

            public void Before(World world, StepPhase phase) { _b = GC.GetAllocatedBytesForCurrentThread(); _t = Stopwatch.GetTimestamp(); }
            public void After(World world, StepPhase phase)
            {
                long t = Stopwatch.GetTimestamp();
                StepMs[(int)phase] += (t - _t) * 1000.0 / Stopwatch.Frequency;
                StepBytes[(int)phase] += GC.GetAllocatedBytesForCurrentThread() - _b;
            }
            public void Before(World world, SubstepPhase phase, in Substep substep) { _sb = GC.GetAllocatedBytesForCurrentThread(); _st = Stopwatch.GetTimestamp(); }
            public void After(World world, SubstepPhase phase, in Substep substep)
            {
                long t = Stopwatch.GetTimestamp();
                SubMs[(int)phase] += (t - _st) * 1000.0 / Stopwatch.Frequency;
                SubBytes[(int)phase] += GC.GetAllocatedBytesForCurrentThread() - _sb;
            }
        }

        private sealed class Result
        {
            public int Fighters;
            public double ThinkMs, StepMs, LiveMs, MedianMs, MaxMs;
            public readonly List<double> PerStep = new List<double>();
            public string Census;
            public long ThinkBytes, StepBytes;
            public int Gen0, Gen1, Gen2;
            public double PauseMs;
            public Probe Probe;
        }

        private static Result Measure(int n)
        {
            Run run = Start(n);
            SimHost host = run.Host.Host;
            World world = run.Host.World;
            ControlPlay play = HostData.Value.Play;
            Tick(run, 0); // as the live host: the camera's view (the pad engaged) is in the command the steps read
            var probe = new Probe();
            var r = new Result { Fighters = world.Fighters.Count, Probe = probe };
            // The probe run: the host's own step (SimHost.Tick: ThinkStep then Stepping.Step), with this probe and no frame written.
            for (int s = 0; s < Warm + Measured; s++)
            {
                if (s == Warm)
                {
                    probe.Reset();
                    r.Gen0 = GC.CollectionCount(0); r.Gen1 = GC.CollectionCount(1); r.Gen2 = GC.CollectionCount(2); r.PauseMs = PauseMsSoFar();
                }
                long b0 = GC.GetAllocatedBytesForCurrentThread();
                long t0 = Stopwatch.GetTimestamp();
                SimStep.ThinkStep(play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                long t1 = Stopwatch.GetTimestamp();
                long b1 = GC.GetAllocatedBytesForCurrentThread();
                Stepping.Step(world, SimStep.Step, probe);
                long t2 = Stopwatch.GetTimestamp();
                long b2 = GC.GetAllocatedBytesForCurrentThread();
                if (s >= Warm)
                {
                    r.ThinkMs += (t1 - t0) * 1000.0 / Stopwatch.Frequency; r.ThinkBytes += b1 - b0;
                    r.StepMs += (t2 - t1) * 1000.0 / Stopwatch.Frequency; r.StepBytes += b2 - b1;
                    r.PerStep.Add((t2 - t0) * 1000.0 / Stopwatch.Frequency);
                }
            }
            r.PauseMs = PauseMsSoFar() - r.PauseMs;
            r.Gen0 = GC.CollectionCount(0) - r.Gen0; r.Gen1 = GC.CollectionCount(1) - r.Gen1; r.Gen2 = GC.CollectionCount(2) - r.Gen2;
            r.Census = Census(world);
            r.PerStep.Sort();
            r.MedianMs = r.PerStep[r.PerStep.Count / 2]; r.MaxMs = r.PerStep[r.PerStep.Count - 1];
            // The live run: a fresh host ticked as the player's is (the frame each step writes, the recorder, the battle's judging).
            Run live = Start(n);
            for (int i = 0; i < 3; i++) Tick(live, i);
            int steps0 = live.Host.Host.Steps;
            var sw = Stopwatch.StartNew();
            int tick = 3;
            while (live.Host.Host.Steps - steps0 < Measured) Tick(live, tick++);
            r.LiveMs = sw.Elapsed.TotalMilliseconds / (live.Host.Host.Steps - steps0);
            Assert.That(live.Errors, Is.Empty);
            return r;
        }

        private static string Census(World world)
        {
            var by = new SortedDictionary<string, int>();
            int ghosts = 0, dead = 0;
            foreach (Fighter f in world.Fighters)
            {
                string d = f.Detail ?? "none";
                by[d] = (by.TryGetValue(d, out int c) ? c : 0) + 1;
                if (f.Ghost == true) ghosts++;
                if (f.State != FighterStates.Up) dead++;
            }
            var o = new StringBuilder("detail");
            foreach (var kv in by) o.Append(" ").Append(kv.Key).Append("=").Append(kv.Value);
            return o.Append(", ghosts ").Append(ghosts).Append(", not up ").Append(dead).Append(", tier ").Append(IntentFns.FightTier(world)).Append(", view ").Append(world.View != null ? "set" : "none").Append(", detailShare ").Append(world.DetailShare).ToString();
        }

        private static void Emit(string text)
        {
            Console.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text + "\n");
        }

        private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        [TestCase(60), TestCase(120), TestCase(250), TestCase(510), Timeout(1800000)]
        public void StepsAreTimedByPhase(int n)
        {
            Result r = Measure(n);
            double per = 1.0 / Measured;
            var o = new StringBuilder();
            o.Append("### custom").Append(n).Append(": ").Append(r.Fighters).Append(" fighters, ").Append(Measured).Append(" steps after ").Append(Warm).Append(" warm-up (steps ").Append(Warm).Append(" to ").Append(Warm + Measured).Append(")\n");
            o.Append("total (think + step) ms/step ").Append(F((r.ThinkMs + r.StepMs) * per)).Append(", KB/step ").Append(F((r.ThinkBytes + r.StepBytes) * per / 1024))
                .Append(" (median ").Append(F(r.MedianMs)).Append(", worst ").Append(F(r.MaxMs)).Append(")")
                .Append("; live host (with the frame each step) ms/step ").Append(F(r.LiveMs))
                .Append("; GCs in the probe run gen0/1/2 ").Append(r.Gen0).Append('/').Append(r.Gen1).Append('/').Append(r.Gen2).Append(", GC pause ms/step ").Append(F(r.PauseMs * per)).Append("\n");
            o.Append("end of run: ").Append(r.Census).Append("\n");
            o.Append("| phase | ms/step | KB/step |\n|---|---:|---:|\n");
            o.Append("| ThinkStep (AI etc.) | ").Append(F(r.ThinkMs * per)).Append(" | ").Append(F(r.ThinkBytes * per / 1024)).Append(" |\n");
            for (int i = 0; i < Stepping.StepPhaseCount; i++)
                if (r.Probe.StepMs[i] * per >= 0.005 || r.Probe.StepBytes[i] * per >= 64)
                    o.Append("| step ").Append((StepPhase)i).Append(" | ").Append(F(r.Probe.StepMs[i] * per)).Append(" | ").Append(F(r.Probe.StepBytes[i] * per / 1024)).Append(" |\n");
            for (int i = 0; i < Stepping.SubstepPhaseCount; i++)
                if (r.Probe.SubMs[i] * per >= 0.005 || r.Probe.SubBytes[i] * per >= 64)
                    o.Append("| &nbsp;&nbsp;substeps: ").Append((SubstepPhase)i).Append(" | ").Append(F(r.Probe.SubMs[i] * per)).Append(" | ").Append(F(r.Probe.SubBytes[i] * per / 1024)).Append(" |\n");
            Emit(o.ToString());
        }

        // (the GC's total pause is a .NET Core counter; Unity's Mono has none, so it reads 0 there)
        private static double PauseMsSoFar()
        {
#if NET5_0_OR_GREATER
            return GC.GetTotalPauseDuration().TotalMilliseconds;
#else
            return 0;
#endif
        }
    }
}
