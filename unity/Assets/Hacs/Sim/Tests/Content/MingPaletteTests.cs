// The owner's Ming tiers (12-23 for the colours, 12-25 for the gear): every Ming unit's coat in its class's palette (armythemes.json BRIGANDINE_PALETTES); the low (garrison) in a
// padded coat with no iron anywhere; the middle (the brigandine foot) in an iron douli and the torso brigandine with at most a short sleeve of it; the high (the elite foot) in that, hat and all, with
// split skirts and a neck curtain; the elite in the full set (matching tassets, steel bibo and bifu, the chest mirror, the jiandingkui with its red plume). The side's theme never dyes
// a coat out of its palette; plum only on a man who leads.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class MingPaletteTests
    {
        private static Tables T => FactionsTests.T;
        private static readonly ArmyThemes Themes = new ArmyThemes(FactionsTests.T, ArmyThemesTables.Load());
        private const string Steel = "#a8b0b8";

        /// <summary>The roster's Ming units in a brigandine kit (Koxinga's iron men, roster ironMan*, wear scale under an iron face: no palette rules them).</summary>
        private static List<RosterCard> MingUnits()
        {
            var units = new List<RosterCard>();
            for (int i = 0; i < FactionsTests.R.Warriors.Count; i++)
            {
                RosterCard w = FactionsTests.R.Warriors[i];
                if (w.Faction == "ming" && w.Inputs.Outfit.Kind != "ironMan") units.Add(w);
            }
            return units;
        }

        /// <summary>The designs of a kit a man is dealt at random (Outfits.RandomDesign's: `picked`, else those not Level Mode's, special or chosen).</summary>
        private static List<int> Dealt(OutfitSpec spec)
        {
            var dealt = new List<int>();
            if (spec.Picked != null) { for (int i = 0; i < spec.Picked.Length; i++) dealt.Add((int)spec.Picked[i]); return dealt; }
            for (int i = 0; i < spec.Designs.Length; i++)
            {
                OutfitDesign d = spec.Designs[i];
                if (!(d.LevelOnly == true || d.Special == true || d.Chosen == true)) dealt.Add(i);
            }
            return dealt;
        }

        private static int[] Rgb(string hex)
        {
            Assert.That(hex, Does.Match("^#[0-9a-fA-F]{6}$"), "a colour: " + hex);
            int v = Convert.ToInt32(hex.Substring(1), 16);
            return new[] { (v >> 16) & 255, (v >> 8) & 255, v & 255 };
        }

        /// <summary>Whether <paramref name="hex"/> lies in one of <paramref name="set"/>'s ranges (each channel between the range's ends).</summary>
        private static bool InSet(string hex, DataNode set)
        {
            int[] c = Rgb(hex);
            for (int r = 0; r < set.Count; r++)
            {
                int[] a = Rgb(set[r]["from"].Text()), b = Rgb(set[r]["to"].Text());
                bool inside = true;
                for (int i = 0; i < 3; i++) inside &= c[i] >= Js.Min(a[i], b[i]) && c[i] <= Js.Max(a[i], b[i]);
                if (inside) return true;
            }
            return false;
        }

        private static bool Listed(string hex, DataNode list)
        {
            for (int i = 0; i < list.Count; i++) if (string.Equals(list[i].Text(), hex, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The tiers under the elite.</summary>
        private static bool Regular(DataNode palette) => palette["class"].Text() != "elite";

        /// <summary>What a man of a tier under the elite may wear: no steel on an arm and no plate below the elbow; plates and thigh skirts by his tier.</summary>
        private static void InTier(DataNode palette, OutfitDesign d, string at)
        {
            string tier = palette["class"].Text();
            DataNode armour = T.LeafBody.ArmorKinds.Kind(d.Armor.Kind);
            Assert.That(armour, Is.Not.Null, at + " is drawn");
            Assert.That(armour.Has("trunk"), at + ": the torso coat");
            Assert.That(Lames(armour.Has("upperArm") ? armour["upperArm"] : null), Is.False, at + ": no steel arms");
            ArmourBuild build = T.ArmourBuild.Of(d.Armor.Kind);
            // (the musketeer has guards of leather there, photograph 39)
            Assert.That(build.At(ArmourPlace.Forearm)?.Metal ?? "leather", Is.EqualTo("leather"), at + ": no iron on the forearm");
            Assert.That(Lames(armour.Has("forearm") ? armour["forearm"] : null), Is.False, at + ": no lames on the forearm");
            Assert.That(build.At(ArmourPlace.Hand), Is.Null, at);
            Assert.That(build.At(ArmourPlace.Shank), Is.Null, at);
            Assert.That(build.At(ArmourPlace.Neck) != null, Is.EqualTo(tier == "high"), at + ": the neck curtain is the high tier's");
            bool iron = false;
            for (int i = 0; i < ArmourPlace.Count; i++) iron |= build.At(i)?.Mm > 0;
            Assert.That(iron, Is.EqualTo(tier != "low"), at + ": iron in it, or none");
            string helmet = palette["gear"]["helmet"].IsNull ? null : palette["gear"]["helmet"].Text();
            if (helmet == null) Assert.That(d.Head.Kind, Is.EqualTo("clothWrap"), at + ": a cloth on his head, no iron");
            else Assert.That(d.Head.Design, Is.EqualTo(helmet), at + ": an iron helmet of his tier");
        }

        private static List<int> DesignsOf(RosterCard unit)
        {
            OutfitSpec spec = T.Outfits.Outfits[unit.Inputs.Outfit.Kind];
            List<int> designs = Dealt(spec);
            int own = (int)(unit.Inputs.Outfit.Design ?? 0);
            if (!designs.Contains(own)) designs.Add(own);
            return designs;
        }

        [Test]
        public void EveryMingUnit_IsInAPaletteClass_AndEachDesignItCanWearHasItsCoatAndTunicInThatClass()
        {
            List<RosterCard> units = MingUnits();
            Assert.That(units.Count, Is.GreaterThanOrEqualTo(12), "the roster's Ming brigandine units");
            for (int u = 0; u < units.Count; u++)
            {
                RosterCard unit = units[u];
                string kind = unit.Inputs.Outfit.Kind;
                DataNode palette = Themes.PaletteOf(kind);
                Assert.That(palette, Is.Not.Null, unit.Key + " (" + kind + ") is in a palette class");
                OutfitSpec spec = T.Outfits.Outfits[kind];
                List<int> designs = DesignsOf(unit);
                for (int i = 0; i < designs.Count; i++)
                {
                    OutfitDesign d = spec.Designs[designs[i]];
                    string at = unit.Key + " " + kind + "." + designs[i] + " (" + d.Label + ")";
                    Assert.That(InSet(d.Armor.Cloth, palette["coat"]), at + ": coat " + d.Armor.Cloth + " in the " + palette["class"].Text() + " palette");
                    if (Regular(palette)) Assert.That(Listed(d.Top.Color, palette["tunic"]), at + ": tunic " + d.Top.Color + " madder or off-white");
                }
            }
        }

        [Test]
        public void TheTiersUnderTheElite_WearNoSteelArms_AndEachItsOwnGear()
        {
            List<RosterCard> units = MingUnits();
            int regulars = 0;
            for (int u = 0; u < units.Count; u++)
            {
                RosterCard unit = units[u];
                DataNode palette = Themes.PaletteOf(unit.Inputs.Outfit.Kind);
                if (!Regular(palette)) continue;
                regulars++;
                OutfitSpec spec = T.Outfits.Outfits[unit.Inputs.Outfit.Kind];
                List<int> designs = DesignsOf(unit);
                for (int i = 0; i < designs.Count; i++)
                {
                    OutfitDesign d = spec.Designs[designs[i]];
                    string at = unit.Key + " " + d.Armor.Kind;
                    InTier(palette, d, at);
                }
                TableMap<OutfitGuard> regions = spec.Protection?.Regions;
                Assert.That(regions == null || !(regions.ContainsKey("UpperArm") || regions.ContainsKey("Forearm") || regions.ContainsKey("lForearm")), unit.Key + ": no arm armour figures");
            }
            Assert.That(regulars, Is.GreaterThan(0));
        }

        [Test]
        public void Garrison_WearsNoIronOnItsHead()
        {
            OutfitSpec spec = T.Outfits.Outfits["mingGarrison"];
            List<int> dealt = Dealt(spec);
            for (int i = 0; i < dealt.Count; i++)
            {
                OutfitDesignHead head = spec.Designs[dealt[i]].Head;
                Assert.That(head.Kind, Is.EqualTo("clothWrap"), "garrison design " + dealt[i]);
            }
        }

        /// <summary>Whether a slot holds steel lames anywhere (a piece's paint `{ lames, base }`, in a list of pieces or a `{ l, r }`).</summary>
        private static bool Lames(DataNode slot)
        {
            if (slot == null) return false;
            if (slot.IsObject) return slot.Has("lames") || (slot.Has("l") && Lames(slot["l"])) || (slot.Has("r") && Lames(slot["r"]));
            if (!slot.IsArray) return false;
            for (int i = 0; i < slot.Count; i++) if (Lames(slot[i])) return true;
            return false;
        }

        /// <summary>Whether a skirt is cut from the coat's cloth (its piece's paint, or its first piece's, has `base: "cloth"`).</summary>
        private static bool ClothSkirt(DataNode slot)
        {
            if (slot == null || !slot.IsArray || slot.Count == 0) return false;
            if (slot[0].IsArray) return ClothSkirt(slot[0]);
            return slot.Count > 3 && slot[3].IsObject && slot[3].Has("base") && slot[3]["base"].Text() == "cloth";
        }

        [Test]
        public void EliteUnits_WearTheFullSet_MatchingTassetsSteelArmsMirrorAndAPlumedSpireHelmet()
        {
            List<RosterCard> units = MingUnits();
            int elites = 0;
            for (int u = 0; u < units.Count; u++)
            {
                RosterCard unit = units[u];
                DataNode palette = Themes.PaletteOf(unit.Inputs.Outfit.Kind);
                if (Regular(palette)) continue;
                elites++;
                DataNode gear = palette["gear"];
                OutfitSpec spec = T.Outfits.Outfits[unit.Inputs.Outfit.Kind];
                List<int> designs = DesignsOf(unit);
                for (int i = 0; i < designs.Count; i++)
                {
                    OutfitDesign d = spec.Designs[designs[i]];
                    string at = unit.Key + " " + d.Armor.Kind + " (" + d.Label + ")";
                    DataNode armour = T.LeafBody.ArmorKinds.Kind(d.Armor.Kind);
                    Assert.That(armour, Is.Not.Null, at + " is drawn");
                    Assert.That(armour.Has("trunk"), at + ": the torso brigandine");
                    Assert.That(ClothSkirt(armour.Has("skirt") ? armour["skirt"] : null), at + ": tassets cut from the coat");
                    Assert.That(Lames(armour.Has("upperArm") ? armour["upperArm"] : null), at + ": bibo (steel shoulder and upper-arm lames)");
                    Assert.That(Lames(armour.Has("forearm") ? armour["forearm"] : null), at + ": bifu (steel forearm lames)");
                    Assert.That(string.Equals(d.Armor.Color, gear["armGuards"].Text(), StringComparison.OrdinalIgnoreCase) && d.Armor.Color.ToLowerInvariant() == Steel, at + ": the steel " + Steel);
                    Assert.That(armour.Has("mirrors"), at + ": the huxinjing");
                    Assert.That(d.Head.Kind == "mingHelm" && d.Head.Design == gear["helmet"].Text(), at + ": a jiandingkui");
                    Assert.That(string.Equals(d.Head.Tassel, gear["plume"].Text(), StringComparison.OrdinalIgnoreCase), at + ": its red plume");
                }
            }
            Assert.That(elites, Is.GreaterThan(0));
        }

        private static string CoatOf(BodyInputs man)
        {
            OutfitWorn worn = Outfits.OutfitOf(T, new MemoTables(), man);
            return worn.Look.Armor.Cloth;
        }

        private static LevelPlain ThemeList(string key) => LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(key) });

        [Test]
        public void ThemedMingMen_KeepTheirCoatsInPalette_InToneAcrossTheRange_AndOnlyOneWhoLeadsWearsPlum()
        {
            string[] themes = { "mingRed", "mingDark", "konishi" };
            List<RosterCard> units = MingUnits();
            for (int u = 0; u < units.Count; u++)
            {
                RosterCard unit = units[u];
                DataNode palette = Themes.PaletteOf(unit.Inputs.Outfit.Kind);
                for (int t = 0; t < themes.Length; t++)
                {
                    var tones = new HashSet<string>();
                    for (int m = 0; m < 16; m++)
                    {
                        BodyInputs man = BodyInputs.JsWith(unit.Inputs, ("name", "Man " + Js.NumberToString(m)), ("heightCm", 160.0 + m));
                        string coat = CoatOf(Themes.ThemedMan(man, ThemeList(themes[t])));
                        Assert.That(InSet(coat, palette["coat"]), unit.Key + " in " + themes[t] + ": " + coat + " in the " + palette["class"].Text() + " palette");
                        tones.Add(coat);
                    }
                    Assert.That(tones.Count, Is.GreaterThanOrEqualTo(3), unit.Key + " in " + themes[t] + ": not one flat tone");
                    BodyInputs leader = BodyInputs.JsWith(unit.Inputs, ("name", "Captain"), ("leads", true));
                    string led = CoatOf(Themes.ThemedMan(leader, ThemeList(themes[t])));
                    if (palette.Has("officer")) Assert.That(InSet(led, palette["officer"]), unit.Key + " led in " + themes[t] + ": plum " + led);
                    else Assert.That(InSet(led, palette["coat"]), unit.Key + " led in " + themes[t] + ": still in palette " + led);
                }
            }
        }

        [Test]
        public void MingDarkTellsItsSideBySash_AndNoMingThemeDyesACoat()
        {
            DataNode all = ArmyThemesTables.Load().Tables["ARMY_THEMES"];
            string[] keys = { "mingRed", "mingDark" };
            for (int k = 0; k < keys.Length; k++)
            {
                DataNode kinds = all[keys[k]]["kinds"];
                string[] ming = { "mingGarrison", "mingBrigandine", "mingEliteInfantry", "mingElite", "mingIronLamellar" };
                for (int i = 0; i < ming.Length; i++)
                {
                    Assert.That(kinds.Has(ming[i]), keys[k] + " dresses " + ming[i]);
                    DataNode paint = kinds[ming[i]]["paint"];
                    Assert.That(paint.Has("armor.cloth") || paint.Has("armor.cloth2"), Is.False, keys[k] + "." + ming[i] + " leaves the coat to the palette");
                }
            }
            Assert.That(all["mingDark"]["every"]["sash"].Text(), Does.StartWith("#"), "mingDark's men wear a sash");
        }
        // ---- by outfit kind (not only the roster's units: the scenarios' horsemen, the levels' casts, the Last Gate's garrison) -------------------------

        /// <summary>Every Ming outfit kind a cast, a scenario or the roster dresses a man in: each must be ruled by a palette class (the owner's rule 12-23).</summary>
        private static readonly string[] MingKinds = { "mingGarrison", "mingBrigandine", "mingEliteInfantry", "mingElite", "mingIronLamellar" };

        [Test]
        public void EveryMingOutfitKind_IsRuledByAPaletteClass()
        {
            for (int i = 0; i < MingKinds.Length; i++)
            {
                Assert.That(T.Outfits.Outfits.ContainsKey(MingKinds[i]), MingKinds[i] + " is an outfit");
                Assert.That(Themes.PaletteOf(MingKinds[i]), Is.Not.Null, MingKinds[i] + " is in a palette class");
            }
            Assert.That(Regular(Themes.PaletteOf("mingIronLamellar")), Is.False, "the Liaodong horse (heavy cavalry) is elite");
        }

        [Test]
        public void EveryDealtDesignOfEveryMingKind_HasItsCoatInItsClass_AndTheClassGear()
        {
            for (int k = 0; k < MingKinds.Length; k++)
            {
                string kind = MingKinds[k];
                DataNode palette = Themes.PaletteOf(kind);
                DataNode gear = palette["gear"];
                OutfitSpec spec = T.Outfits.Outfits[kind];
                List<int> designs = Dealt(spec);
                Assert.That(designs.Count, Is.GreaterThan(0), kind + " deals designs");
                for (int i = 0; i < designs.Count; i++)
                {
                    OutfitDesign d = spec.Designs[designs[i]];
                    string at = kind + "." + designs[i] + " (" + d.Label + ")";
                    Assert.That(InSet(d.Armor.Cloth, palette["coat"]), at + ": coat " + d.Armor.Cloth);
                    DataNode armour = T.LeafBody.ArmorKinds.Kind(d.Armor.Kind);
                    Assert.That(armour, Is.Not.Null, at + " is drawn");
                    if (Regular(palette))
                    {
                        Assert.That(Listed(d.Top.Color, palette["tunic"]), at + ": tunic " + d.Top.Color);
                        InTier(palette, d, at);
                    }
                    else
                    {
                        Assert.That(d.Armor.Color.ToLowerInvariant(), Is.EqualTo(Steel), at + ": steel arm guards");
                        Assert.That(ClothSkirt(armour.Has("skirt") ? armour["skirt"] : null) && Lames(armour.Has("upperArm") ? armour["upperArm"] : null)
                            && Lames(armour.Has("forearm") ? armour["forearm"] : null) && armour.Has("mirrors"), at + ": the full set");
                        Assert.That(d.Head.Kind == "mingHelm" && d.Head.Design == gear["helmet"].Text() && string.Equals(d.Head.Tassel, gear["plume"].Text(), StringComparison.OrdinalIgnoreCase), at + ": jiandingkui, red plume");
                    }
                }
            }
        }

        /// <summary>The roles a kit part is painted in (the last element of its piece, or of each piece of a list of pieces).</summary>
        private static void RolesOf(DataNode slot, List<string> into)
        {
            if (slot == null || !slot.IsArray || slot.Count == 0) return;
            if (slot[0].IsArray) { for (int i = 0; i < slot.Count; i++) RolesOf(slot[i], into); return; }
            DataNode last = slot[slot.Count - 1];
            if (last.IsString) into.Add(last.Text());
        }

        [Test]
        public void TheRegularVest_PaintsItsBeltAndTassels_OnlyInTheCoatOrTheTunic()
        {
            DataNode vest = T.LeafBody.ArmorKinds.Kind("mingVest");
            var roles = new List<string>();
            RolesOf(vest["belt"], roles);
            RolesOf(vest["tassels"], roles);
            Assert.That(roles.Count, Is.GreaterThan(0));
            for (int i = 0; i < roles.Count; i++) Assert.That(roles[i], Is.EqualTo("cloth").Or.EqualTo("top"), "a vest piece in role " + roles[i]);
        }

        [Test]
        public void TheEliteArmGuards_AreDrawnInTheSteelRole_NotItsDarkerShade()
        {
            DataNode elite = T.LeafBody.ArmorKinds.Kind("mingElite");
            foreach (string part in new[] { "upperArm", "forearm" })
            {
                DataNode slot = elite[part];
                var stack = new List<DataNode> { slot };
                int lames = 0;
                while (stack.Count > 0)
                {
                    DataNode n = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);
                    if (n.IsArray) { for (int i = 0; i < n.Count; i++) stack.Add(n[i]); }
                    else if (n.IsObject && n.Has("lames")) { lames++; Assert.That(n["base"].Text(), Is.EqualTo("steel"), part + " lames in the steel role (#a8b0b8 itself)"); }
                }
                Assert.That(lames, Is.GreaterThan(0), part);
            }
        }

        [Test]
        public void AnArmysCommander_WearsTheEliteSet_AndPlum_WhateverHisMenWear()
        {
            string[] levels = { "pyongyang", "sarhu", "nanjing", "tumu", "byeokjegwan" };
            string[] leaders = { "Li Rusong", "Du Song", "Gan Hui", "Zhu Qizhen, the Zhengtong Emperor", "Li Rusong" };
            for (int l = 0; l < levels.Length; l++)
            {
                CastSides cast = OrdersTool.Levels.BattleOf(levels[l]).Cast(Rng.Seeded(3));
                BodyInputs leader = null;
                foreach (BodyInputs man in cast["red"]) if (man.Leads == true && man.Name == leaders[l]) leader = man;
                Assert.That(leader, Is.Not.Null, levels[l] + ": " + leaders[l] + " leads");
                DataNode palette = Themes.PaletteOf(leader.Outfit.Kind);
                Assert.That(palette != null && !Regular(palette), levels[l] + ": " + leaders[l] + " in an elite kit, not " + leader.Outfit.Kind);
                string coat = CoatOf(leader);
                Assert.That(InSet(coat, palette["officer"]), levels[l] + ": " + leaders[l] + " in plum, not " + coat);
            }
        }

    }
}
