using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B4 (the swap): the live sidecar in C# (Game/Host/LiveHost.cs: livesim.mjs over SimHost, HostPad and the C# frame records) against the
    /// sidecar itself. Every recorded session (Tools~/live/sessions/*.json) is given to LiveHost as the sidecar was given it by
    /// Tools~/golden/livepackets.mjs (the start with `hashEvery: 1`, each tick, the stop; clock-free), and each answer must be the sidecar's: the same
    /// packets in the same order, their comparable bytes equal (LivePackets.Comparable: the status' measured numbers and the hello's runtime are the
    /// machine's, the recording's encoding is D41's, so its worldHashes alone, every step's). So the frames, events, tables, wounds, feel, look,
    /// sound, banner, player and status packets the viewer reads are byte-equal, and worldHash is equal at every step. No tolerance.
    /// </summary>
    public class LiveHostTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("livepackets");
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private static string Dir => Path.Combine(Repo, "unity", "Tools~", "live", "sessions");

        private static IEnumerable<TestCaseData> Runs()
        {
            IReadOnlyList<DataNode> runs = Golden["runs"].Items;
            for (int i = 0; i < runs.Count; i++) yield return new TestCaseData(i).SetName("LivePackets(" + runs[i]["session"].Text() + ")");
        }

        private struct Packet { public byte Kind; public byte[] Payload; }

        /// <summary>livepackets.mjs answerOf: the kinds as letters, the digest of each packet's kind, length and comparable bytes.</summary>
        private static string[] Answer(List<Packet> packets)
        {
            var kinds = new StringBuilder();
            using (SHA256 hasher = SHA256.Create())
            {
                var all = new List<byte>();
                foreach (Packet p in packets)
                {
                    byte[] bytes = LivePackets.Comparable(p.Kind, p.Payload, p.Payload.Length);
                    all.Add(p.Kind);
                    all.AddRange(BitConverter.GetBytes((uint)bytes.Length));
                    all.AddRange(bytes);
                    kinds.Append((char)('a' + p.Kind - 0x81));
                }
                return new[] { kinds.ToString(), string.Concat(hasher.ComputeHash(all.ToArray()).Take(8).Select(b => b.ToString("x2"))) };
            }
        }

        [Test]
        public void EverySessionHasARun()
        {
            var sessions = Directory.GetFiles(Dir, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.That(Golden["runs"].Items.Select(r => r["session"].Text()).ToList(), Is.EqualTo(sessions), "the golden's runs and the recorded sessions (node unity/Tools~/golden/livepackets.mjs)");
            Assert.That(Golden["measuredAt"].Int(), Is.EqualTo(LivePackets.StatusMeasuredAt), "the status' measured bytes start (livepackets.mjs MEASURED_AT)");
            Assert.That(Golden["measuredBytes"].Int(), Is.EqualTo(LivePackets.StatusMeasuredBytes), "the status' measured bytes (livepackets.mjs MEASURED_BYTES)");
        }

        [TestCaseSource(nameof(Runs)), Timeout(600000)]
        public void TheCSharpAnswersEveryInputAsTheSidecarDoes(int index)
        {
            DataNode run = Golden["runs"].Items[index];
            string session = run["session"].Text();
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, session + ".json")), session + ".json");
            IReadOnlyList<DataNode> ticks = file["ticks"].Items;
            string[] kinds = run["kinds"].Text().Split(' ');
            string digests = run["digests"].Text();
            Assert.That(kinds.Length, Is.EqualTo(ticks.Count + 2), session + ": the golden's answers (start, ticks, stop)");

            var packets = new List<Packet>();
            var host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
            {
                var copy = new byte[length];
                Buffer.BlockCopy(payload, 0, copy, 0, length);
                packets.Add(new Packet { Kind = kind, Payload = copy });
            });
            Assert.That(Answer(packets)[1], Is.EqualTo(run["hello"].Text()), session + ": the hello (its versions and the key map)");

            for (int i = 0; i < kinds.Length; i++)
            {
                packets.Clear();
                if (i == 0) host.Receive(LivePackets.Start, StartJson(file["start"]), StartJson(file["start"]).Length);
                else if (i <= ticks.Count)
                {
                    byte[] tick = TickPayload(ticks[i - 1]);
                    host.Receive(LivePackets.Tick, tick, tick.Length);
                }
                else host.Receive(LivePackets.Stop, new byte[0], 0);
                string[] made = Answer(packets);
                // (HACS_LIVE_RECORDINGS=<dir>: the C#'s recording kept, for Tools~/live/replay-cs.mjs to fight again in the JS: B4a's open item 3a)
                string keep = Environment.GetEnvironmentVariable("HACS_LIVE_RECORDINGS");
                if (!string.IsNullOrEmpty(keep))
                    foreach (Packet p in packets.Where(p => p.Kind == LivePackets.Recording)) // js-for-of
                    {
                        Directory.CreateDirectory(keep);
                        File.WriteAllBytes(Path.Combine(keep, session + ".json"), p.Payload);
                    }
                string want = digests.Substring(i * 16, 16);
                if (made[0] == kinds[i] && made[1] == want) continue;
                string where = Path.Combine(Path.GetTempPath(), "hacs-livepackets-" + session + "-" + i);
                Directory.CreateDirectory(where);
                for (int p = 0; p < packets.Count; p++)
                    File.WriteAllBytes(Path.Combine(where, session + "-" + i + "-" + p + "-" + packets[p].Kind.ToString("x2") + ".bin"), LivePackets.Comparable(packets[p].Kind, packets[p].Payload, packets[p].Payload.Length));
                string errors = string.Join(" | ", packets.Where(p => p.Kind == LivePackets.Error).Select(p => Encoding.UTF8.GetString(p.Payload).Split('\n')[0]));
                Assert.Fail(session + ": answer " + i + " (" + (i == 0 ? "the start" : i <= ticks.Count ? "tick " + (i - 1) : "the stop") + "): the C# sent '" + made[0] + "' digest " + made[1]
                    + ", the sidecar '" + kinds[i] + "' digest " + want + "; the C#'s packets in " + where + " (the sidecar's: node unity/Tools~/golden/livepackets.mjs --dump " + session + " " + i + ")"
                    + (errors.Length > 0 ? "; its errors: " + errors : ""));
            }
        }

        /// <summary>
        /// Slice B4b: a warm-up (LiveHost.WarmUp: a throwaway bout of the session's own start, stepped and stopped, before the real one) leaves the
        /// bout after it as it was. Every answer is still the sidecar's (the golden's kinds and digests), and the recording is the very text a host
        /// with no warm-up makes (both are the C#'s, so equal by bytes, which holds D41's by-value rule and more).
        /// </summary>
        private static IEnumerable<TestCaseData> WarmRuns()
        {
            IReadOnlyList<DataNode> runs = Golden["runs"].Items;
            for (int i = 0; i < runs.Count; i++) yield return new TestCaseData(i).SetName("WarmUpThenLivePackets(" + runs[i]["session"].Text() + ")");
        }

        [TestCaseSource(nameof(WarmRuns)), Timeout(600000)]
        public void AWarmUpLeavesTheBoutAfterItAsItWas(int index)
        {
            DataNode run = Golden["runs"].Items[index];
            string session = run["session"].Text();
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, session + ".json")), session + ".json");
            IReadOnlyList<DataNode> ticks = file["ticks"].Items;
            string[] kinds = run["kinds"].Text().Split(' ');
            string digests = run["digests"].Text();
            byte[] start = StartJson(file["start"]);

            LiveWarmUp warm = LiveHost.WarmUp(HostData.Value, start, start.Length, LiveHost.WarmUpSteps);
            Assert.That(warm.Error, Is.Null, session + ": the throwaway bout's start");
            Assert.That(warm.Steps, Is.GreaterThanOrEqualTo(LiveHost.WarmUpSteps), session + ": the throwaway bout stepped");
            Assert.That(warm.Stopped, Is.False);

            string warmed = null, cold = null;
            foreach (bool afterWarmUp in new[] { true, false })
            {
                var packets = new List<Packet>();
                var host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
                {
                    var copy = new byte[length];
                    Buffer.BlockCopy(payload, 0, copy, 0, length);
                    packets.Add(new Packet { Kind = kind, Payload = copy });
                });
                string recording = null;
                for (int i = 0; i < kinds.Length; i++)
                {
                    packets.Clear();
                    if (i == 0) host.Receive(LivePackets.Start, start, start.Length);
                    else if (i <= ticks.Count)
                    {
                        byte[] tick = TickPayload(ticks[i - 1]);
                        host.Receive(LivePackets.Tick, tick, tick.Length);
                    }
                    else host.Receive(LivePackets.Stop, new byte[0], 0);
                    foreach (Packet p in packets.Where(p => p.Kind == LivePackets.Recording)) recording = Encoding.UTF8.GetString(p.Payload); // js-for-of
                    if (!afterWarmUp) continue;
                    string[] made = Answer(packets);
                    Assert.That(made[0] + " " + made[1], Is.EqualTo(kinds[i] + " " + digests.Substring(i * 16, 16)),
                        session + ": answer " + i + " after a warm-up of " + warm.Steps + " steps (the sidecar's kinds and digest)");
                }
                if (afterWarmUp) warmed = recording;
                else cold = recording;
            }
            Assert.That(warmed, Is.Not.Null.And.Not.Empty, session + ": the recording after the warm-up");
            Assert.That(warmed, Is.EqualTo(cold), session + ": the recording after a warm-up and with none");
        }

        // ---- the twin's pairing (LivePacketPairs: the comparison the viewer's LiveTwin makes, proven here with no Unity) ----

        private static byte[] Bytes(params byte[] b) => b;

        private static LivePacketPairs Pairs(Action<LivePacketPairs> right)
        {
            var pairs = new LivePacketPairs();
            pairs.Left(LivePackets.Frame, Bytes(1, 2, 3, 4), 4);
            pairs.Left(LivePackets.Events, Bytes(9, 9), 2);
            var status = new byte[40];
            status[5] = 7;
            pairs.Left(LivePackets.Status, status, 40);
            right(pairs);
            pairs.Settle("the answer");
            return pairs;
        }

        [Test]
        public void ThePairingPassesTheSameAnswerAndTheMachinesNumbers()
        {
            LivePacketPairs pairs = Pairs(p =>
            {
                p.Right(LivePackets.Frame, Bytes(1, 2, 3, 4), 4);
                p.Right(LivePackets.Events, Bytes(9, 9), 2);
                var status = new byte[40];
                status[5] = 7;
                status[LivePackets.StatusMeasuredAt] = 99;   // (a tick's ms: the machine's, not compared)
                p.Right(LivePackets.Status, status, 40);
            });
            Assert.That(pairs.Differences, Is.EqualTo(0), pairs.FirstDifference);
            Assert.That(pairs.Compared, Is.EqualTo(3));
            Assert.That(pairs.StatusesCompared, Is.EqualTo(1));
            Assert.That(pairs.ComparedOf(LivePackets.Frame), Is.EqualTo(1));
        }

        [Test]
        public void ThePairingNamesAByteFlipped()
        {
            LivePacketPairs pairs = Pairs(p =>
            {
                p.Right(LivePackets.Frame, Bytes(1, 2, 0, 4), 4);
                p.Right(LivePackets.Events, Bytes(9, 9), 2);
                var status = new byte[40];
                status[5] = 7;
                p.Right(LivePackets.Status, status, 40);
            });
            Assert.That(pairs.Differences, Is.EqualTo(1));
            Assert.That(pairs.FirstDifference, Does.Contain("frame").And.Contain("first apart at byte 2"));
        }

        [Test]
        public void ThePairingNamesAPacketDropped()
        {
            LivePacketPairs pairs = Pairs(p =>
            {
                p.Right(LivePackets.Frame, Bytes(1, 2, 3, 4), 4);
                var status = new byte[40];
                status[5] = 7;
                p.Right(LivePackets.Status, status, 40);
            });
            Assert.That(pairs.Differences, Is.EqualTo(2), "the events against the status, then the status the node sent more");
            Assert.That(pairs.FirstDifference, Does.Contain("node sent events, csharp status"));
        }

        [Test]
        public void ThePairingNamesAPacketAdded()
        {
            LivePacketPairs pairs = Pairs(p =>
            {
                p.Right(LivePackets.Frame, Bytes(1, 2, 3, 4), 4);
                p.Right(LivePackets.Events, Bytes(9, 9), 2);
                var status = new byte[40];
                status[5] = 7;
                p.Right(LivePackets.Status, status, 40);
                p.Right(LivePackets.Sound, Bytes(1), 1);
            });
            Assert.That(pairs.Differences, Is.EqualTo(1));
            Assert.That(pairs.FirstDifference, Does.Contain("csharp sent a packet more (sound"));
        }

        /// <summary>The twin's mutation, in dotnet: two C# producers paired on one session, the second given one tick more; the pairing must part them.</summary>
        [Test, Timeout(600000)]
        public void ThePairingPartsTwoProducersWhenOneTakesATickMore()
        {
            string session = "sengoku-watch-play";
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, session + ".json")), session + ".json");
            IReadOnlyList<DataNode> ticks = file["ticks"].Items;
            foreach (int extraAt in new[] { -1, 100 })
            {
                var pairs = new LivePacketPairs("left", "right");
                var left = new LiveHost(HostData.Value, () => 0, pairs.Left);
                var right = new LiveHost(HostData.Value, () => 0, pairs.Right);
                pairs.Settle("the hello");
                byte[] start = StartJson(file["start"]);
                left.Receive(LivePackets.Start, start, start.Length);
                right.Receive(LivePackets.Start, start, start.Length);
                pairs.Settle("the start");
                for (int i = 0; i < ticks.Count; i++)
                {
                    byte[] tick = TickPayload(ticks[i]);
                    left.Receive(LivePackets.Tick, tick, tick.Length);
                    right.Receive(LivePackets.Tick, tick, tick.Length);
                    if (i == extraAt) right.Receive(LivePackets.Tick, tick, tick.Length);
                    pairs.Settle("tick " + i);
                }
                left.Receive(LivePackets.Stop, new byte[0], 0);
                right.Receive(LivePackets.Stop, new byte[0], 0);
                pairs.Settle("the stop");
                if (extraAt < 0)
                {
                    Assert.That(pairs.Differences, Is.EqualTo(0), session + ": one input, two C# producers: " + pairs.FirstDifference);
                    Assert.That(pairs.StatusesCompared, Is.EqualTo(ticks.Count + 1));
                    foreach (byte kind in new[] { LivePackets.Frame, LivePackets.Events, LivePackets.Status, LivePackets.Player, LivePackets.Sound, LivePackets.Recording })
                        Assert.That(pairs.ComparedOf(kind), Is.GreaterThan(0), "packets of kind " + LivePackets.Name(kind) + " compared");
                }
                else
                {
                    Assert.That(pairs.Differences, Is.GreaterThan(0), session + ": a tick more to one producer must part them");
                    Assert.That(pairs.FirstDifference, Does.StartWith("tick " + extraAt + ":"), "named at the tick it was given");
                }
            }
        }

        // (the start as livepackets.mjs sends it: `{ ...file.start, hashEvery: 1 }`)
        private static byte[] StartJson(DataNode start)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in start.Members) // js-for-of
                if (member.Key != "hashEvery") parts.Add(JsJson.Quoted(member.Key) + ":" + HostRecorder.Json(member.Value));
            parts.Add("\"hashEvery\":1");
            return Encoding.UTF8.GetBytes("{" + string.Join(",", parts) + "}");
        }

        // (protocol.mjs tickPacket: dt, speed 1, realNow, flags 0, the JSON if any)
        private static byte[] TickPayload(DataNode tick)
        {
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes(tick["dt"].Number()));
            bytes.AddRange(BitConverter.GetBytes(1.0));
            bytes.AddRange(BitConverter.GetBytes(tick["realNow"].Number()));
            bytes.Add(0);
            if (tick.Has("json") && !tick["json"].IsNull) bytes.AddRange(Encoding.UTF8.GetBytes(HostRecorder.Json(tick["json"])));
            return bytes.ToArray();
        }
    }
}
