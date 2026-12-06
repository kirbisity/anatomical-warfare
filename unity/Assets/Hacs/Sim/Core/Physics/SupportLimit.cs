// physics/rising.js:487-555 (slice C7.2): supportLimit, with what only it reads (bracedOn, PUSHES, FEET). Getting up off the floor,
// the floor lifts him, not his own muscles. The rest of rising.js is C7.5a's (Physics/Rising.cs), which calls this at integration;
// riseForces (rising.js:61) is theirs: a placeholder here.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class RisingSupport
    {
        /// <summary>rising.js:550 PUSHES' entry: the joint it pushes from, the limb whose force it is, a hand (an arm's push), a foot standing.</summary>
        private sealed class Push
        {
            public readonly int Root;
            public readonly string Side;
            public readonly bool Hand;
            public readonly bool Standing;

            public Push(int root, string side, bool hand, bool standing)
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
        private static readonly Push LeftFoot = new Push(P.LHip, "l", false, true);
        private static readonly Push RightFoot = new Push(P.RHip, "r", false, true);

        // rising.js:550 PUSHES[index]: what pushes through a part on the floor; null (undefined) for the trunk and the head.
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
        /// rising.js:500 supportLimit(fighter, acceleration): the muscles' pull upward on the body as a whole is no more than the floor
        /// can push back through what touches it: a hand, knee or foot on the floor as hard as its limb can now (riseForces) times how
        /// nearly its limb stands upright over it; a hand braced on a standing leg's thigh too; anything else lying on the floor its own
        /// weight. What is asked beyond that is taken off every part alike (`acceleration`, each particle's, is changed), and the
        /// budget kept in fighter.riseBudget.
        /// </summary>
        public static void SupportLimit(World world, Fighter fighter, double[] acceleration)
        {
            Tables t = world.Tables;
            CfgWorldRise spec = t.Config.World.Rise;
            double gravity = t.Config.World.Gravity;
            (Sided<double> Arm, Sided<double> Leg) forces = SolverPending.RiseForces(world, fighter, Js.Max(0, fighter.MotorScale));
            // (A foot is on the floor while its toes are: the ankle up to `toes` m higher than it stands.)
            double ankle = fighter.Body.Lengths.Ankle + spec.Toes;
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
                    if (push != null && push.Hand && BracedOn(t, fighter, index, ankle)) support += Pushing(t, fighter, forces, push, index);
                    continue;
                }
                support += kg * gravity + (push != null ? Pushing(t, fighter, forces, push, index) : 0);
            }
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

        // supportLimit's `pushing(push, index)`: the limb's force, times how nearly upright it stands over the part.
        private static double Pushing(Tables t, Fighter fighter, (Sided<double> Arm, Sided<double> Leg) forces, Push push, int index)
        {
            double strength = push.Hand ? Side(forces.Arm, push.Side) : Side(forces.Leg, push.Side) * (push.Standing ? 1 : t.Config.World.Rise.KneeShare);
            double[] root = SolverPending.Point(fighter.X, push.Root);
            double[] contact = SolverPending.Point(fighter.X, index);
            double reach = V3.Length(V3.Sub(root, contact));
            return strength * (reach > 1e-6 ? Js.Max(0, (root[1] - contact[1]) / reach) : 0);
        }

        /// <summary>rising.js:533 bracedOn(fighter, hand, down): is this hand pressing on the thigh of a leg that stands on its foot (knee up)?</summary>
        private static bool BracedOn(Tables t, Fighter fighter, int hand, double ankle)
        {
            double[] at = SolverPending.Point(fighter.X, hand);
            for (int sideAt = 0; sideAt < 2; sideAt += 1)
            {
                bool left = sideAt == 0;
                int foot = left ? P.LFoot : P.RFoot;
                int knee = left ? P.LKnee : P.RKnee;
                if (!Down(t, fighter, ankle, foot) || Down(t, fighter, ankle, knee)) continue;
                double[] hip = SolverPending.Point(fighter.X, left ? P.LHip : P.RHip);
                double[] kneeAt = SolverPending.Point(fighter.X, knee);
                double[] thigh = V3.Sub(kneeAt, hip);
                double along = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(at, hip), thigh) / Js.Max(1e-9, V3.Dot(thigh, thigh))));
                double gap = V3.Length(V3.Sub(at, V3.Add(hip, V3.Scale(thigh, along)))) - fighter.Radius[hand] - fighter.Radius[knee];
                if (gap < t.Config.World.Rise.Brace) return true;
            }
            return false;
        }
    }
}
