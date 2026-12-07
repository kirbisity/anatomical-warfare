// The player's orders (src/control.js:166 newOrders, slice B1a): the keys newOrders makes, in its order, typed. The sidecar sends orders as "fields over
// newOrders()" (Tools~/live/PROTOCOL.md), so this shape is a contract. Not in the world's census or the codec: where the orders are saved is B1b's
// question. Keys the page lays on the orders beyond newOrders' (control.js reads `actions`, `evasions`, `holds`, `stepOut`, `autoCharged`) are B1b's.
using System.Collections.Generic;

namespace Hacs.Game.Control
{
    /// <summary>`orders.stick` and `orders.keyStick` (control.js:176 keyStick's result): a way on the floor [x, z] (unit) and the stick's throw (0..1).</summary>
    public sealed class ControlStickInput
    {
        public double[] Dir;
        public double Amount;
    }

    /// <summary>
    /// An attack asked for (`orders.requests[]`): the keys control.js reads of one (`move`, `zone`, `strength`, `line`, `point`, `target`, `readied`) and
    /// `at`, the time it was asked (fightui's push). Who fills it and how is B1b's.
    /// </summary>
    public sealed class ControlRequest
    {
        public string Move;
        public string Zone;
        public string Strength;
        public double At;
        public int? Target;
        public string Line;
        public double[] Point;
        public bool? Readied;
    }

    /// <summary>`orders.circle` (control.js:438): the ring the player's horse rides round his man.</summary>
    public sealed class ControlCircle
    {
        public int Target;
        public double Radius;
        public double Turn;
    }

    /// <summary>`orders.charge` and `orders.charged` (control.js:956, :964): a rider's charge at a man, in the source's key order.</summary>
    public sealed class ControlCharge
    {
        public int Target;
        public string Move;
        public string Zone;
        public bool Reins;
        public string Phase;
        public bool Struck;
        public double? StruckAt;
        public double At;
        public string End;
    }

    /// <summary>`orders.execute` (control.js:890): the execution asked for, `{ target, at }`.</summary>
    public sealed class ControlExecute
    {
        public int Target;
        public double At;
    }

    /// <summary>
    /// control.js:167 newOrders()'s object: `{ lock: null, stick: null, keyStick: null, guard: false, jump: false, requests: [], runBroken: false,
    /// winded: false, runSteer: { bend: 0 }, charge: null, charged: null, spacing: false, artAskedUntil: 0, circle: null, execute: null }`.
    /// </summary>
    public sealed class ControlOrders
    {
        /// <summary>The source's keys, in newOrders' order.</summary>
        public static readonly string[] Keys =
            { "lock", "stick", "keyStick", "guard", "jump", "requests", "runBroken", "winded", "runSteer", "charge", "charged", "spacing", "artAskedUntil", "circle", "execute" };

        /// <summary>The man locked on (a fighter's id), or null.</summary>
        public int? Lock;
        public ControlStickInput Stick;
        public ControlStickInput KeyStick;
        public bool Guard;
        public bool Jump;
        public List<ControlRequest> Requests = new List<ControlRequest>();
        public bool RunBroken;
        public bool Winded;
        public RunSteerState RunSteer = new RunSteerState();
        public ControlCharge Charge;
        public ControlCharge Charged;
        public bool Spacing;
        public double ArtAskedUntil;
        public ControlCircle Circle;
        public ControlExecute Execute;
    }
}
