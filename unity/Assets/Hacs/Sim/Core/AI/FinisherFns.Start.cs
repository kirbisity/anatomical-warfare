// src/finisher.js:477-817, the finisher run (slice C8f, A10): engaged, finishTarget, claimedNear, kneelingPlace, standingPlace, executeSteps,
// startFinisher, settleAim, lineClear, endFinisher, updateFinisher, stepTowards, turned, line for line (within :471, logFinisher :573,
// executionProfile :628, homeSince :643, struckSince :653, brokenOff :675 and pinWeightOn :820 are C8b's, FinisherFns.World.cs). Public, so
// ai.js decide (AiFns.Decide.cs, joined from D1's seam by MRG-B1) and control.js (B1) call them.
//
// `spare` (finisher.js:495, :581): the caller's closure (ai.js:4675 `(man) => sparedOnFloor(world, fighter, man)`), kept on the finisher as
// the source keeps it and called by brokenOff. The source's key `spare` is Finisher.Spare, which the codec writes as a function's marker and
// loads as JsFunction.Held; the closure itself is Finisher.SpareCall (Engine/Finisher.cs), which a finisher started here holds and a loaded
// one does not: brokenOff reaching a loaded finisher's spare throws NotPorted (FinisherFns.World.cs), as it cannot know what the closure says.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class FinisherFns
    {
        // ---- finisher.js:482 engaged ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// An enemy on his feet and awake, near enough that the attack is for him, not for a man on the floor. `watched`: only one who has him for
        /// his man (`focus`).
        /// </summary>
        public static bool Engaged(AiData d, World world, Fighter fighter, bool watched = false)
        {
            double threat = d.Finisher.Finisher.Threat;
            List<Fighter> near = NearOrAll(world, fighter, threat);
            for (int i = 0; i < near.Count; i++)
            {
                Fighter other = near[i];
                if (other != fighter && IntentFns.Hostile(other, fighter) && other.State == "up" && other.Crawling != true && other.Dormant != true && other.Fled != true && !(other.BrokenOpen > 0)
                    && !(other.Driven == true && !(MindState(world, other) == "aggro"))
                    && (!watched || (other.Focus.HasValue && other.Focus.Value == fighter.Id)) && Within(fighter, other, threat)) return true;
            }
            return false;
        }

        /// <summary>`world.stage?.aware?.minds?.[man.id]?.state`: null where any link is absent or the list has no such place.</summary>
        private static string MindState(World world, Fighter man)
        {
            List<Mind> minds = world.Stage?.Aware?.Minds;
            if (minds == null || man.Id < 0 || man.Id >= minds.Count) return null;
            return minds[man.Id]?.State;
        }

        // ---- finisher.js:495 finishTarget, :522 claimedNear ---------------------------------------------------------------------------------

        /// <summary>
        /// The man the finisher is offered for, or null: an enemy on the floor within reach (the one he is locked on first, else the nearest), in a
        /// fight with weapons, while he can kneel and no enemy on his feet is on him. `anyone`: a man of any side also, if no enemy is. `spare(man)`:
        /// a man the caller leaves alive, passed over.
        /// </summary>
        public static Fighter FinishTarget(AiData d, World world, Fighter fighter, FinishTargetOptions? options = null)
        {
            bool anyone = options?.Anyone ?? false;
            double? locked = options?.Locked;
            double range = options?.Range ?? d.Finisher.Finisher.Reach;
            bool watched = options?.Watched ?? false;
            bool unclaimed = options?.Unclaimed ?? false;
            Func<Fighter, bool> spare = options?.Spare;
            bool sparedOnFloor = options?.SparedOnFloor ?? false;
            // Only where it is a fight with weapons (world.armed): in a bout of fists a man down is stood up or counted out, not stabbed.
            if (world.Armed == false || !CanFinish(fighter) || Engaged(d, world, fighter, watched)) return null;
            List<double> claimed = unclaimed ? ClaimedNear(d, world, fighter, range) : null;
            Fighter Pick(bool any)
            {
                Fighter best = null;
                double bestApart = double.PositiveInfinity;
                List<Fighter> near = NearOrAll(world, fighter, range);
                for (int i = 0; i < near.Count; i++)
                {
                    Fighter man = near[i];
                    // (Standing broken open by his big deflect, a man is the player's to execute: executable.)
                    if (man == fighter || !(HelplessOnFloor(man) || (fighter.Player == true && Executable(world, man))) || !(any || IntentFns.Hostile(man, fighter) || IsLocked(man, locked)) || !Within(fighter, man, range)
                        || (claimed != null && claimed.Contains(man.Id)) || (spare != null && spare(man)) || (sparedOnFloor && AiFns.SparedOnFloor(d, world, fighter, man))) continue;
                    double apart = JsMath.Hypot(man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) - (IsLocked(man, locked) ? 0.5 : 0);
                    if (apart < bestApart)
                    {
                        best = man;
                        bestApart = apart;
                    }
                }
                return best;
            }
            return Pick(false) ?? (anyone ? Pick(true) : null);
        }

        /// <summary>The men on the floor near `fighter` (within `range` of him) that a comrade of his is already finishing: each finisher's `target` (the world's one list, read at once).</summary>
        public static List<double> ClaimedNear(AiData d, World world, Fighter fighter, double range)
        {
            List<double> claimed = world.Engine.Ai.Scratch.Claimed;
            claimed.Clear();
            List<Fighter> near = NearOrAll(world, fighter, range + d.Finisher.Finisher.Lost);
            for (int i = 0; i < near.Count; i++)
            {
                Fighter other = near[i];
                if (other != fighter && other.Finisher != null && !IntentFns.Hostile(other, fighter)) claimed.Add(other.Finisher.Target);
            }
            return claimed;
        }

        // ---- finisher.js:533 kneelingPlace, :546 standingPlace, :565 executeSteps -----------------------------------------------------------

        /// <summary>
        /// Where he kneels: `standOff` m from the place he strikes, on the side he is on, kept off the man's body: abreast of the place, or past it
        /// towards the man's head. `along` and `side` are the plan's (`plan.along`, `plan.side`: null where it does not say).
        /// </summary>
        public static double[] KneelingPlace(AiData d, Fighter fighter, Fighter target, double[] aim, double? along = null, double? side = null)
        {
            FinisherTable spec = d.Finisher.Finisher;
            BodyFrameOf frame = BodyFrame(target);
            double[] hips = PointOf(fighter, P.Pelvis);
            double[] toward = { hips[0] - aim[0], hips[2] - aim[2] };
            double length = Or(JsMath.Hypot(toward[0], toward[1]), 1);
            // (The plan's side of him and how far round towards his head, if it says: planFinisher.)
            double headward = Js.Max(spec.Bodyward, Js.Min(spec.Headward, along ?? (toward[0] * frame.Along[0] + toward[1] * frame.Along[1]) / length));
            double onSide = side ?? (toward[0] * frame.Across[0] + toward[1] * frame.Across[1] >= 0 ? 1 : -1);
            double sideward = JsMath.Sqrt(1 - headward * headward) * onSide;
            return new[]
            {
                aim[0] + (frame.Along[0] * headward + frame.Across[0] * sideward) * spec.StandOff, aim[1], aim[2] + (frame.Along[1] * headward + frame.Across[1] * sideward) * spec.StandOff,
            };
        }

        /// <summary>A WeaponSpec as moves.js's IMoveWeapon (the fields moveRange reads), read through (AiFns.World.cs keeps its own, private).</summary>
        private sealed class MoveWeaponOf : IMoveWeapon
        {
            private readonly WeaponSpec _spec;
            public MoveWeaponOf(WeaponSpec spec) { _spec = spec; }
            public bool Ranged => _spec.Ranged == true;
            public double? StrikeFrom => _spec.StrikeFrom;
            public double? Reach => _spec.Reach;
            public double? Length => _spec.Length;
            public bool HasHalfSword => _spec.HalfSword != null;
            public double? HalfSwordAlong => _spec.HalfSword?.Along;
        }

        /// <summary>Where he stands to execute a man on his feet (an execution): before him, at his blade's thrusting reach, on the side he is on.</summary>
        public static double[] StandingPlace(AiData d, Tables t, Fighter fighter, Fighter target, string move = null)
        {
            FinisherTable table = d.Finisher.Finisher;
            double[] hips = PointOf(fighter, P.Pelvis);
            double[] at = PointOf(target, P.Pelvis);
            double[] toward = { hips[0] - at[0], hips[2] - at[2] };
            double length = Or(JsMath.Hypot(toward[0], toward[1]), 1);
            MoveSpec spec = MoveOf(t, move);
            WeaponSpec held = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec : null;
            double reach = spec == null || move == "executeStanding" ? table.Standing + (held != null ? (held.Length ?? double.NaN) * 0.55 : 0.3)
                : (Moves.MoveRange(spec, fighter.Body, held != null ? new MoveWeaponOf(held) : null) + fighter.Body.Lengths.HeadRadius) * table.Execute.ReachShare;
            return new[] { at[0] + (toward[0] / length) * reach, at[1], at[2] + (toward[1] / length) * reach };
        }

        /// <summary>How long (s) the steps to an execution's place may take: `approachMost` stepping in; `backMost` backing off.</summary>
        public static double ExecuteSteps(AiData d, Fighter fighter, Fighter target, double[] place)
        {
            double[] at = PointOf(target, P.Pelvis);
            double[] hips = PointOf(fighter, P.Pelvis);
            bool backing = JsMath.Hypot(place[0] - at[0], place[2] - at[2]) > JsMath.Hypot(hips[0] - at[0], hips[2] - at[2]);
            return backing ? d.Finisher.Finisher.Execute.BackMost : d.Finisher.Finisher.Execute.ApproachMost;
        }

        // ---- finisher.js:581 startFinisher --------------------------------------------------------------------------------------------------

        /// <summary>
        /// The one object a REGIONS entry is in the world (FinisherFns.Plan.cs): the entry of the same region another man's ground finisher already
        /// holds (its `entry` or its plan's), else `entry` itself.
        /// </summary>
        private static Entry OneRegion(World world, Entry entry)
        {
            if (entry == null) return null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Finisher state = world.Fighters[i].Finisher;
                if (state == null || state.Standing) continue;
                if (state.Entry != null && SameRegion(state.Entry, entry)) return state.Entry;
                if (state.Plan?.Entry != null && SameRegion(state.Plan.Entry, entry)) return state.Plan.Entry;
            }
            return entry;
        }

        /// <summary>
        /// Begin the finisher on `target`: the dagger drawn, the steps in. `region` (a REGIONS name) overrides the place chosen. False if he cannot
        /// (not on his feet, hands busy, the man not on the floor or too far, no blade to hold).
        /// </summary>
        public static bool StartFinisher(AiData d, World world, Fighter fighter, Fighter target, StartFinisherOptions options = null)
        {
            string region = options?.Region;
            bool force = options?.Force ?? false;
            double range = options?.Range ?? d.Finisher.Finisher.Reach;
            Func<Fighter, bool> spare = options?.Spare;
            Tables t = world.Tables;
            // A man broken open by the man played's big deflect: his execution, standing before him, with his own weapon's blow (startExecution).
            if (fighter.Player == true && target != null && Executable(world, target)) return StartExecution(d, world, fighter, target);
            if (world.Armed == false || !CanFinish(fighter) || target == null || target == fighter || !HelplessOnFloor(target) || !Within(fighter, target, range * (force ? 2 : 1))) return false;
            bool asked = !string.IsNullOrEmpty(region);
            // The gap he looks for (planFinisher); a place asked for is put to as asked, from where he is; with every line blocked, the least protected place.
            Plan plan = asked ? null : PlanFinisher(d, t, fighter, target);
            int index = asked ? RegionIndex(region) : -1;
            Entry entry = (index >= 0 ? RegionEntry(index) : null) ?? plan?.Entry ?? LeastProtected(d, t, target);
            entry = OneRegion(world, entry);
            if (plan != null) plan.Entry = entry;
            string kind = FinisherBlade(d, t, fighter);
            Keep keep = null;
            if (kind != "held")
            {
                keep = Hands.DrawForFinisher(world, fighter, kind);
                if (keep == null) return false;
            }
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Defence = null;
            fighter.JsSet("defence");
            fighter.Finisher = new Finisher
            {
                Asked = asked, Execution = false, Standing = false, Target = target.Id, Spare = spare != null ? JsFunction.Held : null, Entry = entry, Keep = keep,
                Phase = "approach", T = 0, Started = world.Time, Kneeling = 0, ThrustAt = null, Shoulder = plan?.Shoulder, Plan = plan, Place = plan != null ? AlongPlace(plan.Along) : NoPlace(),
            };
            fighter.Finisher.SpareCall = spare;
            fighter.JsSet("finisher");
            LogFinisher(world, fighter, "finisher", target, new List<string> { "draws the " + fighter.Weapon.Spec.Label.ToLowerInvariant() + " to finish him" });
            return true;
        }

        /// <summary>The literal `{ along }` (finisher.js:598, :612): its one key, there whether or not it holds null.</summary>
        internal static Place AlongPlace(double? along)
        {
            var place = new Place { Along = along };
            place.JsKeysFrom("along");
            return place;
        }

        /// <summary>The literal `{}` (finisher.js:598 with no plan, :464 startExecution): no key.</summary>
        internal static Place NoPlace()
        {
            var place = new Place();
            place.JsKeysFrom();
            return place;
        }

        // ---- finisher.js:608 settleAim, :636 lineClear --------------------------------------------------------------------------------------

        /// <summary>
        /// Kneeling, the place he puts the point to looked for again from where he is (planFinisher: either armpit, no further steps). With `shift`,
        /// if a place a little round him on his side has a line to a gap that stops the point less by more than `alike`, that plan is taken instead,
        /// and true returned: he steps there. (`world`: the REGIONS entry the state takes is the world's one object of it, OneRegion.)
        /// </summary>
        public static bool SettleAim(AiData d, World world, Fighter fighter, Fighter target, Finisher state, bool shift = false)
        {
            Tables t = world.Tables;
            Plan plan = PlanFinisher(d, t, fighter, target, new PlanFinisherOptions { Places = new double?[] { null }, Sides = new double[] { 1, -1 }, Kneeling = PointOf(fighter, P.Pelvis), Current = state, Skidded = state.Skidded });
            Plan round = shift ? PlanFinisher(d, t, fighter, target, new PlanFinisherOptions { Skidded = state.Skidded }) : null;
            if (round != null && (plan == null || round.Stops < plan.Stops - d.Finisher.Finisher.Alike))
            {
                round.Entry = OneRegion(world, round.Entry);
                state.Entry = round.Entry;
                state.Shoulder = round.Shoulder;
                state.Plan = round;
                state.Place = AlongPlace(round.Along);
                return true;
            }
            if (plan == null) return false;
            plan.Entry = ReferenceEquals(plan.Entry, state.Entry) ? plan.Entry : OneRegion(world, plan.Entry);
            state.Entry = plan.Entry;
            state.Shoulder = plan.Shoulder;
            state.Plan = plan;
            return false;
        }

        /// <summary>Whether the line from his weapon hand to `place` (a world point on the man) meets the man's head or body first, not his arm.</summary>
        public static bool LineClear(AiData d, Tables t, Fighter fighter, Fighter target, double[] place)
        {
            string main = fighter.Weapon?.Main ?? "r";
            double[] hand = PointOf(fighter, main == "l" ? P.LHand : main == "r" ? P.RHand : throw new NotPortedException("finisher.js:637 P[`" + main + "Hand`]: a hand no body has"));
            FirstMetHit met = FirstMet(d, t, target, hand, V3.Add(place, V3.Scale(V3.Normalize(V3.Sub(place, hand)), 0.1)));
            return met == null || met.Key == "head" || met.Key == "trunk";
        }

        // ---- finisher.js:663 endFinisher ----------------------------------------------------------------------------------------------------

        /// <summary>Let go of the finisher: the blade put by taken up again, the kneel over, the feet under him.</summary>
        public static void EndFinisher(World world, Fighter fighter, string outcome, Fighter target)
        {
            Finisher state = fighter.Finisher;
            fighter.Finisher = null;
            fighter.JsSet("finisher");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.Move = 0;
            fighter.JsSet("move");
            if (state.Keep != null) Hands.RestoreAfterFinisher(world.Tables, fighter, state.Keep);
            if (fighter.State == "up") Feet.PlantFeet(fighter);
            if (outcome != "done") LogFinisher(world, fighter, "finisherAborted", target, new List<string> { outcome });
        }

        // ---- finisher.js:694 updateFinisher -------------------------------------------------------------------------------------------------

        /// <summary>`x` as JS reads it in a test: a number other than 0 and NaN (thrustAt is a world time or null).</summary>
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        /// <summary>
        /// Each step while he finishes a man: the steps in, the drop to his knees, the thrust (a real stroke, with his weight behind it), the
        /// withdrawal. True while it holds him; false once it is over or given up, and then he is the player's again.
        /// </summary>
        public static bool UpdateFinisher(AiData d, World world, Fighter fighter, double dt)
        {
            FinisherTable spec = d.Finisher.Finisher;
            Tables t = world.Tables;
            Finisher state = fighter.Finisher;
            if (state == null) return false;
            Fighter target = world.Fighters[(int)state.Target];
            state.T += dt;
            string broken = BrokenOff(d, world, fighter, state, target);
            if (broken != null)
            {
                EndFinisher(world, fighter, broken, target);
                return false;
            }
            double[] hips = PointOf(fighter, P.Pelvis);
            double[] aim = RegionPoint(target, state.Entry.Region, hips, state.Shoulder);
            // How fast the place moves (a man still settling on the floor is not struck at yet).
            double drift = state.LastAim != null ? JsMath.Hypot(aim[0] - state.LastAim[0], aim[1] - state.LastAim[1], aim[2] - state.LastAim[2]) / dt : 0;
            state.LastAim = aim;
            if (state.Phase == "approach")
            {
                double[] place = state.Standing ? StandingPlace(d, t, fighter, target, state.Entry.Move) : KneelingPlace(d, fighter, target, aim, state.Place?.Along);
                double apart = JsMath.Hypot(place[0] - hips[0], place[2] - hips[2]);
                // (Unity's own: nor does he kneel down short of a man still sliding or rolling from him; he follows him.)
                if (!state.Standing && apart > spec.Arrived && !Rising.OverHim(world, fighter, target))
                {
                    if (state.T > 2 * spec.ApproachMost)
                    {
                        EndFinisher(world, fighter, "cannot come at him", target);
                        return false;
                    }
                    StepTowards(d, world, fighter, place, aim);
                    return true;
                }
                if (apart <= spec.Arrived || state.T > (state.Standing ? ExecuteSteps(d, fighter, target, place) : spec.ApproachMost))
                {
                    // (Standing before him: no kneeling, the point straight in.)
                    state.Phase = state.Standing ? "thrust" : "kneel";
                    state.T = 0;
                    // Where he kneels, he looks again: the place from here whose line is clear; if a gap is to be had only from a little further round
                    // him, he shifts there first (once).
                    if (!state.Asked && !state.Standing && SettleAim(d, world, fighter, target, state, state.Shifted != true))
                    {
                        state.Shifted = true;
                        state.Phase = "approach";
                        state.T = spec.ApproachMost - spec.ShiftSeconds;
                        return true;
                    }
                }
                else
                {
                    StepTowards(d, world, fighter, place, aim);
                    return true;
                }
            }
            // (Unity's own: the man has slid or rolled out from under him: up, and after him. Before, he knelt on where the man had been and stabbed the ground.)
            if (!state.Standing && (state.Phase == "kneel" || state.Phase == "thrust") && !Truthy(state.ThrustAt) && !Rising.OverHim(world, fighter, target, true))
            {
                state.Phase = "approach";
                state.Kneeling = 0;
                state.T = 0;
                return true;
            }
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.FaceAt = new FaceAt { At = aim, Until = world.Time + 0.25 };
            fighter.JsSet("faceAt");
            // (Kneeling, his weight settles where he is; standing, the blow's own step carries him into it, a lunge's as in any fight.)
            if (!state.Standing)
            {
                fighter.RootVelocity[0] *= 0.5;
                fighter.RootVelocity[1] *= 0.5;
            }
            if (state.Phase == "kneel")
            {
                state.Kneeling = Js.Min(1, state.Kneeling + dt / spec.KneelSeconds);
                PinWeightOn(d, target);
                if (state.Kneeling < 1) return true;
                // (Unity's own: he was getting up, his hands on the floor: his knee bears him down, if he cannot lift him.)
                Rising.BorneDown(world, target, fighter);
                state.Phase = "thrust";
                state.T = 0;
            }
            if (state.Phase == "thrust")
            {
                if (!state.Standing) PinWeightOn(d, target);
                // Until the blade turns down onto its line (the windup), he still looks: a leg that has slid across the place is not stabbed.
                if (!state.Asked && (!Truthy(state.ThrustAt) || (fighter.Punch == state.Punch && fighter.Punch.T < fighter.Punch.Spec.Windup))) SettleAim(d, world, fighter, target, state);
                double[] place = RegionPoint(target, state.Entry.Region, hips, state.Shoulder);
                if (fighter.Punch != null && fighter.Punch == state.Punch) fighter.Punch.At = place;
                // (Standing, the place moves as the man sways and is not waited for to settle: the blow follows it. It waits only for him to square to
                // it and for the line to it to come clear of the man's falling arms, each a moment at most: FINISHER.execute.)
                bool ready = state.Standing
                    ? (Turned(fighter, place) < spec.Squared || state.T > spec.Execute.SettleMost) && (LineClear(d, t, fighter, target, place) || state.T > spec.Execute.ClearMost)
                    : (drift < spec.SettledBelow && Turned(fighter, place) < spec.Squared) || state.T > spec.SettleMost;
                // (Unity's own: his hand held off, he waits: Rising.Heave.)
                if (fighter.Punch == null && !Truthy(state.ThrustAt) && ready && !(state.T < 0))
                {
                    if (IntentFns.ThrowPunch(world, fighter, state.Entry.Move, state.Entry.Key == "head" ? "head" : "body", at: place, man: target))
                    {
                        fighter.Punch.Finisher = state.Standing ? PunchFinisherOf(ExecutionProfileOf(d, fighter, state)) : ProfileOf(world.Tables, state.Entry.Gap == false);
                        fighter.Punch.JsSet("finisher");
                        state.ThrustAt = world.Time;
                        state.Punch = fighter.Punch;
                        // An execution's blow begun: the slow motion comes now, as the point goes in (drama.js DRAMA.executionThrust).
                        if (state.Execution)
                        {
                            var thrust = new SimEvent { Time = world.Time, Kind = "executionThrust", Fighter = target.Id, Attacker = fighter.Id, Effects = new List<string>() };
                            thrust.JsKeysFrom("time", "kind", "fighter", "attacker", "effects");
                            world.Events.Add(thrust);
                        }
                    }
                    else if (state.T > spec.ThrustWithin && !(state.Standing && target.BrokenOpen > 0))
                    {
                        // (An execution's blow his body cannot make yet, a stroke carried on past its mark, waits while the man is open.)
                        EndFinisher(world, fighter, "the blow would not go", target);
                        return false;
                    }
                }
                else if (Truthy(state.ThrustAt) && fighter.Punch != state.Punch)
                {
                    // An execution's blow met his arm, or was turned: the next at once, while he is still open (FINISHER.execute `tries`).
                    if (state.Standing && state.Struck != true && (state.Tries ?? double.NaN) + 1 < spec.Execute.Tries && target.State == "up" && target.BrokenOpen > 0)
                    {
                        state.Tries = (state.Tries ?? double.NaN) + 1;
                        state.ThrustAt = null;
                        state.Punch = null;
                        state.Phase = "approach";
                        state.T = 0;
                        return true;
                    }
                    // (Unity's own: the man under him not dead of it, he stays down on him and stabs again; before, he got up off him after one stab and let him get up too.)
                    if (!state.Standing && target.State == "down" && !Engaged(d, world, fighter, true) && !(state.SpareCall?.Invoke(target) ?? false))
                    {
                        if (SkiddedSince(world, fighter, target, state.ThrustAt.Value)) state.Skidded |= 1 << RegionIndex(state.Entry.Region);
                        if (state.Skidded == (1 << RegionCount) - 1) state.Skidded = 0;
                        state.HeldOff = false;
                        state.ThrustAt = null;
                        state.Punch = null;
                        state.T = 0;
                        // (A better gap to be had from a little round him: he goes round to it, on his knees.)
                        if (!state.Asked && SettleAim(d, world, fighter, target, state, true))
                        {
                            state.Phase = "approach";
                            state.T = spec.ApproachMost - spec.ShiftSeconds;
                        }
                        return true;
                    }
                    state.Phase = "withdraw";
                    state.T = 0;
                }
                // An execution's blow home in his head or body (not met on his arm): the camera's jolt (drama.js DRAMA.executionBlow).
                if (state.Execution && state.Struck != true && Truthy(state.ThrustAt) && HomeSince(world, fighter, target, state.ThrustAt.Value))
                {
                    state.Struck = true;
                    var blow = new SimEvent { Time = world.Time, Kind = "executionBlow", Fighter = target.Id, Attacker = fighter.Id, Effects = new List<string> { "executed at the " + state.Entry.Region } };
                    blow.JsKeysFrom("time", "kind", "fighter", "attacker", "effects");
                    world.Events.Add(blow);
                }
                return true;
            }
            // The withdrawal: up off his knees, the blade away.
            state.Kneeling = Js.Max(0, state.Kneeling - dt / spec.WithdrawSeconds);
            if (state.Kneeling > 0) return true;
            EndFinisher(world, fighter, "done", target);
            return false;
        }

        /// <summary>
        /// The ground finisher's `punch.finisher` (finisher.js:759): FINISHER.profile itself, the Tables' object (A5a-null: a snapshot lists it at
        /// `finisher.js:FINISHER.profile`; AiData's FinisherTables is another load of the same values until AiData joins the Tables), or
        /// `{ ...FINISHER.profile, gap: 0 }` for a place no gap is sought at (a new object, the profile's keys in its order).
        /// </summary>
        private static PunchFinisher ProfileOf(Tables t, bool noGap)
        {
            PunchFinisher profile = t.Finisher.Finisher.Profile;
            if (!noGap) return profile;
            return new PunchFinisher { Body = profile.Body, Lean = profile.Lean, Depth = profile.Depth, Blunt = profile.Blunt, Gap = 0, Drive = profile.Drive };
        }

        // ---- finisher.js:797 stepTowards, :813 turned ---------------------------------------------------------------------------------------

        /// <summary>
        /// One step of going to `place` (a world point) facing `aim`: forwards and sideways as it lies, run from further than `runFrom` (the
        /// finisher's steps in; lowstrike.js's too).
        /// </summary>
        public static void StepTowards(AiData d, World world, Fighter fighter, double[] place, double[] aim)
        {
            FinisherTable spec = d.Finisher.Finisher;
            double[] hips = PointOf(fighter, P.Pelvis);
            double apart = Js.Max(1e-6, JsMath.Hypot(place[0] - hips[0], place[2] - hips[2]));
            double pace = Js.Min(spec.ApproachPace, 0.35 + apart);
            double[] way = { (place[0] - hips[0]) / apart, (place[2] - hips[2]) / apart };
            double[] ahead = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            fighter.GoTo = place;
            fighter.JsSet("goTo");
            fighter.FaceAt = new FaceAt { At = aim, Until = world.Time + 0.25 };
            fighter.JsSet("faceAt");
            fighter.Move = pace * (way[0] * ahead[0] + way[1] * ahead[2]);
            fighter.JsSet("move");
            // (Backing off, facing his man, he steps: a man does not run backwards.)
            fighter.Running = apart > spec.RunFrom && fighter.Move > 0;
            fighter.JsSet("running");
            fighter.Strafe = Js.Max(-1, Js.Min(1, (pace * (way[0] * left[0] + way[1] * left[2])) / world.Tables.Config.World.SidestepShare));
            fighter.JsSet("strafe");
        }

        /// <summary>How far (rad) he is turned from facing a place.</summary>
        public static double Turned(Fighter fighter, double[] at)
        {
            double[] hips = PointOf(fighter, P.Pelvis);
            double wanted = JsMath.Atan2(-(at[2] - hips[2]), at[0] - hips[0]);
            return System.Math.Abs(JsMath.Atan2(JsMath.Sin(wanted - fighter.Yaw), JsMath.Cos(wanted - fighter.Yaw)));
        }
    }
}
