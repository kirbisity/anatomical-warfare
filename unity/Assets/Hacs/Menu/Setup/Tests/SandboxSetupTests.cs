using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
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

        // A setup with both sides emptied (the content's opening men taken off), for a test that names its own men.
        private static SandboxSetup Emptied()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            foreach (string corner in new[] { "red", "blue" })
                foreach (KeyValuePair<string, int> row in new List<KeyValuePair<string, int>>(setup.Rows(corner))) setup.Set(corner, row.Key, 0);
            return setup;
        }

        private static int Riding(GameBout bout)
        {
            int riding = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Mount != null) riding++;
            return riding;
        }

        // ---- the view-model -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheSandbox_OffersTheRostersWarriors_AndOpensOnTheContentsDefault()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            Assert.That(setup.Units.Count, Is.EqualTo(Content.Roster.Warriors.Count));
            for (int i = 0; i < setup.Units.Count; i++)
            {
                Assert.That(setup.Units[i].Key, Is.EqualTo(Content.Roster.Warriors[i].Key));
                Assert.That(setup.Units[i].CanRide, Is.EqualTo(Content.CanRide(setup.Units[i].Key)), setup.Units[i].Key);
            }
            Assert.That(setup.Ready, Is.True);
        }

        // The default is the content's (tables/sandbox.json), read: its men, place, sizes, Mounted, Stand still and side played, none held in code.
        [Test]
        public void TheDefaultSandbox_IsTheContentsDefault_MenPlaceAndSizesReadFromData()
        {
            SandboxDefaults open = Content.Sandbox;
            SandboxSetup setup = SandboxSetup.Of(Content);
            Assert.That(setup.Place, Is.EqualTo(open.Place));
            Assert.That(setup.Mounted, Is.EqualTo(open.Mounted));
            Assert.That(setup.Still, Is.EqualTo(open.Still));
            Assert.That(setup.PlayAs, Is.EqualTo(open.PlayAs));
            Assert.That(setup.MaxPerSide, Is.EqualTo(open.MaxPerSide));
            Assert.That(setup.Places, Is.EqualTo(open.Places));
            Assert.That(setup.Rows("red"), Is.EqualTo(open.Red));
            Assert.That(setup.Rows("blue"), Is.EqualTo(open.Blue));
            Assert.That(setup.IsDefault, Is.True);
            // And that data is the file's own: gladiators in the Colosseum, a side the web's size (its 1 to 50 select) at most, hospitallerFort offered.
            DataNode table = Data.Parse(DataFolder.Content().Read("tables/sandbox.json"), "sandbox.json")["tables"]["SANDBOX"];
            Assert.That(open.Place, Is.EqualTo(table["default"]["place"].Text()));
            Assert.That(open.Red[0].Key, Is.EqualTo(table["default"]["red"][0]["unit"].Text()));
            Assert.That(open.Red[0].Value, Is.EqualTo(table["default"]["red"][0]["count"].Int()));
            Assert.That(open.MaxPerSide, Is.EqualTo(table["caps"]["side"].Int()));
            Assert.That(open.Places, Does.Contain("hospitallerFort"));
            Assert.That(open.Places.Count, Is.EqualTo(table["places"].Count + 1), "the file's, and inside Pyongyang");
        }

        [Test]
        public void TheDefaultSandbox_StartsAsItIs_NoFieldToFill_AndMakesTheContentsBout()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            GameRequest request = setup.ToRequest(seed: 3);
            Assert.That(request.Place, Is.EqualTo(Content.Sandbox.Place));
            int red = 0, blue = 0;
            foreach (KeyValuePair<string, int> row in Content.Sandbox.Red) red += row.Value;
            foreach (KeyValuePair<string, int> row in Content.Sandbox.Blue) blue += row.Value;
            Assert.That(request.Red.Count, Is.EqualTo(red));
            Assert.That(request.Blue.Count, Is.EqualTo(blue));
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            Assert.That(bout.Place, Is.EqualTo(Content.Sandbox.Place));
            Assert.That(bout.World.Fighters.Count, Is.EqualTo(red + blue));
            int redMen = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == "red") redMen++;
            Assert.That(redMen, Is.EqualTo(red));
        }

        [Test]
        public void Reset_ReturnsToTheDefault_AfterEdits()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            setup.Set("red", setup.Units[0].Key, 3);
            setup.Place = setup.Places[0] == setup.Place ? setup.Places[1] : setup.Places[0];
            setup.Mounted = !setup.Mounted;
            Assert.That(setup.IsDefault, Is.False);
            setup.Reset();
            Assert.That(setup.IsDefault, Is.True);
        }

        [Test]
        public void ASide_MayHoldTheContentsCap_AndNoMore()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            string key = setup.Units[0].Key;
            foreach (KeyValuePair<string, int> row in new List<KeyValuePair<string, int>>(setup.Rows("red"))) setup.Set("red", row.Key, 0);
            Assert.That(setup.Set("red", key, setup.MaxPerSide + 40), Is.EqualTo(setup.MaxPerSide));
            Assert.That(setup.MaxPerSide, Is.GreaterThan(20), "the old first-screen cap of 20 is lifted");
            GameBout bout = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
            int red = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == "red") red++;
            Assert.That(red, Is.EqualTo(setup.MaxPerSide));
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
            setup.Set("red", a, setup.MaxPerSide + 5);
            Assert.That(setup.Total("red"), Is.LessThanOrEqualTo(setup.MaxPerSide));
            int room = setup.MaxPerSide - (setup.Total("red") - setup.Count("red", b));
            Assert.That(setup.Set("red", b, 99), Is.EqualTo(room), "the second unit gets what room is left");
            Assert.That(setup.Total("red"), Is.EqualTo(setup.MaxPerSide));
            Assert.That(() => setup.Set("red", "no-such-man", 1), Throws.ArgumentException);
            Assert.That(() => setup.Total("green"), Throws.ArgumentException);
        }

        [Test]
        public void ASideWithNoMen_IsNotReady_AndCannotMakeARequest()
        {
            SandboxSetup setup = SandboxSetup.Of(Content);
            foreach (KeyValuePair<string, int> row in new List<KeyValuePair<string, int>>(setup.Rows("blue"))) setup.Set("blue", row.Key, 0);
            Assert.That(setup.Ready, Is.False);
            Assert.That(() => setup.ToRequest(), Throws.InvalidOperationException);
        }

        [Test]
        public void EveryPlaceTheSandboxOffers_MakesABout()
        {
            foreach (string place in SandboxSetup.Of(Content).Places)
            {
                SandboxSetup setup = SandboxSetup.Of(Content);
                setup.Place = place;
                GameBout bout = GameEntries.Create(GameEntry.Parse(setup.ToRequest().EntryJson()), 1, Content);
                Assert.That(bout.Place, Is.EqualTo(place));
                Assert.That(bout.World.Fighters.Count, Is.EqualTo(setup.Total("red") + setup.Total("blue")), place);
            }
        }

        // ---- fighters made or kept (S2) -------------------------------------------------------------------------------------------------------

        private static FighterPick KeptRosterMan(int index, string title)
        {
            SavedFighter fighter = VersusFighters.Of(Content).Saved(index);
            fighter.Title = title;
            return FighterPick.Kept(fighter);
        }

        [Test]
        public void AFighterKept_JoinsASide_CountsTowardItsMen_AndRidesTheRequestAsInputs()
        {
            SandboxSetup setup = Emptied();
            setup.Set("red", "murmillo", 2);
            Assert.That(setup.AddFighter("red", KeptRosterMan(1, "My man")), Is.EqualTo(1));
            Assert.That(setup.AddFighter("red", KeptRosterMan(1, "My man")), Is.EqualTo(2));
            setup.Set("blue", "retiarius", 1);
            Assert.That(setup.Total("red"), Is.EqualTo(4));
            Assert.That(setup.FighterRows("red"), Is.EqualTo(new[] { new KeyValuePair<string, int>("My man", 2) }));
            Assert.That(setup.IsDefault, Is.False);

            GameRequest request = setup.ToRequest(seed: 4);
            Assert.That(request.Red, Is.Empty, "a side with a man of its own goes as inputs, every man");
            Assert.That(request.Blue, Is.EqualTo(new[] { "retiarius" }), "the other side stays by keys");
            Assert.That(request.FightersJson, Does.Contain("\"red\":["));
            GameBout bout = GameEntries.Create(GameEntry.Parse(request.EntryJson()), request.Seed, Content, null, request.PlayAs);
            int red = 0, blue = 0;
            foreach (Fighter f in bout.World.Fighters) if (f.Corner == "red") red++; else blue++;
            Assert.That(red, Is.EqualTo(4));
            Assert.That(blue, Is.EqualTo(1));
        }

        [Test]
        public void AKeptFighter_CanFightAlone_ChangeCount_BeDropped_AndResetClearsHim()
        {
            SandboxSetup setup = Emptied();
            Assert.That(setup.AddFighter("red", KeptRosterMan(0, "Solo")), Is.EqualTo(1));
            setup.Set("blue", "retiarius", 1);
            Assert.That(setup.Ready, Is.True);
            Assert.That(setup.ChangeFighter("red", "Solo", 5), Is.EqualTo(6));
            Assert.That(setup.ChangeFighter("red", "Solo", -9), Is.EqualTo(0));
            Assert.That(setup.FighterRows("red"), Is.Empty);
            Assert.That(setup.Ready, Is.False);
            setup.AddFighter("blue", KeptRosterMan(0, "Solo"));
            setup.Reset();
            Assert.That(setup.FighterRows("blue"), Is.Empty);
            Assert.That(setup.IsDefault, Is.True);
        }

        [Test]
        public void ARosterPick_IsNotAKeptFighter_AndASideStopsAtItsCap()
        {
            SandboxSetup setup = Emptied();
            Assert.That(setup.AddFighter("red", FighterPick.Roster(0)), Is.EqualTo(0));
            Assert.That(setup.AddFighter("red", null), Is.EqualTo(0));
            setup.AddFighter("red", KeptRosterMan(0, "Many"));
            Assert.That(setup.ChangeFighter("red", "Many", setup.MaxPerSide + 50), Is.EqualTo(setup.MaxPerSide));
            Assert.That(setup.Set("red", setup.Units[0].Key, 5), Is.EqualTo(0), "no room is left for the roster's men");
        }

        // ---- the request, the entry, the bout -------------------------------------------------------------------------------------------------

        [Test]
        public void TheRequest_CarriesTheMenTheirCounts_ThePlace_AndTheSidePlayed()
        {
            SandboxSetup setup = Emptied();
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
            SandboxSetup setup = Emptied();
            setup.Set("red", "murmillo", 1);
            setup.Set("blue", "retiarius", 1);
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
            SandboxSetup setup = Emptied();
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
