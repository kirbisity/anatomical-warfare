// src/finisher.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line, in the source's order. Tables:
// d.Finisher (FINISHER). A finisher's state is the fighter's `finisher` (Finisher); its `spare` is a closure the caller gave, which the
// codec holds as a marker (JsFunction): a finisher started in C# holds the closure itself (Finisher.SpareCall, C8f); brokenOff reaching a
// loaded one throws NotPorted (SpareMarker).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    /// <summary>
    /// finisher.js executionProfile's result: what a killing blow is (FINISHER.profile and its zone; a cut's or a blow's: gap, zone, blunt 1,
    /// lean 0, depth 0). Body and Drive are null in the second (no such key).
    /// </summary>
    public sealed class ExecutionProfile
    {
        public double? Body;
        public double Lean;
        public double Depth;
        public double Blunt;
        public double Gap;
        public double? Drive;
        public string Zone;
    }

    public static partial class FinisherFns
    {
        // ---- finisher.js:471 within, :573 logFinisher, :628 executionProfile ---------------------------------------------------------------

        /// <summary>Whether `man` is within `range` of him on the floor, and within 1.3 m up or down.</summary>
        public static bool Within(Fighter fighter, Fighter man, double range)
        {
            double dx = man.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3];
            double dz = man.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
            return JsMath.Hypot(dx, dz) <= range && System.Math.Abs(man.X[P.Pelvis * 3 + 1] - fighter.X[P.Pelvis * 3 + 1]) < 1.3;
        }

        /// <summary>The finisher's event: `kind`, his id and the man's, its effects.</summary>
        public static void LogFinisher(World world, Fighter fighter, string kind, Fighter target, List<string> effects) =>
            world.Events.Add(new SimEvent { Time = world.Time, Kind = kind, Attacker = fighter.Id, Defender = target.Id, Effects = effects });

        /// <summary>The blow that ends it with his weapon's harm in `state.mode`: a thrust's FINISHER.profile, a cut's or a blow's own; null with no edge or point.</summary>
        public static ExecutionProfile ExecutionProfileOf(AiData d, Fighter fighter, Finisher state)
        {
            WeaponHarm harm = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec.Harm : null;
            double cut = 0;
            double pierce = 0;
            bool any = false;
            if (harm != null && state.Mode == "swing" && harm.Has("swing")) { any = true; cut = harm.Swing.Cut ?? 0; pierce = harm.Swing.Pierce ?? 0; }
            if (harm != null && state.Mode == "thrust" && harm.Has("thrust")) { any = true; cut = harm.Thrust.Cut ?? 0; pierce = harm.Thrust.Pierce ?? 0; }
            if (!any || cut + pierce <= 0) return null;
            PunchFinisher profile = d.Finisher.Finisher.Profile;
            if (state.Mode == "thrust") return new ExecutionProfile { Body = profile.Body, Lean = profile.Lean, Depth = profile.Depth, Blunt = profile.Blunt, Gap = profile.Gap, Drive = profile.Drive, Zone = state.Entry.Zone };
            return new ExecutionProfile { Gap = profile.Gap, Zone = state.Entry.Zone, Blunt = 1, Lean = 0, Depth = 0 };
        }

        /// <summary>
        /// finisher.js:759 `fighter.punch.finisher = executionProfile(fighter, state)` as the census PunchFinisher: null, the thrust's
        /// `{ ...FINISHER.profile, zone }`, or an edge's `{ gap, zone, blunt: 1, lean: 0, depth: 0 }` with no body and no drive (PunchFinisher's
        /// `body` and `drive` optional since B-CEN, shape-overrides LATER; physics.js:10371 and :10538 read them `?? `).
        /// </summary>
        public static PunchFinisher PunchFinisherOf(ExecutionProfile profile) =>
            profile == null ? null : new PunchFinisher { Body = profile.Body, Lean = profile.Lean, Depth = profile.Depth, Blunt = profile.Blunt, Gap = profile.Gap, Drive = profile.Drive, Zone = profile.Zone };

        // ---- finisher.js:643 homeSince, :653 struckSince, :675 brokenOff, :820 pinWeightOn --------------------------------------------------

        /// <summary>Whether a blow of his has landed on the man's head or trunk since `time` (the events, newest first).</summary>
        public static bool HomeSince(World world, Fighter fighter, Fighter target, double time)
        {
            for (int index = world.Events.Count - 1; index >= 0; index -= 1)
            {
                SimEvent e = world.Events[index];
                if (e.Time < time) break;
                if (e.Kind == "landed" && e.Attacker == fighter.Id && e.Defender == target.Id && (IsText(e.Target, "head") || IsText(e.Target, "trunk"))) return true;
            }
            return false;
        }

        /// <summary>(Unity's own.) Whether the stab he made at `time` or after met the man and found neither a gap nor flesh.</summary>
        private static bool SkiddedSince(World world, Fighter fighter, Fighter target, double time)
        {
            bool met = false;
            for (int index = world.Events.Count - 1; index >= 0 && world.Events[index].Time >= time; index -= 1)
            {
                SimEvent e = world.Events[index];
                if (e.Attacker != fighter.Id || e.Defender != target.Id || (e.Kind != "landed" && e.Kind != "blocked")) continue;
                if (e.Gap != null || (e.Effects != null && e.Effects.Contains("run through"))) return false;
                met = true;
            }
            return met;
        }

        /// <summary>Whether a blow has landed on him since `time`.</summary>
        public static bool StruckSince(World world, Fighter fighter, double time)
        {
            for (int index = world.Events.Count - 1; index >= 0; index -= 1)
            {
                SimEvent e = world.Events[index];
                if (e.Time < time) break;
                if (e.Kind == "landed" && e.Defender == fighter.Id) return true;
            }
            return false;
        }

        private static bool IsText(JsValue value, string text) => value.Kind == JsKind.String && value.Text == text;

        /// <summary>brokenOff's stop on a loaded finisher's `spare` (a golden row that reaches it is Inconclusive, listed with this message).</summary>
        public const string SpareMarker = "finisher.js:684 state.spare(target): a loaded finisher holds the closure as the codec's marker (JsFunction), not the closure (C8f: only a finisher started in C# holds it, Finisher.SpareCall)";

        /// <summary>Why the finisher on `target` is broken off (brought down, struck, the man up or dead or gone, spared), or null to go on.</summary>
        public static string BrokenOff(AiData d, World world, Fighter fighter, Finisher state, Fighter target)
        {
            var spec = d.Finisher.Finisher;
            if (fighter.State != "up" || fighter.Netted != null || fighter.Mount != null) return "brought down";
            if (fighter.Stagger > 0 || fighter.Dazed > 0 || fighter.Pain != null || StruckSince(world, fighter, state.Started)) return "struck while he knelt";
            if (state.Phase == "approach" || state.Phase == "kneel" || (state.Phase == "thrust" && !(state.ThrustAt.HasValue && state.ThrustAt.Value != 0 && !double.IsNaN(state.ThrustAt.Value))))
            {
                bool lost = state.Standing ? target.State == "out" || (state.Tries > 0 && !(target.State == "up" && target.BrokenOpen > 0)) : !HelplessOnFloor(target) && !Hacs.Sim.Physics.Rising.HandsOnFloor(target);
                if (lost) return target.State == "out" ? "the man is dead" : state.Standing ? "he has recovered" : "the man is up";
                if (!Within(fighter, target, state.Standing ? spec.Execute.Lost : spec.Lost)) return "the man is gone";
                // (The man's case changed as he came: crawling off broken now, or his side beaten, and spared: the caller's `spare`, `state.spare?.(target)`.
                // A finisher started here holds the closure (Finisher.SpareCall); a loaded one holds the source's marker only, and what the closure
                // would say cannot be known: C8f, FinisherFns.Start.cs.)
                if (state.Spare != null)
                {
                    System.Func<Fighter, bool> spare = state.SpareCall ?? throw new NotPortedException(SpareMarker);
                    if (spare(target)) return "spares him";
                }
            }
            return null;
        }

        /// <summary>A man held down under a finisher stays down (FINISHER.holdDown at least).</summary>
        public static void PinWeightOn(AiData d, Fighter target)
        {
            if (target.State == "down") target.DownTimer = Js.Max(target.DownTimer, d.Finisher.Finisher.HoldDown);
        }
    }
}
