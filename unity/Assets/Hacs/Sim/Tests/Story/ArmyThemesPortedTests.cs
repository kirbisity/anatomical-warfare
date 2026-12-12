// test/armythemes.test.js (slice B3-S2), its seven cases: the same battles, seeds (seededRandom(7), 1, 2, 3), assertions and tolerances. An army's colours
// are colour only: every man the same with them and without. `deepEqual` is by value over the table record (JsPlain.Sorted); `physical` is the body's
// mass, gear and protection as buildBody has them, by value; the look's colours are read off the outfit's look (outfits.js outfitOf) by path.
// What waits on another lane is Inconclusive naming it: armythemes.js factionThemes and FACTION_THEMES/ARMY_THEMES as functions and tables (the C#
// ArmyThemes holds themedMan, battleThemes, themedSides, hslOf and sameLook only), and the levels whose cast scenarios.js has and the C# Scenarios does
// not yet (B6a/B6d: a NotPortedException from BattleOf).
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class ArmyThemesPortedTests
    {
        private static Tables T => StoryBattleFixture.T;
        private static readonly Lazy<ArmyThemes> Themes = new Lazy<ArmyThemes>(() => new ArmyThemes(T, ArmyThemesTables.Load()));
        private static readonly Lazy<Scenarios> Levels = new Lazy<Scenarios>(() => new Scenarios(T, StoryBattleFixture.Cast.Value, ScenariosTables.Load(), Themes.Value));
        private static readonly MemoTables Memo = new MemoTables();

        // What a theme writes, all of it colour: taken off, a themed man is the man he was.
        private static readonly string[] ColourFields = { "paint", "colors", "tint", "banner", "crest", "badge", "sash", "theme", "handColors" };

        private static string WithoutColour(BodyInputs inputs)
        {
            BodyInputs clone = BodyInputsClone.Of(inputs);
            BodyOutfit outfit = BodyOutfit.JsWith(clone.Outfit);
            foreach (string key in ColourFields) outfit.JsDelete(key);
            BodyInputs bare = BodyInputs.JsWith(clone, ("outfit", outfit));
            bare.JsDelete("standardColour");
            return JsPlain.Sorted(bare);
        }

        /// <summary>A man's body as physics has it: his mass and what he carries, how his kit guards him, its metal and gaps.</summary>
        private static string Physical(BodyInputs inputs)
        {
            BodyModel body = Bodies.BuildBody(T, T.Moves, Memo, BodyInputsClone.Of(inputs));
            GearTraits gear = body.Gear;
            return new StringBuilder().Append(JsPlain.Sorted(body.MassKg)).Append('|').Append(JsPlain.Sorted(body.GearKg)).Append('|').Append(JsPlain.Sorted(gear.ExtraMass)).Append('|')
                .Append(JsPlain.Sorted(gear.Protection)).Append('|').Append(JsPlain.Sorted(gear.Metal)).Append('|').Append(JsPlain.Sorted(gear.Under)).Append('|')
                .Append(JsPlain.Sorted(gear.Cover)).Append('|').Append(JsPlain.Sorted(gear.HandCover)).Append('|').Append(JsPlain.Sorted(gear.Helmet)).Append('|')
                .Append(JsPlain.Sorted(gear.Gaps)).Append('|').Append(JsPlain.Sorted(gear.Mounted)).ToString();
        }

        private static readonly HashSet<string> Paintable = new HashSet<string> { "armor.cloth", "armor.cloth2", "armor.lace", "armor.cord", "head.tassel", "head.coif", "head.trim", "top.color", "bottom.color" };
        private static readonly HashSet<string> ClothCoats = new HashSet<string> { "escaupil", "ichcahuipilli", "dolama", "uncu", "uncuChecks", "deel", "mongolDeel" };
        private static readonly HashSet<string> FeltCaps = new HashSet<string> { "bork" };

        private static void ColourPaths(TableRecord look, string path, Dictionary<string, string> into)
        {
            if (look == null) return;
            foreach (string key in look.Keys)
            {
                if (look.IsUndefined(key)) continue;
                object value = look.Get(key);
                string at = path.Length > 0 ? path + "." + key : key;
                if (value is string text && text.StartsWith("#", StringComparison.Ordinal)) into[at] = text;
                else if (value is TableRecord nested) ColourPaths(nested, at, into);
            }
        }

        private static OutfitDesign LookOf(BodyInputs inputs) => Outfits.OutfitOf(T, Memo, inputs).Look;

        private static string KindOf(TableRecord look, string key) => look?.Get(key) is TableRecord part && part.Has("kind") ? part.Get("kind") as string : null;

        private static void AssertOnlyCloth(BodyInputs themed, BodyInputs plain, string where)
        {
            var before = new Dictionary<string, string>();
            var after = new Dictionary<string, string>();
            OutfitDesign plainLook = LookOf(plain);
            ColourPaths(plainLook, "", before);
            ColourPaths(LookOf(themed), "", after);
            string armour = KindOf(plainLook, "armor"), head = KindOf(plainLook, "head");
            foreach (var entry in after)
            {
                if (before.TryGetValue(entry.Key, out string was) && was == entry.Value) continue;
                bool allowed = Paintable.Contains(entry.Key) || (entry.Key == "armor.color" && armour != null && ClothCoats.Contains(armour)) || (entry.Key == "head.color" && head != null && FeltCaps.Contains(head));
                Assert.That(allowed, Is.True, where + ": " + entry.Key + " " + (before.TryGetValue(entry.Key, out string b) ? b : "undefined") + " -> " + entry.Value);
            }
            // A Japanese kit's lacquer (the tint) goes on lacquered armour only, never on bare iron or polished steel.
            string lacquer = themed.Outfit?.Tint?.Armor;
            if (!string.IsNullOrEmpty(lacquer) && lacquer != plain.Outfit?.Tint?.Armor)
            {
                before.TryGetValue("armor.color", out string own);
                var (_, sat, light) = ArmyThemes.HslOf(own);
                // (Steel and bare iron are greys of some lightness: a polished plate, a tōsei's russet-free iron.)
                Assert.That(!(sat < 0.18 && light > 0.2), Is.True, where + ": lacquer over " + own);
            }
        }

        private static CastSides CastOf(string key, bool themes, double seed)
        {
            ScenarioLevel level = Levels.Value.BattleOf(key, themes);
            return level.Cast(Rng.Seeded(seed));
        }

        /// <summary>:55 every battle's men are the same with their armies' colours and without: kit, armour, mass, protection, weapons, numbers.</summary>
        [Test]
        public void EveryBattlesMenAreTheSameWithTheirArmiesColoursAndWithoutKitArmourMassProtectionWeaponsNumbers()
        {
            var waiting = new List<string>();
            int checkedLevels = 0;
            foreach (var entry in ScenariosTables.Load().Tables["SCENARIOS"].Members) // js-for-of
            {
                string key = entry.Key;
                CastSides themed, plain;
                try
                {
                    if (Levels.Value.BattleOf(key, true).Cast == null) continue;
                    themed = CastOf(key, true, 7);
                    plain = CastOf(key, false, 7);
                }
                catch (NotPortedException e)
                {
                    waiting.Add(key + ": " + e.Message);
                    continue;
                }
                checkedLevels++;
                foreach (string corner in plain.Corners)
                {
                    Assert.That(themed[corner].Count, Is.EqualTo(plain[corner].Count), key + " " + corner + ": numbers");
                    for (int index = 0; index < plain[corner].Count; index++)
                    {
                        BodyInputs inputs = themed[corner][index];
                        string where = key + " " + corner + " #" + index + " " + inputs.Outfit?.Kind;
                        Assert.That(WithoutColour(inputs), Is.EqualTo(WithoutColour(plain[corner][index])), where);
                        Assert.That(Physical(inputs), Is.EqualTo(Physical(plain[corner][index])), where + ": body");
                        AssertOnlyCloth(inputs, plain[corner][index], where);
                    }
                }
            }
            Assert.That(checkedLevels, Is.GreaterThan(0));
            if (waiting.Count > 0) Assert.Inconclusive(waiting.Count + " levels' casts are not ported yet (scenarios.js SCENARIOS.*.cast: B6a/B6d), the " + checkedLevels + " ported checked: " + string.Join("; ", waiting));
        }

        /// <summary>:70 the story battles likewise.</summary>
        [Test]
        public void TheStoryBattlesLikewise()
        {
            string waits = null;
            foreach (string id in StorySetupProofTests.Ids)
            {
                LevelPlain themes = Themes.Value.BattleThemes("story:" + id, null);
                if (themes == null) continue;
                StoryBattle battle = StoryBattleFixture.Battle(id);
                StorySetup setup;
                try
                {
                    // storyNewLife(1): the story's own first life.
                    JsValue life = StoryBattleFixture.Kit.Value.Life.NewLife(JsValue.Null, 1, StoryBattleFixture.Chapters.Value.StoryFamily, StoryBattleFixture.Chapters.Value.StoryHero);
                    setup = battle.Setup(life, 1);
                }
                catch (NotPortedException e)
                {
                    waits = id + ": " + e.Message;
                    continue;
                }
                for (int index = 0; index < setup.Fighters.Count; index++)
                {
                    StoryFighter plain = setup.Fighters[index];
                    BodyInputs themed = Themes.Value.ThemedMan(plain.Inputs, themes[plain.Corner]);
                    string where = "story " + id + " #" + index + " " + themed.Outfit?.Kind;
                    Assert.That(WithoutColour(themed), Is.EqualTo(WithoutColour(plain.Inputs)), where);
                    Assert.That(Physical(themed), Is.EqualTo(Physical(plain.Inputs)), where + ": body");
                    AssertOnlyCloth(themed, plain.Inputs, where);
                }
            }
            if (waits != null) Assert.Inconclusive("waits on B7 (Pyongyang's setup) after the other battles passed: " + waits);
        }

        /// <summary>:89 the sides can be told apart: the Ming red, the Japanese black under white sashimono, the banners without a red one.</summary>
        [Test]
        public void TheSidesCanBeToldApartTheMingRedTheJapaneseBlackUnderWhiteSashimonoTheBannersWithoutARedOne()
        {
            var waiting = new List<string>();
            try
            {
                CastSides pyongyang = CastOf("pyongyang", true, 1);
                BodyInputs brigandine = pyongyang["red"].Find(i => i.Outfit.Kind == "mingBrigandine");
                Assert.That(Themes.Value.SameLook("mingRed", "mingRed"), Is.True);
                string cloth = LookOf(brigandine).Armor.Cloth;
                Assert.That(cloth.Length > 1 && (cloth[1] == '9' || cloth[1] == 'a'), Is.True, "a red coat");
                foreach (BodyInputs inputs in pyongyang["blue"]) Assert.That(inputs.Outfit.Banner, Is.EqualTo("#ece5d3"), "a white sashimono");
            }
            catch (NotPortedException e) { waiting.Add(e.Message); }
            try
            {
                foreach (BodyInputs inputs in CastOf("sarhu", true, 1)["blue"])
                {
                    string cloth = LookOf(inputs).Armor.Cloth;
                    int r = Convert.ToInt32(cloth.Substring(1, 2), 16), g = Convert.ToInt32(cloth.Substring(3, 2), 16), b = Convert.ToInt32(cloth.Substring(5, 2), 16);
                    Assert.That(!(r > 140 && g < 70 && b < 70), Is.True, "a red banner coat at Sarhu: " + cloth);
                }
            }
            catch (NotPortedException e) { waiting.Add(e.Message); }
            try
            {
                CastSides agincourt = CastOf("agincourt", true, 1);
                Assert.That(agincourt["blue"].TrueForAll(i => i.Outfit.Badge?.Color == "#b3161b"), Is.True, "the red cross on every Englishman");
                Assert.That(agincourt["red"].TrueForAll(i => i.Outfit.Badge?.Color == "#ece5d3"), Is.True, "the white cross on every Frenchman");
            }
            catch (NotPortedException e) { waiting.Add(e.Message); }
            if (waiting.Count > 0) Assert.Inconclusive("a level's cast is not ported yet (scenarios.js SCENARIOS.*.cast: B6a/B6d; pyongyang also B7): " + string.Join("; ", waiting));
        }

        /// <summary>:106 a unit's native dress and the steel are left as they are: the garrison's own clothes, the Qi elite infantry's, the iron men.</summary>
        [Test]
        public void AUnitsNativeDressAndTheSteelAreLeftAsTheyAreTheGarrisonsOwnClothesTheQiEliteInfantrysTheIronMen()
        {
            var waiting = new List<string>();
            foreach (string key in new[] { "sarhu", "zeelandia", "wokou", "qiJiguang" })
            {
                CastSides cast, plain;
                try
                {
                    cast = CastOf(key, true, 3);
                    plain = CastOf(key, false, 3);
                }
                catch (NotPortedException e)
                {
                    waiting.Add(key + ": " + e.Message);
                    continue;
                }
                foreach (string corner in cast.Corners)
                    for (int index = 0; index < cast[corner].Count; index++)
                    {
                        BodyInputs inputs = cast[corner][index];
                        if (Array.IndexOf(new[] { "mingGarrison", "mingEliteInfantry", "mingElite", "ronin" }, inputs.Outfit.Kind) < 0) continue;
                        Assert.That(JsPlain.Sorted(inputs), Is.EqualTo(JsPlain.Sorted(plain[corner][index])), key + " " + inputs.Outfit.Kind);
                    }
            }
            if (waiting.Count > 0) Assert.Inconclusive("a level's cast is not ported yet (scenarios.js SCENARIOS.*.cast: B6a/B6d): " + string.Join("; ", waiting));
        }

        /// <summary>:119 a colour picked by hand is never painted over.</summary>
        [Test]
        public void AColourPickedByHandIsNeverPaintedOver()
        {
            Assert.Inconclusive("not representable in C#: `outfit.handColors` (armythemes.js:375 themedMan's hand-picked colours) is no key of BodyOutfit (ArmyThemes.cs:177), so no man can carry it (lane B6d / C4 body census)");
        }

        /// <summary>:128 a custom battle's blue side wears its alternate where the two mains would look alike.</summary>
        [Test]
        public void ACustomBattlesBlueSideWearsItsAlternateWhereTheTwoMainsWouldLookAlike()
        {
            Assert.Inconclusive("waits on armythemes.js factionThemes, FACTION_THEMES and ARMY_THEMES (the C# ArmyThemes holds themedMan, battleThemes, themedSides, hslOf and sameLook only: lane B6d)");
        }

        /// <summary>:139 themed twice is themed once.</summary>
        [Test]
        public void ThemedTwiceIsThemedOnce()
        {
            // (battleOf(key).cast is the themed cast: the men each wear their theme already; themedMan(inputs, [inputs.outfit.theme]) leaves them.)
            CastSides themed;
            try { themed = CastOf("agincourt", true, 2); }
            catch (NotPortedException e) { Assert.Inconclusive("agincourt's cast is not ported yet (scenarios.js SCENARIOS.agincourt.cast: B6a/B6d): " + e.Message); return; }
            foreach (string corner in themed.Corners)
                foreach (BodyInputs inputs in themed[corner])
                {
                    BodyInputs again = Themes.Value.ThemedMan(inputs, LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(inputs.Outfit.Theme) }));
                    Assert.That(JsPlain.Sorted(again), Is.EqualTo(JsPlain.Sorted(inputs)));
                }
        }
    }
}
