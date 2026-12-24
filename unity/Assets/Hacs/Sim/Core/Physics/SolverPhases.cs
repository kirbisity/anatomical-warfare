// physics.js:5131-5155 and :5165-5189 (slice C7.2): stepWorld's substep lines for the solver, the bodies of Stepping's phases
// Select, Integrate, Constraints, Finish and Impulses (ENGINE-DESIGN 2.2, 7.2-7.4, 7.11, 7.12), in the source's order. They read
// the step's lists physicalMen filled (world.Engine.Physics: bodies, bodyIndex, stepEvery, posed) and share `moving` and
// `movingSpan` across the substep, as the source's module variables.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public static class SolverPhases
    {
        /// <summary>
        /// :5131-5140. The men this substep moves, and each one's span (h, or a coarse man's `every` x h): none at a rate of 0, none
        /// off his turn, none cut in two (stepHalves steps the halves), none asleep.
        /// </summary>
        public static void Select(World world, in Substep s)
        {
            PhysicsState physics = world.Engine.Physics;
            List<Fighter> bodies = physics.Bodies;
            physics.Moving.Clear();
            physics.MovingSpan.Clear();
            // (A man cut through the trunk is two limp bodies, stepped below: stepHalves.)
            for (int at = 0; at < bodies.Count; at += 1)
            {
                Fighter fighter = bodies[at];
                int every = physics.StepEvery[physics.BodyIndex[at]];
                // (Once a step: a sleeper whose support is awake is woken, to fall or settle whole; a limp man awake notes anew this step what he lies on.)
                if (s.Index == 0 && fighter.Halves == null && fighter.Dormant != true && (fighter.RestsOnA != null || fighter.RestsOnB != null))
                {
                    if (!Solver.Asleep(world.Tables, fighter)) { fighter.RestsOnA = null; fighter.RestsOnB = null; }
                    else if (Solver.SupportAwake(world.Tables, fighter)) Solver.Rouse(fighter);
                }
                if (every == 0 || s.Index % every != every - 1 || fighter.Halves != null || Solver.Asleep(world.Tables, fighter)) continue;
                physics.Moving.Add(fighter);
                physics.MovingSpan.Add(every == 1 ? s.H : every * s.H);
            }
        }

        /// <summary>:5141-5147. Each moving man: a limp body's tone, the muscles and the move (integrate), a rider kept in his seat.</summary>
        public static void Integrate(World world, in Substep s)
        {
            PhysicsState physics = world.Engine.Physics;
            for (int at = 0; at < physics.Moving.Count; at += 1)
            {
                Fighter fighter = physics.Moving[at];
                double own = physics.MovingSpan[at];
                if (Solver.IsLimp(fighter)) Solver.RelaxedTone(world.Tables, fighter, own);
                Motors.Integrate(world, fighter, own, s.Time);
                if (fighter.Mount != null) Mounted.SeatRider(world, fighter, own);
            }
        }

        /// <summary>:5148-5155. Each moving man: his bones, his joints' limits, and the weapons in his hands.</summary>
        public static void Constraints(World world, in Substep s)
        {
            PhysicsState physics = world.Engine.Physics;
            for (int at = 0; at < physics.Moving.Count; at += 1)
            {
                Fighter fighter = physics.Moving[at];
                double own = physics.MovingSpan[at];
                Solver.SolveConstraints(fighter, own);
                Solver.SolveJointLimits(world, fighter, own);
                if (fighter.Weapon != null && fighter.Weapon.Held) WeaponPose.UpdateWeapon(world, fighter, own, fighter.Weapon);
                if (fighter.OffWeapon != null && fighter.OffWeapon.Held) WeaponPose.UpdateWeapon(world, fighter, own, fighter.OffWeapon);
            }
        }

        /// <summary>
        /// :5165-5187. Each body: a man cut in two steps his halves (stepHalves); a posed man is left; one asleep is held still; the rest,
        /// on his turn: the floor (collideGround), his velocities from the substep's motion, the pose's speed kept (holdPoseVelocity),
        /// what the limits stop (stopAtLimits), his limbs' turn resisted (resistLimbTwist), settling, his seat.
        /// Held still is held whole: a sleeper's bones, joints and floor are not solved, so whatever pushed some
        /// part of him this substep (a body lying on his, a horse, a shield, a haft) is undone, and he lies as he was put (his previous
        /// places, which a placement moves with him and a push does not). Kept as it came, a push on his neck and hips alone sank his
        /// trunk through his own arm and into the ground, a little every substep. What is to move him wakes him first (Knocks.DeliverImpulse).
        /// </summary>
        public static void Finish(World world, in Substep s)
        {
            Tables t = world.Tables;
            PhysicsState physics = world.Engine.Physics;
            List<Fighter> bodies = physics.Bodies;
            for (int at = 0; at < bodies.Count; at += 1)
            {
                Fighter fighter = bodies[at];
                if (fighter.Halves != null)
                {
                    if (fighter.Dormant != true) SolverPending.StepHalves(world, fighter, s.H, s.Time);
                    continue;
                }
                if (physics.Posed[physics.BodyIndex[at]] != 0) continue;
                if (Solver.Asleep(t, fighter))
                {
                    System.Array.Copy(fighter.Prev, fighter.X, fighter.X.Length);
                    System.Array.Clear(fighter.V, 0, fighter.V.Length);
                    continue;
                }
                int every = physics.StepEvery[physics.BodyIndex[at]];
                if (every == 0 || s.Index % every != every - 1) continue;
                double own = every == 1 ? s.H : every * s.H;
                GroundContact.CollideGround(world, fighter, own, world.Arena);
                for (int index = 0; index < fighter.V.Length; index += 1) fighter.V[index] = (fighter.X[index] - fighter.Prev[index]) / own;
                if (fighter.PoseVelocityF32 != null) SolverPending.HoldPoseVelocity(world, fighter, own);
                Solver.StopAtLimits(t, fighter);
                Solver.ResistLimbTwist(world, fighter);
                Solver.SettleWhenStill(t, fighter, own);
                if (fighter.Mount != null) Mounted.SeatRider(world, fighter, own);
            }
        }

        /// <summary>:5188-5189. Every push queued this substep delivered (deliverImpulse), then a new empty list (not a Clear).</summary>
        public static void Impulses(World world)
        {
            List<Impulse> pending = world.PendingImpulses;
            for (int at = 0; at < pending.Count; at += 1) Knocks.DeliverImpulse(world.Tables, pending[at]);
            world.PendingImpulses = new List<Impulse>();
        }
    }
}
