// src/physics/suppression.js (slice C7.5c): the near miss (a missile going close by a man makes him flinch), volley shock, and the
// flinch of a missile that strikes. Tables: world.Tables.Shot (NEAR_MISS, VOLLEY_SHOCK, MISSILE_HIT). No module state.
// Other slices' functions it calls: physics.js closestBetween (C7.4a's Contacts); placeholders until theirs land (ShotPending): hostile
// (C7.3b), reelBy (C7.4b), audio/log.js soundEvent (only under `world.ear`, which no C# world has).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    /// <summary>missOf's result (suppression.js:137): `{ miss, s, point, on }`.</summary>
    public sealed class PathMiss
    {
        public double Miss;
        public double S;
        public double[] Point;
        public double[] On;
    }

    /// <summary>
    /// A man a missile went near (ranged.js notePass, :298 `{ fighter, ...missOf }`), and, once the missile's way is known, its speed and
    /// energy there (`{ ...pass, speed, joules }`, :763, :1232): what feelPasses feels.
    /// </summary>
    public sealed class NearPass
    {
        public Fighter Fighter;
        public double Miss;
        public double S;
        public double[] Point;
        public double[] On;
        public double Speed = double.NaN;
        public double Joules = double.NaN;

        /// <summary>`{ ...pass, speed, joules }`.</summary>
        public NearPass With(double speed, double joules) => new NearPass { Fighter = Fighter, Miss = Miss, S = S, Point = Point, On = On, Speed = speed, Joules = joules };
    }

    public static class Suppression
    {
        /// <summary>What a missile passing at `speed` m/s with `joules` of energy weighs as a near miss (before its distance): its whizz and crack × its heft.</summary>
        public static double PassWeight(Tables t, double speed, double joules)
        {
            NearMissTable spec = t.Shot.NearMiss;
            double noise = Js.Min(1, JsMath.Pow(speed / spec.Sound, 2)) + (speed >= spec.Sound ? spec.Crack : 0);
            double heft = Js.Max(spec.Heft.Least, Js.Min(spec.Heft.Most, JsMath.Pow(Js.Max(0, joules) / spec.Heft.Reference, spec.Heft.Power)));
            return noise * heft;
        }

        /// <summary>The share (0..1) of a near miss's weight at `miss` m from his head and trunk.</summary>
        public static double PassFalloff(Tables t, double miss)
        {
            NearMissTable spec = t.Shot.NearMiss;
            if (miss <= spec.Core) return 1;
            if (miss >= spec.Reach) return 0;
            double share = (spec.Reach - miss) / (spec.Reach - spec.Core);
            return share * share;
        }

        /// <summary>How near (m) the path from `from` to `to` comes to his head and trunk (the line from his hips to his head), and where along it (0..1).</summary>
        public static PathMiss MissOf(Fighter fighter, double[] from, double[] to)
        {
            double[] hips = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 1], fighter.X[P.Pelvis * 3 + 2] };
            double[] head = { fighter.X[P.Head * 3], fighter.X[P.Head * 3 + 1], fighter.X[P.Head * 3 + 2] };
            Closest meet = Contacts.ClosestBetween(from, to, hips, head);
            double[] at = meet.OnFirst;
            double[] on = meet.OnSecond;
            return new PathMiss { Miss = JsMath.Hypot(at[0] - on[0], at[1] - on[1], at[2] - on[2]), S = meet.S, Point = at, On = on };
        }

        /// <summary>Whether a man may be near-missed by `shooter`'s missile: his enemy, on his feet, in the fight.</summary>
        public static bool NearMissable(Fighter shooter, Fighter other) =>
            other != shooter && other.State == "up" && other.Fled != true && other.Dormant != true && (shooter == null || ShotPending.Hostile(shooter, other));

        /// <summary>How steady he is under fire (0..: 1 an ordinary man, less a steadier one; NEAR_MISS.steady).</summary>
        public static double SteadyUnderFire(World world, Fighter fighter)
        {
            NearMissSteady spec = world.Tables.Shot.NearMiss.Steady;
            GearTraits gear = fighter.Body.Gear;
            if (gear.Machine) return 0;
            double skill = fighter.Body.Skill ?? 0.5;
            double discipline = world.Discipline != null && world.Discipline.TryGetValue(fighter.Corner, out double held) ? held : 0;
            double running = fighter.Running == true && fighter.Move > 0 ? spec.Running : 1;
            return (1 - spec.Skill * skill) * (1 - spec.Discipline * discipline) * (1 - spec.Courage * gear.Courage) * (1 - spec.Adrenaline * Js.Min(1, fighter.Adrenaline ?? 0)) * running * (1 + spec.Fear * (fighter.Fear ?? 0));
        }

        /// <summary>His suppression now (the level, drained since it was last added to).</summary>
        public static double SuppressionLevel(World world, Fighter fighter)
        {
            if (!(fighter.Suppressed > 0)) return 0;
            return fighter.Suppressed.Value * JsMath.Pow(0.5, (world.Time - U(fighter.SuppressedAt)) / world.Tables.Shot.NearMiss.HalfLife);
        }

        /// <summary>His volley shock now (the level, drained since it was last added to).</summary>
        public static double VolleyShockLevel(World world, Fighter fighter)
        {
            if (!(fighter.VolleyShock > 0)) return 0;
            return fighter.VolleyShock.Value * JsMath.Pow(0.5, (world.Time - U(fighter.VolleyShockAt)) / world.Tables.Shot.VolleyShock.HalfLife);
        }

        /// <summary>What he feels of his volley shock, 0..1, before his steadiness (VOLLEY_SHOCK scale).</summary>
        public static double VolleyShockFelt(World world, Fighter fighter)
        {
            if (!(fighter.VolleyShock > 0)) return 0;
            double level = VolleyShockLevel(world, fighter);
            double scale = world.Tables.Shot.VolleyShock.Scale;
            return (level * level) / (level * level + scale * scale);
        }

        /// <summary>How shaken he is, 0..1 (VOLLEY_SHOCK: what he feels of it × how steady he is under fire).</summary>
        public static double VolleyShockShare(World world, Fighter fighter)
        {
            if (!(fighter.VolleyShock > 0)) return 0;
            return Js.Min(1, VolleyShockFelt(world, fighter) * SteadyUnderFire(world, fighter));
        }

        /// <summary>Add `weight` to his volley shock (a near miss's weight, a comrade hit beside him).</summary>
        public static void AddVolleyShock(World world, Fighter fighter, double weight)
        {
            if (!world.Tables.Shot.VolleyShock.On || !(weight > 0) || fighter.Body.Gear.Machine) return;
            fighter.VolleyShock = VolleyShockLevel(world, fighter) + weight;
            fighter.VolleyShockAt = world.Time;
        }

        /// <summary>What he feels of his suppression now, 0..1 (steadiness included).</summary>
        public static double SuppressedShare(World world, Fighter fighter)
        {
            double level = SuppressionLevel(world, fighter);
            return level > 0 ? Js.Min(1, (1 - JsMath.Exp(-level / world.Tables.Shot.NearMiss.Scale)) * SteadyUnderFire(world, fighter)) : 0;
        }

        /// <summary>How much wider his shots go for his suppression (× the spread: 1 not suppressed).</summary>
        public static double UnderFireSpread(World world, Fighter fighter) =>
            fighter.Suppressed > 0 ? 1 + world.Tables.Shot.NearMiss.Spread * SuppressedShare(world, fighter) : 1;

        /// <summary>The share of his flinch left (1 at its start, 0 when it is over or none).</summary>
        public static double FlinchShare(Fighter fighter) =>
            fighter.Flinch > 0 && fighter.FlinchFor > 0 ? fighter.Flinch.Value / fighter.FlinchFor.Value : 0;

        /// <summary>
        /// A missile went past him (`weight`: passWeight × passFalloff): his suppression added to, and a flinch if he feels it enough
        /// (the event 'nearMiss'; for the man played, the crack by his ear: the 'whizz' sound). `at`: its nearest point to him; `dir`:
        /// from his head toward it (the way the view jolts away from); `speed` its speed there. Returns the flinch's seconds (0: none).
        /// </summary>
        public static double FeelNearMiss(World world, Fighter fighter, double weight, double[] at = null, double[] dir = null, double speed = 0, double miss = 0, double? by = null)
        {
            NearMissTable spec = world.Tables.Shot.NearMiss;
            if (!(weight > 0) || fighter.Body.Gear.Machine) return 0;
            // Heard by the man played: a ball's crack (or a slow ball's whizz) going by his ear.
            if (fighter.Player == true && CensusGap.Ear(world) && at != null && speed > spec.BallFrom)
                SoundLog.SoundEvent(world, "whizz", at, SoundLog.Data(new Sound { Speed = speed, Closest = miss, Who = fighter.Id }, "at", "speed", "closest", "who"));
            fighter.Suppressed = SuppressionLevel(world, fighter) + weight;
            fighter.SuppressedAt = world.Time;
            // (And it shakes him, for longer than the flinch: VOLLEY_SHOCK.)
            AddVolleyShock(world, fighter, weight);
            // (Shot at: his side is under fire, ai.js reads it, as a hit's.)
            fighter.UnderFireAt = world.Time;
            if (world.UnderFire == null)
            {
                world.UnderFire = new OrderedMap<string, double>(true);
                world.JsSet("underFire");
            }
            world.UnderFire[fighter.Corner] = world.Time;
            double seconds = spec.Most * SuppressedShare(world, fighter);
            if (seconds < spec.Least || seconds <= (fighter.Flinch ?? 0)) return 0;
            fighter.Flinch = seconds;
            fighter.FlinchFor = seconds;
            if (world.NearMisses == null)
            {
                world.NearMisses = new NearMisses { Flinches = 0, Seconds = 0 };
                world.JsSet("nearMisses");
            }
            NearMisses tally = world.NearMisses;
            tally.Flinches += 1;
            tally.Seconds += seconds;
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "nearMiss", Fighter = fighter.Id, Attacker = by, Seconds = seconds, Strength = Js.Min(1, seconds / spec.Most),
                Normal = dir != null ? new[] { -dir[0], -dir[1], -dir[2] } : null, Point = at, Speed = speed, Effects = new List<string> { "flinches from a near miss" },
            });
            return seconds;
        }

        /// <summary>
        /// A round's near misses: of `passed` (each { fighter, miss, speed, joules, point, on }: the men it went by, nearest), those it did not hit,
        /// felt (feelNearMiss). Returns how many flinched.
        /// </summary>
        public static int FeelPasses(World world, Fighter shooter, OrderedMap<double, NearPass> passed)
        {
            int flinched = 0;
            foreach (KeyValuePair<double, NearPass> entry in passed) // js-for-of: passed.values()
            {
                NearPass pass = entry.Value;
                double weight = PassWeight(world.Tables, pass.Speed, pass.Joules) * PassFalloff(world.Tables, pass.Miss);
                if (weight <= 0) continue;
                double[] towards = { pass.Point[0] - pass.On[0], pass.Point[1] - pass.On[1], pass.Point[2] - pass.On[2] };
                double length = Js.Or(JsMath.Hypot(towards[0], towards[1], towards[2]), 1);
                double[] dir = { towards[0] / length, towards[1] / length, towards[2] / length };
                if (FeelNearMiss(world, pass.Fighter, weight, pass.Point, dir, pass.Speed, pass.Miss, shooter != null ? shooter.Id : (double?)null) > 0) flinched += 1;
            }
            return flinched;
        }

        /// <summary>The hunch of a flinch (all of them, the man played's too): hips dropped, trunk bent forward, by what is left of it.</summary>
        public static void FlinchPose(Tables t, Fighter fighter, Intent intent)
        {
            double share = FlinchShare(fighter);
            if (share <= 0) return;
            intent.Dip = U(intent.Dip) + t.Shot.NearMiss.Pose.Dip * share;
            intent.Lean = U(intent.Lean) + t.Shot.NearMiss.Pose.Lean * share;
        }

        /// <summary>The mass (kg) a missile into his `side` arm (or his shield, the left) has to move: the arm, and the shield or the weapon in that hand.</summary>
        private static double GuardMass(Fighter fighter, string side)
        {
            OrderedMap<string, Segment> segments = fighter.Body.Segments;
            double arm = (segments.TryGetValue(side + "UpperArm", out Segment upper) ? upper.Mass : 2) + (segments.TryGetValue(side + "Forearm", out Segment forearm) ? forearm.Mass : 1.5);
            double shield = side == "l" && fighter.Shield != null ? (fighter.Shield.Spec != null ? fighter.Shield.Spec.Mass : 0) : 0;
            double weapon = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Main == side ? (fighter.Weapon.Spec?.Mass ?? 0) : 0;
            return arm + shield + weapon;
        }

        /// <summary>
        /// A missile struck him (MISSILE_HIT): `joules` the energy it put into him (or into the shield or the face that turned it, with `spared`),
        /// `momentum` (N·s) what it carried, `guard` the arm it struck him on that he guards with ('l', 'r'; the shield the left), `event` the
        /// hit's. His flinch, and his guard knocked out of line. Returns the flinch's seconds (0: none).
        /// </summary>
        public static double FeelHit(World world, Fighter fighter, double joules = 0, double momentum = 0, bool spared = false, string guard = null, SimEvent @event = null)
        {
            MissileHitTable spec = world.Tables.Shot.MissileHit;
            if (!spec.On || fighter.State != "up" || fighter.Body.Gear.Machine) return 0;
            if (!string.IsNullOrEmpty(guard))
            {
                double knock = momentum / GuardMass(fighter, guard);
                if (knock > spec.GuardFrom && @event != null) ShotPending.ReelBy(world, fighter, Js.Min(1, (knock - spec.GuardFrom) / (spec.GuardFull - spec.GuardFrom)), @event);
            }
            double felt = JsMath.Pow(Js.Min(1, (Js.Max(0, joules) * (spared ? spec.Spared : 1)) / spec.Full), spec.Power);
            double steady = Js.Min(1, SteadyUnderFire(world, fighter));
            double seconds = spec.Most * felt * (1 - spec.Steadied + spec.Steadied * steady);
            if (seconds < world.Tables.Shot.NearMiss.Least || seconds <= (fighter.Flinch ?? 0)) return 0;
            fighter.Flinch = seconds;
            fighter.FlinchFor = seconds;
            @event?.Effects.Add("flinches (" + Js.ToFixed(seconds, 1) + " s)");
            return seconds;
        }
    }
}
