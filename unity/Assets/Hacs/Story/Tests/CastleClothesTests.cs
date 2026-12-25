using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Game.Frames;
using Hacs.Game;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>The clothes of Dunnottar's people of 1652 (outfits scots*): every design is read by the game's own reader, weighs what its pieces weigh, and stands and fights for a second.</summary>
    public class CastleClothesTests
    {
        private static BodyInputs Man(Tables t, string kind, double design) =>
            BodyInputs.JsWith(BodyInputsClone.Of(t.Body.Presets["knight"]), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design))));

        [Test]
        public void TheScreenIsToldWhatTheStorysPeopleWear()
        {
            // (the screen's record of a man is his inputs walked key by key: what is dressed without its keys is drawn in the default trunks)
            Tables t = StoryFiles.Tables;
            BodyInputs man = StoryCast.Dressed(LevelPresets.Preset(t, "forgerTobin"), "scotsFolk", 0, "longsword", "Ewan Mill");
            var said = JsWalk.Members(man).ToDictionary(m => m.Key, m => m.Value);
            Assert.That(said["name"], Is.EqualTo("Ewan Mill"));
            Assert.That(JsWalk.Plain(said["style"]), Is.EqualTo("longsword"));
            Assert.That(JsWalk.Items(said["accessories"]), Is.Empty);
            var outfit = JsWalk.Members((Hacs.Sim.TableRecord)said["outfit"]).ToDictionary(m => m.Key, m => m.Value);
            Assert.That(outfit["kind"], Is.EqualTo("scotsFolk"));
            Assert.That(outfit["design"], Is.EqualTo(0));
        }

        [Test]
        public void EwanIsAManOfThirtyWithBrownHair()
        {
            Tables t = StoryFiles.Tables;
            BodyInputs man = StoryCast.Player(t, StoryLevel.Load(StoryFiles.Content, "dunnottar").Settings);
            var said = JsWalk.Members(man).ToDictionary(m => m.Key, m => m.Value);
            Assert.That(said["age"], Is.EqualTo(30));
            var look = JsWalk.Members((Hacs.Sim.TableRecord)said["look"]).ToDictionary(m => m.Key, m => JsWalk.Plain(m.Value));
            Assert.That(look["hairColor"], Is.EqualTo("#33241a"));
            Assert.That(HrplHeaderRecords.LookSkinHex((Hacs.Sim.TableRecord)said["look"]), Is.EqualTo(0x85593f));
            Assert.That(look["facialHair"], Is.EqualTo("shortBeard"));
            Assert.That(look["faceColor"], Is.EqualTo(look["skinColor"]), "his face is of one skin with his hands");
        }

        [TestCase("scotsFolk", 10)]
        [TestCase("scotsGarrison", 10)]
        [TestCase("scotsBuff", 3)]
        [TestCase("scotsPike", 4)]
        [TestCase("scotsHarness", 1)]
        [TestCase("scotsBranks", 1)]
        public void EveryDesignIsReadAndWorn(string kind, int designs)
        {
            Tables t = StoryFiles.Tables;
            OutfitSpec spec = t.Outfits.Outfits[kind];
            Assert.That(spec.Designs.Length, Is.EqualTo(designs));
            for (int d = 0; d < designs; d++)
            {
                string at = kind + "." + d;
                var memo = new MemoTables();
                BodyInputs man = Man(t, kind, d);
                GearTraits gear = Outfits.GearTraits(t, t.Moves, memo, man);
                WornLoad load = Outfits.WornLoadOf(t, memo, man, gear);
                Assert.That(load == null ? 0 : load.Carried + load.Share.Sum(), Is.EqualTo(gear.ExtraMass).Within(1e-9), at);
                Assert.That(t.ArmourBuild.Has(spec.Designs[d].Armor.Kind), Is.True, at);
                World world = Hacs.Sim.Engine.Sim.CreateWorld(t, new List<WorldEntry> { new WorldEntry { Inputs = man, Corner = "red" }, new WorldEntry { Inputs = Man(t, kind, d), Corner = "blue" } }, WorldContent.Load(t).Given(new WorldOptions { Seed = 1 }));
                for (int i = 0; i < 120; i++) Hacs.Sim.Engine.Sim.Step(world, 1.0 / 120);
                Console.WriteLine(at + " " + spec.Designs[d].Armor.Kind + " " + gear.ExtraMass.ToString("F2") + " of his weight, trunk " + Arms.ProtectionAt(t, gear, "trunk", 0.6).Stuff);
            }
        }
    }
}
