using System.IO;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The kits made on somebody's own body (Tools~ poor/export.py): the file says which body, and a man of that body wears it as it was cut.</summary>
    public class FugitiveKitTests
    {
        private static KitFile Kit(string name)
        {
            string dir = TestContext.CurrentContext.TestDirectory;
            for (; dir != null; dir = Path.GetDirectoryName(dir))
                foreach (string at in new[] { "Assets/Hacs/Viewer/Resources/Armour/Kits/", "unity/Assets/Hacs/Viewer/Resources/Armour/Kits/" })
                    if (File.Exists(Path.Combine(dir, at + name + ".kit.bytes"))) return KitFile.Read(File.ReadAllBytes(Path.Combine(dir, at + name + ".kit.bytes")), name);
            throw new FileNotFoundException(name);
        }

        [TestCase("FugitiveFather", 25000)]
        [TestCase("FugitiveDaughter", 25000)]
        public void EachIsCutOnItsOwnBody(string name, int most)
        {
            foreach (string level in new[] { "near", "crowd", "far" })
            {
                KitFile kit = Kit(name + "." + level);
                Assert.That(kit.Triangles, Is.LessThan(most), level);
                Assert.That(kit.Soot, Is.Not.Null, level);
                Assert.That(kit.Own, Is.Not.Null, level);
                BoneFrame[] bind = KitBodies.Bind(kit, out double head, out double[] girths);
                Assert.That(bind[Rig.Neck].Origin.Y, Is.EqualTo(kit.Own.Rows[Rig.Neck * 12 + 10]).Within(1e-9), level);
                Assert.That(head, Is.EqualTo(kit.Own.Head), level);
                Assert.That(girths[0], Is.LessThan(0.153), "a starved trunk, not the standard's");
            }
            Assert.That(KitBodies.Bind(Kit("SamuraiTosei.near"), out double standard, out _), Is.SameAs(KitBodies.Bind("standard", out _)));
            Assert.That(standard, Is.EqualTo(0.095832));
        }
    }
}
