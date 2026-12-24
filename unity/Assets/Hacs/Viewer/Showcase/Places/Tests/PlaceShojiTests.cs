using Hacs.Viewer.Showcase.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>
    /// The lit paper screens' material (round 9) is a saved asset under Resources with _EMISSION on, so a player build holds it and keeps the Lit shader's emission
    /// variant (a material made at run time would not), and no stripping of the iPhone build drops that keyword.
    /// </summary>
    public class PlaceShojiTests
    {
        [Test]
        public void TheShojiMaterialIsASavedLitAssetWithEmissionUnderResources()
        {
            Material m = Resources.Load<Material>(PlaceKit.ShojiResource);
            Assert.IsNotNull(m, "Places/Resources/" + PlaceKit.ShojiResource + ".mat (PlaceLookBuilder.BuildShoji)");
            StringAssert.Contains("/Resources/", AssetDatabase.GetAssetPath(m));
            Assert.AreEqual("Universal Render Pipeline/Lit", m.shader.name);
            Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), "_EMISSION on");
            Assert.IsTrue(m.enableInstancing, "instanced, as the kit draws it");
            Color e = m.GetColor("_EmissionColor"), want = PlaceKit.ShojiColour * PlaceKit.ShojiGlow;
            Assert.AreEqual(want.r, e.r, 1e-3, "emission red");
            Assert.AreEqual(want.g, e.g, 1e-3, "emission green");
            Assert.AreEqual(want.b, e.b, 1e-3, "emission blue");
            Assert.Greater(e.r, e.g * 2f, "amber: red well over green");
        }

        [Test]
        public void TheIphoneStrippingKeepsTheEmissionVariant()
        {
            Assert.IsFalse(IosShaderStrip.Strips(new[] { "_EMISSION" }));
        }

        [Test]
        public void TheKitDrawsTheSavedShojiMaterial()
        {
            // (the screens' lattice (live10, on by default) draws a copy of the saved material with the grid laid in it: the saved one itself is drawn with it off)
            bool lattice = PlaceKit.ShojiLattice;
            try
            {
                PlaceKit.ShojiLattice = false;
                using var kit = new PlaceKit();
                Assert.AreSame(Resources.Load<Material>(PlaceKit.ShojiResource), kit.MaterialOf("shoji", null));
            }
            finally { PlaceKit.ShojiLattice = lattice; }
        }
    }
}
