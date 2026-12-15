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

        /// <summary>A soldier made on the spot (`look.hairDealt`), blond as cast.js may deal him.</summary>
        private static FighterInfo Dealt(string kind, string faction)
        {
            FighterInfo man = Man("Kenta", kind, faction);
            DressValue yes = new DressValue(DressKind.True);
            man.Dress.Inputs = Object(new[] { "outfit", "look" }, new[] { man.Dress.Inputs.Get("outfit"), Object(new[] { "hairDealt" }, new[] { yes }) });
            return man;
        }

        [Test]
        public void ADealtAshigaru_AChineseAndAMongolSoldier_AreDark_ADealtKnightAndANamedManKeepTheirs()
        {
            foreach (FighterInfo man in new[] { Dealt("ashigaru", "japanese"), Dealt("mingSoldier", "chinese"), Dealt("mongolLancer", "steppe") })
            {
                Assert.IsTrue(HairColours.Apply(man), man.Dress.Kind);
                Color32 paint = man.Body.Face.Cast.Paint;
                Assert.Less(paint.r + paint.g + paint.b, 0x2a + 0x1a + 0x10 + 1, man.Dress.Kind + " drawn dark");
                Assert.AreEqual(paint, man.Body.Face.Cast.Hair);
                Assert.IsFalse(HairColours.Apply(man), "once");
            }
            FighterInfo knight = Dealt("knight", "knights");
            Assert.IsFalse(HairColours.Apply(knight));
            Assert.AreEqual(Blond, knight.Body.Face.Cast.Paint, "a knight's dealt colour stays");
            FighterInfo named = Man("Custom Samurai", "ashigaru", "japanese");
            Assert.IsFalse(HairColours.Apply(named));
            Assert.AreEqual(Blond, named.Body.Face.Cast.Paint, "a man given his look (the builder's) keeps it");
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
