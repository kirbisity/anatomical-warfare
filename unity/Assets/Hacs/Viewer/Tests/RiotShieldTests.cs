using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>Fable review 1, B #4: the riot shield's board is drawn clear (a mesh of its own), the band black with POLICE in white on it.</summary>
    public class RiotShieldTests
    {
        [Test]
        public void TheBoardIsApartAndTheBandSaysPolice()
        {
            WeaponMeshFile file = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Weapons", "weaponmeshes.bytes")));
            int at = file.IndexOf(RiotShield.Key, 1);
            Assert.GreaterOrEqual(at, 0, "the baked riot shield");
            WeaponMeshFile.Entry baked = file.Entries[at];
            WeaponMeshFile.Entry glass = RiotShield.Glass(baked), opaque = WeaponMeshes.Drawn(baked);
            Assert.NotNull(glass, "the clear board");
            Assert.Greater(glass.Indices.Length, 0);
            int band = 0, letters = 0;
            for (int v = 0; v < opaque.Vertices; v++)
            {
                Color32 c = new Color32(opaque.Rgba[v * 4], opaque.Rgba[v * 4 + 1], opaque.Rgba[v * 4 + 2], 0);
                Assert.IsFalse(c.r == RiotShield.Board.r && c.g == RiotShield.Board.g && c.b == RiotShield.Board.b, "no board left in the opaque mesh");
                Assert.IsFalse(c.r == RiotShield.BakedBand.r && c.g == RiotShield.BakedBand.g, "no tan band");
                if (c.r == RiotShield.Band.r && c.g == RiotShield.Band.g) band++;
                if (c.r == RiotShield.Letter.r && c.g == RiotShield.Letter.g) letters++;
            }
            Assert.Greater(band, 50, "the black band");
            // P O L I C E in a 5 x 7 face: 88 blocks of 4 corners
            Assert.AreEqual(88 * 4, letters, "the letters");
            for (int i = 0; i < opaque.Indices.Length; i++) Assert.Less(opaque.Indices[i], opaque.Vertices);
            for (int i = 0; i < glass.Indices.Length; i++) Assert.Less(glass.Indices[i], glass.Vertices);
        }
    }
}
