// src/lowstrike.js (slices B1a, B1b), line for line in the source's order: the parts of a man a low blow goes to (PARTS), whether a man is low
// before another (lowMan), the move for a low blow (lowMove), the place on him (nearestPart), the bend a move needs to meet a place
// (stoopNeeded), where to stand off (standingOff), the man (lowTarget), and the low strike begun, ended and run each step (startLowStrike,
// endLowStrike, updateLowStrike), with the private functions under them.
// Under Core/AI since D38a: at night-r2 515af919 src/ai.js imports lowstrike.js (decide calls updateLowStrike) and the core may not name
// Hacs.Game. Every function here reads only the core: World, Fighter and the census' fields (fighter.lowStrike is the census' LowStrikeState
// behind a JsValue, as the physics reads it: Intent.Poses.cs LowStrikeOf), the tables (WORLD.lowStrike, MOVES, STYLES, POSE), Arms.BladeFor,
// IntentFns.StoopShift, .Hostile and .ThrowPunch, Weapons.ContactShare, and finisher.js stepTowards (FinisherFns.StepTowards). Control
// (Hacs.Game.Control) calls lowTarget and startLowStrike here (control.js lowOnAttack), and updateLowStrike (directFighter).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>lowstrike.js:58 strikeReachOf's `{ from, outer, inner, start?, length? }`: how a move reaches down.</summary>
    public sealed class LowReach
    {
        public string From;
        public double Outer;
        public double Inner;
        /// <summary>A point's start (its move's `from.hand`, shares of his height), or null for anything else.</summary>
        public double[] Start;
        public double Length = double.NaN;
    }

    public static class LowStrikeFns
    {
        private static MoveSpec MoveOf(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        private static CfgWorldLowStrike Spec(Tables t) => t.Config.World.LowStrike;

        private static LowStrikeState StateOf(Fighter fighter) => fighter.LowStrike.IsNullish ? null : (LowStrikeState)fighter.LowStrike.Object;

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

        // ---- lowstrike.js:26 groundUnder ----------------------------------------------------------------------------------------------------

        /// <summary>The floor under him (y): his lower foot, less the ankle.</summary>
        private static double GroundUnder(Fighter fighter) =>
            Js.Min(fighter.X[P.LFoot * 3 + 1], fighter.X[P.RFoot * 3 + 1]) - fighter.Body.Lengths.Ankle;

        // ---- lowstrike.js:31 stanceOf -------------------------------------------------------------------------------------------------------

        /// <summary>His stance's own lean (rad) and crouch (share of his height): [lean, crouch].</summary>
        private static double[] StanceOf(Tables t, Fighter fighter)
        {
            Stance stance = Arms.StyleOf(t, fighter.Style)?.Stance;
            return new[] { stance?.Lean ?? t.Pose.Pose.ForwardLean, stance?.Crouch ?? t.Pose.Pose.Crouch };
        }

        // ---- lowstrike.js:37 standingShoulder -----------------------------------------------------------------------------------------------

        /// <summary>His shoulder standing upright in his stance (local m: forward of the hips, up from the floor).</summary>
        private static double[] StandingShoulder(Tables t, Fighter fighter)
        {
            Lengths L = fighter.Body.Lengths;
            double[] stance = StanceOf(t, fighter);
            double lean = stance[0], crouch = stance[1];
            return new[] { L.Trunk * JsMath.Sin(lean), L.Ankle + L.Shank + L.Thigh - crouch * (fighter.Body.HeightM ?? double.NaN) + L.Trunk * JsMath.Cos(lean) };
        }

        // ---- lowstrike.js:44 lowMan ---------------------------------------------------------------------------------------------------------

        /// <summary>Whether a man is low before this one: on the floor, getting up, crawling, or his head below a kneeling man's.</summary>
        public static bool LowMan(Tables t, Fighter fighter, Fighter man)
        {
            if (man == null || man == fighter || man.State == "out" || man.Dormant == true || man.Fled == true || man.Mount != null) return false;
            if (man.State == "down" || man.State == "rising" || man.Crawling == true) return true;
            return man.X[P.Head * 3 + 1] - GroundUnder(fighter) < Spec(t).HeadBelow * StandingShoulder(t, fighter)[1];
        }

        // ---- lowstrike.js:58 strikeReachOf --------------------------------------------------------------------------------------------------

        /// <summary>
        /// How a move reaches down: `from` 'shoulder' (a fist, a blade) or 'hip' (a kick); `outer` the furthest from there a place can be and meet its
        /// striking part, `inner` the nearest. Null for a move that cannot go down to a man on the floor (a knee, a clinch, a rush).
        /// </summary>
        private static LowReach StrikeReachOf(Tables t, Fighter fighter, MoveSpec spec)
        {
            if (spec == null || spec.Kind != "strike" || spec.Limb.EndsWith("Knee", StringComparison.Ordinal)) return null;
            CfgWorldLowStrike low = Spec(t);
            double fit = low.Fit, handIn = low.HandIn;
            if (spec.Path == "aim") return new LowReach { From = "shoulder", Outer = double.PositiveInfinity, Inner = 0 };
            if (spec.Limb.EndsWith("Foot", StringComparison.Ordinal)) return new LowReach { From = "hip", Outer = (fighter.Body.Lengths.Thigh + fighter.Body.Lengths.Shank) * fit, Inner = 0 };
            double arm = (fighter.Body.Reach ?? double.NaN) * fit;
            Weapon blade = spec.Path == "blade" ? Arms.BladeFor(fighter, spec) : null;
            if (blade == null || !blade.Held) return new LowReach { From = "shoulder", Outer = arm, Inner = handIn };
            WeaponSpec held = blade.Spec;
            // (`if (held.reach)`: a reach of 0 or none is not one.)
            if (Truthy(held.Reach)) return new LowReach { From = "shoulder", Outer = arm + held.Reach.Value, Inner = handIn + (held.StrikeFrom ?? double.NaN) };
            if (spec.Mode == "thrust") return new LowReach { From = "shoulder", Outer = arm + (held.Length ?? double.NaN) - (spec.Depth ?? 0.25), Inner = handIn, Start = spec.From.Hand, Length = held.Length ?? double.NaN };
            double contact = (held.Length ?? double.NaN) * Weapons.ContactShare(spec, held);
            return new LowReach { From = "shoulder", Outer = arm + contact, Inner = handIn + contact };
        }

        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        // ---- lowstrike.js:74 usable ---------------------------------------------------------------------------------------------------------

        /// <summary>Whether he can make a move now: a strike of his style that reaches down, with the weapon or shield it needs and its limb whole.</summary>
        private static bool Usable(Tables t, Fighter fighter, string name)
        {
            MoveSpec spec = MoveOf(t, name);
            if (StrikeReachOf(t, fighter, spec) == null) return false;
            if (spec.Reach == "weapon" && !(fighter.Weapon?.Held ?? false) && !(fighter.OffWeapon?.Held ?? false)) return false;
            if (spec.Bash == true && fighter.Shield == null) return false;
            return !(fighter.Limp?.Contains(Fighters.ParticleIndex(t, spec.Limb)) ?? false);
        }

        // ---- lowstrike.js:87 downward -------------------------------------------------------------------------------------------------------

        /// <summary>How well a move goes down onto a man low before it, by its own path (1 a point, a shot, a straight or clubbing fist; a cut by its fall).</summary>
        private static double Downward(MoveSpec spec)
        {
            if (spec.Path == "aim" || spec.Mode == "thrust") return 1;
            if (spec.Path == "blade") return spec.To != null ? spec.From.Hand[1] - spec.To.Hand[1] : 0;
            if (spec.Limb.EndsWith("Foot", StringComparison.Ordinal)) return 0.5;
            switch (spec.Path)
            {
                case "straight": return 1;
                case "club": return 1;
                case "hook": return 0.5;
                default: return 0;
            }
        }

        // ---- lowstrike.js:98 lowMove --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The move for a low blow: the one asked for if it goes down onto him (WORLD.lowStrike.downFrom), else the one of his style that goes down best (the
        /// most used of those alike). Null if none.
        /// </summary>
        public static string LowMove(Tables t, Fighter fighter, string wanted)
        {
            if (Usable(t, fighter, wanted) && Downward(MoveOf(t, wanted)) >= Spec(t).DownFrom) return wanted;
            var attacks = new List<KeyValuePair<string, double>>();
            OrderedMap<string, double> own = Arms.StyleOf(t, fighter.Style)?.Attacks;
            if (own != null)
                foreach (KeyValuePair<string, double> entry in own) // js-for-of
                    if (entry.Value > 0 && Usable(t, fighter, entry.Key)) attacks.Add(entry);
            Js.StableSort(attacks, (a, b) => Or(Downward(MoveOf(t, b.Key)) - Downward(MoveOf(t, a.Key)), b.Value - a.Value));
            return attacks.Count > 0 ? attacks[0].Key : null;
        }

        /// <summary>`x || y` for numbers: y where x is 0 or NaN.</summary>
        private static double Or(double x, double y) => x != 0 && !double.IsNaN(x) ? x : y;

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

        // ---- lowstrike.js:129 stoopNeeded --------------------------------------------------------------------------------------------------

        /// <summary>
        /// The bend (0 to 1 of WORLD.lowStrike's deepest) a move needs to meet a place `apart` m out (planar, from his hips) and `height` m up from his floor:
        /// the least that brings its striking part to it. Null if not even the deepest does.
        /// </summary>
        public static double? StoopNeeded(World world, Fighter fighter, MoveSpec spec, double apart, double height)
        {
            Tables t = world.Tables;
            LowReach how = StrikeReachOf(t, fighter, spec);
            if (how == null) return null;
            double outer = how.Outer;
            if (how.From == "hip")
            {
                double hip = fighter.Body.Lengths.Ankle + fighter.Body.Lengths.Shank + fighter.Body.Lengths.Thigh;
                return JsMath.Hypot(apart, hip - height) <= outer ? 0 : (double?)null;
            }
            double[] shoulder = StandingShoulder(t, fighter);
            for (double stoop = 0; stoop <= 1.0001; stoop += 0.05)
            {
                double[] shift = IntentFns.StoopShift(world, fighter, stoop);
                double distance = JsMath.Hypot(apart - shoulder[0] - shift[0], height - shoulder[1] - shift[1]);
                if (distance <= outer && distance >= how.Inner && ClearOfPoint(t, fighter, how, apart, height, shift)) return Js.Min(1, stoop);
            }
            return null;
        }

        // ---- lowstrike.js:147 clearOfPoint -------------------------------------------------------------------------------------------------

        /// <summary>Whether a point (a thrust) starts `room` short of a place, bent by `shift` (local m); anything else, true.</summary>
        private static bool ClearOfPoint(Tables t, Fighter fighter, LowReach how, double apart, double height, double[] shift)
        {
            if (how.Start == null) return true;
            double H = fighter.Body.HeightM ?? double.NaN;
            return JsMath.Hypot(apart - how.Start[0] * H - shift[0], height - how.Start[1] * H - shift[1]) >= how.Length + Spec(t).Room;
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

        /// <summary>How fast a stroke already thrown down is still steered after the place it is meant for (m/s): a crawling man's pace.</summary>
        private const double Corrects = 0.7;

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
                    // (Unity's own: once it is thrown his hands still correct it, but no faster than hands correct a stroke: a man who rolls out from under it is missed. Before, the blow followed him
                    // wherever he rolled.)
                    if (punch.T < (punch.Spec.ExtendUntil ?? double.NaN) && punch.At != null)
                    {
                        double[] to = V3.Add(mark, punch.Miss), by = V3.Sub(to, punch.At);
                        double far = V3.Length(by), most = punch.T < (punch.Spec.Windup ?? 0) ? double.PositiveInfinity : Corrects * dt;
                        punch.At = far > most ? V3.Add(punch.At, V3.Scale(by, most / far)) : to;
                    }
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
