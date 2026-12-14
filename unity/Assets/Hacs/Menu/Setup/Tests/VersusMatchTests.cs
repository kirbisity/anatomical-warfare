using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Modes;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>Choosing the Deadliest Warrior match (lane DW-C): each fighter's rating and cost on his corner, and the Random fight's fair pair and its request.</summary>
    public class VersusMatchTests
    {
        private static GameContent Content => SetupFixture.Content;

        [Test]
        public void RatingAndCost_AreTheContentsOwnReaders_ForEveryFighter()
        {
            VersusFighters view = VersusFighters.Of(Content);
            VersusMatch match = view.Match;
            int rated = 0;
            for (int i = 0; i < view.Fighters.Count; i++)
            {
                string key = view.Fighters[i].Key;
                Assert.That(match.Cost(i), Is.EqualTo(Content.Cost.ManCostOf(new MemoTables(), Content.Warrior(key)).Total), key);
                Assert.That(match.Cost(i), Is.GreaterThan(0), key);
                Assert.That(match.Rating(i), Is.EqualTo(Content.Roster.RatingOf(Content.Warrior(key)) ?? 0), key);
                Assert.That(match.CostText(i), Is.Not.Empty, key);
                if (match.Rating(i) > 0) { rated++; Assert.That(match.RatingText(i), Is.Not.Empty, key); }
                else Assert.That(match.RatingText(i), Is.Empty, key);
            }
            Assert.That(rated, Is.GreaterThan(view.Fighters.Count / 2), "most fighters are rated");
            Assert.Throws<ArgumentOutOfRangeException>(() => match.Rating(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => match.Cost(view.Fighters.Count));
        }

        [Test]
        public void RandomPair_IsTheSameForTheSameSeed_AndVaries()
        {
            VersusMatch match = VersusFighters.Of(Content).Match;
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 120; seed++)
            {
                int[] pair = match.RandomPair(seed);
                Assert.That(pair, Is.EqualTo(match.RandomPair(seed)), "seed " + seed);
                seen.Add(pair[0] + "/" + pair[1]);
            }
            Assert.That(seen.Count, Is.GreaterThan(20), "the seeds draw many different pairs");
        }

        [Test]
        public void RandomPair_IsTwoFightersOfAboutTheSameCost_AndOnePeriod_NeverOfOneUnit()
        {
            VersusFighters view = VersusFighters.Of(Content);
            VersusMatch match = view.Match;
            var memo = new MemoTables();
            for (int seed = 0; seed < 400; seed++)
            {
                int[] pair = match.RandomPair(seed);
                Assert.That(pair, Is.Not.Null);
                Assert.That(pair[0], Is.Not.EqualTo(pair[1]), "seed " + seed);
                RosterCard a = Content.Roster.Warrior(view.Fighters[pair[0]].Key), b = Content.Roster.Warrior(view.Fighters[pair[1]].Key);
                double costA = match.Cost(pair[0]), costB = match.Cost(pair[1]);
                double low = Math.Min(costA, costB), high = Math.Max(costA, costB);
                Assert.That(high, Is.LessThanOrEqualTo(low * (1 + RandomFight.CostBand)), a.Key + " against " + b.Key);
                Assert.That(FightingEras.FightingEraOf(Content.T, memo, a.Inputs), Is.EqualTo(FightingEras.FightingEraOf(Content.T, memo, b.Inputs)), a.Key + " against " + b.Key);
                Assert.That(a.Unit ?? a.Key, Is.Not.EqualTo(b.Unit ?? b.Key));
            }
        }

        [Test]
        public void ARandomFightRequest_IsAVersusOfThePair_AndStartsAnOnePerSideBout()
        {
            VersusFighters view = VersusFighters.Of(Content);
            for (int seed = 1; seed <= 12; seed++)
            {
                int[] pair = view.Match.RandomPair(seed);
                GameRequest request = view.Match.RandomRequest(seed);
                Assert.That(request.Mode, Is.EqualTo(GameModeKeys.Versus));
                Assert.That(request.Red, Is.EqualTo(new[] { view.Fighters[pair[0]].Key }));
                Assert.That(request.Blue, Is.EqualTo(new[] { view.Fighters[pair[1]].Key }));
                Assert.That(request.Seed, Is.EqualTo(seed));
                Assert.That(GameRequest.FromJson(request.ToJson()).ToJson(), Is.EqualTo(request.ToJson()));
                GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
                int red = 0, blue = 0;
                foreach (var f in bout.World.Fighters) { if (f.Corner == "red") red++; else blue++; }
                Assert.That(red, Is.EqualTo(1), "seed " + seed);
                Assert.That(blue, Is.EqualTo(1), "seed " + seed);
            }
        }
    }
}
