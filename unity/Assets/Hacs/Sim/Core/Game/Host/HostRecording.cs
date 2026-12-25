// The live bout's orders and recording (slice B4a, redesigned under the owner's 2026-12-09 direction: what the sim receives exact, the
// encoding free). The recording has sim.js:383 createRecorder's shape and meaning (`{ h }`, `{ o }` the orders when they changed outside a
// step, `{ a }` each action, `{ s }` each step's changed command fields, `{ h }` every hashEvery steps), so sim.js replayRecording can read
// it, but its orders are written in one fixed key order (newOrders' keys, then the keys laid on, each only when it holds a value) rather than
// the JS object's insertion order, and a field that is null is not told from one that is absent (a typed ControlOrders keeps neither). The
// proof is not these bytes: it is what the sim receives, each step's command and orders and each action, compared by value with the JS's at
// stepSim and applyAction (Tests/HostTests.cs against Tools~/golden/host.mjs). The setup at a recording's head is the bout's, handed in as
// text by whoever made the world.
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Game.Control;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>The player's orders (control.js newOrders and the keys laid on since): a tick's patch over them, and their JSON.</summary>
    public sealed class HostOrders
    {
        public readonly ControlOrders Orders;

        public HostOrders(ControlOrders orders) { Orders = orders; }

        /// <summary>pad.mjs mode 264-266: the keys not newOrders' deleted and newOrders' own laid over, so the orders read as a fresh `newOrders()`.</summary>
        public void Renew()
        {
            var fresh = new ControlOrders();
            Orders.Actions = null;
            Orders.Evasions = null;
            Orders.FreeSince = 0;
            Orders.GuardWas = false;
            Orders.GuardOwed = null;
            Orders.Holds = null;
            Orders.StepOut = null;
            Orders.AutoCharged = null;
            Orders.Lock = fresh.Lock;
            Orders.Stick = fresh.Stick;
            Orders.KeyStick = fresh.KeyStick;
            Orders.Guard = fresh.Guard;
            Orders.Jump = fresh.Jump;
            Orders.Requests = fresh.Requests;
            Orders.RunBroken = fresh.RunBroken;
            Orders.Winded = fresh.Winded;
            Orders.RunSteer = fresh.RunSteer;
            Orders.Charge = fresh.Charge;
            Orders.Charged = fresh.Charged;
            Orders.Spacing = fresh.Spacing;
            Orders.ArtAskedUntil = fresh.ArtAskedUntil;
            Orders.Circle = fresh.Circle;
            Orders.Execute = fresh.Execute;
        }

        // ---- a patch: the page's changes, a whole value a key (simworker.js:30 patchOrders, livesim.mjs:190) ----------------------------------

        /// <summary>
        /// The patch's keys laid over the orders. The keys of control's own state that no caller sends (runSteer, charge, charged, circle,
        /// autoCharged) and any key the C# orders have no field for throw: the sim would not receive what the page sent.
        /// </summary>
        public void Patch(DataNode patch)
        {
            if (patch == null || patch.IsNull) return;
            foreach (KeyValuePair<string, DataNode> member in patch.Members) // js-for-of (the patch: nothing writes it)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "lock": Orders.Lock = v.IsNull ? (int?)null : v.Int(); break;
                    case "stick": Orders.Stick = StickOf(v); break;
                    case "keyStick": Orders.KeyStick = StickOf(v); break;
                    case "guard": Orders.Guard = v.Bool(); break;
                    case "jump": Orders.Jump = v.Bool(); break;
                    case "requests":
                        Orders.Requests = new List<ControlRequest>();
                        for (int i = 0; i < v.Items.Count; i++) Orders.Requests.Add(RequestOf(v.Items[i]));
                        break;
                    case "runBroken": Orders.RunBroken = v.Bool(); break;
                    case "winded": Orders.Winded = v.Bool(); break;
                    case "spacing": Orders.Spacing = v.Bool(); break;
                    case "artAskedUntil": Orders.ArtAskedUntil = v.Number(); break;
                    case "execute": Orders.Execute = v.IsNull ? null : new ControlExecute { Target = v["target"].Int(), At = v["at"].Number() }; break;
                    case "actions": Orders.Actions = v.IsNull ? null : Strings(v); break;
                    case "evasions": Orders.Evasions = v.IsNull ? null : Numbers(v); break;
                    case "holds": Orders.Holds = v.IsNull ? null : Vectors(v); break;
                    case "stepOut": Orders.StepOut = v.IsNull ? (bool?)null : v.Bool(); break;
                    default: throw new FormatException("orders." + member.Key + ": a key a tick's orders may not carry here (the C# orders have no field for it)");
                }
            }
        }

        private static ControlStickInput StickOf(DataNode v) => v.IsNull ? null : new ControlStickInput { Dir = Vector(v["dir"]), Amount = v["amount"].Number() };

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
                    case "held": request.Held = x.Bool(); break;
                    default: throw new FormatException("a request's " + member.Key + ": a key the C# request has no field for");
                }
            }
            return request;
        }

        private static List<string> Strings(DataNode v)
        {
            var list = new List<string>();
            for (int i = 0; i < v.Items.Count; i++) list.Add(v.Items[i].Text());
            return list;
        }

        private static List<double> Numbers(DataNode v)
        {
            var list = new List<double>();
            for (int i = 0; i < v.Items.Count; i++) list.Add(v.Items[i].Number());
            return list;
        }

        private static List<double[]> Vectors(DataNode v)
        {
            var list = new List<double[]>();
            for (int i = 0; i < v.Items.Count; i++) list.Add(Vector(v.Items[i]));
            return list;
        }

        internal static double[] Vector(DataNode v)
        {
            var values = new double[v.Items.Count];
            for (int i = 0; i < values.Length; i++) values[i] = v.Items[i].Number();
            return values;
        }

        // ---- the orders' JSON -------------------------------------------------------------------------------------------------------------

        /// <summary>The orders as JSON: newOrders' keys in its order (control.js:167), then the keys laid on (actions, holds, autoCharged, evasions, stepOut) that hold a value.</summary>
        public string Json()
        {
            ControlOrders o = Orders;
            var j = new JsJson().Open();
            j.Key("lock");
            if (o.Lock == null) j.Null(); else j.Number(o.Lock.Value);
            Stick(j.Key("stick"), o.Stick);
            Stick(j.Key("keyStick"), o.KeyStick);
            j.Value("guard", o.Guard).Value("jump", o.Jump);
            j.Key("requests").OpenArray();
            for (int i = 0; i < o.Requests.Count; i++) Request(j, o.Requests[i]);
            j.CloseArray();
            j.Value("runBroken", o.RunBroken).Value("winded", o.Winded);
            j.Key("runSteer");
            if (o.RunSteer == null) j.Null();
            else
            {
                j.Open().Value("bend", o.RunSteer.Bend);
                if (o.RunSteer.SpeedCap != null) j.Value("speedCap", o.RunSteer.SpeedCap.Value);
                j.Close();
            }
            Charge(j.Key("charge"), o.Charge);
            Charge(j.Key("charged"), o.Charged);
            j.Value("spacing", o.Spacing).Value("artAskedUntil", o.ArtAskedUntil);
            j.Key("circle");
            if (o.Circle == null) j.Null(); else j.Open().Value("target", o.Circle.Target).Value("radius", o.Circle.Radius).Value("turn", o.Circle.Turn).Close();
            j.Key("execute");
            if (o.Execute == null) j.Null(); else j.Open().Value("target", o.Execute.Target).Value("at", o.Execute.At).Close();
            if (o.Actions != null)
            {
                j.Key("actions").OpenArray();
                for (int a = 0; a < o.Actions.Count; a++) j.String(o.Actions[a]);
                j.CloseArray();
            }
            if (o.Holds != null)
            {
                j.Key("holds").OpenArray();
                for (int a = 0; a < o.Holds.Count; a++) Numbers(j, o.Holds[a]);
                j.CloseArray();
            }
            if (o.AutoCharged != null) j.Object("autoCharged").Value("at", o.AutoCharged.At).Value("target", o.AutoCharged.Target).Close();
            if (o.Evasions != null)
            {
                j.Key("evasions").OpenArray();
                for (int a = 0; a < o.Evasions.Count; a++) j.Number(o.Evasions[a]);
                j.CloseArray();
            }
            if (o.StepOut != null) j.Value("stepOut", o.StepOut.Value);
            return j.Close().Text;
        }

        private static void Stick(JsJson j, ControlStickInput stick)
        {
            if (stick == null) { j.Null(); return; }
            j.Open();
            Numbers(j.Key("dir"), stick.Dir);
            j.Value("amount", stick.Amount).Close();
        }

        /// <summary>A rider's charge (control.js:956, :964: `{ target, move, zone, reins, phase, struck, struckAt, at, end }`, then `late` where chargeAt wrote it).</summary>
        private static void Charge(JsJson j, ControlCharge c)
        {
            if (c == null) { j.Null(); return; }
            j.Open().Value("target", c.Target).Value("move", c.Move).Value("zone", c.Zone).Value("reins", c.Reins).Value("phase", c.Phase).Value("struck", c.Struck);
            j.Key("struckAt");
            if (c.StruckAt == null) j.Null(); else j.Number(c.StruckAt.Value);
            j.Value("at", c.At).Value("end", c.End);
            if (c.Late != null) j.Value("late", c.Late.Value);
            j.Close();
        }

        /// <summary>A request (fightui's push: `{ move, zone, strength, at, target, line, point }`, then control.js:1086's `readied`), the fields it holds.</summary>
        private static void Request(JsJson j, ControlRequest r)
        {
            j.Open();
            if (r.Move != null) j.Value("move", r.Move);
            if (r.Zone != null) j.Value("zone", r.Zone);
            if (r.Strength != null) j.Value("strength", r.Strength);
            j.Value("at", r.At);
            if (r.Target != null) j.Value("target", r.Target.Value);
            if (r.Line != null) j.Value("line", r.Line);
            if (r.Point != null) Numbers(j.Key("point"), r.Point);
            if (r.Readied != null) j.Value("readied", r.Readied.Value);
            if (r.Held) j.Value("held", true);
            j.Close();
        }

        internal static void Numbers(JsJson j, IReadOnlyList<double> values)
        {
            if (values == null) { j.Null(); return; }
            j.OpenArray();
            for (int i = 0; i < values.Count; i++) j.Number(values[i]);
            j.CloseArray();
        }
    }

    /// <summary>
    /// sim.js:383 createRecorder's stream over the host's world and orders: `{ h }` the world as made, then `{ o }` the orders when they changed
    /// outside a step, `{ a }` each action, `{ s }` each step's changed command fields, `{ h }` every `hashEvery` steps.
    /// </summary>
    public sealed class HostRecorder
    {
        /// <summary>newCommand()'s keys (sim.js:128), the order a live command's keys come in (no key is ever added to it here), and last the port's own `pace` (lane pace: no key at 0).</summary>
        private const string CommandKeyList = "mode,player,autopilot,view,detailShare,held,standStill,scene,stick,walk,pace";
        private const int CommandKeyCount = 11;

        private static string CommandKey(int i) => CommandKeyList.Split(',')[i];

        private readonly HostOrders _orders;
        private readonly int _hashEvery;
        private readonly StringBuilder _stream = new StringBuilder();
        private string _expected;
        private string[] _lastCommand;
        private int _steps;

        public HostRecorder(HostOrders orders, World world, int hashEvery)
        {
            _orders = orders;
            _hashEvery = hashEvery;
            _lastCommand = Texts(SimStep.NewCommand());
            Entry("h", JsJson.Quoted(WorldHash.Of(world)));
        }

        public int Steps => _steps;

        private void Entry(string kind, string json)
        {
            if (_stream.Length > 0) _stream.Append(',');
            _stream.Append("{\"").Append(kind).Append("\":").Append(json).Append('}');
        }

        private void NoteOrders()
        {
            string now = _orders.Json();
            if (now != _expected) Entry("o", now);
        }

        private void Settle() => _expected = _orders.Json();

        /// <summary>An action, as JSON, before it is applied.</summary>
        public void Action(string json)
        {
            NoteOrders();
            Entry("a", json);
        }

        public void ActionDone() => Settle();

        /// <summary>A step about to be taken with <paramref name="command"/>: the fields that differ from the last step's (sim.js:375 commandChange).</summary>
        public void Step(SimCommand command)
        {
            NoteOrders();
            string[] next = Texts(command);
            string change = "";
            for (int i = 0; i < CommandKeyCount; i++)
            {
                if (next[i] == _lastCommand[i]) continue;
                change += (change.Length > 0 ? "," : "") + JsJson.Quoted(CommandKey(i)) + ":" + (next[i] ?? "null");
            }
            Entry("s", "{" + change + "}");
            _lastCommand = next;
        }

        public void StepDone(World world)
        {
            Settle();
            _steps += 1;
            if (_steps % _hashEvery == 0) Entry("h", JsJson.Quoted(WorldHash.Of(world)));
        }

        /// <summary>The recording from its steps on: `{"steps":..,"hash":..,"stream":[..]}`.</summary>
        public string Tail(World world) =>
            "{\"steps\":" + JsJson.NumberText(_steps) + ",\"hash\":" + JsJson.Quoted(WorldHash.Of(world)) + ",\"stream\":[" + _stream + "]}";

        /// <summary>sim.js:413 finish: the whole recording, the bout's setup handed in as its JSON text.</summary>
        public string Finish(World world, string setupJson) =>
            "{\"version\":" + JsJson.NumberText(HostSpec.RecordingVersion) + ",\"setup\":" + setupJson + "," + Tail(world).Substring(1);

        // ---- a command's JSON ---------------------------------------------------------------------------------------------------------------

        /// <summary>The whole command as JSON, its keys newCommand()'s (detailShare's undefined: no key).</summary>
        public static string CommandJson(SimCommand command)
        {
            string[] texts = Texts(command);
            string json = "";
            for (int i = 0; i < CommandKeyCount; i++)
                if (texts[i] != null) json += (json.Length > 0 ? "," : "") + JsJson.Quoted(CommandKey(i)) + ":" + texts[i];
            return "{" + json + "}";
        }

        /// <summary>Each field's JSON (detailShare's undefined: null, as JSON.stringify gives no text).</summary>
        private static string[] Texts(SimCommand c)
        {
            var texts = new string[CommandKeyCount];
            texts[0] = c.Mode == null ? "null" : JsJson.Quoted(c.Mode);
            texts[1] = c.Player == null ? "null" : JsJson.NumberText(c.Player.Value);
            texts[2] = c.Autopilot ? "true" : "false";
            texts[3] = ViewText(c.View);
            texts[4] = c.DetailShare == null ? null : JsJson.NumberText(c.DetailShare.Value);
            var held = new JsJson();
            HostOrders.Numbers(held, c.Held);
            texts[5] = held.Text;
            texts[6] = JsJson.Quoted(c.StandStill);
            texts[7] = c.Scene ? "true" : "false";
            texts[8] = StickText(c.Stick);
            texts[9] = WalkText(c.Walk);
            // (lane pace: the level a large battle was stepped at; 0, the simulation as it is, no key, as detailShare's undefined)
            texts[10] = c.Pace == 0 ? null : JsJson.NumberText(c.Pace);
            return texts;
        }

        /// <summary>`{ eye, ahead, half, at }` (pad.mjs command 281); a view with no `at` has none.</summary>
        private static string ViewText(View v)
        {
            if (v == null) return "null";
            var j = new JsJson().Open();
            HostOrders.Numbers(j.Key("eye"), v.Eye);
            HostOrders.Numbers(j.Key("ahead"), v.Ahead);
            j.Value("half", v.Half);
            if (v.At != null) HostOrders.Numbers(j.Key("at"), v.At);
            return j.Close().Text;
        }

        /// <summary>`{ keys, axes: { ahead, right }, running, throttle }` (pad.mjs command 282).</summary>
        private static string StickText(SimStick s)
        {
            if (s == null) return "null";
            var j = new JsJson().Open();
            Strings(j.Key("keys"), s.Keys);
            j.Object("axes");
            HostOrders.Numbers(j.Key("ahead"), s.Ahead);
            HostOrders.Numbers(j.Key("right"), s.Right);
            j.Close();
            return j.Value("running", s.Running).Value("throttle", s.Throttle).Close().Text;
        }

        /// <summary>`{ keys, look, running }` (pad.mjs command 283).</summary>
        private static string WalkText(SimWalk w)
        {
            if (w == null) return "null";
            var j = new JsJson().Open();
            Strings(j.Key("keys"), w.Keys);
            HostOrders.Numbers(j.Key("look"), w.Look);
            return j.Value("running", w.Running).Close().Text;
        }

        private static void Strings(JsJson j, List<string> values)
        {
            j.OpenArray();
            for (int i = 0; i < values.Count; i++) j.String(values[i]);
            j.CloseArray();
        }

        /// <summary>A JSON value written back as JSON (a tick's action, kept as the page sent it).</summary>
        public static string Json(DataNode v)
        {
            var j = new JsJson();
            Write(j, v);
            return j.Text;
        }

        private static void Write(JsJson j, DataNode v)
        {
            if (v.IsNull) j.Null();
            else if (v.IsBool) j.Bool(v.Bool());
            else if (v.IsNumber) j.Number(v.Number());
            else if (v.IsString) j.String(v.Text());
            else if (v.IsArray)
            {
                j.OpenArray();
                for (int i = 0; i < v.Items.Count; i++) Write(j, v.Items[i]);
                j.CloseArray();
            }
            else
            {
                j.Open();
                foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
                {
                    j.Key(member.Key);
                    Write(j, member.Value);
                }
                j.Close();
            }
        }
    }
}
