using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Orc;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B1b (PARITY D35, level 2): the played-session corpus replayed in C#. Each session (unity/Tools~/live/sessions/*.json, written by
    /// sessions.mjs --write: the flagship duel played by a script of the page's keys, fought by the sidecar with `hashEvery: 1`) holds the sidecar's
    /// recording (sim.js createRecorder: the world as made, then the orders whenever they changed from outside, the actions, and each step's command).
    /// The recording is replayed here from C#'s own world 0 (FlagshipDuels and SimSetup.CreateSim, the place's terrain from the a12-whole fixture's
    /// lie-0.json, as OrcFights.Flagship makes a flagship duel, at the session's seed) through C#'s thinkStep (Game/SimStep.cs) and the step, as
    /// sessions.mjs replaySplit does: worldHash after each think against the file's `expect.thinks`, after each step against `expect.hashes`. No
    /// tolerance. A row that differs names its first step and half; a row that stops at a NotPortedException names it and its step.
    /// </summary>
    public class SessionReplayTests
    {
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static string Dir => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "Tools~", "live", "sessions"));

        private static string Lies => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole");

        /// <summary>The committed sessions (knight-closes.json is LS4's live-check session, not a recording of this corpus).</summary>
        private static IEnumerable<string> Sessions() =>
            Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.json").Select(Path.GetFileNameWithoutExtension).Where(name => name != "knight-closes").OrderBy(name => name, StringComparer.Ordinal) : Enumerable.Empty<string>();

        [Test]
        public void TheCorpusIsThere()
        {
            Assert.That(Sessions().Count(), Is.GreaterThanOrEqualTo(10), "the session corpus in " + Dir + ": run node unity/Tools~/live/sessions.mjs --write");
        }

        [TestCaseSource(nameof(Sessions))]
        public void TheSessionReplayedInCSharpIsTheSidecarsAtEveryStep(string name)
        {
            DataNode file = Data.Parse(File.ReadAllText(Path.Combine(Dir, name + ".json")), name + ".json");
            DataNode start = file["start"];
            DataNode recording = file["recording"];
            IReadOnlyList<DataNode> hashes = file["expect"]["hashes"].Items;
            IReadOnlyList<DataNode> thinks = file["expect"]["thinks"].Items;
            int steps = file["expect"]["steps"].Int();
            Assert.That(hashes.Count, Is.EqualTo(steps + 1), name + ": a hash for the world as made and one a step");
            Assert.That(thinks.Count, Is.EqualTo(steps), name + ": a hash after each think");
            var clock = Stopwatch.StartNew();

            // (a flagship duel; or a band's setup, B5r: SessionWorlds, the content's lie and kit level)
            World world = start.Has("fight") ? Flagship(start["fight"].Text(), start["seed"].Number()) : SessionWorlds.Of(start, T, Ai, ReadData);
            ControlPlay k = Play.Fresh();
            var orders = new ControlOrders();
            SimCommand command = SimStep.NewCommand();
            int step = 0;
            string half = "the world as made";
            string got = WorldHash.Of(world);
            if (got != hashes[0].Text()) Assert.Fail(name + ": the world as made: worldHash expected " + hashes[0].Text() + ", got " + got);
            try
            {
                foreach (DataNode entry in recording["stream"].Items) // js-for-of
                {
                    if (entry.Has("h")) continue;
                    if (entry.Has("o"))
                    {
                        half = "the orders restored before step " + (step + 1);
                        RestoreOrders(orders, entry["o"]);
                    }
                    else if (entry.Has("a"))
                    {
                        half = "an action before step " + (step + 1) + " (" + entry["a"]["kind"].Text() + ")";
                        SimStep.ApplyAction(k, world, ActionOf(entry["a"]), orders);
                    }
                    else if (entry.Has("s"))
                    {
                        PatchCommand(command, entry["s"]);
                        step += 1;
                        half = "step " + step + " of " + steps + ", the think";
                        SimStep.ThinkStep(k, world, command, orders, SimStep.Step);
                        got = WorldHash.Of(world);
                        if (got != thinks[step - 1].Text()) Assert.Fail(name + ": " + half + ": worldHash expected " + thinks[step - 1].Text() + ", got " + got + Took(clock));
                        half = "step " + step + " of " + steps + ", the step";
                        Stepping.Step(world, SimStep.Step);
                        got = WorldHash.Of(world);
                        if (got != hashes[step].Text()) Assert.Fail(name + ": " + half + ": worldHash expected " + hashes[step].Text() + ", got " + got + Took(clock));
                    }
                    else throw new FormatException(name + ": a stream entry of no kind this replay knows");
                }
            }
            catch (NotPortedException e)
            {
                Assert.Fail(name + ": stopped at " + half + ": " + e.Message + " @ " + OrcRunner.SiteOf(e) + Took(clock));
            }
            Assert.That(step, Is.EqualTo(steps), name + ": the recording's steps");
            Assert.That(WorldHash.Of(world), Is.EqualTo(recording["hash"].Text()), name + ": the recording's last hash");
            TestContext.Progress.WriteLine("session " + name + ": " + steps + " steps from C#'s world 0, every hash (think and step) the sidecar's" + Took(clock));
        }

        private static string Took(Stopwatch clock) => " (" + clock.Elapsed.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s)";

        // ---- world 0 ----------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The flagship duel `fight` at `seed` by C#'s own createSim, as OrcFights.Flagship makes it (FlagshipDuels.Named, SimSetup.CreateSim, the
        /// place's floor), the place's terrain handed in from the a12-whole fixture's lie-0.json (env/config.js PLACE_ENV: content the core does not
        /// hold yet, C9m) and no kit level (a side of one man).
        /// </summary>
        private static World Flagship(string fight, double seed)
        {
            DataNode lie = Data.Parse(File.ReadAllText(Path.Combine(Lies, fight, "lie-0.json")), "lie-0.json")["tables"];
            PlaceLie entry = World0Args.LieOf(lie["entry"]);
            string at = lie["place"].Text();
            var roster = new Roster(T, RosterTables.Load(ReadData));
            BoutSetup setup = FlagshipDuels.Named(roster, fight, seed) ?? throw new ArgumentException("FlagshipDuels holds no " + fight);
            var places = new PlaceArenas(ArenaSizeTables.Load(ReadData));
            return SimSetup.CreateSim(setup, places, call =>
            {
                var entries = new List<WorldEntry>();
                for (int i = 0; i < call.Entries.Count; i++) entries.Add(new WorldEntry { Inputs = call.Entries[i].Inputs, Corner = call.Entries[i].Corner });
                if (entries.Count != 2 || call.Formation != null || call.General != null) throw new NotPortedException("createSim's formation, general or a side of more than one man for " + fight);
                return Engine.Sim.CreateWorld(T, entries, new WorldOptions
                {
                    Seed = Js.ToUint32(call.Seed ?? 1),
                    Arena = call.Arena,
                    Rules = call.Rules,
                    Place = call.Place,
                    Climate = call.Climate,
                    KitLevel = inputs => double.NaN,
                    PlaceLie = place => place == at ? entry : throw new InvalidOperationException("createWorld asked the lie of " + place + "; lie-0.json holds " + at),
                });
            });
        }

        // ---- the recording's entries ------------------------------------------------------------------------------------------------------------

        /// <summary>sim.js:423 restoreOrders: the orders made to read as the recorded JSON (a key it lacks is gone: read as absent here).</summary>
        private static void RestoreOrders(ControlOrders o, DataNode from)
        {
            o.Lock = null;
            o.Stick = null;
            o.KeyStick = null;
            o.Guard = false;
            o.Jump = false;
            o.Requests = new List<ControlRequest>();
            o.RunBroken = false;
            o.Winded = false;
            o.RunSteer = null;
            o.Charge = null;
            o.Charged = null;
            o.Spacing = false;
            o.ArtAskedUntil = 0;
            o.Circle = null;
            o.Execute = null;
            o.Actions = null;
            o.Evasions = null;
            o.Holds = null;
            o.StepOut = null;
            o.AutoCharged = null;
            foreach (KeyValuePair<string, DataNode> member in from.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "lock": o.Lock = v.IsNull ? (int?)null : v.Int(); break;
                    case "stick": o.Stick = StickOf(v); break;
                    case "keyStick": o.KeyStick = StickOf(v); break;
                    case "guard": o.Guard = v.Bool(); break;
                    case "jump": o.Jump = v.Bool(); break;
                    case "requests": foreach (DataNode r in v.Items) o.Requests.Add(RequestOf(r)); break; // js-for-of
                    case "runBroken": o.RunBroken = v.Bool(); break;
                    case "winded": o.Winded = v.Bool(); break;
                    case "runSteer": o.RunSteer = RunSteerOf(v); break;
                    case "charge": o.Charge = ChargeOf(v); break;
                    case "charged": o.Charged = ChargeOf(v); break;
                    case "spacing": o.Spacing = v.Bool(); break;
                    case "artAskedUntil": o.ArtAskedUntil = v.Number(); break;
                    case "circle": o.Circle = v.IsNull ? null : new ControlCircle { Target = v["target"].Int(), Radius = v["radius"].Number(), Turn = v["turn"].Number() }; break;
                    case "execute": o.Execute = v.IsNull ? null : new ControlExecute { Target = v["target"].Int(), At = v["at"].Number() }; break;
                    case "actions": o.Actions = v.Items.Select(a => a.Text()).ToList(); break;
                    case "evasions": o.Evasions = v.Items.Select(a => a.Number()).ToList(); break;
                    case "holds": o.Holds = v.Items.Select(Vector).ToList(); break;
                    case "stepOut": o.StepOut = v.IsNull ? (bool?)null : v.Bool(); break;
                    case "autoCharged": o.AutoCharged = v.IsNull ? null : new ControlAutoCharged { At = v["at"].Number(), Target = v["target"].Int() }; break;
                    default: throw new FormatException("orders." + member.Key + ": a key of the recorded orders this replay does not know");
                }
            }
        }

        /// <summary>`orders.charge` / `orders.charged` (control.js:956, :964, riding.js:1062 `late`): a rider's charge, its keys as the recording holds them.</summary>
        private static ControlCharge ChargeOf(DataNode v)
        {
            if (v.IsNull) return null;
            var charge = new ControlCharge();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                DataNode x = member.Value;
                switch (member.Key)
                {
                    case "target": charge.Target = x.Int(); break;
                    case "move": charge.Move = x.IsNull ? null : x.Text(); break;
                    case "zone": charge.Zone = x.IsNull ? null : x.Text(); break;
                    case "reins": charge.Reins = x.Bool(); break;
                    case "phase": charge.Phase = x.IsNull ? null : x.Text(); break;
                    case "struck": charge.Struck = x.Bool(); break;
                    case "struckAt": charge.StruckAt = x.IsNull ? (double?)null : x.Number(); break;
                    case "at": charge.At = x.Number(); break;
                    case "end": charge.End = x.IsNull ? null : x.Text(); break;
                    case "late": charge.Late = x.Bool(); break;
                    default: throw new FormatException("orders.charge." + member.Key + ": a key of a recorded charge this replay does not know");
                }
            }
            return charge;
        }

        private static double[] Vector(DataNode v) => v.Items.Select(x => x.Number()).ToArray();

        private static ControlStickInput StickOf(DataNode v)
        {
            if (v.IsNull) return null;
            var stick = new ControlStickInput();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                if (member.Key == "dir") stick.Dir = Vector(member.Value);
                else if (member.Key == "amount") stick.Amount = member.Value.Number();
                else throw new FormatException("a stick's " + member.Key + ": a key this replay does not know");
            }
            return stick;
        }

        private static RunSteerState RunSteerOf(DataNode v)
        {
            var steer = new RunSteerState();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                if (member.Key == "bend") steer.Bend = member.Value.Number();
                else if (member.Key == "speedCap") steer.SpeedCap = member.Value.IsNull ? (double?)null : member.Value.Number();
                else throw new FormatException("orders.runSteer." + member.Key + ": a key this replay does not know");
            }
            return steer;
        }

        private static ControlRequest RequestOf(DataNode v)
        {
            var request = new ControlRequest();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                DataNode x = member.Value;
                switch (member.Key)
                {
                    case "move": request.Move = x.IsNull ? null : x.Text(); break;
                    case "zone": request.Zone = x.IsNull ? null : x.Text(); break;
                    case "strength": request.Strength = x.IsNull ? null : x.Text(); break;
                    case "at": request.At = x.Number(); break;
                    case "target": request.Target = x.IsNull ? (int?)null : x.Int(); break;
                    case "line": request.Line = x.IsNull ? null : x.Text(); break;
                    case "point": request.Point = x.IsNull ? null : Vector(x); break;
                    case "readied": request.Readied = x.IsNull ? (bool?)null : x.Bool(); break;
                    default: throw new FormatException("a request's " + member.Key + ": a key this replay does not know");
                }
            }
            return request;
        }

        /// <summary>An action of the stream (sim.js SIM_ACTIONS' plain data).</summary>
        private static SimAction ActionOf(DataNode v) => SimAction.Read(v); // (B5r: a side's orders' keys too; a key no action reads throws)

        /// <summary>sim.js:445 `command = { ...command, ...entry.s }` (detailShare's null is undefined): each key the change holds replaced whole.</summary>
        private static void PatchCommand(SimCommand c, DataNode change)
        {
            foreach (KeyValuePair<string, DataNode> member in change.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "mode": c.Mode = v.IsNull ? null : v.Text(); break;
                    case "player": c.Player = v.IsNull ? (int?)null : v.Int(); break;
                    case "autopilot": c.Autopilot = v.Bool(); break;
                    case "view": c.View = v.IsNull ? null : ViewOf(v); break;
                    case "detailShare": c.DetailShare = v.IsNull ? (double?)null : v.Number(); break;
                    case "held": c.Held = v.Items.Select(x => x.Number()).ToList(); break;
                    case "standStill": c.StandStill = v.Text(); break;
                    case "scene": c.Scene = v.Bool(); break;
                    case "stick": c.Stick = v.IsNull ? null : StickCommandOf(v); break;
                    case "walk": c.Walk = v.IsNull ? null : WalkOf(v); break;
                    default: throw new FormatException("command." + member.Key + ": a key of the recorded command this replay does not know");
                }
            }
        }

        private static View ViewOf(DataNode v)
        {
            var view = new View();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                if (member.Key == "eye") view.Eye = Vector(member.Value);
                else if (member.Key == "ahead") view.Ahead = Vector(member.Value);
                else if (member.Key == "half") view.Half = member.Value.Number();
                else if (member.Key == "at") view.At = Vector(member.Value);
                else throw new FormatException("command.view." + member.Key + ": a key this replay does not know");
            }
            return view;
        }

        private static SimStick StickCommandOf(DataNode v)
        {
            var stick = new SimStick();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                DataNode x = member.Value;
                switch (member.Key)
                {
                    case "keys": stick.Keys = x.Items.Select(key => key.Text()).ToList(); break;
                    case "axes":
                        foreach (KeyValuePair<string, DataNode> axis in x.Members) // js-for-of
                        {
                            if (axis.Key == "ahead") stick.Ahead = Vector(axis.Value);
                            else if (axis.Key == "right") stick.Right = Vector(axis.Value);
                            else throw new FormatException("command.stick.axes." + axis.Key + ": a key this replay does not know");
                        }
                        break;
                    case "running": stick.Running = x.Bool(); break;
                    case "throttle": stick.Throttle = x.Number(); break;
                    default: throw new FormatException("command.stick." + member.Key + ": a key this replay does not know");
                }
            }
            return stick;
        }

        private static SimWalk WalkOf(DataNode v)
        {
            var walk = new SimWalk();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                DataNode x = member.Value;
                switch (member.Key)
                {
                    case "keys": walk.Keys = x.Items.Select(key => key.Text()).ToList(); break;
                    case "look": walk.Look = Vector(x); break;
                    case "running": walk.Running = x.Bool(); break;
                    default: throw new FormatException("command.walk." + member.Key + ": a key this replay does not know");
                }
            }
            return walk;
        }
    }
}
