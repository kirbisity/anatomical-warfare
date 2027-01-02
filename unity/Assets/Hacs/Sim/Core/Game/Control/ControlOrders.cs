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
        /// <summary>(The port's own, duel-feel.) Its button still down (the pad's: HostPad lays it and takes it off as the key comes up): a button held counts as pressed, so it is not forgotten.</summary>
        public bool Held;
        /// <summary>The key that holds it (the pad's own note; not kept in a recording).</summary>
        public string HeldBy;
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
        /// <summary>`charge.late` (riding.js:1062): written only on the reins-free path when a blow is made at once all the same (true if it was thrown, false if not); null where the key is absent.</summary>
        public bool? Late;
    }

    /// <summary>`orders.execute` (control.js:890): the execution asked for, `{ target, at }`.</summary>
    public sealed class ControlExecute
    {
        public int Target;
        public double At;
    }

    /// <summary>`orders.autoCharged` (control.js:998): the man a blow was last readied at by autoCharge, `{ at, target }`.</summary>
    public sealed class ControlAutoCharged
    {
        public double At;
        public int Target;
    }

    /// <summary>
    /// control.js:167 newOrders()'s object: `{ lock: null, stick: null, keyStick: null, guard: false, jump: false, requests: [], runBroken: false,
    /// winded: false, runSteer: { bend: 0 }, charge: null, charged: null, spacing: false, artAskedUntil: 0, circle: null, execute: null }`.
    /// </summary>
    public sealed class ControlOrders
    {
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

        // The keys the page lays on the orders beyond newOrders' (B1b): null where the orders do not have the key (undefined), as the source's
        // `orders.actions ?? []` and `orders.evasions?.length ?? 0` read them. Properties, not fields: the fields are newOrders' own keys in
        // its order (ControlGoldenTests.NewOrdersHasTheSourcesKeysInItsOrder), and these are not among them.
        /// <summary>`orders.actions`: the special actions asked for (ACTIONS' names: 'finish', 'art', 'swapWeapon' ...), done in directFighter.</summary>
        public List<string> Actions { get; set; }
        /// <summary>`orders.evasions`: one entry per evasion asked for (a guard tapped); only their count is read.</summary>
        public List<double> Evasions { get; set; }
        /// <summary>`orders.holds`: the places a press was held at ([x, y, z]), each pressHeld in directFighter.</summary>
        public List<double[]> Holds { get; set; }
        /// <summary>`orders.stepOut`: step out asked for (E), the whole-body evasion; null where never asked.</summary>
        public bool? StepOut { get; set; }
        /// <summary>`orders.autoCharged`: autoCharge's last man; null where none.</summary>
        public ControlAutoCharged AutoCharged { get; set; }

        // The port's own (duel-feel): what a button pressed while his body is in a blow needs, so that it is not lost.
        /// <summary>The last time his body was not his to begin a blow with (a stroke of his going, carried on by one that met nothing, a rush): a blow asked for is kept until `bufferSeconds` after it.</summary>
        public double FreeSince { get; set; }
        /// <summary>The guard as it was the step before (its press is the change).</summary>
        public bool GuardWas { get; set; }
        /// <summary>The time the guard was pressed during a stroke of his own past its wind-up: raised the moment the stroke is over; null where none is owed.</summary>
        public double? GuardOwed { get; set; }
    }

    // (The keys control.js lays on a fighter, orderPin, orderCombo, orderComboZone, orderComboAt, orderAt, orderPickup and offerWrestle, are the
    // census' since B1b-2: Fighter's fields, read and written there.)
}
