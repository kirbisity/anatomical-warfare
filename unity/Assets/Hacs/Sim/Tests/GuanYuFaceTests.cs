using Hacs.Game.Frames;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>K-ERA 1 (mac-units-looks.md B#3, mac-faces.md): Guan Yu has a photo face like any Han man, and his own face colour is carried beside it.</summary>
    public class GuanYuFaceTests
    {
        [Test]
        public void GuanYuIsCastAPhotoFaceLikeAnyHanMan_AndHisFaceColourIsCarried()
        {
            var world = EraWorlds.Riders();
            var data = EraWorlds.HostData.Value;
            HrplFaceRecord[] records = HrplFaceRecords.Records(data.T, world, data.Faces, new HrplCrowdKeys(data.T));
            int guan = EraWorlds.IndexOf(world, "guanYu");
            Assert.That(records[guan].Cast, Is.Not.Null, "Guan Yu has a photo cast (the page's `look.faceColor ? null` is not kept)");
            Assert.That(records[guan].Cast.Set, Is.EqualTo("chinese"), "a Han man's face");
            Assert.That(records[guan].FacialHair, Is.EqualTo("longBeard"), "the long beard his look names");
            Assert.That(records[guan].FaceColor, Is.EqualTo(0xffb06c48), "look.faceColor, opaque");
            int han = EraWorlds.IndexOf(world, "hanCavalry");
            Assert.That(records[han].Cast, Is.Not.Null);
            Assert.That(records[han].FaceColor, Is.EqualTo(0), "no face colour: no tint");
            Assert.That(records[EraWorlds.IndexOf(world, "knight")].FaceColor, Is.EqualTo(0));
        }
    }
}
