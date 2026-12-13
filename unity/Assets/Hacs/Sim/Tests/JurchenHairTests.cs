using System.IO;
using Hacs.Game.Frames;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// K-ERA 5 (mac-faces.md): the face manifest's hair for jurchen-m1, m2 and m4 (a grey brown measured off the composite's shaved pate) is black in the
    /// Unity copy, Assets/Hacs/Pack/faces/manifest.json, which CSharpSim.PackFile reads before the web game's. The web's own is untouched.
    /// </summary>
    public class JurchenHairTests
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));

        private static string Unity => File.ReadAllText(Path.Combine(Repo, "unity", "Assets", "Hacs", "Pack", "faces", "manifest.json"));

        private static string Web => File.ReadAllText(Path.Combine(Repo, "assets", "faces", "manifest.json"));

        [Test]
        public void TheUnityCopyHasBlackHairForTheThreeJurchenMenAndIsOtherwiseTheWebs()
        {
            HrplFaceManifest unity = HrplFaceManifest.From(Hacs.Sim.Foundation.Data.ParseJson(Unity, "manifest"));
            HrplFaceManifest web = HrplFaceManifest.From(Hacs.Sim.Foundation.Data.ParseJson(Web, "manifest"));
            foreach (string face in new[] { "jurchen-m1", "jurchen-m2", "jurchen-m4" })
            {
                Assert.That(unity.Of(face).Hair, Is.EqualTo("#120d0a"), face);
                Assert.That(web.Of(face).Hair, Is.Not.EqualTo("#120d0a"), face + ": the web's own is as it was");
            }
            // (every other byte is the web's: only those three hair values differ)
            string expected = Web;
            foreach (string old in new[] { "#564e49", "#574d46", "#584e46" })
            {
                int at = expected.IndexOf("\"hair\": \"" + old, System.StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThan(0), old);
                expected = expected.Substring(0, at + 9) + "#120d0a" + expected.Substring(at + 16);
            }
            Assert.That(Unity, Is.EqualTo(expected));
        }
    }
}
