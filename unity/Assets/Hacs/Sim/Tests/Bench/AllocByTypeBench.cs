using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Globalization;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Perf lane (u-simprof): what a big battle's step allocates, by type and by phase, from the runtime's own allocation-tick events (one about every
    /// 100 KB allocated, with the type that crossed it), the events placed in the phase running at their time. Explicit: a measurement.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class AllocByTypeBench
    {
        private sealed class Ticks : EventListener
        {
            public readonly List<(long At, string Type, long Bytes)> Seen = new List<(long, string, long)>();
            protected override void OnEventSourceCreated(EventSource source)
            {
                if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, EventLevel.Verbose, (EventKeywords)0x1);
            }
            protected override void OnEventWritten(EventWrittenEventArgs e)
            {
                if (e.EventName == null || !e.EventName.StartsWith("GCAllocationTick", StringComparison.Ordinal)) return;
                string type = null;
                long amount = 0;
                for (int i = 0; i < e.PayloadNames.Count; i++)
                {
                    if (e.PayloadNames[i] == "TypeName") type = e.Payload[i] as string;
                    else if (e.PayloadNames[i] == "AllocationAmount64") amount = Convert.ToInt64(e.Payload[i], CultureInfo.InvariantCulture);
                }
                lock (Seen) Seen.Add((e.TimeStamp.Ticks, type ?? "?", amount));
            }
        }

        private sealed class Labels : IPhaseProbe
        {
            public readonly List<(long At, string Label)> Marks = new List<(long, string)>();
            public void Mark(string label) => Marks.Add((DateTime.UtcNow.Ticks, label));
            public void Before(World world, StepPhase phase) => Mark("step " + phase);
            public void After(World world, StepPhase phase) => Mark("-");
            public void Before(World world, SubstepPhase phase, in Substep substep) => Mark("  sub " + phase);
            public void After(World world, SubstepPhase phase, in Substep substep) => Mark("step Substeps");
        }

        [TestCase(510), Timeout(1800000)]
        public void StepAllocationsAreNamedByTypeAndPhase(int n)
        {
            var data = new LiveHostData(name => SimFiles.Read("Data", name), path => System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(SimFiles.Root, "..", "..", "..", "..")), "assets", path)));
            LiveHost live = new LiveHost(data, () => 0, (kind, payload, length) => { });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(n / 2) + "},\"seed\":1,\"playAs\":-1}");
            live.Receive(LivePackets.Start, start, start.Length);
            SimHost host = live.Host;
            World world = live.World;
            var labels = new Labels();
            for (int s = 0; s < 30; s++)
            {
                SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                Stepping.Step(world, SimStep.Step);
            }
            const int steps = 60;
            using (var ticks = new Ticks())
            {
                System.Threading.Thread.Sleep(500);
                lock (ticks.Seen) ticks.Seen.Clear();
                for (int s = 0; s < steps; s++)
                {
                    labels.Mark("think");
                    SimStep.ThinkStep(data.Play, world, host.Command, host.Orders.Orders, SimStep.Step, host.Hooks);
                    labels.Mark("-");
                    Stepping.Step(world, SimStep.Step, labels);
                }
                labels.Mark("end");
                System.Threading.Thread.Sleep(1500);
                var byType = new Dictionary<string, long>();
                var byPhase = new Dictionary<string, Dictionary<string, long>>();
                int m = 0;
                long total = 0;
                var seen = ticks.Seen.ToArray();
                Array.Sort(seen, (a, b) => a.At.CompareTo(b.At));
                foreach (var t in seen)
                {
                    while (m + 1 < labels.Marks.Count && labels.Marks[m + 1].At <= t.At) m++;
                    string phase = t.At < labels.Marks[0].At || t.At > labels.Marks[labels.Marks.Count - 1].At ? "(outside)" : labels.Marks[m].Label;
                    byType[t.Type] = (byType.TryGetValue(t.Type, out long a) ? a : 0) + t.Bytes;
                    if (!byPhase.TryGetValue(phase, out var inner)) byPhase[phase] = inner = new Dictionary<string, long>();
                    inner[t.Type] = (inner.TryGetValue(t.Type, out long b) ? b : 0) + t.Bytes;
                    total += t.Bytes;
                }
                var o = new StringBuilder("### allocations by type, custom" + n + ", " + steps + " steps, sampled (KB/step)\n");
                Top(o, "all phases", byType, steps, 14);
                foreach (var phase in new List<string>(byPhase.Keys).ToArray())
                {
                    long sum = 0;
                    foreach (var kv in byPhase[phase]) sum += kv.Value;
                    if (sum / 1024.0 / steps < 300) continue;
                    Top(o, phase, byPhase[phase], steps, 6);
                }
                Console.WriteLine(o.ToString());
                string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
                if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, o + "\n");
            }
        }

        private static void Top(StringBuilder o, string name, Dictionary<string, long> bytes, int steps, int count)
        {
            var list = new List<KeyValuePair<string, long>>(bytes);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            long sum = 0;
            foreach (var kv in list) sum += kv.Value;
            o.Append("- ").Append(name).Append(" (").Append((sum / 1024.0 / steps).ToString("0", CultureInfo.InvariantCulture)).Append(" KB/step): ");
            for (int i = 0; i < list.Count && i < count; i++)
                o.Append(i == 0 ? "" : "; ").Append(list[i].Key).Append(' ').Append((list[i].Value / 1024.0 / steps).ToString("0", CultureInfo.InvariantCulture));
            o.Append('\n');
        }
    }
}
