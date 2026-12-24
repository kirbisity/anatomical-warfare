// src/physics/mounted.js:1678-2302 (slice C7.5b): the horse's body against men and horses. What it runs into is an exchange of momentum between
// its laden mass and the mass it meets: the impulse is the reduced mass times the closing speed (and a little for the rebound). Riding down men
// on foot (rideDown, limbCrashes), its hooves on men lying there (trodOn), its own side's men and horses yielded to (horseYieldTo,
// friendlyAvoid), a hedge of points balked at (hedgeBalk), gunfire started at (startleHorses), two horses meeting (horsesMeet), and each
// horse's detail in a big fight (chooseHorseDetail). See Mounted.cs for the file's plan.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Mounted
    {
        // Math.SQRT2
        private const double Sqrt2 = 1.4142135623730951;

        /// <summary>:1691 ladenMass: a horse and what sits on it (kg): the mass a collision has to move.</summary>
        public static double LadenMass(World world, Horse horse)
        {
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            return horse.Mass + (rider?.Mount == horse ? WholeManKg(rider) : 0);
        }

        /// <summary>:1697 wholeManKg: all of a man (kg): his body, his kit and what he holds.</summary>
        private static double WholeManKg(Fighter fighter)
        {
            double sum = 0;
            double[] masses = fighter.Body.Masses;
            for (int i = 0; i < masses.Length; i++) sum = sum + masses[i];
            return sum;
        }

        /// <summary>:1706 horseParty: what a horse's part brings to a crash: its own mass and, as far as the horse is going in, the whole laden horse.</summary>
        private static CrashParty HorseParty(World world, Horse horse, Capsule capsule) => new CrashParty
        {
            Local = horse.Mass * capsule.Mass,
            Whole = Cfg(world).Balance.MassShare * LadenMass(world, horse),
            Velocity = horse.Velocity ?? new double[] { 0, 0, 0 },
            Supported = false,
        };

        /// <summary>:1711 meeting: whether this pair's contact is a new meeting (one every `crash.cooldown` s), kept in `world.bumps`.</summary>
        private static bool Meeting(World world, string key)
        {
            if (world.Bumps == null) { world.Bumps = new OrderedMap<string, double>(); } // mounted.js:1712 `world.bumps ??= new Map()`
            OrderedMap<string, double> bumps = world.Bumps;
            double last = bumps.TryGetValue(key, out double at) ? at : double.NegativeInfinity;
            if (world.Time - last < Cfg(world).Crash.Cooldown) return false;
            bumps[key] = world.Time;
            return true;
        }

        /// <summary>:1719 horseCrashHarm: the blunt harm (J) a crash does a horse's part: a share of the energy, through its barding, as hard as the other is.</summary>
        private static double HorseCrashHarm(World world, Horse horse, Capsule capsule, double energy, double hard)
        {
            BardingPart barding = JsObj.At(JsObj.At(world.Tables.Horses.Barding, horse.Barding).Parts, capsule.Part);
            return energy * Cfg(world).Crash.Horse * (1 - barding.Blunt) * hard;
        }

        /// <summary>:1724 LEG_PARTICLES.has(index): the knees and feet.</summary>
        private static bool IsLegParticle(int index) => index == P.LKnee || index == P.RKnee || index == P.LFoot || index == P.RFoot;

        /// <summary>:1727 ragdollShares: how a shove at the chest is shared among a man's particles (`[index, share]`, P's order): the knees and feet less.</summary>
        private static List<double[]> RagdollShares(World world)
        {
            double legs = Cfg(world).Mount.Trample.Legs;
            var shares = new List<double[]>(P.Count);
            for (int index = 0; index < P.Count; index++) shares.Add(new double[] { index, IsLegParticle(index) ? legs : 1 });
            return shares;
        }

        /// <summary>
        /// :1739 jolt: a horse's speed changed by `delta` (m/s, a world vector) by what it struck: along its line its pace, across it a shove. Its
        /// rider goes on at the speed he had (his knock, his `joltLost`). Past what its legs take (WORLD.mount.crash `fall`) it goes down. Returns
        /// the size of the jolt (m/s).
        /// </summary>
        public static double Jolt(World world, Horse horse, double[] delta, string reason = "brought down by the crash", bool own = false)
        {
            CfgWorldMount mount = Cfg(world).Mount;
            CfgWorldMountCrash spec = mount.Crash;
            double[] ahead = ForwardOf(horse.Yaw);
            double[] left = LeftOf(horse.Yaw);
            double along = V3.Dot(delta, ahead);
            double across = V3.Dot(delta, left);
            horse.Speed += along;
            horse.Shove[0] += left[0] * across;
            horse.Shove[1] += left[2] * across;
            // Each knock adds to the shock its legs are taking, which fades in `shockSeconds`.
            double size = Math.Abs(along) + spec.Lateral * Math.Abs(across);
            // (A start of its own making is no blow to its legs, only to its rider's seat: `own`.)
            if (!own) horse.Shock += size;
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            if (rider?.Mount == horse)
            {
                // A stop along its line pitches him on into the pommel, which carries `pommel` of it through with the horse; a knock across it, or
                // one from behind, the saddle holds nothing of.
                double carried = along < 0 ? mount.Seat.Pommel * along : 0;
                double[] felt = { delta[0] - ahead[0] * carried, delta[1], delta[2] - ahead[2] * carried };
                double[] knock = rider.Knock;
                var knocked = new double[knock.Length];
                for (int axis = 0; axis < knock.Length; axis++) knocked[axis] = knock[axis] - felt[axis];
                rider.Knock = knocked;
                double[] lost = rider.JoltLost ?? new double[] { 0, 0, 0 };
                var lostNow = new double[lost.Length];
                for (int axis = 0; axis < lost.Length; axis++) lostNow[axis] = lost[axis] - delta[axis];
                rider.JoltLost = lostNow;
                rider.JsSet("joltLost");
            }
            if (horse.State == "up" && horse.Shock > spec.Fall) BringDown(world, horse, reason);
            return size;
        }

        /// <summary>:1769 packedWith: the men standing close together with these (hips within `link` m): the block a horse has to move.</summary>
        private static List<Fighter> PackedWith(World world, List<Fighter> men)
        {
            CfgWorldMountTrample spec = Cfg(world).Mount.Trample;
            var block = new OrderedSet<Fighter>();
            for (int i = 0; i < men.Count; i++) block.Add(men[i]);
            var queue = new List<Fighter>(men);
            List<Fighter> fighters = world.Fighters;
            while (queue.Count > 0 && block.Count < spec.Most)
            {
                Fighter popped = queue[queue.Count - 1];
                queue.RemoveAt(queue.Count - 1);
                double[] one = Fighters.Point(popped.X, P.Pelvis);
                for (int i = 0; i < fighters.Count; i++)
                {
                    Fighter other = fighters[i];
                    if (block.Contains(other) || other.Mount != null || other.State != "up") continue;
                    double[] at = Fighters.Point(other.X, P.Pelvis);
                    if (JsMath.Hypot(at[0] - one[0], at[2] - one[2]) >= spec.Link) continue;
                    block.Add(other);
                    queue.Add(other);
                }
            }
            var packed = new List<Fighter>(block.Count);
            foreach (Fighter man in block) packed.Add(man); // js-for-of: `[...block]`
            return packed;
        }

        /// <summary>:1791 collideHorses: horses against men on foot (rideDown, trodOn) and against each other (horsesMeet), once a substep.</summary>
        public static void CollideHorses(World world, double h)
        {
            List<Horse> horses = world.Horses;
            if (horses == null || horses.Count == 0) return;
            // (A coarse horse is tested on the substeps it moves on: chooseHorseDetail.)
            for (int i = 0; i < horses.Count; i++)
            {
                Horse horse = horses[i];
                if (horse.State == "down" || !horse.Stepped) continue;
                RideDown(world, horse);
                TrodOn(world, horse);
            }
            for (int a = 0; a < horses.Count; a += 1)
            {
                for (int b = a + 1; b < horses.Count; b += 1)
                {
                    if (horses[a].State != "down" && horses[b].State != "down" && (horses[a].Stepped || horses[b].Stepped)) HorsesMeet(world, horses[a], horses[b]);
                }
            }
        }

        /// <summary>
        /// :1812 chooseHorseDetail: each horse's detail this step (WORLD.tiers `horse`): in a big fight (tier 3 up) a horse out of it is 'coarse'
        /// and steps on a coarse man's substeps; any other is in 'full'. `watched` (null: none): physics.js horseWatched.
        /// </summary>
        public static void ChooseHorseDetail(World world, double tier, Func<World, Horse, bool> watched = null)
        {
            List<Horse> horses = world.Horses;
            for (int i = 0; i < horses.Count; i++)
            {
                Horse horse = horses[i];
                horse.Detail = tier >= 3 && horse.State == "up" && AirPhase(horse) == null && !HorseEngaged(world, horse, watched) ? "coarse" : "full";
            }
        }

        /// <summary>:1817 horseEngaged: whether a horse is in the fight: its rider in full, or an enemy man (not out) or horse (not down) within reach soon.</summary>
        private static bool HorseEngaged(World world, Horse horse, Func<World, Horse, bool> watched)
        {
            CfgWorldTiersHorse spec = Cfg(world).Tiers.Horse;
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            if (rider?.Mount == horse && rider.Detail == "full") return true;
            // A large battle played as one man: a horse the player does not watch close to, its rider not in full, is out of his fight.
            if (watched != null && !watched(world, horse)) return false;
            double range = spec.Range + spec.Lead * Math.Abs(horse.Speed);
            List<Fighter> near = CrowdNear(world, horse.At[0], horse.At[1], range) ?? world.Fighters;
            for (int i = 0; i < near.Count; i++)
            {
                Fighter fighter = near[i];
                if (fighter.Corner == horse.Corner || fighter.State == "out" || fighter.Dormant == true || fighter.Mount != null) continue;
                int at = P.Pelvis * 3;
                if (JsMath.Pow(fighter.X[at] - horse.At[0], 2) + JsMath.Pow(fighter.X[at + 2] - horse.At[1], 2) < range * range) return true;
            }
            List<Horse> horses = world.Horses;
            for (int i = 0; i < horses.Count; i++)
            {
                Horse other = horses[i];
                if (other == horse || other.Corner == horse.Corner || other.State == "down") continue;
                double reach = range + spec.Lead * Math.Abs(other.Speed);
                if (JsMath.Pow(other.At[0] - horse.At[0], 2) + JsMath.Pow(other.At[1] - horse.At[1], 2) < reach * reach) return true;
            }
            return false;
        }

        /// <summary>:1841 horseYieldTo: a man of the horse's own side in its way: eased out of it, no blow, no harm.</summary>
        private static void HorseYieldTo(Horse horse, Fighter man, double[] pelvis, double[] neck, double radius)
        {
            bool found = false;
            double deepestGap = 0;
            double[] deepestNormal = null;
            for (int i = 0; i < horse.Capsules.Count; i++)
            {
                Capsule capsule = horse.Capsules[i];
                if (capsule.Part == "legs") continue;
                Closest closest = Contacts.ClosestBetween(pelvis, neck, capsule.A, capsule.B);
                double[] offset = V3.Sub(closest.OnFirst, closest.OnSecond);
                double gap = V3.Length(offset) - radius - capsule.Radius;
                if (gap >= 0 || (found && gap >= deepestGap)) continue;
                double[] flat = { offset[0], 0, offset[2] };
                found = true;
                deepestGap = gap;
                deepestNormal = V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : new[] { -ForwardOf(horse.Yaw)[2], 0, ForwardOf(horse.Yaw)[0] };
            }
            if (!found) return;
            for (int index = 0; index < man.X.Length / 3; index += 1)
            {
                for (int axis = 0; axis <= 2; axis += 2)
                {
                    man.X[index * 3 + axis] += deepestNormal[axis] * -deepestGap;
                    man.Prev[index * 3 + axis] += deepestNormal[axis] * -deepestGap;
                }
            }
            man.Root[0] += deepestNormal[0] * -deepestGap;
            man.Root[1] += deepestNormal[2] * -deepestGap;
        }

        /// <summary>A man's limb as a capsule `[from, to, radius, key]` (manLegSegments, manLimbSegments, rideDown's parts).</summary>
        private sealed class ManSegment
        {
            public double[] From;
            public double[] To;
            public double Thick;
            public string Key;
        }

        private static ManSegment SegmentOf(Fighter fighter, int from, int to, string key) =>
            new ManSegment { From = Fighters.Point(fighter.X, from), To = Fighters.Point(fighter.X, to), Thick = fighter.Body.Segments[key].SkinRadius, Key = key };

        /// <summary>:1864 manLegSegments: a man's thighs and shins as capsules (what a robot dog meets of him).</summary>
        private static void AddLegSegments(Fighter fighter, List<ManSegment> into)
        {
            into.Add(SegmentOf(fighter, P.LHip, P.LKnee, "lThigh"));
            into.Add(SegmentOf(fighter, P.LKnee, P.LFoot, "lShank"));
            into.Add(SegmentOf(fighter, P.RHip, P.RKnee, "rThigh"));
            into.Add(SegmentOf(fighter, P.RKnee, P.RFoot, "rShank"));
        }

        /// <summary>:1872 manLimbSegments: a man's arms and legs as capsules (`[...legs, ...arms]`; the arms made first, as the source makes them).</summary>
        private static List<ManSegment> ManLimbSegments(Fighter fighter)
        {
            ManSegment lUpper = SegmentOf(fighter, P.LShoulder, P.LElbow, "lUpperArm");
            ManSegment lFore = SegmentOf(fighter, P.LElbow, P.LHand, "lForearm");
            ManSegment rUpper = SegmentOf(fighter, P.RShoulder, P.RElbow, "rUpperArm");
            ManSegment rFore = SegmentOf(fighter, P.RElbow, P.RHand, "rForearm");
            var segments = new List<ManSegment>(8);
            AddLegSegments(fighter, segments);
            segments.Add(lUpper);
            segments.Add(lFore);
            segments.Add(rUpper);
            segments.Add(rFore);
            return segments;
        }

        /// <summary>:1922 JOINT_ENDS: the particles at either end of a man's limb.</summary>
        private static void JointEnds(string key, out int a, out int b)
        {
            switch (key)
            {
                case "lUpperArm": a = P.LShoulder; b = P.LElbow; return;
                case "lForearm": a = P.LElbow; b = P.LHand; return;
                case "lThigh": a = P.LHip; b = P.LKnee; return;
                case "lShank": a = P.LKnee; b = P.LFoot; return;
                case "rUpperArm": a = P.RShoulder; b = P.RElbow; return;
                case "rForearm": a = P.RElbow; b = P.RHand; return;
                case "rThigh": a = P.RHip; b = P.RKnee; return;
                case "rShank": a = P.RKnee; b = P.RFoot; return;
                default: throw new ArgumentOutOfRangeException(nameof(key), key, "JOINT_ENDS has no " + key);
            }
        }

        /// <summary>
        /// :1898 limbCrashes: the limbs of a man a horse has run into, each where a part of the horse overlaps it (the deepest): a crash of its own on
        /// that limb (physics.js crashBetween, fighterParty), only its harm (crashHarm). :1885 horseFace: its head and legs bone (the leg's own
        /// radius), its chest, body and neck muscle (its own radius).
        /// </summary>
        private static void LimbCrashes(World world, Horse horse, Fighter man, Fighter rider)
        {
            if (man.State == "out") return;
            Tables t = world.Tables;
            List<ManSegment> limbs = ManLimbSegments(man);
            for (int i = 0; i < limbs.Count; i++)
            {
                ManSegment limb = limbs[i];
                Capsule bestCapsule = null;
                double bestGap = 0;
                double[] bestOffset = null, bestAt = null;
                for (int c = 0; c < horse.Capsules.Count; c++)
                {
                    Capsule capsule = horse.Capsules[c];
                    Closest closest = Contacts.ClosestBetween(limb.From, limb.To, capsule.A, capsule.B);
                    double[] offset = V3.Sub(closest.OnFirst, closest.OnSecond);
                    double gap = V3.Length(offset) - limb.Thick - capsule.Radius;
                    if (gap < 0 && (bestCapsule == null || gap < bestGap))
                    {
                        bestCapsule = capsule;
                        bestGap = gap;
                        bestOffset = offset;
                        bestAt = closest.OnFirst;
                    }
                }
                if (bestCapsule == null) continue;
                double[] flat = { bestOffset[0], 0, bestOffset[2] };
                if (V3.Length(flat) < 1e-6) continue;
                double[] normal = V3.Normalize(flat);
                JointEnds(limb.Key, out int a, out int b);
                double[] moving = V3.Scale(V3.Add(Fighters.Point(man.V, a), Fighters.Point(man.V, b)), 0.5);
                double closing = V3.Dot(V3.Sub(HorseVelocityAt(horse, bestAt), moving), normal);
                if (closing <= Cfg(world).Crash.From || !Meeting(world, "horse" + Js.NumberToString(horse.Id) + ":" + Js.NumberToString(man.Id) + ":" + limb.Key)) continue;
                Crash met = Contacts.CrashBetween(t.Config, HorseParty(world, horse, bestCapsule), Contacts.FighterParty(t.Config, world.Memo, man, limb.Key), normal, closing);
                double hard = Contacts.CrashHardness(t.Config, JsObj.At(JsObj.At(t.Horses.Barding, horse.Barding).Parts, bestCapsule.Part)?.Blunt);
                bool bony = bestCapsule.Part == "head" || bestCapsule.Part == "legs";
                double face = bestCapsule.Part == "legs" ? (horse.Shape ?? t.HorseShape).LegRadius * horse.Withers : bestCapsule.Radius;
                Contacts.CrashHarm(world, man, limb.Key, met.Impulse, met.MassSecond, closing, met.Energy, bestAt, normal, rider, hard, false, new CrashStriker { Key = bestCapsule.Part, Soft = !bony }, face);
            }
        }

        /// <summary>One man a horse touched in rideDown: where and how deep, and his shield if that is what it met.</summary>
        private sealed class Touched
        {
            public Fighter Fighter;
            public Capsule Capsule;
            public double Gap;
            public double[] Normal;
            public double[] At;
            /// <summary>The part of him met (`key`), null on a shield (`entry.key ?? 'trunk'`).</summary>
            public string Key;
            /// <summary>`entry.shield`: met on his shield, `{ disc, offCentre }`.</summary>
            public bool OnShield;
            public double OffCentre;
        }

        /// <summary>
        /// :1944 rideDown: a horse (with its rider) running into men on foot. The men it touches, and those in close order with them, are one block:
        /// eased out of its way, and closing faster than `crash.from` the horse and the block exchange momentum; each man it touches is hurt as any
        /// two bodies meeting are (or on his shield), the horse by the same; each man of the block is flung as a ragdoll, put down past what his poise
        /// takes, or reels; the horse's own speed change jolts it.
        /// </summary>
        private static void RideDown(World world, Horse horse)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            CfgWorldMountTrample spec = cfg.Mount.Trample;
            var touched = new List<Touched>();
            // (In a step, only the men within its reach: crowdgrid.js, in index order as before.)
            List<Fighter> near = CrowdNear(world, horse.At[0], horse.At[1], 1.6 * horse.Withers) ?? world.Fighters;
            for (int i = 0; i < near.Count; i++)
            {
                Fighter fighter = near[i];
                if (fighter.Mount != null || (fighter.State == "out" && (fighter.OutFor ?? double.NaN) > 20)) continue;
                double[] pelvis = Fighters.Point(fighter.X, P.Pelvis);
                if (JsMath.Hypot(pelvis[0] - horse.At[0], pelvis[2] - horse.At[1]) > 1.6 * horse.Withers) continue;
                double[] neck = Fighters.Point(fighter.X, P.Neck);
                double radius = fighter.Body.Segments["trunk"].SkinRadius;
                // A man of its own side is not ridden down: he gives way.
                if (fighter.Corner == horse.Corner)
                {
                    HorseYieldTo(horse, fighter, pelvis, neck, radius);
                    continue;
                }
                Touched best = null;
                // His body: the trunk (hips to neck) and the breadth of his shoulders (joint to joint, the deltoid over them).
                double[] lShoulder = Fighters.Point(fighter.X, P.LShoulder);
                double[] rShoulder = Fighters.Point(fighter.X, P.RShoulder);
                double deltoid = fighter.Body.Segments["lUpperArm"].SkinRadius;
                var parts = new List<ManSegment>
                {
                    new ManSegment { From = pelvis, To = neck, Thick = radius, Key = "trunk" },
                    new ManSegment { From = lShoulder, To = rShoulder, Thick = deltoid, Key = "trunk" },
                };
                // (A robot dog runs into his legs: its body is below his trunk.)
                if (SpecRobot(horse)) AddLegSegments(fighter, parts);
                for (int c = 0; c < horse.Capsules.Count; c++)
                {
                    Capsule capsule = horse.Capsules[c];
                    if (capsule.Part == "legs") continue;
                    for (int p = 0; p < parts.Count; p++)
                    {
                        ManSegment part = parts[p];
                        Closest closest = Contacts.ClosestBetween(part.From, part.To, capsule.A, capsule.B);
                        double[] offset = V3.Sub(closest.OnFirst, closest.OnSecond);
                        double gap = V3.Length(offset) - part.Thick - capsule.Radius;
                        if (gap >= 0 || (best != null && gap >= best.Gap)) continue;
                        double[] flat = { offset[0], 0, offset[2] };
                        double[] normal = V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : V3.Normalize(new[] { ForwardOf(horse.Yaw)[2], 0, -ForwardOf(horse.Yaw)[0] });
                        best = new Touched { Fighter = fighter, Capsule = capsule, Gap = gap, Normal = normal, At = closest.OnSecond, Key = part.Key };
                    }
                }
                // A shield held in front of him is what the horse meets first.
                if (fighter.Shield != null && fighter.State != "out")
                {
                    ShieldDisc disc = WeaponPose.ShieldDisc(t, fighter);
                    for (int c = 0; c < horse.Capsules.Count; c++)
                    {
                        Capsule capsule = horse.Capsules[c];
                        if (capsule.Part == "legs") continue;
                        ShieldContactResult hit = Weapons.ShieldContact(capsule.A, capsule.B, disc, capsule.Radius);
                        if (hit == null || (best != null && -hit.Depth >= best.Gap)) continue;
                        double[] flat = { -hit.Away[0], 0, -hit.Away[2] };
                        if (V3.Length(flat) < 1e-6) continue;
                        best = new Touched
                        {
                            Fighter = fighter, Capsule = capsule, Gap = -hit.Depth, Normal = V3.Normalize(flat), At = hit.Point, Key = null,
                            OnShield = true, OffCentre = V3.Length(V3.Sub(hit.Point, disc.Centre)) / (disc.Radius ?? double.NaN),
                        };
                    }
                }
                if (best != null) touched.Add(best);
            }
            if (touched.Count == 0) return;
            var touching = new OrderedSet<Fighter>();
            for (int i = 0; i < touched.Count; i++) touching.Add(touched[i].Fighter);
            var touchingList = new List<Fighter>(touching.Count);
            foreach (Fighter man in touching) touchingList.Add(man); // js-for-of: `[...touching]`
            List<Fighter> block = PackedWith(world, touchingList);
            // The block as one body: what it weighs to the horse, and how fast it moves.
            double mass = 0;
            for (int i = 0; i < block.Count; i++) mass = mass + Weight(touching, block[i], spec) * WholeManKg(block[i]);
            double[] momentum = { 0, 0, 0 };
            for (int i = 0; i < block.Count; i++) momentum = V3.Add(momentum, V3.Scale(Contacts.WholeVelocity(block[i]), Weight(touching, block[i], spec) * WholeManKg(block[i])));
            double[] moving = V3.Scale(momentum, 1 / mass);
            double[] push = { 0, 0, 0 };
            for (int i = 0; i < touched.Count; i++) push = V3.Add(push, V3.Scale(touched[i].Normal, -touched[i].Gap));
            double[] direction = V3.Normalize(push);
            Touched deepest = touched[0];
            for (int i = 1; i < touched.Count; i++) deepest = touched[i].Gap < deepest.Gap ? touched[i] : deepest;
            double laden = LadenMass(world, horse);
            // Out of its way: the deeper they overlap, the more of it each gives (the lighter moves further).
            double depth = -deepest.Gap;
            double horseShare = mass / (laden + mass);
            horse.At[0] -= direction[0] * depth * horseShare;
            horse.At[1] -= direction[2] * depth * horseShare;
            for (int i = 0; i < block.Count; i++)
            {
                Fighter man = block[i];
                double move = touching.Contains(man) ? depth * (1 - horseShare) : 0;
                if (move == 0) continue;
                for (int index = 0; index < man.X.Length / 3; index += 1)
                {
                    for (int axis = 0; axis <= 2; axis += 2)
                    {
                        man.X[index * 3 + axis] += direction[axis] * move;
                        man.Prev[index * 3 + axis] += direction[axis] * move;
                    }
                }
                man.Root[0] += direction[0] * move;
                man.Root[1] += direction[2] * move;
            }
            double closing = V3.Dot(V3.Sub(HorseVelocityAt(horse, deepest.At), moving), direction);
            if (closing <= cfg.Crash.From) return;
            double impulse = Contacts.CrashOf(t.Config, laden, mass, closing).Impulse;
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            // The harm is the general crash's (physics.js crashBetween), done before they are put over.
            var crash = new SimEvent
            {
                Time = world.Time, Kind = "horseCrash", Horse = horse.Id, Rider = horse.Rider, Speed = closing, Impulse = impulse, Energy = 0, Block = block.Count,
                Target = JsValue.Of(deepest.Capsule.Key), Effects = new List<string>(),
            };
            // (mounted.js:2025's literal, its keys in its order, `rider: horse.rider ?? undefined`; the keys added after log themselves: A5a-null-2b.)
            crash.JsKeysFrom("time", "kind", "horse", "rider", "speed", "impulse", "energy", "block", "target", "effects");
            if (crash.Rider == null) crash.JsSetUndefined("rider");
            for (int i = 0; i < touched.Count; i++)
            {
                Touched entry = touched[i];
                Fighter man = entry.Fighter;
                double closingMan = V3.Dot(V3.Sub(HorseVelocityAt(horse, entry.At), Contacts.WholeVelocity(man)), direction);
                if (closingMan <= cfg.Crash.From || !Meeting(world, "horse" + Js.NumberToString(horse.Id) + ":" + Js.NumberToString(man.Id))) continue;
                double hard = Contacts.CrashHardness(t.Config, JsObj.At(JsObj.At(t.Horses.Barding, horse.Barding).Parts, entry.Capsule.Part).Blunt);
                if (entry.OnShield)
                {
                    // On his shield: the arm and what is braced behind it take it.
                    Crash onShield = Contacts.CrashBetween(t.Config, HorseParty(world, horse, entry.Capsule), Contacts.ShieldParty(t.Config, man), direction, closingMan);
                    // (Heard: the horse's weight on his shield.)
                    if (Ear(world)) SoundLog.SoundHit(world, man, rider, "shield", entry.At, onShield.Energy, onShield.Impulse, "body", SoundLog.ShieldCovering(man.Shield));
                    Contacts.ShieldHarm(world, man, onShield, closingMan, entry.At, V3.Scale(direction, -1), entry.OffCentre, rider);
                    double shieldBlunt = HorseCrashHarm(world, horse, entry.Capsule, onShield.Energy, Contacts.CrashHardness(t.Config, 0.5));
                    crash.Energy += shieldBlunt;
                    HarmHorse(world, horse, entry.Capsule, shieldBlunt, 0, 0, crash);
                    continue;
                }
                Crash met = Contacts.CrashBetween(t.Config, HorseParty(world, horse, entry.Capsule), Contacts.FighterParty(t.Config, world.Memo, man, "trunk"), direction, closingMan);
                // (Heard: the horse's chest into him.)
                if (Ear(world)) SoundLog.SoundHit(world, man, rider, "trunk", entry.At, met.Energy, met.Impulse, "body", deltaV: met.Impulse / met.MassSecond);
                bool bony = entry.Capsule.Part == "head" || entry.Capsule.Part == "legs";
                double face = entry.Capsule.Part == "legs" ? (horse.Shape ?? t.HorseShape).LegRadius * horse.Withers : entry.Capsule.Radius;
                Contacts.CrashHarm(world, man, entry.Key ?? "trunk", met.Impulse, met.MassSecond, closingMan, met.Energy, entry.At, direction, rider, hard, false, new CrashStriker { Key = entry.Capsule.Part, Soft = !bony }, face);
                double blunt = HorseCrashHarm(world, horse, entry.Capsule, met.Energy, Contacts.CrashHardness(t.Config, man.Body.Gear.Protection.Blunt));
                crash.Energy += blunt;
                HarmHorse(world, horse, entry.Capsule, blunt, 0, 0, crash);
            }
            // His arms and legs, where the horse's chest, head or legs ran into them besides (a robot dog's are what it met already).
            if (!SpecRobot(horse))
                for (int i = 0; i < touched.Count; i++) LimbCrashes(world, horse, touched[i].Fighter, rider);
            for (int i = 0; i < block.Count; i++)
            {
                Fighter man = block[i];
                double share = Weight(touching, man, spec);
                double dv = (impulse * share) / mass;
                world.PendingImpulses.Add(new Impulse { Fighter = man, Shares = RagdollShares(world), Direction = direction, ImpulseValue = dv * WholeManKg(man), Braced = double.PositiveInfinity });
                if (man.State == "out") continue;
                var effects = new List<string> { "ridden down at " + Js.ToFixed(closing, 1) + " m/s" };
                // Put over by what he cannot take, or reeling from near it.
                double limit = spec.Fell * (1 + spec.PoiseGain * (Contacts.PoiseOf(t, man) - 1)) * man.Body.Gear.Balance;
                var evt = new SimEvent
                {
                    Time = world.Time, Kind = "trampled", Fighter = man.Id, Horse = horse.Id, Attacker = rider?.Id, Speed = closing, Impulse = dv * WholeManKg(man), Dv = dv,
                    Block = block.Count, Effects = effects,
                };
                // (mounted.js:2060's literal, its keys in its order, `attacker: rider?.id` undefined with no rider; the keys added after log themselves.)
                evt.JsKeysFrom("time", "kind", "fighter", "horse", "attacker", "speed", "impulse", "dv", "block", "effects");
                if (evt.Attacker == null) evt.JsSetUndefined("attacker");
                if (man.State == "up")
                {
                    // What his feet hold against the ground while the horse shoves him (physics.js groundBrace) is no fling.
                    bool set = man.Shield != null && (man.Defence?.Name == "shieldBlock" || man.ShieldPose == "wall");
                    double flung = Js.Max(0, dv - Contacts.GroundBrace(world, man, direction, set));
                    man.Knock = new double[] { 0, 0, 0 };
                    if (flung > limit)
                    {
                        effects.Add("knocked down, flung at " + Js.ToFixed(dv, 1) + " m/s");
                        Balance.Fall(world, man, "ridden down by a horse");
                        evt.Fell = true;
                    }
                    else if (flung > limit * cfg.Stagger.StartAt && Knocks.Stagger(world, man, flung / limit, evt, true)) effects.Add("reels");
                }
                if (!Truthy(man.TrampledAt) || world.Time - man.TrampledAt.Value > 0.5)
                {
                    man.TrampledAt = world.Time;
                    world.Events.Add(evt);
                }
            }
            double size = Jolt(world, horse, V3.Scale(direction, -impulse / laden), "goes down in a heap of the men it rode into");
            crash.Dv = size;
            if (size > cfg.Mount.Crash.Fall * 0.4)
            {
                crash.Effects.Add("its pace broken by " + Js.ToFixed(size, 1) + " m/s");
                world.Events.Add(crash);
            }
        }

        /// <summary>:1994 rideDown's `weight(fighter)`: a man it touched is all of him, one behind them `trample.behind`.</summary>
        private static double Weight(OrderedSet<Fighter> touching, Fighter fighter, CfgWorldMountTrample spec) => touching.Contains(fighter) ? 1 : spec.Behind;

        /// <summary>
        /// :2090 hoofClear: whether a horse about to set a hoof on a man lying still sets it down clear of him instead (STEPOVER.horse): going forward,
        /// not knocked off its line, and ground with nobody on it within a short shift of the hoof, before or behind.
        /// </summary>
        private static bool HoofClear(World world, Horse horse, List<Fighter> near, double[] hoof, double sole, double legLength)
        {
            if (!(horse.Speed > 0) || horse.Shock > StepOverSpec.Horses.Shock * Cfg(world).Mount.Crash.Fall || JsMath.Hypot(horse.Shove[0], horse.Shove[1]) > StepOverSpec.Horses.Shove) return false;
            double reach = StepOverSpec.Horses.Shift * horse.Withers;
            double[] ahead = { JsMath.Cos(horse.Yaw), -JsMath.Sin(horse.Yaw) };
            for (int w = 0; w < 2; w++)
            {
                double way = w == 0 ? reach : -reach;
                if (Footing.PartUnder(world.Tables, world.Memo, near, null, hoof[0] + ahead[0] * way, hoof[2] + ahead[1] * way, sole, (fighter) => fighter.Corner == horse.Corner, legLength) == null) return true;
            }
            return false;
        }

        /// <summary>
        /// :2109 trodOn: the hooves that came down this substep (stepHorse `landed`) on a man on the floor of the other side: its stance's share of
        /// the laden horse brought down at the speed its swing ends (hoofSpeed), through physics/footing.js treadOn; the horse's footing on him a jolt.
        /// </summary>
        private static void TrodOn(World world, Horse horse)
        {
            if (horse.Landed == null || horse.Landed.Count == 0) return;
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            DogShape shape = horse.Shape ?? t.HorseShape;
            DogGait gait = MountGait(t, horse);
            double laden = LadenMass(world, horse);
            double legs = 0;
            for (int i = 0; i < shape.Legs.Length; i++) if (!Severed(horse, shape.Legs[i].Key)) legs += 1;
            double share = Js.Min(1, 1 / (legs * gait.Duty));
            double speed = HoofSpeed(t, horse, gait);
            double sole = shape.LegRadius * horse.Withers;
            double legLength = (shape.UpperLeg + shape.LowerLeg) * horse.Withers;
            Fighter rider = horse.Rider == null ? null : FighterAt(world, horse.Rider.Value);
            List<string> landed = horse.Landed;
            for (int i = 0; i < landed.Count; i++)
            {
                string key = landed[i];
                double[] hoof = LegHoof(horse.Legs, key);
                double[] root = LegRoot(horse.Legs, key);
                // (In a step, the men near the hoof: partUnder looks only within WORLD.bodyReach + the sole each way, a square.)
                List<Fighter> near = CrowdNear(world, hoof[0], hoof[2], (cfg.BodyReach + sole) * Sqrt2) ?? world.Fighters;
                Underfoot under = Footing.PartUnder(t, world.Memo, near, null, hoof[0], hoof[2], sole, (fighter) => fighter.Corner == horse.Corner, legLength);
                if (under == null) continue;
                Fighter man = under.Fighter;
                // A man lying out of the fight, seen: the hoof is set down clear of him where there is clear ground (STEPOVER.horse).
                if (man.State == "out" && HoofClear(world, horse, near, hoof, sole, legLength)) continue;
                bool? crawling = man.Crawling == true ? man.State == "up" : man.Crawling;
                // (A hoof is horn on bone: a narrow, hard face, crashGive.)
                Tread tread = Footing.TreadOn(world, under, share * laden, speed, share * laden * cfg.Gravity, "knocked flat by a hoof", rider?.Mount == horse ? rider : null, 1, new CrashStriker { Key = "hoof", Soft = false }, sole);
                // (Heard: a hoof on a man lying there.)
                if (Ear(world) && tread.Harm != null)
                    SoundLog.SoundHit(world, man, rider, under.Key == "head" ? "head" : "trunk", under.Point, tread.Harm.Energy ?? double.NaN, tread.Impulse, "blunt",
                        deltaV: tread.Impulse / (cfg.Balance.MassShare * (man.Body.MassKg ?? double.NaN)));
                FootingFound footing = Footing.FootingOn(t.Config, under, V3.Normalize(V3.Sub(under.Point, root)), horse.Velocity ?? new double[] { 0, 0, 0 }, legLength, laden, tread.Flattened);
                double jolted = footing.Size > 0 ? Jolt(world, horse, V3.Scale(footing.Knock, share), "falls over the bodies underfoot") : 0;
                if (man.State == "out" && tread.Harm == null) continue;
                if (!Truthy(man.TrampledAt) || world.Time - man.TrampledAt.Value > 0.5 || tread.Flattened)
                {
                    man.TrampledAt = world.Time;
                    var effects = new List<string> { crawling == true ? "trodden by a hoof on his knees" : "trodden by a hoof" };
                    if (tread.Flattened) effects.Add("knocked flat");
                    if (tread.Harm != null) effects.AddRange(tread.Harm.Effects);
                    if (footing.Slipped) effects.Add("the hoof slips off him");
                    world.Events.Add(new SimEvent
                    {
                        Time = world.Time, Kind = "trampled", Fighter = man.Id, Horse = horse.Id, Attacker = rider?.Id, Speed = Math.Abs(horse.Speed), HoofSpeed = speed, Part = under.Key,
                        Impulse = tread.Impulse, Crawling = crawling, Fell = tread.Flattened ? true : (bool?)null, Harmed = tread.Harm != null, HorseJolt = jolted, Effects = effects,
                    });
                }
            }
        }

        /// <summary>
        /// :2159 startleHorses: a gun gone off at `at` (a world point; `loud` × a hand gun's report): the horses near it (not the shooter's own) are
        /// checked to a canter for up to `seconds` s, the nearer the longer (stepHorse). Deterministic: no draw.
        /// </summary>
        public static void StartleHorses(World world, double[] at, double loud = 1, Fighter shooter = null)
        {
            CfgWorldMountGunfire spec = Cfg(world).Mount.Gunfire;
            double near = spec.Near * loud;
            List<Horse> horses = world.Horses;
            for (int i = 0; horses != null && i < horses.Count; i++)
            {
                Horse horse = horses[i];
                if (horse.State != "up" || (shooter != null && horse == shooter.Mount) || SpecMachine(horse)) continue;
                double distance = JsMath.Hypot(horse.At[0] - at[0], horse.At[1] - at[2]);
                if (distance >= near) continue;
                horse.StartledUntil = Js.Max(horse.StartledUntil ?? double.NegativeInfinity, world.Time + spec.Seconds * (1 - distance / near));
            }
        }

        /// <summary>
        /// :2175 hedgeBalk: the most a horse will come on at (m/s) with a hedge of the enemy's levelled points before it (WORLD.mount.hedge): a canter
        /// where they stand `dense` to the metre of front or thicker, else no limit. Looked again every `every` s (`horse.hedge`).
        /// </summary>
        private static double HedgeBalk(World world, Horse horse)
        {
            CfgWorldMountHedge spec = Cfg(world).Mount.Hedge;
            if (horse.Hedge != null && world.Time - horse.Hedge.At < spec.Every && world.Time >= horse.Hedge.At) return horse.Hedge.Speed;
            double speed = double.PositiveInfinity;
            // (Checked from a trot: a horse held to a canter by them goes on seeing them.)
            if (horse.Speed > horse.Paces.Trot)
            {
                double[] ahead = { JsMath.Cos(horse.Yaw), -JsMath.Sin(horse.Yaw) };
                var alongs = new List<double>();
                var counts = new List<double>();
                List<Fighter> fighters = world.Fighters;
                for (int i = 0; i < fighters.Count; i++)
                {
                    Fighter man = fighters[i];
                    if (man.Mount != null || man.Corner == horse.Corner || man.State != "up" || man.Panicked == true) continue;
                    Weapon weapon = man.Weapon;
                    if (weapon == null || !weapon.Held || (weapon.Spec.Length ?? 0) < spec.Long || !((weapon.Spec.Harm?.Thrust?.Pierce ?? double.NaN) > 0)) continue;
                    double dx = man.Root[0] - horse.At[0];
                    double dz = man.Root[1] - horse.At[1];
                    double along = dx * ahead[0] + dz * ahead[1];
                    if (along <= 0 || along > spec.Look || Math.Abs(dx * -ahead[1] + dz * ahead[0]) > spec.Width) continue;
                    // Levelled at it: he faces the horse. (A point set for horse counts `braced` points.)
                    double toHorse = JsMath.Atan2(dz, -dx);
                    double facing = JsMath.Atan2(JsMath.Sin(toHorse - man.Yaw), JsMath.Cos(toHorse - man.Yaw));
                    if (Math.Abs(facing) <= spec.Facing)
                    {
                        alongs.Add(along);
                        counts.Add(man.Brace != null && man.Brace.Set ? spec.Braced : 1);
                    }
                }
                // The hedge's front: the points within `depth` of the nearest.
                double nearest = double.PositiveInfinity;
                for (int i = 0; i < alongs.Count; i++) nearest = Js.Min(nearest, alongs[i]);
                double front = 0;
                for (int i = 0; i < alongs.Count; i++) front = front + (alongs[i] <= nearest + spec.Depth ? counts[i] : 0);
                if (front / (2 * spec.Width) >= spec.Dense) speed = horse.Paces.Canter;
            }
            horse.Hedge = new Hedge { At = world.Time, Speed = speed };
            return speed;
        }

        /// <summary>
        /// :2211 friendlyAvoid: how a horse answers the horses of its own side about to cross its way (WORLD.mount.avoid): `{ at, turn, speed }`
        /// (`horse.avoid`): one that will come within `clear` m inside the look ahead is swerved from, one in the path ahead followed at its pace.
        /// Looked again every `every` s.
        /// </summary>
        private static Avoid FriendlyAvoid(World world, Horse horse)
        {
            CfgWorld cfg = Cfg(world);
            CfgWorldMountAvoid spec = cfg.Mount.Avoid;
            // The miss swerved from at a horse's room (SPACING.horse).
            double clear = spec.Clear * world.Tables.Config.Spacing.Horse;
            if (horse.Avoid != null && world.Time - horse.Avoid.At < spec.Every && world.Time >= horse.Avoid.At) return horse.Avoid;
            double[] way = { JsMath.Cos(horse.Yaw), -JsMath.Sin(horse.Yaw) };
            double[] mine = { way[0] * horse.Speed, way[1] * horse.Speed };
            double look = Js.Max(spec.Nearest, Math.Abs(horse.Speed) * spec.Ahead);
            double turn = 0;
            double speed = double.PositiveInfinity;
            List<Horse> horses = world.Horses;
            // (Bolted, it knows no side, and sees less far for its terror: it swerves from any horse, standing or down, and from any man.)
            bool bolting = Bolting(world, horse);
            if (bolting)
            {
                look *= Temper.Terror;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.Mount != null || man.Dormant == true || man.Hidden == true) continue;
                    double rx = man.X[P.Pelvis * 3] - horse.At[0], rz = man.X[P.Pelvis * 3 + 2] - horse.At[1];
                    if (JsMath.Hypot(rx, rz) > look + Temper.Man) continue;
                    double cx = man.RootVelocity[0] - mine[0], cz = man.RootVelocity[1] - mine[1], squared = cx * cx + cz * cz;
                    double meets = squared > 1e-6 ? Js.Max(0, -(rx * cx + rz * cz) / squared) : 0;
                    double off = JsMath.Hypot(rx + cx * meets, rz + cz * meets);
                    if (meets > spec.Ahead || off >= Temper.Man) continue;
                    turn += (way[0] * rz - way[1] * rx > 0 ? 1 : -1) * spec.Swerve * (1 - off / Temper.Man) * (1 - meets / spec.Ahead);
                }
            }
            for (int i = 0; i < horses.Count; i++)
            {
                Horse other = horses[i];
                if (other == horse || !bolting && (other.Corner != horse.Corner || other.State != "up")) continue;
                double[] rel = { other.At[0] - horse.At[0], other.At[1] - horse.At[1] };
                double distance = JsMath.Hypot(rel[0], rel[1]);
                if (distance > look + clear) continue;
                double[] theirs = { JsMath.Cos(other.Yaw) * other.Speed, -JsMath.Sin(other.Yaw) * other.Speed };
                double[] closing = { theirs[0] - mine[0], theirs[1] - mine[1] };
                double closingSquared = closing[0] * closing[0] + closing[1] * closing[1];
                double when = closingSquared > 1e-6 ? Js.Max(0, -(rel[0] * closing[0] + rel[1] * closing[1]) / closingSquared) : 0;
                if (when > spec.Ahead) continue;
                double miss = JsMath.Hypot(rel[0] + closing[0] * when, rel[1] + closing[1] * when);
                if (miss >= clear) continue;
                // The harder the nearer the miss and the sooner it comes; away from the side he is on (+: to the left, as yaw turns).
                double urgency = (1 - miss / clear) * (1 - when / spec.Ahead);
                double side = way[0] * rel[1] - way[1] * rel[0];
                turn += (side > 0 ? 1 : -1) * spec.Swerve * urgency;
                // In the path ahead: no faster than him. (The width of the path is `spec.clear` itself, not the scaled `clear`: as the source has it.)
                double along = way[0] * rel[0] + way[1] * rel[1];
                if (along > 0 && Math.Abs(side) < spec.Clear)
                    speed = Js.Min(speed, Js.Max(0, other.Speed * (way[0] * JsMath.Cos(other.Yaw) - way[1] * JsMath.Sin(other.Yaw))) + spec.Gain);
            }
            horse.Avoid = new Avoid { At = world.Time, Turn = Js.Max(-spec.Swerve, Js.Min(spec.Swerve, turn)), Speed = speed };
            return horse.Avoid;
        }

        /// <summary>
        /// :2254 horsesMeet: two horses meeting: where their barrels, necks and heads overlap they are eased apart (the lighter further) and, if closing,
        /// exchange momentum by their laden masses (each jolted by its share) and are hurt by the crash's energy through their barding; two of one
        /// side closing slower than `crash.alliedFrom` only yield to one another.
        /// </summary>
        private static void HorsesMeet(World world, Horse first, Horse second)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            if (JsMath.Hypot(first.At[0] - second.At[0], first.At[1] - second.At[1]) > 1.6 * (first.Withers + second.Withers)) return;
            Capsule deepestOne = null, deepestTwo = null;
            double deepestGap = 0;
            double[] deepestOffset = null, deepestAt = null;
            for (int i = 0; i < first.Capsules.Count; i++)
            {
                Capsule one = first.Capsules[i];
                if (one.Part == "legs") continue;
                for (int k = 0; k < second.Capsules.Count; k++)
                {
                    Capsule two = second.Capsules[k];
                    if (two.Part == "legs") continue;
                    Closest closest = Contacts.ClosestBetween(one.A, one.B, two.A, two.B);
                    double[] offset = V3.Sub(closest.OnFirst, closest.OnSecond);
                    double gap = V3.Length(offset) - one.Radius - two.Radius;
                    if (gap >= 0 || (deepestOne != null && gap >= deepestGap)) continue;
                    deepestOne = one;
                    deepestTwo = two;
                    deepestGap = gap;
                    deepestOffset = offset;
                    deepestAt = V3.Lerp(closest.OnFirst, closest.OnSecond, 0.5);
                }
            }
            if (deepestOne == null) return;
            double[] flat = { -deepestOffset[0], 0, -deepestOffset[2] };
            // From the first to the second.
            double[] normal = V3.Length(flat) > 1e-6 ? V3.Normalize(flat) : V3.Normalize(new[] { second.At[0] - first.At[0], 0, second.At[1] - first.At[1] });
            double a = LadenMass(world, first);
            double b = LadenMass(world, second);
            double depth = -deepestGap;
            first.At[0] -= normal[0] * depth * (b / (a + b));
            first.At[1] -= normal[2] * depth * (b / (a + b));
            second.At[0] += normal[0] * depth * (a / (a + b));
            second.At[1] += normal[2] * depth * (a / (a + b));
            double closing = V3.Dot(V3.Sub(HorseVelocityAt(first, deepestAt), HorseVelocityAt(second, deepestAt)), normal);
            if (closing <= 0.1) return;
            // Horses of one side brushing or crowding each other: eased apart and their paces evened out, as two bodies that yield.
            if (first.Corner == second.Corner && closing < cfg.Mount.Crash.AlliedFrom)
            {
                double push = (a * b) / (a + b) * closing;
                first.Shove[0] -= (normal[0] * push) / a;
                first.Shove[1] -= (normal[2] * push) / a;
                second.Shove[0] += (normal[0] * push) / b;
                second.Shove[1] += (normal[2] * push) / b;
                return;
            }
            double impulse = Contacts.CrashOf(t.Config, a, b, closing).Impulse;
            double sizeFirst = Jolt(world, first, V3.Scale(normal, -impulse / a));
            double sizeSecond = Jolt(world, second, V3.Scale(normal, impulse / b));
            // The crash of the parts that met: blunt harm to each, through its barding.
            if (!Meeting(world, "horses" + Js.NumberToString(Js.Min(first.Id, second.Id)) + ":" + Js.NumberToString(Js.Max(first.Id, second.Id)))) return;
            Crash met = Contacts.CrashBetween(t.Config, HorseParty(world, first, deepestOne), HorseParty(world, second, deepestTwo), normal, closing);
            for (int which = 0; which < 2; which++)
            {
                Horse horse = which == 0 ? first : second;
                Capsule capsule = which == 0 ? deepestOne : deepestTwo;
                double size = which == 0 ? sizeFirst : sizeSecond;
                Horse other = which == 0 ? second : first;
                double hard = Contacts.CrashHardness(t.Config, JsObj.At(JsObj.At(t.Horses.Barding, other.Barding).Parts, other == first ? deepestOne.Part : deepestTwo.Part).Blunt);
                double blunt = HorseCrashHarm(world, horse, capsule, met.Energy, hard);
                var crash = new SimEvent
                {
                    Time = world.Time, Kind = "horseCrash", Horse = horse.Id, Rider = horse.Rider, Other = other.Id, Speed = closing, Impulse = impulse, Energy = blunt, Dv = size,
                    Target = JsValue.Of(capsule.Key), Effects = new List<string> { "horses collide at " + Js.ToFixed(closing, 1) + " m/s" },
                };
                // (mounted.js:2298's literal, its keys in its order, `rider: horse.rider ?? undefined`; the keys harmHorse adds log themselves.)
                crash.JsKeysFrom("time", "kind", "horse", "rider", "other", "speed", "impulse", "energy", "dv", "target", "effects");
                if (crash.Rider == null) crash.JsSetUndefined("rider");
                HarmHorse(world, horse, capsule, blunt, 0, 0, crash);
                world.Events.Add(crash);
            }
        }
    }
}
