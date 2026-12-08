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
        // `orders.actions ?? []` and `orders.evasions?.length ?? 0` read them.
        /// <summary>`orders.actions`: the special actions asked for (ACTIONS' names: 'finish', 'art', 'swapWeapon' ...), done in directFighter.</summary>
        public List<string> Actions;
        /// <summary>`orders.evasions`: one entry per evasion asked for (a guard tapped); only their count is read.</summary>
        public List<double> Evasions;
        /// <summary>`orders.holds`: the places a press was held at ([x, y, z]), each pressHeld in directFighter.</summary>
        public List<double[]> Holds;
        /// <summary>`orders.stepOut`: step out asked for (E), the whole-body evasion; null where never asked.</summary>
        public bool? StepOut;
        /// <summary>`orders.autoCharged`: autoCharge's last man; null where none.</summary>
        public ControlAutoCharged AutoCharged;
    }

    /// <summary>`fighter.orderPin` (control.js:1162): the man a press held is to hold down, `{ target, until }`.</summary>
    public sealed class ControlPinOrder
    {
        public double Target;
        public double Until;
    }

    /// <summary>
    /// The keys control.js lays on a fighter that the engine's Fighter has no field for (its census was made from fights nobody played):
    /// `orderCombo`, `orderComboZone`, `orderComboAt`, `orderAt` (control.js attack, padAttack, continueCombo), `orderPickup` (doAction,
    /// goPickUp) and `offerWrestle` (main.js's yard lesson, read by contextAction). Only control.js reads them; finisher.js:462 writes
    /// `orderPickup = null` (FinisherPending.ClearOrderPickup does nothing in C#: findings/b1b.md). Kept beside the orders by
    /// <see cref="ControlPlay"/>, a man's own; the engine never sees them, as it never reads them.
    /// </summary>
    public sealed class ControlFighterKeys
    {
        /// <summary>The rest of a combination (null where none; undefined until first set reads the same).</summary>
        public List<string> OrderCombo;
        public string OrderComboZone;
        public double[] OrderComboAt;
        /// <summary>When the last order was thrown (null: undefined, `?? -Infinity`).</summary>
        public double? OrderAt;
        /// <summary>The debris id to pick up (null: none, or undefined).</summary>
        public double? OrderPickup;
        public bool OfferWrestle;
    }
}
