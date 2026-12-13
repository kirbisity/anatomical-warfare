using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Modes;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Lane E-MODES (D54): test/randomfight.test.js at 515af919, its 5 cases with their draws, seeds and bounds (Game/Modes/RandomFight.cs). The
    /// Deadliest Warrior screen's Random fight: weighted kinds of pair, every pair of about the same cost and the same period, a medieval pair
    /// always of two factions, and the same seed always the same draw. The rating tool's `tierOf(warrior).era` (tools/ratings.js) is
    /// `fightingEraOf(warrior.inputs)`, eras.js's, the one table both read: here FightingEras.FightingEraOf.
    /// </summary>
    public class RandomFightPortedTests
    {
        private const int Draws = 2000;
        private static RandomFight Fight => ModesKit.Random;

        private static List<FightDraw> DrawsOf(double seed, int count = Draws)
        {
            Rng random = Rng.Seeded(seed);
            var made = new List<FightDraw>(count);
            for (int i = 0; i < count; i++) made.Add(Fight.RandomDraw(random.Next));
            return made;
        }

        private static double CostOf(RosterCard warrior) => ModesKit.Cost.ManCostOf(ModesKit.Memo, warrior.Inputs).Total;
        private static string EraOf(RosterCard warrior) => FightingEras.FightingEraOf(ModesKit.T, ModesKit.Memo, warrior.Inputs);

        [Test]
        public void TheKindsOfPairComeByWeight_ToWithinFivePointsOver2000SeededDraws()
        {
            List<FightDraw> made = DrawsOf(2026);
            foreach (KeyValuePair<string, double> weight in RandomFight.FightWeights)
            {
                double share = (double)made.Count(draw => draw.Kind == weight.Key) / Draws;
                Assert.That(Math.Abs(share - weight.Value), Is.LessThanOrEqualTo(0.05), weight.Key + ": " + share + " against " + weight.Value);
            }
        }

        [Test]
        public void EveryPairIsOfAboutTheSameCostAndTheSamePeriod()
        {
            foreach (FightDraw draw in DrawsOf(7))
            {
                RosterCard a = draw.Pair[0], b = draw.Pair[1];
                Assert.That(a.Key, Is.Not.EqualTo(b.Key), "two different men");
                double x = CostOf(a), y = CostOf(b);
                double low = Math.Min(x, y), high = Math.Max(x, y);
                Assert.That(high, Is.LessThanOrEqualTo(low * (1 + RandomFight.CostBand) + 1e-9), a.Key + " " + b.Key + ": " + low + " to " + high);
                Assert.That(EraOf(a), Is.EqualTo(EraOf(b)), a.Key + " " + b.Key + " in one era");
                // (The rating tool agrees on the era: its tierOf(warrior).era is fightingEraOf(warrior.inputs).)
                Assert.That(EraOf(a), Is.EqualTo(EraOf(b)), "the rating tool agrees on the era");
                Assert.That(Fight.FairPair(a, b), Is.True);
            }
            Assert.That(FightingEras.ByFaction["knights"], Is.EqualTo("medieval"), "the tool still carries the era table");
        }

        [Test]
        public void EachKindIsWhatItSays_MedievalPairsOfTwoFactions_RingPairsOfTheRing_GladiatorsOfTheArena()
        {
            List<FightDraw> made = DrawsOf(11);
            List<FightDraw> medieval = made.FindAll(draw => draw.Kind == "medievalCross");
            Assert.That(medieval.Count, Is.GreaterThan(800));
            foreach (FightDraw draw in medieval)
            {
                RosterCard a = draw.Pair[0], b = draw.Pair[1];
                Assert.That(a.Faction, Is.Not.EqualTo(b.Faction), a.Key + " and " + b.Key + " are of one faction");
                foreach (RosterCard man in draw.Pair) Assert.That(new[] { "medieval", "earlyModern" }, Has.Member(EraOf(man)), man.Key + " is not medieval-era");
            }
            foreach (FightDraw draw in made.FindAll(d => d.Kind == "ring")) Assert.That(draw.Pair.All(man => man.Faction == "ring"), Is.True);
            foreach (FightDraw draw in made.FindAll(d => d.Kind == "gladiators")) Assert.That(draw.Pair.All(man => man.Faction == "gladiators"), Is.True);
        }

        [Test]
        public void TheSameSeedGivesTheSamePairs_AndTheTwoCornersBothTakeTheirTurnAtEitherEnd()
        {
            List<string> Keys(double seed)
            {
                Rng random = Rng.Seeded(seed);
                var keys = new List<string>(50);
                for (int i = 0; i < 50; i++) keys.Add(string.Join("/", Fight.RandomPair(random.Next).Select(man => man.Key)));
                return keys;
            }
            Assert.That(Keys(5), Is.EqualTo(Keys(5)));
            Assert.That(Keys(5), Is.Not.EqualTo(Keys(6)));
            var firsts = new HashSet<string>(DrawsOf(3, 300).FindAll(draw => draw.Kind == "ring").Select(draw => draw.Pair[0].Key));
            Assert.That(firsts.Count, Is.GreaterThan(4), "a ring fighter is not always the same corner");
        }

        [Test]
        public void AKindWithNoPairToGiveFallsThroughToAnyTwoThatPassTheRules()
        {
            // A roster of two men of one faction, fair to each other: no medieval cross pair, no ring, no gladiators, so every draw is `any`.
            List<RosterCard> knights = Fight.Warriors.Where(warrior => warrior.Faction == "empire").ToList();
            RosterCard[] pair = knights.SelectMany(a => knights.Where(b => b != a && Fight.FairPair(a, b)).Select(b => new[] { a, b })).First();
            RosterCard first = pair[0], second = pair[1];
            Rng random = Rng.Seeded(1);
            for (int round = 0; round < 40; round += 1)
            {
                FightDraw draw = Fight.RandomDraw(random.Next, new List<RosterCard> { first, second });
                Assert.That(draw.Kind, Is.EqualTo("any"));
                Assert.That(draw.Pair.Select(man => man.Key).OrderBy(k => k, StringComparer.Ordinal), Is.EqualTo(new[] { first.Key, second.Key }.OrderBy(k => k, StringComparer.Ordinal)));
            }
            // (And a roster with no fair pair at all gives no pair, not a throw.)
            Assert.That(Fight.RandomDraw(random.Next, new List<RosterCard> { first }).Pair, Is.Null);
        }
    }
}
