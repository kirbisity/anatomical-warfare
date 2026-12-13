using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The Deadliest Warrior screen's fighters (VersusFighters) are the roster's warriors, and the request they make starts a versus bout of the two picked.</summary>
    public class VersusFightersTests
    {
        private static GameContent Content => SetupFixture.Content;

        [Test]
        public void Fighters_AreTheRostersWarriorsInOrder_EachNamed()
        {
            IReadOnlyList<RosterCard> read = Content.Roster.Warriors;
            VersusFighters view = VersusFighters.Of(Content);
            Assert.That(read.Count, Is.GreaterThan(10));
            Assert.That(view.Fighters.Count, Is.EqualTo(read.Count));
            for (int i = 0; i < read.Count; i++)
            {
                Assert.That(view.Fighters[i].Key, Is.EqualTo(read[i].Key), "fighter " + i);
                Assert.That(view.Fighters[i].Name, Is.EqualTo(read[i].Title), "fighter " + i);
                Assert.That(view.Fighters[i].Name, Is.Not.Empty, "fighter " + i);
                Assert.That(view.Fighters[i].Line, Is.EqualTo(read[i].Line ?? ""), "fighter " + i);
            }
            Assert.That(view.IndexOf("plate"), Is.GreaterThanOrEqualTo(0));
            Assert.That(view.IndexOf("tosei"), Is.GreaterThanOrEqualTo(0));
            Assert.That(view.IndexOf("nobody"), Is.EqualTo(-1));
        }

        [Test]
        public void Draw_IsTheSameForTheSameSeed_AndWithinTheList_AndVaries()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var seen = new HashSet<int>();
            for (int seed = -50; seed < 200; seed++)
            {
                int at = view.Draw(seed);
                Assert.That(at, Is.InRange(0, view.Fighters.Count - 1));
                Assert.That(view.Draw(seed), Is.EqualTo(at));
                seen.Add(at);
            }
            Assert.That(seen.Count, Is.GreaterThan(view.Fighters.Count / 2), "a seed draws widely");
        }

        [Test]
        public void ARequest_IsAVersusOfTheTwoPicked_InTheColosseum_AndSurvivesItsJson()
        {
            VersusFighters view = VersusFighters.Of(Content);
            int red = view.IndexOf("plate"), blue = view.IndexOf("tosei");
            GameRequest request = view.Request(red, blue, 9);
            Assert.That(request.Mode, Is.EqualTo(GameModeKeys.Versus));
            Assert.That(request.Red, Is.EqualTo(new[] { "plate" }));
            Assert.That(request.Blue, Is.EqualTo(new[] { "tosei" }));
            Assert.That(request.Place, Is.EqualTo("colosseum"));
            Assert.That(request.Seed, Is.EqualTo(9));
            Assert.That(request.Title, Does.Contain(view.Fighters[red].Name).And.Contain(view.Fighters[blue].Name));
            Assert.That(GameRequest.FromJson(request.ToJson()).ToJson(), Is.EqualTo(request.ToJson()));
            Assert.Throws<ArgumentOutOfRangeException>(() => view.Request(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => view.Request(0, view.Fighters.Count));
        }

        [Test]
        public void EveryFighterMakesAVersusBout_AsEitherCorner()
        {
            VersusFighters view = VersusFighters.Of(Content);
            for (int i = 0; i < view.Fighters.Count; i++)
            {
                GameRequest request = view.Request(i, (i + 1) % view.Fighters.Count);
                GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
                int red = 0, blue = 0;
                foreach (var f in bout.World.Fighters) { if (f.Corner == "red") red++; else blue++; }
                Assert.That(red, Is.EqualTo(1), view.Fighters[i].Key);
                Assert.That(blue, Is.EqualTo(1), view.Fighters[i].Key);
            }
        }
    }
}
