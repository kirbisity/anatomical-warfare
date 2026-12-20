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
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Lane pace: what each pace level costs a step of the big custom battle (BigBattleBench's file, 510 men, watched by a camera as the player's
    /// proof watches it), and whether the controller keeps real time on a clock as slow as the IL2CPP player's. Explicit: a measurement.
    /// <list type="bullet">
    /// <item><see cref="StepCostByLevel"/>: the live host ticked as the player ticks it (frames written), the level pinned by the tick's command,
    /// <c>HACS_BENCH_STEPS</c> steps (1066 by default: the steps the player stepped in its 40 s run); each level run twice, the second kept.</item>
    /// <item><see cref="ControllerKeepsRealTime"/>: the live host on a simulated clock: each tick's real ms times <c>HACS_PACE_RATIO</c> (the
    /// IL2CPP player's ms over this runtime's for the same steps; by default measured here, against the player's 37.5 ms a step at level 0), the
    /// answer taken at the next display frame (8.9 ms apart, the player's p50), the next tick asking for the wall time since the last. 40 s of
    /// that wall, with the controller and without it: the world's seconds over the wall's, and the level over time. (2026-12-19: a ratio of 2.0
    /// reproduces the player's 0.44x with the controller off, closed loop; the open-loop ratio, 37.5 ms over this runtime's, reads about 2.6.)</item>
    /// <item><see cref="PhasesByLevel"/>: the think and the step's phases by level, no frames.</item>
    /// </list>
    /// Run each by name (Explicit): <c>DOTNET_TieredCompilation=0 dotnet test unity/dotnet-sim -c Release --filter FullyQualifiedName~PaceBench.StepCostByLevel</c>;
    /// HACS_BENCH_OUT appends; HACS_PACE_LEVEL=n+1 runs level n alone (StepCostByLevel, PhasesByLevel: for a profiler).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class PaceBench
    {
        /// <summary>The IL2CPP player's ms a step at level 0 (battle.txt of custom500 at 2026-12-19: 1066 steps in 40.0 s of wall time).</summary>
        public const double PlayerMsPerStep = 40000.0 / 1066;
        /// <summary>The player's display frame (ms): its p50 in that run.</summary>
        public const double FrameMs = 8.87;

        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;

        private static string F(double v, string format = "0.00") => v.ToString(format, CultureInfo.InvariantCulture);

        private static void Emit(string text)
        {
            Console.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text + "\n");
        }

        private sealed class Run
        {
            public LiveHost Host;
            public readonly List<string> Errors = new List<string>();
        }

        private static Run Start(int n, Func<double> clock, bool adapt, bool hold = true)
        {
            var run = new Run();
            run.Host = new LiveHost(BigBattleBench.HostData.Value, clock, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
            });
            run.Host.Adapt = adapt;
            run.Host.HoldFarFrames = hold;
            // (the sound's men as typed numbers beside a short packet, as the player's C# producer sends them: CSharpSim.TypedSound)
            var sound = new SoundFrame();
            run.Host.SoundRent = () => sound;
            run.Host.SoundSend = _ => { };
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(n / 2) + "},\"seed\":1,\"playAs\":-1}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(run.Errors, Is.Empty, "the start");
            return run;
        }

        private static void Tick(Run run, double dt, double realNow, string json)
        {
            var o = new HrplWriter(256);
            o.F64(dt);
            o.F64(1);
            o.F64(realNow);
            o.U8(0);
            o.Bytes(Encoding.UTF8.GetBytes(json));
            byte[] payload = o.Done();
            run.Host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        private static string View(string command) => "{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}" + (command != null ? ",\"command\":" + command : "") + "}";

        private static string Census(World world)
        {
            int full = 0, unseen = 0, coarse = 0, proxy = 0, ghosts = 0, up = 0;
            foreach (Fighter f in world.Fighters)
            {
                if (f.Detail == "full") full++; else if (f.Detail == "unseen") unseen++; else if (f.Detail == "coarse") coarse++; else if (f.Detail == "proxy") proxy++;
                if (f.Ghost == true) ghosts++;
                if (f.State == FighterStates.Up) up++;
            }
            return "full " + full + ", unseen " + unseen + ", coarse " + coarse + ", proxy " + proxy + " (ghosts " + ghosts + "), up " + up;
        }

        /// <summary>A level's mean ms a step over <paramref name="steps"/> steps, the level pinned (each tick the most steps, as BigBattleBench's).</summary>
        private static double LevelMs(int level, int steps, out string census)
        {
            Run run = Start(510, () => 0, false);
            double dt = HostSpec.MostSteps * SimStep.Step;
            Tick(run, dt, 0, View("{\"pace\":" + level + "}"));
            int tick = 1;
            int s0 = run.Host.Host.Steps;
            var sw = Stopwatch.StartNew();
            while (run.Host.Host.Steps - s0 < steps) Tick(run, dt, tick * dt, View(null)); // (the level stays pinned)
            double ms = sw.Elapsed.TotalMilliseconds / (run.Host.Host.Steps - s0);
            Assert.That(run.Errors, Is.Empty);
            Assert.That(run.Host.World.Engine.Pace.Level, Is.EqualTo(level), "the level pinned is the one in force");
            census = Census(run.Host.World);
            return ms;
        }

        [Test, Timeout(3600000)]
        public void StepCostByLevel()
        {
            int steps = Env("HACS_BENCH_STEPS", 1066);
            int levels = BigBattleBench.HostData.Value.Play.Detail.Pace.Levels.Length;
            var o = new StringBuilder("### pace: custom510 watched, ms a step by level (" + steps + " steps from the start, frames written; each level run twice, the second kept)\n");
            o.Append("| level | ms/step | steps/s (60 is real time) | x real time at the player's ratio | census at the end |\n|---:|---:|---:|---:|---|\n");
            double baseMs = double.NaN;
            int only = Env("HACS_PACE_LEVEL", 0) - 1; // (HACS_PACE_LEVEL=n+1: level n alone, for a profiler)
            for (int level = 0; level < levels; level++)
            {
                if (only >= 0 && level != only) continue;
                LevelMs(level, steps, out _);
                double ms = LevelMs(level, steps, out string census);
                if (level == 0) baseMs = ms;
                double ratio = PlayerMsPerStep / baseMs;
                o.Append("| ").Append(level).Append(" | ").Append(F(ms)).Append(" | ").Append(F(1000 / ms, "0.0")).Append(" | ").Append(F(Math.Min(1, 1000.0 / 60 / (ms * ratio)))).Append(" | ").Append(census).Append(" |\n");
            }
            o.Append("(the player's ratio: its ").Append(F(PlayerMsPerStep)).Append(" ms a step at level 0 over this run's ").Append(F(baseMs)).Append(" = ").Append(F(PlayerMsPerStep / baseMs)).Append(")\n");
            Emit(o.ToString());
        }

        private sealed class PhaseProbe : IPhaseProbe
        {
            public readonly double[] StepMs = new double[Stepping.StepPhaseCount];
            private long _t;
            public void Before(World world, StepPhase phase) => _t = Stopwatch.GetTimestamp();
            public void After(World world, StepPhase phase) => StepMs[(int)phase] += (Stopwatch.GetTimestamp() - _t) * 1000.0 / Stopwatch.Frequency;
            public void Before(World world, SubstepPhase phase, in Substep substep) { }
            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }

        /// <summary>Where a step's ms go at each level: the think and the step's phases, the level pinned, the host's own step without frames.</summary>
        [Test, Timeout(3600000)]
        public void PhasesByLevel()
        {
            int steps = Env("HACS_BENCH_STEPS", 1066);
            int levels = BigBattleBench.HostData.Value.Play.Detail.Pace.Levels.Length;
            var o = new StringBuilder("### pace: custom510 watched, ms a step by phase and level (" + steps + " steps from the start; ThinkStep then Stepping.Step, no frames)\n| phase |");
            var rows = new List<double[]>();
            int only = Env("HACS_PACE_LEVEL", 0) - 1; // (HACS_PACE_LEVEL=n+1: level n alone, for a profiler)
            for (int level = 0; level < levels; level++)
            {
                if (only >= 0 && level != only) continue;
                o.Append(" L").Append(level).Append(" |");
                Run run = Start(510, () => 0, false);
                Tick(run, SimStep.Step, 0, View("{\"pace\":" + level + "}"));
                SimHost host = run.Host.Host;
                World world = run.Host.World;
                var probe = new PhaseProbe();
                double think = 0;
                for (int s = 0; s < steps; s++)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    SimStep.ThinkStep(BigBattleBench.HostData.Value.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                    think += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                    Stepping.Step(world, SimStep.Step, probe);
                }
                var row = new double[Stepping.StepPhaseCount + 1];
                row[0] = think / steps;
                for (int i = 0; i < Stepping.StepPhaseCount; i++) row[i + 1] = probe.StepMs[i] / steps;
                rows.Add(row);
            }
            o.Append("\n|---|");
            for (int level = 0; level < levels; level++) o.Append("---:|");
            o.Append('\n');
            for (int i = 0; i <= Stepping.StepPhaseCount; i++)
            {
                double most = 0;
                foreach (double[] r in rows) most = Math.Max(most, r[i]);
                if (most < 0.05) continue;
                o.Append("| ").Append(i == 0 ? "ThinkStep (AI etc.)" : "step " + (StepPhase)(i - 1)).Append(" |");
                foreach (double[] r in rows) o.Append(' ').Append(F(r[i])).Append(" |");
                o.Append('\n');
            }
            o.Append("| total |");
            foreach (double[] r in rows) { double sum = 0; foreach (double v in r) sum += v; o.Append(' ').Append(F(sum)).Append(" |"); }
            Emit(o.Append('\n').ToString());
        }

        /// <summary>The simulated player: 40 s of wall on a clock <paramref name="ratio"/> times this runtime's, the answers at display frames.</summary>
        private static string Simulate(double ratio, bool adapt, double wallSeconds, out double kept, out int finalLevel, bool hold = true)
        {
            var sw = Stopwatch.StartNew();
            double wall = 0, tickWall = 0, tickReal = 0;
            bool inTick = false;
            double Clock() => inTick ? tickWall + (sw.Elapsed.TotalMilliseconds - tickReal) * ratio : wall;
            Run run = Start(510, Clock, adapt, hold);
            double world0 = run.Host.World.Time, lastSent = -FrameMs;
            var levels = new StringBuilder();
            int lastLevel = -1, ticks = 0, cuts = 0;
            double nextMark = 0;
            while (wall < wallSeconds * 1000)
            {
                double dt = (wall - lastSent) / 1000;
                lastSent = wall;
                tickWall = wall;
                tickReal = sw.Elapsed.TotalMilliseconds;
                inTick = true;
                int stepsBefore = run.Host.Host.Steps;
                Tick(run, dt, wall / 1000, View(null));
                wall = Clock();
                inTick = false;
                ticks++;
                if (run.Host.Host.Steps - stepsBefore > 0 && (wall - tickWall) > HostSpec.BudgetMs) cuts++;
                // (the answer is applied at the next display frame, and the next tick goes then)
                wall = Math.Ceiling(wall / FrameMs) * FrameMs;
                int level = run.Host.Host.Pacing?.Level ?? 0;
                if (level != lastLevel || wall >= nextMark)
                {
                    if (wall >= nextMark) nextMark += 5000;
                    levels.Append(F(wall / 1000, "0.0")).Append(" s L").Append(level).Append(" (world ").Append(F(run.Host.World.Time - world0, "0.0")).Append(" s");
                    if (run.Host.Host.Pacing != null) levels.Append(", kept ").Append(F(run.Host.Host.Pacing.Kept)).Append(", load ").Append(F(run.Host.Host.Pacing.Load));
                    levels.Append("); ");
                    lastLevel = level;
                }
            }
            Assert.That(run.Errors, Is.Empty);
            kept = (run.Host.World.Time - world0) / (wall / 1000);
            finalLevel = run.Host.Host.Pacing?.Level ?? 0;
            PaceController pace = run.Host.Host.Pacing;
            return (adapt ? "controller on" + (hold ? "" : ", far frames not held") : "controller off") + ": the world advanced " + F(run.Host.World.Time - world0, "0.0") + " s in " + F(wall / 1000, "0.0") + " s of wall (" + F(kept) + "x real time), "
                + ticks + " ticks, " + cuts + " over the 45 ms budget" + (pace != null ? ", sheds " + pace.Sheds + ", raises " + pace.Raises : "") + "; " + Census(run.Host.World) + "\n  levels: " + levels;
        }

        /// <summary>
        /// Back to back, twice in turn so the machine's load falls on each alike: no controller, the controller with far frames never held, the
        /// controller as it is. HACS_PACE_RATIO (2.0 by default here: the closed-loop ratio that reproduced the player's 0.44x).
        /// </summary>
        [Test, Timeout(3600000)]
        public void ControllerAB()
        {
            string given = Environment.GetEnvironmentVariable("HACS_PACE_RATIO");
            double ratio = given != null && double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : 2.0;
            double seconds = Env("HACS_PACE_SECONDS", 40);
            var o = new StringBuilder("### pace A/B: the simulated player, custom510 watched, clock ratio " + F(ratio) + ", frames " + F(FrameMs) + " ms, " + seconds + " s of wall, each twice in turn\n");
            var kept = new double[3];
            for (int round = 0; round < 2; round++)
                for (int v = 0; v < 3; v++)
                {
                    o.Append("round ").Append(round + 1).Append(", ").Append(Simulate(ratio, v > 0, seconds, out double k, out _, hold: v == 2)).Append('\n');
                    kept[v] += k / 2;
                }
            o.Append("mean x real time: off ").Append(F(kept[0])).Append(", on without far frames held ").Append(F(kept[1])).Append(", on ").Append(F(kept[2])).Append('\n');
            Emit(o.ToString());
        }

        [Test, Timeout(3600000)]
        public void ControllerKeepsRealTime()
        {
            string given = Environment.GetEnvironmentVariable("HACS_PACE_RATIO");
            double ratio;
            string how;
            if (given != null && double.TryParse(given, NumberStyles.Float, CultureInfo.InvariantCulture, out ratio)) how = "given (HACS_PACE_RATIO)";
            else
            {
                LevelMs(0, 300, out _);
                double ms = LevelMs(0, 1066, out _);
                ratio = PlayerMsPerStep / ms;
                how = "measured: the player's " + F(PlayerMsPerStep) + " ms a step at level 0 over this runtime's " + F(ms);
            }
            double seconds = Env("HACS_PACE_SECONDS", 40);
            var o = new StringBuilder("### pace: the simulated player, custom510 watched, clock ratio " + F(ratio) + " (" + how + "), frames " + F(FrameMs) + " ms, " + seconds + " s of wall\n");
            o.Append(Simulate(ratio, false, seconds, out double off, out _)).Append('\n');
            o.Append(Simulate(ratio, true, seconds, out double on, out int level)).Append('\n');
            Emit(o.ToString());
            Assert.That(on, Is.GreaterThan(off), "the controller keeps more of real time than none");
        }
    }
}
