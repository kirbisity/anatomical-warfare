// src/control.js's attacks (slice B1b), line for line: the move that answers a request (chooseAttack, LINE_ZONE), whom it goes at (attackMark,
// chargeTarget, lockCandidate), the finisher and the execution asked for (finishOnAttack, EXECUTION_ASKED_JOULES, askExecution,
// carryOutExecution), the low blow (lowOnAttack), a key's strike (swingAt), the requests carried out (attack, padReach, runStrikeWaits,
// padAttack, closingBy, continueCombo), and a press held (pressHeld, goPin).
// The rider's: chargeOrder and autoCharge are whole (B5t); riding.js saddleBlowAt, closeIn and chargeAt are ControlFns.Charge.cs.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    /// <summary>control.js:699 chooseAttack's `{ move, zone, heavy, combo, reaches }`.</summary>
    public sealed class AttackChoice
    {
        public string Move;
        public string Zone;
        public bool Heavy;
        public string[] Combo;
        public bool Reaches;
    }

    public static partial class ControlFns
    {
        // ---- control.js:685 LINE_ZONE -------------------------------------------------------------------------------------------------------

        /// <summary>LINE_ZONE[line]: { high: 'head', mid: 'body', low: 'legs', close: 'body', lunge: 'body' }; null for any other line.</summary>
        private static string LineZone(string line)
        {
            switch (line)
            {
                case "high": return "head";
                case "mid": return "body";
                case "low": return "legs";
                case "close": return "body";
                case "lunge": return "body";
                default: return null;
            }
        }

        private static bool Includes(string[] list, string item) => list != null && Array.IndexOf(list, item) >= 0;

        private static WeaponSpec HeldSpec(Fighter fighter) => fighter.Weapon?.Held ?? false ? fighter.Weapon.Spec : null;

        // A weapon spec as moves.js reads it (moveRange): the AI's adapter (AiFns.MoveWeaponOf), or none.
        private static IMoveWeapon MoveWeaponOf(WeaponSpec spec) => spec == null ? null : new AiFns.MoveWeaponOf(spec);

        // ---- control.js:699 chooseAttack ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The move that answers an attack request: a `line` (high, mid, low, close, lunge) and a `strength` (quick, heavy, combo). Among the moves
        /// his style has, with his weapon, his limbs and from where he stands. Null when he has none.
        /// </summary>
        public static AttackChoice ChooseAttack(World world, Fighter fighter, Fighter opponent, string line, string strength = "quick", double[] at = null, TapSpot tap = null)
        {
            Tables t = world.Tables;
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            if (style == null || (opponent == null && at == null)) return null;
            // Tapped off him (tapAround): a cut from that side, or from above, among all he can make (his blows from the other side too:
            // moves.js tapAttacks, each as often as the blow it is made from); none there, as any tap.
            if (tap != null && tap.Off)
            {
                var swings = new List<string>();
                foreach (string name in t.Moves.TapAttacks(fighter.Style)) // js-for-of (filter: a copy)
                {
                    MoveSpec spec = MoveOf(t, name);
                    if (spec?.Kind == "strike" && spec.Mode != "thrust" && spec.Path != "aim" && t.Moves.BlowSide(spec) == tap.Side && !(spec.Reach == "weapon" && !(fighter.Weapon?.Held ?? false)) && !LimbLost(t, fighter, spec)) swings.Add(name);
                }
                if (swings.Count > 0)
                {
                    double Weight(string name)
                    {
                        if (style.Attacks != null && style.Attacks.TryGetValue(name, out double own)) return own;
                        string mirror = MoveOf(t, name).MirrorOf;
                        if (mirror != null && style.Attacks != null && style.Attacks.TryGetValue(mirror, out double mirrored)) return mirrored;
                        return 0.1;
                    }
                    string tapZone = tap.Over ? "head" : LineZone(line) ?? "body";
                    var scoredTaps = new List<ScoredAttack>();
                    foreach (string name in swings) scoredTaps.Add(new ScoredAttack { Name = name, Score = JsMath.Sqrt(Weight(name)) * (Includes(MoveOf(t, name).Zones, tapZone) ? 1 : 0.35) }); // js-for-of (map: a copy)
                    double bestTap = double.NegativeInfinity;
                    foreach (ScoredAttack entry in scoredTaps) bestTap = Js.Max(bestTap, entry.Score); // js-for-of (control.js:713 Math.max(...map): a copy)
                    var nearTaps = new List<ScoredAttack>();
                    foreach (ScoredAttack entry in scoredTaps) if (entry.Score >= bestTap * 0.85) nearTaps.Add(entry); // js-for-of (control.js:714 filter: a copy)
                    string picked = nearTaps[(int)Math.Floor(world.Rng.Next() * nearTaps.Count)].Name;
                    MoveSpec pickedSpec = MoveOf(t, picked);
                    return new AttackChoice
                    {
                        Move = picked,
                        Zone = Includes(pickedSpec.Zones, tapZone) ? tapZone : pickedSpec.Zones[0],
                        Heavy = strength == "heavy",
                        Combo = strength == "combo" ? ComboAfter(style, picked, new List<ScoredAttack>()) : null,
                        Reaches = true,
                    };
                }
            }
            WeaponSpec held = HeldSpec(fighter);
            double[] hips = Pelvis(fighter);
            double[] mark = opponent != null ? Pelvis(opponent) : at;
            double distance = JsMath.Hypot(mark[0] - hips[0], mark[2] - hips[2]);
            double headRadius = opponent?.Body.Lengths.HeadRadius ?? fighter.Body.Lengths.HeadRadius;
            string zone = LineZone(line) ?? "body";
            // `{ ...(clinch ? {} : style.attacks), ...(clinch ? style.clinchStrikes ?? {} : {}) }`, then the knee in a clinch.
            var poolNames = new List<string>();
            var poolWeights = new List<double>();
            OrderedMap<string, double> from = fighter.Clinch != null ? style.ClinchStrikes : style.Attacks;
            if (from != null)
                foreach (KeyValuePair<string, double> entry in from) // js-for-of (spread: a copy)
                {
                    poolNames.Add(entry.Key);
                    poolWeights.Add(entry.Value);
                }
            if (fighter.Clinch != null && style.Attacks != null && style.Attacks.TryGetValue("knee", out double knee) && knee != 0 && !double.IsNaN(knee))
            {
                int place = poolNames.IndexOf("knee");
                if (place >= 0) poolWeights[place] = knee;
                else
                {
                    poolNames.Add("knee");
                    poolWeights.Add(knee);
                }
            }
            var scored = new List<ScoredAttack>();
            for (int i = 0; i < poolNames.Count; i++) // js-for-of Object.entries(pool)
            {
                string name = poolNames[i];
                double weight = poolWeights[i];
                MoveSpec spec = MoveOf(t, name);
                if (spec == null || weight <= 0) continue;
                if (spec.Kind == "rush")
                {
                    if (line == "lunge" && fighter.Clinch == null && opponent != null) scored.Add(new ScoredAttack { Name = name, Score = 1.2, Reaches = true, Spec = spec });
                    continue;
                }
                if (spec.Kind == "shoot")
                {
                    if (line == "low" && fighter.Clinch == null && opponent != null && Grappling.Shootable(t, fighter, opponent)) scored.Add(new ScoredAttack { Name = name, Score = 1.3, Reaches = true, Spec = spec });
                    continue;
                }
                if (spec.Kind == "clinch")
                {
                    if (line == "close" && fighter.Clinch == null && opponent != null && V3.Length(V3.Sub(Fighters.Point(opponent.X, P.Neck), Fighters.Point(fighter.X, P.Neck))) < (fighter.Body.Reach ?? double.NaN) * t.Config.World.Clinch.Range) scored.Add(new ScoredAttack { Name = name, Score = 1.5, Reaches = true, Spec = spec });
                    continue;
                }
                if (spec.Kind != "strike" || (spec.Reach == "weapon" && held == null) || (spec.Bash == true && fighter.Shield == null) || LimbLost(t, fighter, spec)) continue;
                // A gun or bow is aimed at the body or the head; the lines low and close mean nothing to it.
                double reach = Moves.MoveRange(spec, fighter.Body, MoveWeaponOf(held)) + headRadius;
                bool reaches = distance <= reach + (spec.Step ?? 0) * 0.12;
                double score = JsMath.Sqrt(weight);
                score *= Includes(spec.Zones, zone) ? 1 : zone == "legs" ? 0.15 : 0.35;
                if (line == "close") score *= Js.Min(2, 1 / Js.Max(0.3, reach));
                if (line == "lunge") score *= 0.3 + (spec.Step ?? 0);
                if (strength == "heavy") score *= 0.5 + (spec.Mass?.Body ?? 0.05) * 6 + (spec.Cost ?? double.NaN) * 8;
                else score *= 1 / Js.Max(0.3, spec.Duration ?? double.NaN);
                if (!reaches && line != "lunge") score *= 0.4;
                scored.Add(new ScoredAttack { Name = name, Score = score, Reaches = reaches, Spec = spec });
            }
            if (scored.Count == 0) return null;
            double best = double.NegativeInfinity;
            foreach (ScoredAttack entry in scored) best = Js.Max(best, entry.Score); // js-for-of (control.js:758 Math.max(...map): a copy)
            // Among the near-best, any: a little variety, as a fighter's own hands would give.
            var near = new List<ScoredAttack>();
            foreach (ScoredAttack entry in scored) if (entry.Score >= best * 0.85) near.Add(entry); // js-for-of (control.js:760 filter: a copy)
            ScoredAttack chosen = near[(int)Math.Floor(world.Rng.Next() * near.Count)];
            MoveSpec chosenSpec = chosen.Spec;
            string aim = chosenSpec.Zones != null ? (Includes(chosenSpec.Zones, zone) ? zone : chosenSpec.Zones[0]) : null;
            string[] combo = null;
            if (strength == "combo" && chosenSpec.Kind == "strike") combo = ComboAfter(style, chosen.Name, scored);
            return new AttackChoice { Move = chosen.Name, Zone = aim, Heavy = strength == "heavy" && chosenSpec.Kind == "strike", Combo = combo, Reaches = chosen.Reaches };
        }

        // ---- control.js:832 attackMark ------------------------------------------------------------------------------------------------------

        /// <summary>The man an attack goes at: his enemy (locked on, or engaged), else whoever stands nearest within reach, else his enemy anyway.</summary>
        public static Fighter AttackMark(ControlTables c, World world, Fighter fighter, ControlOrders orders, Fighter opponent)
        {
            double engaged = fighter.Mount != null ? c.Control.ChargeWithin : c.Control.FoeEngaged;
            if (opponent != null && (orders.Lock != null || ReachBetween(fighter, opponent) <= engaged)) return opponent;
            return IntentFns.NearestAnyone(world, fighter, c.Control.AnyoneWithin) ?? opponent;
        }

        // ---- control.js:842 chargeTarget ----------------------------------------------------------------------------------------------------

        /// <summary>The man a tap on horseback picks to charge (a request's `target`): an enemy on his feet within CONTROL.chargeWithin; on foot, never.</summary>
        public static Fighter ChargeTarget(ControlTables c, World world, Fighter fighter, int? id)
        {
            Fighter man = id == null ? null : (id.Value >= 0 && id.Value < world.Fighters.Count ? world.Fighters[id.Value] : null);
            if (fighter.Mount == null || man == null || man == fighter || !IntentFns.Hostile(man, fighter) || !IntentFns.InFight(man) || man.State != "up") return null;
            return ReachBetween(fighter, man) <= c.Control.ChargeWithin ? man : null;
        }

        // ---- control.js:849 lockCandidate ---------------------------------------------------------------------------------------------------

        /// <summary>The man Lock takes: the enemy he is on (`foe`), else the nearest man of any side within `lockAnyoneWithin` m; null if none.</summary>
        public static Fighter LockCandidate(ControlTables c, World world, Fighter fighter, Fighter foe) => foe ?? IntentFns.NearestAnyone(world, fighter, c.Control.LockAnyoneWithin);

        // ---- control.js:865 finishOnAttack --------------------------------------------------------------------------------------------------

        /// <summary>An attack asked for while a man lies helpless within reach (and none stands on him): the finisher instead. True if it began.</summary>
        public static bool FinishOnAttack(ControlPlay k, World world, Fighter fighter, ControlOrders orders)
        {
            // (A man broken open before him by his big deflect: the attack is the execution, whatever his hands are doing: askExecution.)
            if (AskExecution(k, world, fighter, orders)) return true;
            if (fighter.Punch != null) return false;
            double tapReach = k.Ai.Finisher.Finisher.TapReach;
            Fighter prey = FinisherFns.FinishTarget(k.Ai, world, fighter, new FinishTargetOptions { Locked = orders.Lock, Range = tapReach });
            // (Lying down, or standing broken open by his big deflect: executable.)
            return prey != null && (prey.State == "down" || FinisherFns.Executable(world, prey)) && FinisherFns.StartFinisher(k.Ai, world, fighter, prey, new StartFinisherOptions { Range = tapReach });
        }

        // ---- control.js:875 EXECUTION_ASKED_JOULES ------------------------------------------------------------------------------------------

        /// <summary>The parry's ring when an execution is asked for (askExecution): as hard a meeting as a firm deflect (sfx/sampled.js PLAYER_DEFLECT.joules).</summary>
        public const double ExecutionAskedJoules = 150;

        // ---- control.js:882 askExecution ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Any attack asked for while a man stands broken open by his big deflect within reach (finisher.js executionOffered): the execution, his
        /// order (`orders.execute`) until it is carried out. True if it was asked for.
        /// </summary>
        public static bool AskExecution(ControlPlay k, World world, Fighter fighter, ControlOrders orders)
        {
            Fighter man = FinisherFns.ExecutionOffered(k.Ai, world, fighter, new ExecutionOfferedOptions { Locked = orders.Lock });
            if (man == null) return false;
            // Heard the moment it is asked: the parry's ring (soundEvent 'clash' { at, speed, a, b, mass, deflect, byPlayer, big, energy }), once.
            if (orders.Execute == null && fighter.Player == true && world.Ear != null)
                SoundLog.SoundEvent(world, "clash", Fighters.Point(fighter.X, P.RHand), SoundLog.Data(new Sound
                {
                    Speed = 6, A = "blade", B = "blade", Mass = fighter.Weapon?.Spec?.Mass ?? 1, Deflect = true, ByPlayer = JsValue.Of(true), Big = JsValue.Of(false),
                    Energy = ExecutionAskedJoules,
                }, "at", "speed", "a", "b", "mass", "deflect", "byPlayer", "big", "energy"));
            orders.Execute = new ControlExecute { Target = (int)man.Id, At = world.Time };
            orders.Requests.Clear();
            return true;
        }

        // ---- control.js:899 carryOutExecution -----------------------------------------------------------------------------------------------

        /// <summary>The execution asked for, begun as soon as his body lets him; given up once the man is no longer open. True once begun.</summary>
        private static bool CarryOutExecution(ControlPlay k, World world, Fighter fighter, ControlOrders orders)
        {
            ControlExecute order = orders.Execute;
            Fighter man = order != null && order.Target >= 0 && order.Target < world.Fighters.Count ? world.Fighters[order.Target] : null;
            if (man == null) return false;
            if (FinisherFns.StartExecution(k.Ai, world, fighter, man, new StartExecutionOptions { Asked = true }))
            {
                orders.Execute = null;
                orders.Requests.Clear();
                return true;
            }
            if (man.State != "up" || world.Time > Js.Max(order.At, man.ExecutableUntil ?? double.NegativeInfinity) + k.Ai.Finisher.Finisher.Execute.AskedFor) orders.Execute = null;
            return false;
        }

        // ---- control.js:916 lowOnAttack -----------------------------------------------------------------------------------------------------

        /// <summary>An attack asked for at a man low before him (lowstrike.js), within a few steps: made at his body as it lies. True if it began.</summary>
        public static bool LowOnAttack(World world, Fighter fighter, Fighter mark, string move, bool heavy = false)
        {
            if (fighter.Punch != null || fighter.Mount != null) return false;
            return LowStrikeFns.StartLowStrike(world, fighter, LowStrikeFns.LowTarget(world, fighter, mark), move, heavy);
        }

        // ---- control.js:925 swingAt ---------------------------------------------------------------------------------------------------------

        /// <summary>A strike thrown by a key: at his enemy, or with none near at whoever stands nearest within reach, or into the air. Whether it was thrown.</summary>
        public static bool SwingAt(ControlPlay k, World world, Fighter fighter, ControlOrders orders, string name, string zone)
        {
            ControlTables c = k.C;
            Tables t = world.Tables;
            if (FinishOnAttack(k, world, fighter, orders)) return true;
            Fighter mark = AttackMark(c, world, fighter, orders, Arms.OpponentFor(world, fighter));
            if (MoveOf(t, name)?.Kind == "strike" && LowOnAttack(world, fighter, mark, name)) return true;
            MoveSpec spec = MoveOf(t, name);
            if (ChargeOrder(k, world, fighter, orders, mark, name, zone)) return true;
            if (spec?.Kind != "strike") return IntentFns.ThrowPunch(world, fighter, name, zone);
            if (mark != null && (IntentFns.Hostile(mark, fighter) || (orders.Lock != null && orders.Lock.Value == mark.Id))) return IntentFns.ThrowPunch(world, fighter, name, zone);
            if (mark != null)
            {
                fighter.FaceAt = new FaceAt { At = Pelvis(mark), Until = world.Time + c.Control.FaceSeconds };
                return IntentFns.ThrowPunch(world, fighter, name, zone, at: Arms.AimPoint(t, world.Memo, mark, zone));
            }
            return IntentFns.ThrowPunch(world, fighter, name, zone, at: AirAhead(fighter, zone));
        }

        // ---- control.js:950 chargeOrder -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// On horseback, an attack asked for at an enemy on his feet is a charge at him (riding.js chargeAt): the rider turns his horse, rides him
        /// down on the line that passes him on the weapon side, makes his blow as they pass, rides on through, wheels round to face him, and hands
        /// the reins back. Asked for while he steers himself (the stick or keys held), the reins stay his and only the blow is readied. A man near
        /// and the horse slow (riding.js closeIn) is not charged: the horse is brought round and stepped in ('close'). A bow or a gun is not
        /// charged with. True if ordered. On foot, false.
        /// </summary>
        public static bool ChargeOrder(ControlPlay k, World world, Fighter fighter, ControlOrders orders, Fighter man, string move, string zone)
        {
            ControlTables c = k.C;
            MoveSpec spec = MoveOf(world.Tables, move);
            if (fighter.Mount == null || man == null || man.State != "up" || !IntentFns.Hostile(man, fighter) || spec?.Kind != "strike" || spec.Path == "aim") return false;
            // A man already within the blow's reach in a mêlée (the horse at a walk by him, or standing): the blow at once, no charge
            // (riding.js saddleBlowAt); kept as a charge struck, the reins his, so that it is steered on to him as it goes (chargeAt).
            if (SaddleBlowAt(k, world, fighter, man, move, zone))
            {
                orders.Charge = new ControlCharge { Target = man.Id, Move = move, Zone = zone, Reins = false, Phase = "charge", Struck = true, StruckAt = world.Time, At = world.Time, End = null };
                return true;
            }
            // (Steering him himself, the stick or the keys held, he keeps the reins: only the blow is readied for the pass.)
            ControlStickInput held = orders.Stick ?? orders.KeyStick;
            bool reins = !(held != null && held.Amount >= c.Control.Stick.DeadZone);
            // A man near and the horse slow, out of reach (riding.js closeIn): the horse brought round and stepped in to him, not charged.
            string phase = reins && CloseIn(k, world, fighter, man, move) ? "close" : "charge";
            orders.Charge = new ControlCharge { Target = man.Id, Move = move, Zone = zone, Reins = reins, Phase = phase, Struck = false, StruckAt = null, At = world.Time, End = null };
            return true;
        }

        // ---- control.js:973 autoCharge ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The player riding into an enemy of his own steering: the nearest enemy on his feet before him (inRiderArc), that the horse will reach
        /// within CONTROL.autoCharge `within` s at the pace it goes, has a blow readied at him for the pass (chargeOrder, the reins left in the
        /// player's hands), at a canter or faster; once a man, until he is past.
        /// </summary>
        private static void AutoCharge(ControlPlay k, World world, Fighter fighter, ControlOrders orders)
        {
            ControlTables c = k.C;
            Horse horse = fighter.Mount;
            var spec = c.Control.AutoCharge;
            if (horse == null || fighter.State != "up" || fighter.Punch != null || fighter.Cooldown > 0 || horse.Speed < horse.Paces.Canter * spec.FromCanter) return;
            if (orders.AutoCharged != null && world.Time - orders.AutoCharged.At < spec.Again) return;
            StyleSpec style = Arms.StyleOf(world.Tables, fighter.Style);
            if (style == null || style.Ranged != null) return;
            double reach = horse.Speed * spec.Within + spec.Reach;
            Fighter best = null;
            double bestApart = double.PositiveInfinity;
            foreach (Fighter man in world.Fighters) // js-for-of
            {
                if (man.State != "up" || !IntentFns.Hostile(man, fighter) || man.Crawling == true) continue;
                double[] at = man.Mount != null ? new[] { man.Mount.At[0], 0, man.Mount.At[1] } : Pelvis(man);
                double apart = JsMath.Hypot(at[0] - horse.At[0], at[2] - horse.At[1]);
                // (Before him, as he rides: not the man he is already abreast of on his sword side.)
                if (apart > reach || apart >= bestApart || !RiderReach.InRiderArc(world.Tables, fighter, at, null)) continue;
                best = man;
                bestApart = apart;
            }
            if (best == null) return;
            string move = ChooseAttack(world, fighter, best, best.Mount != null ? "mid" : "high", "heavy")?.Move;
            if (move == null) return;
            // (The man and his part as a tap would choose them; the pass's own timing and steering of the blow do the rest: riding.js chargeAt.)
            if (ChargeOrder(k, world, fighter, orders, best, move, best.Mount != null ? "body" : "head"))
            {
                orders.Charge.Reins = false;
                orders.AutoCharged = new ControlAutoCharged { At = world.Time, Target = best.Id };
            }
        }

        // ---- control.js:1007 attack ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Carry out the first attack asked for: thrown at once, wherever it is aimed, a man there or not (kept a moment only while the hands are
        /// busy). A request carries `point` (a place in the world) or a `line` (at his man).
        /// </summary>
        private static void Attack(ControlPlay k, World world, Fighter fighter, ControlOrders orders, Fighter opponent)
        {
            ControlTables c = k.C;
            Tables t = world.Tables;
            List<ControlRequest> requests = orders.Requests;
            // (The port's own, duel-feel.) A button pressed while his body is in a blow is not lost: the web kept a blow asked for `bufferSeconds`
            // (0.35 s) from the press, and a blade's stroke lasts 0.4 to 1 s and carries him on after it if it met nothing, so a press in the first
            // half of a blow was forgotten before he could make it. Kept now until `bufferSeconds` after his body is his again; of several
            // presses the last is the one he means; a button still down counts as pressed.
            bool busy = fighter.State == "up" && (fighter.Punch != null || fighter.Rush != null || fighter.Committed > 0);
            if (busy) orders.FreeSince = world.Time;
            while (requests.Count > 1 && !(requests[0].Strength == "combo" && fighter.Punch != null)) requests.RemoveAt(0);
            while (requests.Count > 0 && !requests[0].Held
                && world.Time - Js.Max(requests[0].At, orders.FreeSince) > (requests[0].Readied == true ? c.Control.RunStrike.WaitSeconds : c.Control.BufferSeconds)) requests.RemoveAt(0);
            ControlRequest request = requests.Count > 0 ? requests[0] : null;
            if (request == null) return;
            // A man broken open before him by his big deflect: the attack is the execution, whatever he is doing (askExecution).
            if (AskExecution(k, world, fighter, orders)) return;
            // A second tap while the first is still going: the rest of a combination after it.
            if (request.Strength == "combo" && fighter.Punch != null && world.Time - (fighter.OrderAt ?? double.NegativeInfinity) < c.Control.ComboWithin)
            {
                StyleSpec style = Arms.StyleOf(t, fighter.Style);
                fighter.OrderCombo = new List<string>(ComboAfter(style, fighter.Punch.TypeValue, new List<ScoredAttack>()) ?? new[] { fighter.Punch.TypeValue });
                fighter.OrderComboZone = fighter.Punch.Zone;
                fighter.JsSet("orderComboZone");
                fighter.OrderComboAt = request.Point;
                fighter.JsSet("orderComboAt");
                requests.RemoveAt(0);
                return;
            }
            // (Carried on by a stroke that met nothing, physics.js overswing, he can begin none: the blow asked for waits for him, as it does for a stroke going.)
            if (fighter.Punch != null || fighter.Rush != null || fighter.Pickup != null || fighter.Pin != null || fighter.State != "up" || fighter.Committed > 0) return;
            // A man helpless on the floor within reach, and none on his feet on him: the attack is the finisher (finisher.js).
            if (FinishOnAttack(k, world, fighter, orders))
            {
                requests.RemoveAt(0);
                return;
            }
            // (A man tapped from the saddle, far off: the charge is at him.)
            opponent = ChargeTarget(c, world, fighter, request.Target) ?? AttackMark(c, world, fighter, orders, opponent);
            // A man low before him (on the floor, getting up, on his knees): the blow goes down to his body as it lies.
            if (request.Point == null && (string.IsNullOrEmpty(request.Move) || MoveOf(t, request.Move)?.Kind == "strike"))
            {
                string wanted = request.Move ?? ChooseAttack(world, fighter, opponent, request.Line ?? "mid", request.Strength ?? "quick")?.Move;
                if (!string.IsNullOrEmpty(wanted) && LowOnAttack(world, fighter, opponent, wanted, request.Strength == "heavy"))
                {
                    requests.RemoveAt(0);
                    return;
                }
            }
            if (!string.IsNullOrEmpty(request.Move))
            {
                if (RunStrikeWaits(c, world, fighter, request, opponent)) return;
                if (!ChargeOrder(k, world, fighter, orders, opponent, request.Move, request.Zone)) PadAttack(k, world, fighter, request, opponent);
                requests.RemoveAt(0);
                return;
            }
            // (With nobody to strike at, the blow still goes: into the air before him, at the height of its line.)
            double[] aim = request.Point ?? (opponent != null ? null : AirAhead(fighter, request.Line == "low" ? "legs" : request.Line == "high" ? "head" : "body", 1));
            Fighter man = aim != null ? IntentFns.ManNear(world, fighter, aim, t.Config.World.AimedAtWithin) : opponent;
            string line = aim != null ? LineFor(c, fighter, aim, man) : request.Line;
            TapSpot tap = aim != null && man != null ? TapAround(c, fighter, aim, man) : null;
            AttackChoice chosen = ChooseAttack(world, fighter, man, line, request.Strength ?? "quick", aim, tap);
            requests.RemoveAt(0);
            if (chosen == null || ChargeOrder(k, world, fighter, orders, man, chosen.Move, chosen.Zone)) return;
            if (aim != null) fighter.FaceAt = new FaceAt { At = aim, Until = world.Time + c.Control.FaceSeconds };
            // A rush or a clinch goes at the man; a strike at the place. (A man who is no enemy is struck at as the place he is.)
            // (Tapped off him: the cut is at him, at its zone; a point tapped on him goes there, or into the gap it was tapped beside.)
            MoveSpec spec = MoveOf(t, chosen.Move);
            double[] tapped = tap != null && tap.Off ? Arms.AimPoint(t, world.Memo, man, chosen.Zone) : aim != null && man != null && spec?.Mode == "thrust" ? PointAt(c, t, world.Memo, man, aim) : aim;
            double[] at = tapped ?? (man != null && !IntentFns.Hostile(man, fighter) ? Arms.AimPoint(t, world.Memo, man, chosen.Zone) : null);
            bool thrown = spec.Kind == "strike" ? IntentFns.ThrowPunch(world, fighter, chosen.Move, chosen.Zone, heavy: chosen.Heavy, at: at) : IntentFns.ThrowPunch(world, fighter, chosen.Move);
            if (thrown)
            {
                fighter.OrderCombo = chosen.Combo != null ? new List<string>(chosen.Combo) : null;
                fighter.JsSet("orderCombo");
                fighter.OrderComboZone = chosen.Zone;
                fighter.JsSet("orderComboZone");
                fighter.OrderComboAt = at;
                fighter.JsSet("orderComboAt");
                fighter.OrderAt = world.Time;
            }
        }

        // ---- control.js:1070 padReach -------------------------------------------------------------------------------------------------------

        /// <summary>The reach of a pad move at his man (m, hips to hips): the move's range, his head, a lunge's step (`step` false: in a run, the run is the step).</summary>
        private static double PadReach(ControlTables c, Fighter fighter, MoveSpec spec, bool step = true) =>
            Moves.MoveRange(spec, fighter.Body, MoveWeaponOf(HeldSpec(fighter))) + fighter.Body.Lengths.HeadRadius + (step ? (spec.Step ?? 0) * c.Control.PadStepReach : 0);

        // ---- control.js:1079 runStrikeWaits -------------------------------------------------------------------------------------------------

        /// <summary>A blow asked for in his run at an enemy ahead that he closes on (CONTROL.runStrike): true while it is readied.</summary>
        private static bool RunStrikeWaits(ControlTables c, World world, Fighter fighter, ControlRequest request, Fighter man)
        {
            MoveSpec spec = MoveOf(world.Tables, request.Move);
            if (fighter.RunMode != true || spec?.Kind != "strike" || spec.Path == "aim" || man == null || man.State != "up" || !IntentFns.Hostile(man, fighter)) return false;
            double closing = ClosingBy(fighter, man, spec);
            if (closing <= 0) return false;
            // (No lunge's step: the run carries him in, and closingBy has it.)
            bool waits = ReachBetween(fighter, man) > PadReach(c, fighter, spec, false) + closing;
            request.Readied = waits;
            return waits;
        }

        // ---- control.js:1094 padAttack ------------------------------------------------------------------------------------------------------

        /// <summary>A move from the pad: at his man if he is within its reach (a lunge's or a charge's further), else into the air before him.</summary>
        private static void PadAttack(ControlPlay k, World world, Fighter fighter, ControlRequest request, Fighter opponent)
        {
            ControlTables c = k.C;
            Tables t = world.Tables;
            MoveSpec spec = MoveOf(t, request.Move);
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            if (spec == null) return;
            double[] hips = Pelvis(fighter);
            double[] at = null;
            if (spec.Kind == "strike")
            {
                double reach = PadReach(c, fighter, spec);
                double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
                bool near = opponent != null && opponent.State == "up" && JsMath.Hypot(opponent.X[P.Pelvis * 3] - hips[0], opponent.X[P.Pelvis * 3 + 2] - hips[2]) <= reach + c.Control.PadSlack + ClosingBy(fighter, opponent, spec);
                // A gun fires at its man wherever he is; with nobody there, it fires ahead.
                if (!near && (spec.Path != "aim" || opponent == null))
                {
                    double height = request.Zone == "head" ? fighter.X[P.Head * 3 + 1] : request.Zone == "legs" ? hips[1] * 0.6 : fighter.X[P.Neck * 3 + 1] - 0.3;
                    // (In a run, the place he will be when the blow is out.)
                    double ahead = reach + ClosingBy(fighter, null, spec);
                    at = new[] { hips[0] + forward[0] * ahead, height, hips[2] + forward[2] * ahead };
                }
            }
            else if (opponent == null) return;
            string[] combo = request.Strength == "combo" && spec.Kind == "strike" ? ComboAfter(style, request.Move, new List<ScoredAttack>()) : null;
            // A man who is no enemy (a civilian, a team-mate) struck at: he turns to him.
            if (opponent != null && !IntentFns.Hostile(opponent, fighter)) fighter.FaceAt = new FaceAt { At = Pelvis(opponent), Until = world.Time + c.Control.FaceSeconds };
            // (He is thrown at as the place he is: throwPunch's own man is an enemy.)
            if (at == null && spec.Kind == "strike" && opponent != null && !IntentFns.Hostile(opponent, fighter)) at = Arms.AimPoint(t, world.Memo, opponent, request.Zone);
            // A blow from a side is wound up into that side first (CONTROL.padCoil), so that the player sees where it comes from.
            double side = t.Moves.BlowSide(spec);
            double coil = side != 0 && !double.IsNaN(side) && !(spec.Coil.HasValue && spec.Coil.Value != 0 && !double.IsNaN(spec.Coil.Value)) ? c.Control.PadCoil : 0;
            bool thrown = spec.Kind == "strike" ? IntentFns.ThrowPunch(world, fighter, request.Move, request.Zone, at: at, coil: coil) : IntentFns.ThrowPunch(world, fighter, request.Move);
            if (thrown)
            {
                fighter.OrderCombo = combo != null ? new List<string>(combo) : null;
                fighter.JsSet("orderCombo");
                fighter.OrderComboZone = request.Zone;
                fighter.JsSet("orderComboZone");
                fighter.OrderComboAt = at;
                fighter.JsSet("orderComboAt");
                fighter.OrderAt = world.Time;
            }
        }

        // ---- control.js:1132 closingBy ------------------------------------------------------------------------------------------------------

        /// <summary>How much nearer (m) a man comes (or, with none, how far on he goes) by the time a blow is out: the closing speed over that time.</summary>
        private static double ClosingBy(Fighter fighter, Fighter man, MoveSpec spec)
        {
            double[] at = Pelvis(fighter);
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] way = { forward[0], forward[2] };
            if (man != null)
            {
                double[] to = { man.X[P.Pelvis * 3] - at[0], man.X[P.Pelvis * 3 + 2] - at[2] };
                double length = JsMath.Hypot(to[0], to[1]);
                if (length > 1e-6) way = new[] { to[0] / length, to[1] / length };
            }
            double[] his = man?.RootVelocity ?? new double[] { 0, 0 };
            double closing = (fighter.RootVelocity[0] - his[0]) * way[0] + (fighter.RootVelocity[1] - his[1]) * way[1];
            return Js.Max(0, closing) * (spec.ExtendUntil ?? 0);
        }

        // ---- control.js:1147 continueCombo --------------------------------------------------------------------------------------------------

        /// <summary>The next strike of a combination, as soon as the last one is back.</summary>
        private static void ContinueCombo(ControlPlay k, World world, Fighter fighter)
        {
            if (fighter.OrderCombo == null || fighter.OrderCombo.Count == 0 || fighter.Punch != null || fighter.State != "up") return;
            string next = fighter.OrderCombo[0];
            fighter.OrderCombo.RemoveAt(0);
            if (!IntentFns.ThrowPunch(world, fighter, next, fighter.OrderComboZone, at: fighter.OrderComboAt)) { fighter.OrderCombo = null; fighter.JsSet("orderCombo"); }
        }

        // ---- control.js:1156 pressHeld ------------------------------------------------------------------------------------------------------

        /// <summary>A press held: a man down near where it points is held down; otherwise a shove (a shield's bash, or both hands).</summary>
        private static void PressHeld(ControlPlay k, World world, Fighter fighter, double[] at, ControlOrders orders)
        {
            ControlTables c = k.C;
            Tables t = world.Tables;
            // (Held on the fight with a man broken open before him, the press is the execution, as a tap is: askExecution.)
            if (orders != null && AskExecution(k, world, fighter, orders)) return;
            Fighter down = null;
            foreach (Fighter other in world.Fighters) // js-for-of (find: the predicate writes nothing)
                if (other.Corner != fighter.Corner && (other.State == "down" || other.State == "rising") && JsMath.Hypot(other.X[P.Pelvis * 3] - at[0], other.X[P.Pelvis * 3 + 2] - at[2]) < c.Control.PinFrom)
                {
                    down = other;
                    break;
                }
            if (down != null && world.Rules?.NoPins != true)
            {
                fighter.OrderPin = new OrderPin { Target = down.Id, Until = world.Time + c.Control.PinSeconds };
                return;
            }
            if (fighter.Punch != null || fighter.State != "up") return;
            fighter.FaceAt = new FaceAt { At = at, Until = world.Time + c.Control.FaceSeconds };
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            string push = fighter.Shield != null ? "shieldBash" : null;
            if (push == null)
            {
                if (style?.Attacks != null)
                    foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (find: the predicate writes nothing)
                        if (MoveOf(t, entry.Key)?.Push == true)
                        {
                            push = entry.Key;
                            break;
                        }
                push ??= "oshi";
            }
            // At his chest's height: a shove goes into the body, wherever the press pointed.
            IntentFns.ThrowPunch(world, fighter, push, "body", at: new[] { at[0], fighter.X[P.Neck * 3 + 1] - 0.25, at[2] });
        }

        // ---- control.js:1173 goPin ----------------------------------------------------------------------------------------------------------

        /// <summary>Going to hold a man down: beside his chest, then the hold (the same as anyone's: grappling.js). True while it holds him.</summary>
        private static bool GoPin(ControlPlay k, World world, Fighter fighter)
        {
            if (fighter.Pin != null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return true;
            }
            OrderPin order = fighter.OrderPin;
            Fighter target = order != null && order.Target >= 0 && order.Target < world.Fighters.Count ? world.Fighters[(int)order.Target] : null;
            if (target == null || world.Time > order.Until || (target.State != "down" && target.State != "rising"))
            {
                fighter.OrderPin = null;
                fighter.JsSet("orderPin");
                return false;
            }
            double[] chest = V3.Lerp(Pelvis(target), Fighters.Point(target.X, P.Neck), 0.6);
            double[] at = Pelvis(fighter);
            double apart = JsMath.Hypot(chest[0] - at[0], chest[2] - at[2]);
            fighter.Strafe = 0;
            fighter.GoTo = chest;
            double reach = k.Ai.Ai.Ai.Pin.Reach;
            if (apart > reach)
            {
                fighter.Move = Js.Min(1, (apart - reach) * 2 + 0.3);
                return true;
            }
            fighter.Move = 0;
            fighter.Focus = target.Id;
            if (IntentFns.Perform(world, fighter, "pin")) { fighter.OrderPin = null; fighter.JsSet("orderPin"); }
            return true;
        }
    }
}
