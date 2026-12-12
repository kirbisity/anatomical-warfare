using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B9r (D47: a mechanism is proven by being reached, its source tests, and no stop on the fights that hold it): the census corpus's fights
    /// that ride a robot dog (unity/Tools~/probe/corpus.mjs at 63e1f397), made by C# as the corpus makes them and fought to their length with
    /// no stop: `mirror:dogGo2`, `mirror:dogSpot`, `mirror:dogVision60` (tools/simcases.js duel of a roster warrior against himself, seed 1,
    /// 900 steps of thinkAll then step), `ride:dog*` (the preset mounted against the yari, FIELD, seed 1, 900 steps), `dog:legSevered` (:291:
    /// the Vision 60's left foreleg cut through at step 60, fought on to 600 steps, heard), `dog:hurdle` (:797: the Go2 run at a 0.2 m wall,
    /// jumped as riding.js robotJumps jumps it, 240 steps advanced) and `flame:dog` (:380: the flamethrower's jet on the Vision 60, 4 s
    /// stepped). Each asserts what the fight is there for (the jump made, the leg off, the turret laid and fired, the mount burned), so a
    /// fight that never reached its mechanism fails rather than passes empty. Step-exactness against the JS is not the bar (D47).
    /// </summary>
    public class RobotDogFightsTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        /// <summary>
        /// tools/simcases.js:23 `WARRIOR.get(key)` for a robot dog: roster.js:335-337 `warrior(key, title, PRESETS[key])`, so
        /// `normaliseInputs(structuredClone({ ...PRESETS[key], outfit: PRESETS[key].outfit }))` (the preset has its outfit, so the spread is the
        /// preset itself), never renamed (UNIT_NAMES has none of them). The C# Roster holds only the flagship duels' four entries (Roster.cs's
        /// head), so the entry is made here as roster.js makes it.
        /// </summary>
        private static BodyInputs WarriorOf(string key) => Bodies.NormaliseInputs(T, BodyInputsClone.Of(T.Body.Presets[key]));

        private const double Dt = 1.0 / 60;

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static readonly WorldContent Content = WorldContent.Load(T);

        private static World Made(BodyInputs red, BodyInputs blue, uint seed, Arena arena = null, MemoTables memo = null) =>
            Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = red, Corner = "red" }, new WorldEntry { Inputs = blue, Corner = "blue" } },
                Content.Given(new WorldOptions { Seed = seed, Arena = arena, Memo = memo }));

        /// <summary>probe/corpus.mjs:99 stepOn: `steps` of thinkAll then step at 1/60 s.</summary>
        private static void StepOn(World world, int steps, System.Action<World, int> before = null)
        {
            for (int index = 0; index < steps; index += 1)
            {
                before?.Invoke(world, index);
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, Dt);
                Engine.Sim.Step(world, Dt);
            }
        }

        private static int Count(World world, string kind) => world.Events.Count(each => each.Kind == kind);

        /// <summary>
        /// The fight's facts in the order B9r's JS reference prints them (scratchpad b9r/js/fights.mjs on the source): the time, the robot's
        /// events, each man's turret laid, robot rocked, state, mount's state; written to the test's output to read beside the JS's (D47: the
        /// outcome compared, not asserted equal).
        /// </summary>
        private static void Facts(string name, World world)
        {
            string Each<TV>(System.Func<Fighter, TV> of) =>
                "[" + string.Join(",", world.Fighters.Select(man => System.Convert.ToString(of(man), System.Globalization.CultureInfo.InvariantCulture))) + "]";
            TestContext.Out.WriteLine(name + ": time " + world.Time.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", jump " + Count(world, "jump")
                + ", touchdown " + Count(world, "touchdown") + ", shot " + Count(world, "shot") + ", legSevered " + Count(world, "legSevered") + ", disabled "
                + Count(world, "disabled") + ", kicks " + Each(man => man.Mount?.Kick != null) + ", turrets " + Each(man => man.Weapon?.Turret?.Receiver != null)
                + ", states " + Each(man => man.State) + ", horses " + Each(man => man.Mount?.State ?? "null") + ", burning " + Each(man => man.Mount?.Burning != null)
                + ", dogLegs " + world.Debris.Count(piece => piece.Kind == "dogLeg"));
        }

        // probe/corpus.mjs:196 mirror:<warrior> for the three robot dogs of roster.js:335-337.
        [TestCase("dogGo2")]
        [TestCase("dogSpot")]
        [TestCase("dogVision60")]
        public void TheRobotDogsMirrorDuelRunsItsLengthWithNoStop(string key)
        {
            World world = Made(BodyInputsClone.Of(WarriorOf(key)), BodyInputsClone.Of(WarriorOf(key)), 1);
            StepOn(world, 900);
            Facts("mirror:" + key, world);
            Assert.That(world.Time, Is.GreaterThan(14.9));
            Assert.That(world.Fighters.All(man => man.Mount != null && man.Mount.Spec is RobotDog), Is.True, "both on robot dogs");
            // The Vision 60s lay their turrets (stepTurret every substep) and fire them: the recoil rocks the robot (turretRecoil's kick). (The JS:
            // both laid, one shot, the firer rocked.)
            if (key == "dogVision60")
            {
                Assert.That(world.Fighters.All(man => man.Weapon?.Turret?.Receiver != null), Is.True, "turrets laid");
                Assert.That(Count(world, "shot"), Is.GreaterThan(0), "fired");
                Assert.That(world.Fighters.Any(man => man.Mount.Kick != null), Is.True, "rocked by a recoil");
            }
        }

        // probe/corpus.mjs:205 ride:<preset> for the three robot dogs (their presets ride: `mounted: true`), against the yari on FIELD.
        [TestCase("dogGo2")]
        [TestCase("dogSpot")]
        [TestCase("dogVision60")]
        public void TheRobotDogRideRunsItsLengthWithNoStop(string key)
        {
            World world = Made(BodyInputs.JsWith(Preset(key), ("mounted", true)), Preset("yari"), 1, new Arena { HalfX = 30, HalfZ = 20 });
            StepOn(world, 900);
            Facts("ride:" + key, world);
            Assert.That(world.Time, Is.GreaterThan(14.9));
            Assert.That(world.Fighters[0].Mount?.Spec is RobotDog, Is.True);
            // (The JS: the Go2 jumps once (riding.js robotJumps) and lands; the Vision 60 lays its turret and fires twice, rocked.)
            if (key == "dogGo2") Assert.That(Count(world, "jump") > 0 && Count(world, "touchdown") > 0, Is.True, "jumped and landed");
            if (key == "dogVision60") Assert.That(Count(world, "shot") > 0 && world.Fighters[0].Mount.Kick != null, Is.True, "fired and rocked");
        }

        // probe/corpus.mjs:291 dog:legSevered.
        [Test]
        public void TheVision60sLegCutThroughAtStep60_FoughtOnWithNoStop()
        {
            World world = Made(Preset("dogVision60"), Preset("street"), 1, new Arena { HalfX = 40, HalfZ = 40 });
            world.Ear = new Ear { X = 0, Y = 1.6, Z = 0, Radius = 200 };
            Horse horse = world.Fighters[0].Mount;
            StepOn(world, 600, (current, index) =>
            {
                if (index != 60) return;
                var hit = new SimEvent { Time = current.Time, Kind = "horseHit", Normal = new double[] { 0, 0, 1 }, Effects = new List<string>() };
                Mounted.HarmHorse(current, horse, horse.Capsules.Find(capsule => capsule.Key == "lFore"), 0, ((RobotDog)horse.Spec).Harm.LegSever * 1.2, 0, hit);
            });
            Facts("dog:legSevered", world);
            Assert.That(Count(world, "legSevered"), Is.EqualTo(1));
            Assert.That(horse.Severed.Contains("lFore") && horse.State == "down", Is.True);
            Assert.That(world.Debris.Count(piece => piece.Kind == "dogLeg"), Is.EqualTo(1));
            Assert.That(Count(world, "disabled") == 1 && world.Fighters[0].State == "out", Is.True, "what it carries out with it");
        }

        // probe/corpus.mjs:797 dog:hurdle.
        [Test]
        public void TheGo2RunAtALowWallJumpsIt_WithNoStop()
        {
            var works = new Works { Walls = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new double[] { 0, -10 }, new double[] { 0, 10 } }, Height = 0.2, Kind = "wood" } } };
            World world = Made(Preset("dogGo2"), Preset("street"), 1, new Arena { HalfX = 30, HalfZ = 30, Works = works });
            Fighter core = world.Fighters[0], man = world.Fighters[1];
            Mounted.PlaceMounted(world, core, -6, 0, 0);
            double dx = 20 - man.X[P.Pelvis * 3], dz = 15 - man.X[P.Pelvis * 3 + 2];
            for (int index = 0; index < man.X.Length; index += 3)
            {
                man.X[index] += dx;
                man.Prev[index] += dx;
                man.X[index + 2] += dz;
                man.Prev[index + 2] += dz;
            }
            man.Root[0] += dx;
            man.Root[1] += dz;
            Horse horse = core.Mount;
            horse.Goal = new Goal { Heading = 0, Speed = 99 };
            horse.GoalAt = double.PositiveInfinity;
            for (int step = 0; step < 240; step += 1)
            {
                if (horse.Hurdle != null && horse.Hurdle.Distance <= Mounted.MountJumpLead(world, horse) && horse.Air == null) Mounted.MountJump(world, horse, "up");
                Engine.Sim.Advance(world, Dt);
            }
            Facts("dog:hurdle", world);
            Assert.That(Count(world, "jump"), Is.GreaterThan(0));
            Assert.That(Count(world, "touchdown"), Is.GreaterThan(0));
            Assert.That(horse.At[0] > 1, Is.True, "over the wall");
        }

        /// <summary>
        /// jumpNow on a robot dog's back (physics.js:4657), which the pad asks every read for the man played (HostPad canJump): what the source
        /// answers at four moments on a Go2 (B9r's scratchpad b9r/js/jumpnow.mjs at 515af919: standing null, in the air 'air', just landed
        /// 'recovering', its rider down 'down'), and the robot's model in it (v, height, push: mountJumpOf, a function of the spec alone).
        /// </summary>
        [Test]
        public void JumpNowOnARobotDogsBackIsTheRobotsJump_AsThePadAsksIt()
        {
            World world = Made(Preset("dogGo2"), Preset("street"), 1, new Arena { HalfX = 40, HalfZ = 40 });
            Fighter core = world.Fighters[0], man = world.Fighters[1];
            Mounted.PlaceMounted(world, core, -30, 0, 0);
            double dx = 30 - man.X[P.Pelvis * 3], dz = -man.X[P.Pelvis * 3 + 2];
            for (int index = 0; index < man.X.Length; index += 3)
            {
                man.X[index] += dx;
                man.Prev[index] += dx;
                man.X[index + 2] += dz;
                man.Prev[index + 2] += dz;
            }
            man.Root[0] += dx;
            man.Root[1] += dz;
            Horse horse = core.Mount;
            horse.Goal = new Goal { Heading = 0, Speed = 0 };
            horse.GoalAt = double.PositiveInfinity;
            Engine.Sim.Advance(world, 0.3);
            void Expect(string blocked, string moment)
            {
                JumpTry now = Feet.JumpNow(world, core);
                Assert.That(now.V, Is.EqualTo(3.0307734545377016), moment + ": v");
                Assert.That(now.Height, Is.EqualTo(0.5646997060514981), moment + ": height");
                Assert.That(now.Push, Is.EqualTo(7.715163617362841), moment + ": push");
                Assert.That(now.Blocked.IsNullish ? null : now.Blocked.Text, Is.EqualTo(blocked), moment + ": blocked");
            }
            Expect(null, "standing");
            Assert.That(Feet.StartJump(world, core), Is.True);
            Engine.Sim.Advance(world, 0.25);
            Expect("air", "jumping");
            for (int step = 0; step < 120 && horse.Air != null; step += 1) Engine.Sim.Advance(world, Dt);
            Expect("recovering", "landed");
            core.State = "down";
            Expect("down", "down");
        }

        // probe/corpus.mjs:380 flame:dog.
        [Test]
        public void TheFlamethrowersJetOnTheVision60_FourSecondsWithNoStop()
        {
            var memo = new MemoTables();
            BodyInputs flamer = Flame.WithTanks(T, memo, BodyInputs.JsWith(Preset("rifle"), ("style", "flamethrower")));
            World world = Made(flamer, Preset("dogVision60"), 3, new Arena { HalfX = 20, HalfZ = 20 }, memo);
            Fighter shooter = world.Fighters[0];
            Fighters.PlaceFighter(world.Fighters[0], -3, 0);
            Fighters.PlaceFighter(world.Fighters[1], 3, 0);
            shooter.AimAt = world.Fighters[1].Id;
            for (double t = 0; t < 4; t += Dt)
            {
                if (t < 0.6) Flame.FlamePulse(world, shooter, shooter.Weapon);
                Engine.Sim.Step(world, Dt);
            }
            Facts("flame:dog", world);
            Horse mount = world.Fighters[1].Mount;
            Assert.That(mount.Burning != null && mount.HeatC > 0, Is.True, "the jet's fuel burning on the robot, heating it (flame.js igniteHorse, burnHorse)");
        }
    }
}
