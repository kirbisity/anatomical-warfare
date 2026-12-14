// src/ai.js's functions that the census rerun of C8b part 2 found free (scratchpad c8b2/FREE.md): line for line, in the source's order.
// They call only ported functions; perceptionOf's `camera.at` is the census' View.At since A6 (F5).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>
    /// ai.js:1102 perceptionOf's result: the man played (`id`, -1 for a camera's watch), where he stands (`at`), the eye and the way it
    /// looks (`eye`, `ahead`), the cosine of the half view (`cos`) and the men fighting him (`engaged`, a Set of ids: his stroke at nobody
    /// has a null target, physics.js:3012, and the Set holds that null). A local object of the source, never kept on the world.
    /// It is the view ai.js:1004 hands tableduel.js keptInFull (`keptInFull(world, view, perceivedBy)`): the same object, read as
    /// IPerceptionView (B10a).
    /// </summary>
    public sealed class Perception : IPerceptionView
    {
        public double Id;
        public double[] At;
        public double[] Eye;
        public double[] Ahead;
        public double Cos;
        public OrderedSet<double?> Engaged;

        double[] IPerceptionView.At => At;
        double[] IPerceptionView.Eye => Eye;

        /// <summary>
        /// keptInFull's `view.engaged?.has(fighter.id)`: the ids of <see cref="Engaged"/>, its null left out (a man's id is a number, so `has`
        /// of one never meets the null: the same answer for every id), made once on the first read.
        /// </summary>
        OrderedSet<double> IPerceptionView.Engaged
        {
            get
            {
                if (Engaged == null) return null;
                if (_engagedIds == null)
                {
                    _engagedIds = new OrderedSet<double>();
                    foreach (double? id in Engaged) if (id != null) _engagedIds.Add(id.Value); // js-for-of
                }
                return _engagedIds;
            }
        }

        private OrderedSet<double> _engagedIds;
    }

    public static partial class AiFns
    {
        // ---- ai.js:1102 perceptionOf, :1128 perceivedBy -------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1102 perceptionOf: what the player perceives this think (AI.perceive): the man played (`world.perceiver`) where he stands,
        /// the view (the camera's `world.view`, or his own eyes'), and the men he is fighting; null with nobody played (or him out of it) and
        /// no large battle's camera to go by.
        /// </summary>
        public static Perception PerceptionOf(AiData d, World world)
        {
            double? id = world.Perceiver;
            Fighter man = id == null ? null : world.Fighters[(int)id.Value];
            AiPerceive spec = d.Ai.Ai.Perceive;
            if (man == null || man.State == "out" || man.Fled == true)
            {
                View camera = world.View;
                // (A large battle watched, or gone on with after the man played fell: what the camera takes in about the place it looks at,
                // `camera.at`, the page's mark. Nobody is fighting the watcher: ai.js:1100 NOBODY_ENGAGED, one empty Set never written, a new
                // empty OrderedSet here, as Sim holds no mutable static.)
                if (!TableDuelFns.TableOn(world) || camera?.At == null) return null;
                return new Perception { Id = -1, At = camera.At, Eye = camera.Eye, Ahead = camera.Ahead, Cos = JsMath.Cos(Js.Min(Math.PI, camera.Half + spec.FrameSlack)), Engaged = new OrderedSet<double?>() };
            }
            double[] at = { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, man.Yaw);
            View view = world.View;
            double[] eye = view != null ? view.Eye : at;
            double[] ahead = view != null ? view.Ahead : new[] { facing[0], facing[2] };
            double half = view != null ? view.Half + spec.FrameSlack : spec.Side;
            var engaged = new OrderedSet<double?>();
            if (man.Focus != null) engaged.Add(man.Focus);
            if (man.Punch != null) engaged.Add(man.Punch.Target);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Focus == man.Id || (other.Punch != null && other.Punch.Target == man.Id)) engaged.Add(other.Id);
            }
            return new Perception { Id = man.Id, At = at, Eye = eye, Ahead = ahead, Cos = JsMath.Cos(Js.Min(Math.PI, half)), Engaged = engaged };
        }

        /// <summary>ai.js:1128 perceivedBy: whether the player perceives this man deciding (AI.perceive); every man, with no perception.</summary>
        public static bool PerceivedBy(AiData d, Perception view, Fighter fighter)
        {
            if (view == null || fighter.Id == view.Id) return true;
            AiPerceive spec = d.Ai.Ai.Perceive;
            double x = fighter.X[P.Pelvis * 3];
            double z = fighter.X[P.Pelvis * 3 + 2];
            double apart = JsMath.Pow(x - view.At[0], 2) + JsMath.Pow(z - view.At[1], 2);
            if (apart <= spec.Close * spec.Close) return true;
            if (apart > spec.Sharp * spec.Sharp) return false;
            if (view.Engaged.Contains(fighter.Id)) return true;
            double dx = x - view.Eye[0];
            double dz = z - view.Eye[1];
            return dx * view.Ahead[0] + dz * view.Ahead[1] >= view.Cos * JsMath.Hypot(dx, dz);
        }

        // ---- ai.js:2011 pursuedByOthers -------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2011 pursuedByOthers: whether a broken man running (`other`) is left by `fighter` to others (AI.pursuit): in a battle, too
        /// far off to chase, or enough of his side already after him (`crowds`: the others of his side on each man, by id).
        /// </summary>
        public static bool PursuedByOthers(AiData d, World world, Fighter fighter, Fighter other, OrderedMap<double, double> crowds)
        {
            if (other.Panicked != true || !BattleField(d, world, fighter)) return false;
            AiPursuit spec = d.Ai.Ai.Pursuit;
            double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            return apart > ChaseReach(d, fighter, other) || (crowds.TryGetValue(other.Id, out double on) ? on : 0) >= spec.Chasers;
        }

        /// <summary><see cref="PursuedByOthers(AiData, World, Fighter, Fighter, OrderedMap{double, double})"/> with chooseFocus's counts (the same two tests, the same read of the crowd).</summary>
        internal static bool PursuedByOthers(AiData d, World world, Fighter fighter, Fighter other, CrowdCounts crowds)
        {
            if (other.Panicked != true || !BattleField(d, world, fighter)) return false;
            AiPursuit spec = d.Ai.Ai.Pursuit;
            double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            return apart > ChaseReach(d, fighter, other) || crowds.Get(other.Id) >= spec.Chasers;
        }

        // ---- ai.js:3056 brokenArms, :3628 horseFailing, :3715 battleField ---------------------------------------------------------------

        /// <summary>ai.js:3056 brokenArms: how many of his arms are lost to him, broken or cut off (0, 1 or 2).</summary>
        public static double BrokenArms(Tables t, Fighter fighter) => (Arms.ArmGone(t, fighter, "l") ? 1 : 0) + (Arms.ArmGone(t, fighter, "r") ? 1 : 0);

        /// <summary>ai.js:3628 horseFailing: a horse too far gone to stay on (AI.dismount): badly hurt, or bleeding fast and half way, or lame; a machine never.</summary>
        public static bool HorseFailing(AiData d, Tables t, Horse horse)
        {
            if ((horse.Spec as RobotDog)?.Machine == true) return false;
            HorseHealth health = Mounted.HorseHealthOf(t, horse);
            AiDismount spec = d.Ai.Ai.Dismount;
            return health != null && !health.Down && (health.Harm >= spec.At || (health.Bleeding && health.Harm >= spec.Bleeding) || health.Lame);
        }

        /// <summary>ai.js:3715 battleField: a battle on a closed field (not level mode's open stages), where the broken run, crawl, come back or leave.</summary>
        public static bool BattleField(AiData d, World world, Fighter fighter) =>
            world.Arena.Open != true && ((world.Sides != null && world.Sides.TryGetValue(fighter.Corner, out Side side) ? side.Men : 0) >= d.Ai.Ai.Rout.MinSide);

        // ---- ai.js:5630 outOfLine, :5698 inSight -----------------------------------------------------------------------------------------

        /// <summary>ai.js:5630 outOfLine: how long (s) his man is out of line now: reeling (a deflect), broken open, or his parried stroke still coming back.</summary>
        public static double OutOfLine(Fighter man)
        {
            Punch stroke = man.Punch;
            double coming = stroke != null && stroke.Stopped == true ? Js.Max(0, (stroke.Spec.Duration ?? double.NaN) - stroke.T) : 0;
            return Js.Max(Js.Max(man.Stagger, man.BrokenOpen ?? 0), coming);
        }

        /// <summary>ai.js:5698 inSight: whether `other` is within what this man can see ahead of him (physics sightAngle).</summary>
        public static bool InSight(Tables t, Fighter fighter, Fighter other)
        {
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] from =
            {
                other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 1] - fighter.X[P.Pelvis * 3 + 1], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2],
            };
            double length = JsMath.Hypot(from[0], from[2]);
            if (length == 0 || double.IsNaN(length)) length = 1e-6;   // (`|| 1e-6`)
            return (facing[0] * from[0] + facing[2] * from[2]) / length >= JsMath.Cos(GroundContact.SightAngle(t, fighter));
        }
    }
}
