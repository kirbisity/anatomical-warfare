// Slice A2 (C7.1d): the weapon's intent (src/physics.js :1238-1893): blowComing :1238, guardReading :1252, blowRead :1262, coverArms :1297,
// interceptBlock :1321, longPoint :1345, shieldOnLine :1357, carryKind :1371, carriedTargets :1386, runGait :1418, runTrunk :1430,
// runHand :1447, blendStance :1506, halfGripped :1517, halfGuard :1529, weaponIntent :1535, heldOut :1697, strokeTargets :1725,
// pitchedSwing :1762, closeCut :1786, withinSwing :1806, offBladeIntent :1820, pairedGun :1850. The rest of that range (easeRunPose,
// walksFree, brakesFromGait :1477-1505) is C7.3b part 2's.
//
// Each is updateIntent's (C7.3b): the hands and the blade of the pose a step wants, written onto the intent it builds (a fresh literal each
// step, E4b: its keys logged as set). The source's private functions are public here for updateIntent's port.
// Content names held here (ENGINE-ARCHITECTURE rule 4, ported as they are, listed for slices S1 and S5 in scratchpad/a2/DISPATCH.md):
// defences 'guard' (:1298), 'shieldBlock' (:1541), 'weaponBlock' (:1567); paths 'blade', 'aim'; modes 'thrust'; zones 'head', 'body';
// carry kinds 'waist', 'pole', 'shoulder'; run-hand kinds 'weapon', 'shield', 'free'; reload kinds 'magazine', 'tube', 'span', 'cylinder';
// shield poses (WORLD.shield's keys) 'wall', 'roof'; half-sword guard 'low'; hands 'one', 'hybrid'; states 'up', 'out'.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>blowComing's result: the man striking, his blow, where his guard reads it to be (world), what it is aimed at (world).</summary>
    public sealed class ComingBlow
    {
        public Fighter Attacker;
        public Punch Punch;
        public double[] Threat;
        public double[] Mine;
    }

    /// <summary>runGait's result: the stride's `swing` (-1 to 1) and `spread` (0 to 1).</summary>
    public struct RunStride
    {
        public double Swing;
        public double Spread;
    }

    /// <summary>runTrunk's result (local): the shoulder on the side asked, the trunk's `spine` (up it) and `front` (forward square to it).</summary>
    public struct RunTrunkFrame
    {
        public double[] Shoulder;
        public double[] Spine;
        public double[] Front;
        public double[] Pelvis;
        /// <summary>From the pelvis to the neck (m).</summary>
        public double Length;
    }

    public static class WeaponIntentFns
    {
        private static double N(double? x) => x ?? double.NaN;

        private static double Height(Fighter fighter) => fighter.Body.HeightM ?? double.NaN;

        private static double[] Point(double[] array, int index) => Fighters.Point(array, index);

        /// <summary>`world.fighters[index]`: undefined (null) for an index that is none (undefined, out of range, not whole).</summary>
        private static Fighter FighterAt(World world, double? index)
        {
            if (!index.HasValue) return null;
            double at = index.Value;
            if (!(at >= 0) || at >= world.Fighters.Count || at != Math.Floor(at)) return null;
            return world.Fighters[(int)at];
        }

        /// <summary>`fighter.aimAt !== undefined` (only ever a number or undefined: ai.js, control.js, command.js, ranged.js).</summary>
        private static bool AimSet(Fighter fighter) => fighter.AimAt.HasValue;

        /// <summary>`punch?.spec.path === 'aim' || fighter.aimAt !== undefined`.</summary>
        private static bool Aiming(Fighter fighter, Punch punch) => punch?.Spec.Path == "aim" || AimSet(fighter);

        private static void Hand(Intent intent, string key, double[] value) => IntentFns.SetHand(intent, key, value);

        // ---- the blow coming ---------------------------------------------------------------------------------------------------------------

        /// <summary>blowComing(world, fighter) (physics.js:1238): the blow his defence is against, as he reads it; null if none, or not read.</summary>
        public static ComingBlow BlowComing(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            Fighter attacker = FighterAt(world, fighter.Defence?.From);
            Punch punch = attacker?.Punch;
            double[] threat;
            // (Shown a blow that did not come, his guard is where he saw it till he has read the next one: Feints.cs.)
            if (attacker != null && Feints.TakenIn(world, fighter, punch))
            {
                punch = fighter.Shown;
                threat = fighter.Vec.Add(fighter.BlowRead.Point, fighter.BlowRead.Off);
            }
            else
            {
                if (punch == null) return null;
                threat = BlowRead(world, fighter, punch, ThreatOf(world, fighter, attacker, punch));
            }
            if (threat == null) return null;
            double[] mine = punch.Zone == "head" ? fighter.Vec.Point(fighter.X, P.Head) : fighter.Vec.Lerp(fighter.Vec.Point(fighter.X, P.Pelvis), fighter.Vec.Point(fighter.X, P.Neck), 0.6);
            return new ComingBlow { Attacker = attacker, Punch = punch, Threat = threat, Mine = mine };
        }

        /// <summary>Where a man's blow is coming from (world): well up the blade of a weapon's stroke, else the limb itself. In `fighter`'s room.</summary>
        internal static double[] ThreatOf(World world, Fighter fighter, Fighter attacker, Punch punch)
        {
            Tables t = world.Tables;
            Weapon coming = punch.Spec.Path == "blade" ? Arms.BladeFor(attacker, punch.Spec) : null;
            return coming != null && coming.Held
                ? fighter.Vec.Add(fighter.Vec.Point(attacker.X, Fighters.ParticleIndex(t, coming.Main + "Hand")), fighter.Vec.Scale(coming.Dir, N(coming.Spec.Length) * 0.7))
                : fighter.Vec.Point(attacker.X, Fighters.ParticleIndex(t, punch.Spec.Limb));
        }

        /// <summary>guardReading(fighter) (physics.js:1252): how well he reads a blow, 0 to 1 by his skill; null untrained.</summary>
        public static double? GuardReading(Tables t, Fighter fighter)
        {
            double below = t.Config.World.GuardRead.UntrainedBelow;
            double skill = fighter.Body.Skill ?? 0.5;
            return skill < below ? (double?)null : Js.Min(1, (skill - below) / (1 - below));
        }

        /// <summary>A point his room lent, as an array of its own: it is kept past this intent.</summary>
        private static double[] Kept(double[] a) => new[] { a[0], a[1], a[2] };

        /// <summary>blowRead(world, fighter, punch, threat) (physics.js:1262): where his block takes the blow to be (world); null if not read.</summary>
        public static double[] BlowRead(World world, Fighter fighter, Punch punch, double[] threat)
        {
            double hold = Deflect.GuardHold(world, fighter, world.Time);
            if (fighter.Player == true && Deflect.Deflecting(world, fighter, world.Time))
            {
                fighter.BlowRead = new BlowRead { Punch = punch, Point = Kept(threat), At = world.Time, Off = new double[] { 0, 0, 0 } };
                fighter.JsSet("blowRead");
                return threat;
            }
            double? read = GuardReading(world.Tables, fighter);
            if (read == null || hold <= 0) return null;
            double share = read.Value * hold;
            CfgWorldGuardRead spec = world.Tables.Config.World.GuardRead;
            double by(double[] pair) => pair[0] + (pair[1] - pair[0]) * share;
            CfgWorldGuardReadArt art = punch.Spec.Art == true ? spec.Art : null;
            CfgWorldGuardReadThrust thrust = punch.Spec.Mode == "thrust" ? spec.Thrust : null;
            if (punch.Age < by(spec.Delay) + (art?.Delay ?? 0) + (thrust?.Delay ?? 0)) return null;
            BlowRead reading = fighter.BlowRead;
            if (reading?.Punch != punch)
            {
                double error = by(spec.Error) * (art?.Error ?? 1) * (thrust?.Error ?? 1) * Height(fighter);
                var off = new double[3];
                for (int i = 0; i < 3; i++) off[i] = (world.Rng.Next() * 2 - 1) * error;
                fighter.BlowRead = new BlowRead { Punch = punch, Point = Kept(threat), At = world.Time, Off = off };
                fighter.JsSet("blowRead");
            }
            else
            {
                reading.Point = V3.Lerp(reading.Point, threat, 1 - JsMath.Exp(-(world.Time - reading.At) / (by(spec.Lag) * (art?.Lag ?? 1) * (thrust?.Lag ?? 1))));
                reading.At = world.Time;
            }
            return fighter.Vec.Add(fighter.BlowRead.Point, fighter.BlowRead.Off);
        }

        /// <summary>coverArms(world, fighter, intent) (physics.js:1297): the bare guard's forearm put onto the blow's line as he reads it.</summary>
        public static void CoverArms(World world, Fighter fighter, Intent intent)
        {
            if (fighter.Defence?.Name != "guard" || fighter.Punch != null) return;
            ComingBlow blow = BlowComing(world, fighter);
            if (blow == null) return;
            double[] line = fighter.Vec.Sub(blow.Threat, blow.Mine);
            double length = V3.Length(line);
            if (length < 1e-3) return;
            double[] meet = fighter.Vec.Add(blow.Mine, fighter.Vec.Scale(line, Js.Min(1, (world.Tables.Config.World.GuardCover.Out * Height(fighter)) / length)));
            if (blow.Punch.Zone != "head") meet[1] = Js.Max(meet[1], blow.Mine[1]);
            double[] local = Fighters.ToLocal(fighter.Vec, fighter, meet);
            if (fighter.Defence.Cover == null) fighter.Defence.Cover = local[2] >= 0 ? "lHand" : "rHand";
            Hand(intent, fighter.Defence.Cover, local);
        }

        /// <summary>interceptBlock(world, fighter) (physics.js:1321) with its weapon the fighter's.</summary>
        public static HandDir? InterceptBlock(World world, Fighter fighter) => InterceptBlock(world, fighter, fighter.Weapon);

        /// <summary>interceptBlock(world, fighter, weapon) (physics.js:1321): the blade set across the blow's line to meet it (local); null if nothing to meet.</summary>
        public static HandDir? InterceptBlock(World world, Fighter fighter, Weapon weapon)
        {
            CfgWorld cfg = world.Tables.Config.World;
            ComingBlow blow = BlowComing(world, fighter);
            if (blow == null) return null;
            double[] threat = blow.Threat;
            double[] mine = blow.Mine;
            double[] line = fighter.Vec.Sub(threat, mine);
            if (V3.Length(line) < 1e-3) return null;
            double[] toward = fighter.Vec.Normalize(line);
            double[] meet = fighter.Vec.Add(mine, fighter.Vec.Scale(line, Js.Min(0.5, (N(weapon.Spec.Length) * 0.6) / V3.Length(line)) + cfg.FendDrive));
            double[] across = fighter.Vec.Cross(toward, fighter.Vec.Of(0, 1, 0));
            if (V3.Length(across) < 1e-3) across = Yaw.Rotate(fighter.Vec.Of(0, 0, 1), fighter.Yaw);
            if (weapon == fighter.OffWeapon) across = fighter.Vec.Scale(across, -1);
            across = fighter.Vec.Normalize(fighter.Vec.Add(fighter.Vec.Normalize(across), fighter.Vec.Of(0, 0.6, 0)));
            double along = weapon.GripBase != null ? 0 : N(weapon.Spec.Length) * (weapon == fighter.OffWeapon ? cfg.OffMeetAlong : cfg.MeetAlong);
            double[] hand = fighter.Vec.Sub(meet, fighter.Vec.Scale(across, along));
            return new HandDir(Fighters.ToLocal(fighter.Vec, fighter, hand), Yaw.Rotate(across, -fighter.Yaw));
        }

        /// <summary>longPoint(striker, punch) (physics.js:1345): a couched lance, or a thrust with a weapon WORLD.longPoint long.</summary>
        public static bool LongPoint(Tables t, Fighter striker, Punch punch)
        {
            if (punch == null) return false;
            if (punch.Spec.Couched != null) return true;
            if (punch.Spec.Mode != "thrust" || punch.Spec.Path != "blade") return false;
            Weapon blade = Arms.BladeFor(striker, punch.Spec);
            return blade != null && blade.Held && N(blade.Spec.Length) + N(blade.Spec.Handle) >= t.Config.World.LongPoint;
        }

        /// <summary>shieldOnLine(world, fighter, guard) (physics.js:1357): the shield hand on the blow's line (local); null if none or not read.</summary>
        public static double[] ShieldOnLine(World world, Fighter fighter, double[] guard)
        {
            ComingBlow blow = BlowComing(world, fighter);
            if (blow == null) return null;
            bool longOne = LongPoint(world.Tables, blow.Attacker, blow.Punch);
            double[] line = fighter.Vec.Sub(longOne ? Arms.BladeFor(blow.Attacker, blow.Punch.Spec).Tip : blow.Threat, blow.Mine);
            if (V3.Length(line) < 1e-3) return null;
            return Fighters.ToLocal(fighter.Vec, fighter, fighter.Vec.Add(blow.Mine, fighter.Vec.Scale(fighter.Vec.Normalize(line), (guard[0] + 0.1) * Height(fighter))));
        }

        // ---- the run's carry --------------------------------------------------------------------------------------------------------------

        /// <summary>carryKind(spec) (physics.js:1371): how a weapon is carried in a run: 'waist', 'pole' or 'shoulder'.</summary>
        public static string CarryKind(Tables t, WeaponSpec spec)
        {
            CfgWorldRunModeCarry carry = t.Config.World.RunMode.Carry;
            double overall = N(spec.Length) + (spec.Handle ?? 0);
            if (!string.IsNullOrEmpty(spec.Flag) || spec.LongGun == true) return "shoulder";
            if (spec.Bow == true) return overall > carry.BowFrom ? "shoulder" : "waist";
            if ((spec.LeadAhead == true || overall > carry.PoleFrom) && spec.Ranged != true) return "pole";
            if (spec.Hands == "one") return "waist";
            return overall <= carry.Small.Length && N(spec.Mass) <= carry.Small.Mass ? "waist" : "shoulder";
        }

        /// <summary>A long weapon on the march (Unity's own; <see cref="Fighter.MarchesAtEase"/>): the hand from the shoulder (ahead and down, of his height), and how much the shaft leans ahead and outward of upright.</summary>
        private const double MarchAhead = 0.17, MarchDown = 0.27, MarchSlope = 0.16, MarchOut = 0.03;

        /// <summary>Whether he carries <paramref name="weapon"/> as a march carries what is long: a pole, a banner on its shaft, a hand gun, any of them over <see cref="MarchFrom"/> m from end to end.</summary>
        private static bool Marching(Tables t, Fighter fighter, Weapon weapon)
        {
            return fighter.MarchesAtEase && IsShaft(t, weapon);
        }

        /// <summary>Whether <paramref name="weapon"/> is one a man at ease holds upright (<see cref="Marching"/>).</summary>
        private static bool IsShaft(Tables t, Weapon weapon)
        {
            return CarryKind(t, weapon.Spec) == "pole" || (weapon.Spec.Bow != true && weapon.Spec.Mounted != true && N(weapon.Spec.Length) + (weapon.Spec.Handle ?? 0) > MarchFrom && CarryKind(t, weapon.Spec) == "shoulder");
        }
        private const double MarchFrom = 1.2;

        /// <summary>
        /// The way of a shaft held upright with the hand <paramref name="up"/> m over the ground, a little ahead of him and outward: straight up, or, with more of it under the hand than there is
        /// room for (a pike), sloped back over his shoulder till its butt clears the ground.
        /// </summary>
        private static double[] UprightWay(Fighter fighter, Weapon weapon, double up, double side)
        {
            double under = N(weapon.Spec.Handle ?? 0), clear = under > 0 ? (up - 0.05) / under : 1;
            if (clear >= 1) return fighter.Vec.Of(MarchSlope, 1, side * MarchOut);
            clear = Js.Max(0.3, clear);
            return fighter.Vec.Of(-JsMath.Sqrt(1 - clear * clear), clear, side * MarchOut);
        }

        /// <summary>
        /// A long weapon sloped in the one hand at a run (Unity's own; <see cref="Fighter.Slopes"/>): the hand from the shoulder (ahead, down, outward: of his height), how far it goes to and fro
        /// with the stride, how steep the shaft stands (the rise of its way; a standard's) and the heaviest (kg) and the longest (m, end to end) he runs with so: a pike or a
        /// foot soldier's long yari, in one hand, drags his arm and his trunk about with it. A shaft with
        /// much of it behind the hand he holds higher, no more than the lift, for it to stand at least so steep with its butt clear of the ground (m).
        /// </summary>
        private const double SlopeAhead = 0.1, SlopeDown = 0.3, SlopeAside = 0.005, SlopeSwing = 0.035, SlopeRise = 0.72, SlopeFlag = 0.95, SlopeMost = 4, SlopeLongest = 3, SlopeLeast = 0.36, SlopeLift = 0.16, SlopeClear = 0.27;

        /// <summary>Whether <paramref name="weapon"/> is one he runs with in the one hand while no foe is near: what is long, but not too long nor too heavy for it.</summary>
        internal static bool InOneHandAtARun(Tables t, Weapon weapon) => IsShaft(t, weapon) && N(weapon.Spec.Mass) <= SlopeMost && N(weapon.Spec.Length) + (weapon.Spec.Handle ?? 0) <= SlopeLongest;

        private static HandDir Sloped(Tables t, Fighter fighter, Weapon weapon, double side, double H)
        {
            RunTrunkFrame trunk = RunTrunk(t, fighter, weapon.Main);
            double ahead = SlopeAhead + SlopeSwing * side * RunGait(t, fighter).Swing;
            double[] hand = fighter.Vec.Add(fighter.Vec.Add(trunk.Shoulder, fighter.Vec.Scale(trunk.Front, ahead * H)), fighter.Vec.Add(fighter.Vec.Scale(trunk.Spine, -SlopeDown * H), fighter.Vec.Of(0, 0, side * SlopeAside * H)));
            double under = N(weapon.Spec.Handle ?? 0);
            hand[1] += Js.Max(0, Js.Min(SlopeLift * H, SlopeClear + SlopeLeast * under - hand[1]));
            double most = string.IsNullOrEmpty(weapon.Spec.Flag) ? SlopeRise : SlopeFlag, rise = under > 0 ? Js.Max(0.2, Js.Min(most, (hand[1] - SlopeClear) / under)) : most;
            return new HandDir(hand, fighter.Vec.Of(JsMath.Sqrt(1 - rise * rise), rise, side * 0.05));
        }

        // Where the hand hangs at his side with a weapon in it as he stands at ease (ahead, up, out: of his height), and how far he drops the point of one that is not a shaft.
        private const double RestAhead = 0.05, RestUp = 0.49, RestAside = 0.2, RestDrop = 0.75;

        /// <summary>A weapon as a man standing at ease has it (<see cref="Fighter.Rest"/>), eased to from his guard: a shaft upright in the hand at his side, a blade hanging point down before that foot.</summary>
        private static HandDir RestTargets(Tables t, Fighter fighter, Weapon weapon, HandDir target)
        {
            double side = weapon.Main == "l" ? 1 : -1, H = Height(fighter);
            double[] hand = fighter.Vec.Of(RestAhead * H, RestUp * H, side * RestAside * H), dir;
            if (IsShaft(t, weapon)) dir = UprightWay(fighter, weapon, hand[1], side);
            else
            {
                double drop = Js.Min(RestDrop, (hand[1] - 0.12) / Js.Max(0.3, N(weapon.Spec.Length)));
                dir = fighter.Vec.Of(JsMath.Sqrt(1 - drop * drop), -drop, side * 0.12);
            }
            return new HandDir(fighter.Vec.Lerp(target.Hand, hand, fighter.Rest), fighter.Vec.Normalize(fighter.Vec.Lerp(target.Dir, fighter.Vec.Normalize(dir), fighter.Rest)));
        }

        /// <summary>carriedTargets(fighter, weapon, target) (physics.js:1386): the guard's target eased to the run's carry by `runPose`.</summary>
        public static HandDir CarriedTargets(Tables t, Fighter fighter, Weapon weapon, HandDir target)
        {
            CfgWorldRunModeCarry spec = t.Config.World.RunMode.Carry;
            string kind = Marching(t, fighter, weapon) ? "pole" : CarryKind(t, weapon.Spec);
            double side = weapon.Main == "l" ? 1 : -1;
            double H = Height(fighter);
            double[] hand;
            double[] dir;
            if (kind == "waist")
            {
                hand = RunHand(t, fighter, "weapon", weapon.Main);
                double swing = side * RunGait(t, fighter).Swing * t.Config.World.RunMode.Arms.Tilt * spec.Waist.Swing;
                dir = fighter.Vec.Of(spec.Dir[0] - swing, spec.Dir[1], side * spec.Dir[2]);
            }
            else if (kind == "pole")
            {
                RunTrunkFrame trunk = RunTrunk(t, fighter, weapon.Main);
                // (marching at ease, upright before his shoulder, clear of the men about him; else sloped ahead of him as he goes)
                bool march = fighter.MarchesAtEase;
                double forward = march ? MarchAhead : spec.Pole.Hand[0];
                double down = march ? MarchDown : spec.Pole.Hand[1];
                double inward = march ? 0 : spec.Pole.Hand[2];
                hand = fighter.Vec.Add(fighter.Vec.Add(trunk.Shoulder, fighter.Vec.Scale(trunk.Front, forward * H)), fighter.Vec.Add(fighter.Vec.Scale(trunk.Spine, -down * H), fighter.Vec.Of(0, 0, -side * inward * H)));
                dir = march ? UprightWay(fighter, weapon, hand[1], side) : fighter.Vec.Of(spec.Pole.Dir[0], spec.Pole.Dir[1], side * spec.Pole.Dir[2]);
            }
            else
            {
                hand = fighter.Vec.Of(spec.LongHand[0] * H, spec.LongHand[1] * H, side * spec.LongHand[2] * H);
                dir = spec.LongDir;
            }
            if (fighter.Slopes > 0)
            {
                HandDir sloped = Sloped(t, fighter, weapon, side, H);
                hand = fighter.Vec.Lerp(hand, sloped.Hand, fighter.Slopes);
                dir = fighter.Vec.Lerp(fighter.Vec.Normalize(dir), sloped.Dir, fighter.Slopes);
            }
            double share = N(fighter.RunPose);
            return new HandDir(fighter.Vec.Lerp(target.Hand, hand, share), fighter.Vec.Normalize(fighter.Vec.Lerp(target.Dir, fighter.Vec.Normalize(dir), share)));
        }

        /// <summary>The most of his arm's length a hand is asked from its shoulder in a run's carry, and standing.</summary>
        private const double CarryReach = 0.93, StandReach = 0.99;

        /// <summary>
        /// A weapon held in both hands and not striking, at a run or standing, moved as one thing (its way unchanged) to where BOTH arms have it: neither hand further from its shoulder than the arm goes, and neither
        /// inside his own trunk nor beyond it where that arm would pass through him (a hand across the midline is before his body). The carry's own place is the main hand's alone; where the
        /// other hand holds, below it, behind it or ahead, is the weapon's.
        /// </summary>
        private static HandDir WithinBothArms(Tables t, Fighter fighter, Weapon weapon, HandDir target, double[] lies, double offAlong)
        {
            BodyVolume volume = BodyVolume.Of(fighter.Body);
            if (volume == null || fighter.Desired == null || string.IsNullOrEmpty(weapon.Off)) return target;
            double most = (StandReach + (CarryReach - StandReach) * N(fighter.RunPose ?? 0)) * (fighter.Body.Lengths.UpperArm + fighter.Body.Lengths.ForearmToFist);
            RunTrunkFrame main = RunTrunk(t, fighter, weapon.Main), off = RunTrunk(t, fighter, weapon.Off);
            // (In numbers, not the pool's slots: this runs every step of every runner.)
            double hx = target.Hand[0], hy = target.Hand[1], hz = target.Hand[2];
            bool changed = false;
            for (int pass = 0; pass < 6; pass++)
            {
                bool moved = false;
                for (int which = 0; which < 2; which++)
                {
                    RunTrunkFrame trunk = which == 0 ? main : off;
                    double along = which == 0 ? 0 : offAlong, ox = lies[0] * along, oy = lies[1] * along, oz = lies[2] * along;
                    double fx = hx + ox - trunk.Pelvis[0], fy = hy + oy - trunk.Pelvis[1], fz = hz + oz - trunk.Pelvis[2];
                    double up = (fx * trunk.Spine[0] + fy * trunk.Spine[1] + fz * trunk.Spine[2]) / trunk.Length, own = fz * ((which == 0 ? weapon.Main : weapon.Off) == "l" ? 1 : -1);
                    if (up > BodyVolume.ArmFrom && up < BodyVolume.Top)
                    {
                        volume.Section(up, true, out double wide, out double deep);
                        double aside = Js.Max(0, Js.Min(1, own / (wide + volume.Forearm)));
                        double before = (deep + volume.Forearm) * JsMath.Sqrt(1 - aside * aside) - (fx * trunk.Front[0] + fy * trunk.Front[1] + fz * trunk.Front[2]);
                        if (before > 1e-4 && aside < 1)
                        {
                            hx += trunk.Front[0] * before; hy += trunk.Front[1] * before; hz += trunk.Front[2] * before;
                            moved = true;
                        }
                    }
                    double ax = hx + ox - trunk.Shoulder[0], ay = hy + oy - trunk.Shoulder[1], az = hz + oz - trunk.Shoulder[2];
                    double reach = JsMath.Sqrt(ax * ax + ay * ay + az * az);
                    if (reach > most + 1e-4)
                    {
                        double back = 1 - most / reach;
                        hx -= ax * back; hy -= ay * back; hz -= az * back;
                        moved = true;
                    }
                }
                if (!moved) break;
                changed = true;
            }
            return changed ? new HandDir(fighter.Vec.Of(hx, hy, hz), target.Dir) : target;
        }

        /// <summary>runGait(fighter) (physics.js:1418): the run's stride read from his legs.</summary>
        public static RunStride RunGait(Tables t, Fighter fighter)
        {
            double[] forward = fighter.Vec.YawRotate(1, 0, 0, fighter.Yaw);
            double[] x = fighter.X;
            double ahead(int index) => (x[index * 3] - x[P.Pelvis * 3]) * forward[0] + (x[index * 3 + 2] - x[P.Pelvis * 3 + 2]) * forward[2];
            double swing = Js.Max(-1, Js.Min(1, (ahead(P.RKnee) - ahead(P.LKnee)) / (t.Config.World.RunMode.Arms.Span * fighter.Body.Lengths.Thigh)));
            double spread = Js.Min(1, Math.Abs(ahead(P.RFoot) - ahead(P.LFoot)) / (0.5 * Height(fighter)));
            return new RunStride { Swing = swing, Spread = spread };
        }

        /// <summary>runTrunk(fighter, side) (physics.js:1430): the trunk as the pose has it (local, before the lean into a turn).</summary>
        public static RunTrunkFrame RunTrunk(Tables t, Fighter fighter, string side)
        {
            List<double[]> desired = fighter.Desired;
            double? bank = fighter.Intent?.Bank;
            double[] level(double[] p) => Pose.Unlean(fighter.Vec, fighter.Body, bank, desired, p);
            double[] shoulder = desired != null
                ? level(desired[(side == "l" ? P.LShoulder : side == "r" ? P.RShoulder : Fighters.ParticleIndex(t, side + "Shoulder"))])
                : new[] { 0, Height(fighter) * 0.8, (side == "l" ? 1 : -1) * fighter.Body.Lengths.ShoulderSpan / 2 };
            double[] spine = desired != null ? fighter.Vec.Normalize(fighter.Vec.Sub(level(desired[P.Neck]), level(desired[P.Pelvis]))) : fighter.Vec.Of(0, 1, 0);
            double[] front = fighter.Vec.Normalize(fighter.Vec.Sub(fighter.Vec.Of(1, 0, 0), fighter.Vec.Scale(spine, spine[0])));
            double[] pelvis = desired != null ? level(desired[P.Pelvis]) : fighter.Vec.Of(0, Height(fighter) * 0.53, 0);
            return new RunTrunkFrame { Shoulder = shoulder, Spine = spine, Front = front, Pelvis = pelvis, Length = desired != null ? V3.Length(fighter.Vec.Sub(level(desired[P.Neck]), pelvis)) : Height(fighter) * 0.29 };
        }

        /// <summary>runHand(fighter, kind, side) (physics.js:1447): a hand carried in the run ('free', 'shield' or 'weapon'), local, in metres.</summary>
        public static double[] RunHand(Tables t, Fighter fighter, string kind, string side)
        {
            CfgWorldRunModeArms arms = t.Config.World.RunMode.Arms;
            CfgWorldRunModeCarry carry = t.Config.World.RunMode.Carry;
            Lengths L = fighter.Body.Lengths;
            double sign = side == "l" ? 1 : -1;
            RunTrunkFrame trunk = RunTrunk(t, fighter, side);
            double[] shoulder = trunk.Shoulder;
            double[] spine = trunk.Spine;
            double[] front = trunk.Front;
            double[] outward = fighter.Vec.Of(0, 0, sign);
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double amplitude = Js.Min(arms.Most, arms.Swing + arms.SwingPerSpeed * speed);
            // (`own`: carry.waist for a weapon hand, carry.shield for a shield arm; two config classes of the same four numbers.)
            bool own = kind == "weapon" || kind == "shield";
            double ownFlex = kind == "weapon" ? carry.Waist.Flex : kind == "shield" ? carry.Shield.Flex : 0;
            double ownElbow = kind == "weapon" ? carry.Waist.Elbow : kind == "shield" ? carry.Shield.Elbow : 0;
            double ownAbduct = kind == "weapon" ? carry.Waist.Abduct : kind == "shield" ? carry.Shield.Abduct : 0;
            double ownSwing = kind == "weapon" ? carry.Waist.Swing : kind == "shield" ? carry.Shield.Swing : 0;
            GaitArm free = own ? null : GaitFns.GaitArmOf(t, fighter, side, fighter.GaitRunShare ?? 1);
            double forward = free != null ? free.Forward : sign * RunGait(t, fighter).Swing * ownSwing;
            double flex = free != null ? free.Flex : ownFlex + amplitude * forward;
            double elbow = free != null ? free.Elbow : ownElbow;
            double abduct = free != null ? free.Abduct : ownAbduct;
            double[] along(double angle) => fighter.Vec.Add(fighter.Vec.Scale(spine, -JsMath.Cos(angle)), fighter.Vec.Scale(front, JsMath.Sin(angle)));
            double[] upper = fighter.Vec.Normalize(fighter.Vec.Add(along(flex), fighter.Vec.Scale(outward, JsMath.Sin(abduct))));
            double[] elbowAt = fighter.Vec.Add(shoulder, fighter.Vec.Scale(upper, L.UpperArm));
            double[] hand = fighter.Vec.Add(elbowAt, fighter.Vec.Scale(along(flex + elbow), L.ForearmToFist));
            if (!own) hand[2] -= sign * arms.Inward * Height(fighter) * Js.Max(0, forward);
            return hand;
        }

        /// <summary>blendStance(from, to, share) (physics.js:1506): `{ ...from }`, each of `to`'s keys eased from `from`'s (stagger from 1,
        /// else from `to`'s own where `from` has none) to `to`'s by `share`. `to`'s keys: its five numbers always, the optional ones where held;
        /// an object (`lunge`, `guard`) in `to` would be NaN in the source: a census gap.</summary>
        public static Stance BlendStance(Stance from, Stance to, double share, PoseRoom room = null)
        {
            if (to.Lunge != null || to.Guard != null) throw A2Pending.CensusGap("blendStance's `to` holding an object (lunge, guard)", "physics.js:1508");
            Stance blended = CopyStance(from, room);
            // (`for (const key of Object.keys(to))`: `to`'s keys in its order where it has a key log, each logged on the blend as it is set, a new
            // one last: engine-review RULING-6 R6.3. A `to` with no log, made by code not yet logged, as before: its numbers in the census' order.)
            JsKeyLog keys = ((IJsKeyLogged)to).KeyLog;
            if (keys != null)
            {
                for (int i = 0; i < keys.Count; i++) EaseKey(blended, from, to, keys.KeyAt(i), share);
                return blended;
            }
            blended.Blade = Ease(from.Blade, false, to.Blade, share);
            blended.Crouch = Ease(from.Crouch, false, to.Crouch, share);
            blended.Width = Ease(from.Width, false, to.Width, share);
            blended.Lean = Ease(from.Lean, false, to.Lean, share);
            blended.GuardHeight = Ease(from.GuardHeight, false, to.GuardHeight, share);
            if (to.Stagger.HasValue) blended.Stagger = Ease(from.Stagger, true, to.Stagger.Value, share);
            if (to.Even.HasValue) blended.Even = Ease(from.Even, false, to.Even.Value, share);
            if (to.Weight.HasValue) blended.Weight = Ease(from.Weight, false, to.Weight.Value, share);
            return blended;
        }

        /// <summary>One of `to`'s keys eased onto the blend (`out[key] = ...`), and logged there.</summary>
        private static void EaseKey(Stance blended, Stance from, Stance to, string key, double share)
        {
            switch (key)
            {
                case "blade": blended.Blade = Ease(from.Blade, false, to.Blade, share); break;
                case "crouch": blended.Crouch = Ease(from.Crouch, false, to.Crouch, share); break;
                case "width": blended.Width = Ease(from.Width, false, to.Width, share); break;
                case "lean": blended.Lean = Ease(from.Lean, false, to.Lean, share); break;
                case "guardHeight": blended.GuardHeight = Ease(from.GuardHeight, false, to.GuardHeight, share); break;
                case "stagger": blended.Stagger = Ease(from.Stagger, true, to.Stagger.Value, share); break;
                case "even": blended.Even = Ease(from.Even, false, to.Even.Value, share); break;
                case "weight": blended.Weight = Ease(from.Weight, false, to.Weight.Value, share); break;
                default: throw A2Pending.CensusGap("blendStance's `to` holding the key " + key, "physics.js:1508");
            }
            blended.JsSet(key);
        }

        /// <summary>
        /// blendStance(style.stance, style.stance.lunge, share) (physics.js:3522): `to` a style's lunge, the census Lunge (gen-moves reads
        /// STYLES' lunges into it, engine-review RULING-6), whose three keys a table lunge always holds, in its order: weight, crouch, lean.
        /// </summary>
        public static Stance BlendStance(Stance from, Lunge to, double share, PoseRoom room = null)
        {
            Stance blended = CopyStance(from, room);
            blended.Weight = Ease(from.Weight, false, to.Weight, share);
            blended.Crouch = Ease(from.Crouch, false, to.Crouch, share);
            blended.JsSet("crouch");
            blended.Lean = Ease(from.Lean, false, to.Lean, share);
            blended.JsSet("lean");
            return blended;
        }

        /// <summary>`(from[key] ?? (key === 'stagger' ? 1 : to[key])) * (1 - share) + to[key] * share`.</summary>
        private static double Ease(double? from, bool stagger, double to, double share) => (from ?? (stagger ? 1 : to)) * (1 - share) + to * share;

        /// <summary>`{ ...from }`: Stance.Copy, its key log copied (engine-review RULING-6 R6.3).</summary>
        private static Stance CopyStance(Stance from, PoseRoom room) => room != null ? room.Copy(from) : from.Copy();

        // ---- the half-sword ---------------------------------------------------------------------------------------------------------------

        /// <summary>halfGripped(fighter) (physics.js:1517) with his own weapon.</summary>
        public static bool HalfGripped(Fighter fighter) => HalfGripped(fighter, fighter.Weapon);

        /// <summary>halfGripped(fighter, weapon) (physics.js:1517): his off hand on the blade at the half-sword.</summary>
        public static bool HalfGripped(Fighter fighter, Weapon weapon)
        {
            if (weapon == null || !weapon.Held || weapon != fighter.Weapon || weapon.Spec.HalfSword == null) return false;
            if (fighter.Punch != null && fighter.Punch.Spec.HiltTruthy) return false;
            return fighter.Punch?.Spec.Half == true || fighter.HalfSword != null;
        }

        /// <summary>halfGuard(fighter, weapon) (physics.js:1529): the half-sword's guard between thrusts, or its low guard when his mind is on it.</summary>
        public static HandDir HalfGuard(Fighter fighter, Weapon weapon)
        {
            WeaponHalfSword grip = weapon.Spec.HalfSword;
            bool low = fighter.HalfSword?.Guard == "low" && grip.Low != null;
            double[] hand = low ? grip.Low.Guard.Hand : grip.Guard.Hand;
            double[] dir = low ? grip.Low.Guard.Dir : grip.Guard.Dir;
            return new HandDir(fighter.Vec.Scale(hand, Height(fighter)), fighter.Vec.Normalize(dir));
        }

        // ---- the weapon's intent ----------------------------------------------------------------------------------------------------------

        /// <summary>weaponIntent(world, fighter, intent) (physics.js:1535): the shield arm, the net, and the weapon's hands and blade on the intent.</summary>
        public static void WeaponIntent(World world, Fighter fighter, Intent intent)
        {
            Tables t = world.Tables;
            CfgWorld cfg = t.Config.World;
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            double H = Height(fighter);
            Punch punch = fighter.Punch;
            if (fighter.Shield != null && !(punch != null && punch.Spec.Limb.StartsWith("l", StringComparison.Ordinal)))
            {
                bool shieldBlocking = fighter.Defence?.Name == "shieldBlock";
                double[] guard = style.ShieldGuard ?? fighter.Vec.Of(0.3, 0.72, 0.05);
                double[] lineBlock = shieldBlocking ? ShieldOnLine(world, fighter, guard) : null;
                double[] pose = !shieldBlocking && !string.IsNullOrEmpty(fighter.ShieldPose) ? ShieldPoseOf(cfg.Shield, fighter.ShieldPose) : null;
                Hand(intent, "lHand", lineBlock ?? fighter.Vec.Scale(pose ?? (shieldBlocking ? fighter.Vec.Of(guard[0] + 0.1, guard[1] + 0.1, guard[2] - 0.03) : guard), H));
                // (at ease the shield hangs at his side)
                if (fighter.Rest > 0 && !shieldBlocking && pose == null) Hand(intent, "lHand", fighter.Vec.Lerp(intent.LHand, fighter.Vec.Scale(fighter.Vec.Of(0.12, 0.52, 0.17), H), fighter.Rest));
                if (fighter.ShieldOpen > world.Time) Hand(intent, "lHand", Fighters.ToLocal(fighter.Vec, fighter, fighter.Vec.Point(fighter.X, P.LHand)));
                intent.ShieldArm = "l";
                IntentFns.Key(intent, "shieldArm");
                if (fighter.RunPose > 0 && !shieldBlocking && punch == null) Hand(intent, "lHand", fighter.Vec.Lerp(intent.LHand, RunHand(t, fighter, "shield", "l"), fighter.RunPose.Value));
            }
            if (fighter.Net?.Held == true && style.NetGuard != null && fighter.Shield == null) Hand(intent, "lHand", fighter.Vec.Scale(style.NetGuard, H));
            Weapon weapon = fighter.Weapon;
            intent.BladeDir = null;
            intent.JsSet("bladeDir");
            IntentFns.KeyNull(intent, "bladeDir");
            intent.WeaponArms = null;
            intent.JsSet("weaponArms");
            IntentFns.KeyNull(intent, "weaponArms");
            intent.OffArm = null;
            intent.JsSet("offArm");
            IntentFns.KeyNull(intent, "offArm");
            if (weapon == null || !weapon.Held || style.WeaponGuard == null) return;
            Weapon off = fighter.OffWeapon != null && fighter.OffWeapon.Held ? fighter.OffWeapon : null;
            Punch stroke = Arms.StrokeOf(fighter, weapon);
            Punch offStroke = off != null ? Arms.StrokeOf(fighter, off) : null;
            bool blocking = fighter.Defence?.Name == "weaponBlock";
            Weapon blocker = !blocking ? null : off != null && !Extending(offStroke) ? off : !Extending(stroke) ? weapon : null;
            HandDir target;
            if (Extending(stroke)) target = StrokeTargets(world, fighter, weapon, stroke);
            else if (blocker == weapon)
            {
                target = InterceptBlock(world, fighter) ?? new HandDir(fighter.Vec.Scale(fighter.Vec.Of(0.2, 0.8, -0.08), H), fighter.Vec.Normalize(fighter.Vec.Of(0.15, 0.3, 1)));
            }
            else if (weapon.Spec.Ranged == true && Aiming(fighter, punch))
            {
                Fighter aimed = AimSet(fighter) ? FighterAt(world, fighter.AimAt) : null;
                HandDir held = aimed != null
                    ? Ranged.RaisedAim(t, fighter, Fighters.ToLocal(fighter.Vec, fighter, Arms.AimPoint(t, world.Memo, aimed, "body", null, fighter.Vec)), null, fighter.Vec)
                    : Weapons.GuardTargets(style, fighter.Body, fighter.Vec);
                target = punch?.Spec.Path == "aim" ? Ranged.AimTargets(world, fighter, punch, held) : held;
            }
            else target = HalfGripped(fighter, weapon) ? HalfGuard(fighter, weapon) : Weapons.GuardTargets(style, fighter.Body, fighter.Vec);
            if (fighter.RunPose > 0 && punch == null && !blocking) target = CarriedTargets(t, fighter, weapon, target);
            // (Standing at ease, no foe near: his weapon at his side. A bow or a long gun is held as he has it: not every man rests one the same way.)
            bool resting = fighter.Rest > 0 && punch == null && !blocking && weapon.Spec.Mounted != true && weapon.Spec.Turret == null && (weapon.Spec.Ranged != true || IsShaft(t, weapon)) && fighter.Mount == null;
            if (resting) target = RestTargets(t, fighter, weapon, target);
            string main = weapon.Main;
            if (weapon.Spec.Ranged == true && Aiming(fighter, punch))
            {
                if (weapon.Spec.Bow == true) target = Ranged.DrawBow(world, fighter, punch, target, intent);
                else if (weapon.Spec.Mounted == true)
                {
                    intent.TwoHanded = false;
                    IntentFns.Key(intent, "twoHanded");
                }
                else if (style.OneHandAim == true) Hand(intent, Fighters.HandKey(weapon.Off), fighter.Vec.Scale(fighter.Vec.Of(-0.14, 0.52, weapon.Off == "l" ? 0.06 : -0.06), H));
                else Hand(intent, Fighters.HandKey(weapon.Off), fighter.Vec.Add(target.Hand, fighter.Vec.Scale(t.Shot.SupportGrip, H)));
            }
            else if (weapon.Spec.Bow == true)
            {
                weapon.Draw = 0;
                weapon.JsSet("draw");
            }
            // (Marching at ease he holds a long weapon in the one hand, upright by that shoulder, and the other swings with his step.)
            // (Settling to his ease he lets go with the other hand FIRST and then brings the weapon to his side; waking, the other hand takes hold again when it is half way back. Before,
            // both hands stayed on it through the first half of the way: the weapon went to the main hand's side and upright with the other hand still asked along it, for a heavy spear
            // half a metre behind the main hand and so behind his own back, and the lancers set down facing an enemy 40 m off tipped over backwards in the first second.)
            bool eased = resting && (fighter.Rest > 0.5 || fighter.Settling);
            bool marching = fighter.RunPose > 0.5 && punch == null && !blocking && (Marching(t, fighter, weapon) || LetsGo(weapon, fighter.Slopes)) || eased;
            if (weapon.Spec.LeadAhead == true && !marching)
            {
                target = new HandDir(fighter.Vec.Sub(target.Hand, fighter.Vec.Scale(target.Dir, N(weapon.Spec.Spacing) * t.Weapons.LeadGrip.RearShare * PoleGrip.OffHandSide(weapon))), target.Dir);
            }
            bool atWaist = LetsGo(weapon, N(fighter.RunPose)) && punch == null && !blocking && CarryKind(t, weapon.Spec) == "waist";
            bool oneHanded = atWaist || marching || weapon.Spec.Hands == "one"
                || (weapon.Spec.Hands == "hybrid" && (fighter.Net?.Held == true || (punch?.Spec.Path == "blade" && punch.Spec.Grip == "one" && punch.T <= N(punch.Spec.ExtendUntil))));
            weapon.Half = !oneHanded && HalfGripped(fighter, weapon);
            double offAlong = oneHanded ? 0 : N(Weapons.OffHandAlong(weapon.Spec, weapon.Half.Value, stroke?.Spec)) * PoleGrip.OffHandSide(weapon);
            // (Where the weapon IS, turned as fast as his arms turn it, not where it is asked to point: the other hand goes with it.)
            double[] lies = oneHanded || weapon.Dir == null ? target.Dir : Lies(fighter, weapon, target.Dir, world.LastDt);
            bool handBlow = BlowOfTheHand(punch) && (IntentFns.Hand(intent, Fighters.HandKey(main)) != null || off == null && IntentFns.Hand(intent, Fighters.HandKey(weapon.Off)) != null);
            double[] otherHand = handBlow ? IntentFns.Hand(intent, Fighters.HandKey(weapon.Off)) : null;
            if (handBlow) target = CarriedByTheBlow(fighter, IntentFns.Hand(intent, Fighters.HandKey(main)), otherHand, target, lies, oneHanded ? 0 : offAlong);
            if (!oneHanded && stroke == null && !Aiming(fighter, punch)) target = WithinBothArms(t, fighter, weapon, target, lies, offAlong);
            Hand(intent, Fighters.HandKey(main), target.Hand);
            intent.BladeDir = target.Dir;
            IntentFns.Key(intent, "bladeDir");
            if (weapon.Spec.Turret != null)
            {
                bool aiming = weapon.Spec.Ranged == true && Aiming(fighter, punch);
                Fighter shotAt = punch?.Spec.Path == "aim" ? FighterAt(world, punch.Target) : null;
                double[] aimedAt = shotAt != null ? Arms.AimPoint(t, world.Memo, shotAt, punch.Zone)
                    : punch?.Spec.Path == "aim" && punch.Aim != null ? Fighters.ToWorld(fighter, punch.Aim)
                    : FighterAt(world, fighter.AimAt) != null ? Arms.AimPoint(t, world.Memo, FighterAt(world, fighter.AimAt), "body")
                    : null;
                weapon.TurretMark = aiming ? aimedAt : null;
                weapon.JsSet("turretMark");
                if (weapon.Turret?.Receiver != null) Hand(intent, Fighters.HandKey(main), Fighters.ToLocal(fighter.Vec, fighter, weapon.Turret.Receiver));
            }
            intent.TwoHanded = !oneHanded;
            IntentFns.Key(intent, "twoHanded");
            if (!oneHanded)
            {
                Hand(intent, Fighters.HandKey(weapon.Off), fighter.Vec.Add(target.Hand, fighter.Vec.Scale(lies, offAlong)));
            }
            bool free = oneHanded && off == null && fighter.Shield == null && fighter.Net?.Held != true;
            bool alone = free && weapon.Spec.Ranged != true;
            if (alone && !eased && !handBlow) HeldOut(world, fighter, weapon, intent, style, stroke, blocker == weapon);
            // (A bow or a gun in one hand and nothing levelled: the other hand is as free as a swordsman's.)
            else if (free && !Aiming(fighter, punch)) RestOffHand(world, fighter, weapon, intent);
            double[] counter = punch?.Spec.CounterArm;
            if (counter != null && oneHanded && off == null && fighter.Shield == null && fighter.Net?.Held != true && punch.T < N(punch.Spec.Duration))
            {
                MoveSpec spec = punch.Spec;
                double outShare = punch.T < N(spec.ExtendUntil)
                    ? Js.Min(1, punch.T / N(spec.ExtendUntil))
                    : 1 - (punch.T - N(spec.ExtendUntil)) / (N(spec.Duration) - N(spec.ExtendUntil));
                double[] flung = fighter.Vec.Scale(new[] { counter[0], counter[1], weapon.Off == "l" ? counter[2] : -counter[2] }, H);
                string offKey = Fighters.HandKey(weapon.Off);
                double[] had = IntentFns.Hand(intent, offKey);
                Hand(intent, offKey, had != null ? fighter.Vec.Lerp(had, flung, JsMath.Sin(outShare * Math.PI * 0.5)) : flung);
            }
            if (fighter.Reloading == true && weapon.Spec.Shot != null && !weapon.Loaded && punch == null)
            {
                Reload(world, fighter, weapon, intent, H, main);
                return;
            }
            intent.WeaponArms = fighter.Room.Arms(main, oneHanded ? null : weapon.Off);
            IntentFns.Key(intent, "weaponArms");
            intent.WeaponReach = style.WeaponGuard.Reach;
            IntentFns.Key(intent, "weaponReach");
            if (fighter.RunPose > 0 && punch == null && !blocking)
            {
                double runPose = fighter.RunPose.Value;
                intent.WeaponReach = (intent.WeaponReach ?? t.Pose.Pose.WeaponReach) * (1 - runPose) + cfg.RunMode.Carry.Reach * runPose;
                IntentFns.Key(intent, "weaponReach");
            }
            else if (resting)
            {
                intent.WeaponReach = (intent.WeaponReach ?? t.Pose.Pose.WeaponReach) * (1 - fighter.Rest) + cfg.RunMode.Carry.Reach * fighter.Rest;
                IntentFns.Key(intent, "weaponReach");
            }
            intent.PolearmRear = weapon.Spec.LeadAhead == true && !oneHanded ? main : null;
            intent.JsSet("polearmRear");
            IntentFns.Key(intent, "polearmRear");
            intent.WindingUp = stroke != null && (stroke.Load > 0 || stroke.T < N(stroke.Spec.Windup));
            IntentFns.Key(intent, "windingUp");
            intent.Swinging = stroke != null && intent.WindingUp != true && stroke.T <= N(stroke.Spec.ExtendUntil);
            IntentFns.Key(intent, "swinging");
            if (off != null) OffBladeIntent(world, fighter, intent, off, offStroke, blocker == off);
            if (off != null && otherHand != null && offStroke == null) Hand(intent, Fighters.HandKey(weapon.Off), otherHand);
        }

        /// <summary>Which way the weapon will lie (local) at the end of this step, turning as it turns now, no further than where it is asked to point.</summary>
        private static double[] Lies(Fighter fighter, Weapon weapon, double[] asked, double dt)
        {
            double[] now = fighter.Vec.YawRotate(weapon.Dir[0], weapon.Dir[1], weapon.Dir[2], -fighter.Yaw);
            double left = JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(now, asked)))), turns = V3.Length(weapon.Spin) * dt;
            if (!(left > 1e-4) || !(turns > 1e-4)) return now;
            double share = Js.Min(1, turns / left);
            if (share >= 1) return asked;
            // (along the arc between the two; near opposite ways it has none of its own, and the next step tells more)
            double sine = JsMath.Sin(left);
            if (sine < 1e-3) return now;
            return fighter.Vec.Add(fighter.Vec.Scale(now, JsMath.Sin((1 - share) * left) / sine), fighter.Vec.Scale(asked, JsMath.Sin(share * left) / sine));
        }

        /// <summary>Whether this is a blow of a hand itself still going out (a shove, a palm, a fist), not of the weapon or the shield in it.</summary>
        private static bool BlowOfTheHand(Punch punch) => punch != null && punch.Spec.Path != "blade" && punch.Spec.Path != "aim" && punch.Spec.Bash != true && punch.Spec.Limb != null
            && punch.Spec.Limb.EndsWith("Hand", StringComparison.Ordinal) && Extending(punch);

        /// <summary>How much of its guard's forward pointing a weapon keeps in a shove, and how far up it is turned: out from between the two men.</summary>
        private const double ShovesAhead = 0.3, ShovesUp = 0.8;

        /// <summary>
        /// A blow of the hands with a weapon in them (the shove at a guard held, a palm, a fist): the weapon goes where the blow sends the hands, turned up out of the way, and in both hands the
        /// middle of its grip is on the mark. Before, his guard asked the hands back where they were: no shove with a weapon in the hands ever went out, 91 of 97 touched nothing.
        /// </summary>
        private static HandDir CarriedByTheBlow(Fighter fighter, double[] main, double[] other, HandDir target, double[] lies, double offAlong)
        {
            double[] hand = target.Hand;
            if (offAlong == 0) hand = main ?? hand;
            else if (main != null && other != null) hand = fighter.Vec.Sub(fighter.Vec.Lerp(main, other, 0.5), fighter.Vec.Scale(lies, offAlong / 2));
            else if (main != null) hand = main;
            else if (other != null) hand = fighter.Vec.Sub(other, fighter.Vec.Scale(lies, offAlong));
            return new HandDir(hand, fighter.Vec.Normalize(fighter.Vec.Of(target.Dir[0] * ShovesAhead, Js.Max(ShovesUp, target.Dir[1]), target.Dir[2])));
        }

        /// <summary>Whether, eased this far (0..1) into a carry of one hand, he has let go with the other: past the middle, and on till well back before it (or a share that hangs there flickers).</summary>
        private static bool LetsGo(Weapon weapon, double share) => share > (weapon.TwoHanded ? 0.6 : 0.4);

        /// <summary>weaponIntent's `extending(s)`: a stroke still going out (a couched point to the move's end).</summary>
        private static bool Extending(Punch s) => s != null && s.T <= (s.Spec.Couched != null ? N(s.Spec.Duration) : N(s.Spec.ExtendUntil));

        /// <summary>`WORLD.shield[fighter.shieldPose]` (a testudo's wall or roof); any other key is one the census never saw.</summary>
        private static double[] ShieldPoseOf(CfgWorldShield shield, string pose)
        {
            switch (pose)
            {
                case "wall": return shield.Wall;
                case "roof": return shield.Roof;
                default: throw A2Pending.CensusGap("WORLD.shield['" + pose + "'] as a shield pose", "physics.js:1546");
            }
        }

        /// <summary>weaponIntent's reloading tail (physics.js:1621-1667): the gun held as its reload says, the support hand on the load.</summary>
        private static void Reload(World world, Fighter fighter, Weapon weapon, Intent intent, double H, string main)
        {
            Tables t = world.Tables;
            LongGunTable longGun = t.Shot.LongGun;
            string kind = Ranged.ReloadKind(weapon.Spec.Shot);
            // (`weapon.reloaded ?? 0`: the census's Weapon.Reloaded is a plain double, always held, so the `?? 0` never shows: REVIEW-3 G8.)
            double stroke = 0.5 - 0.5 * JsMath.Cos(2 * Math.PI * longGun.RamPerSecond * weapon.Reloaded);
            string offKey = Fighters.HandKey(weapon.Off);
            HandDir target;
            if (kind == "magazine" || kind == "tube")
            {
                StagedLoad load = kind == "magazine" ? t.Shot.MagazineChange : t.Shot.TubeLoad;
                WeaponShot shot = weapon.Spec.Shot;
                double done = weapon.Reloaded;
                double phase = kind == "magazine" ? Js.Min(1, done / N(shot.ReloadSeconds)) : (done / (N(shot.ReloadSeconds) / (shot.Rounds ?? 1))) % 1;
                target = new HandDir(fighter.Vec.Scale(load.Hand, H), fighter.Vec.Normalize(load.Dir));
                Hand(intent, offKey, Ranged.LoadStop(load, phase, target.Hand, target.Dir, weapon.Off == "l" ? 1 : -1, H));
            }
            else if (kind == "span")
            {
                target = new HandDir(fighter.Vec.Scale(longGun.SpanHand, H), fighter.Vec.Normalize(longGun.SpanDir));
                Hand(intent, offKey, fighter.Vec.Add(target.Hand, fighter.Vec.Scale(target.Dir, longGun.SpanFrom - longGun.SpanStroke * stroke)));
            }
            else if (kind == "cylinder")
            {
                CylinderLoadTable load = t.Shot.CylinderLoad;
                target = new HandDir(fighter.Vec.Scale(load.Hand, H), fighter.Vec.Normalize(load.Dir));
                double perChamber = N(weapon.Spec.Shot.ReloadSeconds) / (weapon.Spec.Shot.Rounds ?? 1);
                double phase = (weapon.Reloaded / perChamber) % 1;
                double[] pouch = fighter.Vec.Scale(load.Pouch, H);
                double[] mouth = fighter.Vec.Add(fighter.Vec.Add(target.Hand, fighter.Vec.Scale(target.Dir, load.Mouth[0])), fighter.Vec.Of(0, load.Mouth[1], 0));
                double[] rammer = fighter.Vec.Add(fighter.Vec.Add(target.Hand, fighter.Vec.Scale(target.Dir, load.Rammer[0])), fighter.Vec.Of(0, load.Rammer[1], 0));
                double ease(double value) => value * value * (3 - 2 * value);
                double toMouth = load.Phases[0];
                double toRammer = load.Phases[1];
                double back = load.Phases[2];
                double[] offHand = phase < toMouth ? fighter.Vec.Lerp(pouch, mouth, ease(phase / toMouth))
                    : phase < toRammer ? fighter.Vec.Lerp(mouth, rammer, ease((phase - toMouth) / (toRammer - toMouth)))
                    : phase < back ? rammer
                    : fighter.Vec.Lerp(rammer, pouch, ease((phase - back) / (1 - back)));
                Hand(intent, offKey, offHand);
            }
            else
            {
                bool pistol = weapon.Spec.Hands == "one";
                target = new HandDir(fighter.Vec.Scale(pistol ? longGun.PistolReloadHand : longGun.ReloadHand, H), fighter.Vec.Of(0.08, 1, 0));
                double rod = pistol ? N(weapon.Spec.Length) / longGun.RamFrom : 1;
                Hand(intent, offKey, fighter.Vec.Add(target.Hand, fighter.Vec.Scale(target.Dir, (longGun.RamFrom + longGun.RamStroke * stroke) * rod)));
            }
            Hand(intent, Fighters.HandKey(main), target.Hand);
            intent.BladeDir = target.Dir;
            IntentFns.Key(intent, "bladeDir");
            intent.TwoHanded = false;
            IntentFns.Key(intent, "twoHanded");
            intent.WeaponArms = fighter.Room.Arms(main, null);
            IntentFns.Key(intent, "weaponArms");
            intent.PolearmRear = null;
            intent.JsSet("polearmRear");
            IntentFns.KeyNull(intent, "polearmRear");
            intent.WeaponReach = null;
            intent.JsSet("weaponReach");
            IntentFns.KeyNull(intent, "weaponReach");
            intent.WindingUp = false;
            IntentFns.Key(intent, "windingUp");
        }

        /// <summary>heldOut(fighter, weapon, intent, style, stroke, blocking) (physics.js:1697): a one-handed blade held out alone, as this body
        /// holds it (stancefit.js armHold), and the free hand at its style's guard, a counterweight to the sword hand.</summary>
        public static void HeldOut(World world, Fighter fighter, Weapon weapon, Intent intent, StyleSpec style, Punch stroke, bool blocking)
        {
            double H = Height(fighter);
            CfgWorldHeldOut spec = world.Tables.Config.World.HeldOut;
            StanceFitTable fit = IntentFns.StanceFit(world);
            string main = Fighters.HandKey(weapon.Main);
            HandDir guard = Weapons.GuardTargets(style, fighter.Body, fighter.Vec);
            bool steady = stroke == null && !blocking && !JsTruth.Of(fighter.RunPose);
            // (armHold's heldKg defaults to 0: an undefined mass passed is 0.)
            double swordHold = StanceFitFns.ArmHold(fit, fighter.Body, weapon.Spec.Mass ?? 0, fighter.Stamina);
            if (steady && swordHold < 1)
            {
                double mainSign = weapon.Main == "l" ? 1 : -1;
                double[] rest = fighter.Vec.Scale(fighter.Vec.Of(spec.Rest[0], spec.Rest[1], spec.Rest[2] * mainSign), H);
                Hand(intent, main, fighter.Vec.Lerp(rest, IntentFns.Hand(intent, main), swordHold));
                intent.BladeDir = fighter.Vec.Normalize(fighter.Vec.Lerp(spec.RestDir, intent.BladeDir, swordHold));
                IntentFns.Key(intent, "bladeDir");
            }
            StyleOffGuard offGuard = style.OffGuard;
            if (offGuard == null)
            {
                RestOffHand(world, fighter, weapon, intent);
                return;
            }
            if (fighter.RunPose > 0.5) return;
            double sign = weapon.Off == "l" ? 1 : -1;
            double[] own = fighter.Vec.Scale(fighter.Vec.Of(offGuard.Hand[0], offGuard.Hand[1], offGuard.Hand[2] * sign), H);
            double[] offRest = fighter.Vec.Scale(fighter.Vec.Of(spec.OffRest[0], spec.OffRest[1], spec.OffRest[2] * sign), H);
            double hold = StanceFitFns.ArmHold(fit, fighter.Body, 0, fighter.Stamina);
            double[] hand = fighter.Vec.Lerp(offRest, own, hold);
            double[] mainHand = IntentFns.Hand(intent, main);
            if (mainHand != null)
            {
                double[] outward = fighter.Vec.Sub(mainHand, guard.Hand);
                hand = fighter.Vec.Add(hand, fighter.Vec.Scale(fighter.Vec.Of(outward[0], 0, outward[2]), -(offGuard.Counter ?? 0)));
            }
            Hand(intent, Fighters.HandKey(weapon.Off), hand);
        }

        /// <summary>
        /// The hand that holds nothing, of a man with a weapon in the other and no school that places it (StyleSpec.OffGuard): low at his side by
        /// his hip (WORLD.heldOut.offRest), where a quiver or a scabbard hangs, unless something has asked for it already (a blow of its own, a
        /// grip, a wound covered, a thing picked up). Left with no place, the pose gave it the fist-fighter's guard by his chin (Pose.DesiredPose's
        /// own default, which is a boxer's): that is for a man who fights with his hands.
        /// </summary>
        private static void RestOffHand(World world, Fighter fighter, Weapon weapon, Intent intent)
        {
            if (fighter.RunPose > 0.5) return;
            string key = Fighters.HandKey(weapon.Off);
            if (IntentFns.Hand(intent, key) != null) return;
            double[] rest = world.Tables.Config.World.HeldOut.OffRest;
            double[] at = fighter.Vec.Scale(fighter.Vec.Of(rest[0], rest[1], rest[2] * (weapon.Off == "l" ? 1 : -1)), Height(fighter));
            // (By his hip in his guard; as he comes to his ease it hangs: IntentFns.Hanging.)
            if (fighter.Rest > 0) at = fighter.Vec.Lerp(at, IntentFns.Hanging(fighter, weapon.Off, at), fighter.Rest);
            Hand(intent, key, at);
            // (The figure is a standing man's: where his hips are asked lower, the hand goes with them, IntentFns.HandsAtHisSide.)
            fighter.Room.AtSide(weapon.Off, at, 1);
        }

        /// <summary>strokeTargets(fighter, weapon, stroke) (physics.js:1725): the hand and blade direction (local) a stroke wants now.</summary>
        public static HandDir StrokeTargets(World world, Fighter fighter, Weapon weapon, Punch stroke)
        {
            double t = stroke.Load > 0 ? 0 : Js.Max(0, stroke.T);
            double[] low = fighter.Mount == null && JsTruth.Of(stroke.Low) && JsTruth.Of(fighter.LowStrike) ? IntentFns.StoopShift(world, fighter, ((LowStrikeState)fighter.LowStrike.Object).Stoop) : null;
            double[] shift = fighter.Mount != null && stroke.Spec.Couched == null ? fighter.Seated?.Reach?.Shift : low;
            if ((fighter.Mount != null || JsTruth.Of(stroke.Low)) && stroke.Spec.Mode != "thrust") return PitchedSwing(world, fighter, weapon, stroke, t, shift);
            HandDir target = Weapons.BladeTargets(world.Memo.Weapons, stroke.Spec, t, shift != null ? fighter.Vec.Sub(stroke.Aim, shift) : stroke.Aim, fighter.Body, weapon.Spec);
            if (shift != null) target.Hand = fighter.Vec.Add(target.Hand, shift);
            if (stroke.Spec.Mode == "thrust" && t >= N(stroke.Spec.Windup))
            {
                double[] line = fighter.Vec.Normalize(fighter.Vec.Sub(stroke.Aim, Fighters.ToLocal(fighter.Vec, fighter, fighter.Vec.Point(fighter.X, Fighters.ParticleIndex(world.Tables, Fighters.HandKey(weapon.Main))))));
                if (stroke.Spec.Couched != null)
                {
                    if (stroke.Driven != true || stroke.Line == null || fighter.Mount != null) stroke.Line = Kept(fighter.Mount != null ? line : WithinSwing(line, N(stroke.Spec.Couched.Swing)));
                    target.Dir = stroke.Line;
                }
                else target.Dir = stroke.Spec.HiltTruthy ? fighter.Vec.Scale(line, -1) : line;
            }
            return target;
        }

        /// <summary>pitchedSwing(fighter, weapon, stroke, t, shift = null) (physics.js:1762): a swing at a mark further below the shoulder, made as
        /// at the usual angle (WORLD.mount.swingPitch) and turned down about the shoulder to the real one.</summary>
        public static HandDir PitchedSwing(World world, Fighter fighter, Weapon weapon, Punch stroke, double t, double[] shift = null)
        {
            Tables tables = world.Tables;
            double[] moved = shift ?? new double[] { 0, 0, 0 };
            double[] shoulder = V3.Sub(fighter.Desired[Fighters.ParticleIndex(tables, weapon.Main + "Shoulder")], moved);
            double[] aim = V3.Sub(stroke.Aim, moved);
            double[] toAim = V3.Sub(aim, shoulder);
            double level = JsMath.Hypot(toAim[0], toAim[2]);
            double delta = JsMath.Atan2(-toAim[1], level) - tables.Config.World.Mount.SwingPitch;
            if (delta <= 0 || level < 1e-6)
            {
                HandDir flat = Weapons.BladeTargets(world.Memo.Weapons, CloseCut(tables, fighter, weapon, stroke.Spec, aim, V3.Length(toAim)), t, aim, fighter.Body, weapon.Spec);
                return new HandDir(V3.Add(flat.Hand, moved), flat.Dir);
            }
            double[] axis = V3.Cross(new double[] { 0, 1, 0 }, new[] { toAim[0] / level, 0, toAim[2] / level });
            // (rotateAbout gives `v` itself, unnormalised, for an angle under 1e-9: every turn by -delta. Ported as it is: findings/a2.md.)
            Func<double[], double, double[]> turn = (v, angle) => V3.Scale(WeaponPose.RotateAbout(v, axis, angle), V3.Length(v));
            double[] virtualAim = V3.Add(shoulder, turn(toAim, -delta));
            HandDir target = Weapons.BladeTargets(world.Memo.Weapons, CloseCut(tables, fighter, weapon, stroke.Spec, virtualAim, V3.Length(toAim)), t, virtualAim, fighter.Body, weapon.Spec);
            return new HandDir(V3.Add(V3.Add(shoulder, turn(V3.Sub(target.Hand, shoulder), delta)), moved), turn(target.Dir, delta));
        }

        /// <summary>closeCut(fighter, weapon, move, aim, distance) (physics.js:1786): from the saddle at a man nearer than a cut is made at, the
        /// move's path drawn in toward him (a copy, `{ ...move, from, to }`); the move as it is otherwise, and on foot.</summary>
        public static MoveSpec CloseCut(Tables t, Fighter fighter, Weapon weapon, MoveSpec move, double[] aim, double distance)
        {
            if (fighter.Mount == null) return move;
            CfgWorldMount mount = t.Config.World.Mount;
            WeaponSpec spec = weapon.Spec;
            Lengths L = fighter.Body.Lengths;
            double share = Weapons.ContactShare(move, spec);
            double made = mount.Reach.Easy * (L.UpperArm + L.ForearmToFist) + N(spec.Length) * share;
            double near = Js.Max(mount.CloseCut.Least, distance / made);
            if (near >= 1) return move;
            double H = Height(fighter);
            double[] middleDir = move.Mid != null ? V3.Normalize(move.Mid) : Weapons.SlerpDir(V3.Normalize(move.From.Dir), V3.Normalize(move.To.Dir), 0.5);
            double[] middle = V3.Scale(V3.Sub(aim, V3.Scale(middleDir, N(spec.Length) * share)), 1 / H);
            Func<double[], double[]> pull = hand => V3.Add(middle, V3.Scale(V3.Sub(hand, middle), near));
            MoveSpec drawn = move.Copy();
            MovePlace from = move.From.Copy();
            from.Hand = pull(move.From.Hand);
            MovePlace to = move.To.Copy();
            to.Hand = pull(move.To.Hand);
            drawn.From = from;
            drawn.To = to;
            return drawn;
        }

        /// <summary>withinSwing(line, swing) (physics.js:1806): a couched line kept within `swing` rad of straight ahead.</summary>
        public static double[] WithinSwing(double[] line, double swing)
        {
            double yaw = JsMath.Atan2(line[2], line[0]);
            if (Math.Abs(yaw) <= swing) return line;
            double level = JsMath.Hypot(line[0], line[2]);
            double held = Js.Sign(yaw) * swing;
            return new[] { JsMath.Cos(held) * level, line[1], JsMath.Sin(held) * level };
        }

        /// <summary>offBladeIntent(world, fighter, intent, off, stroke, blocking) (physics.js:1820): the off hand's blade, along its stroke, across
        /// a blow's line, or at its guard.</summary>
        public static void OffBladeIntent(World world, Fighter fighter, Intent intent, Weapon off, Punch stroke, bool blocking)
        {
            double H = Height(fighter);
            bool extending = stroke != null && (stroke.T <= N(stroke.Spec.ExtendUntil) || (stroke.Spec.Holds == true && stroke.T <= N(stroke.Spec.Duration)));
            HandDir target;
            if (extending) target = StrokeTargets(world, fighter, off, stroke);
            else if (blocking) target = InterceptBlock(world, fighter, off) ?? new HandDir(fighter.Vec.Scale(fighter.Vec.Of(0.2, 0.8, 0.08), H), fighter.Vec.Normalize(fighter.Vec.Of(0.15, 0.3, -1)));
            else target = Arms.OffGuardTargets(Arms.StyleOf(world.Tables, fighter.Style), fighter.Body);
            Hand(intent, Fighters.HandKey(off.Main), target.Hand);
            intent.OffArm = off.Main;
            IntentFns.Key(intent, "offArm");
            intent.OffBladeDir = target.Dir;
            IntentFns.Key(intent, "offBladeDir");
            List<string> arms = fighter.Room.ArmsAnd(intent.WeaponArms, off.Main);
            intent.WeaponArms = arms;
            IntentFns.Key(intent, "weaponArms");
            intent.OffWindingUp = extending && (stroke.Load > 0 || stroke.T < N(stroke.Spec.Windup));
            IntentFns.Key(intent, "offWindingUp");
            intent.OffSwinging = extending && intent.OffWindingUp != true;
            IntentFns.Key(intent, "offSwinging");
        }

        /// <summary>pairedGun(world, fighter, intent, dt) (physics.js:1850): a second forearm gun (a style's `paired`) on a man of its own, fired
        /// as it settles on him.</summary>
        public static void PairedGun(World world, Fighter fighter, Intent intent, double dt)
        {
            Tables t = world.Tables;
            StylePaired paired = Arms.StyleOf(t, fighter.Style)?.Paired;
            if (paired == null) return;
            PairedGunOf(world, fighter, intent, dt, paired);
        }

        // (apart, for its closures: they are made only for a man with a paired gun)
        private static void PairedGunOf(World world, Fighter fighter, Intent intent, double dt, StylePaired paired)
        {
            Tables t = world.Tables;
            if (fighter.Paired?.Weapon.Kind != paired.Weapon)
            {
                fighter.Paired = new Paired { Weapon = Weapons.CreateWeapon(t, paired.Weapon), Wait = N(paired.Every) / 2 };
                fighter.JsSet("paired");
            }
            Paired gun = fighter.Paired;
            gun.Wait = Js.Max(0, gun.Wait - dt);
            gun.Target = null;
            Weapon weapon = fighter.Weapon;
            Punch punch = fighter.Punch;
            bool aiming = weapon != null && weapon.Held && weapon.Spec.Ranged == true && Aiming(fighter, punch);
            Fighter first = aiming ? FighterAt(world, punch?.Spec.Path == "aim" ? punch.Target : fighter.AimAt) : null;
            if (first == null || first.State == "out" || fighter.State != "up") return;
            double[] from = Point(fighter.X, P.Pelvis);
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            Func<Fighter, double[]> away = other =>
            {
                double[] to = Point(other.X, P.Pelvis);
                return new[] { to[0] - from[0], to[2] - from[2] };
            };
            Func<Fighter, bool> inReach = other =>
            {
                double[] xz = away(other);
                double distance = JsMath.Hypot(xz[0], xz[1]);
                return distance <= N(paired.Within) && (facing[0] * xz[0] + facing[2] * xz[1]) / Js.Max(1e-6, distance) >= JsMath.Cos(paired.Arc ?? Math.PI);
            };
            Fighter target = null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other == first || other.Corner == fighter.Corner || other.State != "up" || !inReach(other)) continue;
                if (target == null)
                {
                    target = other;
                    continue;
                }
                double[] mine = away(other);
                double[] theirs = away(target);
                if (JsMath.Hypot(mine[0], mine[1]) < JsMath.Hypot(theirs[0], theirs[1])) target = other;
            }
            if (target == null) target = inReach(first) ? first : null;
            if (target == null) return;
            gun.Target = target.Id;
            double[] mark = Arms.AimPoint(t, world.Memo, target, "body");
            string side = gun.Weapon.Main;
            Hand(intent, Fighters.HandKey(side), Ranged.RaisedAim(t, fighter, Fighters.ToLocal(fighter, mark), gun.Weapon).Hand);
            double[] hand = Point(fighter.X, Fighters.ParticleIndex(t, Fighters.HandKey(side)));
            gun.Weapon.Dir = V3.Normalize(V3.Sub(hand, Point(fighter.X, Fighters.ParticleIndex(t, side + "Elbow"))));
            gun.Weapon.JsSet("dir");
            if (gun.Wait > 0 || V3.Dot(gun.Weapon.Dir, V3.Normalize(V3.Sub(mark, hand))) < JsMath.Cos(N(paired.Settled))) return;
            Ranged.Fire(world, fighter, gun.Weapon, mark, target.Id);
            gun.Wait = N(paired.Every);
        }
    }
}
