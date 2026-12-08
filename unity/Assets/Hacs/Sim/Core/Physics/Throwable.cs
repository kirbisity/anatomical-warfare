// src/physics/throwable.js (slice C7.5c): a hand grenade (weapons.js THROWABLES), carried one to a kit, thrown once and gone: the throw, the
// grenade in the air (world.thrown) and what goes off at the end of its fuse (the blast's push, a frag's fragments as rounds, a flashbang's
// daze). WHOLE_BODY is world.Tables.Shot.WholeBody (one list, pushed by reference as the source's one array). THROW_KEYS the module makes
// at its load from THROW: here read from the tables' THROW (ThrowKeyAt), the same numbers for the tables the module loaded with.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    /// <summary>A part of a man a frag's fragments may strike (fragmentsInto's `parts`): `{ a, b, presented }`.</summary>
    internal sealed class PresentedPart
    {
        public double[] A;
        public double[] B;
        public double Presented;
    }

    public static partial class ThrowableFns
    {
        // throwable.js:357 THROW_KEYS: [share of THROW's times], hand (× height: forward, up, out to his side), twist (toward the hand's side), lean.
        // Its length, ThrowKeyCount, and its hands, twists and leans are generated (Tools~/gen-shottables.mjs, Physics/ShotTables.g.cs).

        /// <summary>THROW_KEYS[index].at: 0 the start, 1 the pin, 2 cocked, 3 the release, 4 the end (THROW's times).</summary>
        public static double ThrowKeyAt(ThrowTable spec, int index)
        {
            switch (index)
            {
                case 0: return 0;
                case 1: return spec.Pin;
                case 2: return (spec.Pin + spec.Release) / 2 + 0.05;
                case 3: return spec.Release;
                default: return spec.Seconds;
            }
        }

        /// <summary>What a kit's man carries (gear.throwable, outfits.js gearTraits): { kind, left } or null (undefined).</summary>
        public static Throwable CarriedThrowable(Tables t, GearTraits gear)
        {
            string kind = gear?.Throwable;
            return kind != null && t.Weapons.Throwables[kind] != null ? new Throwable { Kind = kind, Left = 1 } : null;
        }

        /// <summary>The throwable he has still to throw (its spec, weapons.js THROWABLES), or null.</summary>
        public static ThrowableSpec ThrowableOf(Tables t, Fighter fighter) =>
            fighter?.Throwable != null && fighter.Throwable.Left > 0 ? (fighter.Throwable.Kind != null ? t.Weapons.Throwables[fighter.Throwable.Kind] : null) : null;

        /// <summary>Why he cannot throw it this instant ('none': nothing to throw; 'busy': down, mid-blow, held, bound, mounted), or null.</summary>
        public static string ThrowBlocked(Tables t, Fighter fighter)
        {
            if (ThrowableOf(t, fighter) == null) return "none";
            if (fighter.State != "up" || fighter.Throwing != null || (fighter.Punch != null && fighter.Punch.Spec.Path != "aim") || fighter.Crawling == true || fighter.Netted != null || fighter.Pain != null || fighter.Clinch != null || fighter.Pin != null || fighter.Mount != null) return "busy";
            return null;
        }

        /// <summary>The hand it is thrown with: the one with no weapon in it (the off hand behind a gun or a sword), else his right.</summary>
        private static string ThrowingHand(Fighter fighter) => fighter.Weapon != null && fighter.Weapon.Held ? (fighter.Weapon.Off ?? "l") : "r";

        /// <summary>Where on the floor a man stands (under his hips).</summary>
        private static double[] FeetOf(World world, Fighter man)
        {
            double[] hips = ShotPending.Point(man.X, P.Pelvis);
            return new[] { hips[0], GroundContact.FloorUnder(world.Tables.Config, world.Arena, hips[2], hips[0], hips[1] - 0.8, world.Memo), hips[2] };
        }

        /// <summary>Where the player's throw goes: at the man he is on within THROW.reach, else THROW.ahead m straight on.</summary>
        public static double[] ThrowMark(World world, Fighter fighter)
        {
            ThrowTable spec = world.Tables.Weapons.Throw;
            Fighter man = Arms.OpponentFor(world, fighter);
            double[] hips = ShotPending.Point(fighter.X, P.Pelvis);
            if (man != null && ShotPending.InFight(man) && JsMath.Hypot(man.X[P.Pelvis * 3] - hips[0], man.X[P.Pelvis * 3 + 2] - hips[2]) <= spec.Reach) return FeetOf(world, man);
            double x = hips[0] + JsMath.Cos(fighter.Yaw) * spec.Ahead;
            double z = hips[2] - JsMath.Sin(fighter.Yaw) * spec.Ahead;
            return new[] { x, GroundContact.FloorUnder(world.Tables.Config, world.Arena, z, x, hips[1], world.Memo), z };
        }

        /// <summary>Pull the pin and begin the throw at the mark straight on (`startThrow(world, fighter)`: its default mark, throwMark). Returns whether he threw.</summary>
        public static bool StartThrow(World world, Fighter fighter) => StartThrow(world, fighter, ThrowMark(world, fighter));

        /// <summary>Pull the pin and begin the throw at `mark` (a point on the floor; null: let fall). Spends the one he has. Returns whether he threw.</summary>
        public static bool StartThrow(World world, Fighter fighter, double[] mark)
        {
            Tables t = world.Tables;
            if (ThrowBlocked(t, fighter) != null) return false;
            ThrowableSpec spec = ThrowableOf(t, fighter);
            // (A shot being aimed is given up: the gun comes down for the throw.)
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Throwable.Left -= 1;
            fighter.Throwing = new Throwing { Kind = fighter.Throwable.Kind, Hand = ThrowingHand(fighter), T = 0, Mark = mark, Lit = world.Time, Released = false };
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "pin", Fighter = fighter.Id, Throwable = fighter.Throwable.Kind, Effects = new List<string> { "pulls the pin of a " + spec.Name } });
            return true;
        }

        /// <summary>The throw under way, each step: let go at THROW.release; dropped, live, if he goes down or is bound with it in his hand. (physics.js updateTimers calls it: C7.3a.)</summary>
        public static void StepThrow(World world, Fighter fighter, double dt)
        {
            ThrowTable spec = world.Tables.Weapons.Throw;
            Throwing throwing = fighter.Throwing;
            throwing.T += dt;
            if (!throwing.Released && (fighter.State != "up" || fighter.Netted != null || fighter.Pain != null || fighter.Crawling == true))
            {
                LetGo(world, fighter, throwing, null);
                fighter.Throwing = null;
                fighter.JsSet("throwing");
                return;
            }
            if (!throwing.Released && throwing.T >= spec.Release) LetGo(world, fighter, throwing, throwing.Mark);
            if (throwing.T >= spec.Seconds) { fighter.Throwing = null; fighter.JsSet("throwing"); }
        }

        /// <summary>A standard normal number.</summary>
        private static double Gauss(Rng random) => JsMath.Sqrt(-2 * JsMath.Log(1 - random.Next() * 0.999999)) * JsMath.Cos(2 * Math.PI * random.Next());

        /// <summary>The speed to lob it from `from` onto `to` at THROW.angle over the horizontal, no faster than THROW.speedMost, as a velocity.</summary>
        public static double[] LobVelocity(Tables t, double[] from, double[] to)
        {
            ThrowTable spec = t.Weapons.Throw;
            double dx = to[0] - from[0];
            double dz = to[2] - from[2];
            double distance = JsMath.Hypot(dx, dz);
            double cos = JsMath.Cos(spec.Angle);
            double tan = JsMath.Tan(spec.Angle);
            double below = 2 * cos * cos * (distance * tan - (to[1] - from[1]));
            double speed = Js.Min(spec.SpeedMost, below > 0 ? JsMath.Sqrt((t.Config.World.Gravity * distance * distance) / below) : spec.SpeedMost);
            double[] way = distance > 1e-3 ? new[] { dx / distance, dz / distance } : new double[] { 1, 0 };
            return new[] { way[0] * speed * cos, speed * JsMath.Sin(spec.Angle), way[1] * speed * cos };
        }

        /// <summary>It leaves his hand: thrown at `mark` (off it by his skill), or let fall (null) with the hand's own motion.</summary>
        private static void LetGo(World world, Fighter fighter, Throwing throwing, double[] mark)
        {
            Tables t = world.Tables;
            ThrowTable throwSpec = t.Weapons.Throw;
            throwing.Released = true;
            ThrowableSpec spec = t.Weapons.Throwables[throwing.Kind];
            int handIndex = Hand(throwing.Hand);
            double[] from = ShotPending.Point(fighter.X, handIndex);
            double[] velocity;
            if (mark != null)
            {
                double[] hips = ShotPending.Point(fighter.X, P.Pelvis);
                double[] to = { mark[0], mark[1], mark[2] };
                // Not further than an arm throws (THROW.reach); off the mark by a share of the distance, wider the less skilled.
                double[] off = { to[0] - hips[0], to[2] - hips[2] };
                double distance = JsMath.Hypot(off[0], off[1]);
                if (distance > throwSpec.Reach) to = new[] { hips[0] + (off[0] / distance) * throwSpec.Reach, to[1], hips[2] + (off[1] / distance) * throwSpec.Reach };
                double sigma = throwSpec.Spread * Js.Min(distance, throwSpec.Reach) * (1.5 - (fighter.Body.Skill ?? 0.5));
                double offX = to[0] + Gauss(world.Rng) * sigma;
                double offZ = to[2] + Gauss(world.Rng) * sigma;
                to = new[] { offX, to[1], offZ };
                velocity = LobVelocity(t, from, to);
            }
            else velocity = V3.Scale(ShotPending.Point(fighter.V, handIndex), 0.5);
            // throwable.js:145 `world.thrown ??= []` (a first write: the key goes last).
            if (world.Thrown == null)
            {
                world.Thrown = new List<Thrown>();
                world.JsSet("thrown");
            }
            List<Thrown> thrown = world.Thrown;
            thrown.Add(new Thrown { Id = thrown.Count, Kind = throwing.Kind, Owner = fighter.Id, X = from, V = velocity, FuseAt = throwing.Lit + spec.Fuse, Resting = false, Done = false });
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "thrown", Fighter = fighter.Id, Throwable = throwing.Kind, Effects = new List<string> { mark != null ? "throws a " + spec.Name : "drops a live " + spec.Name } });
        }

        /// <summary>Grenades in the air and on the ground, each step: falling, bouncing, rolling to a stop; at the end of the fuse, gone off (physics.js:5229, the step's `thrown` phase).</summary>
        public static void FlyThrown(World world, double dt)
        {
            Tables t = world.Tables;
            ThrowTable throwSpec = t.Weapons.Throw;
            List<Thrown> list = world.Thrown;
            for (int index = 0; index < list.Count; index += 1)
            {
                Thrown item = list[index];
                if (item.Done) continue;
                if (world.Time >= item.FuseAt)
                {
                    item.Done = true;
                    Detonate(world, item);
                    continue;
                }
                if (item.Resting) continue;
                ThrowableSpec spec = t.Weapons.Throwables[item.Kind];
                item.V[1] -= t.Config.World.Gravity * dt;
                double[] next = V3.Add(item.X, V3.Scale(item.V, dt));
                double floor = GroundContact.FloorUnder(world.Tables.Config, world.Arena, next[2], next[0], item.X[1], world.Memo);
                if (next[1] - spec.Radius <= floor)
                {
                    next[1] = floor + spec.Radius;
                    if (item.V[1] < -1)
                    {
                        // Down hard: it bounces, losing most of its speed to the ground.
                        item.V = new[] { item.V[0] * throwSpec.Keep, -item.V[1] * throwSpec.Bounce, item.V[2] * throwSpec.Keep };
                    }
                    else
                    {
                        // Rolling: slowed by the ground to a stop.
                        item.V[1] = 0;
                        double speed = JsMath.Hypot(item.V[0], item.V[2]);
                        double left = Js.Max(0, speed - throwSpec.Roll * dt);
                        if (left < 0.05) item.Resting = true;
                        item.V[0] = speed > 0 ? (item.V[0] * left) / speed : 0;
                        item.V[2] = speed > 0 ? (item.V[2] * left) / speed : 0;
                    }
                }
                item.X = next;
            }
            if (world.Thrown.Count > 16 && AllDone(world.Thrown)) world.Thrown = new List<Thrown>();
        }

        private static bool AllDone(List<Thrown> list)
        {
            for (int index = 0; index < list.Count; index += 1) if (!list[index].Done) return false;
            return true;
        }

        /// <summary>Whether a stage's walls stand between two points (none on an open field).</summary>
        private static bool Walled(World world, double[] from, double[] to)
        {
            TerrainData terrain = world.Arena?.Terrain;
            return terrain != null && Terrain.RayBlocked(terrain, new[] { from[0], from[2] }, new[] { to[0], to[2] }, from[1], to[1]);
        }

        /// <summary>The value of a [distance, value] table at `distance`, straight between its rows (0 past the last).</summary>
        public static double ByDistance(double[][] rows, double distance)
        {
            if (distance <= rows[0][0]) return rows[0][1];
            for (int index = 1; index < rows.Length; index += 1)
            {
                double d1 = rows[index][0];
                double v1 = rows[index][1];
                double d0 = rows[index - 1][0];
                double v0 = rows[index - 1][1];
                if (distance <= d1) return v0 + ((v1 - v0) * (distance - d0)) / (d1 - d0);
            }
            return 0;
        }

        /// <summary>It goes off where it lies: the blast on everyone near, a frag's fragments, a flashbang's flash.</summary>
        private static void Detonate(World world, Thrown item)
        {
            Tables t = world.Tables;
            ThrowableSpec spec = t.Weapons.Throwables[item.Kind];
            Fighter owner = FighterAt(world, item.Owner);
            double[] burst = { item.X[0], item.X[1] + 0.05, item.X[2] };
            var @event = new SimEvent { Time = world.Time, Kind = "blast", Throwable = item.Kind, Attacker = item.Owner, Point = new[] { burst[0], burst[1], burst[2] }, Felt = new List<Felt>(), Effects = new List<string> { "the " + spec.Name + " goes off" } };
            world.Events.Add(@event);
            // Heard over the whole field (audio/log.js: a blast is map-wide, as a gun's report).
            if (CensusGap.Ear(world)) SoundLog.SoundEvent(world, "shot", burst, SoundLog.Data(new Sound { Kind = item.Kind, Who = item.Owner }, "at", "kind", "who"));
            bool fragments = spec.Fragments != 0 && !double.IsNaN(spec.Fragments);
            double reach = Js.Max(Js.Max(spec.Blast.Reach, fragments ? U(spec.Reach) : 0), spec.Flash != null ? spec.Flash.Stun[spec.Flash.Stun.Length - 1][0] : 0);
            List<Fighter> fighters = world.Fighters;
            for (int index = 0; index < fighters.Count; index += 1)
            {
                Fighter man = fighters[index];
                if (man.State == "out" || man.Dormant == true) continue;
                double[] chest = V3.Lerp(ShotPending.Point(man.X, P.Pelvis), ShotPending.Point(man.X, P.Neck), 0.5);
                double[] off = V3.Sub(chest, burst);
                double distance = V3.Length(off);
                if (distance > reach) continue;
                bool hidden = Walled(world, burst, chest);
                // (Who felt it, and how near: the drawing's flash and the ear's ringing for the man played.)
                var felt = new Felt { Id = man.Id, Distance = distance, Flash = 0 };
                @event.Felt.Add(felt);
                if (!hidden) BlastOn(world, man, spec.Blast, off, distance, @event);
                if (fragments && !hidden) FragmentsInto(world, owner, spec, man, burst, distance, @event);
                if (spec.Flash != null) felt.Flash = FlashOn(world, man, spec.Flash, burst, distance, hidden, @event);
            }
        }

        /// <summary>The shock's push on a body: `blast.impulse` N·s at 1 m, as 1/d, away from the burst and a little up; hard enough, he reels.</summary>
        private static void BlastOn(World world, Fighter man, ThrowableBlast blast, double[] off, double distance, SimEvent @event)
        {
            if (distance > blast.Reach) return;
            double impulse = blast.Impulse / Js.Max(blast.Near, distance);
            double flat = JsMath.Hypot(off[0], off[2]);
            double[] direction = V3.Normalize(new[] { off[0], 0.3 * flat + 0.1, off[2] });
            world.PendingImpulses.Add(new Impulse { Fighter = man, Shares = world.Tables.Shot.WholeBody, Direction = direction, ImpulseValue = impulse });
            // A push of half what takes his feet from under him (WORLD.balance.speed) and more rocks him.
            double severity = (2 * impulse) / U(man.Body.MassKg) / world.Tables.Config.World.Balance.Speed;
            if (severity >= world.Tables.Config.World.Stagger.StartAt) Knocks.Stagger(world, man, severity, @event, true);
        }

        /// <summary>A Poisson draw of mean `mean` (how many of a frag's fragments a man's body is in the way of).</summary>
        private static double Poisson(double mean, Rng random)
        {
            double limit = JsMath.Exp(-mean);
            double count = 0;
            double product = random.Next();
            while (product > limit && count < 200)
            {
                count += 1;
                product *= random.Next();
            }
            return count;
        }

        /// <summary>
        /// A frag's fragments into a man: as many as his body presents of the half sphere above the ground, drawn at random (up to raysMost),
        /// each traced from the burst to a point on a part of him (the first body on the line takes it) and wounding by the energy it still has.
        /// </summary>
        private static void FragmentsInto(World world, Fighter owner, ThrowableSpec spec, Fighter man, double[] burst, double distance, SimEvent @event)
        {
            if (distance > U(spec.Reach)) return;
            var parts = new List<PresentedPart>();
            double area = 0;
            List<CapsuleCacheList> capsules = Capsules.Of(world.Tables, man);
            for (int c = 0; c < capsules.Count; c += 1)
            {
                CapsuleCacheList capsule = capsules[c];
                double[][] ends = Capsules.CapsuleEnds(man, capsule);
                double[] a = ends[0];
                double[] b = ends[1];
                double[] axis = V3.Sub(b, a);
                double length = V3.Length(axis);
                double[] towards = V3.Normalize(V3.Sub(V3.Lerp(a, b, 0.5), burst));
                double across = length > 1e-6 ? V3.Length(V3.Cross(V3.Scale(axis, 1 / length), towards)) : 0;
                double presented = 2 * capsule.Radius * length * across + Math.PI * capsule.Radius * capsule.Radius;
                parts.Add(new PresentedPart { A = a, B = b, Presented = presented });
                area += presented;
            }
            double near = Js.Max(0.5, distance);
            double count = Js.Min(U(spec.RaysMost), Poisson((spec.Fragments * area) / (2 * Math.PI * near * near), world.Rng));
            for (double ray = 0; ray < count; ray += 1)
            {
                double pick = world.Rng.Next() * area;
                PresentedPart part = null;
                for (int p = 0; p < parts.Count; p += 1)
                {
                    pick -= parts[p].Presented;
                    if (pick <= 0)
                    {
                        part = parts[p];
                        break;
                    }
                }
                part = part ?? parts[parts.Count - 1];
                double[] aim = V3.Lerp(part.A, part.B, world.Rng.Next());
                double[] direction = V3.Normalize(V3.Sub(aim, burst));
                PathHit hit = Ranged.FirstHit(world, null, burst, V3.Add(aim, V3.Scale(direction, 0.4)));
                if (hit == null) continue;
                double travelled = V3.Length(V3.Sub(hit.Point, burst));
                double share = JsMath.Exp(-travelled / U(spec.Fade));
                var shot = new SpentShot
                {
                    Energy = U(spec.Joules) * share,
                    Lethal = new RegionTable { Head = spec.Lethal.Head * share, Torso = spec.Lethal.Torso * share, Limb = spec.Lethal.Limb * share },
                    Bleed = new RegionTable { Head = spec.Bleed.Head * share, Torso = spec.Bleed.Torso * share, Limb = spec.Bleed.Limb * share },
                    Impulse = spec.Impulse,
                    LimbBreak = 0,
                    KilledBy = "killed by the grenade",
                };
                var wound = new SimEvent
                {
                    Time = world.Time, Kind = "fragment", Attacker = owner?.Id, Defender = hit.Fighter.Id, Weapon = "frag", From = JsValue.OfObject(burst), To = hit.Point, Target = JsValue.Of(hit.Target),
                    Point = hit.Point, Normal = V3.Scale(direction, -1), Harm = 0, Effects = new List<string>(),
                };
                world.Events.Add(wound);
                if (hit.Target == "shield") wound.Effects.Add("stopped by the shield");
                else if (owner != null) Ranged.BulletHit(world, owner, hit, direction, wound, shot);
            }
        }

        /// <summary>
        /// A flashbang's flash and bang on a man: dazed for flash.stun's seconds at his distance, less with his back to it or a wall between; his
        /// limbs slack for `stunShare` of it; near its foot, reeling. Returns how much of the flash he took.
        /// </summary>
        private static double FlashOn(World world, Fighter man, ThrowableFlash flash, double[] burst, double distance, bool hidden, SimEvent @event)
        {
            Tables t = world.Tables;
            double most = flash.Stun[0][1];
            double seconds = ByDistance(flash.Stun, distance);
            if (seconds <= 0) return 0;
            double[] head = ShotPending.Point(man.X, P.Head);
            double[] to = { burst[0] - head[0], burst[2] - head[2] };
            double length = JsMath.Hypot(to[0], to[1]);
            double facing = length > 1e-3 ? (JsMath.Cos(man.Yaw) * to[0] - JsMath.Sin(man.Yaw) * to[1]) / length : 1;
            double eyes = hidden ? flash.Hidden : flash.Away + (1 - flash.Away) * Js.Min(1, Js.Max(0, (facing + 0.2) / 1.2));
            double dazedFor = seconds * eyes;
            CfgWorldDaze spec = t.Config.World.Daze;
            if (dazedFor >= 0.5) Knocks.Daze(world, man, (dazedFor - spec.MinSeconds) / (spec.MaxSeconds - spec.MinSeconds), @event);
            man.Stun = Js.Max(man.Stun, dazedFor * flash.StunShare);
            double startAt = t.Config.World.Stagger.StartAt;
            if (!hidden && distance < flash.StaggerWithin) Knocks.Stagger(world, man, startAt + (flash.Stagger - startAt) * (1 - distance / flash.StaggerWithin), @event, true);
            return (seconds / most) * eyes;
        }

        /// <summary>
        /// Where an AI man would throw his grenade now, or null: at the middle of the biggest knot of enemies `from`-`to` m off, with no man of his
        /// own within `clear` m of it; never with an enemy within `melee` m of him, and only when he could begin the throw.
        /// </summary>
        public static double[] ThrowChoice(World world, Fighter fighter, double melee)
        {
            Tables t = world.Tables;
            ThrowableSpec spec = ThrowableOf(t, fighter);
            if (spec == null || ThrowBlocked(t, fighter) != null) return null;
            ThrowableAi ai = spec.Ai;
            double[] hips = ShotPending.Point(fighter.X, P.Pelvis);
            double Flat(Fighter man, double[] at) => JsMath.Hypot(man.X[P.Pelvis * 3] - at[0], man.X[P.Pelvis * 3 + 2] - at[2]);
            var foes = new List<Fighter>();
            var friends = new List<Fighter>();
            for (int index = 0; index < world.Fighters.Count; index += 1)
            {
                Fighter other = world.Fighters[index];
                if (other == fighter || !ShotPending.InFight(other)) continue;
                if (ShotPending.Hostile(other, fighter))
                {
                    if (Flat(other, hips) < melee) return null;
                    if (other.State == "up") foes.Add(other);
                }
                else if (other.Corner == fighter.Corner) friends.Add(other);
            }
            int bestKnot = -1;
            double[] bestMark = null;
            for (int index = 0; index < foes.Count; index += 1)
            {
                Fighter foe = foes[index];
                double[] at = ShotPending.Point(foe.X, P.Pelvis);
                double distance = Flat(foe, hips);
                if (distance < ai.From || distance > ai.To) continue;
                var knot = new List<Fighter>();
                for (int k = 0; k < foes.Count; k += 1) if (Flat(foes[k], at) <= ai.Within) knot.Add(foes[k]);
                if (knot.Count < ai.Least || (bestMark != null && knot.Count <= bestKnot)) continue;
                double[] middle = new double[3];
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double sum = 0;
                    for (int k = 0; k < knot.Count; k += 1) sum = sum + knot[k].X[P.Pelvis * 3 + axis];
                    middle[axis] = sum / knot.Count;
                }
                if (JsMath.Hypot(middle[0] - hips[0], middle[2] - hips[2]) < ai.From) continue;
                bool crowded = false;
                for (int k = 0; k < friends.Count; k += 1) if (Flat(friends[k], middle) <= ai.Clear) { crowded = true; break; }
                if (crowded) continue;
                bestKnot = knot.Count;
                bestMark = new[] { middle[0], GroundContact.FloorUnder(world.Tables.Config, world.Arena, middle[2], middle[0], middle[1], world.Memo), middle[2] };
            }
            return bestMark;
        }

        /// <summary>
        /// The throw's pose (physics.js updateIntent): the throwing hand at the chest for the pin, back high behind the head with the shoulder
        /// turned away, over and forward to let go, following through; the body leaning back into it and forward through it (THROW_KEYS).
        /// </summary>
        public static void ThrowPose(Tables t, Fighter fighter, Intent intent)
        {
            ThrowTable spec = t.Weapons.Throw;
            Throwing throwing = fighter.Throwing;
            double H = U(fighter.Body.HeightM);
            double side = throwing.Hand == "l" ? 1 : -1;
            int index = 1;
            while (index < ThrowKeyCount - 1 && throwing.T > ThrowKeyAt(spec, index)) index += 1;
            double fromAt = ThrowKeyAt(spec, index - 1);
            double toAt = ThrowKeyAt(spec, index);
            double share = Js.Min(1, Js.Max(0, (throwing.T - fromAt) / Js.Max(1e-3, toAt - fromAt)));
            double ease = share * share * (3 - 2 * share);
            ShotTables keys = t.Shot;
            double[] hand = V3.Lerp(keys.ThrowHands[index - 1], keys.ThrowHands[index], ease);
            double[] place = { hand[0] * H, hand[1] * H, hand[2] * H * side };
            if (throwing.Hand == "l") intent.LHand = place;
            else if (throwing.Hand == "r") intent.RHand = place;
            else throw new InvalidOperationException("intent." + (throwing.Hand ?? "undefined") + "Hand is no field of the intent");
            intent.JsSet(throwing.Hand + "Hand");
            double fromTwist = keys.ThrowTwists[index - 1];
            double fromLean = keys.ThrowLeans[index - 1];
            intent.Twist = U(intent.Twist) + side * (fromTwist + (keys.ThrowTwists[index] - fromTwist) * ease);
            intent.Lean = U(intent.Lean) + (fromLean + (keys.ThrowLeans[index] - fromLean) * ease);
            intent.TwoHanded = false;
        }
    }
}
