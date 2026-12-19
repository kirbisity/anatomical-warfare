using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Game.Frames;
using Hacs.Viewer.Showcase.Colosseum;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// The arena's tan on the men's skin (the owner, 12-19: "why is the body red?"). The tan was a skin-coloured filter (0.72, 0.50, 0.36; made linear 0.49,
    /// 0.22, 0.11) multiplied into a skin colour, so every gladiator was drawn brick red. A tan is a step down the skin ladder: each tone, tanned as the
    /// shader tans it (HacsUrpForward: the linear albedo times lerp(1, the tan's linear multiple, its alpha)), keeps its hue and is no brighter.
    /// </summary>
    public class ColosseumTanTests
    {
        private static void AssertKeepsTheSkinsHue(Color tan, string which)
        {
            Vector4 multiple = LookColor.Multiple((Vector4)tan);
            Vector3 by = Vector3.Lerp(Vector3.one, new Vector3(multiple.x, multiple.y, multiple.z), tan.a);
            foreach (string tone in HrplHeaderRecords.SkinLadder())
            {
                Color skin = LookColor.ToLinear(HrplHeaderRecords.SkinTone(tone));
                Vector3 tanned = new Vector3(skin.r * by.x, skin.g * by.y, skin.b * by.z);
                Assert.LessOrEqual(tanned.x, skin.r + 1e-6f, which + ": " + tone + " is not made brighter");
                // (green and blue against red: the hue; the old tan left 0.45 of green's share and 0.22 of blue's)
                Assert.Greater(tanned.y / tanned.x / (skin.g / skin.r), 0.85f, which + ": " + tone + " keeps its green against its red (not turned red)");
                Assert.Greater(tanned.z / tanned.x / (skin.b / skin.r), 0.75f, which + ": " + tone + " keeps its blue against its red (not turned red)");
            }
        }

        [Test]
        public void TheKitsOwnTan_IsAStepDownTheSkinLadder() => AssertKeepsTheSkinsHue(new KitLook().Tan, "the default");

        [Test]
        public void TheKeptLooksTan_IsAStepDownTheSkinLadder()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Hacs/Viewer/Showcase/Looks/colosseum-look.json"));
            Match m = Regex.Match(json, "\"Tan\"\\s*:\\s*\\[\\s*([0-9.]+)\\s*,\\s*([0-9.]+)\\s*,\\s*([0-9.]+)\\s*,\\s*([0-9.]+)\\s*\\]");
            Assert.IsTrue(m.Success, "the kept look names its tan");
            float F(int g) => float.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
            AssertKeepsTheSkinsHue(new Color(F(1), F(2), F(3), F(4)), "the kept look");
        }
    }
}
