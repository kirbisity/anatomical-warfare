using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// What the face screen hands on, as the screen builds it (FaceScreen.Use): a sculpt's face keeps the sculpt in its record, the creator keeps it with the man, the
    /// face id follows the sex and the ancestry, and the editor's steps (slider, preset, paste) leave a face the record can carry.
    /// </summary>
    public class FaceScreenHandoffTests
    {
        [Test]
        public void ASculptFace_HandedToTheCreator_IsKeptWithHim()
        {
            VersusFighters fighters = VersusFighters.Of(SetupFixture.Content);
            FighterCreator creator = fighters.Creator(fighters.Saves(() => null, text => { }));
            creator.Start(7);
            FaceSculpt sculpt = FaceEditor.WithSlider(FaceSculpt.Default("eastAsian", "female"), "eyeSize", 200);
            Assert.That(sculpt.Get("eyeSize"), Is.EqualTo(200));
            creator.SetFace(CustomFace.FromSculpt(sculpt));
            CustomFace back = creator.Face;
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Sculpt, Is.Not.Null);
            Assert.That(back.Sculpt.ToJson(), Is.EqualTo(sculpt.ToJson()));
            Assert.That(FaceBaseTable.SexOfFace(back.FaceId), Is.EqualTo("female"));
        }

        [Test]
        public void TheFaceId_FollowsThePhotoWhereItsSexMatches_AndThePresetWhereNot()
        {
            FaceSculpt man = FaceSculpt.Default("northEuropean", "male");
            string photo = FaceBaseTable.PickOf("british", false);
            FaceSculpt wearing = man.WithPhoto(photo);
            Assert.That(CustomFace.FromSculpt(wearing).FaceId, Is.EqualTo(photo));
            // the sex changed: the preset's own face replaces the photo, and the id is a woman's
            FaceSculpt woman = wearing.WithPreset(wearing.Preset, "female");
            Assert.That(woman.Photo, Is.Null);
            Assert.That(FaceBaseTable.SexOfFace(CustomFace.FromSculpt(woman).FaceId), Is.EqualTo("female"));
        }

        [Test]
        public void ANewRandomFace_KeepsTheMakeup_AndTheHairRidesBesideIt()
        {
            FaceSculpt sculpt = FaceEditor.WithMakeupLook(FaceSculpt.Default(), "smokeyEye");
            double draw = 0.37;
            FaceSculpt next = FaceEditor.KeepMakeup(FaceSculpt.Random(() => draw = (draw * 7.13) % 1.0), sculpt);
            Assert.That(next.Makeup.Look, Is.EqualTo("smokeyEye"));
            // (the screen copies the hair and style of the old face onto the new one)
            CustomFace made = CustomFace.FromSculpt(next);
            made.Hair = "#2b1b0e";
            made.HairStyle = "long";
            CustomFace read = CustomFace.FromJson(made.ToJson());
            Assert.That(read.Hair, Is.EqualTo("#2b1b0e"));
            Assert.That(read.HairStyle, Is.EqualTo("long"));
            Assert.That(read.Sculpt.Makeup.Look, Is.EqualTo("smokeyEye"));
        }

        [Test]
        public void APastedFace_IsReadAsAFace_AndARefusalIsAWordTheTableHas()
        {
            FaceSculpt sculpt = FaceEditor.WithSlider(FaceSculpt.Default("westAfrican", "male"), "eyeSize", 40);
            FaceParse good = FaceEditor.ParseText(sculpt.ToJson());
            Assert.That(good.Ok, Is.True);
            Assert.That(good.Face.ToJson(), Is.EqualTo(sculpt.ToJson()));
            foreach (string bad in new[] { "", "   ", "not json", "{\"a\":1}" })
            {
                FaceParse refused = FaceEditor.ParseText(bad);
                Assert.That(refused.Ok, Is.False, bad);
                Assert.That(new[] { "empty", "tooLarge", "notJson", "notFace" }, Does.Contain(refused.Error), bad);
            }
        }
    }
}
