using System;
using System.Collections.Generic;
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

        /// <summary>Stands a level of its own on a place for one test, and takes it away after.</summary>
        private static void WithLevel(string place, string level, PlaceVariants.Variant variant, Action test)
        {
            string before = PlaceVariants.Level;
            PlaceVariants.Levels[place + ":" + level] = variant;
            try { PlaceVariants.Level = level; test(); }
            finally { PlaceVariants.Level = before; PlaceVariants.Levels.Remove(place + ":" + level); }
        }

        [Test]
        public void ALevelNamesItsOwnLandAndThePlacesStaysItsOwn()
        {
            Func<double, double, double> own = PlaceDress.Base("mobei").Land;
            WithLevel("mobei", "test land", new PlaceVariants.Variant { LandName = "steppe scarp" }, () =>
                Assert.That(PlaceDress.For("mobei").Land(0, 400), Is.EqualTo(PlaceDress.SteppeLand(0, 400))));
            // (a place with no land of its own takes a level's)
            Assert.That(PlaceDress.Base("carrhae").Land, Is.Null);
            WithLevel("carrhae", "test land 2", new PlaceVariants.Variant { LandName = "steppe scarp" }, () =>
            {
                Assert.That(PlaceDress.For("carrhae").Land, Is.Not.Null);
                Assert.That(PlaceDress.Base("carrhae").Land, Is.Null, "the place's own entry is not written");
                Assert.That(PlaceLandscape.Make("carrhae", PlaceFamilies.Dust, 30, 20, null).Own, Is.Not.Null, "the landscape lays the level's land");
            });
            Assert.That(PlaceDress.For("carrhae").Land, Is.Null);
            Assert.That(PlaceDress.Base("mobei").Land, Is.SameAs(own));
            WithLevel("mobei", "test land 3", new PlaceVariants.Variant { LandName = "no such land" }, () =>
                Assert.That(() => PlaceDress.For("mobei"), Throws.InvalidOperationException));
        }

        [Test]
        public void ALevelsGroundLiesOverThePlacesAndOnlyWhileItIsStood()
        {
            PlaceDress own = PlaceDress.Base("carrhae");
            int grass = own.Grass, soil = own.Soil;
            WithLevel("carrhae", "test ground", new PlaceVariants.Variant { Dress = d => { d.Soil = 0x202020; d.SoilMap = "test_scan"; d.DryShare = 0.5; } }, () =>
            {
                PlaceDress d = PlaceDress.For("carrhae");
                Assert.That(d.Soil, Is.EqualTo(0x202020));
                Assert.That(d.SoilMap, Is.EqualTo("test_scan"));
                Assert.That(d.Grass, Is.EqualTo(grass), "what the level does not name stays the place's");
                Assert.That(PlaceDress.For("carrhae"), Is.SameAs(d), "one copy a level");
                PlaceDress changed = PlaceDress.LevelGround("carrhae");
                Assert.That(changed.Soil, Is.EqualTo(0x202020));
                Assert.That(changed.Grass, Is.EqualTo(0), "only what the level changed");
                Assert.That(changed.DryShare, Is.EqualTo(0.5));
                Assert.That(changed.BladeLow, Is.NaN);
            });
            Assert.That(PlaceDress.For("carrhae"), Is.SameAs(own));
            Assert.That(own.Soil, Is.EqualTo(soil));
            Assert.That(PlaceDress.LevelGround("carrhae"), Is.Null);
            // (a level that changes no ground gives none, and the place's own object)
            WithLevel("carrhae", "test pieces", new PlaceVariants.Variant { Pieces = new[] { "baggage" } }, () =>
            {
                Assert.That(PlaceDress.For("carrhae"), Is.SameAs(own));
                Assert.That(PlaceDress.LevelGround("carrhae"), Is.Null);
            });
        }

        [Test]
        public void ALevelTouchesTheLandscapesRecipeLast()
        {
            double rocks = PlaceLandscape.RecipeFor("carrhae", PlaceFamilies.Dust).RockDensity;
            WithLevel("carrhae", "test recipe", new PlaceVariants.Variant { Recipe = r => r.RockDensity = 99 }, () =>
                Assert.That(PlaceLandscape.RecipeFor("carrhae", PlaceFamilies.Dust).RockDensity, Is.EqualTo(99)));
            Assert.That(PlaceLandscape.RecipeFor("carrhae", PlaceFamilies.Dust).RockDensity, Is.EqualTo(rocks));
        }

        [Test]
        public void EveryNamedLandExistsAndCarrhaeIsOpenPlain()
        {
            foreach (KeyValuePair<string, PlaceVariants.Variant> v in PlaceVariants.Levels)
                if (v.Value.LandName != null) Assert.That(PlaceDress.Lands.ContainsKey(v.Value.LandName), Is.True, v.Key);
            Assert.That(PlaceVariants.Of("carrhae", null).Pieces, Is.EqualTo(new[] { "baggage" }));
            PlaceLandscape.Recipe r = PlaceLandscape.RecipeFor("carrhae", PlaceFamilies.Dust);
            Assert.That(r.Hamlets, Is.EqualTo(0));
            Assert.That(r.Style, Is.Null);
            Assert.That(r.LoneDensity, Is.EqualTo(0));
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
