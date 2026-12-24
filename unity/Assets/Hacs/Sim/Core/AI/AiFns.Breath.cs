// When a man on foot runs and when he walks, by the breath he has (Unity's own): the web's AI ran wherever its rules said run, a run having cost nothing, and never ran a man down who kept
// just ahead of him. What each looks at is what he knows: the gap, whether it is closing, and how blown he is himself.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>
        /// He starts a chase with `ChaseFrom` of his bar (what AI.breather calls his wind back: 0.7), and gives it up to a walk at `ChaseUntil`; a run in to a fight leaves him as much.
        /// Estimates: a man counts himself blown at 0.3 (AI.breather), and a stroke in armour takes about 0.055, so with half his bar he has three or four strokes in him when he comes up.
        /// </summary>
        private const double ChaseFrom = 0.7, ChaseUntil = 0.5;

        /// <summary>His man goes away from him at more than a step's drift (m/s), and he gains less than this on him (m/s): he is being led, not closing.</summary>
        private const double Leaving = 0.4, Gaining = 0.5;

        /// <summary>The gap past his reach (m) at which he is not yet in the fight; past `ChaseWithin` it is not a chase but a run in; the last metres (m) any man runs.</summary>
        private const double ChaseGap = 0.4, ChaseWithin = 15, LastSteps = 5;

        /// <summary>Seconds since he was last in reach of a man before it is a chase.</summary>
        private const double ChaseAfter = 3;

        /// <summary>
        /// After his think: a man who goes for an enemy who keeps ahead of him breaks into a run while his breath allows, and walks when it does not. Not a man in a rank, on a horse, with
        /// orders to be somewhere, waiting his turn, getting his wind, or at a blow or a guard.
        /// </summary>
        public static void RunHimDown(World world, Fighter fighter)
        {
            if (fighter.State != "up" || fighter.Mount != null || fighter.Slot != null || fighter.GoTo != null || fighter.Panicked == true || fighter.AiBreather != null || fighter.Crawling == true
                || fighter.Punch != null || fighter.Defence != null || fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null || fighter.WaitingAt == world.Time
                || fighter.Body.Gear.Machine || fighter.Focus == null) return;
            Fighter man = JsObj.At(world.Fighters, fighter.Focus.Value);
            if (man == null || man.State != "up" || man.Mount != null || !IntentFns.Hostile(man, fighter)) return;
            // (Nobody runs after a man who has only stepped back out of the exchange.)
            if (world.Time - (fighter.ContactAt ?? double.NegativeInfinity) < ChaseAfter) return;
            // (A shooter with a shot in hand stands off by his own rule.)
            if (fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Ranged == true && fighter.Weapon.Spent != true) return;
            double toX = HipX(man) - HipX(fighter), toZ = HipZ(man) - HipZ(fighter), apart = JsMath.Hypot(toX, toZ);
            double gap = apart - Wounding.ReachOf(fighter);
            if (gap < ChaseGap || gap > ChaseWithin) return;
            double[] his = man.RootVelocity;
            double leaving = his == null ? 0 : (his[0] * toX + his[1] * toZ) / apart;
            bool running = fighter.GaitRun == true;
            // (Once running after him he runs till he has him or his man stands.)
            if (leaving < Leaving || (!running && ClosingSpeed(fighter, man, apart) > Gaining)) return;
            if (fighter.Stamina < (running ? ChaseUntil : ChaseFrom)) return;
            fighter.Move = 1;
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = true;
            fighter.JsSet("running");
        }

        /// <summary>
        /// After his think and his place: told to run (to a place, or in at a man), he walks as much of the way first as leaves him half his bar at the end of it. A man getting away runs while
        /// he can.
        /// </summary>
        public static void WalkBeforeHeRuns(World world, Fighter fighter)
        {
            if (fighter.Running != true || fighter.State != "up" || fighter.Mount != null || fighter.Panicked == true || fighter.Body.Gear.Machine || fighter.Rush != null) return;
            if (fighter.GoTo != null && ReferenceEquals(fighter.GoTo, fighter.AiEscape)) return;
            double far;
            if (fighter.GoTo != null) far = JsMath.Hypot(fighter.GoTo[0] - HipX(fighter), fighter.GoTo[2] - HipZ(fighter));
            else
            {
                Fighter man = fighter.Focus == null ? null : JsObj.At(world.Fighters, fighter.Focus.Value);
                if (man == null) return;
                far = JsMath.Hypot(HipX(man) - HipX(fighter), HipZ(man) - HipZ(fighter)) - Wounding.ReachOf(fighter);
            }
            if (far <= LastSteps) return;
            double cost = HeatFns.RunCost(world, fighter);
            if (cost <= 0 || far * cost <= fighter.Stamina - ChaseUntil) return;
            fighter.Running = false;
            fighter.JsSet("running");
        }
    }
}
