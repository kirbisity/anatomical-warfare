// A stroke shown and given up (Unity's own): what it does to the man it was shown to, computer or player alike, whoever shows it. The guard he raised, or raises within a reaction's time of it, goes to
// the line he saw, and the blow that follows is a second thing to read while he is still answering the first: a man's second answer waits for his first (the refractory period, 0.15 to 0.3 s in every
// two-stimulus study). Before, a guard once up read the next blow as if nothing had been shown, and the played man's fresh guard went to wherever the true blow was: a feint cost its maker and did nothing.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Feints
    {
        /// <summary>How long after a stroke is given up a guard raised is still raised to it (s: a person's reaction); how long the line shown is remembered (s); and how long his second answer waits for his first
        /// (the refractory period: 0.15 to 0.3 s where two things to answer come so close; the least of it).</summary>
        private const double StillAnswered = 0.25, Remembered = 1, Waits = 0.15;

        /// <summary>
        /// Of his moves, the one that comes along the line furthest from the one shown (where each begins: MoveSpec.From): struck after a feint, it finds the guard on the other side. Null: none comes from
        /// anywhere else (60 degrees at the least).
        /// </summary>
        public static string OtherLine(Tables t, string shown, OrderedMap<string, double> moves)
        {
            double[] first = Line(t, shown);
            if (first == null) return null;
            string best = null;
            double least = 0.5;
            foreach (KeyValuePair<string, double> move in moves) // js-for-of
            {
                string name = move.Key;
                double[] line = name == shown ? null : Line(t, name);
                double alike = line == null ? 1 : V3.Dot(first, line);
                if (alike >= least) continue;
                least = alike;
                best = name;
            }
            return best;
        }

        private static double[] Line(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec move) && move.Kind == "strike" && move.Path == "blade" && move.Art != true && move.Couched == null && move.From?.Dir != null
            ? V3.Normalize(move.From.Dir) : null;

        /// <summary>He lets his stroke go before it is thrown: the man it was for has seen it, and where it was coming from.</summary>
        public static void GiveUp(World world, Fighter fighter)
        {
            Punch punch = fighter.Punch;
            fighter.Punch = null;
            fighter.JsSet("punch");
            if (punch == null || punch.Landed || punch.Spec.Path == "aim" || punch.Target == null || !(punch.Target >= 0) || punch.Target >= world.Fighters.Count) return;
            Fighter man = world.Fighters[(int)punch.Target.Value];
            if (man.Corner == fighter.Corner) return;
            man.Shown = punch;
            man.ShownAt = world.Time;
            // (As WeaponIntentFns.ThreatOf has it, in an array of its own.)
            Weapon blade = punch.Spec.Path == "blade" ? Arms.BladeFor(fighter, punch.Spec) : null;
            double[] hand = Fighters.Point(fighter.X, Fighters.ParticleIndex(world.Tables, blade != null && blade.Held ? blade.Main + "Hand" : punch.Spec.Limb));
            // (Pressed while it was shown: pressed at it.)
            if (man.GuardUp == true && (man.GuardSince ?? double.NegativeInfinity) >= world.Time - punch.Age) man.ShownPress = man.GuardSince ?? double.NaN;
            man.ShownPoint = blade != null && blade.Held ? V3.Add(hand, V3.Scale(blade.Dir, (blade.Spec.Length ?? 0) * 0.7)) : hand;
        }

        /// <summary>His guard has just gone up: to a stroke given up a moment ago, if one was; he cannot know that it was.</summary>
        public static void GuardRaised(World world, Fighter man)
        {
            if (man.Shown == null || world.Time - man.ShownAt > StillAnswered) return;
            man.ShownPress = man.GuardSince ?? double.NaN;
            if (man.BlowRead?.Punch == man.Shown) return;
            man.BlowRead = new BlowRead { Punch = man.Shown, Point = (double[])man.ShownPoint.Clone(), At = world.Time, Off = new double[] { 0, 0, 0 } };
            man.JsSet("blowRead");
        }

        /// <summary>Whether this press of his guard was made at a stroke only shown: it turns nothing else, and the next blow finds a guard held, not one timed to it.</summary>
        public static bool SpentOnAFeint(Fighter man) => man.Shown != null && man.ShownPress == man.GuardSince;

        /// <summary>Whether his guard is still where he was shown a blow that did not come, and not yet on this one.</summary>
        public static bool TakenIn(World world, Fighter man, Punch coming) =>
            // (A trained man reads a blow before it has begun, WORLD.guardRead `delay`: it is that reading the feint was made for. What follows he must see come, as an untrained man sees every blow.)
            man.Shown != null && coming != man.Shown && man.BlowRead?.Punch == man.Shown && world.Time - man.ShownAt < Remembered && (coming == null || coming.Age < world.Tables.Config.World.GuardRead.Delay[0] + Waits);
    }
}
