// physics/rising.js:516-588 (slice C7.2; night-r2 515af919): supportLimit, with what only it reads (centreOfMass, bracedOn, PUSHES, FEET).
// Getting up off the floor, the floor lifts him, not his own muscles. The rest of rising.js is C7.5a's (Physics/Rising.cs), which calls this
// at integration; riseForces (rising.js:61) is theirs: a placeholder here.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class RisingSupport
    {
        /// <summary>
        /// rising.js:580 PUSHES' entry: the joint it pushes from, the limb whose force it is, a hand (an arm's push), a foot standing. A foot's
        /// row holds no root (the source's `root: null`, night-r2: its push is aimed at his centre of mass, and `push.standing` is tested
        /// before the root is read): null here, so a read of it throws rather than finding a joint that happens to be unused.
        /// </summary>
        private sealed class Push
        {
            public readonly int? Root;
            public readonly string Side;
            public readonly bool Hand;
            public readonly bool Standing;

            public Push(int? root, string side, bool hand, bool standing)
            {
                Root = root;
                Side = side;
                Hand = hand;
                Standing = standing;
            }
        }

        private static readonly Push LeftArm = new Push(P.LShoulder, "l", true, false);
        private static readonly Push RightArm = new Push(P.RShoulder, "r", true, false);
        private static readonly Push LeftKnee = new Push(P.LHip, "l", false, false);
        private static readonly Push RightKnee = new Push(P.RHip, "r", false, false);
        private static readonly Push LeftFoot = new Push(null, "l", false, true);
        private static readonly Push RightFoot = new Push(null, "r", false, true);

        // rising.js:580 PUSHES[index]: what pushes through a part on the floor; null (undefined) for the trunk and the head.
        private static Push PushesOf(int index)
        {
            switch (index)
            {
                case P.LHand:
                case P.LElbow: return LeftArm;
                case P.RHand:
                case P.RElbow: return RightArm;
                case P.LKnee: return LeftKnee;
                case P.RKnee: return RightKnee;
                case P.LFoot: return LeftFoot;
                case P.RFoot: return RightFoot;
                default: return null;
            }
        }

        // rising.js:336 FEET.
        private static bool IsFoot(int index) => index == P.LFoot || index == P.RFoot;

        private static double Side(Sided<double> sided, string side) => side == "l" ? sided.L : sided.R;

        /// <summary>
        /// rising.js:516 supportLimit(fighter, acceleration): the muscles' pull upward on the body as a whole is no more than the floor
        /// can push back through what touches it: a hand, knee or foot on the floor as hard as its limb can now (riseForces) times how
        /// nearly what it pushes stands upright over it (a hand's shoulder, a knee's hip, a foot's whole body: his centre of mass); a hand
        /// braced on a standing leg's thigh too; anything else lying on the floor its own weight. What is asked beyond that is taken off
        /// every part alike (`acceleration`, each particle's, is changed), and the budget kept in fighter.riseBudget.
        /// </summary>
        public static void SupportLimit(World world, Fighter fighter, double[] acceleration)
        {
            Tables t = world.Tables;
            CfgWorldRise spec = t.Config.World.Rise;
            double gravity = t.Config.World.Gravity;
            (Sided<double> Arm, Sided<double> Leg) forces = SolverPending.RiseForces(world, fighter, Js.Max(0, fighter.MotorScale));
            // (A foot is on the floor while its toes are: the ankle up to `toes` m higher than it stands.)
            double ankle = fighter.Body.Lengths.Ankle + spec.Toes;
            // (Its points are slots of the world's pool, given back below.)
            V3Pool pool = world.Engine.Physics.Vec;
            int mark = pool.Mark();
            double[] centre = CentreOfMass(pool, fighter);
            double asked = 0;
            double mass = 0;
            double support = 0;
            for (int index = 0; index < P.Count; index += 1)
            {
                double kg = 1 / fighter.InvMass[index];
                mass += kg;
                asked += kg * (acceleration[index * 3 + 1] + gravity);
                Push push = PushesOf(index);
                if (!Down(t, fighter, ankle, index))
                {
                    if (push != null && push.Hand && BracedOn(pool, t, fighter, index, ankle)) support += Pushing(pool, t, fighter, forces, centre, push, index);
                    continue;
                }
                support += kg * gravity + (push != null ? Pushing(pool, t, fighter, forces, centre, push, index) : 0);
            }
            pool.Release(mark);
            fighter.RiseBudget = new RiseBudget { Asked = asked, Support = support, Weight = mass * gravity };
            if (asked <= support) return;
            double sag = (asked - support) / mass;
            for (int index = 0; index < P.Count; index += 1) acceleration[index * 3 + 1] -= sag;
        }

        // supportLimit's `down(index)`: the part is on the floor.
        private static bool Down(Tables t, Fighter fighter, double ankle, int index)
        {
            CfgWorldRise spec = t.Config.World.Rise;
            return fighter.X[index * 3 + 1] - Js.Coalesce(fighter.Lift, 0) - (IsFoot(index) ? Js.Max(ankle, fighter.Radius[index] + spec.Contact) : fighter.Radius[index] + spec.Contact) <= 0;
        }

        // supportLimit's `pushing(push, index)`: the limb's force, times how nearly upright what it pushes stands over the part (a standing
        // foot's, his centre of mass: `centre`, supportLimit's, taken once a call).
        private static double Pushing(V3Pool pool, Tables t, Fighter fighter, (Sided<double> Arm, Sided<double> Leg) forces, double[] centre, Push push, int index)
        {
            double strength = push.Hand ? Side(forces.Arm, push.Side) : Side(forces.Leg, push.Side) * (push.Standing ? 1 : t.Config.World.Rise.KneeShare);
            double[] root = push.Standing ? centre : pool.Point(fighter.X, push.Root.Value);
            double[] contact = pool.Point(fighter.X, index);
            double reach = V3.Length(pool.Sub(root, contact));
            return strength * (reach > 1e-6 ? Js.Max(0, (root[1] - contact[1]) / reach) : 0);
        }

        /// <summary>
        /// rising.js:550 centreOfMass(fighter) (night-r2): his centre of mass, all he wears with him: each particle's position by its mass
        /// (`1 / invMass`), summed in index order, then scaled once by one over the sum of the masses.
        /// </summary>
        private static double[] CentreOfMass(V3Pool pool, Fighter fighter)
        {
            double[] at = pool.Of(0, 0, 0);
            double mass = 0;
            for (int index = 0; index < P.Count; index += 1)
            {
                double kg = 1 / fighter.InvMass[index];
                mass += kg;
                for (int axis = 0; axis < 3; axis += 1) at[axis] += fighter.X[index * 3 + axis] * kg;
            }
            return pool.Scale(at, 1 / mass);
        }

        /// <summary>rising.js:562 bracedOn(fighter, hand, down): is this hand pressing on the thigh of a leg that stands on its foot (knee up)?</summary>
        private static bool BracedOn(V3Pool pool, Tables t, Fighter fighter, int hand, double ankle)
        {
            double[] at = pool.Point(fighter.X, hand);
            for (int sideAt = 0; sideAt < 2; sideAt += 1)
            {
                bool left = sideAt == 0;
                int foot = left ? P.LFoot : P.RFoot;
                int knee = left ? P.LKnee : P.RKnee;
                if (!Down(t, fighter, ankle, foot) || Down(t, fighter, ankle, knee)) continue;
                double[] hip = pool.Point(fighter.X, left ? P.LHip : P.RHip);
                double[] kneeAt = pool.Point(fighter.X, knee);
                double[] thigh = pool.Sub(kneeAt, hip);
                double along = Js.Max(0, Js.Min(1, V3.Dot(pool.Sub(at, hip), thigh) / Js.Max(1e-9, V3.Dot(thigh, thigh))));
                double gap = V3.Length(pool.Sub(at, pool.Add(hip, pool.Scale(thigh, along)))) - fighter.Radius[hand] - fighter.Radius[knee];
                if (gap < t.Config.World.Rise.Brace) return true;
            }
            return false;
        }
    }
}
