// src/finisher.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its table is FinisherTables
// (d.Finisher: FINISHER, gen-ai.mjs); MOVES are C2's. stopsIn and executionThrough read protectionAt (physics.js, C7.1): they wait for C8b, as
// does everything that reads a man (c8a/CENSUS.md) but finisherBlade, canFinish and helplessOnFloor, which read census fields only (class (b)).
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class FinisherFns
    {
        // ---- finisher.js:202 handFrom ----------------------------------------------------------------------------------------------------

        /// <summary>Where his hand is as the thrust starts (FINISHER.hand), kneeling at `place` to put the point to `aim`.</summary>
        public static double[] HandFrom(AiData d, double[] place, double[] aim)
        {
            double[] toward = { aim[0] - place[0], aim[2] - place[2] };
            double apart = Or(JsMath.Hypot(toward[0], toward[1]), 1);
            var hand = d.Finisher.Finisher.Hand;
            double over = Js.Min(hand.Over, apart);
            double x = toward[0] / apart;
            double z = toward[1] / apart;
            // (His right of the way he faces, x forward and z to his left: [z, -x].)
            return new[] { place[0] + x * over + z * hand.Right, aim[1] + hand.Rise, place[2] + z * over - x * hand.Right };
        }

        private static double Or(double x, double fallback) => x != 0 && !double.IsNaN(x) ? x : fallback;

        // ---- finisher.js:368 swingAcross, :375 scaleHarm ---------------------------------------------------------------------------------

        /// <summary>How much of a swing's stroke runs level (0..1): one less the share of the hand's way from its start to its end that is up or down.</summary>
        public static double SwingAcross(MoveSpec spec)
        {
            if (spec.From?.Hand == null || spec.To?.Hand == null) return 1;
            double[] way = V3.Sub(spec.To.Hand, spec.From.Hand);
            return 1 - Math.Abs(way[1]) / Or(V3.Length(way), 1);
        }

        /// <summary>A blow's harm taken at `share` (a new mix, each kind it has scaled), or the harm itself where there is none (null).</summary>
        public static HarmMix ScaleHarm(HarmMix harm, double share)
        {
            if (harm == null) return harm;
            return new HarmMix
            {
                Cut = harm.Cut.HasValue ? harm.Cut.Value * share : (double?)null,
                Pierce = harm.Pierce.HasValue ? harm.Pierce.Value * share : (double?)null,
                Blunt = harm.Blunt.HasValue ? harm.Blunt.Value * share : (double?)null,
            };
        }

        // ---- finisher.js:304 finisherBlade, :314 canFinish, :321 helplessOnFloor (census class (b)) ------------------------------------

        /// <summary>The blade the finisher is done with: "held" if he holds a dagger or knife; else a short sidearm of his kit, else the knife at his belt.</summary>
        public static string FinisherBlade(AiData d, Tables t, Fighter fighter)
        {
            Weapon held = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon : null;
            if (held != null && held.Spec.Hands == "one" && held.Spec.Length <= 0.4 && held.Spec.Harm.Thrust != null) return "held";
            string side = fighter.Body.Gear.Sidearm;
            WeaponSpec spec = !string.IsNullOrEmpty(side) ? t.Weapons.Weapons[side] : null;
            if (spec != null && spec.Hands == "one" && spec.Length <= d.Finisher.Finisher.Short && spec.Harm.Thrust != null && spec.Ranged != true) return side;
            return d.Finisher.Finisher.Belt;
        }

        /// <summary>Whether the fighter is in a state to kneel and strike: on his feet, steady, hands free.</summary>
        public static bool CanFinish(Fighter fighter) =>
            fighter.State == "up" && !fighter.Body.Gear.Unarmed && fighter.Crawling != true && !Truthy(fighter.Netted) && fighter.Mount == null && fighter.Finisher == null && fighter.Clinch == null
            && fighter.Pin == null && fighter.Pickup == null && !Truthy(fighter.Pain) && fighter.Reloading != true && !(fighter.Stagger > 0) && !(fighter.Dazed > 0)
            && !(fighter.Weapon != null && fighter.Weapon.Spec.Mounted == true);

        /// <summary>finisher.js:356 readyToExecute: on his feet, afoot, free, not hurting, steady.</summary>
        public static bool ReadyToExecute(Fighter fighter) =>
            fighter.State == "up" && fighter.Mount == null && !Truthy(fighter.Netted) && fighter.Finisher == null && !Truthy(fighter.Pain) && !(fighter.Stagger > 0) && !(fighter.Dazed > 0);

        /// <summary>Whether a man is helpless on the floor: down or on his knees and crawling, not yet out, not getting up.</summary>
        public static bool HelplessOnFloor(Fighter man)
        {
            if (man.State == "out" || man.Dormant == true || man.Fled == true || man.Mount != null || Truthy(man.Netted)) return false;
            // (On his knees by his own choice, the player's crawl, he is not helpless: he can strike and stand.)
            // (Nor on his knees fighting on from the ground, a leg gone and his nerve held: physics.js groundFight.)
            return man.State == "down" || (man.Crawling == true && man.CrawlChosen != true && man.GroundFight != true && man.State == "up");
        }

        // (A JS value's truth: undefined, null, false, 0, NaN and "" are false.)
        private static bool Truthy(JsValue v) =>
            v.Kind == JsKind.Bool ? v.Number != 0 : v.Kind == JsKind.Number ? v.Number != 0 && !double.IsNaN(v.Number) : v.Kind == JsKind.String ? !string.IsNullOrEmpty(v.Text) : !v.IsNullish;
    }
}
