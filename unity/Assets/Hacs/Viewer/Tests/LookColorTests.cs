using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (D61) Every look colour is sRGB and reaches the shader linear, through <see cref="LookColor"/>. Pins the helper, Unity's own conversion of
    /// SetColor (so a colour set that way is not converted twice), and a few of the call sites: the kit's vertex colours, a weapon's, a machine's. The
    /// silverback's skin vector and the ape's coat tint are pinned in <see cref="MachineTests"/> (they need the primates' record).
    /// </summary>
    public class LookColorTests
    {
        private static float Lin(int level) => Mathf.GammaToLinearSpace(level / 255f);

        [Test]
        public void TheProjectDrawsInLinear()
        {
            Assert.AreEqual(ColorSpace.Linear, QualitySettings.activeColorSpace, "LookColor assumes a linear project");
        }

        [Test]
        public void AHexBecomesItsLinearValue_AlphaKept()
        {
            // (the silverback's #1f1e22: about 0.014 linear, not the 0.12 it was drawn at)
            Color c = LookColor.ToLinear(0x1f1e22);
            Assert.AreEqual(Lin(0x1f), c.r, 1e-6f);
            Assert.AreEqual(Lin(0x1e), c.g, 1e-6f);
            Assert.AreEqual(Lin(0x22), c.b, 1e-6f);
            Assert.AreEqual(0.0137f, c.r, 5e-4f);
            Assert.AreEqual(1f, c.a);
            // (the macaque's #8a7656: 0.25 linear red, not 0.54)
            Assert.AreEqual(0.2542f, LookColor.ToLinear(0x8a7656).r, 1e-3f);
            Assert.AreEqual(Color.white, LookColor.ToLinear(Color.white));
            Assert.AreEqual(Color.black, LookColor.ToLinear(new Color(0, 0, 0, 1)));
            Color32 weighted = new Color32(128, 64, 32, 0);
            Assert.AreEqual(0f, LookColor.ToLinear(weighted).a, "alpha is a weight, never converted");
            Vector4 v = LookColor.ToLinear(new Vector4(0.5f, 0.5f, 0.5f, 0.25f));
            Assert.AreEqual(Mathf.GammaToLinearSpace(0.5f), v.x, 1e-6f);
            Assert.AreEqual(0.25f, v.w);
        }

        [Test]
        public void AMultipleIsRaisedToTheGamma()
        {
            Assert.AreEqual(1f, LookColor.Multiple(1f), 1e-6f);
            Assert.AreEqual(Mathf.Pow(0.5f, 2.2f), LookColor.Multiple(0.5f), 1e-6f);
            Assert.AreEqual(Mathf.Pow(2f, 2.2f), LookColor.Multiple(2f), 1e-5f);
            Assert.AreEqual(0f, LookColor.Multiple(0f));
            // (over a mid base the power comes within 6% of the linear of the product; over a known base Over is exact)
            float based = 0.3f, m = 1.8f;
            Assert.AreEqual(Mathf.GammaToLinearSpace(based * m), Mathf.GammaToLinearSpace(based) * LookColor.Multiple(m), 0.06f * Mathf.GammaToLinearSpace(based * m));
            Assert.AreEqual(Mathf.GammaToLinearSpace(based * m), Mathf.GammaToLinearSpace(based) * LookColor.Over(based * m, based), 1e-6f);
            float[] tints = LookColor.Multiples(new[] { 5f, 1f, 0.5f }, new Color(0.12f, 0.2f, 0.4f));
            Assert.AreEqual(Mathf.GammaToLinearSpace(0.6f), Mathf.GammaToLinearSpace(0.12f) * tints[0], 1e-6f, "a silver saddle over a black coat");
            Assert.AreEqual(1f, tints[1], 1e-6f);
            Assert.AreEqual(Mathf.GammaToLinearSpace(0.2f), Mathf.GammaToLinearSpace(0.4f) * tints[2], 1e-6f);
        }

        [Test]
        public void SetColorIsConvertedByUnity_SoTheHelperIsNotUsedOnIt()
        {
            // (a property block's and a material's SetColor already turn sRGB to linear in a linear project: the face's _Color, the armour's cords)
            var block = new MaterialPropertyBlock();
            int id = Shader.PropertyToID("_Color");
            block.SetColor(id, new Color(0.5f, 0.5f, 0.5f, 1f));
            Assert.AreEqual(Mathf.GammaToLinearSpace(0.5f), block.GetVector(id).x, 1e-3f, "MaterialPropertyBlock.SetColor converts");
            // (a Material keeps the sRGB value it is given (GetVector reads it back as set) and converts it when it uploads it, as it does an
            // inspector's colour and a Color property's default: Hacs/Helm's mask lacquer and mask inside are taken as they come, D61)
        }

        [Test]
        public void AWeaponsVertexColoursReachTheMeshLinear_TheirWeightKept()
        {
            var e = new WeaponMeshFile.Entry
            {
                Key = "test", Kind = 0, Vertices = 3,
                Positions = new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 }, Normals = new float[] { 0, 0, 1, 0, 0, 1, 0, 0, 1 },
                Rgba = new byte[] { 0x8a, 0x76, 0x56, 0, 255, 255, 255, 255, 0x1f, 0x1e, 0x22, 0 },
                Smooth = new byte[3], Metal = new byte[3], Indices = new[] { 0, 1, 2 },
            };
            Mesh mesh = WeaponMeshes.Make(e);
            try
            {
                Color[] colours = mesh.colors;
                Assert.AreEqual(Lin(0x8a), colours[0].r, 1e-4f);
                Assert.AreEqual(Lin(0x56), colours[0].b, 1e-4f);
                Assert.AreEqual(0f, colours[0].a);
                Assert.AreEqual(Color.white, colours[1]);
                Assert.AreEqual(Lin(0x1f), colours[2].r, 1e-4f, "float colours: a dark linear value keeps its precision");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void AMachinesFinishReachesTheMeshLinear()
        {
            var parts = new MachineParts();
            parts.Box(new MachineParts.Finish(0x636366, 0.5f, 0f), Vector3.one, Vector3.zero);
            Mesh mesh = parts.Make("test");
            try
            {
                Color c = mesh.colors[0];
                Assert.AreEqual(Lin(0x63), c.r, 1e-4f);
                Assert.AreEqual(Lin(0x66), c.b, 1e-4f);
                Assert.AreEqual((Color32)new Color32(0x63, 0x63, 0x66, 0), parts.Colours[0], "the parts keep the sRGB finish; only the mesh is linear");
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
