using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The Deadliest Warrior screens joined (picker, creator, fight), by their view-models as the screen drives them: the default flagships fight in the Colosseum
    /// with both men redressed; Copy opens the creator on the red man; Save puts him in My fighters; and fighting with him carries his own face in the request.
    /// </summary>
    public class VersusWireTests
    {
        private static GameContent Content => SetupFixture.Content;

        private static GameBout Bout(GameRequest request)
        {
            GameRequest again = GameRequest.FromJson(request.ToJson());
            return GameEntries.Create(GameEntry.Parse(again.EntryJson()), again.Seed, Content, null, again.PlayAs);
        }

        private static string LookOf(BoutEntry entry) => entry.Inputs.Outfit?.Kind + "/" + entry.Inputs.Outfit?.Design;

        [Test]
        public void TheDefaultFlagships_FightInTheColosseum_RedressedByTheDice()
        {
            VersusFighters fighters = VersusFighters.Of(Content);
            VersusPicker picker = VersusPicker.Of(fighters);
            var red = new PickerCorner(picker, picker.StartFactions[0]);
            var blue = new PickerCorner(picker, picker.StartFactions[1]);
            Assert.That(picker.StartFactions[0], Is.EqualTo("england"));
            Assert.That(picker.StartFactions[1], Is.EqualTo("japanese"));
            var stage = new VersusStage();
            GameRequest request = stage.Request(fighters, red.Choice, blue.Choice, 1);
            Assert.That(stage.PlaceChosen, Is.False, "the place is automatic");
            Assert.That(request.Place, Is.EqualTo("colosseum"));
            Assert.That(request.FightersJson != null, Is.EqualTo(red.Choice.IsSaved || blue.Choice.IsSaved), "a roster man goes by key (the host redresses him); a faction's look card goes as he is");
            Assert.That(request.FacesJson, Is.Null);

            var looks = new[] { new HashSet<string>(), new HashSet<string>() };
            for (int seed = 1; seed <= 40; seed++)
            {
                GameBout bout = Bout(stage.Request(fighters, red.Choice, blue.Choice, seed));
                Assert.That(bout.Place, Is.EqualTo("colosseum"));
                Assert.That(bout.Setup.Entries.Count, Is.EqualTo(2));
                for (int i = 0; i < 2; i++) looks[i].Add(LookOf(bout.Setup.Entries[i]));
            }
            FighterPick[] picks = { red.Choice, blue.Choice };
            for (int i = 0; i < 2; i++)
                if (picks[i].IsSaved) Assert.That(looks[i].Count, Is.EqualTo(1), "a look card keeps his own kit");
            // the dice are the seed's: the same seed dresses the same
            Assert.That(LookOf(Bout(stage.Request(fighters, red.Choice, blue.Choice, 5)).Setup.Entries[1]), Is.EqualTo(LookOf(Bout(stage.Request(fighters, red.Choice, blue.Choice, 5)).Setup.Entries[1])));
        }

        [Test]
        public void CopyTheRedMan_Save_FightWithHim_HisFaceIsInTheRequest()
        {
            string stored = null;
            VersusFighters fighters = VersusFighters.Of(Content);
            MyFighters mine = fighters.Saves(() => stored, text => stored = text);
            FighterCreator creator = fighters.Creator(mine);
            VersusPicker picker = VersusPicker.Of(fighters);
            var red = new PickerCorner(picker, picker.StartFactions[0]);
            var blue = new PickerCorner(picker, picker.StartFactions[1]);

            // Copy: the creator opens with the red man; the kept face (the KeptFace hook) is put on him, as the panel does on a new man
            creator.Copy(red.Choice);
            var face = new CustomFace { FaceId = "british-m1", Skin = "#c68642", Hair = "#2b1b0e" };
            creator.WearFace(face);
            creator.Name = "Copied Man";
            Assert.That(creator.Name, Is.EqualTo("Copied Man"));

            // Save: he is in My fighters, and the corner takes him
            string name = creator.Save();
            Assert.That(name, Is.Not.Null);
            FighterPick made = mine.Kept(name);
            Assert.That(made, Is.Not.Null, "he is in My fighters");
            red.PickKept(made);
            Assert.That(red.Choice.IsSaved, Is.True);

            // Fight: his face rides in the request, for his own man, and the bout is made with it
            var stage = new VersusStage();
            GameRequest request = stage.Request(fighters, red.Choice, blue.Choice, 3);
            Assert.That(request.FacesJson, Is.Not.Null);
            CustomFace sent = CustomFace.FromJson(FighterCreator.FaceJsonOf(made.Saved));
            Assert.That(sent.FaceId, Is.EqualTo("british-m1"));
            Assert.That(request.FacesJson, Does.Contain("\"red\":["));
            Assert.That(request.FacesJson, Does.Not.Contain("\"blue\""));
            Assert.That(request.FacesJson, Does.Contain("#c68642"));

            GameBout bout = Bout(request);
            Assert.That(bout.Setup.Entries[0].Face, Is.Not.Null, "the made man wears his face");
            Assert.That(bout.Setup.Entries[1].Face, Is.Null, "the other man keeps the casting's");

            // the same fight again (a rematch) keeps it
            Assert.That(request.Rematch(9).FacesJson, Is.EqualTo(request.FacesJson));
        }

        [Test]
        public void ARosterFighter_CarriesNoFace()
        {
            VersusFighters fighters = VersusFighters.Of(Content);
            GameRequest request = fighters.Request(FighterPick.Roster(0), FighterPick.Roster(1), 1);
            Assert.That(request.FacesJson, Is.Null);
        }
    }
}
