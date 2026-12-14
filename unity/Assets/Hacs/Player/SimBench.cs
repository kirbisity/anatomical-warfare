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
using Hacs.Menu;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Viewer;
using UnityEngine.Profiling;

namespace Hacs.Player
{
    /// <summary>
    /// Slice P-MONO: the player measures the sim's own step, on its main thread with no viewer, as the dotnet bench does
    /// (Sim/Tests/Bench/BigBattleBench.cs, StepsAreTimedByPhase): the same world (BigBattle.Of(key), through the host's own start packet), the same step
    /// (SimStep.ThinkStep then Stepping.Step under an IPhaseProbe) and the same table, so the Mono player's numbers and CoreCLR's sit side by side.
    /// <c>-hacsProof &lt;dir&gt; -hacsSimBench &lt;key&gt; [-hacsSteps n]</c> (PlayerProof starts it): 30 warm-up steps and n (120) measured, once with no
    /// camera view in the command and once with the bench's camera view (HACS_BENCH_CAMERA=1's), written to <c>simbench.txt</c> beside battle.txt.
    /// <para>Mono has no <c>GC.GetTotalPauseDuration</c> (guarded .NET-only below) and its Boehm collector may not count a thread's bytes
    /// (GC.GetAllocatedBytesForCurrentThread): where it does not, the bytes are the managed heap's growth (GC.GetTotalMemory(false)), a phase in which
    /// a collection ran counted 0 for that stretch, so a lower bound; the header says which was used. No sim code is touched.</para>
    /// </summary>
    public static class SimBench
    {
        public const int Warm = 30;
        public const int DefaultMeasured = 120;

        /// <summary>The bench's camera view (BigBattleBench.CameraView), as the live viewer sends it with a tick.</summary>
        private const string CameraView = "{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}}";

        private sealed class Run
        {
            public LiveHost Host;
            public readonly List<string> Errors = new List<string>();
        }

        // ---- the bytes allocated: the runtime's per-thread count where it works, else the heap's growth ----

        private static bool _threadBytes;
        private static bool _threadBytesChecked;

        /// <summary>True where GC.GetAllocatedBytesForCurrentThread counts (it rises over an allocation).</summary>
        private static bool ThreadBytesWork()
        {
            if (_threadBytesChecked) return _threadBytes;
            _threadBytesChecked = true;
            try
            {
                long a = GC.GetAllocatedBytesForCurrentThread();
                var junk = new byte[1 << 16];
                long b = GC.GetAllocatedBytesForCurrentThread();
                _threadBytes = b - a >= junk.Length;
                GC.KeepAlive(junk);
            }
            catch (Exception) { _threadBytes = false; }
            return _threadBytes;
        }

        /// <summary>A reading to take a difference of (<see cref="Since"/>).</summary>
        private static long Bytes() => _threadBytes ? GC.GetAllocatedBytesForCurrentThread() : GC.GetTotalMemory(false);

        private static long Since(long before)
        {
            long d = Bytes() - before;
            return d > 0 ? d : 0;
        }

        // ---- the probe (BigBattleBench.Probe) ----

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

            public void Before(World world, StepPhase phase) { _b = Bytes(); _t = Stopwatch.GetTimestamp(); }
            public void After(World world, StepPhase phase)
            {
                long t = Stopwatch.GetTimestamp();
                StepMs[(int)phase] += (t - _t) * 1000.0 / Stopwatch.Frequency;
                StepBytes[(int)phase] += Since(_b);
            }
            public void Before(World world, SubstepPhase phase, in Substep substep) { _sb = Bytes(); _st = Stopwatch.GetTimestamp(); }
            public void After(World world, SubstepPhase phase, in Substep substep)
            {
                long t = Stopwatch.GetTimestamp();
                SubMs[(int)phase] += (t - _st) * 1000.0 / Stopwatch.Frequency;
                SubBytes[(int)phase] += Since(_sb);
            }
        }

        private sealed class Result
        {
            public string Key;
            public bool Camera;
            public int Fighters, Measured;
            public double ThinkMs, StepMs, LiveMs, MedianMs, MaxMs;
            public readonly List<double> PerStep = new List<double>();
            public string Census;
            public long ThinkBytes, StepBytes;
            public int Gen0, Gen1, Gen2;
            public double PauseMs;
            public int StepsWithGc, StepsWithoutGc;
            public double MsWithGc, MsWithoutGc;
            public long UsedBefore, HeapBefore, UsedAfter, HeapAfter, ManagedBefore, ManagedAfter;
            public Probe Probe;
        }

        private static Run Start(string key, string startJson)
        {
            var run = new Run();
            run.Host = new LiveHost(CSharpSim.Data, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            }, RecordedJsFrames.RebuiltVersion);
            byte[] start = Encoding.UTF8.GetBytes(startJson);
            run.Host.Receive(LivePackets.Start, start, start.Length);
            if (run.Errors.Count > 0) throw new InvalidOperationException("the start of '" + key + "': " + run.Errors[0]);
            return run;
        }

        private static void Tick(Run run, int i, string json)
        {
            var o = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            byte[] view = Encoding.UTF8.GetBytes(json);
            o.F64(dt);
            o.F64(1);
            o.F64(i * dt);
            o.U8(0);
            o.Bytes(view);
            byte[] payload = o.Done();
            run.Host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        private static Result Measure(string key, string startJson, bool camera, int measured)
        {
            string view = camera ? CameraView : "{}";
            GC.Collect();
            Run run = Start(key, startJson);
            SimHost host = run.Host.Host;
            World world = run.Host.World;
            ControlPlay play = CSharpSim.Data.Play;
            Tick(run, 0, view); // as the bench: the camera's view (the pad engaged) is in the command the steps read
            var probe = new Probe();
            var r = new Result { Key = key, Camera = camera, Fighters = world.Fighters.Count, Measured = measured, Probe = probe };
            r.UsedBefore = Profiler.GetMonoUsedSizeLong(); r.HeapBefore = Profiler.GetMonoHeapSizeLong(); r.ManagedBefore = GC.GetTotalMemory(false);
            for (int s = 0; s < Warm + measured; s++)
            {
                if (s == Warm)
                {
                    probe.Reset();
                    r.Gen0 = GC.CollectionCount(0); r.Gen1 = GC.CollectionCount(1); r.Gen2 = GC.CollectionCount(2); r.PauseMs = PauseMsSoFar();
                }
                long b0 = Bytes();
                int collectionsBefore = GC.CollectionCount(0);
                long t0 = Stopwatch.GetTimestamp();
                SimStep.ThinkStep(play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                long t1 = Stopwatch.GetTimestamp();
                long b1 = Bytes();
                Stepping.Step(world, SimStep.Step, probe);
                long t2 = Stopwatch.GetTimestamp();
                long b2 = Bytes();
                if (s >= Warm)
                {
                    r.ThinkMs += (t1 - t0) * 1000.0 / Stopwatch.Frequency; r.ThinkBytes += Math.Max(0, b1 - b0);
                    r.StepMs += (t2 - t1) * 1000.0 / Stopwatch.Frequency; r.StepBytes += Math.Max(0, b2 - b1);
                    double whole = (t2 - t0) * 1000.0 / Stopwatch.Frequency;
                    r.PerStep.Add(whole);
                    // (steps a collection ran inside against those none did: the gap is Boehm's cost, which Mono cannot report as a pause)
                    if (GC.CollectionCount(0) != collectionsBefore) { r.StepsWithGc++; r.MsWithGc += whole; }
                    else { r.StepsWithoutGc++; r.MsWithoutGc += whole; }
                }
            }
            r.PauseMs = PauseMsSoFar() - r.PauseMs;
            r.Gen0 = GC.CollectionCount(0) - r.Gen0; r.Gen1 = GC.CollectionCount(1) - r.Gen1; r.Gen2 = GC.CollectionCount(2) - r.Gen2;
            r.UsedAfter = Profiler.GetMonoUsedSizeLong(); r.HeapAfter = Profiler.GetMonoHeapSizeLong(); r.ManagedAfter = GC.GetTotalMemory(false);
            r.Census = Census(world);
            r.PerStep.Sort();
            r.MedianMs = r.PerStep[r.PerStep.Count / 2]; r.MaxMs = r.PerStep[r.PerStep.Count - 1];
            // The live run: a fresh host ticked as the player's worker ticks it (the frame each step writes, the recorder, the battle's judging).
            Run live = Start(key, startJson);
            for (int i = 0; i < 3; i++) Tick(live, i, view);
            int steps0 = live.Host.Host.Steps;
            var sw = Stopwatch.StartNew();
            int tick = 3;
            while (live.Host.Host.Steps - steps0 < measured) Tick(live, tick++, view);
            r.LiveMs = sw.Elapsed.TotalMilliseconds / (live.Host.Host.Steps - steps0);
            if (live.Errors.Count > 0) throw new InvalidOperationException("the live run of '" + key + "': " + live.Errors[0]);
            return r;
        }

        private static string Census(World world)
        {
            var by = new SortedDictionary<string, int>();
            int ghosts = 0, dead = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                string d = f.Detail ?? "none";
                by[d] = (by.TryGetValue(d, out int c) ? c : 0) + 1;
                if (f.Ghost == true) ghosts++;
                if (f.State != FighterStates.Up) dead++;
            }
            var o = new StringBuilder("detail");
            foreach (var kv in by) o.Append(" ").Append(kv.Key).Append("=").Append(kv.Value);
            return o.Append(", ghosts ").Append(ghosts).Append(", not up ").Append(dead).Append(", tier ").Append(IntentFns.FightTier(world)).Append(", view ").Append(world.View != null ? "set" : "none").Append(", detailShare ").Append(world.DetailShare).ToString();
        }

        private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        private static string Mb(long bytes) => (bytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture);

        // (the GC's total pause is a .NET Core counter; Unity's Mono has none, so it reads 0 there)
        private static double PauseMsSoFar()
        {
#if NET5_0_OR_GREATER
            return GC.GetTotalPauseDuration().TotalMilliseconds;
#else
            return 0;
#endif
        }

        private static void Table(StringBuilder o, Result r)
        {
            double per = 1.0 / r.Measured;
            o.Append("### ").Append(r.Key).Append(r.Camera ? " WITH the camera view" : " with no camera view").Append(": ").Append(r.Fighters).Append(" fighters, ").Append(r.Measured)
                .Append(" steps after ").Append(Warm).Append(" warm-up (steps ").Append(Warm).Append(" to ").Append(Warm + r.Measured).Append(")\n");
            o.Append("total (think + step) ms/step ").Append(F((r.ThinkMs + r.StepMs) * per)).Append(", KB/step ").Append(F((r.ThinkBytes + r.StepBytes) * per / 1024))
                .Append(" (median ").Append(F(r.MedianMs)).Append(", worst ").Append(F(r.MaxMs)).Append(")")
                .Append("; live host (with the frame each step) ms/step ").Append(F(r.LiveMs))
                .Append("; GCs in the probe run gen0/1/2 ").Append(r.Gen0).Append('/').Append(r.Gen1).Append('/').Append(r.Gen2).Append(", GC pause ms/step ").Append(F(r.PauseMs * per)).Append("\n");
            o.Append("steps with a collection inside: ").Append(r.StepsWithGc).Append(" (mean ").Append(r.StepsWithGc > 0 ? F(r.MsWithGc / r.StepsWithGc) : "n/a").Append(" ms), without: ").Append(r.StepsWithoutGc)
                .Append(" (mean ").Append(r.StepsWithoutGc > 0 ? F(r.MsWithoutGc / r.StepsWithoutGc) : "n/a").Append(" ms)\n");
            o.Append("mono heap before the probe run: used ").Append(Mb(r.UsedBefore)).Append(" MB of ").Append(Mb(r.HeapBefore)).Append(" MB (GC.GetTotalMemory ").Append(Mb(r.ManagedBefore))
                .Append("); after the probe run (").Append(Warm + r.Measured).Append(" steps): used ").Append(Mb(r.UsedAfter)).Append(" MB of ").Append(Mb(r.HeapAfter)).Append(" MB (GC.GetTotalMemory ").Append(Mb(r.ManagedAfter)).Append(")\n");
            o.Append("end of run: ").Append(r.Census).Append("\n");
            o.Append("| phase | ms/step | KB/step |\n|---|---:|---:|\n");
            o.Append("| ThinkStep (AI etc.) | ").Append(F(r.ThinkMs * per)).Append(" | ").Append(F(r.ThinkBytes * per / 1024)).Append(" |\n");
            for (int i = 0; i < Stepping.StepPhaseCount; i++)
                if (r.Probe.StepMs[i] * per >= 0.005 || r.Probe.StepBytes[i] * per >= 64)
                    o.Append("| step ").Append((StepPhase)i).Append(" | ").Append(F(r.Probe.StepMs[i] * per)).Append(" | ").Append(F(r.Probe.StepBytes[i] * per / 1024)).Append(" |\n");
            for (int i = 0; i < Stepping.SubstepPhaseCount; i++)
                if (r.Probe.SubMs[i] * per >= 0.005 || r.Probe.SubBytes[i] * per >= 64)
                    o.Append("| &nbsp;&nbsp;substeps: ").Append((SubstepPhase)i).Append(" | ").Append(F(r.Probe.SubMs[i] * per)).Append(" | ").Append(F(r.Probe.SubBytes[i] * per / 1024)).Append(" |\n");
            o.Append('\n');
        }

        /// <summary>
        /// The bench for <paramref name="key"/> (BigBattle.Of's: customN, sandboxN, a card), camera off then on, written to <c>simbench.txt</c> in
        /// <paramref name="dir"/>; the text is returned. Runs on the calling (main) thread and blocks for the whole run.
        /// </summary>
        public static string Execute(string dir, string key, int measured)
        {
            if (measured <= 0) measured = DefaultMeasured;
            GameRequest request = BigBattle.Of(key);
            string entry = request.EntryJson();
            if (entry == null) throw new InvalidOperationException("'" + key + "' has no entry to start");
            string startJson = LiveStart.Json(entry, request.Seed, request.PlayAs);
            var o = new StringBuilder();
            bool perThread = ThreadBytesWork();
            o.Append("simbench ").Append(key).Append(" (").Append(request.Title).Append("), the Unity player's main thread, no viewer: ").Append(UnityEngine.Application.version).Append(", unity ").Append(UnityEngine.Application.unityVersion)
                .Append(", ").Append(UnityEngine.SystemInfo.processorType).Append(", ").Append(Environment.Version).Append("\n");
            o.Append("scripting: ").Append(
#if ENABLE_IL2CPP
                "IL2CPP"
#else
                "Mono"
#endif
                ).Append(", editor ").Append(UnityEngine.Application.isEditor ? "yes" : "no").Append(", development build ").Append(UnityEngine.Debug.isDebugBuild ? "yes" : "no")
                .Append("; bytes are ").Append(perThread ? "GC.GetAllocatedBytesForCurrentThread (exact)" : "the managed heap's growth, GC.GetTotalMemory(false) (a lower bound: a stretch in which a collection ran counts 0; Boehm hands out blocks, so a small phase is coarse)")
                .Append("; GC pause: ").Append(
#if NET5_0_OR_GREATER
                "GC.GetTotalPauseDuration"
#else
                "not measurable on Mono (reads 0)"
#endif
                ).Append("\n\n");
            File.WriteAllText(Path.Combine(dir, "simbench.txt"), o.ToString());
            foreach (bool camera in new[] { false, true })
            {
                Table(o, Measure(key, startJson, camera, measured));
                File.WriteAllText(Path.Combine(dir, "simbench.txt"), o.ToString());   // (each table as it is done: a stopped run keeps the first)
            }
            return o.ToString();
        }
    }
}
