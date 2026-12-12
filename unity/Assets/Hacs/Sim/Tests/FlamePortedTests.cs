using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// B9r: test/flame.test.js (515af919), the cases that run a world, which FireGunsPortedTests deferred (:63-:180; its :57, aimJet, is ported
    /// there). They hold surfaceAt's sim side (flame.js addFirePatch's `wet` under a fire patch, inWaterNow's under a burning man): the douse
    /// fights reach both every step a man burns. Their set-ups, assertions and tolerances are the JS's. Under `node --test test/flame.test.js` at
    /// 515af919 all pass but :63 and :162, which fail there on the sidearm (his kit's dagger, not withTanks's handgun): ported as they are and
    /// ignored with the source's failure, as the C# fails the same assertion. Not ported here, as their modules have no C# port: :112
    /// (tools/flame.js flameDemo, a tool's level, and audio/flamesound.js flameSources, the view's ear) and :180 (roster.js ratingOf and
    /// testUnitsOn, the menus' and the URL's).
    /// </summary>
    public class FlamePortedTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static readonly Hacs.Sim.AI.AiData Ai = Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name));

        private static readonly WorldContent Content = WorldContent.Load(T);

        private const double Dt = 1.0 / 60;

        private static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        private static World Made(IEnumerable<(BodyInputs Inputs, string Corner)> entries, uint seed = 1, Arena arena = null, MemoTables memo = null) =>
            Engine.Sim.CreateWorld(T, entries.Select(entry => new WorldEntry { Inputs = entry.Inputs, Corner = entry.Corner }).ToList(),
                Content.Given(new WorldOptions { Seed = seed, Arena = arena, Memo = memo }));

        /// <summary>flame.test.js:32 run: thinkAll then step, 1/60 s at a time.</summary>
        private static void Run(World world, double seconds)
        {
            for (double t = 0; t < seconds; t += Dt)
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, world, Dt);
                Engine.Sim.Step(world, Dt);
            }
        }

        private static string Joined(SimEvent each) => each.Effects == null ? "" : string.Join(",", each.Effects);

        /// <summary>
        /// flame.test.js:40 douse: two men 6 m apart, a target (the preset given) and the flamethrower facing him, his valve held open at him for
        /// `seconds`. (`withTanks` reads the memos buildBody reads, the source's the process's: here the world's, given it.)
        /// </summary>
        private static (World World, Fighter Man) Douse(string preset, double seconds = 0.6, Action<World, Fighter> setup = null)
        {
            var memo = new MemoTables();
            BodyInputs flamer = Flame.WithTanks(T, memo, BodyInputs.JsWith(Preset("rifle"), ("style", "flamethrower")));
            World world = Made(new[] { (flamer, "red"), (Preset(preset), "blue") }, 3, new Arena { HalfX = 20, HalfZ = 20 }, memo);
            Fighter shooter = world.Fighters[0], man = world.Fighters[1];
            Fighters.PlaceFighter(shooter, -3, 0);
            Fighters.PlaceFighter(man, 3, 0);
            setup?.Invoke(world, man);
            shooter.AimAt = man.Id;
            for (double t = 0; t < 4; t += Dt)
            {
                if (t < seconds) Flame.FlamePulse(world, shooter, shooter.Weapon);
                Engine.Sim.Step(world, Dt);
            }
            return (world, man);
        }

        private static double TrunkOf(Fighter man) => man.Trauma != null && man.Trauma.TryGetValue("trunk", out double trunk) ? trunk : 0;

        private static FlameState NoFlame() =>
            new FlameState { Blobs = new List<FlameBlob>(), Free = new List<FlameBlob>(), Patches = new List<FirePatch>(), Valves = new OrderedMap<double, FlameValve>() };

        // test/flame.test.js:63
        [Test]
        [Ignore("source test fails at the frozen commit: laden.body.gear.sidearm is 'dagger', the test expects 'handgun' (`node --test test/flame.test.js`): "
            + "outfits.js:4512 takes a KIT_ARMS kit's second weapon, and loadout.js:268 keeps withTanks's `sidearm: 'handgun'` only where the kit offers it "
            + "(KIT_ARMS.specialForces.second is ['dagger', 'baton']); the C# fails the same assertion")]
        public void TheFlamethrowerIsTheM2_2_SevenToNineSecondsOfFireFrom18LInBurstsOf1To3s_KeptOutOfTheStylePickers_UsedAt3To19m()
        {
            WeaponSpec spec = T.Weapons.Weapons["flamethrower"];
            double seconds = spec.Shot.Rounds.Value / spec.Shot.Automatic.Rate;
            Assert.That(spec.Shot.Flame, Is.EqualTo(true));
            Assert.That(seconds >= 7 && seconds <= 9, Is.True, seconds + " s");
            double litres = (T.Flame.Flow * seconds) / 0.8;
            Assert.That(litres > 16 && litres < 20, Is.True, litres + " L");
            foreach (double rounds in spec.Shot.Automatic.Burst)
                Assert.That(rounds / spec.Shot.Automatic.Rate >= 1 && rounds / spec.Shot.Automatic.Rate <= 3, Is.True);
            var style = T.Moves.Styles["flamethrower"];
            Assert.That(style.Hidden, Is.EqualTo(true));
            Assert.That(style.Ranged.Reach, Is.EqualTo(19));
            Assert.That(style.Ranged.Flee, Is.EqualTo(3));
            // The tanks on his back (~30 kg) over what he keeps of his kit; his wind spent carrying them; a pistol for when they are empty.
            Fighter plain = Made(new[] { (Preset("rifle"), (string)null) }).Fighters[0];
            var memo = new MemoTables();
            Fighter laden = Made(new[] { (Flame.WithTanks(T, memo, Preset("rifle")), (string)null) }, memo: memo).Fighters[0];
            Assert.That(Math.Abs(laden.Body.GearKg.Value - T.Flame.TanksKg - T.Flame.KeptKg) < 1, Is.True, laden.Body.GearKg + " kg carried");
            Assert.That(laden.Body.MassKg > plain.Body.MassKg + 10, Is.True);
            Assert.That(Math.Abs(laden.Body.Aerobic.Value / plain.Body.Aerobic.Value - laden.Body.BodyMassKg.Value / (laden.Body.BodyMassKg.Value + T.Flame.TanksKg)) < 0.01, Is.True);
            Assert.That(laden.Body.Gear.Sidearm, Is.EqualTo("handgun"));
        }

        // test/flame.test.js:83
        [Test]
        public void TheStreamSetsAManAlight_BurnsToHisTrunk_Fear_AndHeDropsAndRollsOrRuns()
        {
            (World world, Fighter man) = Douse("swordShield");
            Assert.That(TrunkOf(man) > 0.05, Is.True, "trunk " + TrunkOf(man));
            Assert.That(man.FlameFright > 0.3, Is.True, "fright " + man.FlameFright);
            Assert.That(world.Events.Any(each => each.Fighter == man.Id && Joined(each).Contains("on fire")), Is.True, "reacted");
            Assert.That(world.Flame.Patches.Count > 0, Is.True, "fuel burning on the floor");
        }

        // test/flame.test.js:91
        [Test]
        public void PlateKeepsMostOfTheHeatOff_TheThickenedFuelSticks_NeitherRollingNorWaterPutsItOut()
        {
            Fighter bare = Douse("swordShield").Man;
            Fighter plate = Douse("knight").Man;
            Assert.That(TrunkOf(plate) < TrunkOf(bare) * 0.6, Is.True, TrunkOf(plate) + " against " + TrunkOf(bare));
            Fighter wet = Douse("swordShield", 0.6, (world, man) => { man.Wading = new Wading { Act = 1 }; }).Man;
            Assert.That(wet.Burning != null && wet.Burning.Fuel > 0, Is.True, "it floats and burns on in the water");
        }

        // test/flame.test.js:99
        [Test]
        public void AManBurningFrightensTheMenNearHim_OfEitherSide()
        {
            World world = Made(new[] { (Preset("swordShield"), (string)null), (Preset("samurai"), (string)null), (Preset("samurai"), (string)null) }, 1, new Arena { HalfX = 20, HalfZ = 20 });
            Fighter burning = world.Fighters[0], near = world.Fighters[1], far = world.Fighters[2];
            Fighters.PlaceFighter(burning, 0, 0);
            Fighters.PlaceFighter(near, 2, 0);
            Fighters.PlaceFighter(far, 15, 0);
            world.Flame = NoFlame();
            world.JsSet("flame");
            burning.Burning = new ManBurning { Fuel = 0.3, Clothes = 4, Heat = 1, Part = "trunk", Reacted = true, Rolling = false, RollClock = 0, CryClock = 0, Side = 1, Since = 0 };
            Flame.StepFlame(world, Dt);
            Assert.That(near.FlameFright > 0.2, Is.True, "near " + near.FlameFright);
            Assert.That(!((far.FlameFright ?? 0) != 0), Is.True, "far " + far.FlameFright);
        }

        // test/flame.test.js:131
        [Test]
        public void OutOfTheJetsReachHeWalksInAndDoesNotFire()
        {
            var memo = new MemoTables();
            BodyInputs flamer = Flame.WithTanks(T, memo, BodyInputs.JsWith(Preset("rifle"), ("style", "flamethrower")));
            World world = Made(new[] { (flamer, "red"), (BodyInputs.JsWith(Preset("samurai"), ("style", "passive")), "blue") }, 2, new Arena { HalfX = 40, HalfZ = 20 }, memo);
            Fighter shooter = world.Fighters[0], man = world.Fighters[1];
            Fighters.PlaceFighter(shooter, -14, 0);
            Fighters.PlaceFighter(man, 14, 0);
            double startedAt = shooter.X[P.Pelvis * 3];
            Run(world, 2);
            Assert.That(world.Flame, Is.Null, "no fire at 28 m");
            Assert.That(shooter.X[P.Pelvis * 3] > startedAt + 1, Is.True, "walked in");
        }

        /// <summary>flame.test.js:146 burn: a humanoid robot with `fuel` burning on it (its own machine's burning), its fire stepped for `seconds`.</summary>
        private static Fighter Burn(double fuel, double seconds)
        {
            World world = Made(new[] { (Preset("humanoid"), (string)null) }, 1, new Arena { HalfX = 20, HalfZ = 20 });
            Fighter robot = world.Fighters[0];
            world.Flame = NoFlame();
            world.JsSet("flame");
            robot.Burning = new ManBurning { Fuel = fuel, Clothes = 0, Heat = 0, Part = "trunk", Machine = true, Since = 0 };
            for (double t = 0; t < seconds; t += Dt) Flame.StepFlame(world, Dt);
            return robot;
        }

        // test/flame.test.js:145
        [Test]
        public void ARobotHasNoFleshToBurn_ABurstItShrugsOff_KeptBurningItOverheatsAndStops()
        {
            Fighter burst = Burn(0.2, 10);
            Assert.That(burst.State, Is.EqualTo("up"));
            Assert.That(burst.HeatC > 1 && burst.HeatC < T.Flame.Machine.Limit, Is.True, burst.HeatC + " K");
            Assert.That(TrunkOf(burst) == 0, Is.True, "no burns");
            Assert.That((burst.FlameFright ?? 0) == 0, Is.True, "no fear");
            Assert.That(Burn(3, 120).State, Is.EqualTo("out"));
        }

        // test/flame.test.js:162
        [Test]
        [Ignore("source test fails at the frozen commit: shooter.weapon.kind is 'dagger' when the tanks are empty, the test expects 'pistol' (`node --test "
            + "test/flame.test.js`): his sidearm is his kit's (KIT_ARMS.specialForces.second, outfits.js:4512, loadout.js:268), not withTanks's handgun; "
            + "the C# fails the same assertion")]
        public void Empty_TheFlamethrowerIsLetFallAndHisPistolDrawn_AManAlightWhoPanicsRunsFromIt()
        {
            var memo = new MemoTables();
            BodyInputs flamer = Flame.WithTanks(T, memo, BodyInputs.JsWith(Preset("rifle"), ("style", "flamethrower")));
            World duel = Made(new[] { (flamer, "red"), (BodyInputs.JsWith(Preset("knight"), ("style", "passive")), "blue") }, 2, new Arena { HalfX = 30, HalfZ = 20 }, memo);
            Fighter shooter = duel.Fighters[0], man = duel.Fighters[1];
            shooter.Rounds = 12;
            Fighters.PlaceFighter(shooter, -6, 0);
            Fighters.PlaceFighter(man, 6, 0);
            Run(duel, 8);
            Assert.That(duel.Events.Any(each => each.Kind == "ammoEmpty" && Joined(each).Contains("tanks are empty")), Is.True, "emptied");
            Assert.That(shooter.Weapon?.Kind, Is.EqualTo("pistol"));
            // Alight and not one to drop and roll (`rollShare`'s least), he runs: away from the fire, flat out.
            (World world, Fighter doused) = Douse("infantry", 0.6, (_, target) => { target.Body.Skill = -10; });
            bool ran = world.Events.Any(each => each.Fighter == doused.Id && Joined(each).Contains("on fire: runs"));
            Assert.That(ran, Is.True, "ran");
        }
    }
}
