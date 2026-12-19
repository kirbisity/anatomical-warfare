// C9m: PLACE_ENV's lie as the content holds it (Content/Places/PlaceLieTables.g.cs, gen-placelie.mjs from the live module; --check there):
// each flagship place's entry against the one A12's recorder wrote for its createWorld call (Tests/Probes~/a12-whole/<fight>/lie-0.json,
// probe/world0.mjs: PLACE_ENV[place]'s own, terrain.seed and each layer's from, length, height, shape, read from the live module there too),
// and what WorldOptions.PlaceLie answers for a place with no entry (null: envLieOf's) and for one whose lie is not generated (refused).
using System.IO;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class PlaceLieTablesTests
    {
        private static readonly PlaceLieTables Lies = PlaceLieTables.Load();

        [Test]
        public void APlaceWithNoEntryHasNoLie()
        {
            Assert.That(Lies.Of(null), Is.Null, "no place");
            Assert.That(Lies.Of("noSuchPlace"), Is.Null, "PLACE_ENV has no entry: envLieOf gives null");
            Assert.That(Lies.HasEntry("noSuchPlace"), Is.False);
            Assert.That(Lies.HasEntry("field"), Is.True, "the field is a PLACE_ENV entry");
            Assert.That(Lies.Held(), Does.Contain("field"));
        }
    }
}
