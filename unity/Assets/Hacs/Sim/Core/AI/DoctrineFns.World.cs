// src/doctrine.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line, in the source's order. Tables:
// d.Doctrine (DOCTRINE). A pod's spec reaches inHedge and packedAbout destructured (`{ hedge, hedgeWithin }`, `{ packed, packWithin }`): the
// numbers are the arguments here. laneClear reads DOCTRINE.pods.alpha by its name (one army's rank vocabulary: c8a/CENSUS.md).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class DoctrineFns
    {
        // ---- doctrine.js:283 laneClear, :302 inHedge --------------------------------------------------------------------------------------

        /// <summary>Whether the lane from `from` to `target` is clear of his own men standing (DOCTRINE.pods.alpha laneWidth, laneCrowd, laneFree).</summary>
        public static bool LaneClear(AiData d, World world, Fighter fighter, double[] from, Fighter target)
        {
            var spec = d.Doctrine.Doctrine.Pods.Alpha;
            double[] to = DocAt(target);
            double dx = to[0] - from[0];
            double dz = to[1] - from[1];
            double length = JsMath.Hypot(dx, dz);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double crowd = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man == fighter || man.Corner != fighter.Corner || man.State != "up") continue;
                double[] at = DocAt(man);
                double x = at[0];
                double z = at[1];
                double along = ((x - from[0]) * dx + (z - from[1]) * dz) / length;
                if (along < 0 || along > length - spec.LaneFree) continue;
                if (System.Math.Abs((x - from[0]) * -dz + (z - from[1]) * dx) / length < spec.LaneWidth) crowd += 1;
                if (crowd > spec.LaneCrowd) return false;
            }
            return true;
        }

        /// <summary>Whether he stands within `hedgeWithin` of a comrade on foot with a pole at least `hedge` long (a hedge of points).</summary>
        public static bool InHedge(World world, Fighter man, double hedge, double hedgeWithin)
        {
            double[] there = DocAt(man);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == man.Corner && other.Mount == null && other.State == "up" && other.Weapon != null && other.Weapon.Held && other.Weapon.Spec.Ranged != true
                    && other.Weapon.Spec.Length >= hedge && DocApart(DocAt(other), there) < hedgeWithin) return true;
            }
            return false;
        }

        // ---- doctrine.js:317 rideTo, :337 nearestFoe, :350 packedAbout, :673 footNear -----------------------------------------------------

        /// <summary>He rides for `at` (x, z) at up to `speed`, his horse's goal set; there, he turns to face `face` (or holds his heading).</summary>
        public static void RideTo(World world, Fighter fighter, double[] at, double speed, double[] face)
        {
            Horse horse = fighter.Mount;
            horse.GoalAt = world.Time;
            horse.JsSet("goalAt");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            double dx = at[0] - horse.At[0];
            double dz = at[1] - horse.At[1];
            double apart = JsMath.Hypot(dx, dz);
            if (apart < 1.5)
            {
                double heading = face != null ? DocHeading(face[0] - horse.At[0], face[1] - horse.At[1]) : horse.Yaw;
                double off = heading - horse.Yaw;
                off = JsMath.Atan2(JsMath.Sin(off), JsMath.Cos(off));
                horse.Goal = new Goal { Heading = heading, Speed = System.Math.Abs(off) > 0.4 ? Js.Min(1, horse.Paces?.Walk ?? 1) : 0 };
                horse.JsSet("goal");
                return;
            }
            horse.Goal = new Goal { Heading = DocHeading(dx, dz), Speed = Js.Min(speed, Js.Max(horse.Paces?.Walk ?? 1.5, apart * 0.8)) };
            horse.JsSet("goal");
        }

        /// <summary>How far the nearest foe standing (not grey, not fled) is from him (m), Infinity with none.</summary>
        public static double NearestFoe(World world, Fighter fighter)
        {
            double[] at = DocAt(fighter);
            double least = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != fighter.Corner && man.Corner != "grey" && man.State == "up" && man.Fled != true) least = Js.Min(least, DocApart(at, DocAt(man)));
            }
            return least;
        }

        /// <summary>Whether `packed` of his comrades on foot stand within `packWithin` of him.</summary>
        public static bool PackedAbout(World world, Fighter man, double packed, double packWithin)
        {
            double[] there = DocAt(man);
            double near = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other == man || other.Corner != man.Corner || other.Mount != null || !DocUp(other) || DocApart(DocAt(other), there) >= packWithin) continue;
                if ((near += 1) >= packed) return true;
            }
            return false;
        }

        /// <summary>Whether a foe on foot in the fight (not `except`) is within `within` of him.</summary>
        public static bool FootNear(World world, Fighter fighter, Fighter except, double within)
        {
            double[] at = DocAt(fighter);
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man != except && man.Mount == null && man.Corner != fighter.Corner && man.Corner != "grey" && DocUp(man) && DocApart(at, DocAt(man)) < within) return true;
            }
            return false;
        }

        // ---- doctrine.js:144 doctrineOfInputs, :149 sideDoctrine (C8b part 4: keepGenerals' inputs) ----------------------------------------

        /// <summary>`fighter.inputs` (doctrine.js:158's fallback where his body has none): a key the census never saw, read as absent (D19, AiStandInTests).</summary>
        public static BodyInputs FighterInputsOf(Fighter fighter) => null;

        /// <summary>`inputs.doctrine` (an army's): a key BodyInputs does not declare (census), read as absent (D19, AiStandInTests).</summary>
        internal static string InputsDoctrineOf(BodyInputs inputs) => null;

        /// <summary>`inputs.pod` (a man of a pod: the order's ranks, cast.js:1149 ORDER_PODS), truthy: a pod's name (A6b declares it).</summary>
        internal static bool InputsPodOf(BodyInputs inputs) => !string.IsNullOrEmpty(inputs.Pod);

        /// <summary>doctrine.js:144 doctrineOfInputs: the doctrine a man is of: his army's (inputs `doctrine`), else 'pods' for a man of a pod, else null.</summary>
        public static string DoctrineOfInputs(BodyInputs inputs) => (inputs == null ? null : InputsDoctrineOf(inputs)) ?? (inputs != null && InputsPodOf(inputs) ? "pods" : null);

        /// <summary>
        /// doctrine.js:149 sideDoctrine: the doctrine a side fights by (DOCTRINE `share` of its men of it), or null; read once a world
        /// (world.sideDoctrines keeps it, null too).
        /// </summary>
        public static string SideDoctrine(AiData d, World world, string corner)
        {
            if (world == null) return null;
            if (world.SideDoctrines == null) { world.SideDoctrines = new OrderedMap<string, string>(jsObjectKeys: true); world.JsSet("sideDoctrines"); }   // (`world.sideDoctrines ??= {}`)
            if (world.SideDoctrines.TryGetValue(corner, out string kept)) return kept;
            var counts = new OrderedMap<string, double>();
            double men = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != corner) continue;
                men += 1;
                string doctrine = DoctrineOfInputs(fighter.Body?.Inputs ?? FighterInputsOf(fighter));
                if (!string.IsNullOrEmpty(doctrine)) counts[doctrine] = (counts.TryGetValue(doctrine, out double had) ? had : 0) + 1;
            }
            string found = null;
            var names = new List<string>();
            counts.KeysInto(names);
            for (int i = 0; i < names.Count; i++) if (men != 0 && counts[names[i]] / men >= d.Doctrine.Doctrine.Share) found = names[i];
            world.SideDoctrines[corner] = found;
            return found;
        }
    }
}
