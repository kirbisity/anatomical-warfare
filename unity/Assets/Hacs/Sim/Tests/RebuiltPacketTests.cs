using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// HRPL v14's REBUILT packet, the writer's side: a man the tutorial makes over (armour put on, the knight swapped in, the bow handed over) is
    /// said to the stream once, as his header block made again and the frame it applies from, before that frame; a stream with no remake sends none,
    /// and below v14 (the page's 12 and K-ERA's 13) no packet is ever sent, whatever is remade.
    /// </summary>
    [NonParallelizable]
    public class RebuiltPacketTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));
        private static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        private struct Sent
        {
            public byte Kind;
            public byte[] Payload;
        }

        private sealed class Run
        {
            public readonly LiveHost Host;
            public readonly List<Sent> Packets = new List<Sent>();
            private double _clock;

            public Run(int version)
            {
                Host = new LiveHost(HostData.Value, () => 0, (kind, payload, length) =>
                {
                    var copy = new byte[length];
                    Array.Copy(payload, copy, length);
                    Packets.Add(new Sent { Kind = kind, Payload = copy });
                }, version);
                byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"tutorial\",\"key\":\"yard\"},\"seed\":1,\"playAs\":0}");
                Host.Receive(LivePackets.Start, start, start.Length);
            }

            public void Tick(double dt = 0.02)
            {
                var w = new HrplWriter(64);
                w.F64(dt);
                w.F64(1);
                w.F64(_clock += dt);
                w.U8(0);
                w.Bytes(Encoding.UTF8.GetBytes("{\"view\":{\"eye\":[-5,0],\"at\":[-1,0],\"half\":0.6}}"));
                byte[] payload = w.Done();
                Host.Receive(LivePackets.Tick, payload, payload.Length);
            }

            public int Count(byte kind)
            {
                int n = 0;
                foreach (Sent p in Packets) if (p.Kind == kind) n++;
                return n;
            }
        }

        private static TutorialLink Link => HostData.Value.Tutorial;

        [TearDown]
        public void Clear() => Link.Publish(null);

        private static void SkipTo(Run run, string key)
        {
            for (int i = 0; i < TutorialSteps.All.Count && Link.Current.Key != key; i++)
            {
                Link.RequestSkip();
                run.Tick();
            }
            Assert.That(Link.Current.Key, Is.EqualTo(key));
        }

        [Test]
        public void NoRemake_NoRebuiltPacket_AndTheStreamIsV13sBytes()
        {
            var v14 = new Run(HrplRebuilt.Version);
            var v13 = new Run(HrplEra.Version);
            for (int i = 0; i < 20; i++) { v14.Tick(); v13.Tick(); }
            Assert.That(v14.Count(LivePackets.Rebuilt), Is.EqualTo(0));
            Assert.That(v14.Packets.Count, Is.EqualTo(v13.Packets.Count));
            for (int i = 0; i < v13.Packets.Count; i++)
            {
                Assert.That(v14.Packets[i].Kind, Is.EqualTo(v13.Packets[i].Kind), "packet " + i);
                byte kind = v13.Packets[i].Kind;
                if (kind == LivePackets.Hello || kind == LivePackets.Status || kind == LivePackets.Header) continue; // (the version; the measured numbers; the version word)
                Assert.That(v14.Packets[i].Payload, Is.EqualTo(v13.Packets[i].Payload), "packet " + i + " (" + LivePackets.Name(kind) + ")");
            }
            // the header differs in the one thing: its version word (after "HRPL", behind the u32 tablesAt of the packet)
            byte[] h14 = v14.Packets.Find(p => p.Kind == LivePackets.Header).Payload;
            byte[] h13 = v13.Packets.Find(p => p.Kind == LivePackets.Header).Payload;
            Assert.That(BitConverter.ToUInt16(h14, 8), Is.EqualTo(14));
            Assert.That(BitConverter.ToUInt16(h13, 8), Is.EqualTo(13));
            h14[8] = 13;
            Assert.That(h14, Is.EqualTo(h13), "the rest of the header is v13's");
        }

        [Test]
        public void ThePutOnOfTheArmour_IsARebuiltRecordOfTheTraineeWithTheNewKit_BeforeTheFrameItAppliesFrom()
        {
            var run = new Run(HrplRebuilt.Version);
            SkipTo(run, "armour");
            Assert.That(run.Count(LivePackets.Rebuilt), Is.EqualTo(0), "the armour is not on yet");
            int mark = run.Packets.Count;
            SkipTo(run, "deflect");
            run.Tick(); // (the remake is the card's, after the tick's steps: the next frame is the first with the new man)
            Assert.That(YardStage.IsArmoured(run.Host.World.Fighters[0]), Is.True);
            var rebuilt = new List<int>();
            for (int i = mark; i < run.Packets.Count; i++) if (run.Packets[i].Kind == LivePackets.Rebuilt) rebuilt.Add(i);
            Assert.That(rebuilt.Count, Is.GreaterThanOrEqualTo(2), "the trainee's harness and the knight's swap");
            byte[] header = run.Packets.Find(p => p.Kind == LivePackets.Header).Payload;
            var seen = new HashSet<string>();
            bool trainee = false, knight = false;
            foreach (int at in rebuilt)
            {
                byte[] payload = run.Packets[at].Payload;
                int frame = (int)BitConverter.ToUInt32(payload, 0), who = BitConverter.ToUInt16(payload, 4);
                Assert.That(seen.Add(frame + ":" + who), Is.True, "a man twice in one frame");
                // it applies from the very next frame packet
                int next = -1;
                for (int i = at + 1; i < run.Packets.Count && next < 0; i++) if (run.Packets[i].Kind == LivePackets.Frame) next = i;
                Assert.That(next, Is.GreaterThan(at));
                Assert.That((int)BitConverter.ToUInt32(run.Packets[next].Payload, 0), Is.EqualTo(frame));
                // his block, as the header writes a man's: name, style, ...
                int nameLength = payload[6];
                int styleAt = 7 + nameLength;
                string style = Encoding.UTF8.GetString(payload, styleAt + 1, payload[styleAt]);
                // the header's block of the same man: his name's bytes, then the style he began with
                int inHeader = IndexOf(header, payload, 6, 1 + nameLength);
                Assert.That(inHeader, Is.GreaterThan(0), "his name is in the header");
                // (the same layout as the header's: the harness, or the knight, is what differs)
                int length = Math.Min(payload.Length - 6, header.Length - inHeader);
                var was = new byte[length];
                Array.Copy(header, inHeader, was, 0, length);
                var now = new byte[length];
                Array.Copy(payload, 6, now, 0, length);
                Assert.That(now, Is.Not.EqualTo(was), "the record changed");
                if (who == 0) { trainee = true; Assert.That(style, Is.EqualTo("katana")); }
                if (who == 1) { knight = true; Assert.That(style, Is.EqualTo("longsword")); }
            }
            Assert.That(trainee, Is.True);
            Assert.That(knight, Is.True);
        }

        [Test]
        public void BelowV14_ARemakeSendsNothing()
        {
            foreach (int version in new[] { 12, HrplEra.Version })
            {
                var run = new Run(version);
                SkipTo(run, "deflect");
                run.Tick(); // (the remake is the card's, after the tick's steps: the next frame is the first with the new man)
                Assert.That(YardStage.IsArmoured(run.Host.World.Fighters[0]), Is.True);
                Assert.That(run.Count(LivePackets.Rebuilt), Is.EqualTo(0), "HRPL " + version);
            }
        }

        private static int IndexOf(byte[] whole, byte[] part, int from, int count)
        {
            for (int at = 0; at + count <= whole.Length; at++)
            {
                int k = 0;
                while (k < count && whole[at + k] == part[from + k]) k++;
                if (k == count) return at;
            }
            return -1;
        }
    }
}
