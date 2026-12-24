// src/physics/grappling.js (slice C7.5a): the clinch (hands held to the neck, driven, thrown from the hold), holding a man down on the
// floor, and the shot at the legs. Three substep phases are this module's (physics.js:5156-5158, Stepping's Clinches, Shoots and Pins):
// holdClinch, shootStep, holdPin. Functions that take no world in the source take the Tables first (ENGINE-DESIGN 1.2). Calls into
// other slices' code: DownUpPlaceholders. Keys the census never saw (needs/c7-5a.md): `clinch.biteAt` (:133), `rush.shoot`
// (physics.js:3283), `world.ear`: read as undefined, a write throws. (`clinch.art`, weaponarts.js:298, is the census' since B1b-2.)
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.DownUpPlaceholders;

namespace Hacs.Sim.Physics
{
    /// <summary>clinchGrip's result (grappling.js:107): the particle a clinch's hands take hold of, and how far below it they pull.</summary>
    public sealed class ClinchHold
    {
        public int Index;
        public double Drop;
    }

    /// <summary>biteOf's result (grappling.js:126): `{ ...STYLES[style].bite, ...body.inputs.build.bite }`.</summary>
    public sealed class BiteSpec
    {
        public double? First;
        public double? Every;
        public double? PierceShare;
        public double? Slash;
        public bool? Low;
        public double ForceN;
        public double Depth;
    }

    /// <summary>shoulderThrowOf's result (grappling.js:341-343).</summary>
    public sealed class ShoulderThrowOutcome
    {
        public bool Lifts;
        public double Spare;
        public double Energy;
        public double Speed;
    }

    public static class Grappling
    {
        // grappling.js:140-141 BITTEN, BITTEN_LOW: what a bite can take (a capsule's key and the particle it is bitten at).
        // (Functions, not static arrays: a static array would be mutable state.)
        private static string BittenKey(int part)
        {
            switch (part)
            {
                case 0: return "trunk";
                case 1: return "lUpperArm";
                case 2: return "rUpperArm";
                case 3: return "lThigh";
                case 4: return "rThigh";
                case 5: return "lShank";
                case 6: return "rShank";
                case 7: return "lForearm";
                default: return "rForearm";
            }
        }

        private static int BittenAt(int part)
        {
            switch (part)
            {
                case 0: return P.Neck;
                case 1: return P.LShoulder;
                case 2: return P.RShoulder;
                case 3: return P.LKnee;
                case 4: return P.RKnee;
                case 5: return P.LFoot;
                case 6: return P.RFoot;
                case 7: return P.LHand;
                default: return P.RHand;
            }
        }

        private const int BittenCount = 3;
        private const int BittenLowCount = 9;

        private static StyleSpec StyleOf(Tables t, Fighter fighter) =>
            fighter.Style != null && t.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec style) ? style : null;

        /// <summary>grappling.js:14 grapplingOf: his trained grappling: his style's `grappling` (`untaught` where it says nothing) as his skill makes it.</summary>
        public static double GrapplingOf(Tables t, Fighter fighter)
        {
            double taught = StyleOf(t, fighter)?.Grappling ?? t.Config.World.Grappling.Untaught;
            return taught * (0.5 + (fighter.Body.Skill ?? 0.5));
        }

        /// <summary>grappling.js:20 grappleOver: how far one man's grappling passes another's (negative: falls short of it).</summary>
        public static double GrappleOver(Tables t, Fighter fighter, Fighter other) => GrapplingOf(t, fighter) - GrapplingOf(t, other);

        /// <summary>grappling.js:25 grappleEdge: the leverage of one man's hold on another for their grappling: 1 when even.</summary>
        public static double GrappleEdge(Tables t, Fighter fighter, Fighter other)
        {
            CfgWorldGrappling spec = t.Config.World.Grappling;
            return Js.Max(spec.Least, Js.Min(spec.Most, 1 + spec.Leverage * GrappleOver(t, fighter, other)));
        }

        /// <summary>`locked?.[side]` (true, or undefined: a hand not yet locked).</summary>
        private static bool Locked(OrderedMap<string, bool> locked, string side) => locked != null && locked.TryGetValue(side, out bool held) && held;

        /// <summary>`(fighter.clinch.hands ?? ['l', 'r'])[h]`.</summary>
        private static string HandAt(List<string> hands, int h) => hands != null ? hands[h] : h == 0 ? "l" : "r";

        /// <summary>
        /// grappling.js:35 holdClinch (the Clinches phase, physics.js:5156): each hand is held to the back of the opponent's neck by a
        /// constraint shared by inverse mass; a grip pulled too far open lets go.
        /// </summary>
        public static void HoldClinch(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            CfgWorldClinch clinchSpec = t.Config.World.Clinch;
            Fighter target = world.Fighters[(int)fighter.Clinch.Target];
            StyleSpec style = StyleOf(t, fighter);
            // A weapon art taken from the hold (`clinch.art`, weaponarts.js): once his hands have hold of him, the throw it was taken for
            // (judo's over the shoulder, else over the hip) or the blow (`then`: the dagger's point put in while the free hand holds him).
            var art = fighter.Clinch.Art;
            if (art != null && target.State == "up" && AllLocked(fighter.Clinch))
            {
                fighter.Clinch.Art = null;
                fighter.Clinch.JsSet("art");
                if (art.Throw)
                {
                    if (style?.ShoulderThrow != null) ShoulderThrow(world, fighter, target);
                    else ThrowFromHold(world, fighter, target);
                    return;
                }
                if (art.Then != null) ThrowPunch(world, fighter, art.Then, art.Zone ?? t.Moves.All[art.Then].Zones[0]);
            }
            // Holding him, a body with the jaws for it bites (biteOf).
            if (AnyLocked(fighter.Clinch.Locked)) BiteWhileHolding(world, fighter, target, fighter.Clinch);
            // Holding him by the collar and the sleeve, a judoka turns in for the throw over his shoulder (`shoulderThrow`).
            StyleShoulderThrow shoulder = style?.ShoulderThrow;
            if (shoulder != null && Locked(fighter.Clinch.Locked, "l") && Locked(fighter.Clinch.Locked, "r") && fighter.Clinch.T > (shoulder.After ?? double.NaN)
                && target.State == "up" && target.Mount == null
                && world.Rng.Next() < (shoulder.Rate ?? double.NaN) * (world.LastDt / t.Config.World.Substeps))
            {
                ShoulderThrow(world, fighter, target);
                return;
            }
            if (JsTruth.Of(style?.ClinchDrive) && Locked(fighter.Clinch.Locked, "l") && Locked(fighter.Clinch.Locked, "r"))
            {
                DriveClinch(world, fighter, target);
                // Held long enough, a throw (sumo's: `throws`).
                StyleThrows throws = style.Throws;
                if (throws != null && fighter.Clinch.T > (throws.After ?? double.NaN) && target.State == "up"
                    && world.Rng.Next() < (throws.Rate ?? double.NaN) * (world.LastDt / t.Config.World.Substeps))
                {
                    ThrowFromHold(world, fighter, target);
                    return;
                }
            }
            ClinchHold held = ClinchGrip(t, fighter, target);
            List<string> hands = fighter.Clinch.Hands;
            int count = hands != null ? hands.Count : 2;
            for (int h = 0; h < count; h++)
            {
                string side = HandAt(hands, h);
                int hand = Rising.Hand(side);
                double[] neck = V3.Add(Point(target.X, held.Index), new[] { 0, -held.Drop * 0.5, 0 });
                double[] offset = V3.Sub(Point(fighter.X, hand), neck);
                double distance = V3.Length(offset);
                // The hands reach the neck under their own muscles; the grip takes hold only once they get there.
                OrderedMap<string, bool> locked = fighter.Clinch.Locked ??= new OrderedMap<string, bool>(true);
                if (!Locked(locked, side))
                {
                    if (distance < clinchSpec.LockDistance * 1.5) locked[side] = true;
                    else if (fighter.Clinch.T > clinchSpec.ReachSeconds)
                    {
                        fighter.Clinch = null;
                        fighter.JsSet("clinch");
                        return;
                    }
                    continue;
                }
                if (distance > clinchSpec.Release)
                {
                    fighter.Clinch = null;
                    fighter.JsSet("clinch");
                    return;
                }
                if (distance <= clinchSpec.LockDistance) continue;
                double[] correction = V3.Scale(offset, (distance - clinchSpec.LockDistance) / distance);
                double wHand = fighter.InvMass[hand];
                double wNeck = target.InvMass[held.Index];
                double total = wHand + wNeck;
                for (int axis = 0; axis < 3; axis++)
                {
                    fighter.X[hand * 3 + axis] -= correction[axis] * (wHand / total);
                    target.X[held.Index * 3 + axis] += correction[axis] * (wNeck / total);
                }
            }
        }

        /// <summary>`Object.values(fighter.clinch.locked ?? {}).some(Boolean)`.</summary>
        private static bool AnyLocked(OrderedMap<string, bool> locked)
        {
            if (locked == null) return false;
            foreach (KeyValuePair<string, bool> entry in locked) if (entry.Value) return true; // js-for-of: `Object.values(locked).some(Boolean)`
            return false;
        }

        /// <summary>`(fighter.clinch.hands ?? ['l', 'r']).every((side) => fighter.clinch.locked?.[side])`.</summary>
        private static bool AllLocked(Clinch clinch)
        {
            List<string> hands = clinch.Hands;
            int count = hands != null ? hands.Count : 2;
            for (int h = 0; h < count; h++)
                if (!Locked(clinch.Locked, HandAt(hands, h))) return false;
            return true;
        }

        /// <summary>
        /// grappling.js:107 clinchGrip: where a clinch's hands take hold of the man: the back of his neck, pulled down; an animal too small
        /// to reach his neck (a style's `bite.low`) takes hold of the highest part of him its hands reach and hangs on there.
        /// </summary>
        public static ClinchHold ClinchGrip(Tables t, Fighter fighter, Fighter target)
        {
            var neck = new ClinchHold { Index = P.Neck, Drop = t.Config.World.Clinch.PullDown };
            if (!JsTruth.Of(StyleOf(t, fighter)?.Bite?.Low)) return neck;
            Lengths L = fighter.Body.Lengths;
            double top = Point(fighter.X, P.LShoulder)[1] + 0.9 * (L.UpperArm + L.ForearmToFist);
            // (It hangs on where it holds; it does not drag a man's head down onto its own.)
            if (Point(target.X, P.Neck)[1] <= top) return new ClinchHold { Index = P.Neck, Drop = 0 };
            if (Point(target.X, P.Pelvis)[1] <= top) return new ClinchHold { Index = P.Pelvis, Drop = 0 };
            return new ClinchHold { Index = P.LKnee, Drop = 0 };
        }

        /// <summary>
        /// grappling.js:123 biteOf: the bite a fighter has (null: none): the jaw's force and how deep its canines go are his body's (a
        /// build's `bite`), how often and where he bites his style's.
        /// </summary>
        public static BiteSpec BiteOf(Tables t, Fighter fighter)
        {
            Hacs.Sim.Body.BodyBuildBite jaws = fighter.Body.Inputs.Build?.Bite;
            StyleBite style = StyleOf(t, fighter)?.Bite;
            if (jaws == null || style == null) return null;
            return new BiteSpec
            {
                First = style.First, Every = style.Every, PierceShare = style.PierceShare, Slash = style.Slash, Low = style.Low,
                ForceN = jaws.ForceN, Depth = jaws.Depth,
            };
        }

        /// <summary>grappling.js:130 biteWhileHolding, holding him in a pin: a bite `first` s after taking hold and then every `every` s.</summary>
        private static void BiteWhileHolding(World world, Fighter fighter, Fighter target, Pin hold)
        {
            BiteSpec spec = BiteOf(world.Tables, fighter);
            if (spec == null) return;
            hold.BiteAt ??= world.Time + (spec.First ?? double.NaN);
            if (world.Time < hold.BiteAt) return;
            hold.BiteAt = world.Time + (spec.Every ?? double.NaN);
            Bite(world, fighter, target, spec);
        }

        /// <summary>grappling.js:130 biteWhileHolding, holding him in a clinch.</summary>
        private static void BiteWhileHolding(World world, Fighter fighter, Fighter target, Clinch hold)
        {
            BiteSpec spec = BiteOf(world.Tables, fighter);
            if (spec == null) return;
            hold.BiteAt ??= world.Time + (spec.First ?? double.NaN);
            hold.JsSet("biteAt");
            if (world.Time < hold.BiteAt) return;
            hold.BiteAt = world.Time + (spec.Every ?? double.NaN);
            Bite(world, fighter, target, spec);
        }

        /// <summary>
        /// grappling.js:152 bite: the teeth close on his neck and shoulder or the nearer upper arm (low: his legs and forearms too),
        /// whichever is nearer the mouth; the jaw's work, part a puncture and part a tear, each less what his kit turns, is a wound.
        /// </summary>
        private static void Bite(World world, Fighter fighter, Fighter target, BiteSpec spec)
        {
            double[] mouth = Point(fighter.X, P.Head);
            int parts = JsTruth.Of(spec.Low) ? BittenLowCount : BittenCount;
            int best = 0;
            for (int part = 1; part < parts; part++)
                if (V3.Length(V3.Sub(Point(target.X, BittenAt(part)), mouth)) < V3.Length(V3.Sub(Point(target.X, BittenAt(best)), mouth))) best = part;
            string key = BittenKey(best);
            int at = BittenAt(best);
            double energy = spec.ForceN * spec.Depth * Js.Max(0.3, fighter.MotorScale);
            GuardOver covered = Arms.ProtectionAt(world.Tables, target.Body.Gear, key);
            // A bite torn out (`slash`, m): the canines go in to their depth and are dragged through him as the head is wrenched back.
            double motor = Js.Max(0.3, fighter.MotorScale);
            // (Teeth through armour only past its puncture: weapons.js pointThrough.)
            bool slash = JsTruth.Of(spec.Slash);
            double biteJoules = slash ? spec.ForceN * spec.Depth * motor : energy * (spec.PierceShare ?? double.NaN);
            double pierce = biteJoules * Weapons.PointThrough(world.Tables, biteJoules, covered.Pierce, world.Rng.Next());
            double cut = (slash ? spec.ForceN * spec.Slash.Value * motor : energy * (1 - (spec.PierceShare ?? double.NaN))) * (1 - (covered.Cut ?? 0));
            // (A bite torn out of a limb is a tear in its flesh: it reaches no bone. At the neck it is the throat, as any bite there.)
            var bitten = new SimEvent
            {
                Time = world.Time, Kind = "bite", Attacker = fighter.Id, Defender = target.Id, Punch = "bite", Target = JsValue.Of(key),
                Cut = cut, Pierce = pierce, Energy = energy, Point = Point(target.X, at), Effects = new List<string>(),
            };
            if (pierce > 0.5)
            {
                Wound(world.Tables, target, "pierce", pierce, key, fighter);
                AddDamage(world.Tables, target, key, pierce / 4, false, ToBone(world.Tables, key, slash, pierce));
            }
            if (cut > 0.5)
            {
                Wound(world.Tables, target, "cut", cut, key, fighter);
                AddDamage(world.Tables, target, key, cut / 6, false, ToBone(world.Tables, key, slash, cut));
            }
            string where = key == "trunk" ? "neck" : key.Contains("Thigh") ? "thigh" : key.Contains("Shank") ? "leg" : key.Contains("Forearm") ? "hand" : "arm";
            bitten.Effects.Add(pierce + cut > 0.5 ? "bitten in the " + where : "teeth on his armour");
            world.Events.Add(bitten);
        }

        /// <summary>grappling.js:167 bite's `toBone`: the trunk's 1, a torn bite's 0, else boneShare(joules, 1).</summary>
        private static double ToBone(Tables t, string key, bool slash, double joules) => key == "trunk" ? 1 : slash ? 0 : BoneShare(t, joules, 1);

        /// <summary>grappling.js:183 pinPoints: where a pin's hands go on a lying man: his upper chest and his hips, on top of him.</summary>
        public static double[][] PinPoints(Fighter target)
        {
            double[] chest = V3.Lerp(Point(target.X, P.Pelvis), Point(target.X, P.Neck), 0.8);
            return new[]
            {
                V3.Add(chest, new[] { 0, target.Body.Segments["trunk"].SkinRadius * 0.7, 0 }),
                V3.Add(Point(target.X, P.Pelvis), new[] { 0, target.Radius[P.Pelvis], 0 }),
            };
        }

        /// <summary>grappling.js:190 startPin: kneel over the man down and take hold, if there is room for another pair of hands.</summary>
        public static bool StartPin(World world, Fighter fighter)
        {
            Fighter target = Arms.OpponentFor(world, fighter);
            if (target == null)
            {
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (other.Corner != fighter.Corner && other.State != "out")
                    {
                        target = other;
                        break;
                    }
                }
            }
            if (target == null || fighter.State != "up" || fighter.Punch != null || fighter.Pin != null) return false;
            if (target.State != "down" && target.State != "rising") return false;
            // (Port's own, 12-20: a man still on his mount is not on the floor to be held down. Only a robot dog's load, bolted to it, is ever down
            // and still mounted (mounted.js keepSeat unhorses any other); held there, his neck never comes low, so the pin's count never runs
            // (grappling.js neckLow) and every rise is beaten (physics.js :6504): the bout never ends. The source does the same: run headless, a
            // knocked-down Spot pinned on its back loops down/rising for ever and boutWinner never answers. Not pinned, his failed rises floor
            // him (failedRise) or he gets up, and the bout is judged as any other.)
            if (target.Mount != null) return false;
            // Up off his knee and standing, he is no longer a man on the floor.
            if (target.Rise?.Stage == "stand") return false;
            if (PinnedBy(world, target).Count >= world.Tables.Config.World.Pin.Pinners) return false;
            fighter.Pin = new Pin { Target = target.Id, Locked = new Sided<bool> { L = false, R = false } };
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "pinning", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string>() });
            return true;
        }

        /// <summary>grappling.js:205 pinnedBy: who has hold of this man now.</summary>
        public static List<Fighter> PinnedBy(World world, Fighter target)
        {
            var holders = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Pin != null && fighter.Pin.Target == target.Id && (fighter.Pin.Locked.L || fighter.Pin.Locked.R)) holders.Add(fighter);
            }
            return holders;
        }

        /// <summary>grappling.js:209 neckLow: his neck below `lowNeck` of its standing height.</summary>
        public static bool NeckLow(Tables t, Fighter fighter)
        {
            Lengths L = fighter.Body.Lengths;
            double standing = L.Ankle + L.Shank + L.Thigh + L.Trunk;
            return fighter.X[P.Neck * 3 + 1] < standing * t.Config.World.Pin.LowNeck;
        }

        /// <summary>
        /// grappling.js:223 holdPin (the Pins phase, physics.js:5158): the hands reach him and take hold once there; held, each pulls on
        /// its place on him as hard as the pinner's arm can and presses him into the floor with a share of the pinner's weight, the same
        /// pull and push coming back on the pinner. Pulled too far apart, it breaks.
        /// </summary>
        public static void HoldPin(World world, Fighter fighter, double h)
        {
            Tables t = world.Tables;
            Fighter target = world.Fighters[(int)fighter.Pin.Target];
            // Over him and holding him down, a body with the jaws for it bites.
            if (fighter.Pin.Locked.L || fighter.Pin.Locked.R) BiteWhileHolding(world, fighter, target, fighter.Pin);
            CfgWorldPin spec = t.Config.World.Pin;
            double[][] places = PinPoints(target);
            // (His weight and his grip put where they pin him, or not, as his grappling passes the man's: grappleEdge.)
            double edge = GrappleEdge(t, fighter, target);
            double pressEach = (edge * spec.WeightShare * fighter.Body.MassKg.Value * t.Config.World.Gravity * h) / 2;
            for (int index = 0; index < 2; index++)
            {
                string side = index == 0 ? "l" : "r";
                int held = index == 0 ? P.Neck : P.Pelvis;
                int hand = Rising.Hand(side);
                double[] offset = V3.Sub(Point(fighter.X, hand), places[index]);
                double distance = V3.Length(offset);
                bool locked = index == 0 ? fighter.Pin.Locked.L : fighter.Pin.Locked.R;
                if (!locked)
                {
                    if (distance < spec.LockDistance) SetLocked(fighter.Pin.Locked, side, true);
                    continue;
                }
                if (distance > spec.Release)
                {
                    SetLocked(fighter.Pin.Locked, side, false);
                    continue;
                }
                if (distance > 1e-6)
                {
                    double grip = Js.Min(spec.GripStiffness * distance, edge * spec.GripShare * fighter.Body.StrikeForce[hand]) * h;
                    double[] along = V3.Scale(offset, 1 / distance);
                    world.PendingImpulses.Add(new Impulse { Fighter = target, Shares = new List<double[]> { new double[] { held, 1 } }, Direction = along, ImpulseValue = grip, Holding = true });
                    world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = new List<double[]> { new double[] { hand, 1 } }, Direction = V3.Scale(along, -1), ImpulseValue = grip, Holding = true });
                }
                // His weight through the hand: down on the man, up on the arm.
                world.PendingImpulses.Add(new Impulse { Fighter = target, Shares = new List<double[]> { new double[] { held, 1 } }, Direction = new double[] { 0, -1, 0 }, ImpulseValue = pressEach, Holding = true });
                world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = new List<double[]> { new double[] { hand, 1 } }, Direction = new double[] { 0, 1, 0 }, ImpulseValue = pressEach, Holding = true });
            }
        }

        private static void SetLocked(Sided<bool> locked, string side, bool value)
        {
            if (side == "l") locked.L = value;
            else locked.R = value;
        }

        /// <summary>
        /// grappling.js:264 countPin: the clock on a man held down: it runs while someone has hold of him and his trunk is down, waits
        /// while he struggles up on his knees under them, restarts once he is free or on his feet; past `seconds` he is beaten.
        /// </summary>
        public static void CountPin(World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            List<Fighter> holders = fighter.State == "out" || fighter.State == "up" ? null : PinnedBy(world, fighter);
            if (holders == null || holders.Count == 0)
            {
                if (JsTruth.Of(fighter.HeldAnnounced)) world.Events.Add(new SimEvent { Time = world.Time, Kind = "pinBroken", Fighter = fighter.Id, Effects = new List<string> { "breaks the hold" } });
                fighter.HeldAnnounced = false;
                fighter.PinClock = 0;
                return;
            }
            if (!JsTruth.Of(fighter.HeldAnnounced))
            {
                fighter.HeldAnnounced = true;
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "held", Fighter = fighter.Id, Attacker = holders[0].Id, Effects = new List<string> { "held down" } });
            }
            // His trunk up off the floor, the count waits.
            if (!NeckLow(t, fighter)) return;
            fighter.PinClock = (fighter.PinClock ?? 0) + dt;
            CfgWorldPin spec = t.Config.World.Pin;
            // Held, he does not wait for the count: he tries to get up.
            if (fighter.State == "down" && fighter.Knockdowns < t.Config.World.KnockdownsToStop) fighter.DownTimer = Js.Min(fighter.DownTimer, spec.StruggleAfter);
            if (fighter.PinClock >= spec.Seconds)
            {
                fighter.State = "out";
                fighter.Punch = null;
                fighter.JsSet("punch");
                fighter.Rush = null;
                fighter.JsSet("rush");
                fighter.Clinch = null;
                fighter.JsSet("clinch");
                fighter.HeldAnnounced = false;
                Arms.DropWeapon(world, fighter, "dropped");
                world.Events.Add(new SimEvent
                {
                    Time = world.Time, Kind = "pinned", Fighter = fighter.Id, Attacker = holders[0].Id,
                    Effects = new List<string> { "held down " + Js.NumberToString(spec.Seconds) + " s" },
                });
                for (int i = 0; i < holders.Count; i++) { holders[i].Pin = null; holders[i].JsSet("pin"); }
            }
        }

        /// <summary>grappling.js:299 driveClinch: gripped and driven: a sumo walks his man back with his legs.</summary>
        public static void DriveClinch(World world, Fighter fighter, Fighter target)
        {
            // Holding him, the driver goes with him: the push's reaction goes into the ground through his legs.
            Drive(world, fighter, target, Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw), StyleOf(world.Tables, fighter)?.ClinchDriveShare ?? 1, 0);
        }

        /// <summary>
        /// grappling.js:311 throwFromHold: a throw from the hold (sumo's nage): the man's neck and shoulders pulled down and across, his
        /// hips pushed the other way, for `seconds` of the thrower's leg force; the thrower is braced.
        /// </summary>
        public static void ThrowFromHold(World world, Fighter fighter, Fighter target)
        {
            Tables t = world.Tables;
            CfgWorldThrow spec = t.Config.World.Throw;
            double[] across = Yaw.Rotate(new double[] { 0, 0, world.Rng.Next() < 0.5 ? 1 : -1 }, fighter.Yaw);
            double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double impulse = spec.Seconds * fighter.Body.MotorForce[P.Pelvis] * Js.Max(0.3, fighter.MotorScale);
            double[] top = V3.Normalize(V3.Add(V3.Add(across, V3.Scale(forward, 0.3)), new[] { 0, -spec.Down, 0 }));
            double massShare = t.Config.World.Balance.MassShare;
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = target, Shares = new List<double[]> { new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 0.7 }, new double[] { P.RShoulder, 0.7 }, new double[] { P.Head, 0.4 } },
                Direction = top, ImpulseValue = impulse, MassShare = massShare,
            });
            world.PendingImpulses.Add(new Impulse
            {
                Fighter = target, Shares = new List<double[]> { new double[] { P.Pelvis, 1 }, new double[] { P.LHip, 0.5 }, new double[] { P.RHip, 0.5 } },
                Direction = V3.Scale(across, -1), ImpulseValue = impulse * spec.HipShare, MassShare = massShare,
            });
            world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = TrunkShares(), Direction = V3.Scale(across, -1), ImpulseValue = impulse * 0.3, Braced = 10 });
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "throw", Attacker = fighter.Id, Defender = target.Id, Impulse = impulse, Effects = new List<string> { "thrown" } });
            // (Heard: the heave of the throw.)
            if (HasEar(world)) SoundLog.SoundVoice(world, fighter, "effort", 1);
        }

        /// <summary>
        /// grappling.js:333 shoulderThrowOf: what a shoulder throw (judo's seoi nage) would do now: `lifts` false when his legs cannot take
        /// the load; else `speed` (m/s) the man leaves his back at, from `energy` (J) over the man's mass.
        /// </summary>
        public static ShoulderThrowOutcome ShoulderThrowOf(World world, Fighter fighter, Fighter target)
        {
            Tables t = world.Tables;
            CfgWorldShoulderThrow spec = t.Config.World.ShoulderThrow;
            double strength = Js.Max(0.3, fighter.MotorScale);
            RiseForces forces = Rising.RiseForces(world, fighter, strength);
            Sided<double> arm = forces.Arm, leg = forces.Leg;
            double weight = forces.Weight;
            double[] masses = target.Body.Masses;
            double sum = 0;
            for (int i = 0; i < masses.Length; i++) sum = sum + masses[i];
            double load = sum * t.Config.World.Gravity;
            // (His balance broken first, the man carries some of his own weight over: `kuzushi`.)
            double bear = spec.Bear * (1 - spec.Kuzushi * Js.Max(0, Js.Min(1, GrappleOver(t, fighter, target))));
            double spare = leg.L + leg.R - weight - bear * load;
            if (spare <= 0) return new ShoulderThrowOutcome { Lifts = false, Spare = spare, Energy = 0, Speed = 0 };
            double energy = spare * spec.Lift + (arm.L + arm.R) * spec.PullShare * spec.Pull;
            return new ShoulderThrowOutcome { Lifts = true, Spare = spare, Energy = energy, Speed = JsMath.Sqrt((2 * energy) / (load / t.Config.World.Gravity)) };
        }

        /// <summary>
        /// grappling.js:352 shoulderThrow: lifted, the man goes over the thrower's hip and shoulder, up off his feet at the speed the throw
        /// gives him, turning head first; too heavy to lift, the throw stalls and the hold is broken.
        /// </summary>
        public static bool ShoulderThrow(World world, Fighter fighter, Fighter target)
        {
            Tables t = world.Tables;
            CfgWorldShoulderThrow spec = t.Config.World.ShoulderThrow;
            ShoulderThrowOutcome throwOf = ShoulderThrowOf(world, fighter, target);
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            if (!throwOf.Lifts)
            {
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "throwFailed", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string> { "cannot lift him" } });
                fighter.Stagger = Js.Max(fighter.Stagger, spec.StallSeconds);
                return false;
            }
            double side = world.Rng.Next() < 0.5 ? 1 : -1;
            double[] across = Yaw.Rotate(new double[] { 0, 0, side }, fighter.Yaw);
            double[] up = { 0, 1, 0 };
            double[] launch = V3.Add(V3.Scale(across, JsMath.Cos(spec.Angle) * throwOf.Speed), V3.Scale(up, JsMath.Sin(spec.Angle) * throwOf.Speed));
            // Turning about the thrower's facing, the top going the way he is thrown and down, the feet up and over.
            double[] axis = { up[1] * across[2] - up[2] * across[1], up[2] * across[0] - up[0] * across[2], up[0] * across[1] - up[1] * across[0] };
            double spin = throwOf.Speed / spec.Spin;
            Balance.Fall(world, target, "thrown over the shoulder");
            double[] centre = Point(target.X, P.Pelvis);
            for (int index = 0; index < target.X.Length / 3; index++)
            {
                double[] r = V3.Sub(Point(target.X, index), centre);
                double[] turn = { axis[1] * r[2] - axis[2] * r[1], axis[2] * r[0] - axis[0] * r[2], axis[0] * r[1] - axis[1] * r[0] };
                for (int k = 0; k < 3; k++) target.V[index * 3 + k] += launch[k] + spin * turn[k];
            }
            target.LastHitBy = fighter.Id;
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "throw", Attacker = fighter.Id, Defender = target.Id, Speed = throwOf.Speed, Energy = throwOf.Energy,
                Effects = new List<string> { "thrown over the shoulder" },
            });
            if (HasEar(world)) SoundLog.SoundVoice(world, fighter, "effort", 1);
            return true;
        }

        /// <summary>
        /// grappling.js:387 drive: one body driven into another by the legs, for a substep: a share of the driver's leg force onto the
        /// other's trunk as momentum. The driver is braced.
        /// </summary>
        public static void Drive(World world, Fighter fighter, Fighter target, double[] direction, double share, double reaction = 0.5)
        {
            Tables t = world.Tables;
            double h = world.LastDt / t.Config.World.Substeps;
            double net = t.Config.World.Clinch.DriveShare * share * fighter.Body.MotorForce[P.Pelvis] * Js.Max(0.3, fighter.MotorScale);
            if (net <= 0) return;
            double[] flat = V3.Normalize(new[] { direction[0], 0, direction[2] });
            List<double[]> trunk = TrunkShares();
            world.PendingImpulses.Add(new Impulse { Fighter = target, Shares = trunk, Direction = flat, ImpulseValue = net * h, MassShare = t.Config.World.Balance.MassShare });
            if (reaction > 0) world.PendingImpulses.Add(new Impulse { Fighter = fighter, Shares = trunk, Direction = V3.Scale(flat, -1), ImpulseValue = net * h * reaction, Braced = 10 });
        }

        /// <summary>grappling.js:398 shootable: whether a shot at the legs can go in at him now: on his feet, not mounted, his hips within `from` m.</summary>
        public static bool Shootable(Tables t, Fighter fighter, Fighter target)
        {
            if (target == null || target.State != "up" || target.Mount != null || fighter.Mount != null) return false;
            double[] a = Point(fighter.X, P.Pelvis);
            double[] b = Point(target.X, P.Pelvis);
            return JsMath.Hypot(a[0] - b[0], a[2] - b[2]) <= t.Config.World.Takedown.From;
        }

        /// <summary>`fighter.rush.shoot` (physics.js:3283).</summary>
        internal static double? RushShoot(Rush rush) => rush.Shoot;

        /// <summary>
        /// grappling.js:412 shootStep (the Shoots phase, physics.js:5157): a shot at the legs going in, each substep: once at his hips it is
        /// decided: he sprawls and the shooter is left on his knees under him, or he is driven over and thrown back off his feet.
        /// </summary>
        public static void ShootStep(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            CfgWorldTakedown spec = t.Config.World.Takedown;
            double? shoot = RushShoot(fighter.Rush);
            Fighter target = shoot.HasValue ? JsArray(world.Fighters, shoot.Value) : null;
            if (target == null || target.State != "up" || target.Mount != null)
            {
                fighter.Rush = null;
                fighter.JsSet("rush");
                return;
            }
            double[] from = Point(fighter.X, P.Pelvis);
            double[] at = Point(target.X, P.Pelvis);
            double gap = JsMath.Hypot(at[0] - from[0], at[2] - from[2]);
            // (Not before the level change and the step in are made, `drop` s, however close he started.)
            if (gap > spec.Contact || fighter.Rush.T < spec.Drop) return;
            fighter.Rush = null;
            fighter.JsSet("rush");
            double shooter = GrapplingOf(t, fighter);
            bool busy = target.Punch != null && target.Punch.T < (target.Punch.Spec.ExtendUntil ?? 0) + 0.1;
            double fresh = Js.Max(0, Js.Min(1, target.Stamina));
            double sprawl = Js.Max(0, Js.Min(0.95, spec.Sprawl * GrapplingOf(t, target) * fresh * (busy ? spec.UnderStrike : 1) - spec.Setup * shooter));
            if (world.Rng.Next() < sprawl)
            {
                fighter.Stagger = Js.Max(fighter.Stagger, spec.Stuffed);
                fighter.Cooldown = Js.Max(fighter.Cooldown, spec.Stuffed);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "sprawl", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string> { "sprawls on the shot" } });
                return;
            }
            double drive = Js.Min(1, (shooter + spec.Base) * JsMath.Sqrt(fighter.Body.MassKg.Value / target.Body.MassKg.Value));
            if (world.Rng.Next() >= drive)
            {
                fighter.Stagger = Js.Max(fighter.Stagger, spec.Stuffed * 0.5);
                fighter.Cooldown = Js.Max(fighter.Cooldown, spec.Stuffed);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "takedownFailed", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string> { "stays on his feet" } });
                return;
            }
            // His legs gathered in towards the shooter, his trunk driven back over them.
            double[] away = V3.Normalize(new[] { at[0] - from[0], 0, at[2] - from[2] });
            Balance.Fall(world, target, "taken down");
            for (int index = 0; index < target.X.Length / 3; index++)
            {
                bool leg = index == P.LKnee || index == P.RKnee || index == P.LFoot || index == P.RFoot;
                double shove = leg ? -0.5 * spec.Push : spec.Push;
                for (int k = 0; k < 3; k += 2) target.V[index * 3 + k] += away[k] * shove;
            }
            target.LastHitBy = fighter.Id;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "takedown", Attacker = fighter.Id, Defender = target.Id, Effects = new List<string> { "taken down" } });
            if (HasEar(world)) SoundLog.SoundVoice(world, fighter, "effort", 1);
            int standing = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
                if (world.Fighters[i].Corner == target.Corner && world.Fighters[i].State != "out") standing++;
            if (standing == 1 && !JsTruth.Of(world.Rules?.NoPins)) StartPin(world, fighter);
        }

        /// <summary>`array[i]` for a JS number index: undefined (null) off the end or for a non-integer.</summary>
        private static Fighter JsArray(List<Fighter> array, double i) =>
            i >= 0 && i < array.Count && i == System.Math.Floor(i) ? array[(int)i] : null;
    }
}
