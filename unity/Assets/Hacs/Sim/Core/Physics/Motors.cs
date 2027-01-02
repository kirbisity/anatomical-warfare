// physics.js:6590-6829 (slice C7.2): the muscles. Where each part's muscle drives it (motorTarget, standingTarget), the integrator
// that drives and moves every part (integrate, moveParticle), the force a muscle has now (motorForceNow, handHealth) and each
// limb's share of its strength (limbShares). No motor objects (ENGINE-DESIGN 3.1): a motor is Tables.ParticleInfo[index] and
// body.motorForce[index] with the man's state. The source's module scratch (motorAim, motorVelocity, want, accelerations) is
// world.Engine.Physics' (design 1.3), so a function that uses it takes the world; one that reads WORLD only takes `Tables t`.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// A part's muscle target and the velocity it is driven at: standingTarget's `{ target, velocity }` (physics.js:6637), the shape
    /// riseTarget and diveRollTarget return too.
    /// </summary>
    public sealed class PartTarget
    {
        public double[] Target;
        public double[] Velocity;
    }

    public static class Motors
    {
        /// <summary>
        /// physics.js:6596 motorTarget(fighter, index): getting up, where the rise's stage (or a forward roll) puts the part; otherwise
        /// where he stands. Into world.Engine.Physics.MotorAim and MotorVelocity (read before the next part is asked for).
        /// </summary>
        public static void MotorTarget(World world, Fighter fighter, int index)
        {
            PhysicsState scratch = world.Engine.Physics;
            // In a forward roll, the parts go where its model puts them (physics/diveroll.js).
            if (fighter.State == FighterStates.Rising && SolverPending.HasDiveRoll(fighter))
            {
                SolverPending.DiveRollTargetInto(world.Tables, fighter, index, scratch.MotorAim, scratch.MotorVelocity);
                return;
            }
            if (fighter.State == FighterStates.Rising && fighter.Rise != null)
            {
                SolverPending.RiseTargetInto(world.Tables, fighter, index, scratch, scratch.MotorAim, scratch.MotorVelocity);
                return;
            }
            StandingTargetInto(world.Tables, fighter, index, scratch.MotorAim, scratch.MotorVelocity, scratch);
        }

        private static void Copy3(double[] into, double[] from)
        {
            into[0] = from[0];
            into[1] = from[1];
            into[2] = from[2];
        }

        private static void Set3(double[] into, double x, double y, double z)
        {
            into[0] = x;
            into[1] = y;
            into[2] = z;
        }

        /// <summary>physics.js:6626 toWorldInto(fighter, local, into): toWorld (:2815), written into `into` (the same sums, in the same order).</summary>
        public static void ToWorldInto(Fighter fighter, double[] local, double[] into)
        {
            double cos = Yaw.Cos(fighter.Yaw);
            double sin = Yaw.Sin(fighter.Yaw);
            Set3(into, fighter.Root[0] + (local[0] * cos + local[2] * sin), local[1] + Js.Coalesce(fighter.Lift, 0), fighter.Root[1] + (-local[0] * sin + local[2] * cos));
        }

        /// <summary>physics.js:6633 standingTarget(fighter, index): a standing part's muscle target, fresh arrays.</summary>
        public static PartTarget StandingTarget(Tables t, Fighter fighter, int index)
        {
            var target = new double[] { 0, 0, 0 };
            var velocity = new double[] { 0, 0, 0 };
            StandingTargetInto(t, fighter, index, target, velocity, null);
            return new PartTarget { Target = target, Velocity = velocity };
        }

        // (`scratch` null: fresh arrays, for a caller that has no world; else the world's pool, no new array.)
        internal static void StandingTargetInto(Tables t, Fighter fighter, int index, double[] target, double[] velocity, PhysicsState scratch)
        {
            ParticleInfo info = t.ParticleInfo[index];
            double[] desired = fighter.Desired[index];
            // Kneeling to hold a man down, the legs go where the kneel puts them.
            if ((fighter.Pin != null || fighter.Crawling == true || SolverPending.OnKnees(fighter)) && info.Leg)
            {
                ToWorldInto(fighter, desired, target);
                Set3(velocity, 0, 0, 0);
                return;
            }
            // (In a jump's flight the feet go with the hips, under them.)
            if (info.Foot)
            {
                if (scratch != null)
                {
                    int footMark = scratch.Vec.Mark();
                    Feet.FootTargetInto(scratch.Vec, t.Config, fighter, Side(fighter.Feet, info.Side), target);
                    scratch.Vec.Release(footMark);
                    if (SolverPending.InJumpFlight(fighter)) SolverPending.PointInto(velocity, fighter.V, P.Pelvis);
                    else Feet.SwingVelocityInto(t.Config, fighter, Side(fighter.Feet, info.Side), velocity);
                    return;
                }
                Copy3(target, Feet.FootTarget(t.Config, fighter, Side(fighter.Feet, info.Side)));
                if (SolverPending.InJumpFlight(fighter)) SolverPending.PointInto(velocity, fighter.V, P.Pelvis);
                else Copy3(velocity, Feet.SwingVelocity(t.Config, fighter, Side(fighter.Feet, info.Side)));
                return;
            }
            if (info.Knee)
            {
                string side = info.Side;
                if (Side(fighter.Feet, side).Lifted == true)
                {
                    ToWorldInto(fighter, desired, target);
                    SolverPending.PointInto(velocity, fighter.V, info.Hip.Value);
                    return;
                }
                if (scratch != null)
                {
                    StandingKneeInto(t, fighter, info, scratch, target);
                    SolverPending.PointInto(velocity, fighter.V, info.Hip.Value);
                    return;
                }
                double[] hip = SolverPending.Point(fighter.X, info.Hip.Value);
                double[] foot = Feet.FootTarget(t.Config, fighter, Side(fighter.Feet, side));
                double kneeOut = t.Pose.Pose.KneeOut;
                double @out = fighter.RunPose > 0 ? kneeOut + (t.Config.World.RunMode.KneeOut - kneeOut) * fighter.RunPose.Value : kneeOut;
                double[] pole = Yaw.Rotate(new double[] { 1, 0, side == "l" ? @out : -@out }, fighter.Yaw);
                Lengths L = fighter.Body.Lengths;
                double[] knee = Pose.TwoBoneIK(hip, foot, L.Thigh, L.Shank, pole);
                // Where the hips have turned the knee further than they can, it comes round.
                TrunkAxes axes = Joints.TrunkAxes(SolverPending.Point(fighter.X, P.Pelvis), SolverPending.Point(fighter.X, P.Neck), SolverPending.Point(fighter.X, P.LHip), SolverPending.Point(fighter.X, P.RHip));
                Copy3(target, Joints.SwivelIntoRange(t, axes, "leg", side, hip, knee, foot, margin: t.Config.World.LimbTwist.SoftBand));
                SolverPending.PointInto(velocity, fighter.V, info.Hip.Value);
                return;
            }
            if (info.Anchor == null)
            {
                ToWorldInto(fighter, desired, target);
                Set3(velocity, fighter.RootVelocity[0], 0, fighter.RootVelocity[1]);
                return;
            }
            // Most parts: where the pose puts it from its anchor, turned to the way he faces, from where the anchor is.
            int anchor = info.Anchor.Value;
            double[] from = fighter.Desired[anchor];
            double cos = Yaw.Cos(fighter.Yaw);
            double sin = Yaw.Sin(fighter.Yaw);
            double[] x = fighter.X;
            int at = anchor * 3;
            double dx = desired[0] - from[0];
            double dz = desired[2] - from[2];
            Set3(target, x[at] + (dx * cos + dz * sin), x[at + 1] + (desired[1] - from[1]), x[at + 2] + (-dx * sin + dz * cos));
            SolverPending.PointInto(velocity, fighter.V, anchor);
        }

        // standingTarget's knee, the same sums over the pool (no new array while the knee is in its range; out of it, joints.js's swivel as it was).
        private static void StandingKneeInto(Tables t, Fighter fighter, ParticleInfo info, PhysicsState scratch, double[] target)
        {
            V3Pool v = scratch.Vec;
            int mark = v.Mark();
            string side = info.Side;
            double[] hip = v.Point(fighter.X, info.Hip.Value);
            double[] foot = v.Take();
            Feet.FootTargetInto(v, t.Config, fighter, Side(fighter.Feet, side), foot);
            double kneeOut = t.Pose.Pose.KneeOut;
            double @out = fighter.RunPose > 0 ? kneeOut + (t.Config.World.RunMode.KneeOut - kneeOut) * fighter.RunPose.Value : kneeOut;
            double[] pole = v.YawRotate(1, 0, side == "l" ? @out : -@out, fighter.Yaw);
            Lengths L = fighter.Body.Lengths;
            double[] knee = Pose.TwoBoneIK(v, hip, foot, L.Thigh, L.Shank, pole);
            // Where the hips have turned the knee further than they can, it comes round.
            TrunkAxes axes = Joints.TrunkAxesInto(scratch.Vec.AxesA, v.Point(fighter.X, P.Pelvis), v.Point(fighter.X, P.Neck), v.Point(fighter.X, P.LHip), v.Point(fighter.X, P.RHip));
            double margin = t.Config.World.LimbTwist.SoftBand;
            // (SwivelIntoRange gives the knee itself where its range holds: only when it does not does it build anything.)
            double excess = 0;
            if (axes != null) excess += System.Math.Abs(Joints.TwistExcessFast(t, "leg", Joints.LimbTwistInto(scratch.Vec.TurnA, t, axes, "leg", side, hip, knee, foot), margin));
            double[] swivelled = axes == null || excess == 0 ? knee : Joints.SwivelIntoRange(v, t, axes, "leg", side, hip, knee, foot, margin: margin);
            Copy3(target, swivelled);
            v.Release(mark);
        }

        /// <summary>
        /// physics.js:6698 integrate(fighter, h, time): each part driven towards its target by its muscle (a spring-damper capped by
        /// the muscle's force, less as the limb already moves that way: Hill) against gravity, and moved; getting up off the floor,
        /// all of them together once the floor has said what it lifts (supportLimit).
        /// </summary>
        public static void Integrate(World world, Fighter fighter, double h, double time)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            PhysicsState scratch = world.Engine.Physics;
            double[] want = scratch.Want;
            double[] accelerations = scratch.Accelerations;
            // (Past WORLD.heat.weakFrom the heat weakens him too: heatStrength.)
            double fatigue = Overdraft.FatigueScale(t.Config, fighter.Stamina) * HeatFns.HeatStrength(t.Config, fighter);
            bool alive = fighter.State == FighterStates.Up || fighter.State == FighterStates.Rising;
            // (In a forward roll his muscles carry him as they do on his feet. Getting up off the floor, only what touches it lifts him.)
            bool rising = fighter.State == FighterStates.Rising && !SolverPending.HasDiveRoll(fighter);
            double damping = JsMath.Exp(-h * (fighter.Air == true ? W.Terrain.AirDamping : alive ? W.Damping.Up : W.Damping.Down));
            // A hand's health is the same for both its particles: once per side.
            double leftHand = fatigue * HandHealth(t, fighter, "l");
            double rightHand = fatigue * HandHealth(t, fighter, "r");
            // The muscles hold each part up against gravity, except in the air (terrain): a man off a ledge falls.
            double holding = fighter.Air == true ? 0 : W.Gravity;
            bool ballistic = SolverPending.InJumpFlight(fighter);
            // In the saddle through a turn: what his lean into it carries of its push across (physics/mounted.js turnCarried).
            double[] carried = fighter.Mount != null ? Mounted.TurnCarried(world, fighter) : null;
            for (int index = 0; index < P.Count; index += 1)
            {
                ParticleInfo info = t.ParticleInfo[index];
                int @base = index * 3;
                MotorTarget(world, fighter, index);
                double[] target = fighter.Targets[index];
                Copy3(target, scratch.MotorAim);
                // (A hand on a weapon whose point is in a man draws it back along its line.)
                if (info.Arm && alive) SolverPending.DrawAim(fighter, index, target, time);
                double[] velocity = scratch.MotorVelocity;
                // In the air the muscles keep the pose but do not brake the fall.
                if (fighter.Air == true) velocity[1] = fighter.V[@base + 1];
                double ax = 0;
                double ay = -W.Gravity;
                double az = 0;
                double scale = fighter.MotorScale * (info.Arm ? (info.Side == "l" ? leftHand : rightHand) : 1) * Timers.ReflexShare(t.Config, fighter, time - fighter.HitAt[index]);
                if (scale > 0.01)
                {
                    ConfigObject motor = W.Motor.Obj(info.MotorGroup);
                    double omega = motor.Num("omega").Value;
                    double zeta = motor.Num("zeta").Value;
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        // Spring towards the target, damper towards its velocity, and hold the part up against gravity.
                        want[axis] = omega * omega * (target[axis] - fighter.X[@base + axis]) + 2 * zeta * omega * (velocity[axis] - fighter.V[@base + axis]) + (axis == 1 ? holding : 0);
                    }
                    if (carried != null) for (int axis = 0; axis < 3; axis += 1) want[axis] += carried[axis];
                    // In a jump's flight the hips go as they were thrown: the muscles only keep the pose.
                    if (ballistic && info.Anchor == null) want[1] = 0;
                    double size = V3.Length(want);
                    double cap = MotorForceNow(t, fighter, index, info) * scale * fighter.InvMass[index];
                    double top = fighter.Body.TopSpeed[index];
                    if (top < double.PositiveInfinity && size > 0)
                    {
                        // Hill: the faster the limb already moves the way it is driven, the less force its muscle has left to give.
                        double along = ((fighter.V[@base] - velocity[0]) * want[0] + (fighter.V[@base + 1] - velocity[1]) * want[1] + (fighter.V[@base + 2] - velocity[2]) * want[2]) / size;
                        if (along > 0) cap *= Js.Max(0.02, (1 - along / top) / (1 + along / (t.Body.Body.HillCurvature * top)));
                    }
                    double limit = size > cap ? cap / size : 1;
                    ax += want[0] * limit;
                    ay += want[1] * limit;
                    az += want[2] * limit;
                }
                accelerations[@base] = ax;
                accelerations[@base + 1] = ay;
                accelerations[@base + 2] = az;
                if (info.Arm)
                {
                    bool pushes = scale > 0.01 && fighter.InvMass[index] > 0;
                    double impulse = pushes ? h / fighter.InvMass[index] : 0;
                    fighter.ArmPush[@base] = ax * impulse;
                    fighter.ArmPush[@base + 1] = (ay + W.Gravity - holding) * impulse;
                    fighter.ArmPush[@base + 2] = az * impulse;
                }
                // Each part moves as soon as it is driven (the next one's target reads it); getting up, all wait for the floor.
                if (!rising) MoveParticle(world, fighter, index, h, damping);
            }
            if (!rising) return;
            // Getting up, only the floor lifts him.
            RisingSupport.SupportLimit(world, fighter, accelerations);
            for (int index = 0; index < P.Count; index += 1) MoveParticle(world, fighter, index, h, damping);
        }

        private static void MoveParticle(World world, Fighter fighter, int index, double h, double damping)
        {
            double[] accelerations = world.Engine.Physics.Accelerations;
            int @base = index * 3;
            // Carried on a horse, the body's own losses are of its motion on the horse, not over the ground.
            double[] carrier = fighter.Carrier;
            if (carrier != null)
            {
                for (int axis = 0; axis < 3; axis += 1)
                {
                    fighter.V[@base + axis] = (fighter.V[@base + axis] - carrier[axis] + accelerations[@base + axis] * h) * damping + carrier[axis];
                    fighter.Prev[@base + axis] = fighter.X[@base + axis];
                    fighter.X[@base + axis] += fighter.V[@base + axis] * h;
                }
                return;
            }
            for (int axis = 0; axis < 3; axis += 1)
            {
                fighter.V[@base + axis] = (fighter.V[@base + axis] + accelerations[@base + axis] * h) * damping;
                fighter.Prev[@base + axis] = fighter.X[@base + axis];
                fighter.X[@base + axis] += fighter.V[@base + axis] * h;
            }
        }

        /// <summary>
        /// physics.js:6787 motorForceNow(fighter, index, info): the force a particle's muscles can apply now: a striking or lifted limb
        /// the force that drives strikes; damaged legs lose some of theirs; a limp part none.
        /// </summary>
        private static double MotorForceNow(Tables t, Fighter fighter, int index, ParticleInfo info)
        {
            if (fighter.Limp.Contains(index)) return 0;
            BodyModel body = fighter.Body;
            double force = body.MotorForce[index];
            Punch punch = fighter.Punch;
            string side = info.Side;
            bool legPart = info.Leg;
            if (punch != null && (punch.Limb == index || (legPart && punch.Spec.Limb.StartsWith(side, System.StringComparison.Ordinal) && (punch.Spec.Limb.Contains("Foot") || punch.Spec.Limb.Contains("Knee"))))) force = Js.Max(force, body.StrikeForce[index]);
            else if (legPart && Side(fighter.Feet, side).Lifted == true) force = body.StrikeForce[index];
            if (legPart || info.Name == "pelvis")
            {
                double damage = info.Name == "pelvis" ? (fighter.LegDamage.L + fighter.LegDamage.R) / 2 : Side(fighter.LegDamage, side);
                force *= 1 - 0.6 * Js.Min(1, damage / SolverPending.LegCapacity(t));
            }
            return force;
        }

        // physics.js:6803 ARM_PARTS: an arm's two segments, by side.
        private static string UpperArm(string side) => side == "l" ? "lUpperArm" : side == "r" ? "rUpperArm" : throw new System.ArgumentException("no arm " + side);
        private static string Forearm(string side) => side == "l" ? "lForearm" : side == "r" ? "rForearm" : throw new System.ArgumentException("no arm " + side);

        /// <summary>physics.js:6805 handHealth(fighter, side): an arm's force as its hand is: beaten (damage on its segments), broken (an injury) 0.6.</summary>
        public static double HandHealth(Tables t, Fighter fighter, string side)
        {
            double beaten = Js.Max(DamageOf(fighter, UpperArm(side)), DamageOf(fighter, Forearm(side)));
            bool brokenHand = false;
            for (int at = 0; at < fighter.Injuries.Count; at += 1)
            {
                Injury injury = fighter.Injuries[at];
                if (injury.Kind == "hand" && injury.Side == side)
                {
                    brokenHand = true;
                    break;
                }
            }
            double broken = brokenHand ? 0.6 : 1;
            return broken * (1 - t.Config.World.Hurt.ArmForcePerDamage * beaten);
        }

        // `fighter.damage[key] ?? 0`.
        private static double DamageOf(Fighter fighter, string key) => fighter.Damage.TryGetValue(key, out double value) ? value : 0;

        /// <summary>
        /// physics.js:6816 limbShares(fighter): how much of each limb's own strength he has now (0..1): nothing through a limp limb; an
        /// arm as sound as its hand and as fresh as his stamina, a leg less its damage and tired by WORLD.rise.legFatigue of what tires
        /// the arms. Worked out once a step (the stamp is world.Engine.Physics.StepStamp) and again if his stamina, legs or limp change.
        /// </summary>
        public static Shares LimbShares(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            int stepStamp = world.Engine.Physics.StepStamp;
            LimbCache cache = fighter.LimbCache;
            if (cache != null && cache.Stamp == stepStamp && cache.Stamina == fighter.Stamina && cache.Left == fighter.LegDamage.L && cache.Right == fighter.LegDamage.R && cache.Limp == fighter.Limp.Count) return cache.Shares;
            double fatigue = Overdraft.FatigueScale(t.Config, fighter.Stamina) * HeatFns.HeatStrength(t.Config, fighter);
            double legFatigue = 1 - t.Config.World.Rise.LegFatigue * (1 - Overdraft.FatigueScale(t.Config, fighter.Stamina) * HeatFns.LegStrength(t.Config, fighter));
            double capacity = SolverPending.LegCapacity(t);
            // (His cache written over: what it gives is read at once by whoever asks, never kept.)
            if (cache == null) fighter.LimbCache = cache = new LimbCache { Shares = new Shares { Arm = new Sided<double>(), Leg = new Sided<double>() } };
            Shares shares = cache.Shares;
            shares.Arm.L = fighter.Limp.Contains(P.LHand) ? 0 : fatigue * HandHealth(t, fighter, "l");
            shares.Arm.R = fighter.Limp.Contains(P.RHand) ? 0 : fatigue * HandHealth(t, fighter, "r");
            shares.Leg.L = fighter.Limp.Contains(P.LFoot) ? 0 : legFatigue * (1 - 0.6 * Js.Min(1, fighter.LegDamage.L / capacity));
            shares.Leg.R = fighter.Limp.Contains(P.RFoot) ? 0 : legFatigue * (1 - 0.6 * Js.Min(1, fighter.LegDamage.R / capacity));
            cache.Stamp = stepStamp;
            cache.Stamina = fighter.Stamina;
            cache.Left = fighter.LegDamage.L;
            cache.Right = fighter.LegDamage.R;
            cache.Limp = fighter.Limp.Count;
            return shares;
        }

        // `fighter.feet[side]`, `fighter.legDamage[side]`: "l" or "r".
        private static T Side<T>(Sided<T> sided, string side) => side == "l" ? sided.L : side == "r" ? sided.R : throw new System.ArgumentException("no side " + side);
    }
}
