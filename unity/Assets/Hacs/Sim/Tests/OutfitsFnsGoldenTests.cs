using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.OutfitsFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The functions of outfits.js (C6b.2) against the JS (Tools~/golden/outfits-fns.mjs -> Tests/Golden/outfits-fns.json), over every outfit and
    /// design, set, helm and arm choice, every preset's inputs, the slots (and `outfit.helm` naming every design of every kit), finishes, paint,
    /// layers and a man's own figures, and the edges. Every returned object is compared key by key in Object.keys order; where the JS hands out a
    /// table's own object or a memo's (setSpec, outfitSets, armPieceOf, helmChoices, armChoices, NO_HELMET, NO_ARMS), the C# must hand out that same
    /// object (ReferenceEquals), and where the JS makes a fresh one, the C# must make one too: not a table's or a memo's, nor one an earlier result
    /// had (OutfitsFixture).
    /// EXACT (float64 bits): factionOf, outfitOf, helmSlotOf, armSlotOf, helmetNameOf, underArmourOf, glovedFists, setHelmSlot, setArmSlot,
    /// finishOptions, headgearOptions, defaultHeadgear, outfitSets, setOfDesign, armSlotOpen, gauntletOf, setSpec, firstDesignOf, pickableSets,
    /// helmChoices, armChoices, *ByTier, familyKinds, randomColors, randomDesign, footCoverOf, withFinish, heelFooting, armourTier, resolveColor,
    /// ragTear, and the booleans of ragTorn, ragSleeveTorn and ragHemTorn (sin, cos, atan2 inside them: bit-equal today, kept exact; PARITY risk).
    /// TOLERANT (1e-9 relative, floor 1e-12; each writes how many values came out bit-identical): gearTraits (heelLift: sin, cos; protection
    /// through tempered and layeredProtection: weapons.js cutOfEdgeProof and the rest, `**` pow), setCard, wornCard, helmCardOf, armPieceOf and
    /// armSlotPieces and the memos' contents (tempered), layeredProtection (pow), heelLift (sin, cos), ragStrips (sin).
    /// </summary>
    public class OutfitsFnsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("outfits-fns");

        private static OutfitInputs InputsAt(int i) => OutfitInputs.From(Golden["inputs"][i]["inputs"]);

        private static object Tiers(ChoicesOfTier[] tiers) => Array.ConvertAll(tiers, each => new object[] { each.Tier, each.Choices });

        private static object OrUndefined(double? x) => x.HasValue ? (object)x.Value : OutfitsFixture.Undefined;

        [Test]
        public void ThePrivateConstantsAreTheSourceTexts()
        {
            DataNode c = Golden["constants"];
            DataNode gauntlets = c["gauntlets"];
            string[] keys = Outfits.GauntletsKeys();
            Assert.That(keys.Length, Is.EqualTo(gauntlets.Count));
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.That(keys[i], Is.EqualTo(gauntlets[i][0].Text()));
                Assert.That(Outfits.GauntletsOf(keys[i]), Is.EqualTo(gauntlets[i][1].Text()));
            }
            Match(Outfits.HelmSlotMinKg, c["helmSlotMinKg"], "HELM_SLOT_MIN_KG");
            Match(Outfits.HelmSlotBodyKg, c["helmSlotBodyKg"], "HELM_SLOT_BODY_KG");
            Match(Outfits.HeelSoleBelowAnkle, c["heelSoleBelowAnkle"], "HEEL_SOLE_BELOW_ANKLE");
            Match(Outfits.FootPerMetre, c["footPerMetre"], "FOOT_PER_METRE");
            var memo = new OutfitsMemo();
            Match(memo.NoProtection, c["noProtection"], "NO_PROTECTION");
            Match(memo.NoHelmet, c["noHelmet"], "NO_HELMET");
        }

        [Test]
        public void TheMemosHoldWhatTheSourcesDo()
        {
            var tally = new KitTally();
            DataNode memo = Golden["memo"];
            for (int i = 0; i < memo.Count; i++) MatchMemo(Resolve(memo[i]["name"].Text()), memo[i]["value"], memo[i]["name"].Text(), tally);
            Report("memos", tally);
        }

        [Test]
        public void EveryFunctionOfAMansInputs()
        {
            var tally = new KitTally();
            DataNode rows = Golden["byInputs"];
            Assert.That(rows.Count, Is.EqualTo(Golden["inputs"].Count));
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string name = row["name"].Text();
                Assert.That(Golden["inputs"][i]["name"].Text(), Is.EqualTo(name));
                OutfitInputs inputs = InputsAt(i);
                Expect(() => Outfits.OutfitOf(T, Memo, inputs), row["outfitOf"], name + " outfitOf");
                Expect(() => Outfits.GearTraits(T, M, Memo, inputs), row["gearTraits"], name + " gearTraits", tally);
                if (!row.Has("factionOf")) continue;
                Expect(() => Outfits.FactionOf(T, Memo, inputs), row["factionOf"], name + " factionOf");
                Expect(() => Outfits.HelmSlotOf(T, Memo, inputs), row["helmSlotOf"], name + " helmSlotOf");
                Expect(() => Outfits.HelmCardOf(T, Memo, inputs), row["helmCardOf"], name + " helmCardOf", tally);
                Expect(() => Outfits.WornCard(T, Memo, inputs), row["wornCard"], name + " wornCard", tally);
                if (row.Has("wornCard90")) Expect(() => Outfits.WornCard(T, Memo, inputs, 90), row["wornCard90"], name + " wornCard 90", tally);
                Expect(() => Outfits.ArmSlotPiecesOf(T, Memo, inputs), row["armSlotPieces"], name + " armSlotPieces", tally);
                Expect(() => Outfits.ArmSlotOf(T, inputs), row["armSlotOf"], name + " armSlotOf");
                Expect(() => Outfits.HelmetNameOf(T, Memo, inputs), row["helmetNameOf"], name + " helmetNameOf");
                Expect(() => Outfits.UnderArmourOf(T, Memo, inputs), row["underArmourOf"], name + " underArmourOf");
                Expect(() => Outfits.GlovedFists(T, Memo, inputs), row["glovedFists"], name + " glovedFists");
            }
            Report("gearTraits, helmCardOf, wornCard, armSlotPieces", tally);
            TestContext.Out.WriteLine("known gaps met so far (cover.arms, look.armor.arms): " + KnownGaps);
        }

        [Test]
        public void TheHelmOfEveryDesign()
        {
            var tally = new KitTally();
            DataNode rows = Golden["helmEvery"];
            Assert.That(rows.Count, Is.GreaterThan(300));
            int carded = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = row["kind"].Text();
                double design = SimFiles.Double(row["design"]);
                string where = "helm " + kind + "/" + row["design"].Text();
                OutfitInputs Inputs() => new OutfitInputs
                {
                    Outfit = new OutfitChoice().Put("kind", "boxing").Put("design", 0.0).Put("helm", new KitRef(kind, design)),
                };
                Expect(() => Outfits.OutfitOf(T, Memo, Inputs()), row["outfitOf"], where + " outfitOf");
                Expect(() => Outfits.GearTraits(T, M, Memo, Inputs()), row["gearTraits"], where + " gearTraits", tally);
                Expect(() => Outfits.HelmSlotOf(T, Memo, Inputs()), row["helmSlotOf"], where + " helmSlotOf");
                Expect(() => Outfits.HelmCardOf(T, Memo, Inputs()), row["helmCardOf"], where + " helmCardOf", tally);
                Expect(() => Outfits.HelmetNameOf(T, Memo, Inputs()), row["helmetNameOf"], where + " helmetNameOf");
                Expect(() => Outfits.WornCard(T, Memo, Inputs()), row["wornCard"], where + " wornCard", tally);
                if (row["helmCardOf"].Has("r") && !row["helmCardOf"]["r"].IsNull) carded++;
            }
            Assert.That(carded, Is.GreaterThan(250), "designs with a head piece");
            Report("the helm of every design", tally);
        }

        private static OutfitInputs SlotBase(string name)
        {
            DataNode bases = Golden["slotBases"];
            for (int i = 0; i < bases.Count; i++) if (bases[i]["name"].Text() == name) return OutfitInputs.From(bases[i]["inputs"]);
            throw new ArgumentException(name);
        }

        [Test]
        public void SetHelmSlotAndSetArmSlotWriteTheOutfit()
        {
            foreach (string group in new[] { "setHelmSlot", "setArmSlot" }) // js-for-of
            {
                DataNode rows = Golden[group];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    OutfitInputs inputs = SlotBase(row["base"].Text());
                    string key = Str(row["key"]);
                    string where = group + " " + row["base"].Text() + " " + (key ?? "undefined");
                    if (group == "setHelmSlot") Outfits.SetHelmSlot(T, Memo, inputs, key);
                    else Outfits.SetArmSlot(T, Memo, inputs, key);
                    Match(inputs.Outfit, row["outfit"], where);
                }
            }
        }

        [Test]
        public void EveryFunctionOfAKind()
        {
            DataNode rows = Golden["byKind"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = Str(row["kind"]);
                string where = kind ?? "undefined";
                Expect(() => Outfits.FinishOptions(T, kind), row["finishOptions"], where + " finishOptions");
                Expect(() => Outfits.HeadgearOptions(T, kind), row["headgearOptions"], where + " headgearOptions");
                Expect(() => Outfits.DefaultHeadgear(T, kind), row["defaultHeadgear"], where + " defaultHeadgear");
                Expect(() => Outfits.OutfitSets(T, Memo, kind), row["outfitSets"], where + " outfitSets");
                if (row["outfitSetsSame"].IsBool) Assert.That(ReferenceEquals(Outfits.OutfitSets(T, Memo, kind), Outfits.OutfitSets(T, Memo, kind)), Is.EqualTo(row["outfitSetsSame"].Bool()), where);
            }
        }

        [Test]
        public void EveryFunctionOfADesign()
        {
            var tally = new KitTally();
            DataNode rows = Golden["byDesign"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = row["kind"].Text();
                double design = SimFiles.Double(row["design"]);
                string where = kind + "/" + row["design"].Text();
                Expect(() => Outfits.SetOfDesign(T, Memo, kind, design), row["setOfDesign"], where + " setOfDesign");
                Expect(() => Outfits.ArmPieceOf(T, Memo, kind, design), row["armPieceOf"], where + " armPieceOf", tally);
                if (row["armPieceSame"].IsBool) Assert.That(ReferenceEquals(Outfits.ArmPieceOf(T, Memo, kind, design), Outfits.ArmPieceOf(T, Memo, kind, design)), Is.EqualTo(row["armPieceSame"].Bool()), where);
                Expect(() => Outfits.ArmSlotOpen(T, Memo, kind, design), row["armSlotOpen"], where + " armSlotOpen");
                Expect(() => Outfits.GauntletOf(JsObj.At(T.Outfits.Outfits[kind].Designs, design)), row["gauntletOf"], where + " gauntletOf");
            }
            Report("armPieceOf", tally);
        }

        [Test]
        public void EveryFunctionOfASet()
        {
            var tally = new KitTally();
            DataNode rows = Golden["bySet"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = row["kind"].Text();
                string key = Str(row["key"]);
                string where = kind + "/" + (key ?? "undefined");
                Expect(() => Outfits.SetSpec(T, Memo, kind, key), row["setSpec"], where + " setSpec");
                Expect(() => OrUndefined(Outfits.FirstDesignOf(T, Memo, kind, key)), row["firstDesignOf"], where + " firstDesignOf");
                Expect(() => Outfits.SetCard(T, Memo, kind, key), row["setCard"], where + " setCard", tally);
                Expect(() => Outfits.SetCard(T, Memo, kind, key, 60), row["setCard60"], where + " setCard 60", tally);
            }
            Expect(() => Outfits.SetSpec(T, Memo, "nope", "own"), Golden["setSpecUnknownKind"], "setSpec of no outfit");
            Report("setCard", tally);
        }

        [Test]
        public void TheChoicesAndTheSetsOnOffer()
        {
            Expect(() => Outfits.PickableSets(T, Memo), Golden["pickableSets"], "pickableSets");
            Expect(() => Outfits.HelmChoices(T, Memo), Golden["helmChoices"], "helmChoices");
            Expect(() => Outfits.ArmChoices(T, Memo), Golden["armChoices"], "armChoices");
            Assert.That(ReferenceEquals(Outfits.HelmChoices(T, Memo), Outfits.HelmChoices(T, Memo)), Is.EqualTo(Golden["choicesSame"]["helm"].Bool()));
            Assert.That(ReferenceEquals(Outfits.ArmChoices(T, Memo), Outfits.ArmChoices(T, Memo)), Is.EqualTo(Golden["choicesSame"]["arm"].Bool()));
            Expect(() => Tiers(Outfits.HelmChoicesByTier(T, Memo)), Golden["helmChoicesByTier"], "helmChoicesByTier");
            Expect(() => Tiers(Outfits.ArmChoicesByTier(T, Memo)), Golden["armChoicesByTier"], "armChoicesByTier");
            // (The memos' lists are not the callers' to change.)
            Assert.That(Outfits.HelmChoices(T, Memo) is SlotChoice[], Is.False, "helmChoices hands out a read-only list");
            Assert.That(Outfits.OutfitSets(T, Memo, "knight") is KitSet[], Is.False, "outfitSets hands out a read-only list");
        }

        [Test]
        public void FamilyKindsRandomColorsAndRandomDesign()
        {
            DataNode families = Golden["familyKinds"];
            for (int i = 0; i < families.Count; i++)
            {
                string family = Str(families[i]["family"]);
                Match(Outfits.FamilyKinds(T, family), families[i]["r"], "familyKinds " + (family ?? "undefined"));
            }
            DataNode rows = Golden["random"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = row["kind"].Text();
                double seed = SimFiles.Double(row["seed"]);
                string where = kind + " seed " + row["seed"].Text();
                Rng colours = Rng.Seeded(seed);
                Expect(() => Outfits.RandomColors(T, kind, colours), row["colours"], where + " randomColors");
                Match(colours.Next(), row["coloursAfter"], where + " randomColors' draws");
                DataNode designs = row["designs"];
                for (int s = 0; s < designs.Count; s++)
                {
                    string sex = Str(designs[s]["sex"]);
                    Rng random = Rng.Seeded(seed);
                    Expect(() => Outfits.RandomDesign(T, kind, random, sex), designs[s], where + " randomDesign " + (sex ?? "null"));
                    Match(random.Next(), designs[s]["after"], where + " randomDesign's draws");
                }
            }
        }

        /// <summary>A golden heels argument: a table's own (by name), a literal, or none.</summary>
        private static OutfitDesignFeetHeels HeelsOf(DataNode n)
        {
            if (n.IsNull || IsUndefined(n)) return null;
            if (n.Has("=")) return (OutfitDesignFeetHeels)Resolve(n["="].Text());
            return OutfitDesignFeetHeels.JsLiteral(Entries(n));
        }

        /// <summary>A golden guard argument of armourTier: a literal, or none.</summary>
        private static OutfitGuard GuardOf(DataNode n) => n.IsNull || IsUndefined(n) ? null : OutfitGuard.JsLiteral(Entries(n));

        [Test]
        public void FootCoversFinishesHeelsTiersLayersAndColours()
        {
            DataNode feet = Golden["footCoverOf"];
            for (int i = 0; i < feet.Count; i++) Expect(() => Outfits.FootCoverOf(T, Str(feet[i]["kind"])), feet[i], "footCoverOf " + (Str(feet[i]["kind"]) ?? "undefined"));

            DataNode finishes = Golden["withFinish"];
            for (int i = 0; i < finishes.Count; i++)
            {
                DataNode row = finishes[i];
                OutfitChoice outfit = OutfitOf(row["outfit"]);
                string before = outfit == null ? null : JsObj.Json(outfit);
                string where = "withFinish " + row["field"].Text() + " " + (Str(row["value"]) ?? "undefined") + " over " + (before ?? "nothing");
                Expect(() => Outfits.WithFinish(outfit, row["field"].Text(), Str(row["value"])), row, where);
                Assert.That(outfit == null ? null : JsObj.Json(outfit), Is.EqualTo(before), where + ": the outfit given is kept");
                Assert.That(row["inputKept"].Bool(), Is.True);
            }

            var tally = new KitTally();
            DataNode heels = Golden["heels"];
            for (int i = 0; i < heels.Count; i++)
            {
                OutfitDesignFeetHeels given = HeelsOf(heels[i]["heels"]);
                string where = "heels " + i;
                Expect(() => Outfits.HeelFooting(T, given), heels[i]["footing"], where + " heelFooting");
                DataNode lifts = heels[i]["lift"];
                for (int h = 0; h < lifts.Count; h++)
                {
                    double height = SimFiles.Double(lifts[h]["height"]);
                    Expect(() => Outfits.HeelLift(given, height), lifts[h], where + " heelLift " + lifts[h]["height"].Text(), tally);
                }
            }
            Report("heelLift", tally);

            DataNode tiers = Golden["armourTier"];
            var choices = new Dictionary<string, string>();
            IReadOnlyList<SlotChoice> helms = Outfits.HelmChoices(T, Memo), arms = Outfits.ArmChoices(T, Memo);
            for (int i = 0; i < helms.Count; i++) choices[helms[i].Key] = helms[i].Tier;
            for (int i = 0; i < arms.Count; i++) choices[arms[i].Key] = arms[i].Tier;
            for (int i = 0; i < tiers.Count; i++)
            {
                DataNode row = tiers[i];
                if (row.Has("choice"))
                {
                    Assert.That(choices[row["choice"].Text()], Is.EqualTo(row["r"].Text()), "the tier of " + row["choice"].Text());
                    continue;
                }
                OutfitGuard guard = GuardOf(row["guard"]);
                string stuff = Str(row["stuff"]);
                Expect(() => Outfits.ArmourTier(guard, stuff), row, "armourTier " + i);
            }

            var layered = new KitTally();
            DataNode layers = Golden["layered"];
            for (int i = 0; i < layers.Count; i++)
            {
                DataNode row = layers[i];
                OutfitSpec spec = Outfits.SetSpec(T, Memo, row["kind"].Text(), row["key"].Text());
                string layerKey = Str(row["layer"]);
                UnderArmourSpec layer = layerKey == null ? null : T.Outfits.UnderArmour[layerKey];
                bool spread = row["spread"].Bool();
                // (The golden spreads NO_PROTECTION read anew from the source text: a fresh one here too, not the world's.)
                OutfitProtection noProtection = new OutfitsMemo().NoProtection;
                OutfitProtection protection = !spread ? spec.Protection
                    : spec.Protection != null ? OutfitProtection.JsSpread(noProtection, spec.Protection) : OutfitProtection.JsWith(noProtection);
                string where = "layeredProtection " + row["kind"].Text() + "/" + row["key"].Text() + " " + (layerKey ?? "none") + (spread ? " spread" : "");
                // (A kit with no protection at all: the JS hands back its `undefined`.)
                Expect(() => (object)Outfits.LayeredProtection(T, protection, layer) ?? OutfitsFixture.Undefined, row, where, layered);
            }
            Report("layeredProtection", layered);

            DataNode colours = Golden["resolveColor"];
            for (int i = 0; i < colours.Count; i++)
                Match(Outfits.ResolveColor(Str(colours[i]["value"]), Str(colours[i]["corner"])), colours[i]["r"], "resolveColor " + i);
        }

        private static string Grid(Func<double, double, bool> torn)
        {
            var bits = new System.Text.StringBuilder();
            for (int i = 0; i <= 20; i++)
                for (int j = 0; j <= 24; j++)
                    bits.Append(torn(i / 20.0, -Math.PI + j * 2 * Math.PI / 24) ? '1' : '0');
            return bits.ToString();
        }

        [Test]
        public void TheRags()
        {
            var tally = new KitTally();
            DataNode rows = Golden["rags"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                OutfitChoice outfit = OutfitOf(row["outfit"]);
                RagsPlain tear = Outfits.RagTear(T, outfit);
                string where = "rags " + i;
                Match(tear, row["tear"], where + " ragTear");
                Assert.That(Grid((u, angle) => Outfits.RagTorn(T, tear, u, angle)), Is.EqualTo(row["torn"].Text()), where + " ragTorn");
                string[] sides = { "l", "r" };
                for (int s = 0; s < 2; s++)
                {
                    string side = sides[s];
                    Assert.That(Grid((t, angle) => Outfits.RagSleeveTorn(T, tear, side, t, angle)), Is.EqualTo(row["sleeve"][s].Text()), where + " ragSleeveTorn " + side);
                    Assert.That(Grid((t, angle) => Outfits.RagHemTorn(T, tear, side, t, angle)), Is.EqualTo(row["hem"][s].Text()), where + " ragHemTorn " + side);
                }
                Match(Outfits.RagStrips(T, tear), row["strips"], where + " ragStrips", tally);
            }
            Report("ragStrips", tally);
        }
    }
}
