using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of outfitsets.js and peoples.js (slice C4c), ported with their cases and assertions as they are, as far as they need nothing past
    /// the tables. Ported:
    ///   test/outfitsets.test.js:6 'every design of an outfit belongs to exactly one of its sets'; :27 the last line only (`OUTFIT_BLURBS` keys are outfits);
    ///   :56 'Saladin wears the sipahi's pointed turban helmet' (a test of OUTFITS alone, in this file).
    ///   test/peoples.test.js:7 'every rank is its people plus its stated difference'; :25 its first two assertions (PRESETS from PEOPLES).
    /// Deferred: outfitsets.test.js :15 (the first loop: outfitSets, outfits.js), :34, :45, :51, :61, :80 (setCard, gearTraits, helmChoices, pickableSets,
    /// protectionAt: C6b and C7); peoples.test.js :25's last two assertions (cast.js bannerman, mingSoldier and physics.js seededRandom).
    /// test/horsepeoples.test.js tests levels, casts and fights, none of these modules alone: not ported here.
    /// </summary>
    public class PeoplesOutfitSetsPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        [Test]
        public void EveryDesignOfAnOutfitBelongsToExactlyOneOfItsSets()
        {
            TableMap<OutfitSet[]> sets = T.OutfitSets.OutfitSets;
            Assert.That(sets.Count, Is.GreaterThan(0));
            for (int k = 0; k < sets.Count; k++)
            {
                string kind = sets.KeyAt(k);
                OutfitSpec outfit = T.Outfits.Outfits[kind];
                Assert.That(outfit, Is.Not.Null, kind + " is an outfit");
                var listed = new List<double>();
                OutfitSet[] kinds = sets.ValueAt(k);
                for (int s = 0; s < kinds.Length; s++)
                    for (int d = 0; d < kinds[s].Designs.Length; d++) listed.Add(kinds[s].Designs[d]);
                listed.Sort((a, b) => a.CompareTo(b)); // sort((a, b) => a - b), on whole numbers
                Assert.That(listed.Count, Is.EqualTo(outfit.Designs.Length), kind);
                for (int i = 0; i < listed.Count; i++) Assert.That(listed[i], Is.EqualTo((double)i), kind + " design " + i);
            }
        }

        [Test]
        public void EveryOutfitBlurbIsOfAnOutfit()
        {
            TableMap<OutfitBlurb> blurbs = T.OutfitSets.OutfitBlurbs;
            Assert.That(blurbs.Count, Is.GreaterThan(0));
            for (int k = 0; k < blurbs.Count; k++)
                Assert.That(Array.IndexOf(T.Outfits.OutfitKeys, blurbs.KeyAt(k)) >= 0, Is.True, blurbs.KeyAt(k) + " is an outfit");
        }

        [Test]
        public void SaladinWearsTheSipahisPointedTurbanHelmet()
        {
            OutfitDesign[] designs = T.Outfits.Outfits["saladin"].Designs;
            for (int i = 0; i < designs.Length; i++)
            {
                Assert.That(designs[i].Head.Kind, Is.EqualTo(T.Outfits.Outfits["ottomanHeavy"].Designs[0].Head.Kind));
                Assert.That(designs[i].Head.Design, Is.EqualTo("turban"));
            }
        }

        [Test]
        public void EveryRankIsItsPeoplePlusItsStatedDifference()
        {
            PeoplesTables p = T.Peoples;
            OrderedMap<string, OrderedMap<string, PeopleBuild>> builds = PeopleBuilds.Of(p);
            PeopleBuild garrison = builds["ming"]["garrison"];
            Assert.That(garrison.HeightCm, Is.EqualTo(p.Peoples["ming"].HeightCm.Value));
            Assert.That(garrison.WeightKg, Is.EqualTo(p.Peoples["ming"].WeightKg.Value));
            Assert.That(garrison.Exercise, Is.EqualTo(p.Peoples["ming"].Exercise.Value));
            Assert.That(garrison.Keys, Is.EqualTo(new[] { "heightCm", "weightKg", "exercise" }), "deepEqual: the three keys and no more");
            Assert.That(builds["ming"]["elite"].HeightCm, Is.EqualTo(p.Peoples["ming"].HeightCm.Value + p.Peoples["ming"].Ranks["elite"].HeightCm.Value));
            // The source's line asserts 0.68, but ming.ranks.brigandine.exercise was raised from 0.18 to 0.28 (peoples.js:31, 2026-11-26) and the test
            // was not: `node --test test/peoples.test.js` fails at the frozen commit with 0.78 !== 0.68. Here the figure the table states now (0.78);
            // the old figure's case, 0.5 + 0.18 landing on 0.68, is in the golden's edges ('sums that land off the figure').
            Assert.That(builds["ming"]["brigandine"].Exercise, Is.EqualTo(0.78), "a sum lands on the figure it states (source test says 0.68: stale)");
            // A body of men drawn from another people stands on that people's base.
            Assert.That(builds["qi"]["brigandine"].HeightCm, Is.EqualTo(p.Peoples["mingSouth"].HeightCm.Value + p.Peoples["qi"].Ranks["brigandine"].HeightCm.Value));
            // A mix's kinds are differences from their rank.
            PeopleMix boys = builds["mingCoast"]["garrison"].Mix[2];
            var boysKind = (PeopleRank)p.Peoples["mingCoast"].Ranks["garrison"].Mix[2][1].Object;
            Assert.That(boys.Build.HeightCm, Is.EqualTo(builds["mingCoast"]["garrison"].HeightCm + boysKind.HeightCm.Value));
            for (int n = 0; n < p.Peoples.Count; n++)
            {
                string people = p.Peoples.KeyAt(n);
                PeopleSpec spec = p.Peoples.ValueAt(n);
                for (int r = 0; r < spec.Ranks.Count; r++)
                {
                    PeopleBuild build = builds[people][spec.Ranks.KeyAt(r)];
                    Assert.That(double.IsNaN(build.HeightCm) || double.IsInfinity(build.HeightCm), Is.False, people + " " + spec.Ranks.KeyAt(r) + " heightCm");
                    Assert.That(double.IsNaN(build.WeightKg) || double.IsInfinity(build.WeightKg), Is.False, people + " " + spec.Ranks.KeyAt(r) + " weightKg");
                    Assert.That(double.IsNaN(build.Exercise) || double.IsInfinity(build.Exercise), Is.False, people + " " + spec.Ranks.KeyAt(r) + " exercise");
                }
            }
        }

        [Test]
        public void TheNamedPresetsComeFromThePeoplesTable()
        {
            Assert.That(T.Body.Presets["mingSpear"].HeightCm, Is.EqualTo(T.Peoples.Peoples["ming"].HeightCm.Value + 2));
            Assert.That(T.Body.Presets["bannerBow"].Calories.Value, Is.EqualTo(T.Peoples.Peoples["jurchen"].Calories.Value + 500));
        }
    }
}
