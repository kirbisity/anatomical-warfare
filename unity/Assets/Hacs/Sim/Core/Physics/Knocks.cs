// physics.js:11413-11533 (slice C7.2): what a blow does to the man as a whole. The pushes delivered at the end of each substep
// (deliverImpulse), a blow to the head (applyHeadDamage, daze, dazedShare) and the stagger (armoured, staggerShare, stagger: the
// first functions of the source's "Stagger" section, :11493, as far as applyHeadDamage reaches into it). ENGINE-DESIGN 2.4 names
// :11345-11938 `Debris`; these are a class of their own: a static class Physics.Debris would shadow the census's Engine.Debris
// (world.debris[]) in every Physics file, and the rest of that range is C7.4b's.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Knocks
    {
        /// <summary>
        /// physics.js:11418 deliverImpulse({ fighter, shares, direction, impulse, braced = 0, massShare = WORLD.balance.massShare,
        /// holding = false }): `impulse` (N s) along `direction` to the particles of `shares` ([index, share] pairs), each moved by the
        /// same velocity change scaled by its share; the trunk's share also knocks the whole body (fighter.knock), as far as his mass
        /// (or his seat's) and his brace take it. A hold moves him without the knock.
        /// </summary>
        public static void DeliverImpulse(Tables t, Impulse push)
        {
            Fighter fighter = push.Fighter;
            List<double[]> shares = push.Shares;
            double[] direction = push.Direction;
            double impulse = push.ImpulseValue;
            // The source's defaults are a destructuring's (`braced = 0`): undefined only. The census's Impulse holds these keys Optional
            // (null is absent, never a JS null: no producer writes one), so null is undefined here; a NaN stays NaN, as in the JS.
            double braced = Js.Coalesce(push.Braced, 0);
            double massShare = Js.Coalesce(push.MassShare, t.Config.World.Balance.MassShare);
            bool holding = push.Holding ?? false;
            fighter.StillFor = 0;
            // In a forward roll the whole of it is his roll's to answer (physics/diveroll.js): no feet to brace it with.
            if (SolverPending.HasDiveRoll(fighter))
            {
                double[] rolled = SolverPending.DiveRollImpulse(fighter);
                for (int axis = 0; axis < 3; axis += 1) rolled[axis] += direction[axis] * impulse;
            }
            double[] masses = fighter.Body.Masses;
            double weightedMass = 0;
            for (int at = 0; at < shares.Count; at += 1) weightedMass += shares[at][1] * masses[(int)shares[at][0]];
            if (weightedMass <= 0) return;
            // A hold presses and pulls a man who is already down: it moves him, but it is no knock his legs must take.
            if (holding)
            {
                Spread(fighter, shares, direction, impulse, weightedMass);
                return;
            }
            // The trunk's share of the push, as a velocity of the whole body: the feet are planted, so all of his mass resists it.
            double trunkShare = 0;
            for (int at = 0; at < shares.Count; at += 1)
            {
                if (IsTrunk(t, shares[at][0])) trunkShare = trunkShare + shares[at][1] * masses[(int)shares[at][0]];
            }
            if (trunkShare > 0)
            {
                // In the saddle, the seat couples a share of the horse to him (physics/mounted.js seatMass).
                double resisting = fighter.Mount != null ? Mounted.SeatMass(t.Config, fighter) : Js.Coalesce(fighter.Body.MassKg, double.NaN);
                double bodyDeltaV = Js.Max(0, (impulse * (trunkShare / weightedMass)) / (resisting * massShare) - braced);
                for (int axis = 0; axis < 3; axis += 1) fighter.Knock[axis] += direction[axis] * bodyDeltaV;
            }
            Spread(fighter, shares, direction, impulse, weightedMass);
        }

        // `TRUNK_PARTICLES.includes(index)`.
        private static bool IsTrunk(Tables t, double index)
        {
            for (int at = 0; at < t.TrunkParticles.Length; at += 1) if (t.TrunkParticles[at] == index) return true;
            return false;
        }

        // deliverImpulse's loop over the shares (written twice in the source, the same lines): each particle's velocity change, and
        // the pose's speed with it (just back from a pose, his speed is the pose's this step: holdPoseVelocity; a Float32Array).
        private static void Spread(Fighter fighter, List<double[]> shares, double[] direction, double impulse, double weightedMass)
        {
            for (int at = 0; at < shares.Count; at += 1)
            {
                int index = (int)shares[at][0];
                double deltaV = (impulse * shares[at][1]) / weightedMass;
                for (int axis = 0; axis < 3; axis += 1) fighter.V[index * 3 + axis] += direction[axis] * deltaV;
                float[] poseF32 = fighter.PoseVelocityF32;
                // (A Float32Array's store rounds to single precision: JsMath.Fround.)
                if (poseF32 != null) for (int axis = 0; axis < 3; axis += 1) poseF32[index * 3 + axis] = JsMath.Fround(poseF32[index * 3 + axis] + direction[axis] * deltaV);
            }
        }

        /// <summary>
        /// The head's speed change for a blow, as the chin is measured by (m/s): half of it the push, half the turning, which is what the brain is strained by (Ommaya; Viano 2005;
        /// the halves are an estimate). <paramref name="pushed"/> is the push alone (impulse over effective mass), <paramref name="rotation"/> how much the stroke turns the head.
        /// A helmet is in both: its mass in the push, its shell's inertia about the head's middle in the turning. The neck holds against the turning only, with its muscles' torque
        /// against the blow's peak moment: a good share of a light blow, little of a hard one (Kuo 2019: about 30%, and under 20% at a football hit's force; Eckner 2014: braced, ~10%
        /// less). A thicker neck's torque goes as its girth cubed (its muscles' section times their lever), a tired, dazed or unwarned man's is less. A man of the web's reference
        /// neck, bare-headed and ready, struck by what just drops him, has the web's figure.
        /// </summary>
        public static double HeadSpeed(Tables t, Fighter fighter, double pushed, double rotation, double peakForce, bool unseen)
        {
            BodyModel body = fighter.Body;
            double head = Js.Coalesce(body.HeadMass, double.NaN), helmet = body.Gear.Helmet != null ? body.Gear.Helmet.Mass : 0;
            // (The neck's radius over the head's, 0.44 + 0.12 of the index: BaseShape, the neck as it is drawn.)
            double girth = (0.44 + 0.12 * Js.Coalesce(body.NeckIndex, 0)) / (0.44 + 0.12 * Bodies.ReferenceNeck);
            double ready = unseen ? NeckSlack : (NeckReady + (1 - NeckReady) * Js.Coalesce(body.Inputs?.Training, 0)) * (1 - 0.5 * DazedShare(fighter));
            double torque = NeckTorque * girth * girth * girth * ready * Overdraft.FatigueScale(t.Config, fighter.Stamina);
            double held = Js.Min(NeckMost, torque / Js.Max(1, peakForce * HeadLever * rotation));
            double shell = helmet * HelmetShell * HelmetShell * 2 / 3, own = HeadInertiaPerKg * head;
            double effective = Js.Coalesce(body.HeadEffectiveMass, double.NaN);
            double turned = pushed * (effective / Js.Max(1e-6, effective - helmet)) * own / (own + shell) * (1 - held) / (1 - NeckAtChin);
            return rotation * 0.5 * (pushed + turned);
        }

        /// <summary>A man's neck's torque, N m (Vasavada 2001's men sideways, about 36; forward less, back more).</summary>
        private const double NeckTorque = 36;

        /// <summary>The arm of a blow about the head's middle (m), an estimate: a jaw's or a temple's, 5 to 10 cm.</summary>
        private const double HeadLever = 0.07;

        /// <summary>kg m^2 a kg of head: 0.024 for 4.5 kg (living heads' regression, about the ear-to-ear axis).</summary>
        private const double HeadInertiaPerKg = 0.024 / 4.5;

        /// <summary>A helmet's shell's radius (m): a thin shell's inertia is 2/3 m r^2.</summary>
        private const double HelmetShell = 0.115;

        /// <summary>How much of its torque an unwarned neck has (its stretched ligaments and tone), and an untrained man's who sees it coming; the most of a blow a neck can take up; and what the reference man's takes of a
        /// blow that just drops him (~3 kN on the bare jaw). Estimates, the last by the torque and lever above.</summary>
        private const double NeckSlack = 0.25, NeckReady = 0.6, NeckMost = 0.6, NeckAtChin = 0.15;

        /// <summary>
        /// physics.js:11452 applyHeadDamage(world, defender, event): the harm a helmet lets through (event.harmDeltaV, else headDeltaV)
        /// strains the brain (concussion) and stuns; past the chin by WORLD.knockout.overChin he is out, past it down (or reeling, in
        /// armour), short of it staggered; a hard one dazes.
        /// </summary>
        public static void ApplyHeadDamage(World world, Fighter defender, SimEvent hit)
        {
            CfgWorld W = world.Tables.Config.World;
            double deltaV = hit.HarmDeltaV ?? Js.Coalesce(hit.HeadDeltaV, double.NaN);
            // Brain strain grows faster than linearly with head speed change; small touches add almost nothing.
            defender.Concussion += JsMath.Pow(Js.Max(0, deltaV - 1.2), 2);
            defender.Stun = Js.Max(defender.Stun, W.Hurt.StunPerDeltaV * deltaV);
            double chin = SolverPending.ChinNow(world.Tables, defender);
            double capacity = SolverPending.ConcussionCapacity(world.Tables, defender);
            if (defender.State == FighterStates.Up && deltaV > chin * W.Knockout.OverChin)
            {
                SolverPending.KnockOut(world, defender, hit, "knocked out cold (head Δv " + Js.ToFixed(deltaV / chin, 1) + "× the chin)");
            }
            else if (defender.State == FighterStates.Up && (deltaV > chin || defender.Concussion > capacity))
            {
                // A clean shot on armour may only stagger; brain strain built up drops him regardless.
                if (!(deltaV > chin && SolverPending.StaggerInstead(world, defender, deltaV / chin, hit))) SolverPending.KnockDown(world, defender, hit, deltaV > chin ? "knockdown (one clean shot)" : "knockdown (accumulated)");
            }
            else Stagger(world, defender, deltaV / chin, hit);
            // Short of being dropped, a hard one to the head leaves anyone dazed.
            if (defender.State == FighterStates.Up && deltaV > chin * W.Daze.From) Daze(world, defender, (deltaV / chin - W.Daze.From) / (W.Knockout.OverChin - W.Daze.From), hit);
        }

        /// <summary>
        /// physics.js:11477 daze(world, fighter, share, event = null): dazed by a blow to the head for WORLD.daze's seconds (more the
        /// nearer it came to dropping him, `share` 0..1); a longer daze only replaces a shorter one.
        /// </summary>
        public static void Daze(World world, Fighter fighter, double share, SimEvent hit = null)
        {
            CfgWorldDaze spec = world.Tables.Config.World.Daze;
            double seconds = spec.MinSeconds + (spec.MaxSeconds - spec.MinSeconds) * Js.Min(1, Js.Max(0, share));
            if (seconds <= fighter.Dazed) return;
            bool fresh = !(fighter.Dazed > 0);
            fighter.Dazed = seconds;
            fighter.DazedFor = seconds;
            if (fresh) world.Events.Add(new SimEvent { Time = world.Time, Kind = "dazed", Fighter = fighter.Id, Seconds = seconds, Effects = new List<string> { "dazed for " + Js.ToFixed(seconds, 0) + " s" } });
            hit?.Effects.Add("dazed");
        }

        /// <summary>physics.js:11489 dazedShare(fighter): how dazed he still is: 1 at the blow, falling to 0 as it wears off.</summary>
        public static double DazedShare(Fighter fighter) => fighter.Dazed > 0 && fighter.DazedFor > 0 ? fighter.Dazed / fighter.DazedFor : 0;

        /// <summary>physics.js:11496 armoured(fighter): whether his gear spreads blows enough (protection.blunt) to reel from them rather than drop.</summary>
        public static bool Armoured(Tables t, Fighter fighter) => fighter.Body.Gear.Protection.Blunt >= t.Config.World.Stagger.ArmouredFrom;

        /// <summary>physics.js:11504 staggerShare(fighter, floor): what remains while staggered: `floor` at the blow, back to 1 as it wears off.</summary>
        public static double StaggerShare(Fighter fighter, double floor)
        {
            if (!(fighter.Stagger > 0)) return 1;
            return 1 - (1 - floor) * (fighter.Stagger / fighter.StaggerFor);
        }

        /// <summary>
        /// physics.js:11513 stagger(world, fighter, severity, event, anyone = false): an armoured fighter (anyone, if `anyone`) reels for a
        /// blow of `severity` (1 is what would put him down), dazed the more easily; a harder blow while reeling lengthens it. True if he reels.
        /// </summary>
        public static bool Stagger(World world, Fighter fighter, double severity, SimEvent hit, bool anyone = false)
        {
            Tables t = world.Tables;
            CfgWorldStagger spec = t.Config.World.Stagger;
            // Dazed, a lesser blow sets him reeling.
            severity *= 1 + t.Config.World.Daze.StaggerMore * DazedShare(fighter);
            if ((!anyone && !Armoured(t, fighter)) || fighter.State != FighterStates.Up || severity < spec.StartAt) return false;
            double share = Js.Min(1, (severity - spec.StartAt) / (spec.Overwhelm - spec.StartAt));
            double seconds = spec.MinSeconds + (spec.MaxSeconds - spec.MinSeconds) * share;
            if (seconds <= fighter.Stagger) return true;
            bool fresh = !(fighter.Stagger > 0);
            fighter.Stagger = seconds;
            fighter.StaggerFor = seconds;
            if (fresh)
            {
                // Reeling: whatever he was throwing is gone, and he stumbles to catch his feet.
                fighter.Punch = null;
                fighter.JsSet("punch");
                fighter.Rush = null;
                fighter.JsSet("rush");
                fighter.StumbleUntil = world.Time + spec.CatchSeconds;
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "staggered", Fighter = fighter.Id, Seconds = seconds, Effects = new List<string> { "reeling for " + Js.ToFixed(seconds, 0) + " s" } });
            }
            hit?.Effects.Add("staggered (" + Js.ToFixed(seconds, 0) + " s)");
            return true;
        }
    }
}
