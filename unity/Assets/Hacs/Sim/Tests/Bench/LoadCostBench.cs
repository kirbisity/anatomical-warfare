using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// Perf lane (u-perf-load): where a big custom battle's LOAD goes, in dotnet, from the request to the first frame. Explicit: a measurement.
    /// Each size (custom500, 250, 60) is started the way the player's proof starts it (BigBattle's file through the host's start packet), twice:
    /// the first start of that size, then a second (JIT-warm). Phases: the data's tables (LiveHostData), the request's text and parse,
    /// GameEntry.Read, GameEntries.Create (the world), the world's hash, the host, the encoder and its header, the first frame, in ms and allocated KB.
    /// Then the whole of LiveHost.Receive(Start) and of the warm-up (LiveHost.WarmUp, as CSharpSim makes it before its first start). Run:
    /// <c>DOTNET_TieredCompilation=0 dotnet test unity/dotnet-sim -c Release --filter Name~LoadIsTimedByPhase</c>; HACS_BENCH_OUT appends to a file.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class LoadCostBench
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));

        private static LiveHostData NewData() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path)));

        private struct Mark { public long T, B; }
        private static Mark Now() => new Mark { B = GC.GetAllocatedBytesForCurrentThread(), T = Stopwatch.GetTimestamp() };

        private static readonly StringBuilder Out = new StringBuilder();

        private static void Say(string line)
        {
            Out.AppendLine(line);
            TestContext.Progress.WriteLine(line);
        }

        private static void Row(string label, Mark a, Mark b) =>
            Say(string.Format("  {0,-52} {1,9:F1} ms {2,10:F0} KB", label, (b.T - a.T) * 1000.0 / Stopwatch.Frequency, (b.B - a.B) / 1024.0));

        private static byte[] StartPacket(int n) =>
            Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + BigBattleBench.CustomFile(n / 2) + "},\"seed\":1,\"playAs\":-1}");

        // (Viewer/Frames/CSharpSim.WarmUpMostMs: the Viewer is not in this project)
        private const double WarmUpMostMs = 300;

        [Test]
        public void LoadIsTimedByPhase()
        {
            string mode = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") == "0" ? "TieredCompilation=0" : "tiered (default)";
            Say("== load cost, " + mode + " ==");
            Mark d0 = Now();
            LiveHostData data = NewData();
            Mark d1 = Now();
            Row("LiveHostData (tables, AI, control, faces)", d0, d1);
            foreach (int n in new[] { 60, 250, 500 })
            {
                for (int pass = 1; pass <= 2; pass++)
                {
                    Say("custom" + n + ", start " + pass + (pass == 1 ? " (first of this size)" : " (second)"));
                    Phases(data, n);
                }
            }
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, Out.ToString());
        }

        private static void Phases(LiveHostData data, int n)
        {
            Mark a = Now();
            byte[] start = StartPacket(n);
            Mark b = Now();
            Row("the request's text (BigBattle.CustomFile)", a, b);
            DataNode request = Data.ParseJson(Encoding.UTF8.GetString(start, 0, start.Length), "start");
            Mark c = Now();
            Row("ParseJson of the start packet", b, c);
            GameEntry entry = GameEntry.Read(request["entry"]);
            Mark d = Now();
            Row("GameEntry.Read", c, d);
            GameContent content = data.Game;
            Mark e = Now();
            Row("data.Game (the modes' content, first time only)", d, e);
            GameBout made = GameEntries.Create(entry, 1, content, data.Modes.Of(entry.Mode), -1);
            Mark f = Now();
            Row("GameEntries.Create (the world)", e, f);
            World world = made.World;
            string hash = WorldHash.Of(world);
            Mark g = Now();
            Row("WorldHash.Of", f, g);
            var host = new SimHost(data.Play.Fresh(), world, () => 0, made.Setup.Mode, null, null, 60);
            Mark h = Now();
            Row("new SimHost", g, h);
            var enc = new LiveEncoder(data.T, world, new HrplSpec { Title = made.Title, Key = "k", Place = made.Place, Stride = 1 }, data.Faces, 14, data.Era);
            var wounds = new LiveWounds(data.T, world);
            Mark i = Now();
            Row("new LiveEncoder + LiveWounds", h, i);
            var bytes = new HrplWriter(1 << 16);
            enc.WriteHeader(bytes, 0);
            Mark j = Now();
            Row("encoder.WriteHeader", i, j);
            byte[] headerBytes = bytes.Done();
            ulong fnv = 14695981039346656037UL;
            for (int q = 0; q < headerBytes.Length; q++) { fnv ^= headerBytes[q]; fnv *= 1099511628211UL; }
            Say("  header: " + headerBytes.Length + " bytes, fnv1a " + fnv.ToString("x16"));
            var kept = new List<SimEvent>();
            enc.Collect(0, kept);
            bytes.Reset();
            enc.WriteFrame(0, bytes, true);
            Mark k = Now();
            Row("encoder Collect + WriteFrame 0", j, k);
            Say(string.Format("  {0,-52} {1,9:F1} ms   ({2} men, hash {3})", "phases summed", (k.T - b.T) * 1000.0 / Stopwatch.Frequency, world.Fighters.Count, hash.Substring(0, 8)));

            // the whole, as the player's worker does it: a fresh host, the start packet, the packets it answers
            int packets = 0;
            var live = new LiveHost(data, () => 0, (kind, payload, length) => { packets++; });
            Mark s0 = Now();
            live.Receive(LivePackets.Start, start, start.Length);
            Mark s1 = Now();
            Row("LiveHost.Receive(Start), all of it (" + packets + " packets)", s0, s1);
            Mark w0 = Now();
            LiveWarmUp wu = LiveHost.WarmUp(data, start, start.Length, LiveHost.WarmUpSteps, () => (Stopwatch.GetTimestamp() - w0.T) * 1000.0 / Stopwatch.Frequency < WarmUpMostMs);
            Mark w1 = Now();
            Row("LiveHost.WarmUp (start + ticks to " + WarmUpMostMs + " ms), " + wu.Steps + " steps", w0, w1);
        }
    }
}
