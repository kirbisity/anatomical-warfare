using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B9r: test/robodogs.test.js (515af919), its six cases with their set-ups, assertions and tolerances as the JS has them: a leg cut off at
    /// the hip and the robot down (severMountLeg, harmHorse's robot `harm`), its run and turn, its jump (mountJump, stepMountJump, startJump on
    /// its back), a low wall jumped and a high one pulled up for, the turret laid by its motors (stepTurret, turretLaid) and its recoil
    /// (turretRecoil). All six pass under `node --test test/robodogs.test.js` at 515af919. Not ported here, as they are another module's:
    /// machinefx.js (machineFxCreate, machineFxFor, machineFxHear, MACHINE_FX.sound: the sparks the view hears where a stump shorts out and
    /// where the robot dies, test lines 61-66 and 71-76), which no C# port holds; every assertion on the sim beside them is here.
    /// </summary>
    public class RobotDogsPortedTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static readonly string[] Dogs = { "dogGo2", "dogSpot", "dogVision60" };

        private const double Dt = 1.0 / 60;

        private sealed class FieldWorld
        {
            public World World;
            public Fighter Core;
            public Fighter Man;
            public Horse Horse;
        }

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static World Made(BodyInputs red, BodyInputs blue, uint seed, Arena arena) =>
            Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = red, Corner = "red" }, new WorldEntry { Inputs = blue, Corner = "blue" } },
                new WorldOptions { Seed = seed, Arena = arena, KitLevel = _ => 0 });

        /// <summary>robodogs.test.js:15 field: a robot dog and a man far off (or at `apart` m), on open ground.</summary>
        private static FieldWorld Field(string key, double apart = 60, string foe = "street", uint seed = 1)
        {
            World world = Made(Preset(key), Preset(foe), seed, new Arena { HalfX = 40, HalfZ = 40 });
            Fighter core = world.Fighters[0], man = world.Fighters[1];
            Mounted.PlaceMounted(world, core, -apart / 2, 0, 0);
            Shift(man, apart / 2 - man.X[P.Pelvis * 3], -man.X[P.Pelvis * 3 + 2]);
            return new FieldWorld { World = world, Core = core, Man = man, Horse = core.Mount };
        }

        /// <summary>robodogs.test.js:24 shift: a man moved bodily (his particles and their last places together: no speed given him).</summary>
        private static void Shift(Fighter fighter, double dx, double dz)
        {
            for (int index = 0; index < fighter.X.Length; index += 3)
            {
                fighter.X[index] += dx;
                fighter.Prev[index] += dx;
                fighter.X[index + 2] += dz;
                fighter.Prev[index + 2] += dz;
            }
            fighter.Root[0] += dx;
            fighter.Root[1] += dz;
        }

        /// <summary>robodogs.test.js:36 hold.</summary>
        private static void Hold(Horse horse, double heading, double speed)
        {
            horse.Goal = new Goal { Heading = heading, Speed = speed };
            horse.GoalAt = double.PositiveInfinity;
        }

        private static double Wrap(double angle) => JsMath.Atan2(JsMath.Sin(angle), JsMath.Cos(angle));

        private static void Advance(World world, double seconds, Think think = null) => Engine.Sim.Advance(world, seconds, think);

        private static double Hypot(double[] v) => JsMath.Hypot(v[0], v[1], v[2]);

        /// <summary>JS `string.replace(pattern, with)` of a string pattern: its first occurrence only.</summary>
        private static string ReplaceFirst(string text, string pattern, string with)
        {
            int at = text.IndexOf(pattern, StringComparison.Ordinal);
            return at < 0 ? text : text.Substring(0, at) + with + text.Substring(at + pattern.Length);
        }

        // test/robodogs.test.js:43
        [Test]
        public void ALegCutOffAtTheHipShortsOutThereAndItGoesDown_DownItShortsOutThroughItsOwnBody()
        {
            FieldWorld field = Field("dogVision60");
            World world = field.World;
            Fighter core = field.Core;
            Horse horse = field.Horse;
            world.Ear = new Ear { X = 0, Z = 0, Radius = 200 };
            Capsule leg = horse.Capsules.Find(capsule => capsule.Key == "lFore");
            var hit = new SimEvent { Time = 0, Kind = "horseHit", Normal = new double[] { 0, 0, 1 }, Effects = new List<string>() };
            RobotDog spec = (RobotDog)horse.Spec;
            Mounted.HarmHorse(world, horse, leg, 0, spec.Harm.LegSever * 0.9, 0, hit);
            Assert.That(horse.Severed == null, Is.True, "short of its sever: no leg off");
            Mounted.HarmHorse(world, horse, leg, 0, spec.Harm.LegSever * 1.2, 0, hit);
            SimEvent cut = world.Events.Find(each => each.Kind == "legSevered");
            Assert.That(cut != null && cut.Leg == "lFore" && cut.Fighter == core.Id, Is.True, "the leg cut off, told for what rides it");
            Assert.That(horse.Capsules.Any(capsule => capsule.Key == "lFore"), Is.False, "nothing left of it to strike");
            Assert.That(world.Debris[(int)cut.Debris.Value].Kind, Is.EqualTo("dogLeg"), "the piece thrown off");
            Assert.That(horse.State, Is.EqualTo("falling"), "on three legs it goes down");
            // (:61-66, the stump heard shorting out at the hip: machinefx.js, not ported.)
            // Down, what it carries is out ('disabled').
            Advance(world, 0.3, (current, dt) => { });
            SimEvent down = world.Events.Find(each => each.Kind == "disabled");
            Assert.That(down, Is.Not.Null, "the robot down puts what it carries out");
            // (:71-76, the robot heard shorting out once in its own body: machinefx.js, not ported.)
            // A horse's leg is never cut off (it breaks): only a machine's.
            World ride = Made(BodyInputs.JsWith(Preset("knight"), ("mounted", true)), Preset("street"), 2, new Arena { HalfX = 30, HalfZ = 30 });
            Horse mare = ride.Fighters[0].Mount;
            Mounted.HarmHorse(ride, mare, mare.Capsules.Find(capsule => capsule.Key == "rHind"), 0, 5000, 0, new SimEvent { Effects = new List<string>() });
            Assert.That(mare.Severed == null && mare.Lame == true, Is.True);
        }

        // test/robodogs.test.js:81
        [Test]
        public void RobotDogsRunAsFastAsTheRealOnesAndTurnFarQuickerThanTheyDid()
        {
            var top = new Dictionary<string, double>();
            foreach (string key in Dogs)
            {
                FieldWorld field = Field(key);
                World world = field.World;
                Horse horse = field.Horse;
                RobotDog spec = (RobotDog)horse.Spec;
                Assert.That(Math.Abs(spec.Lateral - spec.Grip * 9.81) < 1e-9 && spec.YawAccel > 20, Is.True, key + ": the turn from its feet");
                Hold(horse, 0, 99);
                double fastest = 0;
                for (int step = 0; step < 300; step += 1)
                {
                    Advance(world, Dt);
                    fastest = Js.Max(fastest, horse.Speed);
                }
                top[key] = fastest;
                // On the spot, an about-face: the yaw rate never past its controller's top, changed no faster than its twist allows.
                Mounted.PlaceMounted(world, world.Fighters[0], -20, 0, 0);
                Hold(horse, Math.PI - 1e-3, 0);
                double? seconds = null;
                double before = horse.YawRate;
                for (int step = 0; step < 300 && seconds == null; step += 1)
                {
                    Advance(world, Dt);
                    Assert.That(Math.Abs(horse.YawRate) <= spec.Spin + 1e-9, Is.True, "within its top yaw rate");
                    Assert.That(Math.Abs(horse.YawRate - before) <= spec.YawAccel / 60 + 1e-6, Is.True, "its turn eased in and out");
                    before = horse.YawRate;
                    if (Math.Abs(Wrap(horse.Yaw - Math.PI)) < 0.05) seconds = (step + 1) / 60.0;
                }
                Assert.That(seconds != null && seconds < Math.PI / spec.Spin + 0.35, Is.True, key + ": about-face in " + seconds + " s");
                top[key + "Turn"] = seconds.Value;
            }
            Assert.That(top["dogGo2"] > 3.5 && top["dogGo2"] < 5, Is.True, "Go2 " + top["dogGo2"] + " m/s (real: 3.5-5)");
            Assert.That(top["dogSpot"] <= 1.6 && top["dogSpot"] > 1.3, Is.True, "Spot " + top["dogSpot"] + " m/s (real: 1.6 at most)");
            Assert.That(top["dogVision60"] > 2.5 && top["dogVision60"] <= 3.3, Is.True, "Vision 60 " + top["dogVision60"] + " m/s laden (real: ~3)");
            // Turning on the spot, 2-4.5 rad/s: an about-face in well under a second and a half (it took 1.5-2.8 s).
            foreach (string key in Dogs)
                Assert.That(T.RobotDogs.RobotDogs[ReplaceFirst(T.Body.Presets[key].Outfit.Kind, "Dog", "")].Spin >= 2 && top[key + "Turn"] < 1.7, Is.True, key);
            Assert.That(top["dogGo2Turn"] < 0.8, Is.True, "Go2 about-face " + top["dogGo2Turn"] + " s");
        }

        private sealed class JumpResult
        {
            public double Height;
            public double Distance;
            public double Ratio;
        }

        /// <summary>robodogs.test.js:118 jumpOf.</summary>
        private static JumpResult JumpOf(string key, string kind)
        {
            FieldWorld field = Field(key);
            World world = field.World;
            Fighter core = field.Core;
            Horse horse = field.Horse;
            Hold(horse, 0, 0);
            Advance(world, 0.3);
            Assert.That(Mounted.MountJumpBlocked(world, horse), Is.Null);
            Assert.That(Mounted.MountJump(world, horse, kind), Is.True);
            Assert.That(Mounted.MountJump(world, horse, kind), Is.False, "not twice at once");
            double height = 0;
            double seatTop = 0;
            double seat = core.X[P.Pelvis * 3 + 1];
            for (int step = 0; step < 120 && !world.Events.Any(each => each.Kind == "touchdown"); step += 1)
            {
                Advance(world, Dt);
                height = Js.Max(height, horse.Lift ?? 0);
                seatTop = Js.Max(seatTop, core.X[P.Pelvis * 3 + 1] - seat);
            }
            SimEvent landed = world.Events.Find(each => each.Kind == "touchdown");
            Assert.That(landed != null && world.Events.Any(each => each.Kind == "jump" && each.Horse == horse.Id), Is.True, "off and down again");
            Assert.That(Math.Abs(seatTop - height) < 0.03, Is.True, "what it carries goes up with it");
            Advance(world, 0.3);
            Assert.That(horse.Air == null && Math.Abs(horse.Lift.Value) < 1e-9, Is.True, "landed and standing");
            Assert.That(Mounted.MountJumpBlocked(world, horse), Is.EqualTo("recovering"), "its legs back under it first");
            return new JumpResult { Height = height, Distance = landed.Distance.Value, Ratio = landed.Ratio.Value };
        }

        // test/robodogs.test.js:117
        [Test]
        public void ARobotDogJumpsOnItsLegsMotors_TheGo2HalfAMetreUpAndAMetreInALeap_TheHeavierDogsLess()
        {
            JumpResult up = JumpOf("dogGo2", "up"), leap = JumpOf("dogGo2", "leap");
            Assert.That(up.Height > 0.4 && up.Height < 0.65, Is.True, "Go2 up " + up.Height + " m");
            Assert.That(leap.Distance > 0.75 && leap.Distance < 1.25, Is.True, "Go2 leap " + leap.Distance + " m");
            Assert.That(up.Ratio < 1, Is.True, "a landing on the level its legs take easily");
            JumpResult spot = JumpOf("dogSpot", "up"), vision60 = JumpOf("dogVision60", "up");
            Assert.That(spot.Height < up.Height && vision60.Height < up.Height && spot.Height > 0.15, Is.True, "heavier and slower-legged, lower");
            // The man playing it: the jump button (startJump) jumps the robot.
            FieldWorld field = Field("dogGo2");
            Hold(field.Horse, 0, 0);
            Advance(field.World, 0.3);
            Assert.That(Feet.StartJump(field.World, field.Core) && field.Horse.Air != null, Is.True, "the player's jump is the robot's");
        }

        /// <summary>robodogs.test.js:155 run: a Go2 run at a wooden wall across the floor `height` m high.</summary>
        private static (bool Jumped, bool Past) RunAtWall(double height)
        {
            var works = new Works { Walls = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new double[] { 0, -10 }, new double[] { 0, 10 } }, Height = height, Kind = "wood" } } };
            World world = Made(Preset("dogGo2"), Preset("street"), 1, new Arena { HalfX = 30, HalfZ = 30, Works = works });
            Fighter core = world.Fighters[0], man = world.Fighters[1];
            Mounted.PlaceMounted(world, core, -6, 0, 0);
            Shift(man, 20 - man.X[P.Pelvis * 3], 15 - man.X[P.Pelvis * 3 + 2]);
            Horse horse = core.Mount;
            Hold(horse, 0, 99);
            bool jumped = false;
            for (int step = 0; step < 240; step += 1)
            {
                // (Its rider's part, riding.js robotJumps: a hurdle within its jump's lead, it jumps, at a run keeping its run.)
                if (horse.Hurdle != null && horse.Hurdle.Distance <= Mounted.MountJumpLead(world, horse) && horse.Air == null) jumped = Mounted.MountJump(world, horse, "up") || jumped;
                Advance(world, Dt);
            }
            return (jumped, horse.At[0] > 1);
        }

        // test/robodogs.test.js:154
        [Test]
        public void ARobotDogJumpsALowWallItCanClearRatherThanPullingUpForIt_AHighOneItPullsUpFor()
        {
            (bool jumped, bool past) = RunAtWall(0.2);
            Assert.That(jumped && past, Is.True, "over the low wall");
            (bool highJumped, bool highPast) = RunAtWall(1.8);
            Assert.That(!highJumped && !highPast, Is.True, "stopped short of the palisade");
        }

        private sealed class TurretLast
        {
            public double Pan;
            public double Tilt;
            public double PanV;
            public double PanWanted;
            public double[] Dir;
        }

        // test/robodogs.test.js:176
        [Test]
        public void TheTurretIsLaidByItsMotors_NeverFasterThanItSlews_ItsAnglesItsOwn_NothingOfTheHiddenArmInIt()
        {
            FieldWorld field = Field("dogVision60", apart: 8);
            World world = field.World;
            Fighter core = field.Core, man = field.Man;
            Horse horse = field.Horse;
            WeaponTurret spec = T.Weapons.Weapons["turretRifle"].Turret;
            Hold(horse, 0, 0);
            core.AimAt = man.Id;
            Advance(world, 0.5);
            TurretLast last = null;
            int crossed = 0;
            // The man walked round the robot, twice, through behind it (where its pan stops either side meet).
            for (int step = 0; step < 60 * 10; step += 1)
            {
                double angle = (step / 600.0) * Math.PI * 4;
                double[] want = { JsMath.Cos(angle) * 6 + horse.At[0], JsMath.Sin(angle) * 6 + horse.At[1] };
                Shift(man, want[0] - man.X[P.Pelvis * 3], want[1] - man.X[P.Pelvis * 3 + 2]);
                core.AimAt = man.Id;
                Advance(world, Dt);
                Turret turret = core.Weapon.Turret;
                Assert.That(Math.Abs(turret.Pan) <= spec.Pan + 1e-9 && turret.Tilt >= spec.Tilt[0] - 1e-9 && turret.Tilt <= spec.Tilt[1] + 1e-9, Is.True, "within its stops");
                if (last != null)
                {
                    Assert.That(Math.Abs(turret.Pan - last.Pan) <= (spec.Slew / 60) * 1.0001, Is.True, "pan " + (turret.Pan - last.Pan) + " in a step");
                    Assert.That(Math.Abs(turret.Tilt - last.Tilt) <= (spec.Slew / 60) * 1.0001, Is.True, "tilt as smooth");
                    Assert.That(Math.Abs(turret.PanV - last.PanV) <= (spec.Accel / 60) * 1.0001 || Math.Abs(turret.Pan) >= spec.Pan - 1e-9, Is.True,
                        "its rate eased (" + turret.PanV + " from " + last.PanV + " at " + turret.Pan + ")");
                    if (Math.Sign(turret.PanWanted) != Math.Sign(last.PanWanted) && Math.Abs(turret.PanWanted) > 2) crossed += 1;
                    // The barrel's line in the world never jumps (the robot stands; no kick here).
                    double[] dir = core.Weapon.Dir;
                    double turn = JsMath.Acos(Js.Min(1, dir[0] * last.Dir[0] + dir[1] * last.Dir[1] + dir[2] * last.Dir[2]));
                    Assert.That(turn <= (spec.Slew / 60) * Math.Sqrt(2) * 1.01, Is.True, "the barrel turned " + turn + " rad in a step");
                }
                // The receiver (the rider's gun hand) held on the trunnion.
                double[] hand = { core.X[P.RHand * 3], core.X[P.RHand * 3 + 1], core.X[P.RHand * 3 + 2] };
                double[] off = { hand[0] - turret.Receiver[0], hand[1] - turret.Receiver[1], hand[2] - turret.Receiver[2] };
                Assert.That(Hypot(off) < 1e-6, Is.True, "the hand on the receiver");
                last = new TurretLast { Pan = turret.Pan, Tilt = turret.Tilt, PanV = turret.PanV, PanWanted = turret.PanWanted, Dir = (double[])core.Weapon.Dir.Clone() };
            }
            Assert.That(crossed >= 1, Is.True, "the man went round behind it");
            // Standing still, the man still: it lies on him.
            Shift(man, horse.At[0] + 7 - man.X[P.Pelvis * 3], horse.At[1] + 2 - man.X[P.Pelvis * 3 + 2]);
            for (int step = 0; step < 90; step += 1)
            {
                core.AimAt = man.Id;
                Advance(world, Dt);
            }
            double[] mark = core.Weapon.TurretMark;
            double[] toMark = { mark[0] - core.Weapon.Turret.Receiver[0], mark[1] - core.Weapon.Turret.Receiver[1], mark[2] - core.Weapon.Turret.Receiver[2] };
            double length = Hypot(toMark);
            double[] d = core.Weapon.Dir;
            Assert.That((toMark[0] / length) * d[0] + (toMark[1] / length) * d[1] + (toMark[2] / length) * d[2] > JsMath.Cos(spec.Lay), Is.True, "laid on him");
        }

        // test/robodogs.test.js:221
        [Test]
        public void ItsRecoilIsThe65CreedmoorsPhysically_TheMuzzleClimbs_TheRobotIsPushedBackAndRocked_AndBothSettle()
        {
            WeaponShot turretRifle = T.Weapons.TurretRifle, rifle = T.Weapons.Rifle;
            Assert.That(Math.Abs(turretRifle.Recoil.Value - Weapons.CartridgeRecoil(0.00907, 813, 0.00266, gasShare: 0.75)) < 1e-9, Is.True);
            Assert.That(turretRifle.Recoil > 9 && turretRifle.Recoil < 12, Is.True, turretRifle.Recoil + " N·s");
            Assert.That(turretRifle.Recoil > 1.8 * rifle.Recoil, Is.True, "about twice the AR-15's kick");
            Assert.That(turretRifle.Spread < rifle.Spread * 0.8 && turretRifle.Spread > rifle.Spread * 0.7, Is.True, "a quarter tighter");
            FieldWorld field = Field("dogVision60", apart: 10, foe: "passive");
            World world = field.World;
            Fighter core = field.Core, man = field.Man;
            Horse horse = field.Horse;
            Hold(horse, 0, 0);
            for (int step = 0; step < 60; step += 1)
            {
                core.AimAt = man.Id;
                Advance(world, Dt);
            }
            WeaponTurret spec = T.Weapons.Weapons["turretRifle"].Turret;
            Turret turret = core.Weapon.Turret;
            double climbVBefore = turret.ClimbV;
            double[] shoveBefore = { horse.Shove[0], horse.Shove[1] };
            double pitchVBefore = horse.Kick?.PitchV ?? 0;
            core.Weapon.Loaded = true;
            Ranged.Fire(world, core, core.Weapon, new[] { man.X[P.Pelvis * 3], 1.2, man.X[P.Pelvis * 3 + 2] }, man.Id);
            Assert.That(world.Events.Any(each => each.Kind == "shot"), Is.True, "fired");
            double J = turretRifle.Recoil.Value;
            Assert.That(Math.Abs(turret.ClimbV - climbVBefore - (J * spec.Bore) / spec.Inertia) < 1e-9, Is.True, "the muzzle thrown up: J × bore / inertia");
            double pushed = JsMath.Hypot(horse.Shove[0] - shoveBefore[0], horse.Shove[1] - shoveBefore[1]);
            double flat = JsMath.Hypot(core.Weapon.Dir[0], core.Weapon.Dir[2]);
            Assert.That(Math.Abs(pushed - (J * flat) / Mounted.LadenMass(world, horse)) < 1e-9, Is.True, "the robot pushed back " + pushed + " m/s");
            Assert.That(horse.Kick.PitchV - pitchVBefore > 0, Is.True, "firing ahead, it rocks nose up");
            double climb = 0;
            double pitch = 0;
            for (int step = 0; step < 15; step += 1)
            {
                Advance(world, Dt);
                climb = Js.Max(climb, turret.Climb);
                pitch = Js.Max(pitch, horse.Kick.Pitch);
            }
            Assert.That(climb > 0.005 && climb < 0.04, Is.True, "muzzle climb " + climb * 57.3 + "°");
            Assert.That(pitch > 0.003 && pitch < 0.04, Is.True, "body rock " + pitch * 57.3 + "°");
            Advance(world, 0.5);
            Assert.That(Math.Abs(turret.Climb) < 0.1 * climb && Math.Abs(horse.Kick.Pitch) < 0.15 * pitch, Is.True, "rung down within half a second");
        }
    }
}
