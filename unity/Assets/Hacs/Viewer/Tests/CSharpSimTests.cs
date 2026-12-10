using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice B4b: the C# producer (<see cref="CSharpSim"/>) on a worker thread of its own, with a warm-up before its first bout. Both claims are
    /// proven on the producer the game plays, in Unity's Mono:
    /// <list type="bullet">
    /// <item>The warm-up leaves the real bout as it was. A recorded session (Tools~/live/sessions) fought after a warm-up and with none gives the
    /// same packets, every one of them (LivePackets.Comparable: the status' measured numbers aside), and the same recording, character for
    /// character, which is D41's by-value rule and more. Its steps and last hash are the JS's (the session's `expect`).</item>
    /// <item>The worker hands the frame thread finished answers only. Every Pump applies whole answers: each start's and tick's ends with its
    /// status, and one tick in flight gives one status a Pump. Each answer is applied on the frame thread, and no packet once applied is written
    /// again. The frame thread polls while the worker steps, and nothing of the sim (LiveHost, SimHost, World, Fighter) is reachable through
    /// the producer.</item>
    /// <item>A bout started with the bout before's tick still in flight keeps its session (the input as sent, what each status said) its own.</item>
    /// </list>
    /// </summary>
    public class CSharpSimTests
    {
        private static string Dir => Path.Combine(Application.dataPath, "..", "Tools~", "live", "sessions");
        private const int WaitMs = 15000;

        // (the start as Tools~/golden/livepackets.mjs sends it: `{ ...file.start, hashEvery: 1 }`)
        private static string StartJson(DataNode start)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in start.Members)
                if (member.Key != "hashEvery") parts.Add(JsJson.Quoted(member.Key) + ":" + HostRecorder.Json(member.Value));
            parts.Add("\"hashEvery\":1");
            return "{" + string.Join(",", parts) + "}";
        }

        private sealed class Fought
        {
            public readonly List<byte[]> Packets = new List<byte[]>();
            public readonly List<byte> Kinds = new List<byte>();
            public string Recording, LastHash;
            public int Steps;
            public LiveWarmUp WarmUp;
            public double WarmUpMs;
        }

        /// <summary>A recorded session given to a C# producer (clock-free) as the twin gives it, every answer waited for; each packet as applied, kept.</summary>
        private static Fought Fight(DataNode file, string name, int warmUpSteps)
        {
            var fought = new Fought();
            using var sim = new CSharpSim(clockFree: true, warmUpSteps: warmUpSteps);
            sim.Tap = (kind, payload, length) =>
            {
                if (kind == LivePackets.Hello) return;
                fought.Kinds.Add(kind);
                fought.Packets.Add(LivePackets.Comparable(kind, payload, length));
            };
            Assert.IsTrue(sim.WaitHello(WaitMs), name + ": the hello: " + sim.Failure);
            sim.StartBout(StartJson(file["start"]));
            Assert.IsTrue(sim.WaitStatus(WaitMs), name + ": the start's answer: " + sim.Failure);
            foreach (DataNode tick in file["ticks"].Items)
            {
                string json = tick.Has("json") && !tick["json"].IsNull ? HostRecorder.Json(tick["json"]) : null;
                Assert.IsTrue(sim.Tick(tick["dt"].Number(), 1, tick["realNow"].Number(), 0, json), name + ": a tick sent: " + sim.Failure);
                Assert.IsTrue(sim.WaitStatus(WaitMs), name + ": a tick's answer: " + sim.Failure);
                fought.Steps += sim.Frames.Status.Steps;
            }
            fought.LastHash = sim.Frames.Status.HashText;
            sim.StopBout();
            fought.Recording = sim.WaitRecording(WaitMs);
            Assert.IsNull(sim.Failure, name + ": " + sim.Failure);
            fought.WarmUp = sim.WarmedUp;
            fought.WarmUpMs = sim.WarmUpMs;
            return fought;
        }

        [TestCase("sengoku-execute"), TestCase("colosseum-retiarius"), Timeout(900000)]
        public void The_warm_up_leaves_the_real_bout_as_it_was(string name)
        {
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, name + ".json")), name);
            Fought cold = Fight(file, name, 0);
            Fought warm = Fight(file, name, LiveHost.WarmUpSteps);
            Assert.IsNull(cold.WarmUp, name + ": no warm-up asked, none made");
            Assert.IsNotNull(warm.WarmUp, name + ": the warm-up made");
            Assert.IsNull(warm.WarmUp.Error, name + ": the throwaway bout's start");
            Assert.Greater(warm.WarmUp.Steps, 0, name + ": the throwaway bout stepped");
            Assert.Greater(warm.WarmUp.Packets, 0, name + ": the throwaway bout made packets (dropped)");

            // (every packet of the real bout, in order: the start's ready, header, tables, frames, events, wounds, feel, look, sound, banner, player, status)
            Assert.AreEqual(cold.Packets.Count, warm.Packets.Count, name + ": packets after a warm-up and with none");
            for (int i = 0; i < cold.Packets.Count; i++)
            {
                Assert.AreEqual(cold.Kinds[i], warm.Kinds[i], name + ": packet " + i + "'s kind");
                CollectionAssert.AreEqual(cold.Packets[i], warm.Packets[i], name + ": packet " + i + " (" + LivePackets.Name(cold.Kinds[i]) + ")");
            }
            Assert.IsNotNull(warm.Recording, name + ": the recording");
            Assert.AreEqual(cold.Recording, warm.Recording, name + ": the recording after a warm-up and with none");
            // (and both are the JS's: the session's steps and its last hash, as the sidecar recorded them)
            Assert.AreEqual(file["expect"]["steps"].Int(), warm.Steps, name + ": steps");
            Assert.AreEqual(file["expect"]["hash"].Text(), warm.LastHash, name + ": the world's hash at the end");
            Debug.Log($"[b4b] {name}: a warm-up of {warm.WarmUp.Steps} steps ({warm.WarmUp.Ticks} ticks, {warm.WarmUpMs:F1} ms{(warm.WarmUp.Stopped ? ", stopped at its time" : "")}, "
                + $"{warm.WarmUp.Packets} packets dropped) leaves the bout as it was: {warm.Packets.Count} packets equal, the recording equal ({warm.Recording.Length} characters), "
                + $"{warm.Steps} steps, last hash {warm.LastHash} (the JS's)");
        }

        [Test, Timeout(900000)]
        public void The_worker_hands_the_frame_thread_only_finished_answers()
        {
            int frameThread = Thread.CurrentThread.ManagedThreadId;
            // (nothing of the sim is reachable through the producer: the frame thread can read only the packets it is handed)
            Type[] sim = { typeof(LiveHost), typeof(SimHost), typeof(Hacs.Sim.Engine.World), typeof(Hacs.Sim.Engine.Fighter) };
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var reaching = typeof(CSharpSim).GetFields(all).Where(f => sim.Contains(f.FieldType)).Select(f => f.Name)
                .Concat(typeof(CSharpSim).GetProperties(all).Where(p => sim.Contains(p.PropertyType)).Select(p => p.Name)).ToList();
            Assert.IsEmpty(reaching, "a field or property of the producer holding the sim");

            using var producer = new CSharpSim(clockFree: true, warmUpSteps: 0);
            Assert.AreNotEqual(frameThread, producer.WorkerThreadId, "the sim on a thread of its own");
            var applied = new List<(byte Kind, byte[] Payload, byte[] Copy)>();
            var thisPump = new List<byte>();
            int offThread = 0;
            producer.Tap = (kind, payload, length) =>
            {
                if (Thread.CurrentThread.ManagedThreadId != frameThread) offThread++;
                var copy = new byte[length];
                Buffer.BlockCopy(payload, 0, copy, 0, length);
                applied.Add((kind, payload, copy));
                thisPump.Add(kind);
            };
            Assert.IsTrue(producer.WaitHello(WaitMs), "the hello: " + producer.Failure);
            producer.StartBout("{\"fight\":\"duel-sengoku\",\"hashEvery\":1}");
            Assert.IsTrue(producer.WaitStatus(WaitMs), "the start's answer: " + producer.Failure);

            // (the page's beat, a sixtieth of a second a tick, to the banner and a second past it; while a tick is in flight the frame thread pumps
            // as fast as it can, so a packet handed before its answer is whole would be applied alone)
            int ticks = 0, after = -1, pumpsInFlight = 0, partial = 0, twoStatuses = 0;
            string firstPartial = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (after < 60)
            {
                Assert.IsTrue(producer.Tick(1.0 / 60, 1, ticks / 60.0), "a tick sent: " + producer.Failure);
                while (producer.InFlight)
                {
                    Assert.Less(watch.ElapsedMilliseconds, 600000, "the duel in ten minutes");
                    Assert.IsNull(producer.Failure, producer.Failure);
                    thisPump.Clear();
                    producer.Pump();
                    pumpsInFlight++;
                    if (thisPump.Count == 0) continue;
                    int statuses = thisPump.Count(k => k == LivePackets.Status);
                    if (statuses > 1) twoStatuses++;
                    if (thisPump[thisPump.Count - 1] != LivePackets.Status)
                    {
                        partial++;
                        firstPartial ??= "tick " + ticks + ": a pump applied " + string.Join(" ", thisPump.Select(LivePackets.Name)) + " and no status after them";
                    }
                }
                ticks++;
                if (after >= 0) after++;
                else if (producer.Frames.Banner != null) after = 0;
                Assert.Less(ticks, 6000, "no verdict in 100 s of the fight");
            }
            producer.StopBout();
            Assert.IsNotNull(producer.WaitRecording(WaitMs), "the stop's recording");
            Assert.IsNull(producer.Failure, producer.Failure);

            Assert.AreEqual(0, partial, "answers applied in part: " + firstPartial);
            Assert.AreEqual(0, twoStatuses, "a pump with two statuses (one tick in flight)");
            Assert.AreEqual(0, offThread, "packets applied off the frame thread");
            Assert.Greater(pumpsInFlight, ticks, "the frame thread polled while the worker stepped");
            int changed = applied.Count(a => !a.Payload.SequenceEqual(a.Copy));
            Assert.AreEqual(0, changed, "packets written after they were applied");
            Assert.That(applied.Select(a => a.Kind).Distinct().Count(), Is.GreaterThanOrEqualTo(8), "the duel's packet kinds (frames, events, wounds, feel, look, sound, banner, player, status...)");
            Debug.Log($"[b4b] the worker's hand-off on duel-sengoku to its banner: {ticks} ticks, {applied.Count} packets of {applied.Select(a => a.Kind).Distinct().Count()} kinds applied "
                + $"on the frame thread in whole answers ({pumpsInFlight} pumps while a tick was in flight, none partial, none off the frame thread, none written after), "
                + $"banner '{producer.Frames.Banner.text}', last hash {producer.Frames.Status.HashText}");
        }

        // (each tick's steps, cut and hash as the session says them, for replay-ticks.mjs)
        private static List<string> SessionRows(string session) =>
            System.Text.RegularExpressions.Regex.Matches(session, "\"steps\":[0-9]+,\"cut\":(true|false),\"hash\":(null|\"[0-9a-f]+\")")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToList();

        private static void TickWaited(CSharpSim sim, int i, string what)
        {
            Assert.IsTrue(sim.Tick(1.0 / 60, 1, i / 60.0), what + ": tick " + i + " sent: " + sim.Failure);
            Assert.IsTrue(sim.WaitStatus(WaitMs), what + ": tick " + i + "'s answer: " + sim.Failure);
        }

        /// <summary>A bout started while the bout before still has a tick in flight (the HUD's Again, the R key: the frame thread no longer waits for
        /// a tick's answer) keeps its session its own. The late status of the bout before is applied, as the sidecar's is, but not counted to the new
        /// bout's ticks: their steps, cuts and hashes are a fresh producer's for the same input.</summary>
        [Test, Timeout(900000)]
        public void A_bout_started_with_a_tick_in_flight_keeps_its_session_its_own()
        {
            const string before = "{\"fight\":\"duel-sengoku\",\"seed\":7}", next = "{\"fight\":\"duel-sengoku\",\"seed\":8}";
            const int ticks = 90;
            using var again = new CSharpSim(clockFree: true, warmUpSteps: 0);
            Assert.IsTrue(again.WaitHello(WaitMs), "the hello: " + again.Failure);
            again.StartBout(before);
            Assert.IsTrue(again.WaitStatus(WaitMs), "the start's answer: " + again.Failure);
            for (int i = 0; i < 30; i++) TickWaited(again, i, "the bout before");
            Assert.IsTrue(again.Tick(1.0 / 60, 1, 30 / 60.0), "the tick left in flight: " + again.Failure);
            // (not pumped since: answered by the worker or not, its status is applied after the new start is given)
            Assert.IsTrue(again.InFlight, "the bout before's tick in flight at the new start");
            again.StartBout(next);
            Assert.IsTrue(again.WaitStatus(WaitMs), "the late tick's and the new start's answers: " + again.Failure);
            for (int i = 0; i < ticks; i++) TickWaited(again, i, "the new bout");

            using var fresh = new CSharpSim(clockFree: true, warmUpSteps: 0);
            Assert.IsTrue(fresh.WaitHello(WaitMs), "the fresh hello: " + fresh.Failure);
            fresh.StartBout(next);
            Assert.IsTrue(fresh.WaitStatus(WaitMs), "the fresh start's answer: " + fresh.Failure);
            for (int i = 0; i < ticks; i++) TickWaited(fresh, i, "the fresh bout");

            List<string> got = SessionRows(again.SessionJson()), want = SessionRows(fresh.SessionJson());
            Assert.AreEqual(ticks, want.Count, "the fresh session's ticks");
            Assert.IsFalse(want.Any(r => r.EndsWith("null")), "the fresh session's hashes");
            Assert.AreEqual(ticks, got.Count, "the new bout's session: its own ticks only");
            for (int i = 0; i < ticks; i++) Assert.AreEqual(want[i], got[i], "the new bout's session, tick " + i);
            StringAssert.StartsWith("{\"start\":" + next + ",", again.SessionJson(), "the new bout's start");
            Assert.IsNull(again.Failure, again.Failure);
            Debug.Log($"[b4b] a bout started with the bout before's tick in flight: its {got.Count} ticks' steps, cuts and hashes are a fresh producer's (last {got[ticks - 1]})");
        }
    }
}
