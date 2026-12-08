// src/lowstrike.js's rest (slice B1b), line for line: the parts of a man a low blow goes to (PARTS), the place on him (nearestPart), where
// to stand off (standingOff), the man (lowTarget), and the low strike begun, ended and run each step (startLowStrike, endLowStrike,
// updateLowStrike). fighter.lowStrike is the census' LowStrikeState behind a JsValue (JsAny), as the physics reads it (Intent.Poses.cs
// LowStrikeOf). finisher.js stepTowards is AI/FinisherFns.Start.cs StepTowards.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    public static partial class LowStrikeFns
    {
        // ---- lowstrike.js:19 PARTS ----------------------------------------------------------------------------------------------------------

        /// <summary>PARTS' names in the source's key order (head, chest, belly): nearestPart walks them in it. (A count and a name by index: game
        /// code holds no static array, EngineArchitectureTests.)</summary>
        private const int PartCount = 3;

        private static string PartName(int index) => index == 0 ? "head" : index == 1 ? "chest" : "belly";

        /// <summary>PARTS[name].zone: the zone each part is for the blow.</summary>
        public static string PartZone(string name)
        {
            switch (name)
            {
                case "head": return "head";
                case "chest": return "body";
                case "belly": return "body";
                default: throw new InvalidOperationException("lowstrike.js PARTS has no part '" + name + "'");
            }
        }

        /// <summary>PARTS[name].at(man): the part's world point on him.</summary>
        public static double[] PartAt(string name, Fighter man)
        {
            switch (name)
            {
                case "head": return Fighters.Point(man.X, P.Head);
                case "chest": return V3.Lerp(Fighters.Point(man.X, P.Pelvis), Fighters.Point(man.X, P.Neck), 0.6);
                case "belly": return V3.Lerp(Fighters.Point(man.X, P.Pelvis), Fighters.Point(man.X, P.Neck), 0.25);
                default: throw new InvalidOperationException("lowstrike.js PARTS has no part '" + name + "'");
            }
        }

        private static LowStrikeState StateOf(Fighter fighter) => fighter.LowStrike.IsNullish ? null : (LowStrikeState)fighter.LowStrike.Object;

        // ---- lowstrike.js:109 nearestPart ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The place on him to strike: the nearest of his head, chest and belly to this man's hips (planar); for a weapon (`spec` a blade's move),
        /// the head counted `headFurther` m further for the smaller mark it is (WORLD.lowStrike).
        /// </summary>
        private static string NearestPart(Tables t, Fighter fighter, Fighter man, MoveSpec spec)
        {
            double headFurther = spec.Path == "blade" ? Spec(t).HeadFurther : 0;
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            string best = null;
            double bestApart = double.PositiveInfinity;
            for (int index = 0; index < PartCount; index++) // js-for-of
            {
                string name = PartName(index);
                double[] at = PartAt(name, man);
                double apart = JsMath.Hypot(at[0] - hips[0], at[2] - hips[2]) + (name == "head" ? headFurther : 0);
                if (apart < bestApart)
                {
                    best = name;
                    bestApart = apart;
                }
            }
            return best;
        }

        // ---- lowstrike.js:157 standingOff ---------------------------------------------------------------------------------------------------

        /// <summary>How far off (planar, hips to the place) he stands to make the move at a place `height` m up, bent `stoop` of the deepest.</summary>
        private static double StandingOff(World world, Fighter fighter, MoveSpec spec, double height, double stoop)
        {
            Tables t = world.Tables;
            LowReach how = StrikeReachOf(t, fighter, spec);
            double outer = how.Outer;
            if (outer == double.PositiveInfinity) return double.PositiveInfinity;
            if (how.From == "hip")
            {
                double hip = fighter.Body.Lengths.Ankle + fighter.Body.Lengths.Shank + fighter.Body.Lengths.Thigh;
                return Js.Max(Spec(t).StandOff, JsMath.Sqrt(Js.Max(0, JsMath.Pow(outer, 2) - JsMath.Pow(hip - height, 2))) * 0.9);
            }
            double[] standing = StandingShoulder(t, fighter);
            double[] shoulder = V3.Add(new[] { standing[0], standing[1], 0 }, IntentFns.StoopShift(world, fighter, stoop));
            double drop = height - shoulder[1];
            double near = shoulder[0] + JsMath.Sqrt(Js.Max(0, JsMath.Pow(how.Inner, 2) - JsMath.Pow(drop, 2)));
            if (how.Start != null)
            {
                // (A point: its start `room` short of the place, from the hand it starts from.)
                double H = fighter.Body.HeightM ?? double.NaN;
                double[] shift = IntentFns.StoopShift(world, fighter, stoop);
                double fall = height - how.Start[1] * H - shift[1];
                near = Js.Max(near, how.Start[0] * H + shift[0] + JsMath.Sqrt(Js.Max(0, JsMath.Pow(how.Length + Spec(t).Room, 2) - JsMath.Pow(fall, 2))));
            }
            double far = shoulder[0] + JsMath.Sqrt(Js.Max(0, JsMath.Pow(outer, 2) - JsMath.Pow(drop, 2)));
            return Js.Max(Spec(t).StandOff, (near + far) / 2);
        }

        // ---- lowstrike.js:183 lowTarget -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The man low before him to strike at: `mark` (the man the attack goes at) if he is near enough and low, else the nearest low man near
        /// (an enemy before anyone else); null if none.
        /// </summary>
        public static Fighter LowTarget(World world, Fighter fighter, Fighter mark)
        {
            Tables t = world.Tables;
            double range = Spec(t).Within;
            double Apart(Fighter man) => JsMath.Hypot(man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            if (mark != null && Apart(mark) <= range) return LowMan(t, fighter, mark) ? mark : null;
            Fighter best = null;
            double bestScore = double.PositiveInfinity;
            foreach (Fighter man in world.Fighters) // js-for-of
            {
                if (!LowMan(t, fighter, man) || Apart(man) > range) continue;
                double score = Apart(man) + (IntentFns.Hostile(man, fighter) ? 0 : t.Config.World.AimedAtOthers);
                if (score < bestScore)
                {
                    best = man;
                    bestScore = score;
                }
            }
            return best;
        }

        // ---- lowstrike.js:201 startLowStrike ------------------------------------------------------------------------------------------------

        /// <summary>A low blow begun at `man` (the move `wanted` or the nearest that goes down): true if it began.</summary>
        public static bool StartLowStrike(World world, Fighter fighter, Fighter man, string wanted, bool heavy = false)
        {
            if (man == null || fighter.State != "up" || fighter.Punch != null || fighter.Mount != null || fighter.Crawling == true || fighter.Netted != null || fighter.Finisher != null) return false;
            Tables t = world.Tables;
            string move = LowMove(t, fighter, wanted);
            if (move == null) return false;
            string part = NearestPart(t, fighter, man, MoveOf(t, move));
            fighter.LowStrike = JsValue.OfObject(new LowStrikeState
            {
                Target = man.Id, Move = move, Part = part, Zone = PartZone(part), Heavy = heavy, Phase = "approach", T = 0, Stoop = 0, Need = 0, Kneels = false, Punch = null,
            });
            return true;
        }

        // ---- lowstrike.js:211 endLowStrike --------------------------------------------------------------------------------------------------

        private static void EndLowStrike(Fighter fighter)
        {
            fighter.LowStrike = JsValue.Null;
            fighter.GoTo = null;
            fighter.Running = false;
            fighter.Move = 0;
            fighter.Strafe = 0;
        }

        // ---- lowstrike.js:223 updateLowStrike -----------------------------------------------------------------------------------------------

        /// <summary>
        /// The low strike's step: in (stepTowards) to where the blow reaches, bent to it, the blow, kept on the place while it goes out, and up
        /// again. True while it holds him (directFighter does nothing else); false once it is over.
        /// </summary>
        public static bool UpdateLowStrike(AiData d, World world, Fighter fighter, double dt)
        {
            LowStrikeState state = StateOf(fighter);
            if (state == null) return false;
            Tables t = world.Tables;
            CfgWorldLowStrike spec = Spec(t);
            Fighter man = world.Fighters[(int)state.Target];
            state.T += dt;
            if (fighter.State != "up" || fighter.Netted != null || fighter.Mount != null || fighter.Pain != null || fighter.Crawling == true)
            {
                EndLowStrike(fighter);
                return false;
            }
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            double[] mark = PartAt(state.Part, man);
            double apart = JsMath.Hypot(mark[0] - hips[0], mark[2] - hips[2]);
            double height = mark[1] - GroundUnder(fighter);
            MoveSpec move = MoveOf(t, state.Move);
            if (state.Phase == "approach" || state.Phase == "stoop")
            {
                if (!LowMan(t, fighter, man) || apart > spec.Lost)
                {
                    EndLowStrike(fighter);
                    // Up on his feet again before it went: the blow goes as at any man standing (as the attack would have gone at him).
                    if (man.State == "up" && apart <= spec.Lost) IntentFns.ThrowPunch(world, fighter, state.Move, state.Zone, heavy: state.Heavy, at: IntentFns.Hostile(man, fighter) ? null : PartAt("chest", man));
                    return false;
                }
            }
            if (state.Phase == "approach")
            {
                double? need = StoopNeeded(world, fighter, move, apart, height);
                if (need == null && state.T <= spec.ApproachMost)
                {
                    double off = StandingOff(world, fighter, move, height, spec.ApproachShare);
                    double[] way = apart > 1e-6 ? new[] { (hips[0] - mark[0]) / apart, (hips[2] - mark[2]) / apart } : new[] { -JsMath.Cos(fighter.Yaw), JsMath.Sin(fighter.Yaw) };
                    FinisherFns.StepTowards(d, world, fighter, new[] { mark[0] + way[0] * off, hips[1], mark[2] + way[1] * off }, mark);
                    return true;
                }
                state.Phase = "stoop";
                state.Need = need ?? 1;
                state.Kneels = state.Need >= spec.KneelFrom;
                state.T = 0;
            }
            fighter.GoTo = null;
            fighter.Running = false;
            fighter.Move = 0;
            fighter.Strafe = 0;
            fighter.FaceAt = new FaceAt { At = mark, Until = world.Time + 0.25 };
            if (state.Phase == "stoop")
            {
                // (The place moves as he does: the bend follows it, the knees once down staying down.)
                state.Need = StoopNeeded(world, fighter, move, apart, height) ?? 1;
                state.Kneels = state.Kneels || state.Need >= spec.KneelFrom;
                state.Stoop = state.Stoop < state.Need ? Js.Min(state.Need, state.Stoop + dt / spec.StoopSeconds) : Js.Max(state.Need, state.Stoop - dt / spec.RecoverSeconds);
                if (state.Stoop < state.Need - 1e-6) return true;
                if (!IntentFns.ThrowPunch(world, fighter, state.Move, state.Zone, heavy: state.Heavy, at: mark, man: man))
                {
                    EndLowStrike(fighter);
                    return false;
                }
                fighter.Punch.Low = JsValue.True;
                state.Punch = fighter.Punch;
                state.Phase = "strike";
                state.T = 0;
                return true;
            }
            if (state.Phase == "strike")
            {
                Punch punch = state.Punch;
                if (fighter.Punch == punch)
                {
                    // Kept on the place as it moves (as far off it as the blow went: its miss), until the blow is out.
                    if (punch.T < (punch.Spec.ExtendUntil ?? double.NaN) && punch.At != null) punch.At = V3.Add(mark, punch.Miss);
                    return true;
                }
                state.Phase = "recover";
            }
            state.Stoop = Js.Max(0, state.Stoop - dt / spec.RecoverSeconds);
            if (state.Stoop > 0) return true;
            EndLowStrike(fighter);
            return false;
        }
    }
}
