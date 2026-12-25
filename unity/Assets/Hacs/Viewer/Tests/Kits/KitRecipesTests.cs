using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The brigandine family (<see cref="KitRecipes"/>): every recipe is whole at every level, on few enough bones and triangles, and the officer is the man he was. No UnityEngine here.</summary>
    public sealed class KitRecipesTests
    {
        private static readonly string[] Levels = { "near", "crowd", "far" };
        private static readonly Dictionary<string, KitFile> Read = new Dictionary<string, KitFile>();

        internal static KitFile Whole(string level)
        {
            if (Read.TryGetValue(level, out KitFile whole)) return whole;
            string root = TestContext.CurrentContext.TestDirectory;
            while (!Directory.Exists(Path.Combine(root, "Assets", "Hacs"))) root = Path.GetDirectoryName(root);
            return Read[level] = KitFile.Read(File.ReadAllBytes(Path.Combine(root, "Assets/Hacs/Viewer/Resources/Armour/Kits/" + KitRecipes.Family + "." + level + ".kit.bytes")), KitRecipes.Family + "." + level);
        }

        private static IEnumerable<string> Names => KitRecipes.All.Keys;

        [Test]
        public void EveryPartOfARecipeIsInTheFile([ValueSource(nameof(Names))] string name)
        {
            KitRecipe recipe = KitRecipes.All[name];
            Assert.That(recipe.Parts, Is.Unique);
            Assert.That(recipe.Roles.Length, Is.EqualTo(4));
            foreach (string part in recipe.Parts) Assert.That(Whole("near").Parts, Has.Member(part));
            Assert.That(recipe.Parts.Take(24).Count(p => p.StartsWith("helmet.", StringComparison.Ordinal)), Is.EqualTo(recipe.Parts.Count(p => p.StartsWith("helmet.", StringComparison.Ordinal))), "all of a helmet can be knocked off");
        }

        [Test]
        public void ARecipeIsAWholeKitWithinTheBudgets([ValueSource(nameof(Names))] string name)
        {
            int[] triangles = { 38000, 1500, 400 };
            for (int l = 0; l < 3; l++)
            {
                KitFile kit = Whole(Levels[l]).Only(name, KitRecipes.All[name].Parts);
                Assert.That(kit.Triangles, Is.LessThanOrEqualTo(triangles[l]), Levels[l]);
                Assert.That(kit.Parts, Is.EqualTo(KitRecipes.All[name].Parts), "the same parts at every level");
                Assert.That(kit.Bones.Count(b => b.Hinge), Is.LessThanOrEqualTo(l == 0 ? 24 : l == 1 ? 10 : 0));
                Assert.That(kit.Index.Max(), Is.EqualTo(kit.Vertices - 1));
                Assert.That(kit.BoneIndex.Max(), Is.LessThan(Rig.BoneCount + kit.Bones.Length));
                for (int b = 0; b < kit.Bones.Length; b++) if (kit.Bones[b].Hinge) Assert.That(kit.Bones[b].Parent, Is.LessThan(Rig.BoneCount + b), kit.Bones[b].Name);
                // (a man is never without a coat, and nothing of him is drawn under it)
                Assert.That(kit.Covers.Any(c => c.Bone == Rig.Chest), "the trunk hidden");
                foreach (int limb in new[] { Rig.LUpperArm, Rig.RForearm, Rig.LShin, Rig.RFoot }) Assert.That(kit.Covers.Any(c => c.Bone == limb), Rig.Names[limb]);
            }
        }

        [Test]
        public void ThePointsRideTheSameBonesInARecipeAsInTheFile()
        {
            KitFile whole = Whole("near"), kit = whole.Only("MingBrigandine", KitRecipes.All["MingBrigandine"].Parts);
            int from = Array.IndexOf(whole.Part, (byte)Array.IndexOf(whole.Parts, "robe")), to = Array.IndexOf(kit.Part, (byte)Array.IndexOf(kit.Parts, "robe"));
            string Name(KitFile f, int bone) => bone < Rig.BoneCount ? Rig.Names[bone] : f.Bones[bone - Rig.BoneCount].Name;
            for (int v = 0; v < 200; v++)
                for (int s = 0; s < 4; s++)
                {
                    int a = (from + v) * 4 + s, b = (to + v) * 4 + s;
                    Assert.That(kit.Weights[b], Is.EqualTo(whole.Weights[a]));
                    if (whole.Weights[a] > 0) Assert.That(Name(kit, kit.BoneIndex[b]), Is.EqualTo(Name(whole, whole.BoneIndex[a])));
                }
        }

        /// <summary>The elite as shipped 12-24: the owner likes him. His points, counted and summed.</summary>
        [TestCase("near", 37000, 41656, 36)]
        [TestCase("crowd", 1432, 1867, 14)]
        [TestCase("far", 381, 657, 0)]
        public void TheOfficerIsAsHeWas(string level, int triangles, int points, int bones)
        {
            KitFile kit = Whole(level).Only("MingOfficer", KitRecipes.All["MingOfficer"].Parts);
            Assert.That(kit.Triangles, Is.EqualTo(triangles));
            Assert.That(kit.Vertices, Is.EqualTo(points));
            Assert.That(kit.Bones.Length, Is.EqualTo(bones));
        }

        [Test]
        public void TheGarrisonWearsNoIron()
        {
            KitFile kit = Whole("near").Only("MingGarrison", KitRecipes.All["MingGarrison"].Parts);
            var zones = new HashSet<string>(kit.Zone.Select(z => kit.Zones[z]));
            foreach (string metal in new[] { "steel", "steel_dark", "iron", "stud", "plates", "gilt" }) Assert.That(zones, Has.No.Member(metal));
        }

        [Test]
        public void ABrigandinesPlatesAreInside([Values("MingBrigandine", "MingMusketeer", "MingEliteFoot", "MingOfficer", "GreenStandard", "BannerArmour", "Bayara")] string name)
        {
            KitFile kit = Whole("near").Only(name, KitRecipes.All[name].Parts);
            int plates = Enumerable.Range(0, kit.Triangles).Count(t => kit.Zones[kit.Zone[kit.Index[t * 3]]] == "plates");
            Assert.That(plates, Is.GreaterThan(300));
        }
    }
}
