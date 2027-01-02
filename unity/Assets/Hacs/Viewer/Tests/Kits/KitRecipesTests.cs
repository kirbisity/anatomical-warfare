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

        internal static KitFile Whole(string level, string family = KitRecipes.Family)
        {
            if (Read.TryGetValue(family + level, out KitFile whole)) return whole;
            string root = TestContext.CurrentContext.TestDirectory;
            while (!Directory.Exists(Path.Combine(root, "Assets", "Hacs"))) root = Path.GetDirectoryName(root);
            return Read[family + level] = KitFile.Read(File.ReadAllBytes(Path.Combine(root, "Assets/Hacs/Viewer/Resources/Armour/Kits/" + family + "." + level + ".kit.bytes")), family + "." + level);
        }

        private static IEnumerable<string> Names => KitRecipes.All.Keys;

        [Test]
        public void EveryPartOfARecipeIsInTheFile([ValueSource(nameof(Names))] string name)
        {
            KitRecipe recipe = KitRecipes.All[name];
            Assert.That(recipe.Parts, Is.Unique);
            Assert.That(recipe.Roles.Length, Is.EqualTo(4));
            foreach (string part in recipe.Parts) Assert.That(Whole("near", recipe.File).Parts, Has.Member(part));
            Assert.That(recipe.Parts.Take(24).Count(p => p.StartsWith("helmet.", StringComparison.Ordinal)), Is.EqualTo(recipe.Parts.Count(p => p.StartsWith("helmet.", StringComparison.Ordinal))), "all of a helmet can be knocked off");
        }

        [Test]
        public void ARecipeIsAWholeKitWithinTheBudgets([ValueSource(nameof(Names))] string name)
        {
            int[] triangles = { 44000, 1600, 470 };
            for (int l = 0; l < 3; l++)
            {
                KitFile kit = Whole(Levels[l], KitRecipes.All[name].File).Only(name, KitRecipes.All[name].Parts);
                Assert.That(kit.Triangles, Is.LessThanOrEqualTo(triangles[l]), Levels[l]);
                Assert.That(kit.Parts, Is.EqualTo(KitRecipes.All[name].Parts), "the same parts at every level");
                Assert.That(kit.Bones.Count(b => b.Hinge), Is.LessThanOrEqualTo(l == 0 ? 24 : l == 1 ? 10 : 0));
                Assert.That(kit.Index.Max(), Is.EqualTo(kit.Vertices - 1));
                Assert.That(kit.BoneIndex.Max(), Is.LessThan(Rig.BoneCount + kit.Bones.Length));
                for (int b = 0; b < kit.Bones.Length; b++) if (kit.Bones[b].Hinge) Assert.That(kit.Bones[b].Parent, Is.LessThan(Rig.BoneCount + b), kit.Bones[b].Name);
                // (a man is never without a coat, and nothing of him is drawn under it)
                Assert.That(kit.Covers.Any(c => c.Bone == Rig.Chest), "the trunk hidden");
                // (but a raider's forearms, legs and feet, which are bare)
                foreach (int limb in KitRecipes.All[name].Bare ? new[] { Rig.LUpperArm } : new[] { Rig.LUpperArm, Rig.RForearm, Rig.LShin, Rig.RFoot }) Assert.That(kit.Covers.Any(c => c.Bone == limb), Rig.Names[limb]);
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

        /// <summary>The line between a kit and the hair under it: every kit that puts anything on the head says so, and a cap or a hood leaves no hair on the crown.</summary>
        [Test]
        public void EveryKitTellsTheHairWhatIsOnTheHead([ValueSource(nameof(Names))] string name)
        {
            KitRecipe recipe = KitRecipes.All[name];
            foreach (string man in new[] { "John Aske", "William Hayward", "Thomas Erpingham", "Guillaume", "a", "b", "c" })
            {
                string[] off = KitRecipes.LeftOff(recipe, man);
                string[] worn = recipe.Parts.Where(p => off == null || Array.IndexOf(off, p) < 0).ToArray();
                HeadCover cover = KitRecipes.OnHead(recipe.Parts, off);
                if (worn.Any(p => p.StartsWith("helmet.", StringComparison.Ordinal))) Assert.That(cover, Is.GreaterThanOrEqualTo(HeadCover.Hat), man);
                if (worn.Contains("helmet.linen") || worn.Contains("helmet.coif")) Assert.That(cover, Is.EqualTo(HeadCover.Cap), man);
                if (worn.Contains("helmet.hood") || worn.Contains("helmet.mail")) Assert.That(cover, Is.EqualTo(HeadCover.Hood), man);
            }
        }

        /// <summary>A fuller head than the one a cap was cut on is drawn in under it, its crown and its ears; the face, which no cap covers, is not touched.</summary>
        [TestCase("Jack", "helmet.coif")]
        [TestCase("Jack", "helmet.hood")]
        [TestCase("JackBare", "helmet.linen")]
        [TestCase("Foot1200", "helmet.mail")]
        public void ALargerHeadLiesUnderItsCap(string name, string part)
        {
            KitFile kit = Whole("near", KitRecipes.All[name].File).Only(name, KitRecipes.All[name].Parts);
            BoneFrame[] bind = KitBodies.Bind(kit.Body, out double radius);
            var m = new double[16];
            HelmetPlacement.Head(bind[Rig.Head], radius, m);
            HeadCap cap = HeadCap.Of(kit, p => p == part, m, radius);
            Assert.That(cap, Is.Not.Null);
            var points = new float[200 * 3];
            for (int k = 0; k < 200; k++)
            {
                double polar = 1.7 * k / 200, turn = k * 2.4, r = 1.2 * radius;
                points[k * 3] = (float)(r * Math.Sin(polar) * Math.Cos(turn)); points[k * 3 + 1] = (float)(r * Math.Cos(polar)); points[k * 3 + 2] = (float)(r * Math.Sin(polar) * Math.Sin(turn));
            }
            int covered = 0;
            cap.TuckIn(points, 200, radius);
            for (int k = 0; k < 200; k++)
            {
                double x = points[k * 3] / radius, y = points[k * 3 + 1] / radius, z = points[k * 3 + 2] / radius, near = cap.Near(x, y, z);
                if (double.IsInfinity(near)) continue;
                covered++;
                Assert.That(Math.Sqrt(x * x + y * y + z * z), Is.LessThan(near), part + " " + k);
            }
            Assert.That(covered, Is.GreaterThan(part == "helmet.linen" ? 120 : 50), "the crown is under it (under an iron hat the cloth is open on top)");
            Assert.That(cap.Near(1, -0.2, 0), Is.EqualTo(double.PositiveInfinity), "the face is open");
        }

        /// <summary>The elite as shipped 12-24: the owner likes him.</summary>
        [TestCase("near", 36 + 4)] // (each shoulder's two later lames share the arm's turn, a bone each: below)
        [TestCase("crowd", 14)]
        [TestCase("far", 0)]
        public void TheOfficerIsAsHeWas(string level, int bones)
        {
            KitFile kit = Whole(level).Only("MingOfficer", KitRecipes.All["MingOfficer"].Parts);
            Assert.That(kit.Bones.Length, Is.EqualTo(bones));
            // (his steel, his helmet, his belt and boots: by the triangle, as they came from his own file; his coat and skirts have new heads, the owner's word 12-25)
            // (his shoulders: the 1510 of his own file, and 704 more each, two lames that lie under the plate at rest: an arm reaching forward swung the lame below 60 degrees from the plate,
            // and the sleeve stood bare between them; 528462ffb, 12-25, Tools~ mingline/officer_rivets.py fan. Not the rivets, which none of his plates has more of)
            foreach ((string part, int near) in new[] { ("helmet.bowl", 2550), ("lShoulder", 1510 + 704), ("rShoulder", 1510 + 704), ("lArm", 2970), ("rHand", 514), ("gorget", 1256), ("mirror", 634), ("belt", 880), ("lBoot", 1168), ("sleeves", 1600), ("skirt.lining", 712) })
            {
                int at = Array.IndexOf(kit.Parts, part);
                if (level == "near") Assert.That(Enumerable.Range(0, kit.Triangles).Count(t => kit.Part[kit.Index[t * 3]] == at), Is.EqualTo(near), part);
            }
        }

        /// <summary>Men of one outfit differ in what hangs at the belt and in how worn their cloth is, never in armour; each has a belt, and all that may be left off can be hidden.</summary>
        [Test]
        public void MenOfOneOutfitAreNotAlike([ValueSource(nameof(Names))] string name)
        {
            KitRecipe recipe = KitRecipes.All[name];
            if (recipe.One == null) { Assert.That(KitRecipes.LeftOff(recipe, "Hans"), Is.Null); return; }
            var ways = new HashSet<string>();
            for (int i = 0; i < 60; i++)
            {
                string man = "Hans Weber " + i;
                string[] off = KitRecipes.LeftOff(recipe, man) ?? new string[0];
                Assert.That(off, Is.EqualTo(KitRecipes.LeftOff(recipe, man) ?? new string[0]), "the same man every time");
                foreach (string part in off)
                {
                    Assert.That(Array.IndexOf(recipe.Parts, part), Is.InRange(0, 23), part);
                    Assert.That(new[] { "purse", "knife", "belt", "hipBelt", "helmet.kettle", "helmet.kettleLow", "helmet.hood", "helmet.coif", "lShoe", "rShoe", "lAnkleBoot", "rAnkleBoot", "lRoll", "rRoll", "lGarter", "rGarter" }, Has.Member(part), "nothing that stops a blow, but for one kettle hat in the other's place");
                }
                foreach (string[] pair in new[] { new[] { "belt", "hipBelt" }, new[] { "helmet.kettle", "helmet.kettleLow" }, new[] { "helmet.hood", "helmet.coif" }, new[] { "lShoe", "lAnkleBoot" }, new[] { "rShoe", "rAnkleBoot" } }) // js-for-of
                    if (pair.All(p => recipe.Parts.Contains(p))) Assert.That(off.Count(pair.Contains), Is.EqualTo(1), "one of the two: " + pair[0]);
                Assert.That(KitRecipes.Mud(recipe, man, true), Is.InRange(0.75f, 1f).And.GreaterThan(KitRecipes.Mud(recipe, man, false)), "a muddy field on his legs");
                Assert.That(KitRecipes.Wear(recipe, man, 0), Is.InRange(1 - recipe.Weathered - 1e-4, 1 + recipe.Weathered + 1e-4));
                ways.Add(string.Join("+", off));
            }
            Assert.That(ways.Count, Is.GreaterThanOrEqualTo(6));
        }

        /// <summary>An ashigaru has one mark, his side's, the same on his hat as on his breast, and few men a back flag; a gunner's gear goes with the gun.</summary>
        [TestCase("disc", "disc")]
        [TestCase("hollyhock", "leaves")]
        [TestCase("prayer", "ring")]
        [TestCase(null, "bishi")]
        public void AnAshigaruHasHisLordsMark(string crest, string mark)
        {
            KitRecipe recipe = KitRecipes.All["AshigaruSpear"];
            int flags = 0;
            for (int i = 0; i < 400; i++)
            {
                string[] off = KitRecipes.MarksOff(recipe, crest, "Ii Naomasa " + i, false);
                foreach (string part in off) Assert.That(Array.IndexOf(recipe.Parts, part), Is.InRange(0, 23), part);
                string[] marks = recipe.Parts.Where(p => p.Contains("mon.") && !off.Contains(p)).ToArray();
                Assert.That(marks, Is.EquivalentTo(new[] { "mon." + mark, "helmet.mon." + mark }));
                if (!off.Contains("sashimono")) flags++;
                Assert.That(recipe.Parts.Where(p => p.StartsWith("sashimono.", StringComparison.Ordinal) && !off.Contains(p)), Is.EqualTo(off.Contains("sashimono") ? new string[0] : new[] { "sashimono." + mark }), "the same mark on his flag");
                Assert.That(new[] { "lBare", "lSock" }.Count(p => !off.Contains(p)), Is.EqualTo(1), "one pair of feet");
                Assert.That(off.Contains("lBare"), Is.EqualTo(off.Contains("rBare")));
            }
            Assert.That(flags, Is.InRange(25, 80));
            Assert.That(KitRecipes.MarksOff(recipe, crest, "Ii Naomasa", true), Has.No.Member("sashimono"), "who leads has his flag");
            Assert.That(KitRecipes.MarksOff(KitRecipes.All["MingGarrison"], crest, "Wang Da", false), Is.Null);
            Assert.That(KitRecipes.Armed("AshigaruSpear", "matchlock"), Is.EqualTo("AshigaruGun"));
            Assert.That(KitRecipes.Armed("AshigaruSpear", "yari"), Is.EqualTo("AshigaruSpear"));
            Assert.That(KitRecipes.Armed(null, "matchlock"), Is.Null);
        }

        /// <summary>
        /// The tosei gusoku accepted on 12-23 is in the family as it was shipped, part for part and point for point, but for what was mended for all who wear it (12-25): his shoulder boards, which
        /// hung in the air, the straps of his do, his sandals, and (12-26) his half mask, which his lips and chin came through.
        /// </summary>
        [Test]
        public void TheAcceptedSamuraiIsAsHeWas([ValueSource(nameof(Levels))] string level)
        {
            string[] mended = { "cuirass", "lShoulder", "rShoulder", "lBoot", "rBoot", "helmet.mask" };
            KitFile was = Whole(level, "SamuraiTosei"), now = Whole(level, KitRecipes.Japan).Only("SamuraiTosei", KitRecipes.All["SamuraiTosei"].Parts);
            Assert.That(now.Parts, Is.EquivalentTo(was.Parts));
            double Sum(KitFile k, string part)
            {
                double sum = 0;
                for (int t = 0; t < k.Index.Length; t++) if (k.Parts[k.Part[k.Index[t]]] == part) sum += k.Position[k.Index[t] * 3] + 3 * k.Position[k.Index[t] * 3 + 1] + 7 * k.Position[k.Index[t] * 3 + 2];
                return sum;
            }
            foreach (string part in was.Parts) if (Array.IndexOf(mended, part) < 0) Assert.That(Sum(now, part), Is.EqualTo(Sum(was, part)).Within(1e-2), part);
        }

        [Test]
        public void TheGarrisonWearsNoIron()
        {
            KitFile kit = Whole("near").Only("MingGarrison", KitRecipes.All["MingGarrison"].Parts);
            var zones = new HashSet<string>(kit.Zone.Select(z => kit.Zones[z]));
            foreach (string metal in new[] { "steel", "steel_dark", "iron", "stud", "plates", "gilt" }) Assert.That(zones, Has.No.Member(metal));
        }

        /// <summary>The owner, 12-25: every ordinary Ming soldier in iron in the brimmed hat, some of them red with a 勇; the Qing never, and the officer's helmet his own.</summary>
        [Test]
        public void OneMingSoldierInThreeWearsTheRedHat()
        {
            int red = Enumerable.Range(0, 600).Count(KitRecipes.Second);
            Assert.That(red, Is.InRange(170, 230));
            // (never eight of one kind side by side: mixed through a rank)
            for (int from = 0; from < 120; from += 12) Assert.That(Enumerable.Range(from, 12).Count(KitRecipes.Second), Is.InRange(1, 8), "men " + from);
            foreach (KeyValuePair<string, KitRecipe> kit in KitRecipes.All)
            {
                bool soldier = kit.Key.StartsWith("Ming", StringComparison.Ordinal) && kit.Key != "MingGarrison" && kit.Key != "MingOfficer";
                Assert.That(kit.Value.Parts.Contains("helmet.yong"), Is.EqualTo(soldier), kit.Key);
                Assert.That(kit.Value.Either != null, Is.EqualTo(soldier), kit.Key);
                for (int man = 0; man < 12; man++)
                {
                    string without = KitRecipes.Without(kit.Key, man);
                    if (soldier) Assert.That(kit.Value.Parts.Except(new[] { without }).Count(p => p == "helmet.kettle" || p == "helmet.lacquer" || p == "helmet.yong"), Is.EqualTo(1), kit.Key + " " + man);
                    else Assert.That(without, Is.Null);
                }
            }
        }

        /// <summary>The neck curtain is plated to its corners: sixteen triangles of bare lining there were a white patch in every near picture (12-25).</summary>
        [Test]
        public void TheNeckCurtainIsPlatedToItsCorners([Values("MingOfficer", "MingEliteFoot", "BannerArmour", "Bayara")] string name)
        {
            KitFile kit = Whole("near").Only(name, KitRecipes.All[name].Parts);
            int nape = Array.IndexOf(kit.Parts, "helmet.nape");
            Assert.That(Enumerable.Range(0, kit.Vertices).Count(v => kit.Part[v] == nape && kit.Zones[kit.Zone[v]] == "felt"), Is.Zero);
        }

        [Test]
        public void ABrigandinesPlatesAreInside([Values("MingBrigandine", "MingBrigandineOchre", "MingMusketeer", "MingEliteFoot", "MingOfficer", "GreenStandard", "BannerArmour", "Bayara")] string name)
        {
            KitFile kit = Whole("near").Only(name, KitRecipes.All[name].Parts);
            int plates = Enumerable.Range(0, kit.Triangles).Count(t => kit.Zones[kit.Zone[kit.Index[t * 3]]] == "plates");
            Assert.That(plates, Is.GreaterThan(300));
        }

        /// <summary>The heads draw the plates: on a coarse level the uv counts them, a step 32 mm and a row 36 mm, so over a coat's chest a metre of cloth is some 30 steps across, and the plates inside are two steps wide.</summary>
        [Test]
        public void TheCoarseLevelsHeadsStandAsTheNearOnesDo([Values("MingOfficer", "MingEliteFoot", "BannerArmour")] string name)
        {
            KitFile kit = Whole("crowd").Only(name, KitRecipes.All[name].Parts);
            int zone = Array.IndexOf(kit.Zones, "riveted_boxed"), seen = 0;
            for (int t = 0; t < kit.Triangles; t++)
            {
                int a = kit.Index[t * 3], b = kit.Index[t * 3 + 1];
                if (kit.Zone[a] != zone) continue;
                seen++;
                double metres = Math.Sqrt(Enumerable.Range(0, 3).Sum(c => Math.Pow(kit.Position[a * 3 + c] - kit.Position[b * 3 + c], 2)));
                double cloth = Math.Sqrt(Enumerable.Range(0, 2).Sum(c => Math.Pow(kit.Uv[a * 2 + c] - kit.Uv[b * 2 + c], 2)));
                if (metres > 0.05) Assert.That(cloth / metres, Is.InRange(0.45, 2.4), kit.Parts[kit.Part[a]]);
            }
            Assert.That(seen, Is.GreaterThan(100));
        }
    }
}
