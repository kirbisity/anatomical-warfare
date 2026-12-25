using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Modes;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane E-MODES (D54): test/testbench.test.js at 515af919, its first five cases with their asserts and bounds (Game/Modes/TestBench.cs, the
    /// posts Game/Modes/BenchPosts.cs through SimSetup.CreateSim). Its last two are the roster pages' (the Test button in each pop-up, the labels
    /// in both languages): the menu's (needs/e-modes.md).
    /// </summary>
    public class TestBenchPortedTests
    {
        private static Tables T => ModesKit.T;
        private static Rosters R => ModesKit.Rosters;
        private static Benches B => ModesKit.Benches;

        /// <summary>testbench.test.js:23 worn(inputs): the outfit worn, 'kind/set'.</summary>
        private static string Worn(BodyInputs inputs)
        {
            OutfitWorn outfit = Outfits.OutfitOf(T, ModesKit.Memo, Bodies.NormaliseInputs(T, BodyInputsClone.Of(inputs)));
            return outfit.Kind + "/" + outfit.SetKey;
        }

        private static ArmourEntry ArmourEntry(string id) => R.Armour().First(entry => entry.Id == id);
        private static WeaponEntry WeaponEntry(string id) => R.Weapons().First(entry => entry.Id == id);
        private static UnitEntry UnitEntry(string id) => R.Units().FirstOrDefault(entry => entry.Id == id);

        /// <summary>testbench.test.js:29 seeded(seed): a seeded 0..1 (mulberry32, physics.js seededRandom's).</summary>
        private static Func<double> Seeded(double seed)
        {
            Rng rng = Rng.Seeded(seed);
            return rng.Next;
        }

        private static StyleSpec Style(string key) => T.Moves.Styles[key];

        private sealed class BenchRun
        {
            public World World;
            public Dictionary<double, double> Swung;
            public int BlueSwung => Swung.Count;
        }

        /// <summary>
        /// testbench.test.js:46 runBench: a bench's world as main.js testBench makes it (newBoutSteps' setup), stepped `seconds` with nobody played;
        /// `before(world)` once it is made, and the men `held` (a function of the world) not thought for. When each blue man first struck or loosed.
        /// </summary>
        private static BenchRun RunBench(BenchSetup bench, double seconds, int seed = 5, Action<World> before = null, Func<World, List<double>> held = null)
        {
            var entries = new List<BoutEntry> { new BoutEntry { Inputs = Bodies.NormaliseInputs(T, BodyInputsClone.Of(bench.Player)), Corner = "red" } };
            foreach (BodyInputs inputs in bench.Opponents) entries.Add(new BoutEntry { Inputs = Bodies.NormaliseInputs(T, BodyInputsClone.Of(inputs)), Corner = "blue" });
            var setup = new BoutSetup { Mode = "versus", Scenario = null, Muster = null, Entries = entries, Seed = seed, Place = bench.Place, General = null, Posts = bench.Posts };
            World world = ModesKit.CreateSim(setup);
            before?.Invoke(world);
            var orders = new ControlOrders();
            ControlPlay k = ModesKit.Play.Fresh();
            var swung = new Dictionary<double, double>();
            for (int index = 0; index < seconds * 60; index += 1)
            {
                SimCommand command = SimStep.NewCommand();
                command.Mode = "versus";
                command.StandStill = bench.OpponentMode == "passive" ? "blue" : "";
                command.Held = held != null ? held(world) : new List<double>();
                SimStep.StepSim(k, world, command, orders);
                foreach (Fighter fighter in world.Fighters) if (fighter.Corner == "blue" && fighter.Punch != null && !swung.ContainsKey(fighter.Id)) swung[fighter.Id] = world.Time;
            }
            return new BenchRun { World = world, Swung = swung };
        }

        private static double[] Hip(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
        private static double Apart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);
        private static Fighter RedOf(World world) => world.Fighters.Find(fighter => fighter.Corner == "red");
        private static List<Fighter> BluesOf(World world) => world.Fighters.FindAll(fighter => fighter.Corner == "blue");

        [Test]
        public void TestArmour_HeWearsTheSet_HandsEmpty_BeforeAGauntletOfUnarmouredMenEachWithAWeaponOfAnotherKind()
        {
            foreach (string id in new[] { "knight/sallet", "samurai/open", "legionary/own", "mingBrigandine/bell" })
            {
                BenchSetup bench = B.ArmourBench(ArmourEntry(id));
                Assert.That(Worn(bench.Player), Is.EqualTo(id));
                Assert.That(string.IsNullOrEmpty(Style(bench.Player.Style).Weapon) ? null : Style(bench.Player.Style).Weapon, Is.Null, id + ": no weapon");
                Assert.That(bench.OpponentMode, Is.EqualTo("hold"));
                Assert.That(bench.Weapons, Is.EqualTo(Benches.Gauntlet.Weapons), id);
                List<string> heldWeapons = bench.Opponents.Select(inputs => Style(inputs.Style).Weapon).ToList();
                Assert.That(heldWeapons, Is.EqualTo(bench.Weapons), id + ": each holds his weapon");
                Assert.That(heldWeapons.Distinct().Count(), Is.EqualTo(heldWeapons.Count), id + ": every weapon a different kind");
                foreach (BodyInputs inputs in bench.Opponents) Assert.That(Worn(inputs), Is.EqualTo(Benches.BenchKits["bare"].Kind + "/" + Benches.BenchKits["bare"].Set));
                Assert.That(bench.Posts.Blue.Count, Is.EqualTo(bench.Opponents.Count));
                // The player in the middle, the four in the Colosseum's four corners.
                Assert.That(bench.Place, Is.EqualTo("colosseum"));
                Assert.That(bench.Posts.Red, Is.EqualTo(new double[] { 0, 0 }));
                Assert.That(bench.Posts.Blue.Select(post => Math.Sign(post[0]) + "" + Math.Sign(post[1])).Distinct().Count(), Is.EqualTo(4), id);
            }
            foreach (string key in Benches.Gauntlet.Weapons) Assert.That(T.Weapons.Weapons[key], Is.Not.Null, key);
            Assert.That(T.Weapons.Weapons["longSpear"].Hands, Is.EqualTo("two"));
        }

        [Test]
        public void TestWeapon_ThePlayerHoldsIt_ThreeStillMenStandBeforeHim_UnarmouredInMailInPlate()
        {
            foreach (WeaponEntry entry in R.Weapons())
            {
                BenchSetup bench = B.WeaponBench(entry);
                StyleSpec style = T.Moves.Styles.TryGetValue(bench.Player.Style, out StyleSpec found) ? found : null;
                Assert.That(style, Is.Not.Null, entry.Id);
                if (entry.Shield) Assert.That(style.Shield, Is.EqualTo(entry.Key), entry.Id);
                else Assert.That(style.Weapon, Is.EqualTo(entry.Key), entry.Id);
                Assert.That(bench.Player.Mounted, Is.EqualTo(false));
                Assert.That(bench.OpponentMode, Is.EqualTo("passive"));
                Assert.That(bench.Opponents.Select(Worn), Is.EqualTo(Benches.BenchKits.Select(kit => kit.Value.Kind + "/" + kit.Value.Set)));
            }
        }

        [Test]
        public void TestUnit_TheOpponentIsAlwaysOfHisClass_DrawnAnewAndDifferentEachPress()
        {
            IReadOnlyList<UnitEntry> roster = R.Units();
            foreach (UnitEntry entry in roster)
            {
                string kind = B.BenchClass(entry.Inputs);
                List<UnitEntry> pool = B.BenchFoes(entry, roster);
                Assert.That(pool.Count > 0 && !pool.Contains(entry), Is.True, entry.Id);
                Assert.That(pool.All(other => B.BenchClass(other.Inputs) == kind), Is.True, entry.Id + ": " + kind);
                for (int seed = 1; seed <= 4; seed += 1) Assert.That(B.BenchClass(B.UnitBench(entry, roster, Seeded(seed * 31 + entry.Id.Length)).Opponents[0]), Is.EqualTo(kind), entry.Id);
            }
            UnitEntry plate = UnitEntry("plate@england");
            var foes = new HashSet<string>();
            string last = null;
            for (int seed = 1; seed <= 12; seed += 1)
            {
                BenchSetup bench = B.UnitBench(plate, roster, Seeded(seed), last);
                Assert.That(bench.Foe, Is.Not.EqualTo(last));
                Assert.That(bench.OpponentMode, Is.EqualTo("fight"));
                Assert.That(bench.Player.Style, Is.EqualTo(plate.Inputs.Style));
                last = bench.Foe;
                foes.Add(bench.Foe);
            }
            Assert.That(foes.Count, Is.GreaterThan(3), "different seeds, different opponents");
            // A horse archer never draws a man on foot, nor heavy foot a rider or a shooter.
            UnitEntry horseArcher = UnitEntry("parthians.archer.steppeBow");
            for (int seed = 1; seed <= 40; seed += 1)
            {
                Assert.That(B.BenchClass(B.UnitBench(horseArcher, roster, Seeded(seed)).Opponents[0]), Is.EqualTo("horse"));
                Assert.That(B.BenchClass(B.UnitBench(plate, roster, Seeded(seed)).Opponents[0]), Is.EqualTo("blade"));
            }
            // The band is wide: half to twice his rating, where that holds enough.
            Assert.That(B.BenchFoes(plate, roster).All(other => Js.Or(other.Rating, 0) == 0 || (other.Rating >= plate.Rating / 2 && other.Rating <= plate.Rating * 2)), Is.True);
        }

        [Test]
        public void TheGauntletFightsHeadless_TheManHeWalksUpToGoesForHim_TheOthersKeepTheirPosts()
        {
            BenchSetup bench = B.ArmourBench(ArmourEntry("knight/sallet"));
            int target = Array.IndexOf(bench.Weapons, "longSpear");
            // A man set `back` m from a post, toward the middle of the floor.
            double[] Before(double[] post, double back) => new[] { post[0] - Math.Sign(post[0]) * back, post[1] };
            List<double> Held(World world) => new List<double> { RedOf(world).Id };
            // Set down a couple of paces before the spearman and held there, his hands empty.
            BenchRun run = RunBench(bench, 5, held: Held, before: world => { double[] at = Before(bench.Posts.Blue[target], 2.2); Engine.Sim.PlaceFighter(RedOf(world), at[0], at[1]); });
            Fighter red = RedOf(run.World);
            Assert.That(red.Weapon?.Held == true ? red.Weapon.Kind : null, Is.Null);
            List<Fighter> men = BluesOf(run.World);
            Assert.That(men.Count, Is.EqualTo(bench.Opponents.Count));
            Assert.That(run.Swung.ContainsKey(men[target].Id), Is.True, "the spearman struck at him");
            Assert.That(run.Swung[men[target].Id], Is.LessThan(4), "within a few seconds");
            for (int index = 0; index < men.Count; index++)
            {
                if (index == target) continue;
                Assert.That(run.Swung.ContainsKey(men[index].Id), Is.False, bench.Weapons[index] + " kept his hand");
                Assert.That(Apart(Hip(men[index]), bench.Posts.Blue[index]), Is.LessThan(1), bench.Weapons[index] + " kept his post");
            }
            // Walked up to a shooter, he looses at him.
            double[] post = bench.Posts.Blue[0];
            BenchRun shot = RunBench(bench, 6, held: Held, before: world => { double[] at = Before(post, Benches.Gauntlet.Hold().ShootWithin.Value - 2); Engine.Sim.PlaceFighter(RedOf(world), at[0], at[1]); });
            Assert.That(shot.Swung.ContainsKey(BluesOf(shot.World)[0].Id), Is.True, "the " + bench.Weapons[0] + " loosed");
            // Where he starts, nobody comes for him or shoots (the hold outlasting the orders cleared as play is taken up: main.js).
            BenchRun still = RunBench(bench, 4, held: Held, before: world => CommandFns.ClearOrders(world));
            Assert.That(still.BlueSwung, Is.EqualTo(0));
            List<Fighter> stood = BluesOf(still.World);
            for (int index = 0; index < stood.Count; index++) Assert.That(Apart(Hip(stood[index]), bench.Posts.Blue[index]), Is.LessThan(1), bench.Weapons[index]);
        }

        [Test]
        public void TheOtherBenchesFightHeadless_TheStillMenNeverSwing()
        {
            BenchRun weapon = RunBench(B.WeaponBench(WeaponEntry("longsword")), 4);
            Assert.That(weapon.World.Fighters.Count(fighter => fighter.Corner == "blue"), Is.EqualTo(3));
            // (The sword he is given, before he fights with it: in four seconds on three still men it may be left in one, lodge.js, and his dagger drawn.)
            Assert.That(RunBench(B.WeaponBench(WeaponEntry("longsword")), 0).World.Fighters.Find(fighter => fighter.Corner == "red").Weapon?.Kind, Is.EqualTo("longsword"));
            Assert.That(weapon.BlueSwung, Is.EqualTo(0));
            BenchRun unit = RunBench(B.UnitBench(UnitEntry("plate@england") ?? R.Units()[0], R.Units(), Seeded(3)), 3);
            Assert.That(unit.World.Fighters.All(fighter => fighter.X.All(x => !double.IsNaN(x) && !double.IsInfinity(x))), Is.True);
        }
    }
}
