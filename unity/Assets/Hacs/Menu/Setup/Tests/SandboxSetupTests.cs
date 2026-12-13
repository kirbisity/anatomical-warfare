using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The sandbox's setup screen (U-SB): its view-model over the roster, and what it hands back (the sides' men, the place, Mounted, Stand still,
    /// the side played) from the request to the bout the host makes.
    /// </summary>
    public class SandboxSetupTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static string Rider(SandboxSetup setup)
        {
            foreach (SandboxUnit unit in setup.Units) if (unit.CanRide) return unit.Key;
            Assert.Fail("the roster has no warrior who rides");
            return null;
        }

        private static int Riding(GameBout bout)
        {
            int riding = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Mount != null) riding++;
            return riding;
        }

        // ---- the view-model -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheSandbox_OffersTheRostersWarriors_AndOpensOnAMurmilloAgainstARetiarius()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            Assert.That(setup.Units.Count, Is.EqualTo(Content.Roster.Warriors.Count));
            for (int i = 0; i < setup.Units.Count; i++)
            {
                Assert.That(setup.Units[i].Key, Is.EqualTo(Content.Roster.Warriors[i].Key));
                Assert.That(setup.Units[i].CanRide, Is.EqualTo(Content.CanRide(setup.Units[i].Key)), setup.Units[i].Key);
            }
            Assert.That(setup.Count("red", "murmillo"), Is.EqualTo(1));
            Assert.That(setup.Count("blue", "retiarius"), Is.EqualTo(1));
            Assert.That(setup.Place, Is.EqualTo("colosseum"));
            Assert.That(setup.PlayAs, Is.EqualTo(-1), "watched");
            Assert.That(setup.Ready, Is.True);
        }

        [Test]
        public void TheSandbox_OpensFromTheSimsDataFilesAlone_ForTheMenu()
        {
            SandboxSetup setup = SandboxSetup.Open(SetupFixture.ReadData);
            Assert.That(setup.Units.Count, Is.EqualTo(Content.Roster.Warriors.Count));
            Assert.That(setup.Ready, Is.True);
        }

        [Test]
        public void ASidesCounts_Change_AreCapped_AndDropAtZero()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            string a = setup.Units[0].Key, b = setup.Units[1].Key;
            Assert.That(setup.Set("red", a, 5), Is.EqualTo(5));
            Assert.That(setup.Change("red", a, 1), Is.EqualTo(6));
            Assert.That(setup.Change("red", a, -6), Is.EqualTo(0));
            Assert.That(setup.Count("red", a), Is.EqualTo(0), "a unit at zero has no row");
            foreach (KeyValuePair<string, int> row in setup.Rows("red")) Assert.That(row.Key, Is.Not.EqualTo(a));
            setup.Set("red", a, SandboxSetup.MaxPerSide + 5);
            Assert.That(setup.Total("red"), Is.LessThanOrEqualTo(SandboxSetup.MaxPerSide));
            int room = SandboxSetup.MaxPerSide - (setup.Total("red") - setup.Count("red", b));
            Assert.That(setup.Set("red", b, 99), Is.EqualTo(room), "the second unit gets what room is left");
            Assert.That(setup.Total("red"), Is.EqualTo(SandboxSetup.MaxPerSide));
            Assert.That(() => setup.Set("red", "no-such-man", 1), Throws.ArgumentException);
            Assert.That(() => setup.Total("green"), Throws.ArgumentException);
        }

        [Test]
        public void ASideWithNoMen_IsNotReady_AndCannotMakeARequest()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            setup.Set("blue", "retiarius", 0);
            Assert.That(setup.Ready, Is.False);
            Assert.That(() => setup.ToRequest(), Throws.InvalidOperationException);
        }

        [Test]
        public void EveryPlaceTheSandboxOffers_MakesABout()
        {
            foreach (string place in SandboxSetup.PlaceKeys)
            {
                SandboxSetup setup = SandboxSetup.Of(Content);
                setup.Place = place;
                GameBout bout = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
                Assert.That(bout.Place, Is.EqualTo(place));
                Assert.That(bout.World.Fighters.Count, Is.EqualTo(2), place);
            }
        }

        // ---- the request, the entry, the bout -------------------------------------------------------------------------------------------------

        [Test]
        public void TheRequest_CarriesTheMenTheirCounts_ThePlace_AndTheSidePlayed()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            setup.Set("red", "murmillo", 3);
            setup.Set("blue", "retiarius", 2);
            setup.Place = "meadow";
            setup.PlayAs = 1;
            GameRequest request = setup.ToRequest(seed: 9);
            Assert.That(request.Red, Is.EqualTo(new[] { "murmillo", "murmillo", "murmillo" }));
            Assert.That(request.Blue, Is.EqualTo(new[] { "retiarius", "retiarius" }));
            Assert.That(request.Place, Is.EqualTo("meadow"));
            Assert.That(request.PlayAs, Is.EqualTo(1));
            Assert.That(request.SandboxJson, Is.Null, "no Mounted, nobody still: the entry is the old one");
            Assert.That(request.EntryJson(), Is.EqualTo("{\"mode\":\"sandbox\",\"red\":[\"murmillo\",\"murmillo\",\"murmillo\"],\"blue\":[\"retiarius\",\"retiarius\"],\"place\":\"meadow\"}"));

            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            int red = 0, blue = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == "red") red++; else blue++;
            Assert.That(red, Is.EqualTo(3));
            Assert.That(blue, Is.EqualTo(2));
            Assert.That(bout.PlayerOf(1), Is.GreaterThanOrEqualTo(0), "blue's first man is the one played");
            Assert.That(bout.StandStill, Is.EqualTo(""));
        }

        [Test]
        public void TheSandboxChoices_RoundTripThroughTheRequestsJson_AndRideInTheEntry()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            setup.Mounted = true;
            setup.Still = "crawl:blue";
            GameRequest request = setup.ToRequest();
            Assert.That(request.SandboxJson, Is.EqualTo("{\"mounted\":true,\"still\":\"crawl:blue\"}"));
            GameRequest back = GameRequest.FromJson(request.ToJson());
            Assert.That(back.SandboxJson, Is.EqualTo(request.SandboxJson), "the save keeps it");
            Assert.That(back.ToJson(), Is.EqualTo(request.ToJson()));
            string entry = request.EntryJson();
            Assert.That(entry, Does.EndWith(",\"sandbox\":{\"mounted\":true,\"still\":\"crawl:blue\"}}"));
            Assert.That(GameEntry.Parse(entry).Json(), Is.EqualTo(entry), "the host's entry writes back what it read");
        }

        [Test]
        public void Mounted_PutsEveryoneWhoCanRideOnAHorse_AndLeavesTheRestOnFoot()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            string rider = Rider(setup);
            setup.Set("red", rider, 2);
            setup.Set("blue", "retiarius", 1);
            Assert.That(setup.AnyoneRides, Is.True);
            int riders = 0;
            foreach (string corner in new[] { "red", "blue" })
                foreach (KeyValuePair<string, int> row in setup.Rows(corner)) if (setup.Unit(row.Key).CanRide) riders += row.Value;

            GameBout afoot = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
            setup.Mounted = true;
            GameBout mounted = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
            Assert.That(Riding(mounted), Is.EqualTo(riders), "everyone whose kit rides, and no one else");
            Assert.That(Riding(mounted), Is.GreaterThan(Riding(afoot)));
        }

        [Test]
        public void StandStill_IsTheBoutsStepCommand_AndTheHostPassesItOn()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            foreach (string still in new[] { "red", "blue", "crawl:red", "crawl:blue" })
            {
                setup.Still = still;
                GameBout bout = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
                Assert.That(bout.StandStill, Is.EqualTo(still));
            }
            setup.Still = "";
            Assert.That(GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content).StandStill, Is.EqualTo(""));
        }

        [Test]
        public void ASandboxChoiceTheHostDoesNotKnow_OrOnAnotherMode_IsRefused()
        {
            var entry = GameEntry.Parse("{\"mode\":\"sandbox\",\"red\":[\"murmillo\"],\"blue\":[\"retiarius\"],\"sandbox\":{\"still\":\"green\"}}");
            Assert.That(() => GameEntries.Create(entry, 1, Content), Throws.ArgumentException.With.Message.Contain("still"));
            var versus = GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"murmillo\"],\"blue\":[\"retiarius\"],\"sandbox\":{\"mounted\":true}}");
            Assert.That(() => GameEntries.Create(versus, 1, Content), Throws.ArgumentException.With.Message.Contain("sandbox"));
        }
    }
}
