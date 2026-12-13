using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// The player's own face (the face customiser's record and store), and its way into a fight: the request carries it, the entry reads it, and the man played
    /// wears it as his look's faceCustom (and the look keys beside it) while no one else does.
    /// </summary>
    public class CustomFaceTests
    {
        private static GameContent Content => SetupFixture.Content;

        private sealed class Memory
        {
            public string Text;
            public CustomFaceStore Store => new CustomFaceStore(() => Text, t => Text = t);
        }

        [Test]
        public void ANewPlayerHasTheDefaultFace_NotWorn()
        {
            var memory = new Memory();
            CustomFace face = memory.Store.Load();
            Assert.That(face.FaceId, Is.EqualTo(CustomFace.DefaultFaceId));
            Assert.That(memory.Store.Worn, Is.False);
            Assert.That(memory.Store.FaceForFight(), Is.Null);
        }

        [Test]
        public void AFaceIsKeptAndReadBack_EveryFieldAndWhetherItIsWorn()
        {
            var memory = new Memory();
            var face = new CustomFace { FaceId = "chinese-m2", Skin = "#8d5524", Hair = "#120d0a", EyeColor = "green", FacialHair = "beard", HairStyle = "topknot" };
            face.Set("width", 0.5);
            face.Set("eyeRow", -0.25);
            face.Set("wrinkles", 0.75);
            Assert.That(memory.Store.Keep(face, true), Is.True);
            CustomFace read = memory.Store.Load();
            Assert.That(read.ToJson(), Is.EqualTo(face.ToJson()));
            Assert.That(read.Width, Is.EqualTo(0.5));
            Assert.That(read.EyeRow, Is.EqualTo(-0.25));
            Assert.That(read.Wrinkles, Is.EqualTo(0.75));
            Assert.That(read.HairStyle, Is.EqualTo("topknot"));
            Assert.That(memory.Store.Worn, Is.True);
            Assert.That(memory.Store.FaceForFight(), Is.EqualTo(face.ToJson()));
            memory.Store.Wear(false);
            Assert.That(memory.Store.FaceForFight(), Is.Null, "kept, but not worn");
            Assert.That(memory.Store.Load().FaceId, Is.EqualTo("chinese-m2"));
        }

        [Test]
        public void ASliderIsHeldToItsRange_AndAnUnknownChoiceIsTheFacesOwn()
        {
            var face = new CustomFace();
            face.Set("width", 9);
            face.Set("stubble", -3);
            Assert.That(face.Width, Is.EqualTo(1));
            Assert.That(face.Stubble, Is.EqualTo(0));
            Assert.That(() => face.Set("nope", 1), Throws.ArgumentException);
            CustomFace read = CustomFace.FromJson("{\"faceId\":\"german-m1\",\"skin\":\"red\",\"eyeColor\":\"purple\",\"hairStyle\":\"nope\",\"width\":4}");
            Assert.That(read.Skin, Is.EqualTo(""));
            Assert.That(read.EyeColor, Is.EqualTo(""));
            Assert.That(read.HairStyle, Is.EqualTo(""));
            Assert.That(read.Width, Is.EqualTo(1));
        }

        [Test]
        public void AnUnreadableStoreIsTheDefaultFace()
        {
            foreach (string text in new[] { "", "   ", "not json", "[1,2]", "{\"worn\":true,\"face\":3}" })
            {
                var memory = new Memory { Text = text };
                Assert.That(memory.Store.Load().FaceId, Is.EqualTo(CustomFace.DefaultFaceId), text);
            }
            var broken = new CustomFaceStore(() => throw new System.InvalidOperationException(), t => throw new System.InvalidOperationException());
            Assert.That(broken.Load().FaceId, Is.EqualTo(CustomFace.DefaultFaceId));
            Assert.That(broken.Keep(new CustomFace(), true), Is.False, "a store that will not keep says so");
        }

        [Test]
        public void ARandomFaceIsTheSameFromTheSameSeed_AndStaysInRange()
        {
            var ids = new List<string> { "british-m1", "chinese-m2", "german-w1" };
            Assert.That(CustomFace.Made(5, ids).ToJson(), Is.EqualTo(CustomFace.Made(5, ids).ToJson()));
            Assert.That(ids, Does.Contain(CustomFace.Made(5, ids).FaceId));
            for (int seed = 0; seed < 50; seed++)
            {
                CustomFace face = CustomFace.Made(seed, ids);
                foreach (FaceSlider slider in CustomFace.Sliders)
                    Assert.That(face.Get(slider.Key), Is.InRange(slider.Min, slider.Max));
                Assert.That(CustomFace.FromJson(face.ToJson()).ToJson(), Is.EqualTo(face.ToJson()), "it reads back");
            }
            Assert.That(CustomFace.Made(1, null).FaceId, Is.EqualTo(CustomFace.DefaultFaceId));
        }

        // ---- the way into a fight ----

        private const string Mine = "{\"faceId\":\"chinese-m2\",\"skin\":\"#8d5524\",\"hair\":\"#120d0a\",\"eyeColor\":\"green\",\"facialHair\":\"beard\",\"hairStyle\":\"topknot\",\"width\":0.5}";

        private static GameRequest Versus(string faceJson, int playAs)
        {
            GameRequest request = GameRequest.Versus("plate", "tosei", "colosseum", playAs: playAs);
            request.FaceJson = faceJson;
            return request;
        }

        private static BoutEntry Entry(GameBout bout, string corner, int index)
        {
            foreach (BoutEntry entry in bout.Setup.Entries)
                if (entry.Corner == corner && index-- == 0) return entry;
            return null;
        }

        private static bool Wears(GameBout bout, string corner, int index) => Entry(bout, corner, index).Inputs.Look.Has("faceCustom");

        [Test]
        public void TheRequestCarriesTheFace_ToTheEntry_AndBackThroughASave()
        {
            GameRequest request = Versus(Mine, 0);
            Assert.That(request.EntryJson(), Does.Contain("\"face\":" + Mine));
            GameEntry entry = GameEntry.Parse(request.EntryJson());
            Assert.That(entry.Face, Is.Not.Null);
            Assert.That(entry.Face["faceId"].Text(), Is.EqualTo("chinese-m2"));
            Assert.That(GameEntry.Parse(entry.Json()).Face["skin"].Text(), Is.EqualTo("#8d5524"));
            Assert.That(GameRequest.FromJson(request.ToJson()).FaceJson, Does.Contain("chinese-m2"));
            Assert.That(Versus(null, 0).EntryJson(), Does.Not.Contain("face"), "no face, no key: every request as it was");
            Assert.That(() => Versus("[1]", 0).EntryJson(), Throws.Exception);
        }

        [Test]
        public void TheManPlayedWearsTheFace_AndTheOtherDoesNot()
        {
            GameBout red = GameEntries.Create(GameEntry.Parse(Versus(Mine, 0).EntryJson()), 1, Content, null, 0);
            var me = Entry(red, "red", 0).Inputs;
            Assert.That(me.Look.Has("faceCustom"), Is.True);
            Assert.That(me.Look.HairColor, Is.EqualTo("#120d0a"));
            Assert.That(me.Look.EyeColor, Is.EqualTo("green"));
            Assert.That(me.Look.FacialHair, Is.EqualTo("beard"));
            Assert.That(me.Look.HairStyle, Is.EqualTo("topknot"));
            Assert.That(Wears(red, "blue", 0), Is.False);
            GameBout blue = GameEntries.Create(GameEntry.Parse(Versus(Mine, 1).EntryJson()), 1, Content, null, 1);
            Assert.That(Wears(blue, "blue", 0), Is.True, "he plays blue: he wears it there");
            Assert.That(Wears(blue, "red", 0), Is.False);
        }

        [Test]
        public void TheFaceChangesNothingButTheLook_TheBoutIsTheSameBout()
        {
            GameBout plain = GameEntries.Create(GameEntry.Parse(Versus(null, 0).EntryJson()), 4, Content, null, 0);
            GameBout worn = GameEntries.Create(GameEntry.Parse(Versus(Mine, 0).EntryJson()), 4, Content, null, 0);
            Assert.That(worn.World.Fighters.Count, Is.EqualTo(plain.World.Fighters.Count));
            for (int i = 0; i < plain.World.Fighters.Count; i++)
            {
                Assert.That(worn.World.Fighters[i].Id, Is.EqualTo(plain.World.Fighters[i].Id));
                Assert.That(worn.World.Fighters[i].Corner, Is.EqualTo(plain.World.Fighters[i].Corner));
            }
            Assert.That(Entry(worn, "red", 0).Inputs.Name, Is.EqualTo(Entry(plain, "red", 0).Inputs.Name));
            Assert.That(Wears(plain, "red", 0), Is.False, "the roster's own man is not changed");
        }

        [Test]
        public void TheFaceIsWornInTheSandbox_AndByABattleCardsGeneral()
        {
            GameRequest sandbox = GameRequest.Sandbox(new[] { "murmillo" }, new[] { "retiarius" }, "colosseum", playAs: 0);
            sandbox.FaceJson = Mine;
            GameBout bout = GameEntries.Create(GameEntry.Parse(sandbox.EntryJson()), 1, Content, null, 0);
            Assert.That(Wears(bout, "red", 0), Is.True);
            Assert.That(Wears(bout, "blue", 0), Is.False);

            string card = "agincourt";
            GameRequest battle = GameRequest.Battle(card, 3, 0);
            battle.FaceJson = Mine;
            GameBout fight = GameEntries.Create(GameEntry.Parse(battle.EntryJson()), 3, Content, null, 0);
            int worn = 0;
            foreach (BoutEntry entry in fight.Setup.Entries) if (entry.Inputs.Look != null && entry.Inputs.Look.Has("faceCustom")) worn++;
            Assert.That(worn, Is.EqualTo(1), "one man: the general played");
            Assert.That(Wears(fight, fight.Setup.General.Corner, (int)fight.Setup.General.Index), Is.True);
        }

        [Test]
        public void AFaceWithNoFaceIsRefused()
        {
            GameRequest request = Versus("{\"skin\":\"#ffffff\"}", 0);
            Assert.That(() => GameEntries.Create(GameEntry.Parse(request.EntryJson()), 1, Content, null, 0), Throws.ArgumentException.With.Message.Contain("faceId"));
        }
    }
}
