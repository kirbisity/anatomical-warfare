// A sequence of bouts in one process, as the player has them: the host's data made once and kept (CSharpSim.Data is static), a LiveHost for
// each visit to a battle (LiveWatch.Begin makes a producer; its first start is preceded by LiveHost.WarmUp on the kept data), "Fight again" a
// new start packet to the same host (LiveWatch.NewBout), back to the menu a stop and the host dropped. Ticks as the worker sends them, clock-free.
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
using Hacs.Sim.Tests;

namespace Hacs.Repeat
{
    internal sealed class Window { public int Steps; public string World, Packets, Frames; }
    internal sealed class Fine { public int Steps; public string World; public List<string> Men = new List<string>(); }

    internal sealed class Trace
    {
        public int Battle, Run, Pos, Men, Steps, Bout;
        public bool WarmedUp, SameHost;
        public string Ended, Stop, Recording;
        public double Ms;
        public List<string> Errors = new List<string>();
        public List<Window> Windows = new List<Window>();
        public List<Fine> Fines = new List<Fine>();
        public SortedDictionary<int, string> Kinds = new SortedDictionary<int, string>();

        public string Line()
        {
            var o = new StringBuilder("{\"battle\":").Append(Battle).Append(",\"run\":").Append(Run).Append(",\"pos\":").Append(Pos).Append(",\"bout\":").Append(Bout)
                .Append(",\"warmedUp\":").Append(WarmedUp ? "true" : "false").Append(",\"sameHost\":").Append(SameHost ? "true" : "false")
                .Append(",\"men\":").Append(Men).Append(",\"steps\":").Append(Steps).Append(",\"ended\":").Append(Json.Str(Ended)).Append(",\"stop\":").Append(Json.Str(Stop)).Append(",\"recording\":").Append(Json.Str(Recording))
                .Append(",\"ms\":").Append(Ms.ToString("0", CultureInfo.InvariantCulture)).Append(",\"errors\":[");
            for (int i = 0; i < Errors.Count; i++) o.Append(i > 0 ? "," : "").Append(Json.Str(Errors[i]));
            o.Append("],\"kinds\":{");
            bool first = true;
            foreach (KeyValuePair<int, string> k in Kinds) { o.Append(first ? "" : ",").Append('"').Append(k.Key).Append("\":\"").Append(k.Value).Append('"'); first = false; }
            o.Append("},\"windows\":[");
            for (int i = 0; i < Windows.Count; i++)
                o.Append(i > 0 ? "," : "").Append('[').Append(Windows[i].Steps).Append(",\"").Append(Windows[i].World).Append("\",\"").Append(Windows[i].Packets).Append("\",\"").Append(Windows[i].Frames).Append("\"]");
            o.Append("],\"fine\":[");
            for (int i = 0; i < Fines.Count; i++)
            {
                o.Append(i > 0 ? "," : "").Append('[').Append(Fines[i].Steps).Append(",\"").Append(Fines[i].World).Append("\",[");
                for (int k = 0; k < Fines[i].Men.Count; k++) o.Append(k > 0 ? "," : "").Append('"').Append(Fines[i].Men[k]).Append('"');
                o.Append("]]");
            }
            return o.Append("]}").ToString();
        }

        public static Trace Read(string line)
        {
            DataNode n = Data.ParseJson(line, "trace");
            var t = new Trace
            {
                Battle = n["battle"].Int(), Run = n["run"].Int(), Pos = n["pos"].Int(), Bout = n["bout"].Int(), Men = n["men"].Int(), Steps = n["steps"].Int(),
                WarmedUp = n["warmedUp"].Bool(), SameHost = n["sameHost"].Bool(),
                Ended = n["ended"].IsNull ? null : n["ended"].Text(), Stop = n["stop"].IsNull ? null : n["stop"].Text(), Recording = n["recording"].IsNull ? null : n["recording"].Text(), Ms = n["ms"].Number(),
            };
            foreach (DataNode e in n["errors"].Items) t.Errors.Add(e.Text());
            foreach (KeyValuePair<string, DataNode> k in n["kinds"].Members) t.Kinds[int.Parse(k.Key, CultureInfo.InvariantCulture)] = k.Value.Text();
            foreach (DataNode w in n["windows"].Items) t.Windows.Add(new Window { Steps = w[0].Int(), World = w[1].Text(), Packets = w[2].Text(), Frames = w[3].Text() });
            foreach (DataNode f in n["fine"].Items)
            {
                var fine = new Fine { Steps = f[0].Int(), World = f[1].Text() };
                foreach (DataNode m in f[2].Items) fine.Men.Add(m.Text());
                t.Fines.Add(fine);
            }
            return t;
        }
    }

    internal sealed class Runner
    {
        public const int TailSteps = 120, Every = 60;
        private readonly LiveHostData _data;
        private readonly bool _warmUp;
        private readonly int _fineFrom, _fineTo;
        private readonly int _perturbRun;

        public Runner(LiveHostData data, bool warmUp, int fineFrom, int fineTo)
        {
            _data = data;
            _warmUp = warmUp;
            _fineFrom = fineFrom;
            _fineTo = fineTo;
            // (the tool's own proof that it sees a difference: HACS_REPEAT_PERTURB=k moves one point of one man by 1e-9 m at step 120 of the
            // sequence's k-th bout, 0 the first; unset: nothing)
            _perturbRun = int.TryParse(Environment.GetEnvironmentVariable("HACS_REPEAT_PERTURB"), out int p) ? p : -1;
        }

        public static LiveHostData LoadData()
        {
            string assets = Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "..", "assets"));
            return new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(assets, path)));
        }

        private const ulong FnvStart = 14695981039346656037UL, FnvPrime = 1099511628211UL;

        private static ulong Fnv(ulong h, byte[] bytes, int length)
        {
            for (int i = 0; i < length; i++) h = (h ^ bytes[i]) * FnvPrime;
            return h;
        }

        private static ulong Fnv(ulong h, long v)
        {
            for (int i = 0; i < 8; i++) h = (h ^ (byte)(v >> (i * 8))) * FnvPrime;
            return h;
        }

        private static string Hex(ulong h) => h.ToString("x16", CultureInfo.InvariantCulture);

        private static string ManHash(Fighter f)
        {
            ulong h = FnvStart;
            foreach (double[] a in new[] { f.X, f.Prev, f.V })
                if (a != null) for (int i = 0; i < a.Length; i++) h = Fnv(h, BitConverter.DoubleToInt64Bits(a[i]));
            if (f.State != null) foreach (char c in f.State) h = Fnv(h, c);
            return Hex(h);
        }

        /// <summary>The sequence: battles by their plan index; the same index again at once is "Fight again" on the same host.</summary>
        public void Sequence(List<Battle> plan, List<int> order, string outPath)
        {
            LiveHost host = null;
            int last = -1, run = 0;
            // (what the host sends, hashed as it comes: every packet's kind, length and bytes)
            ulong all = FnvStart, frames = FnvStart;
            var kinds = new SortedDictionary<int, ulong>();
            List<string> errors = null;
            Trace pending = null; // (the bout before, until its recording has come: the host sends it when the next start or the stop ends the bout)
            Action<byte, byte[], int> send = (kind, payload, length) =>
            {
                if (kind == LivePackets.Recording)
                {
                    if (pending != null) pending.Recording = Hex(Fnv(FnvStart, payload, length));
                    return;
                }
                // (ready begins with the host's count of its bouts, 2 for a Fight again by design: left out)
                int skip = kind == LivePackets.Ready ? 4 : 0;
                ulong h = Fnv(Fnv(all, kind), length);
                ulong k = kinds.TryGetValue(kind, out ulong was) ? was : FnvStart;
                for (int i = skip; i < length; i++) { h = (h ^ payload[i]) * FnvPrime; k = (k ^ payload[i]) * FnvPrime; }
                all = h;
                kinds[kind] = k;
                if (kind == LivePackets.Frame) frames = Fnv(frames, payload, length);
                if (kind == LivePackets.Error) errors?.Add(Encoding.UTF8.GetString(payload, 0, length));
            };
            void Write()
            {
                if (pending != null) File.AppendAllText(outPath, pending.Line() + "\n");
                pending = null;
            }
            for (int pos = 0; pos < order.Count; pos++)
            {
                Battle b = plan[order[pos]];
                bool again = host != null && order[pos] == last;
                run = again ? run + 1 : 0;
                var t = new Trace { Battle = b.I, Run = run, Pos = pos, SameHost = again };
                errors = t.Errors;
                var clock = Stopwatch.StartNew();
                byte[] start = Encoding.UTF8.GetBytes(b.StartJson());
                try
                {
                    if (!again)
                    {
                        if (host != null && host.World != null) host.Receive(LivePackets.Stop, Array.Empty<byte>(), 0);
                        Write();
                        if (_warmUp)
                        {
                            LiveWarmUp warm = LiveHost.WarmUp(_data, start, start.Length, LiveHost.WarmUpSteps);
                            t.WarmedUp = true;
                            if (warm.Error != null) t.Errors.Add("warm-up: " + warm.Error);
                        }
                        // (the hello is the new host's and no bout's: left out of the bout's hashes)
                        errors = null;
                        host = new LiveHost(_data, () => 0, send);
                        errors = t.Errors;
                    }
                    all = FnvStart; frames = FnvStart; kinds.Clear();
                    host.Receive(LivePackets.Start, start, start.Length);
                    Write();
                    Bout(host, b, t, pos, () => all, () => frames);
                }
                catch (Exception e)
                {
                    // (a NotPortedException is thrown through the host, and anything the host's own catch does not hold)
                    t.Errors.Add("thrown: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                    t.Stop = "thrown";
                    host = null;
                }
                foreach (KeyValuePair<int, ulong> k in kinds) t.Kinds[k.Key] = Hex(k.Value);
                t.Ms = clock.Elapsed.TotalMilliseconds;
                Write();
                pending = t;
                Console.Error.WriteLine("repeat: [" + (pos + 1) + "/" + order.Count + "] battle " + b.I + " run " + run + " (" + b.Label + "): " + t.Men + " men, " + t.Steps + " steps, " + (t.Ended ?? "no verdict") + ", " + t.Stop
                    + ", " + (t.Ms / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " s" + (t.Errors.Count > 0 ? ", ERRORS " + t.Errors.Count + ": " + t.Errors[0].Split('\n')[0] : ""));
                last = order[pos];
            }
            try { if (host != null && host.World != null) host.Receive(LivePackets.Stop, Array.Empty<byte>(), 0); }
            catch (Exception e) { if (pending != null) pending.Errors.Add("thrown at the stop: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Write();
        }

        private void Bout(LiveHost host, Battle b, Trace t, int pos, Func<ulong> all, Func<ulong> frames)
        {
            if (host.World == null) { t.Stop = "no bout"; return; }
            t.Men = host.World.Fighters.Count;
            t.Bout = host.BoutNumber;
            var draw = new Draw((ulong)(b.Seed * 7919 + 13));
            string[] shapes = _data.Ai.Command.OrderShapes ?? new string[0];
            var o = new HrplWriter(512);
            double dt = HostSpec.MostSteps * SimStep.Step;
            var ups = new List<string>();
            int tick = 0, window = 0, stalled = 0, endedAt = -1;
            bool perturbed = false;
            double sx = 0, sy = 0, amount = 0;
            t.Windows.Add(new Window { Steps = 0, World = WorldHash.Of(host.World), Packets = Hex(all()), Frames = Hex(frames()) });
            while (true)
            {
                World world = host.World;
                if (world == null) { t.Stop = "the bout ended itself"; break; }
                int steps = host.Host.Steps;
                if (steps >= b.MaxSteps) { t.Stop = "max steps"; break; }
                if (endedAt < 0 && host.Ended != null) { endedAt = steps; t.Ended = host.Ended; }
                if (endedAt >= 0 && steps - endedAt >= TailSteps) { t.Stop = "verdict and tail"; break; }
                if (stalled > 200) { t.Stop = "no step in 200 ticks"; break; }
                if (pos == _perturbRun && !perturbed && steps >= 120) { world.Fighters[0].X[0] += 1e-9; perturbed = true; }
                var json = new StringBuilder("{\"view\":{\"eye\":[-30,0],\"at\":[0,0],\"half\":0.6}");
                if (b.Pad)
                {
                    // the played man's hands: the stick held some ticks then turned; now and then a key down, up the tick after; an order by
                    // its key, or one drawn on the ground (HostPad.OrderKey's text)
                    if (tick % 20 == 0)
                    {
                        double angle = draw.Unit() * Math.PI * 2;
                        sx = Math.Round(Math.Cos(angle), 3); sy = Math.Round(Math.Sin(angle), 3);
                        amount = draw.Int(4) == 0 ? 0 : 1;
                    }
                    json.Append(",\"stick\":{\"dx\":").Append(N(sx)).Append(",\"dy\":").Append(N(sy)).Append(",\"amount\":").Append(N(amount)).Append("},\"keys\":[");
                    bool first = true;
                    foreach (string key in ups) { json.Append(first ? "" : ",").Append("{\"key\":").Append(Json.Str(key)).Append(",\"down\":false,\"t\":0.01}"); first = false; }
                    ups.Clear();
                    if (draw.Int(5) == 0)
                    {
                        string key;
                        int what = draw.Int(10);
                        if (what < 5) key = Keys[draw.Int(Keys.Length)];
                        else if (what < 8) key = HostSpec.CommandOrderKey(draw.Int(HostSpec.CommandOrderCount));
                        else if (what == 8 && shapes.Length > 0)
                            key = HostPad.OrderKey(shapes[draw.Int(shapes.Length)], Math.Round(draw.Unit() * 2 - 1, 2), Math.Round(draw.Unit() * 2 - 1, 2), Math.Round(draw.Unit() * 40 - 20, 1), Math.Round(draw.Unit() * 40 - 20, 1));
                        else key = draw.Int(2) == 0 ? HostSpec.FireOrderKey : HostSpec.FinalChargeKey;
                        json.Append(first ? "" : ",").Append("{\"key\":").Append(Json.Str(key)).Append(",\"down\":true,\"t\":0.05}");
                        ups.Add(key);
                    }
                    json.Append(']');
                }
                json.Append('}');
                o.Reset();
                o.F64(dt);
                o.F64(1);
                o.F64(tick * dt);
                o.U8(0);
                o.Bytes(Encoding.UTF8.GetBytes(json.ToString()));
                byte[] payload = o.Done();
                host.Receive(LivePackets.Tick, payload, payload.Length);
                tick++;
                if (host.World == null) { t.Stop = "the bout ended itself"; break; }
                int now = host.Host.Steps;
                stalled = now == steps ? stalled + 1 : 0;
                t.Steps = now;
                if (now / Every > window)
                {
                    window = now / Every;
                    t.Windows.Add(new Window { Steps = now, World = WorldHash.Of(host.World), Packets = Hex(all()), Frames = Hex(frames()) });
                }
                if (now > _fineFrom && now <= _fineTo && now != steps)
                {
                    var fine = new Fine { Steps = now, World = WorldHash.Of(host.World) };
                    foreach (Fighter f in host.World.Fighters) fine.Men.Add(ManHash(f));
                    t.Fines.Add(fine);
                }
            }
            if (host.World != null)
            {
                t.Steps = host.Host.Steps;
                t.Windows.Add(new Window { Steps = t.Steps, World = WorldHash.Of(host.World), Packets = Hex(all()), Frames = Hex(frames()) });
            }
        }

        private static readonly string[] Keys = { "j", "k", "h", "u", "l", "o", "i", "n", "m", ",", "c", "r", "q", "e", "z", "x", "b", "y", "g", " ", "shift", "f", "tab", "v", "[", "]", ".", "/" };

        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    }
}
