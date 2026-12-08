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

        [TestCase("duel-sengoku", "sengoku")]
        [TestCase("duel-colosseum", "colosseum")]
        public void AFlagshipPlacesLieIsTheOneTheRecorderRead(string fight, string place)
        {
            string path = Path.Combine(SimFiles.Root, "Tests", "Probes~", "a12-whole", fight, "lie-0.json");
            DataNode recorded = Data.Parse(File.ReadAllText(path), "lie-0.json")["tables"];
            Assert.That(recorded["place"].Text(), Is.EqualTo(place));
            PlaceLie want = World0Args.LieOf(recorded["entry"]);
            PlaceLie got = Lies.Of(place);
            Assert.That(got, Is.Not.Null, place);
            Assert.That(got, Is.SameAs(Lies.Of(place)), place + ": one object a place, as PLACE_ENV holds one");
            // (lie-0.json writes `own` as Boolean(own.own): an absent `own` is false there, null here; envLieOf reads its truth.)
            Assert.That(got.Own == true, Is.EqualTo(want.Own == true), place + ".own");
            Assert.That(got.Terrain == null, Is.EqualTo(want.Terrain == null), place + ".terrain");
            if (want.Terrain == null) return;
            Assert.That(SimFiles.Canonical(got.Terrain.Seed), Is.EqualTo(SimFiles.Canonical(want.Terrain.Seed)), place + ".terrain.seed");
            Assert.That(got.Terrain.Layers.Count, Is.EqualTo(want.Terrain.Layers.Count), place + ".terrain.layers");
            for (int i = 0; i < want.Terrain.Layers.Count; i++)
            {
                LieLayer a = got.Terrain.Layers[i], b = want.Terrain.Layers[i];
                string at = place + ".terrain.layers[" + i + "]";
                Assert.That(a.From, Is.EqualTo(b.From), at + ".from");
                Assert.That(SimFiles.Canonical(a.Length), Is.EqualTo(SimFiles.Canonical(b.Length)), at + ".length");
                Assert.That(SimFiles.Canonical(a.Height), Is.EqualTo(SimFiles.Canonical(b.Height)), at + ".height");
                Assert.That(a.Shape, Is.EqualTo(b.Shape), at + ".shape");
            }
        }

        [Test]
        public void APlaceWithNoEntryHasNoLie_AndOneWhoseLieIsNotGeneratedIsRefused()
        {
            Assert.That(Lies.Of(null), Is.Null, "no place");
            Assert.That(Lies.Of("noSuchPlace"), Is.Null, "PLACE_ENV has no entry: envLieOf gives null");
            Assert.That(Lies.HasEntry("field"), Is.True, "the field is a PLACE_ENV entry");
            Assert.That(Lies.Held(), Does.Not.Contain("field"));
            Assert.Throws<NotPortedException>(() => Lies.Of("field"), "an entry whose lie is not generated is refused, never read as none");
            Assert.That(Lies.Held(), Is.EqualTo(new[] { "sengoku", "colosseum" }));
        }
    }
}
