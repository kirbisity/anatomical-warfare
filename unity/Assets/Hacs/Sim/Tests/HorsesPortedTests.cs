using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of horses.js and robotdogs.js (slice C4d), ported with their cases and assertions as they are, as far as they need nothing past
    /// the tables and functions of these two modules. Ported (all pass at the frozen commit under `node --test`):
    ///   test/horsebard.test.js:63 'mass and protection by part ...' (BARDING and bardingAt alone);
    ///   test/horsewind.test.js:27 'a horse in the same armour as its rider stands as he does ...' (BARDING alone);
    ///   test/breeds.test.js:6 'each breed stands and weighs within its sources' (HORSES alone).
    /// Deferred, each needing a module not yet ported:
    ///   horsebard.test.js :17 (cast.js mountedKnight; PRESETS as BodyInputs through IHorseInputs: C6b.3; the same mountOf calls on every preset are in the
    ///   golden), :29 and :50 and :134 (horsemesh.js, horsebase.js, mounted.js, detailmaps: drawing and physics);
    ///   horsemesh.test.js (all: horsemesh.js, horsehair.js); horsenerve.test.js (physics, ai); horsepeoples.test.js (cast.js, physics, ai, riding.js: levels
    ///   and fights; its :17 and :63 read horses.js through cast.js's men); horsewind.test.js :14 (mounted.js barded), :33 and :64 (mounted.js, riding.js,
    ///   physics); breeds.test.js :22 (cast.js); mountedteams.test.js (PRESETS inputs, createWorld; its :39 sidesMounted lines and :19 mountAll lines are in the golden);
    ///   robodogs.test.js (physics, machinefx.js, weapons: every test runs a world).
    /// </summary>
    public class HorsesPortedTests
    {
        private static readonly Tables T = HorsesFixture.T;

        private static BardingKit Barding(string key) => T.Horses.Barding[key];

        [Test]
        public void MassAndProtectionByPart_HorsebardLine63()
        {
            Assert.That(Barding("plate").Mass >= 30 && Barding("plate").Mass <= 45, Is.True);
            Assert.That(Barding("lamellar").Mass >= 25 && Barding("lamellar").Mass <= 40, Is.True);
            foreach (string barding in new[] { "plate", "lamellar" }) // js-for-of
            {
                foreach (string part in new[] { "head", "neck", "chest", "body" }) // js-for-of
                    Assert.That(Barding(barding).Parts[part].Cut > 0.8, Is.True, barding + " " + part);
                Assert.That(Barding(barding).Parts["legs"].Cut, Is.EqualTo(0));
            }
            // The crinet's mail under the throat lets a point through more than the peytral's plate.
            Assert.That(Barding("plate").Parts["neck"].Pierce < Barding("plate").Parts["chest"].Pierce, Is.True);
            // Struck on the breast the peytral takes it; under its hem (between the forelegs) the horse is bare.
            Assert.That(HorsesFns.BardingAt(T, "plate", "chest", 0.75 * 1.58, 1.58).Cut, Is.EqualTo(1));
            Assert.That(HorsesFns.BardingAt(T, "plate", "chest", 0.5 * 1.58, 1.58).Cut, Is.EqualTo(0));
            Assert.That(HorsesFns.BardingAt(T, "plate", "chest").Cut, Is.EqualTo(1));
            // The lamellar skirt hangs below the belly: no bare band.
            Assert.That(HorsesFns.BardingAt(T, "lamellar", "body", 0.5 * 1.34, 1.34).Cut, Is.EqualTo(Barding("lamellar").Parts["body"].Cut));
        }

        [Test]
        public void ASteedInTheSameArmourAsItsRider_HorsewindLine27()
        {
            Assert.That(Barding("lamellar").Parts["body"].Cut >= 0.92, Is.True);
            Assert.That(Barding("brigandine").Parts["body"].Cut >= 0.9, Is.True);
            foreach (string kind in new[] { "plate", "lamellar", "brigandine", "mingFront" }) // js-for-of
                Assert.That(Barding(kind).Parts["chest"].Bullet > 0, Is.True, kind + " stops some of a ball");
        }

        [Test]
        public void EachBreedStandsAndWeighsWithinItsSources_BreedsLine6()
        {
            // [withers m low, high, mass kg low, high]
            var bounds = new (string Breed, double Low, double High, double Light, double Heavy)[]
            {
                ("destrier", 1.42, 1.57, 450, 600), ("warhorse", 1.42, 1.57, 420, 550), ("arabian", 1.42, 1.52, 380, 450),
                ("turkoman", 1.45, 1.6, 400, 450), ("steppe", 1.22, 1.42, 250, 370), ("mingBorder", 1.32, 1.4, 320, 400), ("japanese", 1.25, 1.35, 250, 350),
            };
            for (int i = 0; i < bounds.Length; i++)
            {
                HorseBreed horse = T.Horses.Horses[bounds[i].Breed];
                Assert.That(horse.Withers >= bounds[i].Low && horse.Withers <= bounds[i].High, Is.True, bounds[i].Breed + " withers " + horse.Withers);
                Assert.That(horse.Mass >= bounds[i].Light && horse.Mass <= bounds[i].Heavy, Is.True, bounds[i].Breed + " mass " + horse.Mass);
            }
            HorseBreed mingBorder = T.Horses.Horses["mingBorder"];
            HorseBreed japanese = T.Horses.Horses["japanese"];
            Assert.That(mingBorder.Withers > japanese.Withers && mingBorder.Mass > japanese.Mass, Is.True, "the Ming horse a little bigger than the Japanese");
            HorseBreed destrier = T.Horses.Horses["destrier"];
            HorseBreed steppe = T.Horses.Horses["steppe"];
            Assert.That(destrier.Accel < steppe.Accel && destrier.Lateral < steppe.Lateral, Is.True, "the heaviest the slowest away and widest in a turn");
        }
    }
}
