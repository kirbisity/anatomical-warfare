using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>Which levels get which dressing on the place they share (PlaceVariants).</summary>
    public sealed class PlaceVariantsTests
    {
        [Test]
        public void TheMingFortAndCampStandOnlyAtTumu()
        {
            foreach (string piece in new[] { "post fort", "ming camp" })
            {
                Assert.That(PlaceVariants.Has("mobei", "tumu", piece), Is.True, piece + " at Tumu");
                foreach (string level in new[] { null, "mobei", "ainJalut", "custom" })
                    Assert.That(PlaceVariants.Has("mobei", level, piece), Is.False, piece + " at " + (level ?? "the base"));
            }
        }

        [Test]
        public void MobeiKeepsItsWagonRingAndTheLandAinJalutNeither()
        {
            Assert.That(PlaceVariants.Has("mobei", "mobei", "wagon ring"), Is.True);
            Assert.That(PlaceVariants.KeepsLand("mobei", "mobei"), Is.True);
            Assert.That(PlaceVariants.KeepsFar("mobei", "mobei"), Is.False, "no mountain range over the Gobi");
            Assert.That(PlaceVariants.KeepsFar("mobei", "tumu"), Is.True);
            Assert.That(PlaceVariants.KeepsLand("mobei", "tumu"), Is.True);
            Assert.That(PlaceVariants.KeepsLand("mobei", null), Is.True);
            Assert.That(PlaceVariants.Has("mobei", "ainJalut", "wagon ring"), Is.False);
            Assert.That(PlaceVariants.KeepsLand("mobei", "ainJalut"), Is.False);
            Assert.That(PlaceVariants.Has("mobei", "ainJalut", "gers"), Is.True);
            // (the scarp's cut face goes with the scarp: wherever the land is kept)
            foreach (string level in new[] { null, "mobei", "tumu", "ainJalut" })
                Assert.That(PlaceVariants.Has("mobei", level, "scarp face"), Is.EqualTo(PlaceVariants.KeepsLand("mobei", level)), "scarp face at " + (level ?? "the base"));
        }

        [Test]
        public void EveryLevelVariantIsOfALevelOnThatPlaceAndStartsFromItsBase()
        {
            foreach (var pair in PlaceVariants.Levels)
            {
                string[] parts = pair.Key.Split(':');
                Assert.That(parts.Length, Is.EqualTo(2), pair.Key);
                Assert.That(PlaceVariants.Bases.ContainsKey(parts[0]), Is.True, pair.Key + ": its place has a base");
                LevelEntry level = PlaceLevels.Level(parts[1]);
                Assert.That(level, Is.Not.Null, pair.Key + ": a level");
                Assert.That(Hacs.Prefs.PlaceAlias.Of(level.Scene), Is.EqualTo(parts[0]), pair.Key + ": fought on that place");
            }
        }

        [Test]
        public void APlaceWithoutVariantsHasNoneAndKeepsItsLand()
        {
            Assert.That(PlaceVariants.Of("meadow", null), Is.Null);
            Assert.That(PlaceVariants.KeepsLand("meadow", "agincourt"), Is.True);
        }

        [Test]
        public void TheSteppesLandAndYardFollowTheLevel()
        {
            string before = PlaceVariants.Level;
            try
            {
                PlaceDress dress = PlaceDress.For("mobei");
                PlaceVariants.Level = "tumu";
                Assert.That(dress.Track(0, 76), Is.GreaterThan(0.5), "Tumu's camp yard is trodden");
                PlaceVariants.Level = "mobei";
                Assert.That(dress.Track(0, 76), Is.LessThan(0.5), "no Ming camp's yard at Mobei");
            }
            finally { PlaceVariants.Level = before; }
        }

        [Test]
        public void OnlyTheSteppeStandsItsTuftsFromTheStrawScanAlone()
        {
            Assert.That(PlaceDress.For("mobei").StrawTufts, Is.True, "the steppe has no fresh green grass");
            foreach (string key in new[] { "meadow", "agincourt", "sengoku", "sarhu", "plain", "carrhae" })
                Assert.That(PlaceDress.For(key).StrawTufts, Is.False, key + " keeps both grass scans");
        }
    }
}
