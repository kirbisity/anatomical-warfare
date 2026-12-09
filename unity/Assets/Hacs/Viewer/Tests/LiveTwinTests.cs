using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice B4, the swap, in the editor: the C# producer (<see cref="CSharpSim"/>: Core/Game/Host LiveHost in this process) against the sidecar
    /// (<see cref="LiveSim"/>, node) under the debug toggle (<see cref="LiveTwin"/>: one input stream to both, clock-free, in lockstep, every packet
    /// compared by LivePackets.Comparable). On every recorded session (Tools~/live/sessions: its start with `hashEvery: 1`, its ticks, the stop),
    /// and on both flagship duels watched to their verdicts: no packet apart, so the frames are byte-equal and worldHash is equal at every step
    /// (each status, each recording's hashes). Then the C# alone plays a duel to its banner with no sidecar running.
    /// </summary>
    public class LiveTwinTests
    {
        private static string Dir => Path.Combine(Application.dataPath, "..", "Tools~", "live", "sessions");
        private static string Log => Path.Combine(Path.GetTempPath(), "hacs-livetwin-test.log");

        /// <summary>This process' peak memory (Unity, with the C# sim in its heap) and the sidecar's last RSS, for the sitting's record.</summary>
        private static string Memory(LiveTwin twin) =>
            "editor peak working set " + (System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 / 1048576) + " MB, managed heap " + (GC.GetTotalMemory(false) / 1048576)
            + " MB, the sidecar's RSS " + (twin?.Node.Frames?.Status?.Rss ?? 0).ToString("F0") + " MB";

        private static readonly byte[] Kinds = { LivePackets.Frame, LivePackets.Events, LivePackets.Status, LivePackets.Player, LivePackets.Sound, LivePackets.Recording };

        private static void NeedNode()
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
        }

        // (the start as Tools~/golden/livepackets.mjs sends it: `{ ...file.start, hashEvery: 1 }`)
        private static string StartJson(DataNode start)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in start.Members)
                if (member.Key != "hashEvery") parts.Add(JsJson.Quoted(member.Key) + ":" + HostRecorder.Json(member.Value));
            parts.Add("\"hashEvery\":1");
            return "{" + string.Join(",", parts) + "}";
        }

        [Test, Timeout(1800000)]
        public void Both_producers_answer_every_session_alike()
        {
            NeedNode();
            int sessions = 0, steps = 0, packets = 0, statuses = 0;
            var kinds = new int[Kinds.Length];
            string memory = null;
            foreach (string path in Directory.GetFiles(Dir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                DataNode file = Data.ParseJson(File.ReadAllText(path), name);
                using var twin = new LiveTwin(Log);
                twin.StartBout(StartJson(file["start"]));
                Assert.IsNull(twin.Failure, name + ": the start");
                int made = 0;
                foreach (DataNode tick in file["ticks"].Items)
                {
                    string json = tick.Has("json") && !tick["json"].IsNull ? HostRecorder.Json(tick["json"]) : null;
                    Assert.IsTrue(twin.Tick(tick["dt"].Number(), 1, tick["realNow"].Number(), 0, json), name + ": a tick sent: " + twin.Failure);
                    made += twin.Frames.Status.Steps;
                }
                twin.StopBout();
                string recording = twin.WaitRecording(15000);
                Assert.IsNull(twin.Failure, name + ": " + twin.Failure);
                Assert.IsNotNull(recording, name + ": the C#'s recording");
                Assert.AreEqual(0, twin.Differences, name + ": the producers part: " + twin.FirstDifference);
                Assert.AreEqual(file["ticks"].Items.Count + 1, twin.StatusesCompared, name + ": a status compared for the start and each tick");
                // (and both at the recorded session's end: its steps, its last hash)
                Assert.AreEqual(file["expect"]["steps"].Int(), made, name + ": steps");
                Assert.AreEqual(file["expect"]["hash"].Text(), twin.Frames.Status.HashText, name + ": the world's hash at the end");
                sessions++;
                steps += made;
                packets += twin.Compared;
                statuses += twin.StatusesCompared;
                for (int k = 0; k < Kinds.Length; k++) kinds[k] += twin.ComparedOf(Kinds[k]);
                memory = Memory(twin);
            }
            Assert.That(sessions, Is.GreaterThanOrEqualTo(13), "the session corpus");
            Assert.That(packets, Is.GreaterThan(40000), "packets compared (the dotnet golden holds 43,037)");
            for (int k = 0; k < Kinds.Length; k++) Assert.That(kinds[k], Is.GreaterThan(0), "packets of kind " + LivePackets.Name(Kinds[k]) + " compared");
            Debug.Log($"[b4] the toggle on {sessions} sessions: {steps} steps, {packets} packets compared ({statuses} statuses, each step's worldHash in the recordings; "
                + string.Join(", ", Kinds.Select((kind, k) => LivePackets.Name(kind) + " " + kinds[k])) + "), none apart; " + memory);
        }

        /// <summary>The twin's own mutation: one producer given a tick more than the other, out of the twin; the twin must part them, at that answer.</summary>
        [Test, Timeout(600000)]
        public void The_twin_parts_the_producers_when_one_takes_a_tick_more()
        {
            NeedNode();
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, "knight-closes.json")), "knight-closes");
            using var twin = new LiveTwin(Log) { Quiet = true };
            twin.StartBout(StartJson(file["start"]));
            IReadOnlyList<DataNode> ticks = file["ticks"].Items;
            for (int i = 0; i < ticks.Count; i++)
            {
                DataNode tick = ticks[i];
                string json = tick.Has("json") && !tick["json"].IsNull ? HostRecorder.Json(tick["json"]) : null;
                Assert.IsTrue(twin.Tick(tick["dt"].Number(), 1, tick["realNow"].Number(), 0, json), "a tick sent: " + twin.Failure);
                if (i != 100) continue;
                Assert.AreEqual(0, twin.Differences, "none apart before the mutation: " + twin.FirstDifference);
                // (the mutation: the C# alone takes this tick again)
                Assert.IsTrue(twin.CSharp.Tick(tick["dt"].Number(), 1, tick["realNow"].Number(), 0, json));
                twin.CSharp.Pump();
            }
            twin.StopBout();
            Assert.Greater(twin.Differences, 0, "a tick more to the C# must part the two");
            StringAssert.StartsWith("answer 102: ", twin.FirstDifference, "named at the next answer (answer 0 is the start, answer k+1 tick k)");
            Debug.Log($"[b4] the twin's mutation (a tick more to the C# at tick 100): {twin.Differences} differences, the first: {twin.FirstDifference}");
        }

        [TestCase("duel-sengoku"), TestCase("duel-colosseum"), Timeout(900000)]
        public void Both_producers_watch_a_flagship_duel_to_its_verdict_alike(string fight)
        {
            NeedNode();
            using var twin = new LiveTwin(Log);
            twin.StartBout("{\"fight\":\"" + fight + "\",\"hashEvery\":1}");
            int ticks = 0, after = -1;
            // (the page's beat, a sixtieth of a second a tick, until the banner and a second past it; no player: the two fight AIs)
            while (after < 60)
            {
                Assert.IsTrue(twin.Tick(1.0 / 60, 1, ticks / 60.0), fight + ": a tick sent: " + twin.Failure);
                ticks++;
                if (after >= 0) after++;
                else if (twin.Frames.Banner != null) after = 0;
                Assert.Less(ticks, 6000, fight + ": no verdict in 100 s of the fight");
            }
            twin.StopBout();
            twin.WaitRecording(15000);
            Assert.IsNull(twin.Failure, fight + ": " + twin.Failure);
            Assert.AreEqual(0, twin.Differences, fight + ": the producers part: " + twin.FirstDifference);
            LiveStatus status = twin.Frames.Status;
            Assert.IsFalse(string.IsNullOrEmpty(twin.Frames.Banner.text), fight + ": the banner's words");
            Debug.Log($"[b4] {fight} watched under the toggle: {ticks} ticks, {status.Frames} frames, {twin.Compared} packets compared, none apart; verdict {status.Winner} ({status.How}), "
                + $"banner '{twin.Frames.Banner.text}', last hash {status.HashText}; {Memory(twin)}");
        }

        [Test, Timeout(900000)]
        public void The_CSharp_plays_a_duel_to_its_banner_with_no_sidecar()
        {
            Assert.AreEqual(0, LiveSim.Running, "no sidecar before");
            int started = LiveSim.Started;
            using var sim = new CSharpSim();
            Assert.IsTrue(sim.WaitHello(1000), "the C#'s hello: " + sim.Failure);
            sim.StartBout("{\"fight\":\"duel-sengoku\"}");
            Assert.IsTrue(sim.WaitStatus(1000), "the start's answer: " + sim.Failure);
            int ticks = 0;
            while (sim.Frames.Banner == null)
            {
                Assert.IsTrue(sim.Tick(1.0 / 60, 1, ticks / 60.0), "a tick sent: " + sim.Failure);
                Assert.IsTrue(sim.WaitStatus(1000), "a tick's answer: " + sim.Failure);
                Assert.AreEqual(0, LiveSim.Running, "no sidecar while it plays");
                ticks++;
                Assert.Less(ticks, 6000, "no verdict in 100 s of the fight");
            }
            Assert.IsNull(sim.Failure);
            Assert.AreEqual("csharp", sim.Producer);
            Assert.AreEqual(-1, sim.Pid, "no process of its own");
            Assert.AreEqual(started, LiveSim.Started, "no sidecar started while the C# played (LiveSim's starts never fall)");
            LiveStatus status = sim.Frames.Status;
            Debug.Log($"[b4] duel-sengoku from the C# alone: {ticks} ticks, {status.Frames} frames, verdict {status.Winner} ({status.How}), banner '{sim.Frames.Banner.text}', hash {status.HashText}; sidecars {LiveSim.Running}");
        }
    }
}
