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
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.MonoBench
{
    /// <summary>
    /// BigBattleBench's world and measurements without NUnit, so Unity's own mono.exe can run it. Entry.Main2(repoRoot, args):
    /// args "n=510 camera=1 steps=120 warm=10 mode=probe|hash". probe: ThinkStep + Stepping.Step under the phase probe (no frame), then the live host's
    /// ms/step (frame written). hash: live host ticks, FNV over every non-status packet, world hash every 100 steps.
    /// </summary>
    public static class Entry
    {
        private static readonly string[] RedUnits = { "commons.rebel.pitchfork", "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "commons.rebel.bow", "england.archer.shortSword" };
        private static readonly string[] BlueUnits = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };
        private const string CameraView = "{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}}";

        private static string CustomFile(int perSide)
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

        private sealed class Run
        {
            public LiveHost Host;
            public readonly List<string> Errors = new List<string>();
            public uint Fnv = 2166136261u, FnvRest = 2166136261u;
            public long Packets, Bytes;
            public bool Hashing;
        }

        private static bool Typed, Sandbox;

        /// <summary>The player's -hacsBattle sandboxN request (Player/BigBattle.cs): N gladiators, half to a side, in the Colosseum, through the host's entry path.</summary>
        private static string SandboxEntry(int n)
        {
            string[] gl = { "murmillo", "secutor", "retiarius" };
            var red = new StringBuilder("["); var blue = new StringBuilder("[");
            for (int i = 0; i < n / 2; i++)
            {
                if (i > 0) { red.Append(','); blue.Append(','); }
                red.Append('"').Append(gl[i % 3]).Append('"'); blue.Append('"').Append(gl[(i + 1) % 3]).Append('"');
            }
            return "{\"mode\":\"sandbox\",\"red\":" + red.Append(']') + ",\"blue\":" + blue.Append(']') + ",\"place\":\"colosseum\"}";
        }

        private static Run Start(LiveHostData data, int n, bool hashing)
        {
            var run = new Run { Hashing = hashing };
            run.Host = new LiveHost(data, () => 0, (kind, payload, length) =>
            {
                if (kind == LivePackets.Error) run.Errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]);
                if (run.Hashing && kind != LivePackets.Status)
                {
                    uint h = run.Fnv;
                    h = (h ^ kind) * 16777619u;
                    for (int i = 0; i < length; i++) h = (h ^ payload[i]) * 16777619u;
                    run.Fnv = h; run.Packets++; run.Bytes += length;
                    if (kind != Hacs.Game.Frames.HrplCues.Kind)
                    {
                        // (the packets but the sound's: equal with the typed sound path on and off)
                        h = run.FnvRest;
                        h = (h ^ kind) * 16777619u;
                        for (int i = 0; i < length; i++) h = (h ^ payload[i]) * 16777619u;
                        run.FnvRest = h;
                    }
                }
            }, HrplHeaderRecords.Version);
            if (Typed)
            {
                // (typed=1: the live in-process path's sound, men as numbers in a reused frame; the viewer's side is not here)
                var frame = new Hacs.Game.Frames.SoundFrame();
                run.Host.SoundRent = () => frame;
                run.Host.SoundSend = f => { };
            }
            string entryJson = Sandbox ? SandboxEntry(n) : "{\"mode\":\"custom\",\"battle\":" + CustomFile(n / 2) + "}";
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":" + entryJson + ",\"seed\":1,\"playAs\":-1}");
            run.Host.Receive(LivePackets.Start, start, start.Length);
            if (run.Errors.Count > 0) throw new Exception("start: " + run.Errors[0]);
            return run;
        }

        private static void Tick(Run run, int i, string json)
        {
            var o = new HrplWriter(128);
            double dt = HostSpec.MostSteps * SimStep.Step;
            byte[] view = Encoding.UTF8.GetBytes(json);
            o.F64(dt); o.F64(1); o.F64(i * dt); o.U8(0); o.Bytes(view);
            byte[] payload = o.Done();
            run.Host.Receive(LivePackets.Tick, payload, payload.Length);
        }

        private sealed class Probe : IPhaseProbe
        {
            public readonly double[] StepMs = new double[Stepping.StepPhaseCount];
            public readonly double[] SubMs = new double[Stepping.SubstepPhaseCount];
            private long _t, _st;
            public void Reset() { Array.Clear(StepMs, 0, StepMs.Length); Array.Clear(SubMs, 0, SubMs.Length); }
            public Sampler Sampler; public int[] StepTags, SubTags;
            public void Before(World world, StepPhase phase) { if (Sampler != null) Sampler.Tag = StepTags[(int)phase]; _t = Stopwatch.GetTimestamp(); }
            public void After(World world, StepPhase phase) { StepMs[(int)phase] += (Stopwatch.GetTimestamp() - _t) * 1000.0 / Stopwatch.Frequency; if (Sampler != null) Sampler.Tag = 0; }
            public void Before(World world, SubstepPhase phase, in Substep substep) { if (Sampler != null) Sampler.Tag = SubTags[(int)phase]; _st = Stopwatch.GetTimestamp(); }
            public void After(World world, SubstepPhase phase, in Substep substep) { SubMs[(int)phase] += (Stopwatch.GetTimestamp() - _st) * 1000.0 / Stopwatch.Frequency; if (Sampler != null) Sampler.Tag = StepTags[(int)StepPhase.Substeps]; }
        }

        // (GC.GetTotalAllocatedBytes is .NET 5+; this library is netstandard2.1, so it is asked by name: 0 where the runtime has none, as Mono.)
        private static readonly System.Reflection.MethodInfo TotalAllocatedBytes = typeof(GC).GetMethod("GetTotalAllocatedBytes", new[] { typeof(bool) });

        private static long TotalAllocated() => TotalAllocatedBytes == null ? 0 : (long)TotalAllocatedBytes.Invoke(null, new object[] { false });

        private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        public static int Main2(string repo, string[] args)
        {
            int n = 510, steps = 120, warm = 10, prof = 0, pwarm = -1; bool noProbe = false, noLive = false; bool camera = true; string mode = "probe";
            foreach (string a in args)
            {
                string[] kv = a.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "n") n = int.Parse(kv[1]);
                else if (kv[0] == "steps") steps = int.Parse(kv[1]);
                else if (kv[0] == "warm") warm = int.Parse(kv[1]);
                else if (kv[0] == "camera") camera = kv[1] == "1";
                else if (kv[0] == "mode") mode = kv[1];
                else if (kv[0] == "pwarm") pwarm = int.Parse(kv[1]);
                else if (kv[0] == "probe") noProbe = kv[1] == "0";
                else if (kv[0] == "live") noLive = kv[1] == "0";
                else if (kv[0] == "prof") prof = int.Parse(kv[1]);
                else if (kv[0] == "battle") Sandbox = kv[1] == "sandbox";
                else if (kv[0] == "typed") Typed = kv[1] == "1";
            }
            string view = camera ? CameraView : "{}";
            string simRoot = Path.Combine(repo, "unity", "Assets", "Hacs", "Sim");
            var data = new LiveHostData(name => File.ReadAllText(Path.Combine(simRoot, "Data", name)), path => File.ReadAllText(Path.Combine(repo, "assets", path)));
            Console.WriteLine("### " + (Sandbox ? "sandbox" : "custom") + n + " typed=" + (Typed ? 1 : 0) + " camera=" + (camera ? 1 : 0) + " mode=" + mode + " " + (Type.GetType("Mono.Runtime") != null ? "Mono" : "CoreCLR"));
            if (mode == "hash") return Hash(data, n, steps, view);
            if (mode == "micro") return Micro(steps);

            // The probe run: the host's step (ThinkStep then Stepping.Step) with the probe, no frame written.
            Run run = Start(data, n, false);
            SimHost host = run.Host.Host; World world = run.Host.World; ControlPlay play = data.Play;
            Tick(run, 0, view);
            Console.WriteLine("LargeBattle=" + world.LargeBattle + " TableOn=" + Hacs.Sim.Physics.TableDuelFns.TableOn(world));
            var probe = new Probe();
            Sampler sampler = null; int tagThink = 0, tagLive = 0;
            if (prof > 0)
            {
                sampler = new Sampler(60000);
                probe.Sampler = sampler;
                probe.StepTags = new int[Stepping.StepPhaseCount]; probe.SubTags = new int[Stepping.SubstepPhaseCount];
                for (int i = 0; i < probe.StepTags.Length; i++) probe.StepTags[i] = sampler.TagId("step " + (StepPhase)i);
                for (int i = 0; i < probe.SubTags.Length; i++) probe.SubTags[i] = sampler.TagId("substep " + (SubstepPhase)i);
                tagThink = sampler.TagId("think"); tagLive = sampler.TagId("live host tick (step + frame write)");
            }
            double think = 0, step = 0;
            long bytes0 = 0;
            int pw = pwarm >= 0 ? pwarm : warm, ps = noProbe ? 0 : steps; if (noProbe) pw = 0;
            for (int s = 0; s < pw + ps; s++)
            {
                if (s == pw) { probe.Reset(); if (sampler != null) sampler.Start(); bytes0 = TotalAllocated(); }
                long t0 = Stopwatch.GetTimestamp();
                if (sampler != null) sampler.Tag = tagThink;
                SimStep.ThinkStep(play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                long t1 = Stopwatch.GetTimestamp();
                if (sampler != null) sampler.Tag = 0;
                Stepping.Step(world, SimStep.Step, probe);
                long t2 = Stopwatch.GetTimestamp();
                if (s >= pw) { think += (t1 - t0) * 1000.0 / Stopwatch.Frequency; step += (t2 - t1) * 1000.0 / Stopwatch.Frequency; }
            }
            double per = 1.0 / Math.Max(1, ps);
            var o = new StringBuilder();
            o.Append("fighters ").Append(world.Fighters.Count).Append(", ").Append(ps).Append(" steps after ").Append(pw).Append(" warm-up\n");
            o.Append("total (think + step) ms/step ").Append(F((think + step) * per)).Append("\n");
            o.Append("allocated KB/step ").Append(F((TotalAllocated() - bytes0) * per / 1024)).Append(" (all threads; 0 on Mono)\n");
            o.Append("| ThinkStep | ").Append(F(think * per)).Append(" |\n");
            for (int i = 0; i < Stepping.StepPhaseCount; i++) if (probe.StepMs[i] * per >= 0.005) o.Append("| step ").Append((StepPhase)i).Append(" | ").Append(F(probe.StepMs[i] * per)).Append(" |\n");
            for (int i = 0; i < Stepping.SubstepPhaseCount; i++) if (probe.SubMs[i] * per >= 0.005) o.Append("|   substeps: ").Append((SubstepPhase)i).Append(" | ").Append(F(probe.SubMs[i] * per)).Append(" |\n");
            Console.Write(o.ToString());

            if (noLive) { if (sampler != null) { sampler.Stop(); Console.Write(sampler.Report(prof)); } return 0; }
            // The live run: a fresh host ticked as the player's is (frame written each step).
            Run live = Start(data, n, false);
            for (int i = 0; i < 3; i++) Tick(live, i, view);
            int tick = 3;
            for (int w = 0; w < warm; w++) Tick(live, tick++, view);
            int steps1 = live.Host.Host.Steps; Console.WriteLine("live window starts at step " + steps1);
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            var sw = Stopwatch.StartNew();
            if (sampler != null) sampler.Tag = tagLive;
            while (live.Host.Host.Steps - steps1 < steps) Tick(live, tick++, view);
            if (sampler != null) { sampler.Tag = 0; sampler.Stop(); }
            Console.WriteLine("live host ms/step " + F(sw.Elapsed.TotalMilliseconds / (live.Host.Host.Steps - steps1)));
            Console.WriteLine("GC during live run: gen0 " + (GC.CollectionCount(0) - gc0) + " gen1 " + (GC.CollectionCount(1) - gc1) + " gen2 " + (GC.CollectionCount(2) - gc2) + " heap MB " + (GC.GetTotalMemory(false) / 1048576));
            if (sampler != null) Console.Write(sampler.Report(prof));
            return 0;
        }

        /// <summary>ns per call of the JsMath functions on typical arguments (steps = repetitions of 4096 calls), with a checksum of the results' bits.</summary>
        private static unsafe int Micro(int reps)
        {
            double[] a = new double[4096], b = new double[4096];
            ulong s = 88172645463325252UL;
            for (int i = 0; i < a.Length; i++)
            {
                s ^= s << 13; s ^= s >> 7; s ^= s << 17; a[i] = ((s >> 11) / 9007199254740992.0 - 0.5) * 8;
                s ^= s << 13; s ^= s >> 7; s ^= s << 17; b[i] = ((s >> 11) / 9007199254740992.0) * 6 + 0.1;
            }
            // the cost of getting a double's bits, four ways (a sum of the high words over the array, reps times)
            for (int way = 0; way < 4; way++)
            {
                long acc = 0;
                var sw0 = Stopwatch.StartNew();
                for (int r = 0; r < reps; r++)
                {
                    for (int i = 0; i < a.Length; i++)
                    {
                        double d = a[i];
                        switch (way)
                        {
                            case 0: acc += (int)(BitConverter.DoubleToInt64Bits(d) >> 32); break;
                            case 1: { var u = new DoubleBits { D = d }; acc += (int)(u.L >> 32); break; }
                            case 2: acc += (int)(*(long*)&d >> 32); break;
                            default: acc += (int)d; break;
                        }
                    }
                }
                Console.WriteLine(("bits way " + way).PadRight(12) + (sw0.Elapsed.TotalMilliseconds * 1e6 / ((double)reps * a.Length)).ToString("0.00") + " ns   (" + acc + ")");
            }
            string[] names = { "Sin", "Cos", "Atan", "Atan2", "Exp", "Pow", "Log", "Hypot2", "Sqrt", "Acos" };
            for (int f = 0; f < names.Length; f++)
            {
                long sum = 0;
                for (int warm = 0; warm < 3; warm++) sum += MathLoop(f, a, b);
                var sw = Stopwatch.StartNew();
                for (int r = 0; r < reps; r++) sum += MathLoop(f, a, b);
                Console.WriteLine(names[f].PadRight(8) + (sw.Elapsed.TotalMilliseconds * 1e6 / ((double)reps * a.Length)).ToString("0.0") + " ns/call   (check " + sum + ")");
            }
            return 0;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        private struct DoubleBits
        {
            [System.Runtime.InteropServices.FieldOffset(0)] public double D;
            [System.Runtime.InteropServices.FieldOffset(0)] public long L;
        }

        private static long MathLoop(int f, double[] a, double[] b)
        {
            long sum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                double x = a[i], y = b[i], r;
                switch (f)
                {
                    case 0: r = JsMath.Sin(x); break;
                    case 1: r = JsMath.Cos(x); break;
                    case 2: r = JsMath.Atan(x); break;
                    case 3: r = JsMath.Atan2(x, y); break;
                    case 4: r = JsMath.Exp(x / 4); break;
                    case 5: r = JsMath.Pow(y, x / 3); break;
                    case 6: r = JsMath.Log(y); break;
                    case 7: r = JsMath.Hypot(x, y); break;
                    case 8: r = JsMath.Sqrt(y); break;
                    default: r = JsMath.Acos(x / 5); break;
                }
                sum += BitConverter.DoubleToInt64Bits(r);
            }
            return sum;
        }

        private static int Hash(LiveHostData data, int n, int steps, string view)
        {
            Run live = Start(data, n, true);
            int tick = 0;
            while (live.Host.Host.Steps < steps)
            {
                Tick(live, tick++, view);
                int st = live.Host.Host.Steps;
                if (st % 100 == 0) Console.WriteLine("steps " + st + " world " + WorldHash.Of(live.Host.World) + " packets " + live.Packets + " bytes " + live.Bytes + " fnv " + live.Fnv.ToString("x8") + " fnvRest " + live.FnvRest.ToString("x8"));
            }
            Console.WriteLine("END steps " + live.Host.Host.Steps + " world " + WorldHash.Of(live.Host.World) + " packets " + live.Packets + " bytes " + live.Bytes + " fnv " + live.Fnv.ToString("x8") + " fnvRest " + live.FnvRest.ToString("x8"));
            return 0;
        }
    }
}
