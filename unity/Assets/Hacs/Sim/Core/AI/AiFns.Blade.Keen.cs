// C8e (the lead's, 2026-12-07: in no lane's range, and decide cannot pass a foot fight without them): src/movefit.js:29 fitSense and
// src/parrykeen.js:60 timedParryAt, line for line, under D1's seam signatures (DecidePending.cs FitSense, TimedParryAt). Tables: d.MoveFit
// (MOVE_FIT), d.ParryKeen (PARRY_KEEN.timed). guardReading is A2's (Physics/WeaponIntent.cs); deflectWindow is ported (Physics/IntentDeflect.cs).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>
        /// movefit.js:29 fitSense: what a man sees of his man for choosing a move (moveFit): his weapon's point in line with him (the
        /// blade pointing at his hips, its tip nearer him than the hand by `ahead`), and his guard high (both hands above his chest).
        /// </summary>
        public static FitSense FitSense(AiData d, Tables t, Fighter fighter, Fighter opponent)
        {
            var spec = d.MoveFit.MoveFit;
            double[] hips = Fighters.Point(fighter.X, P.Pelvis);
            Weapon weapon = opponent.Weapon != null && opponent.Weapon.Held && opponent.Weapon.Spec.Ranged != true ? opponent.Weapon : null;
            bool inLine = false;
            if (weapon?.Tip != null)
            {
                double[] hand = PointNamed(t, opponent.X, weapon.Main + "Hand");
                double[] toMe = { hips[0] - hand[0], 0, hips[2] - hand[2] };
                double flat = JsMath.Hypot(toMe[0], toMe[2]);
                double[] dir = weapon.Dir;
                double level = JsMath.Hypot(dir[0], dir[2]);
                double pointing = flat > 1e-6 && level > 1e-6 ? (dir[0] * toMe[0] + dir[2] * toMe[2]) / (flat * JsMath.Hypot(dir[0], dir[1], dir[2])) : 0;
                double tipNearer = flat - JsMath.Hypot(hips[0] - weapon.Tip[0], hips[2] - weapon.Tip[2]);
                inLine = pointing > spec.InLineCos && tipNearer > spec.Ahead;
            }
            double chest = opponent.X[P.Pelvis * 3 + 1] + (opponent.X[P.Neck * 3 + 1] - opponent.X[P.Pelvis * 3 + 1]) * spec.GuardHigh;
            bool guardHigh = opponent.X[P.LHand * 3 + 1] > chest && opponent.X[P.RHand * 3 + 1] > chest;
            return new FitSense { InLine = inLine, GuardHigh = guardHigh };
        }

        /// <summary>
        /// parrykeen.js:60 timedParryAt(world, fighter, punch, random, { held = false }): when (world time) a man who reads blows meets this one
        /// with a deflect timed to its coming home (PARRY_KEEN.timed): `chance` × his reading ^ `power` of the blows, aimed `aim` of his
        /// deflect window before it meets him (`meet` of its reach out), off by his `error`; null if he does not, or it is too late.
        /// </summary>
        public static double? TimedParryAt(AiData d, World world, Fighter fighter, Punch punch, Rng random, TimedParryOptions options = null)
        {
            bool held = options?.Held ?? false;
            var spec = d.ParryKeen.ParryKeen.Timed;
            double? reading = WeaponIntentFns.GuardReading(world.Tables, fighter);
            double read = reading ?? double.NaN;
            if (reading == null || read == 0 || double.IsNaN(read) || (fighter.GuardUp == true && !held) || !Held(fighter) || fighter.Shield != null) return null;
            if (random.Next() >= spec.Chance * JsMath.Pow(read, spec.Power)) return null;
            double meetsIn = spec.Meet * N(punch.Spec.ExtendUntil) - punch.Age; // (`punch.age ?? punch.t`: the census's Punch always has its age)
            double error = (spec.Error[0] + (spec.Error[1] - spec.Error[0]) * read) * (2 * random.Next() - 1);
            double wait = meetsIn - spec.Aim * Deflect.DeflectWindow(world, fighter) + error;
            return wait > 0 ? world.Time + wait : (double?)null;
        }
    }
}
