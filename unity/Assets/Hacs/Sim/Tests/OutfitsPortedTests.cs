using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.OutfitsFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The cases of test/outfits.test.js, test/outfitsets.test.js and test/loadout.test.js that reach outfits.js alone, ported with their assertions
    /// (C6b.2). Ported:
    ///   outfits.test.js:10 (gearTraits; fails at the frozen commit), :102's first three assertions (HEADGEAR, headgearOptions), :141 (familyKinds,
    ///   randomDesign; fails at the frozen commit), :163 (factions, bulletRating);
    ///   outfitsets.test.js:15's first loop, :25, :34, :45, :50, :60;
    ///   loadout.test.js:15 (buildBody's gear.sidearm is gearTraits(inputs).sidearm: the presets' normaliseInputs as the JS made them, weapons-fns.json).
    /// Deferred: outfits.test.js :33, :43, :65, :79, :84, the rest of :102, :128 (buildBody, createWorld, throwPunch, footworkDistance: C6b.3 and C7);
    /// outfitsets.test.js :85 (physics.js protectionAt: C7). (outfitsets.test.js :7, :22 and :56 are C4c's, PeoplesOutfitSetsPortedTests.)
    /// Math.random (randomDesign's default) is a seeded stream here (Rng): the test asserts of every draw, so any stream is a fair one.
    /// </summary>
    public class OutfitsPortedTests
    {
        private static OutfitInputs Wearing(string kind, double? design = null, string sex = null)
        {
            var outfit = new OutfitChoice();
            outfit.Set("kind", kind);
            if (design.HasValue) outfit.Set("design", design.Value);
            return new OutfitInputs { Outfit = outfit, Sex = sex };
        }

        private static KitTraits Gear(OutfitInputs inputs) => Outfits.GearTraits(T, M, Memo, inputs);

        private static TableRecord Head(KitTraits gear) => JsObj.Rec(JsObj.Rec(gear.Protection, "regions"), "head");

        /// <summary>assert.deepEqual (strict): the same own keys (in any order) holding the same values, numbers by Object.is.</summary>
        private static bool DeepEqual(object a, object b)
        {
            if (a is JsUndefined || b is JsUndefined) return a == b;
            if (a == null || b == null) return a == b;
            if (a is double x && b is double y) return x.Equals(y) && (x != 0 || 1 / x == 1 / y);
            if (a is string || a is bool) return a.Equals(b);
            if (a is TableRecord r && b is TableRecord s)
            {
                if (r.Keys.Count != s.Keys.Count) return false;
                for (int i = 0; i < r.Keys.Count; i++)
                {
                    string key = r.Keys[i];
                    if (!s.Has(key)) return false;
                    object u = r.IsUndefined(key) ? JsUndefined.Value : r.Get(key);
                    object v = s.IsUndefined(key) ? JsUndefined.Value : s.Get(key);
                    if (!DeepEqual(u, v)) return false;
                }
                return true;
            }
            if (a is Array p && b is Array q)
            {
                if (p.Length != q.Length) return false;
                for (int i = 0; i < p.Length; i++) if (!DeepEqual(p.GetValue(i), q.GetValue(i))) return false;
                return true;
            }
            return ReferenceEquals(a, b);
        }

        // test/outfits.test.js:10
        [Test]
        [Ignore("source test fails at the frozen commit: gearTraits({ sex: 'male', outfit: { kind: 'knight' } }).protection.blunt is 0.8, the test expects 0.6")]
        public void EveryOutfitHasItsPickedDesignAMovementClassAndTraitsAsSpecified()
        {
            TableMap<OutfitSpec> outfits = T.Outfits.Outfits;
            string[] movements = { "excellent", "good", "limited", "slow" };
            for (int i = 0; i < outfits.Count; i++)
            {
                Assert.That(outfits.ValueAt(i).Designs.Length >= 1, Is.True, outfits.KeyAt(i));
                Assert.That(JsObj.Includes(movements, outfits.ValueAt(i).Movement), Is.True, outfits.KeyAt(i));
            }
            Assert.That(JsObj.Num(Gear(Wearing("boxing", sex: "male")).DamageDealt, "hand"), Is.EqualTo(0.9));
            Assert.That(Gear(Wearing("hiking", sex: "male")).Kick, Is.EqualTo(1.1));
            Assert.That(Gear(Wearing("yakuza", sex: "male")).Kick, Is.EqualTo(1.1));
            Assert.That(Gear(Wearing("business", sex: "female")).Kick, Is.EqualTo(1.2));
            Assert.That(Gear(Wearing("business", sex: "male")).Kick, Is.EqualTo(1), "heels are the woman’s");
            double business = Gear(Wearing("business", sex: "female")).Balance;
            Assert.That(business < 0.8 && business > 0.55, Is.True, "business heels: easier to fall");
            Assert.That(Gear(Wearing("victorianLady", sex: "female")).Balance < business, Is.True, "the lady's higher heels: easier still");
            Assert.That(Gear(Wearing("swat", sex: "male")).Balance > 1.3, Is.True, "riot gear: hard to fall");
            // The vest over the torso; the helmet over the head; riot pads on the limbs.
            Assert.That(JsObj.Num(Head(Gear(Wearing("swat", sex: "male"))), "blunt"), Is.EqualTo(0.7));
            Assert.That(JsObj.Num(Gear(Wearing("knight", sex: "male")).Protection, "blunt"), Is.EqualTo(0.6));
            // Every outfit says all four; a modern vest also says where it covers (`regions`).
            for (int i = 0; i < outfits.Count; i++)
            {
                IReadOnlyList<string> keys = Gear(Wearing(outfits.KeyAt(i), sex: "male")).Protection.Keys;
                var named = new List<string>();
                for (int k = 0; k < keys.Count; k++) if (keys[k] != "regions") named.Add(keys[k]);
                named.Sort(string.CompareOrdinal);
                Assert.That(named, Is.EqualTo(new[] { "blunt", "bullet", "cut", "pierce" }), outfits.KeyAt(i));
            }
        }

        // test/outfits.test.js:102 (its first three assertions: the rest knocks headgear off in a fight, createWorld and throwPunch)
        [Test]
        public void HeadgearComesOffByHowHardTheHeadIsHit_TheOptions()
        {
            Assert.That(T.Outfits.Headgear["cap"].Knock < T.Outfits.Headgear["crest"].Knock, Is.True);
            string[] samurai = Outfits.HeadgearOptions(T, "samurai");
            Assert.That(JsObj.Includes(samurai, "crest") && !JsObj.Includes(samurai, "headset"), Is.True, "a kabuto takes a crest, not a headset");
            Assert.That(JsObj.Includes(Outfits.HeadgearOptions(T, "casual"), "headset"), Is.True);
        }

        // test/outfits.test.js:141
        [Test]
        [Ignore("source test fails at the frozen commit: OUTFITS.samuraiTosei has 6 designs neither special nor chosen, the test expects 5")]
        public void ThreeSamuraiTwoKnightAndSixGladiatorArmoursFiveDesignsEachEachWithItsOwnProtection()
        {
            TableMap<OutfitSpec> outfits = T.Outfits.Outfits;
            var counts = new[] { ("samurai", 3), ("knight", 2), ("gladiator", 6) };
            var random = Rng.Seeded(1);
            for (int c = 0; c < counts.Length; c++)
            {
                (string family, int count) = counts[c];
                string[] kinds = Outfits.FamilyKinds(T, family);
                Assert.That(kinds.Length, Is.EqualTo(count), family);
                var stats = new HashSet<string>();
                for (int k = 0; k < kinds.Length; k++) stats.Add(JsObj.Json(outfits[kinds[k]].Protection));
                Assert.That(stats.Count, Is.EqualTo(count), family + ": each armour protects differently");
                for (int k = 0; k < kinds.Length; k++)
                {
                    string kind = kinds[k];
                    OutfitDesign[] designs = outfits[kind].Designs;
                    int dealt = 0;
                    for (int d = 0; d < designs.Length; d++) if (designs[d].Special != true && designs[d].Chosen != true) dealt++;
                    Assert.That(dealt, Is.EqualTo(5), kind);
                    for (int draw = 0; draw < 40; draw++)
                    {
                        OutfitDesign first = designs[(int)Outfits.RandomDesign(T, kind, random)];
                        OutfitDesign second = designs[(int)Outfits.RandomDesign(T, kind, random)];
                        Assert.That(first.Special != true && second.Chosen != true, Is.True, kind);
                    }
                }
            }
            // Plate is proof against the edge and the point; the Templar's mail less so; the ashigaru is the lightest samurai.
            double? Figure(string kind, string key) => JsObj.Num(outfits[kind].Protection, key);
            Assert.That(Figure("knight", "cut") > Figure("templar", "cut"), Is.True);
            Assert.That(Figure("templar", "pierce") < Figure("knight", "pierce"), Is.True);
            Assert.That(outfits["ashigaru"].ExtraMass < outfits["samurai"].ExtraMass && Figure("ashigaru", "cut") < Figure("samurai", "cut"), Is.True);
        }

        // test/outfits.test.js:163
        [Test]
        public void EveryOutfitNamesItsOwnFactionAndAKnownOne_ArmourProofedAgainstBulletsSaysHowFar()
        {
            TableMap<OutfitSpec> outfits = T.Outfits.Outfits;
            for (int i = 0; i < outfits.Count; i++)
            {
                OutfitSpec outfit = outfits.ValueAt(i);
                Assert.That(JsObj.At(T.Outfits.Factions, outfit.Faction), Is.Not.Null, outfits.KeyAt(i) + ": " + outfit.Faction);
                if (outfit.BulletRating.HasValue) Assert.That(outfit.BulletRating > 0, Is.True, outfits.KeyAt(i));
            }
        }

        // test/outfitsets.test.js:15 (its first loop; the second, OUTFIT_BLURBS' keys, is C4c's)
        [Test]
        public void EverySetTheBuildersOfferHasANameAndADescription()
        {
            string[] kinds = T.Outfits.PickableOutfitKeys;
            for (int k = 0; k < kinds.Length; k++)
            {
                KitSet[] sets = Outfits.OutfitSets(T, Memo, kinds[k]);
                for (int s = 0; s < sets.Length; s++)
                {
                    Assert.That(JsObj.Truthy(sets[s], "name"), Is.True, kinds[k] + "/" + sets[s].Key + " name");
                    Assert.That(JsObj.Truthy(sets[s], "blurb"), Is.True, kinds[k] + "/" + sets[s].Key + " description");
                }
            }
        }

        // test/outfitsets.test.js:25
        [Test]
        public void TheSetsOfOneOutfitDifferInTheirStatsAndInTheirNames()
        {
            TableMap<OutfitSet[]> listed = T.OutfitSets.OutfitSets;
            for (int k = 0; k < listed.Count; k++)
            {
                string kind = listed.KeyAt(k);
                KitSet[] sets = Outfits.OutfitSets(T, Memo, kind);
                var stats = new HashSet<string>();
                var names = new HashSet<string>();
                for (int s = 0; s < sets.Length; s++)
                {
                    KitCard card = Outfits.SetCard(T, Memo, kind, sets[s].Key);
                    stats.Add(JsObj.Json(new object[] { JsObj.Raw(card, "kg"), card.Torso, card.Head, card.Arm, JsObj.Raw(card, "helmetKg"), JsObj.Raw(card, "face"), JsObj.Raw(card, "movement") }));
                    names.Add(card.Name);
                }
                Assert.That(stats.Count, Is.EqualTo(sets.Length), kind + ": two sets with the same stats");
                Assert.That(names.Count, Is.EqualTo(sets.Length), kind + ": two sets with the same name");
            }
        }

        // test/outfitsets.test.js:34
        [Test]
        public void AFighterWearsHisDesignsSet_ACloseHelmetGuardsTheHeadBetterThanASalletAndWeighsMore()
        {
            KitTraits sallet = Gear(Wearing("knight", 0));
            KitTraits close = Gear(Wearing("knight", 3));
            Assert.That(Outfits.OutfitOf(T, Memo, Wearing("knight", 3)).SetKey, Is.EqualTo("closeHelmet"));
            Assert.That(JsObj.Num(Head(close), "blunt") > JsObj.Num(Head(sallet), "blunt"), Is.True);
            Assert.That(close.ExtraMass > sallet.ExtraMass, Is.True);
            Assert.That(JsObj.Num(close.Helmet, "mass") > JsObj.Num(sallet.Helmet, "mass"), Is.True);
            // The trunk is the same harness.
            Assert.That(JsObj.Num(close.Protection, "pierce"), Is.EqualTo(JsObj.Num(sallet.Protection, "pierce")));
        }

        // test/outfitsets.test.js:45
        [Test]
        public void CosmeticFinishesOfASetShareItsStats()
        {
            Assert.That(DeepEqual(Gear(Wearing("knight", 0)).Protection, Gear(Wearing("knight", 2)).Protection), Is.True);
            Assert.That(DeepEqual(Gear(Wearing("hoplomachus", 0)).Protection, Gear(Wearing("hoplomachus", 4)).Protection), Is.True);
        }

        // test/outfitsets.test.js:50
        [Test]
        public void TheBuildersSetsComeGroupedByFactionInTheFactionsOrder()
        {
            PickableSet[] sets = Outfits.PickableSets(T, Memo);
            var order = new int[sets.Length];
            for (int i = 0; i < sets.Length; i++) order[i] = Array.IndexOf(T.Outfits.FactionKeys, sets[i].Faction);
            var sorted = (int[])order.Clone();
            Array.Sort(sorted);
            Assert.That(order, Is.EqualTo(sorted));
            Assert.That(Outfits.PickableSets(T, Memo).Length > T.Outfits.PickableOutfitKeys.Length, Is.True);
        }

        // test/outfitsets.test.js:60
        [Test]
        public void TheHelmetSlot_AnotherKitsHelmBringsItsGuardWeightFaceAndThroat_NoneLeavesTheHeadBare()
        {
            SlotChoice[] helms = Outfits.HelmChoices(T, Memo);
            var keys = new HashSet<string>();
            for (int i = 0; i < helms.Length; i++) keys.Add(helms[i].Key);
            Assert.That(keys.Count, Is.EqualTo(helms.Length), "each helm offered once");
            Assert.That(keys.Contains("stechhelm"), Is.False, "not a helm bolted to its breastplate");
            OutfitInputs own = Wearing("footman", 0);
            OutfitInputs swapped = Wearing("footman", 0);
            Outfits.SetHelmSlot(T, Memo, swapped, "bascinet:closeHelmet");
            Assert.That(Outfits.HelmSlotOf(T, Memo, swapped), Is.EqualTo("bascinet:closeHelmet"));
            KitTraits before = Gear(own);
            KitTraits after = Gear(swapped);
            KitTraits close = Gear(Wearing("knight", 3));
            Assert.That(DeepEqual(Head(after), Head(close)), Is.True);
            Assert.That(DeepEqual(JsObj.Raw(after.Protection, "torso"), JsObj.Raw(before.Protection, "torso")), Is.True);
            Assert.That(JsObj.Num(after.Helmet, "mass"), Is.EqualTo(JsObj.Num(close.Helmet, "mass")));
            Assert.That(after.ExtraMass > before.ExtraMass, Is.True);
            Assert.That(after.HelmFace, Is.EqualTo("closed"));
            Assert.That(JsObj.Includes(JsObj.Val(after.Gaps, "closed") as string[], "neck"), Is.True);
            Assert.That(Outfits.WornCard(T, M, Memo, swapped).Helm, Is.EqualTo("Close helmet"));
            Outfits.SetHelmSlot(T, Memo, swapped, "none");
            Assert.That(Gear(swapped).HelmFace, Is.EqualTo("bare"));
            Assert.That(Gear(swapped).ExtraMass < before.ExtraMass, Is.True);
            Outfits.SetHelmSlot(T, Memo, swapped, "own");
            Assert.That(DeepEqual(Gear(swapped), before), Is.True);
        }

        // test/loadout.test.js:15 (buildBody(normaliseInputs(structuredClone(PRESETS[preset]))).gear.sidearm: body.js's gear is gearTraits(inputs))
        [Test]
        public void TheSecondByTheFirst_TheHammerKnightALongswordTheKanaboAndTheOdachiSamuraiAKatanaASwordsmanHisShortBlade()
        {
            string Second(string preset)
            {
                DataNode inputs = Golden["inputs"];
                for (int i = 0; i < inputs.Count; i++) if (inputs[i]["name"].Text() == "p:" + preset) return Gear(OutfitInputs.From(inputs[i]["inputs"])).Sidearm;
                throw new ArgumentException("no preset " + preset);
            }
            Assert.That(Second("warhammer"), Is.EqualTo("longsword"));
            Assert.That(Second("knight"), Is.EqualTo("dagger"));
            Assert.That(Second("kanabo"), Is.EqualTo("katana"));
            Assert.That(Second("odachi"), Is.EqualTo("katana"));
            Assert.That(Second("samurai"), Is.EqualTo("wakizashi"));
            Assert.That(Second("naginata"), Is.EqualTo("katana"));
            Assert.That(Second("longbow"), Is.EqualTo("shortSword"));
            // The ashigaru his wakizashi alone (the katana a samurai's); the Ming garrison man nothing.
            Assert.That(Second("yari"), Is.EqualTo("wakizashi"));
            DataNode presets = SimFiles.Golden("weapons-fns")["presetInputs"];
            for (int i = 0; i < presets.Count; i++)
                if (presets[i]["preset"].Text() == "yari") Assert.That(JsObj.Includes(Loadout.SecondOptions(T, M, LoadoutInputs.From(presets[i]["inputs"])), "katana"), Is.False);
            Assert.That(Second("mingSpear"), Is.Null);
            // The arena's men carry nothing at the belt.
            Assert.That(Second("maximus"), Is.Null);
        }

        private static readonly DataNode Golden = SimFiles.Golden("outfits-fns");
    }
}
