using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B4a: the sim worker's tick and the pad in C# (Game/Host/) against the sidecar itself. Every recorded session's key log
    /// (Tools~/live/sessions/*.json: start and ticks) goes through SimHost from C#'s own world 0 (FlagshipDuels.Create, as livesim.mjs NAMED makes
    /// the duel) on the golden's recorded clock (Tools~/golden/host.mjs: the clock reads the steps taken times `stepMs`, as host-register.mjs makes
    /// performance.now read in livesim.mjs). What the sim receives must be the JS's at every step (the actions and the orders as applyAction got
    /// them, the command and the orders as stepSim got them, by value: a digest a step of the canonical form host-register.mjs writes), with each
    /// tick's steps and cut and every step's worldHash. No tolerance. The recording's encoding is free (the owner, 2026-12-09); the C#'s keeps the
    /// stream's worldHashes. The pad's constants and the key map's JSON against the source's.
    /// </summary>
    public class HostTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("host");
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static string Dir => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "live", "sessions"));

        private static IEnumerable<TestCaseData> Runs()
        {
            IReadOnlyList<DataNode> runs = Golden["runs"].Items;
            for (int i = 0; i < runs.Count; i++) yield return new TestCaseData(i).SetName("HostRun(" + runs[i]["session"].Text() + " @ " + runs[i]["stepMs"].Number() + " ms)");
        }

        private static void SameBits(double ours, DataNode golden, string what) =>
            Assert.That(BitConverter.DoubleToInt64Bits(ours), Is.EqualTo(SimFiles.Bits(golden)), what + ": " + golden.Text());

        [Test]
        public void TheTicksNumbersAreTheSources()
        {
            DataNode tick = Golden["tick"];
            SameBits(HostSpec.BudgetMs, tick["budgetMs"], "SIM_WORKER.budgetMs");
            Assert.That(HostSpec.MostSteps, Is.EqualTo(tick["mostSteps"].Int()), "SIM_WORKER.mostSteps");
            SameBits(HostSpec.MostOwed, tick["mostOwed"], "SIM_HOST.mostOwed");
            SameBits(SimStep.Step, tick["simStep"], "SIM_STEP");
            Assert.That(HostSpec.RecordingVersion, Is.EqualTo(tick["recordingVersion"].Int()), "SIM_RECORDING_VERSION");
        }

        [Test]
        public void ThePadsConstantsAreTheSources()
        {
            DataNode pad = Golden["pad"];
            SameBits(HostSpec.GuardTap, pad["guardTap"], "TOUCH.guardTap");
            Assert.That(HostSpec.FireOrderKey, Is.EqualTo(pad["fireOrderKey"].Text()), "FIRE_ORDER_KEY");
            Assert.That(HostSpec.FinalChargeKey, Is.EqualTo(pad["finalChargeKey"].Text()), "FINAL_CHARGE_KEY");
            IReadOnlyList<DataNode> orders = pad["commandOrders"].Items;
            Assert.That(HostSpec.CommandOrderCount, Is.EqualTo(orders.Count), "COMMAND_ORDERS' count");
            for (int i = 0; i < orders.Count; i++)
                Assert.That(HostSpec.CommandOrderKind(i) + " " + HostSpec.CommandOrderKey(i), Is.EqualTo(orders[i]["kind"].Text() + " " + orders[i]["key"].Text()), "COMMAND_ORDERS[" + i + "]");
        }

        [Test]
        public void TheKeyMapIsTheSidecarsByteForByte()
        {
            Assert.That(HostPad.KeyMapJson(Play.C, T), Is.EqualTo(Golden["pad"]["keyMap"].Text()), "JSON.stringify(keyMap()) (livesim.mjs's hello)");
        }

        [Test]
        public void EverySessionHasARun()
        {
            var sessions = Directory.GetFiles(Dir, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToList();
            var clockFree = Golden["runs"].Items.Where(r => r["stepMs"].Number() == 0).Select(r => r["session"].Text()).ToList();
            Assert.That(clockFree, Is.EqualTo(sessions), "the golden's clock-free runs and the recorded sessions (node unity/Tools~/golden/host.mjs)");
            Assert.That(Golden["runs"].Items.Count(r => r["stepMs"].Number() > 0 && r["cut"].Int() > 0), Is.GreaterThanOrEqualTo(1), "a run whose clock cuts ticks");
        }

        [Test]
        public void TheCanonicalFormIsTheRegisters()
        {
            // (host-register.mjs canonical: keys sorted by UTF-16 code units, null keys left out, an array's null items kept as null)
            DataNode v = Data.ParseJson("{\"b\":[1,null,0.1],\"a\":null,\"B\":{\"z\":\"x\",\"y\":false},\"_\":-0,\"c\":1e21}", "canonical");
            Assert.That(Canonical(v), Is.EqualTo("{\"B\":{\"y\":false,\"z\":\"x\"},\"_\":0,\"b\":[1,null,0.1],\"c\":1e+21}"));
        }

        [TestCaseSource(nameof(Runs))]
        public void TheKeyLogGivesTheSimWhatTheSidecarGivesIt(int index)
        {
            DataNode run = Golden["runs"].Items[index];
            string session = run["session"].Text();
            double stepMs = run["stepMs"].Number();
            string perTick = run["perTick"].Text();
            string inputs = run["inputs"].Text();
            string hashes = run["hashes"].Text();
            DataNode file = Data.ParseJson(File.ReadAllText(Path.Combine(Dir, session + ".json")), session + ".json");
            DataNode start = file["start"];
            IReadOnlyList<DataNode> ticks = file["ticks"].Items;
            Assert.That(ticks.Count, Is.EqualTo(run["ticks"].Int()), session + ": the key log's ticks");

            // (a flagship duel, NAMED; or a band's setup, B5r: SessionWorlds)
            World world = SessionWorlds.Of(start, T, Ai, ReadData);
            SimHost host = null;
            // (the golden's recorded clock: the steps taken times stepMs, the rest of a tick free)
            Func<double> clock = () => host.Steps * stepMs;
            host = new SimHost(Play.Fresh(), world, clock, "sandbox", start.Has("command") ? start["command"] : null, start.Has("orders") ? start["orders"] : null, run["hashEvery"].Int());
            Assert.That(WorldHash.Of(world), Is.EqualTo(hashes.Substring(0, 8)), session + ": the world as made");
            // (what the sim receives, in host-register.mjs's form: `a` + action + orders at each applyAction, `s` + command + orders at each stepSim)
            var since = new StringBuilder();
            var commands = new List<string>();
            string firstParted = null;
            host.OnAction = json => since.Append('a').Append(Canonical(json)).Append(Canonical(host.Orders.Json()));
            host.OnStep = () =>
            {
                commands.Add(Canonical(HostRecorder.CommandJson(host.Command)));
                since.Append('s').Append(commands[commands.Count - 1]).Append(Canonical(host.Orders.Json()));
                string got = Digest(since.ToString());
                int step = host.Steps; // (0-based: the step about to be taken)
                if (firstParted == null && (step >= inputs.Length / 8 || got != inputs.Substring(step * 8, 8)))
                {
                    string where = Path.Combine(Path.GetTempPath(), "hacs-host-" + session + "-" + stepMs + "-step" + step + ".txt");
                    File.WriteAllText(where, since.ToString());
                    firstParted = "step " + step + " (0-based): the sim received " + got + ", the sidecar's " + (step < inputs.Length / 8 ? inputs.Substring(step * 8, 8) : "none")
                        + "; the C#'s text written to " + where + " (the JS's: HACS_HOST_INPUTS=dump, host-register.mjs)";
                }
                since.Clear();
            };
            for (int i = 0; i < ticks.Count; i++)
            {
                DataNode tick = ticks[i];
                HostTickResult result;
                try
                {
                    result = host.Tick(HostTick.FromJson(tick["dt"].Number(), 1, tick["realNow"].Number(), tick.Has("json") ? tick["json"] : null));
                }
                catch (NotPortedException e)
                {
                    Assert.Fail(session + ": tick " + i + " stopped: " + e.Message + " @ " + OrcRunner.SiteOf(e));
                    return;
                }
                if (firstParted != null) Assert.Fail(session + ": tick " + i + ": " + firstParted);
                char mark = result.Cut ? (char)('A' + result.Steps) : (char)('0' + result.Steps);
                if (mark != perTick[i]) Assert.Fail(session + ": tick " + i + " took '" + mark + "', the sidecar '" + perTick[i] + "' (steps; a letter: cut by the budget)");
                string hash = WorldHash.Of(world);
                string want = hashes.Substring(host.Steps * 8, 8);
                if (hash != want) Assert.Fail(session + ": tick " + i + ", step " + host.Steps + ": worldHash " + hash + ", the sidecar's " + want);
            }
            Assert.That(host.Errors, Is.Empty, session + ": actions that threw");
            Assert.That(host.Steps, Is.EqualTo(run["steps"].Int()), session + ": steps");
            Assert.That(WorldHash.Of(world), Is.EqualTo(run["hash"].Text()), session + ": the last hash");
            // (the C#'s own recording: its stream's worldHashes are the steps')
            DataNode recording = Data.ParseJson(host.RecordingTail(), "the C# recording");
            Assert.That(recording["steps"].Int(), Is.EqualTo(host.Steps), session + ": the recording's steps");
            string recorded = string.Concat(recording["stream"].Items.Where(e => e.Has("h")).Select(e => e["h"].Text()));
            Assert.That(recorded, Is.EqualTo(hashes), session + ": the recording's worldHashes");
            // (and its steps' command changes, laid one over another from newCommand() as a replay lays them, are each step's command)
            var command = new Dictionary<string, DataNode>();
            foreach (KeyValuePair<string, DataNode> member in Data.ParseJson(HostRecorder.CommandJson(SimStep.NewCommand()), "newCommand").Members) command[member.Key] = member.Value;
            int at = 0;
            foreach (DataNode entry in recording["stream"].Items.Where(e => e.Has("s")))
            {
                foreach (KeyValuePair<string, DataNode> member in entry["s"].Members) command[member.Key] = member.Value;
                string rebuilt = Canonical("{" + string.Join(",", command.Select(m => JsJson.Quoted(m.Key) + ":" + HostRecorder.Json(m.Value))) + "}");
                if (rebuilt != commands[at]) Assert.Fail(session + ": step " + at + ": the recording's command " + rebuilt + ", the sim's " + commands[at]);
                at += 1;
            }
            Assert.That(at, Is.EqualTo(host.Steps), session + ": the recording's steps' command changes");
        }

        private static string Digest(string text)
        {
            using (SHA256 hasher = SHA256.Create()) return string.Concat(hasher.ComputeHash(Encoding.UTF8.GetBytes(text)).Take(4).Select(b => b.ToString("x2")));
        }

        private static string Canonical(string json) => Canonical(Data.ParseJson(json, "host"));

        /// <summary>host-register.mjs canonical: an object's keys sorted ordinally, null keys left out, an array's nulls kept, numbers as JSON.stringify writes them.</summary>
        private static string Canonical(DataNode v)
        {
            if (v.IsNull) return null;
            if (v.IsBool) return v.Bool() ? "true" : "false";
            if (v.IsNumber) return double.IsNaN(v.Number()) || double.IsInfinity(v.Number()) ? null : JsJson.NumberText(v.Number());
            if (v.IsString) return JsJson.Quoted(v.Text());
            if (v.IsArray) return "[" + string.Join(",", v.Items.Select(item => Canonical(item) ?? "null")) + "]";
            var parts = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in v.Members.OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                string text = Canonical(member.Value);
                if (text != null) parts.Add(JsJson.Quoted(member.Key) + ":" + text);
            }
            return "{" + string.Join(",", parts) + "}";
        }
    }
}
