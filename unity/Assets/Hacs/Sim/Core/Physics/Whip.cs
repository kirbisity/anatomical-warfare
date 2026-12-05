// src/physics/whip.js (slice C7.5c): the whip's thong (WHIP), a rope of links hung from the end of the handle, stepped with the bodies
// (Verlet, links of fixed length, drag, the floor); its tip striking a man lashes him. stepWhips is the substep's `whips` phase
// (physics.js:5164). weapon.rope `{ x, prev, mass, inverse (Float64Array), linkLength, count, lashed (Map id → time), stroke, strokeLanded }`
// and fighter.pain `{ t, key }` are records the census left untyped (JsValue, ShotJs): a rope the codec loaded holds its typed arrays as
// double[] and its Map as OrderedMap<JsValue, JsValue>, as makeRope makes them here.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    public static class Whip
    {
        private static double[] Floats(JsValue rope, string key) => (double[])Get(rope, key).Object;

        private static OrderedMap<JsValue, JsValue> Lashed(JsValue rope) => (OrderedMap<JsValue, JsValue>)Get(rope, "lashed").Object;

        /// <summary>A thong hung from the handle's end, straight down off it, at rest.</summary>
        private static JsValue MakeRope(Weapon weapon, WeaponRope spec)
        {
            int count = (int)(spec.Links + 1);
            double linkLength = spec.Length / spec.Links;
            var x = new double[count * 3];
            // Each link's mass falls from the handle to `taper` of it at the tip; a particle carries half of each link beside it.
            int links = (int)spec.Links;
            var linkMass = new double[links];
            for (int index = 0; index < links; index += 1) linkMass[index] = 1 - (1 - spec.Taper) * (index / Js.Max(1, spec.Links - 1));
            double total = 0;
            for (int index = 0; index < links; index += 1) total = total + linkMass[index];
            var mass = new double[count];
            for (int index = 0; index < links; index += 1)
            {
                double kg = (linkMass[index] / total) * spec.MassKg;
                mass[index] += kg / 2;
                mass[index + 1] += kg / 2;
            }
            var inverse = new double[count];
            for (int index = 0; index < count; index += 1) inverse[index] = index == 0 ? 0 : 1 / mass[index];
            for (int index = 0; index < count; index += 1)
            {
                double[] at = V3.Add(weapon.Tip, V3.Add(V3.Scale(weapon.Dir, Js.Min(index, 2) * linkLength), new[] { 0, -Js.Max(0, index - 2) * linkLength, 0 }));
                x[index * 3] = at[0];
                x[index * 3 + 1] = at[1];
                x[index * 3 + 2] = at[2];
            }
            var prev = (double[])x.Clone();
            return NewRecord(("x", JsValue.OfObject(x)), ("prev", JsValue.OfObject(prev)), ("mass", JsValue.OfObject(mass)), ("inverse", JsValue.OfObject(inverse)),
                ("linkLength", JsValue.Of(linkLength)), ("count", JsValue.Of(count)), ("lashed", JsValue.OfObject(new OrderedMap<JsValue, JsValue>())));
        }

        /// <summary>Step every whip's thong `h` s: the root on the handle's end, the rest free (physics.js:5164, the substep's `whips` phase).</summary>
        public static void StepWhips(World world, double h)
        {
            Tables t = world.Tables;
            for (int f = 0; f < world.Fighters.Count; f += 1)
            {
                Fighter fighter = world.Fighters[f];
                Weapon weapon = fighter.Weapon;
                if (weapon == null || !weapon.Held || weapon.Spec.Rope == null) continue;
                WeaponRope spec = weapon.Spec.Rope;
                if (weapon.Rope.IsNullish) weapon.Rope = MakeRope(weapon, spec);
                JsValue rope = weapon.Rope;
                double[] x = Floats(rope, "x");
                double[] prev = Floats(rope, "prev");
                double[] inverse = Floats(rope, "inverse");
                double linkLength = Num(rope, "linkLength");
                int count = (int)Num(rope, "count");
                double keep = JsMath.Exp(-spec.Drag * h);
                for (int index = 1; index < count; index += 1)
                {
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        int at = index * 3 + axis;
                        double moving = (x[at] - prev[at]) * keep;
                        prev[at] = x[at];
                        x[at] += moving - (axis == 1 ? t.Config.World.Gravity * h * h : 0);
                    }
                }
                prev[0] = x[0];
                prev[1] = x[1];
                prev[2] = x[2];
                x[0] = weapon.Tip[0];
                x[1] = weapon.Tip[1];
                x[2] = weapon.Tip[2];
                // The stroke laid on its man: the tip driven at him, and held there while the thong comes after it.
                bool homed = HomeTip(world, fighter, rope, spec, h);
                for (int pass = 0; pass < spec.Passes; pass += 1)
                {
                    for (int index = 0; index < count - 1; index += 1)
                    {
                        int a = index * 3;
                        int b = a + 3;
                        double dx = x[b] - x[a];
                        double dy = x[b + 1] - x[a + 1];
                        double dz = x[b + 2] - x[a + 2];
                        double length = Js.Or(JsMath.Sqrt(dx * dx + dy * dy + dz * dz), 1e-9);
                        double wa = inverse[index];
                        double wb = homed && index + 1 == count - 1 ? 0 : inverse[index + 1];
                        double share = (length - linkLength) / length / (wa + wb);
                        x[a] += dx * share * wa; x[a + 1] += dy * share * wa; x[a + 2] += dz * share * wa;
                        x[b] -= dx * share * wb; x[b + 1] -= dy * share * wb; x[b + 2] -= dz * share * wb;
                    }
                }
                for (int index = 1; index < count; index += 1)
                {
                    int at = index * 3;
                    if (x[at + 1] < 0.01)
                    {
                        x[at + 1] = 0.01;
                        prev[at] += (x[at] - prev[at]) * 0.6;
                        prev[at + 2] += (x[at + 2] - prev[at + 2]) * 0.6;
                    }
                }
                Lash(world, fighter, rope, spec, h);
            }
        }

        /// <summary>
        /// The man a whip stroke is thrown at, while its tip is still to land on him: the stroke under way (`laid`: the tip being laid on him, from
        /// `WHIP.home.from` s before the arm's drive ends), its man an enemy on his feet, not yet lashed by it.
        /// </summary>
        private static Fighter StrokeMan(World world, Fighter fighter, JsValue rope, bool laid = true)
        {
            Punch punch = fighter.Punch;
            // (`punch.target === null`: the census holds a number there always, and a punch with a null target does not load: ShotCensusTests.
            // When E3 makes Punch.Target nullable, the test goes here.)
            if (punch == null || punch.Spec.Path != "blade" || ShotPending.BladeFor(fighter, punch.Spec) != fighter.Weapon) return null;
            if (Get(rope, "stroke").Object != punch)
            {
                Set(rope, "stroke", JsValue.OfObject(punch));
                Set(rope, "strokeLanded", JsValue.False);
            }
            Fighter man = FighterAt(world, punch.Target);
            if (Truthy(Get(rope, "strokeLanded")) || man == null || man.State == "out" || man.Corner == fighter.Corner) return null;
            if ((laid && punch.T < U(punch.Spec.ExtendUntil) - world.Tables.Weapons.Whip.Home.From) || punch.T > U(punch.Spec.Duration)) return null;
            return man;
        }

        /// <summary>
        /// A stroke at a man: its tip goes at the place it is thrown at on him, at the crack's speed or its own if faster, as far as the thong reaches
        /// from the handle. True while it is so driven (the tip then leads: the rest of the thong follows it).
        /// </summary>
        private static bool HomeTip(World world, Fighter fighter, JsValue rope, WeaponRope spec, double h)
        {
            WeaponRopeHome home = world.Tables.Weapons.Whip.Home;
            Fighter man = StrokeMan(world, fighter, rope);
            if (man == null) return false;
            double[] x = Floats(rope, "x");
            double[] prev = Floats(rope, "prev");
            int count = (int)Num(rope, "count");
            int at = (count - 1) * 3;
            double[] from = { prev[at], prev[at + 1], prev[at + 2] };
            double[] root = fighter.Weapon.Tip;
            // Where it is laid: the stroke's own mark on him, as far out as the thong reaches.
            double[] mark = ShotPending.AimPoint(man, fighter.Punch.Zone);
            double[] @out = V3.Sub(mark, root);
            double most = spec.Length * home.Taut;
            if (V3.Length(@out) > most) mark = V3.Add(root, V3.Scale(V3.Normalize(@out), most));
            double[] toward = V3.Sub(mark, from);
            double gap = V3.Length(toward);
            double speed = Js.Max(V3.Length(V3.Sub(new[] { x[at], x[at + 1], x[at + 2] }, from)) / h, home.Crack);
            // (Arriving: put on the mark, a touch through it, so its last stretch meets him.)
            double step = Js.Min(speed * h, gap + home.Through);
            double[] put = V3.Add(from, V3.Scale(V3.Normalize(toward), step));
            x[at] = put[0];
            x[at + 1] = put[1];
            x[at + 2] = put[2];
            return true;
        }

        /// <summary>
        /// His footwork through a whip stroke at a man drawing out of the thong's reach (null when he need not step): a step in after him, as much as
        /// the tip would fall short of his mark at the crack (`WHIP.home.step`).
        /// </summary>
        public static double? WhipDrive(World world, Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            Punch punch = fighter.Punch;
            if (weapon == null || !weapon.Held || weapon.Spec.Rope == null || !Truthy(weapon.Rope) || punch == null || punch.T < U(punch.Spec.Windup)) return null;
            Fighter man = StrokeMan(world, fighter, weapon.Rope, false);
            if (man == null) return null;
            WeaponRopeHome home = world.Tables.Weapons.Whip.Home;
            WeaponRopeHomeStep step = home.Step;
            // How far he will be by the crack (`ahead` s after the drive), drawing off at the speed he goes from this man.
            double[] @out = V3.Sub(ShotPending.AimPoint(man, punch.Zone), weapon.Tip);
            double[] along = { @out[0], @out[2] };
            double flat = Js.Or(JsMath.Hypot(along[0], along[1]), 1);
            double drawing = ((man.RootVelocity[0] - fighter.RootVelocity[0]) * along[0] + (man.RootVelocity[1] - fighter.RootVelocity[1]) * along[1]) / flat;
            double crackIn = Js.Max(0, U(punch.Spec.ExtendUntil) - punch.T) + step.Ahead;
            double @short = V3.Length(@out) + Js.Max(0, drawing) * crackIn - weapon.Spec.Rope.Length * home.Taut * step.Margin;
            return @short > 0 ? Js.Min(step.Most, step.Gain * @short) : (double?)null;
        }

        /// <summary>The tip's last links, moving fast enough, into a man of the other side (or his shield).</summary>
        private static void Lash(World world, Fighter fighter, JsValue rope, WeaponRope spec, double h)
        {
            double[] x = Floats(rope, "x");
            double[] prev = Floats(rope, "prev");
            double[] mass = Floats(rope, "mass");
            int count = (int)Num(rope, "count");
            OrderedMap<JsValue, JsValue> lashed = Lashed(rope);
            double reach = U(fighter.Weapon.Spec.Reach) + 1.5;
            double[] hips = ShotPending.Point(fighter.X, P.Pelvis);
            for (int index = count - (int)spec.TipLinks; index < count; index += 1)
            {
                int at = index * 3;
                double[] to = { x[at], x[at + 1], x[at + 2] };
                double[] from = { prev[at], prev[at + 1], prev[at + 2] };
                double speed = V3.Length(V3.Sub(to, from)) / h;
                if (speed < spec.LashFrom) continue;
                for (int o = 0; o < world.Fighters.Count; o += 1)
                {
                    Fighter other = world.Fighters[o];
                    if (other.Corner == fighter.Corner || other.State == "out") continue;
                    if (JsMath.Hypot(other.X[P.Pelvis * 3] - hips[0], other.X[P.Pelvis * 3 + 2] - hips[2]) > reach) continue;
                    // One lash to a man each stroke.
                    JsValue was = lashed.TryGetValue(JsValue.Of(other.Id), out JsValue held) ? held : JsValue.Undefined;
                    if (world.Time - (was.Kind == JsKind.Number ? was.Number : double.NegativeInfinity) < 0.4) continue;
                    if (other.Shield != null)
                    {
                        ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, other);
                        // (Swept: the tip's whole path this substep, through the board's face or ending on it.)
                        double before = V3.Dot(V3.Sub(from, disc.Centre), disc.Normal);
                        double after = V3.Dot(V3.Sub(to, disc.Centre), disc.Normal);
                        double[] crossing = System.Math.Abs(after) < 0.05 ? to : before * after < 0 ? V3.Lerp(from, to, before / (before - after)) : null;
                        if (crossing != null && V3.Length(V3.Sub(crossing, disc.Centre)) < U(disc.Radius))
                        {
                            lashed[JsValue.Of(other.Id)] = JsValue.Of(world.Time);
                            Set(rope, "strokeLanded", JsValue.True);
                            double tipKg = 0;
                            for (int link = count - (int)spec.TipLinks; link < count; link += 1) tipKg += mass[link];
                            // The thong's momentum into the board: the shield arm gives a little to it (lashHit's push, onto the arm that holds it).
                            double transferred = tipKg * speed * spec.Impact;
                            world.PendingImpulses.Add(new Impulse { Fighter = other, Shares = new List<double[]> { new double[] { P.LHand, 1 }, new double[] { P.LElbow, 0.6 } }, Direction = V3.Normalize(V3.Sub(to, from)), ImpulseValue = transferred });
                            world.Events.Add(new SimEvent
                            {
                                Time = world.Time, Kind = "blocked", Attacker = fighter.Id, Defender = other.Id, Weapon = "whip", Target = JsValue.Of("shield"), Speed = speed, Impulse = tipKg * speed,
                                Transferred = transferred, Force = 0, HeadDeltaV = 0, Point = to, Normal = disc.Normal, Effects = new List<string> { "the lash on the shield" },
                            });
                            // Heard: the tip cracking on the shield's face.
                            if (CensusGap.Ear(world)) ShotPending.SoundHit(world, other, fighter, "shield", to, "energy", 0.5 * tipKg * speed * speed, "impulse", tipKg * speed, "striker", "lash", "covering", ShotPending.ShieldCovering(other.Shield));
                            continue;
                        }
                    }
                    List<CapsuleCacheList> parts = Capsules.Of(world.Tables, other);
                    for (int c = 0; c < parts.Count; c += 1)
                    {
                        CapsuleCacheList capsule = parts[c];
                        double[][] ends = Capsules.CapsuleEnds(other, capsule);
                        Closest meet = Contacts.ClosestBetween(from, to, ends[0], ends[1]);
                        if (V3.Length(V3.Sub(meet.OnFirst, meet.OnSecond)) > capsule.Radius + 0.01) continue;
                        lashed[JsValue.Of(other.Id)] = JsValue.Of(world.Time);
                        Set(rope, "strokeLanded", JsValue.True);
                        // What strikes: the tip's last links.
                        double tipKg = 0;
                        for (int link = count - (int)spec.TipLinks; link < count; link += 1) tipKg += mass[link];
                        LashHit(world, fighter, other, capsule.Key, tipKg, speed, meet.OnSecond, V3.Normalize(V3.Sub(to, from)));
                        break;
                    }
                }
            }
        }

        /// <summary>A lash lands: its energy, less what is worn there, a shallow cut and the sting; enough of it, and he goes to his knees.</summary>
        private static void LashHit(World world, Fighter attacker, Fighter defender, string key, double tipKg, double speed, double[] at, double[] dir)
        {
            Tables t = world.Tables;
            WeaponRope spec = t.Weapons.Whip;
            double energy = 0.5 * tipKg * speed * speed;
            PartGuard protection = ShotPending.ProtectionAt(defender.Body.Gear, key);
            double through = energy * (1 - (protection.Cut ?? 0)) * (1 - 0.5 * (protection.Blunt ?? 0));
            var @event = new SimEvent
            {
                Time = world.Time, Kind = "landed", Attacker = attacker.Id, Defender = defender.Id, Weapon = "whip", Mode = "swing", Punch = "lash", Target = JsValue.Of(key), Speed = speed,
                Impulse = tipKg * speed, Force = 0, HeadDeltaV = 0, Harm = 0, Cut = through, Energy = energy, Point = at, Normal = V3.Scale(dir, -1), Effects = new List<string>(),
            };
            // Heard: the thong's tip cracking on him, and the sting of it.
            if (CensusGap.Ear(world))
            {
                ShotPending.SoundHit(world, defender, attacker, key, at, "energy", energy, "impulse", tipKg * speed, "striker", "lash");
                if (through >= 0.5 && defender.State != "out") ShotPending.SoundVoice(world, defender, "struck", Js.Min(1, through / spec.PainSure), "striker", "lash");
            }
            // The thong's momentum into the part it struck, whatever he wears: the part flinches from it, and his body takes a short shove, the less
            // the heavier he is; braced in a shell (`braced` per unit of poise over 1, m/s) he takes none of that, only the flinch.
            CapsuleCacheList capsule = null;
            List<CapsuleCacheList> parts = Capsules.Of(world.Tables, defender);
            for (int c = 0; c < parts.Count; c += 1) if (parts[c].Key == key) { capsule = parts[c]; break; }
            double poise = Contacts.PoiseOf(world.Tables.Config, defender);
            @event.Transferred = tipKg * speed * spec.Impact;
            if (capsule != null)
                world.PendingImpulses.Add(new Impulse
                {
                    Fighter = defender, Shares = new List<double[]> { new[] { capsule.A, 0.5 }, new[] { capsule.B, 0.5 } }, Direction = dir, ImpulseValue = @event.Transferred.Value,
                    MassShare = t.Config.World.Balance.StrikeMassShare * poise, Braced = spec.Braced * (poise - 1),
                });
            if (through < 0.5)
            {
                @event.Effects.Add("the lash turned by what he wears");
                world.Events.Add(@event);
                return;
            }
            @event.Effects.Add(through > spec.PainSure * 0.6 ? "a hard lash" : "lashed");
            ShotPending.Wound(defender, "cut", through * spec.CutShare, key, attacker);
            ShotPending.AddDamage(defender, key, through / 40, false);
            world.Events.Add(@event);
            // The pain: likelier to put him on his knees the harder it was; short of that, he reels from it.
            double chance = Js.Max(0, Js.Min(0.9, (through - spec.PainFrom) / (spec.PainSure - spec.PainFrom)));
            if (defender.State == "up" && !Truthy(defender.Pain) && world.Rng.Next() < chance) StartPain(world, defender, key);
            else if (through > spec.PainFrom * spec.StaggerFrom) Knocks.Stagger(world, defender, spec.StaggerSeverity + spec.StaggerPerPain * (through / spec.PainFrom), @event, true);
        }

        /// <summary>Down on his knees with the pain, a hand to where it struck; he will get up (WHIP.kneelSeconds, riseSeconds).</summary>
        public static void StartPain(World world, Fighter fighter, string key)
        {
            fighter.Pain = NewRecord(("t", JsValue.Of(0)), ("key", JsValue.Of(key)));
            fighter.Punch = null;
            fighter.Defence = null;
            fighter.Rush = null;
            fighter.Running = false;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "pain", Fighter = fighter.Id, Effects = new List<string> { "goes to his knees with the pain" } });
        }

        /// <summary>How far down on his knees he is (0..1): down quickly, up again after a while; 0 once he is up.</summary>
        public static double PainShare(Tables t, Fighter fighter)
        {
            JsValue pain = fighter.Pain;
            if (!Truthy(pain)) return 0;
            WeaponRope spec = t.Weapons.Whip;
            double time = Num(pain, "t");
            if (time < spec.KneelSeconds) return Js.Min(1, time / 0.25);
            return Js.Max(0, 1 - (time - spec.KneelSeconds) / spec.RiseSeconds);
        }
    }
}
