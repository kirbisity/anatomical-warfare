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
        public void EveryGarrisonDesignWearsAWrap_AndNoneADouli()
        {
            // (the owner's tiers, 12-25: the garrison has no iron on it, its head neither)
            for (int design = 0; design < 5; design++)
            {
                Assert.IsTrue(HelmetLookDress.MingWrap("look=mingGarrison." + design));
                Assert.IsFalse(HelmetLookDress.Douli("look=mingGarrison." + design));
            }
            Assert.IsFalse(HelmetLookDress.MingWrap("look=riot.0"));
        }
    }
}
