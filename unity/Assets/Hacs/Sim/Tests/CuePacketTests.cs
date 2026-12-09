using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Game.Frames;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice CUES (PLAN-b1 1.1: bytes): the live sidecar's sound packet (0x8d, unity/Tools~/audio/livesound.mjs) made in C# (Game/Frames/HrplCues.cs)
    /// over each session of the played corpus, replayed from C#'s own world 0 (SessionRecording, as SessionReplayTests replays it), against the
    /// packets the sidecar's own producer makes over the JS's replay of the same recording (Tools~/golden/cuepackets.mjs: Probes~/cues/<session>.jsonl.gz,
    /// a line a step). A packet a step, as a sidecar tick of one step makes it: the ear set before the step (the default one on the world as made,
    /// never moved: a session's ticks carry none), the think and the step, the bout judged (BattleEnd.JudgeBattle, as livesim.mjs judges after a tick),
    /// then the packet. Byte for byte, no tolerance: every step's packet, the first that differs named with both texts at the first byte apart.
    /// </summary>
    public class CuePacketTests
    {
        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "cues");

        /// <summary>The sessions the fixture holds (its index.json), in its order.</summary>
        private static IEnumerable<string> Sessions()
        {
            string index = Path.Combine(Dir, "index.json");
            if (!File.Exists(index)) return Enumerable.Empty<string>();
            return Data.Parse(File.ReadAllText(index), "index.json")["sessions"].Items.Select(s => s["name"].Text()).ToList();
        }

        [Test]
        public void TheFixtureHoldsEverySessionOfTheCorpus()
        {
            Assert.That(Sessions().ToList(), Is.EqualTo(SessionRecording.Sessions().ToList()), "the cue fixture's sessions (" + Dir + ") are the committed corpus's: run node unity/Tools~/golden/cuepackets.mjs");
            Assert.That(Sessions().Count(), Is.GreaterThanOrEqualTo(10), "the session corpus");
        }

        [TestCaseSource(nameof(Sessions))]
        public void TheCuePacketsAreTheSidecarsAtEveryStep(string name)
        {
            string[] expected = Lines(name);
            DataNode file = SessionRecording.Read(name);
            int steps = file["expect"]["steps"].Int();
            Assert.That(expected.Length, Is.EqualTo(steps), name + ": the fixture's packets, one a step");
            var clock = Stopwatch.StartNew();
            var cues = new HrplCues();
            CueFeed feed = null;
            int equal = 0;
            int firstAt = 0;
            string first = null;
            string half = "the world as made";
            try
            {
                int replayed = SessionRecording.Replay(file,
                    world =>
                    {
                        feed = new CueFeed(world);
                        cues.Ear(feed, null);
                    },
                    (world, step) =>
                    {
                        half = "step " + step + " of " + steps;
                        cues.Ear(feed, null);
                    },
                    (world, step) =>
                    {
                        if (world.Stage == null) BattleEnd.JudgeBattle(SessionRecording.Ai, world);
                        string got = cues.Packet(feed);
                        if (step <= expected.Length && got == expected[step - 1]) equal += 1;
                        else if (first == null)
                        {
                            firstAt = step;
                            first = step <= expected.Length ? Apart(got, expected[step - 1]) : "a packet past the fixture's last: " + got;
                        }
                    });
                Assert.That(replayed, Is.EqualTo(steps), name + ": the recording's steps");
            }
            catch (NotPortedException e)
            {
                Assert.Fail(name + ": stopped at " + half + ": " + e.Message + " @ " + OrcRunner.SiteOf(e) + Took(clock));
            }
            TestContext.Progress.WriteLine("cues " + name + ": " + equal + " of " + steps + " packets byte-equal" + (first != null ? "; the first apart at step " + firstAt : "") + Took(clock));
            if (first != null) Assert.Fail(name + ": " + equal + " of " + steps + " packets byte-equal; the first apart is step " + firstAt + ": " + first);
        }

        /// <summary>
        /// livesound.mjs:44 (feed.mjs:75 soundReader): a reader that meets a bout first starts at what the bout has logged, so a sidecar joining a
        /// bout sends none of its past. No session logs a sound in its first step, so the per-step comparison above cannot see where the reader
        /// starts (a reader started at 0 passes it): a second reader made at the corpus's first step with sounds pins it. Its first packet holds
        /// no event though the sidecar's packet of that step holds some; its next is the sidecar's own, byte for byte.
        /// </summary>
        [Test]
        public void AReaderMeetingABoutStartsAtWhatTheBoutHasLogged()
        {
            string name = Sessions().FirstOrDefault();
            Assert.That(name, Is.Not.Null, "no cue fixture in " + Dir);
            string[] expected = Lines(name);
            int late = Array.FindIndex(expected, 1, packet => !packet.Contains("\"events\":[]")) + 1;
            Assert.That(late, Is.GreaterThan(1), name + ": a step past the first whose packet holds a sound");
            HrplCues reader = null;
            CueFeed feed = null;
            string joined = null, next = null;
            SessionRecording.Replay(SessionRecording.Read(name),
                world =>
                {
                    feed = new CueFeed(world);
                    new HrplCues().Ear(feed, null);
                },
                (world, step) => { },
                (world, step) =>
                {
                    if (world.Stage == null) BattleEnd.JudgeBattle(SessionRecording.Ai, world);
                    if (step == late) { reader = new HrplCues(); joined = reader.Packet(feed); }
                    else if (step == late + 1) next = reader.Packet(feed);
                });
            Assert.That(joined, Does.Contain("\"events\":[]"), name + ": the joining reader's first packet (step " + late + "), the sidecar's holding " + expected[late - 1]);
            Assert.That(next, Is.EqualTo(expected[late]), name + ": the joining reader's second packet (step " + (late + 1) + ")");
        }

        /// <summary>The fixture's packets of a session: its file's lines (a packet a step).</summary>
        private static string[] Lines(string name)
        {
            using (FileStream raw = File.OpenRead(Path.Combine(Dir, name + ".jsonl.gz")))
            using (var gz = new GZipStream(raw, CompressionMode.Decompress))
            using (var reader = new StreamReader(gz, new UTF8Encoding(false)))
            {
                string text = reader.ReadToEnd();
                if (!text.EndsWith("\n", StringComparison.Ordinal)) throw new FormatException(name + ".jsonl.gz: no newline after its last packet");
                return text.Substring(0, text.Length - 1).Split('\n');
            }
        }

        /// <summary>Both texts from a little before their first character apart.</summary>
        private static string Apart(string got, string expected)
        {
            int at = 0;
            while (at < got.Length && at < expected.Length && got[at] == expected[at]) at += 1;
            int from = Math.Max(0, at - 160);
            string Cut(string text) => text.Substring(Math.Min(from, text.Length), Math.Min(text.Length - Math.Min(from, text.Length), 400));
            return "at character " + at + "\n  C#: ..." + Cut(got) + "\n  JS: ..." + Cut(expected);
        }

        private static string Took(Stopwatch clock) => " (" + clock.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s)";
    }
}
