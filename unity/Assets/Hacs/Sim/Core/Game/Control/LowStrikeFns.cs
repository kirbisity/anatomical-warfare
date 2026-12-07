// src/lowstrike.js's readers (slice B1a), line for line: whether a man is low before another (lowMan), the move for a low blow (lowMove) and the bend a
// move needs to meet a place (stoopNeeded), with the private functions under them. The player's side of the seam (Hacs.Game.Control): it reads the
// engine (Arms.BladeFor, IntentFns.StoopShift, Weapons.ContactShare, WORLD.lowStrike), the engine never reads it.
// Waiting (B1b): PARTS, nearestPart, standingOff, lowTarget (reads hostile and the world's men, ported, but is the attack's: control.js lowOnAttack),
// startLowStrike, endLowStrike, updateLowStrike (fighter.lowStrike is an untyped JsValue in the census; they call finisher.js stepTowards and the step).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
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

        // ---- lowstrike.js:26 groundUnder ----------------------------------------------------------------------------------------------------

        /// <summary>The floor under him (y): his lower foot, less the ankle.</summary>
        private static double GroundUnder(Fighter fighter) =>
            Js.Min(fighter.X[P.LFoot * 3 + 1], fighter.X[P.RFoot * 3 + 1]) - fighter.Body.Lengths.Ankle;

        // ---- lowstrike.js:31 stanceOf -------------------------------------------------------------------------------------------------------

        /// <summary>His stance's own lean (rad) and crouch (share of his height): [lean, crouch].</summary>
        private static double[] StanceOf(Tables t, Fighter fighter)
        {
            StyleStance stance = Arms.StyleOf(t, fighter.Style)?.Stance;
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
                foreach (KeyValuePair<string, double> entry in own)
                    if (entry.Value > 0 && Usable(t, fighter, entry.Key)) attacks.Add(entry);
            // (Array.prototype.sort is stable: an insertion sort keeps the source's order among equals.)
            JsSort.Stable(attacks, (a, b) => Or(Downward(MoveOf(t, b.Key)) - Downward(MoveOf(t, a.Key)), b.Value - a.Value));
            return attacks.Count > 0 ? attacks[0].Key : null;
        }

        /// <summary>`x || y` for numbers: y where x is 0 or NaN.</summary>
        private static double Or(double x, double y) => x != 0 && !double.IsNaN(x) ? x : y;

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
    }

    /// <summary>Array.prototype.sort with a comparator, as V8 sorts: stable (equal elements keep their order); a NaN comparison counts as equal.</summary>
    internal static class JsSort
    {
        public static void Stable<T>(List<T> items, Func<T, T, double> compare)
        {
            for (int i = 1; i < items.Count; i++)
            {
                T item = items[i];
                int j = i - 1;
                while (j >= 0 && compare(items[j], item) > 0)
                {
                    items[j + 1] = items[j];
                    j--;
                }
                items[j + 1] = item;
            }
        }
    }
}
