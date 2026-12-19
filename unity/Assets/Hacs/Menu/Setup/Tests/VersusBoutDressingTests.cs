using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The Deadliest Warrior bout as the page makes it (menu.js:826-830): each roster man redressed in one of his kit's designs by the bout's dice, and the
    /// place picked by who rides and who is armed, on both request paths.
    /// </summary>
    public class VersusBoutDressingTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static GameBout Bout(GameRequest request) =>
            GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);

        private static string LookOf(GameRequest request)
        {
            var man = Bout(GameRequest.FromJson(request.ToJson())).Setup.Entries[0].Inputs;
            return man.Outfit?.Kind + "/" + man.Outfit?.Design;
        }

        [Test]
        public void Redressing_IsTheSameForTheSameSeed_AndVariesAcrossSeeds()
        {
            VersusFighters view = VersusFighters.Of(Content);
            int blue = view.IndexOf("plate");
            int varied = 0;
            foreach (FighterOption option in view.Fighters)
            {
                var looks = new HashSet<string>();
                for (int seed = 1; seed <= 24; seed++)
                {
                    string once = LookOf(view.Request(view.IndexOf(option.Key), blue, seed));
                    Assert.That(LookOf(view.Request(view.IndexOf(option.Key), blue, seed)), Is.EqualTo(once), option.Key + " at seed " + seed);
                    looks.Add(once);
                }
                if (looks.Count > 1) varied++;
            }
            Assert.That(varied, Is.GreaterThan(0), "some roster man comes in more than one design");
        }

        [Test]
        public void ASavedFighter_KeepsHisOwnKit()
        {
            VersusFighters view = VersusFighters.Of(Content);
            foreach (FighterOption option in view.Fighters)
            {
                int index = view.IndexOf(option.Key);
                string own = null;
                for (int seed = 1; seed <= 12; seed++)
                {
                    string look = LookOf(view.Request(FighterPick.Kept(view.Saved(index)), FighterPick.Roster(view.IndexOf("plate")), seed));
                    if (own == null) own = look;
                    Assert.That(look, Is.EqualTo(own), option.Key + " at seed " + seed);
                }
            }
        }

        [Test]
        public void ThePlaceRule_RiderField_ArmedColosseum_BareHandedRing_OnBothPaths()
        {
            VersusFighters view = VersusFighters.Of(Content);
            int riders = 0, armed = 0, bare = 0;
            for (int a = 0; a < view.Fighters.Count; a++)
            {
                for (int b = 0; b < view.Fighters.Count; b++)
                {
                    FighterPick red = FighterPick.Roster(a), blue = FighterPick.Roster(b);
                    string expected = view.Rides(red) || view.Rides(blue) ? "field" : view.Armed(red) || view.Armed(blue) ? "colosseum" : "ring";
                    if (expected == "field") riders++; else if (expected == "colosseum") armed++; else bare++;
                    Assert.That(view.Request(a, b, 1).Place, Is.EqualTo(expected), a + " v " + b + " by index");
                    Assert.That(view.Request(red, blue, 1).Place, Is.EqualTo(expected), a + " v " + b + " by pick");
                    Assert.That(view.Request(a, b, 1, "meadow").Place, Is.EqualTo("meadow"), "a place chosen stands");
                }
            }
            Assert.That(riders, Is.GreaterThan(0));
            Assert.That(armed, Is.GreaterThan(0));
            Assert.That(bare, Is.GreaterThan(0), "the roster has bare-handed fighters");
        }

        [Test]
        public void ThePlaceRule_FollowsWhatWasChosenForTheMan()
        {
            VersusFighters view = VersusFighters.Of(Content);
            int tried = 0;
            for (int a = 0; a < view.Fighters.Count; a++)
            {
                FighterPick pick = FighterPick.Roster(a);
                if (!view.Kits.CanRide(pick)) continue;
                FighterPick mounted = view.Kits.Ride(pick, true);
                Assert.That(view.Request(mounted, FighterPick.Roster(a), 1).Place, Is.EqualTo("field"), view.Fighters[a].Key);
                tried++;
            }
            Assert.That(tried, Is.GreaterThan(0));
        }

        [Test]
        public void TheStage_PicksItsPlaceUntilOneIsChosen()
        {
            VersusFighters view = VersusFighters.Of(Content);
            var stage = new VersusStage();
            FighterPick red = FighterPick.Roster(view.IndexOf("plate")), blue = FighterPick.Roster(view.IndexOf("tosei"));
            Assert.That(stage.Request(view, red, blue, 1).Place, Is.EqualTo(view.Request(red, blue, 1).Place));
            Assert.That(stage.PlaceChosen, Is.False);
            stage.SetPlace("ring");
            Assert.That(stage.PlaceChosen, Is.True);
            Assert.That(stage.Request(view, red, blue, 1).Place, Is.EqualTo("ring"));
        }
    }
}
