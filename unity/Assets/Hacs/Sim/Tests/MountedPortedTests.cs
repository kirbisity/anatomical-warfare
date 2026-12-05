using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of physics/mounted.js (slice C7.5b), ported with their cases and assertions as they are, as far as they need nothing past
    /// mounted.js's pure functions and the tables (all pass at the frozen commit under `node --test` unless marked):
    ///   test/mounted.test.js:39 'barding: ...' (its last assertion, line 46, BARDING alone; its mountOf lines run the presets' inputs, which reach
    ///   horses.js through body.js's inputs (C6b.3), and are in C4d's horses-robotdogs golden);
    ///   test/mounted.test.js:49 'a horse gets away no faster ...' (its turnRadius assertions, lines 70 and 72, on the knight's destrier and Saladin's
    ///   arabian as createHorse makes their spec; the rides before them run a world);
    ///   test/mountedteams.test.js:39 (its sidesMounted lines, 40-44; the rest copies the presets' inputs: C6b.3);
    ///   test/horsewind.test.js:14 'barding stops a sword cut ...' (barded: deferred to this slice by C4d) and :33 'a horse is blown the sooner ...'
    ///   (its horseLoadTiring and horseTiring lines, 34-51; the rest makes a world and calls riding.js chargePace).
    /// Deferred (every other test of the two files runs a world: physics.js createWorld, advance, placeFighter, throwPunch, bladeStrike,
    /// handVelocityOf, aimPoint, injuryOf (C7.1-C7.4b), ai.js thinkAll (C8), tools/couched.js, tools/riding-motion.js): mounted.test.js :29, :75,
    /// :89, :108, :133, :148, :165, :197, :247, :269, :286, :332, :365, :381, :394, :433, :445, :451, :480; mountedteams.test.js :14, :27, :57,
    /// :66, :88, :100. Of these, mountedteams.test.js :66 ('red rider at z 1.836 beside foot to 1.43') and :88 ('centred') fail at the frozen
    /// commit (source tests stale: formation.js places the riders otherwise now).
    /// </summary>
    public class MountedPortedTests
    {
        private static readonly Tables T = HorsesFixture.T;

        /// <summary>A rider's horse as createHorse :136 gives it its spec (the census copy of its breed); the rest of it is not read here.</summary>
        private static Horse HorseOf(string breedKey)
        {
            HorseBreed breed = T.Horses.Horses[breedKey];
            return new Horse
            {
                Spec = new Spec
                {
                    Label = breed.Label, Mass = breed.Mass, Withers = breed.Withers, Gallop = breed.Gallop, Canter = breed.Canter, Trot = breed.Trot, Walk = breed.Walk,
                    Accel = breed.Accel, Lateral = breed.Lateral, Spin = breed.Spin, Coats = new List<string>(breed.Coats),
                },
                Withers = breed.Withers,
            };
        }

        // test/mounted.test.js:46
        [Test]
        public void Barding_MountedLine39()
        {
            Assert.That(T.Horses.Barding["plate"].Parts["chest"].Cut > 0.9 && T.Horses.Barding["lamellar"].Parts["chest"].Cut > 0.8 && T.Horses.Barding["bare"].Parts["chest"].Cut == 0, Is.True);
        }

        // test/mounted.test.js:70-72 (the knight rides a destrier, Saladin an arabian: horses.js mountOf of their presets)
        [Test]
        public void TurnsNoTighterThanItCanLean_MountedLine49()
        {
            Horse destrier = HorseOf("destrier");
            Horse arab = HorseOf("arabian");
            Assert.That(Mounted.TurnRadius(destrier, 10) >= 100 / T.Horses.Horses["destrier"].Lateral - 1e-6, Is.True);
            // A light horse turns tighter than the great horse at the same speed.
            Assert.That(Mounted.TurnRadius(arab, 10) < Mounted.TurnRadius(destrier, 10), Is.True);
        }

        // test/mountedteams.test.js:40-44
        [Test]
        public void SidesMounted_MountedteamsLine39()
        {
            Assert.That(HorsesFns.SidesMounted(JsValue.Of("both")), Is.EqualTo(new[] { "red", "blue" }));
            Assert.That(HorsesFns.SidesMounted(JsValue.Of("blue")), Is.EqualTo(new[] { "blue" }));
            var sides = new OrderedMap<string, JsValue>(true);
            sides["red"] = JsValue.Of(true);
            sides["blue"] = JsValue.Of(false);
            Assert.That(HorsesFns.SidesMounted(JsValue.OfObject(sides)), Is.EqualTo(new[] { "red" }));
            Assert.That(HorsesFns.SidesMounted(JsValue.Of("")), Is.Empty);
            Assert.That(HorsesFns.SidesMounted(JsValue.Undefined), Is.Empty);
        }

        private static readonly HarmMixResult Cut = new HarmMixResult(0.15, 0.85, 0);

        // test/horsewind.test.js:14
        [Test]
        public void BardingStopsASwordCut_HorsewindLine14()
        {
            foreach (string kind in new[] { "lamellar", "brigandine", "plate" }) // js-for-of
            {
                BardedHarm through = Mounted.Barded(T, T.Horses.Barding[kind].Parts["chest"], 120, Cut, edgeDraw: 0.5);
                Assert.That(through.Cut, Is.EqualTo(0), kind + ": a 120 J cut");
                Assert.That(through.Blunt > 0, Is.True, kind + ": the cut stopped lands as a blow");
            }
            // A heavy polearm's cut gets a little through lamellar, far less than its (1 - cut) share of the whole (the old rule's 34 J).
            BardedHarm heavy = Mounted.Barded(T, T.Horses.Barding["lamellar"].Parts["chest"], 300, new HarmMixResult(0.2, 0.8, 0), edgeDraw: 0.5);
            Assert.That(heavy.Cut > 0 && heavy.Cut < 10, Is.True, "a 300 J cut through lamellar: " + Js.ToFixed(heavy.Cut, 1) + " J");
            // The bare horse takes the edge whole.
            Assert.That(Mounted.Barded(T, T.Horses.Barding["bare"].Parts["chest"], 120, Cut).Cut > 100, Is.True);
        }

        // test/horsewind.test.js:34-51
        [Test]
        public void AHorseIsBlownTheSoonerTheHeavierItsLoad_HorsewindLine33()
        {
            Assert.That(Mounted.HorseLoadTiring(T, 0.15), Is.EqualTo(1));
            Assert.That(Mounted.HorseLoadTiring(T, 0.3) > 1.3 && Mounted.HorseLoadTiring(T, 0.3) < 1.5, Is.True);
            double GallopFor(double burden)
            {
                var horse = new Horse { Speed = 12, Paces = new Paces { Gallop = 12 }, Burden = burden, Tire = 0 };
                double seconds = 0;
                while (horse.Tire < 1 && seconds < 600)
                {
                    horse.Tire = Mounted.HorseTiring(T, horse, 1, 0.1);
                    seconds += 0.1;
                }
                return seconds;
            }
            double light = GallopFor(0.2);
            double heavy = GallopFor(0.55);
            Assert.That(System.Math.Abs(light - T.Config.World.Mount.Stamina.GallopSeconds) < 1, Is.True, "easily laden: blown in " + Js.ToFixed(light, 0) + " s");
            Assert.That(heavy < 0.5 * light, Is.True, "over half its weight: blown in " + Js.ToFixed(heavy, 0) + " s");
            // Through mud that holds it to half its gallop, half its gallop is full effort.
            var mired = new Horse { Speed = 6, Paces = new Paces { Gallop = 12 }, Burden = 0.2, Tire = 0 };
            var copy = new Horse { Speed = 6, Paces = mired.Paces, Burden = 0.2, Tire = 0 };
            Assert.That(Mounted.HorseTiring(T, mired, 0.5, 1) > Mounted.HorseTiring(T, copy, 1, 1), Is.True);
        }
    }
}
