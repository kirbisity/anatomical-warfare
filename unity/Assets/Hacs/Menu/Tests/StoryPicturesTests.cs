using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The picture each story's card names (StoryCard.Picture, from the stories' rows in Player/Story) is under Resources/Stories and keeps its shape there.</summary>
    public class StoryPicturesTests
    {
        [Test]
        public void EveryStorysCard_HasItsPicture()
        {
            string hacs = Path.Combine(TestData.Directory, "..", "..");
            int named = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(hacs, "Player", "Story"), "*.cs"))
                foreach (Match row in Regex.Matches(File.ReadAllText(file), "Picture = \"(\\w+)\""))
                {
                    named++;
                    string picture = Path.Combine(hacs, "Menu", "Resources", "Stories", row.Groups[1].Value + ".png");
                    Assert.That(File.Exists(picture), picture);
                    byte[] head = File.ReadAllBytes(picture);
                    int wide = head[18] << 8 | head[19], high = head[22] << 8 | head[23];
                    Assert.That((double)wide / high, Is.EqualTo(16.0 / 9).Within(0.01), "the battles' cards' shape");
                    Assert.That(File.ReadAllText(picture + ".meta"), Does.Contain("nPOTScale: 0"), "not stretched to a power of two as it is read in");
                }
            Assert.That(named, Is.GreaterThanOrEqualTo(2));
        }
    }
}
