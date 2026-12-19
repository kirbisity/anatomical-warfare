using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>The o-yoroi's rigid pieces (box, sode, kusazuri) and the side's badge are built on the chest and pelvis bones, wound outward, standing off the body.</summary>
    public class OyoroiKitTests
    {
        private static BodyRecord Body()
        {
            var body = new BodyRecord { HeightM = 1.8 };
            body.Lengths[BodyRecord.Trunk] = 0.5;
            body.Segments[BodyRecord.TrunkSegment * 4] = 0.16;
            return body;
        }

        private static readonly string Armor = "{\"kind\":\"oyoroi\",\"color\":\"#16141a\",\"lace\":\"#c0281e\",\"gold\":\"#d6a743\",\"leather\":\"#5a4430\",\"stencil\":\"#d8c08a\"}";

        [Test]
        public void TheGreatArmourIsRigidPiecesOnTheChestAndPelvisStandingOffTheBody()
        {
            DressValue armor = PaintJson.Parse(Armor);
            Assert.IsTrue(OyoroiKit.Is(armor));
            Assert.IsFalse(OyoroiKit.Is(PaintJson.Parse("{\"kind\":\"plate\"}")));
            List<RobotShell.Piece> pieces = OyoroiKit.Build(Body(), armor);
            Assert.AreEqual(2, pieces.Count);
            Assert.AreEqual(Rig.Chest, pieces[0].Bone);
            Assert.AreEqual(Rig.Pelvis, pieces[1].Bone);
            foreach (RobotShell.Piece piece in pieces)
            {
                Assert.Greater(piece.Parts.VertexCount, 1000, piece.Name);
                Assert.AreEqual(0, piece.Parts.Inverted(), piece.Name + ": triangles wound against their normals");
            }
            // the sode hang beyond the box's width on both sides, the kusazuri beyond the trunk's radius
            Bounds chest = pieces[0].Parts.BoundsJs(), skirt = pieces[1].Parts.BoundsJs();
            Assert.Greater(chest.max.z, 0.16f * 1.12f + 0.05f);
            Assert.Less(chest.min.z, -(0.16f * 1.12f + 0.05f));
            Assert.Greater(skirt.size.x, 0.16f * 2 * 1.3f);
            Assert.Less(skirt.min.y, 0, "the skirt hangs below the do's hem");
        }

        [Test]
        public void ASidesBadgeIsDrawnBeforeAndBehindHim()
        {
            DressValue badge = PaintJson.Parse("{\"field\":\"#e6e1d4\",\"mark\":\"cross\",\"color\":\"#b3161b\"}");
            List<RobotShell.Piece> pieces = SignsKit.Build(Body(), badge, DressValue.Null);
            Assert.AreEqual(1, pieces.Count);
            Assert.AreEqual(0, pieces[0].Parts.Inverted());
            Bounds b = pieces[0].Parts.BoundsJs();
            Assert.Greater(b.max.x, 0.1f);
            Assert.Less(b.min.x, -0.1f);
            Assert.IsFalse(SignsKit.Has(DressValue.Null, DressValue.Null));
        }
    }
}
