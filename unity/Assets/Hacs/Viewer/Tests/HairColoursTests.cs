using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    public class HairColoursTests
    {
        private static readonly Color32 Blond = new Color32(0xc9, 0xa2, 0x5e, 255);

        private static DressValue Text(string s) => new DressValue(DressKind.String) { Text = s };

        private static DressValue Object(string[] keys, DressValue[] items) => new DressValue(DressKind.Object) { Keys = keys, Items = items };

        /// <summary>A recorded man with a blond cast, his outfit <paramref name="kind"/> and faction.</summary>
        private static FighterInfo Man(string name, string kind, string faction = "")
        {
            var cast = new FaceCast { Paint = Blond, Hair = Blond, HairStyle = "queue" };
            var body = new BodyRecord { Face = new FaceRecord { Cast = cast } };
            var dress = new DressInputs { Faction = faction, Inputs = Object(new[] { "outfit" }, new[] { Object(new[] { "kind" }, new[] { Text(kind) }) }) };
            return new FighterInfo { Name = name, Body = body, Dress = dress };
        }

        [Test]
        public void ABlondBannerman_IsDrawnJurchenBlack()
        {
            FighterInfo man = Man("Akdun", "bannerArmour");
            Assert.IsTrue(HairColours.Apply(man));
            FaceCast cast = man.Body.Face.Cast;
            Assert.AreEqual(new Color32(0x12, 0x0d, 0x0a, 255), cast.Paint);
            // (what the scalp, the crowd's painted head and the hair cards draw: the same as the roster's black)
            Assert.AreEqual(HeadRenderer.DrawnHair(new Color32(0x12, 0x0d, 0x0a, 255)), HeadRenderer.DrawnHair(cast.Paint));
        }

        [Test]
        public void Nurhaci_AndTheJurchenFaction_AndTheBayara_AreBlack_AKnightIsNot()
        {
            foreach (FighterInfo man in new[] { Man("Nurhaci", "qingArmour"), Man("Fulu", "lamellar", "Jurchen"), Man("Gaha", "bayara") })
            {
                HairColours.Apply(man);
                Assert.AreEqual(HairColours.Jurchen, man.Body.Face.Cast.Paint, man.Name);
            }
            FighterInfo knight = Man("Noble Knight", "knight", "england");
            Assert.IsFalse(HairColours.Apply(knight));
            Assert.AreEqual(Blond, knight.Body.Face.Cast.Paint);
        }

        [Test]
        public void TheRetiarius_IsDrawnARomanCrop_TheRecordedStyleOfOthersStays()
        {
            FighterInfo retiarius = Man("Retiarius", "subligaculum");
            retiarius.Body.Face.Cast.HairStyle = "pageboy";
            retiarius.Body.Face.Cast.HairLength = "medium";
            Assert.IsTrue(HairColours.Apply(retiarius));
            FaceCast cast = retiarius.Body.Face.Cast;
            Assert.AreEqual("caesar", cast.HairStyle);
            Assert.AreEqual(HairStyles.Of("caesar").Length, cast.HairLength, "the painted scalp's length follows the drawn style");
            Assert.AreEqual(Blond, cast.Paint, "the colour is the recorded one");
            Assert.IsFalse(HairColours.Apply(retiarius), "once");
            FighterInfo knight = Man("Noble Knight", "knight", "england");
            HairColours.Apply(knight);
            Assert.AreEqual("queue", knight.Body.Face.Cast.HairStyle);
        }
    }
}
