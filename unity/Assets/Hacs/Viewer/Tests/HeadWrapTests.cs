using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The Ming garrison's cloth head wrap (the owner, 12-19): its cotton weave a tiling normal map made in code (linear, mip-mapped so it is plain at a
    /// distance, repeating, made once), and its look known as a wrap, whose crown is not opened for the topknot (its own cloth ball covers it).
    /// </summary>
    public class HeadWrapTests
    {
        [Test]
        public void TheWeaveIsATilingMipMappedNormalMap()
        {
            Texture2D weave = HeadWrap.WeaveNormal();
            Assert.AreEqual(TextureWrapMode.Repeat, weave.wrapMode);
            Assert.Greater(weave.mipmapCount, 4);
            Assert.AreSame(weave, HeadWrap.WeaveNormal(), "made once");
        }

        [Test]
        public void EveryGarrisonDesignWearsTheDouli_AndNoneAWrap()
        {
            // (the owner's rule 12-23: every regular in the iron douli)
            for (int design = 0; design < 5; design++)
            {
                Assert.IsFalse(HelmetLookDress.MingWrap("look=mingGarrison." + design));
                Assert.IsTrue(HelmetLookDress.Douli("look=mingGarrison." + design));
            }
            Assert.IsFalse(HelmetLookDress.MingWrap("look=riot.0"));
        }
    }
}
