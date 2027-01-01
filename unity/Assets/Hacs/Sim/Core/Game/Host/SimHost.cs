// The live bout's host (slice B4a): src/simworker.js:36-93 workerTick, as unity/Tools~/live/livesim.mjs:130-249 runs it for the Unity viewer
// (the sidecar's bout and tick, its pad and its recorder), in C#. A tick: the orders patched, the actions applied (each in a try/catch, as both
// do: an action that throws is answered and the tick goes on), the keys made into the command, the orders and the actions (HostPad.cs), the seconds
// added to the accumulator (capped as simhost.js caps what the page owes the worker: SIM_HOST.mostOwed), fixed SIM_STEP steps of it, at most
// SIM_WORKER.mostSteps, and past SIM_WORKER.budgetMs of the tick the time left dropped; then the fight judged as the page judges it after a tick
// (battleend.js judgeBattle). Every action and step recorded in sim.js createRecorder's shape (HostRecording.cs; its encoding the C#'s own).
//
// The wall clock: the budget is the one place it decides what the steps are (simworker.js:56/64, livesim.mjs:235). Here the clock is the
// caller's (`clock`, ms, performance.now's unit), read at the tick's start and after each step, nowhere else, and never the machine's
// (Hacs.Sim has no Stopwatch): the played game hands in the machine's, a proof a recorded one (Tests/HostTests.cs, the golden's `stepMs`), so a
// key log gives the same steps on any machine.
//
// Not here, by owner: the page's drawn record and the frames (fillDrawn, events, sounds, slowChanges; livesim's HRPL frames and packets: B4's
// producer), livesim's default ear (livesound.mjs: CUES; the tick's ear is set as workerTick sets it), each action's encoded result (the
// page's), and the phone bench's busy wait (simworker.js:84-87: pacing only, "what the steps do is unchanged"); its throttle's factor on the
// budget is kept. A NotPortedException is never swallowed by an action's try/catch: it is the port's stop, not the source's error.
using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    /// <summary>The host's numbers from the source, each checked against it by the host golden (Tests/HostTests.cs).</summary>
    public static class HostSpec
    {
        /// <summary>simworker.js:22 SIM_WORKER.budgetMs: ms of stepping a tick; past it the time left is dropped.</summary>
        public const double BudgetMs = 45;
        /// <summary>simworker.js:22 SIM_WORKER.mostSteps: the most steps a tick takes.</summary>
        public const int MostSteps = 6;
        /// <summary>simhost.js:27 SIM_HOST.mostOwed: the most seconds a tick may add (livesim.mjs:217).</summary>
        public const double MostOwed = 0.25;
        /// <summary>sim.js:52 SIM_RECORDING_VERSION.</summary>
        public const int RecordingVersion = 1;
        /// <summary>touch.js:54 TOUCH.guardTap: a press on the guard shorter than this (s) is a tap.</summary>
        public const double GuardTap = 0.18;
        /// <summary>command.js:196 FIRE_ORDER_KEY.</summary>
        public const string FireOrderKey = "h";
        /// <summary>command.js:199 FINAL_CHARGE_KEY.</summary>
        public const string FinalChargeKey = "'";
        /// <summary>command.js:172 COMMAND_ORDERS: each order's kind and key, in the order of their buttons (the keys: CommandOrderKeys' characters).</summary>
        public const int CommandOrderCount = 12;
        private const string CommandOrderKeys = "765890-zxb;=";

        public static string CommandOrderKey(int i) => CommandOrderKeys.Substring(i, 1);

        public static string CommandOrderKind(int i)
        {
            switch (i)
            {
                case 0: return "rally";
                case 1: return "advance";
                case 2: return "fallback";
                case 3: return "charge";
                case 4: return "hold";
                case 5: return "free";
                case 6: return "form";
                case 7: return "line";
                case 8: return "wedge";
                case 9: return "square";
                case 10: return "crescent";
                default: return "original";
            }
        }
    }

    /// <summary>
    /// One tick as the sidecar takes it (livesim.mjs:195, PROTOCOL.md 0x02): the frame's seconds and speed, the player's clock, and its JSON's
    /// parts. The patches and the actions are kept as JSON, whose key order the recording keeps.
    /// </summary>
    public sealed class HostTick
    {
        public double Dt;
        public double Speed = 1;
        /// <summary>The player's clock (s): the keys' times are on it (a tap of the guard, the run's throttle).</summary>
        public double RealNow;
        /// <summary>The tick's ear (workerTick:41 `if (ear) world.ear = ear`); null: none.</summary>
        public Ear Ear;
        /// <summary>Fields over the command (`json.command`), or null.</summary>
        public DataNode Command;
        /// <summary>Fields over the orders, a whole value a key (`json.orders`), or null.</summary>
        public DataNode Orders;
        /// <summary>The player's actions (`json.actions`), applied in order before the steps.</summary>
        public List<DataNode> Actions = new List<DataNode>();
        /// <summary>Watch or Play switched (`json.play !== undefined`), to <see cref="Player"/>.</summary>
        public bool Play;
        public int? Player;
        /// <summary>The switch is a waking as another man (`json.play.wake`; Unity only: the page changes its own command there): the side keeps its orders.</summary>
        public bool Wake;
        /// <summary>For the proof's walks alone (`json.proofFell`; no key, order or screen of the game makes it): this man is put out of the fight now, so that what follows a general's fall can be shown at will.</summary>
        public int? ProofFell;
        /// <summary>For the proof's walks alone (`json.proofStill`, as proofFell): the field is taken to have been quiet for its minute already, by the standstill's own clock on the world, so that
        /// what the game shows then, and what Conclude does, can be seen at will. Nothing else is set: the reading, the button and the verdict are the game's own.</summary>
        public bool ProofStill;
        public PadView View;
        public List<PadKey> Keys = new List<PadKey>();
        public bool Blur;
        /// <summary>The touch stick (`json.stick`): HasStick false when the tick says nothing of it; else its throw (StickAmount 0, or null, lets it go).</summary>
        public bool HasStick;
        public double StickDx, StickDy, StickAmount;

        /// <summary>A tick from its packet's numbers and its JSON (null: none), as livesim.mjs:198-213 reads it. Its `ear` is not read here (CUES's).</summary>
        public static HostTick FromJson(double dt, double speed, double realNow, DataNode json)
        {
            var tick = new HostTick { Dt = dt, Speed = speed, RealNow = realNow };
            if (json == null) return tick;
            if (json.Has("command") && Truthy(json["command"])) tick.Command = json["command"];
            if (json.Has("orders") && Truthy(json["orders"])) tick.Orders = json["orders"];
            if (json.Has("actions") && !json["actions"].IsNull) for (int i = 0; i < json["actions"].Items.Count; i++) tick.Actions.Add(json["actions"].Items[i]);
            if (json.Has("play"))
            {
                tick.Play = true;
                DataNode play = json["play"];
                tick.Player = play.IsNull || !play.Has("player") || play["player"].IsNull ? (int?)null : play["player"].Int();
                tick.Wake = !play.IsNull && play.Has("wake") && Truthy(play["wake"]);
            }
            if (json.Has("proofFell") && !json["proofFell"].IsNull) tick.ProofFell = json["proofFell"].Int();
            tick.ProofStill = json.Has("proofStill") && Truthy(json["proofStill"]);
            if (json.Has("view") && Truthy(json["view"]))
            {
                DataNode v = json["view"];
                tick.View = new PadView { Eye = HostOrders.Vector(v["eye"]), At = HostOrders.Vector(v["at"]), Half = v["half"].Number() };
            }
            if (json.Has("keys") && !json["keys"].IsNull)
            {
                for (int i = 0; i < json["keys"].Items.Count; i++)
                {
                    DataNode k = json["keys"].Items[i];
                    tick.Keys.Add(new PadKey { Key = k["key"].Text(), Down = Truthy(k["down"]), T = k["t"].Number() });
                }
            }
            if (json.Has("stick"))
            {
                DataNode st = json["stick"];
                tick.HasStick = true;
                if (!st.IsNull)
                {
                    tick.StickDx = st["dx"].Number();
                    tick.StickDy = st["dy"].Number();
                    tick.StickAmount = st["amount"].Number();
                }
            }
            if (json.Has("blur")) tick.Blur = Truthy(json["blur"]);
            return tick;
        }

        /// <summary>JS truthiness of a JSON value.</summary>
        private static bool Truthy(DataNode v) =>
            !v.IsNull && (v.IsBool ? v.Bool() : v.IsNumber ? v.Number() != 0 && !double.IsNaN(v.Number()) : !v.IsString || v.Text().Length > 0);
    }

    /// <summary>What a tick did (workerTick's message: `steps`, `since`; livesim's status: the cut flag).</summary>
    public sealed class HostTickResult
    {
        public int Steps;
        public bool Cut;
        /// <summary>The accumulator in steps: the share of a step the page blends by.</summary>
        public double Since;
    }

    /// <summary>One live bout: its world, the player's orders and the step's command, the pad, the recorder, the accumulator.</summary>
    public sealed class SimHost
    {
        public readonly World World;
        public readonly SimCommand Command;
        public readonly HostOrders Orders;
        public readonly HostPad Pad;
        public readonly HostRecorder Recorder;
        /// <summary>What each action that threw said (livesim's error packets), in order.</summary>
        public readonly List<string> Errors = new List<string>();
        public double Accumulator;
        private double _speedAsked = 1;
        /// <summary>The steps the bout has taken.</summary>
        public int Steps;
        /// <summary>simworker.js host.throttle: the phone bench's slower processor, a factor on the budget's time (1: none).</summary>
        public double Throttle = 1;
        /// <summary>
        /// (lane pace) Picks the pace level a large battle is stepped at from the clock (PaceController.cs), so it keeps real time; null (the
        /// default: a proof's run, clock-free, a test) never adapts, and the level stays 0 unless a tick's command pins one.
        /// </summary>
        public PaceController Pacing;
        /// <summary>(lane pace) The level a tick's command pinned (`command.pace`), the controller then idle; -1: none pinned.</summary>
        private int _pacePinned = -1;
        /// <summary>What the sim receives, as it receives it: called with an action's JSON just before applyAction, and just before each stepSim (Command and Orders then).</summary>
        public Action<string> OnAction;
        public Action OnStep;
        /// <summary>Slice B4 (the live sidecar in C#, LiveHost.cs): after each step, before the budget is read (livesim.mjs:231 emitFrame: the frame's writing is in the tick's time); and an action that threw, as it throws (livesim.mjs:183, its error packet then).</summary>
        public Action OnStepped;
        public Action<string> OnError;
        /// <summary>
        /// (slice u-tut2) The page's own modes' hooks for the steps (SimStep.ThinkStep's `hooks`: the training yard's partner and his step); null for every bout but a tutorial's.
        /// </summary>
        public SimHooks Hooks;
        /// <summary>
        /// Whether a tick judges the battle (battleend.js): false for a tutorial's bout, which decides its own end as main.js tick does (the yard has no
        /// bout to win, and the battle part ends with its charge done or begins again on a defeat, never with a verdict and its banner).
        /// </summary>
        public bool Judged = true;
        /// <summary>
        /// (slice u-tut2) What the player's controls ask, reported for the tutorial and read by nothing in the sim: the camera turned (rad of yaw), a blow asked for
        /// (move, zone, world time: by a swing action, a key, or a request laid on the orders), a press held (orders.holds). Null: nobody listens.
        /// </summary>
        public Action<double> OnLook;
        public Action<string, string, double> OnAsk;
        public Action OnHold;

        private readonly ControlPlay _k;
        private double[] _lookAhead;
        private readonly List<ControlRequest> _asked = new List<ControlRequest>();
        private readonly Func<double> _clock;

        /// <summary>
        /// livesim.mjs:130 start over <paramref name="world"/>, made by the caller (createSim: FlagshipDuels.Create): the orders newOrders() and
        /// <paramref name="orders"/>' fields, the command newCommand() with the setup's <paramref name="mode"/> and <paramref name="command"/>'s fields,
        /// recorded every <paramref name="hashEvery"/> steps, on <paramref name="clock"/> (ms).
        /// </summary>
        public SimHost(ControlPlay k, World world, Func<double> clock, string mode = null, DataNode command = null, DataNode orders = null, int hashEvery = 60)
        {
            _k = k ?? throw new ArgumentNullException(nameof(k));
            World = world ?? throw new ArgumentNullException(nameof(world));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock), "the host's clock is the caller's (never the machine's here)");
            Orders = new HostOrders(new ControlOrders());
            Orders.Patch(orders);
            Command = SimStep.NewCommand();
            Command.Mode = mode;
            PatchCommand(command);
            Recorder = new HostRecorder(Orders, world, hashEvery);
            Pad = new HostPad(k, world, Orders.Orders, () => Command.Player, Act);
        }

        /// <summary>livesim.mjs:178 act: an action recorded and applied between steps; one that throws is answered (Errors) and the tick goes on.</summary>
        public void Act(SimAction action, string json)
        {
            Recorder.Action(json);
            OnAction?.Invoke(json);
            if (OnAsk != null && action.Kind == "swing") OnAsk(action.Move, action.Zone, World.Time);
            try
            {
                SimStep.ApplyAction(_k, World, action, Orders.Orders);
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                Errors.Add("action " + json + ": " + error.Message);
                OnError?.Invoke("livesim: action " + json + ": " + error.Message);
            }
            Recorder.ActionDone();
        }

        /// <summary>An action from a tick's JSON: kept as the page sent it for the recording, its kind's fields read for applyAction.</summary>
        private void Act(DataNode json)
        {
            var action = new SimAction();
            if (json.IsObject)
            {
                if (json.Has("kind") && json["kind"].IsString) action.Kind = json["kind"].Text();
                if (json.Has("fighter") && json["fighter"].IsNumber) action.Fighter = json["fighter"].Int();
                if (json.Has("move") && json["move"].IsString) action.Move = json["move"].Text();
                if (json.Has("zone") && json["zone"].IsString) action.Zone = json["zone"].Text();
                if (json.Has("on") && json["on"].IsBool) action.On = json["on"].Bool();
                // (B5r: a side's orders, sim.js SIM_ACTIONS order, fire and group: an order's kind, way and arm, Hold fire, the arm's step)
                if (json.Has("order") && json["order"].IsString) action.Order = json["order"].Text();
                if (json.Has("dir") && json["dir"].IsArray)
                {
                    IReadOnlyList<DataNode> dir = json["dir"].Items;
                    action.Dir = new double[dir.Count];
                    for (int i = 0; i < dir.Count; i++) action.Dir[i] = dir[i].IsNumber ? dir[i].Number() : double.NaN;
                }
                if (json.Has("group")) action.Group = json["group"].IsString ? json["group"].Text() : null;
                if (json.Has("hold")) action.Hold = json["hold"].IsBool ? json["hold"].Bool() : json["hold"].IsNumber ? json["hold"].Number() != 0 && !double.IsNaN(json["hold"].Number()) : json["hold"].IsString && json["hold"].Text().Length > 0;
                if (json.Has("step") && json["step"].IsNumber) action.StepBy = json["step"].Number();
                else if (json.Has("step") && json["step"].IsString) action.StepKey = json["step"].Text();
            }
            Act(action, HostRecorder.Json(json));
        }

        /// <summary>livesim.mjs:167 commandPatch over the command: each field whole (`detailShare: null` is undefined).</summary>
        private void PatchCommand(DataNode patch)
        {
            if (patch == null || patch.IsNull) return;
            foreach (KeyValuePair<string, DataNode> member in patch.Members) // js-for-of (the patch: nothing writes it)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "mode": Command.Mode = v.IsNull ? null : v.Text(); break;
                    case "player": Command.Player = v.IsNull ? (int?)null : v.Int(); break;
                    case "autopilot": Command.Autopilot = v.Bool(); break;
                    case "view": Command.View = ViewOf(v); break;
                    case "detailShare": Command.DetailShare = v.IsNull ? (double?)null : v.Number(); break;
                    // (lane pace: a level pinned, as a bench or a test pins it; null lets the controller pick again)
                    case "pace":
                        _pacePinned = v.IsNull ? -1 : v.Int();
                        Command.Pace = _pacePinned < 0 ? 0 : _pacePinned;
                        break;
                    case "held":
                        Command.Held = new List<double>();
                        for (int i = 0; i < v.Items.Count; i++) Command.Held.Add(v.Items[i].Number());
                        break;
                    case "standStill": Command.StandStill = v.Text(); break;
                    case "scene": Command.Scene = v.Bool(); break;
                    default: throw new FormatException("command." + member.Key + ": a key a tick's command may not carry here (the stick and the walk are the pad's)");
                }
            }
        }

        /// <summary>A command's view `{ eye, ahead, half, at? }` (sim.js:115).</summary>
        private static View ViewOf(DataNode v) =>
            v.IsNull ? null : new View { Eye = HostOrders.Vector(v["eye"]), Ahead = HostOrders.Vector(v["ahead"]), Half = v["half"].Number(), At = v.Has("at") ? HostOrders.Vector(v["at"]) : null };

        /// <summary>One tick (livesim.mjs:195-249 over simworker.js:36-72): what it did.</summary>
        public HostTickResult Tick(HostTick tick)
        {
            double started = _clock();
            if (tick.Ear != null)
            {
                World.Ear = tick.Ear;
                World.JsSet("ear");
            }
            PatchCommand(tick.Command);
            Orders.Patch(tick.Orders);
            if (tick.ProofStill && World.Verdict == null)
            {
                World.StandSince = World.Time - BattleEndSpec.StandFor;
                World.StandLook = World.Time;
            }
            for (int i = 0; i < tick.Actions.Count; i++) Act(tick.Actions[i]);
            if (tick.ProofFell is int fell && fell >= 0 && fell < World.Fighters.Count && World.Fighters[fell].State != "out")
                Wounding.KnockOut(World, World.Fighters[fell], new SimEvent { Time = World.Time, Kind = "hit", Defender = fell, Effects = new List<string>() }, "put down by the proof", "knockout");
            // The keys form (LS4): Watch or Play switched, the camera's view, the keys in the order they came, the window's focus lost.
            if (tick.Play) Pad.Mode(id => Command.Player = id, tick.Player, Orders.Renew, tick.Wake);
            if (tick.View != null)
            {
                if (OnLook != null) Turned(tick.View);
                Pad.SetView(tick.View);
            }
            for (int i = 0; i < tick.Keys.Count; i++) Pad.Key(tick.Keys[i]);
            if (tick.Blur) Pad.Blur();
            if (tick.HasStick) Pad.Touch(tick.StickDx, tick.StickDy, tick.StickAmount);
            // (the command as main.js boutCommand makes it for this tick's steps: the view, the stick and the walk from the keys, with a man played)
            if (Pad.Engaged)
            {
                PadCommand made = Pad.CommandNow(tick.RealNow);
                // (nobody played: in a large battle the camera's view still goes in the command, as a played man's does, so the watched battle thinks
                // by the AI's detail tiers (SimStep.ThinkStep reads it only with the table on) and its recording carries the view the same way; a
                // small fight has no use for it, and its command stays as the sidecar's key logs have it)
                Command.View = made != null ? made.View : TableDuelFns.TableOn(World) ? Pad.ViewNow() : null;
                Command.Stick = made?.Stick;
                Command.Walk = made?.Walk;
            }
            // (the opening ends at the player's first key: nobody has to wait it out)
            if (FaceOff > 0 && Command.Player != null)
                for (int i = 0; i < tick.Keys.Count; i++) if (tick.Keys[i].Down) FaceOff = 0;
            double asked = Js.Min(HostSpec.MostOwed, Js.Max(0, tick.Dt * tick.Speed));
            // (this port's: at four times the speed a tick may owe more steps than it may take, and the rest piled up, so that a pause or slow motion was heard only once the pile
            // was worked off. A pause, or a speed under a fast one, drops it, and it never grows past what one tick may owe.
            // The short slow motion as a blow lands is no such change: at the fight's own pace what is owed is still paid, or a hit on a lagging machine would skip.)
            if (tick.Speed <= 0 || _speedAsked > 1 && tick.Speed < _speedAsked) Accumulator = Js.Min(Accumulator, SimStep.Step * 0.999);
            _speedAsked = tick.Speed;
            Accumulator = Js.Min(Accumulator + asked, HostSpec.MostOwed);
            int due = (int)Js.Min(HostSpec.MostSteps, Math.Floor(Accumulator / SimStep.Step));
            int steps = 0;
            bool cut = false;
            for (; steps < due; steps += 1)
            {
                bool facing = FaceOff > 0 && World.Time < FaceOff;
                int? played = Command.Player;
                List<double> held = Command.Held;
                if (facing) { Command.Player = null; Command.Held = Everybody(); }
                Recorder.Step(Command);
                OnStep?.Invoke();
                if (OnAsk != null || OnHold != null) Heard();
                SimStep.StepSim(_k, World, Command, Orders.Orders, null, Hooks);
                if (facing) { Command.Player = played; Command.Held = held; }
                Steps += 1;
                Recorder.StepDone(World);
                Accumulator -= SimStep.Step;
                OnStepped?.Invoke();
                // (past the budget the time left is dropped, so a fight that cannot keep up runs slower than real time)
                if ((_clock() - started) * Throttle > HostSpec.BudgetMs)
                {
                    steps += 1;
                    cut = true;
                    Accumulator = Js.Min(Accumulator, SimStep.Step * 0.999);
                    break;
                }
            }
            // (A battle decided as the page decides it after a tick: battleend.js, the verdict then the world's.)
            if (Judged && World.Stage == null) BattleEnd.JudgeBattle(_k.Ai, World);
            // (lane pace: the tick measured against the clock; the level it picks is the next tick's)
            if (Pacing != null && _pacePinned < 0)
                Command.Pace = Pacing.Measure(started, (_clock() - started) * Throttle, asked, steps * SimStep.Step, TableDuelFns.TableOn(World));
            return new HostTickResult { Steps = steps, Cut = cut, Since = Accumulator / SimStep.Step };
        }

        /// <summary>The opening of a duel (GameEntry.FaceOff): until this moment of the fight nobody thinks and nobody is played.</summary>
        public double FaceOff;
        private List<double> _everybody;

        private List<double> Everybody()
        {
            if (_everybody != null && _everybody.Count == World.Fighters.Count) return _everybody;
            _everybody = new List<double>();
            for (int i = 0; i < World.Fighters.Count; i++) _everybody.Add(World.Fighters[i].Id);
            return _everybody;
        }

        /// <summary>(slice u-tut2) The camera's yaw turned since the view before, reported (a view's first is no turn).</summary>
        private void Turned(PadView view)
        {
            double x = view.At[0] - view.Eye[0], z = view.At[1] - view.Eye[1];
            if (x == 0 && z == 0) return;
            double length = JsMath.Hypot(x, z);
            double[] ahead = { x / length, z / length };
            if (_lookAhead != null)
            {
                double turn = JsMath.Atan2(_lookAhead[0] * ahead[1] - _lookAhead[1] * ahead[0], _lookAhead[0] * ahead[0] + _lookAhead[1] * ahead[1]);
                if (turn != 0) OnLook(turn < 0 ? -turn : turn);
            }
            _lookAhead = ahead;
        }

        /// <summary>(slice u-tut2) What is on the orders as a step begins: a request laid since the last step (told once), the presses held.</summary>
        private void Heard()
        {
            ControlOrders orders = Orders.Orders;
            if (OnAsk != null)
            {
                for (int i = 0; i < orders.Requests.Count; i++)
                {
                    ControlRequest request = orders.Requests[i];
                    if (_asked.IndexOf(request) < 0) OnAsk(request.Move, request.Zone, World.Time);
                }
                _asked.Clear();
                for (int i = 0; i < orders.Requests.Count; i++) _asked.Add(orders.Requests[i]);
            }
            if (OnHold != null && orders.Holds != null)
                for (int i = 0; i < orders.Holds.Count; i++) OnHold();
        }

        /// <summary>The recording from its steps on (sim.js finish's steps, hash and stream).</summary>
        public string RecordingTail() => Recorder.Tail(World);
    }
}
