using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The brigandine's shell is cloth over plates, not metal or lacquer (the owner, 12-19: it read as shiny leather): its tile's material is
    /// marked fabric, its rivet heads in the kit's stud colour; the new roles of the Ming kit (studs, the arm guard's sleeve, cords and straps, a
    /// coat's lining) come from the dress, with defaults where it names none.
    /// </summary>
    public class BrigandineClothTests
    {
        private static int Hex(R128Color c) =>
            ((int)System.Math.Round(c.R * 255) << 16) | ((int)System.Math.Round(c.G * 255) << 8) | (int)System.Math.Round(c.B * 255);

        [Test]
        public void TheBrigandineTileIsClothWithItsRivetHeadsInTheStudColour()
        {
            SplitMaterials.Look ming = SplitMaterials.LookOf(SplitRole.Tile, "brigandine", false, false);
            Assert.IsTrue(ming.Fabric);
            Assert.AreEqual("stud", ming.CordA);
            Assert.IsTrue(SplitMaterials.LookOf(SplitRole.Tile, "euroBrigandine", false, false).Fabric);
            Assert.IsFalse(SplitMaterials.LookOf(SplitRole.Tile, "plate", false, false).Fabric);
            Assert.IsFalse(SplitMaterials.LookOf(SplitRole.Tile, "bifu", false, false).Fabric);
        }

        /// <summary>
        /// Every tile drawn in code (src/drawntiles.js: the corset's satin, lace, paisley, velvet, rope) has its three maps baked
        /// (gen-armourtex.mjs): without them a part cut in one wore polished steel, the Regency waistcoat's brocade a mirror.
        /// </summary>
        [Test]
        public void EveryDrawnTile_HasItsMapsBaked()
        {
            foreach (string tile in new[] { "corsetSatin", "lace", "paisley", "velvet", "rope" })
                foreach (string map in new[] { "albedo", "normal", "orm" })
                    Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Armour/tile-" + tile + "-" + map), tile + " " + map);
        }

        [Test]
        public void TheKitsNewRolesComeFromTheDress()
        {
            var skin = new R128Color(0xc89a7a);
            DressValue plain = PaintJson.Parse("{\"top\":{\"color\":\"#530c0e\"},\"bottom\":{},\"armor\":{\"color\":\"#a7adb6\",\"lace\":\"#3a2016\",\"cloth2\":\"#300708\"},\"feet\":{},\"look\":{}}");
            RolePalette p = PaintRoles.RoleColors(plain, 0, skin);
            Assert.AreEqual(0xa7adb6, Hex(p.Get("stud")), "the studs default to the kit's steel");
            Assert.AreEqual(0x530c0e, Hex(p.Get("sleeve")), "the guard's sleeve defaults to the top's");
            Assert.AreEqual(0x3a2016, Hex(p.Get("cords")), "its cords default to the lace");
            Assert.AreEqual(0x300708, Hex(p.Get("lining")), "a lining defaults to the binding");
            DressValue own = PaintJson.Parse("{\"top\":{},\"bottom\":{},\"armor\":{\"stud\":\"#c9a24a\",\"sleeve\":\"#6f8f5a\",\"cords\":\"#b3161b\",\"strap\":\"#8a1f1a\",\"lining\":\"#3f7fb5\"},\"feet\":{},\"look\":{}}");
            RolePalette q = PaintRoles.RoleColors(own, 0, skin);
            Assert.AreEqual(0xc9a24a, Hex(q.Get("stud")));
            Assert.AreEqual(0x6f8f5a, Hex(q.Get("sleeve")));
            Assert.AreEqual(0xb3161b, Hex(q.Get("cords")));
            Assert.AreEqual(0x8a1f1a, Hex(q.Get("strap")));
            Assert.AreEqual(0x3f7fb5, Hex(q.Get("lining")));
        }
    }
}
