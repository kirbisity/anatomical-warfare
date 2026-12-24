using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>The Deadliest Warrior picker (menu.js versus): regions, factions and flagships read from the content, the stars, and Keep as the only way a fighter is saved.</summary>
    public class VersusPickerTests
    {
        private static GameContent Content => SetupFixture.Content;
        private static VersusFighters Fighters => VersusFighters.Of(Content);
        private static VersusPicker Picker => VersusPicker.Of(Fighters);

        [Test]
        public void EveryTab_HasAMark_ACellOfTheEmblemSheetOrFailingThatAGlyph_AndEveryFactionAColourForThePreview()
        {
            Emblems emblems = Emblems.FromJson(SetupFixture.ReadMenuData("emblems.json"));
            int cells = 0;
            foreach (PickerRegion region in Picker.Regions)
            {
                bool cell = emblems.TryCell("region:" + region.Key, out _, out _);
                cells += cell ? 1 : 0;
                Assert.That(cell || !string.IsNullOrEmpty(region.Glyph), Is.True, "region " + region.Key);
                foreach (PickerFaction faction in region.Factions)
                {
                    bool own = emblems.TryCell(faction.Key, out _, out _);
                    cells += own ? 1 : 0;
                    Assert.That(own || !string.IsNullOrEmpty(faction.Glyph), Is.True, "faction " + faction.Key);
                    Assert.That(Picker.Faction(faction.Key).Colour, Does.StartWith("#"), faction.Key);
                }
            }
            Assert.That(cells, Is.GreaterThan(0), "the sheet marks some tabs");
        }

        [Test]
        public void RegionsAndFactions_AreTheContentsOwn_InItsOrder_WithoutThoseWithNoCards()
        {
            var expected = new List<string>();
            foreach (string region in Content.Factions.RegionKeys)
            {
                bool any = false;
                foreach (string polity in Content.Factions.PolitiesIn(region)) any |= Content.Roster.CardsOf(polity).Count > 0;
                if (any) expected.Add(region);
            }
            var got = new List<string>();
            foreach (PickerRegion region in Picker.Regions)
            {
                got.Add(region.Key);
                var factions = new List<string>();
                foreach (string polity in Content.Factions.PolitiesIn(region.Key)) if (Content.Roster.CardsOf(polity).Count > 0) factions.Add(polity);
                var shown = new List<string>();
                foreach (PickerFaction faction in region.Factions) { shown.Add(faction.Key); Assert.That(faction.Region, Is.EqualTo(region.Key)); }
                Assert.That(shown, Is.EqualTo(factions), region.Key);
                Assert.That(region.Label, Is.Not.Empty);
                Assert.That(region.Colour, Does.StartWith("#"));
            }
            Assert.That(got, Is.EqualTo(expected));
            Assert.That(got.Count, Is.GreaterThan(1));
        }

        [Test]
        public void EveryFactionsCards_AreTheRostersCardsOf_AndOpenOnTheFlagshipElseTheFirst()
        {
            int flagships = 0;
            foreach (PickerRegion region in Picker.Regions)
                foreach (PickerFaction faction in region.Factions)
                {
                    List<RosterCard> cards = Content.Roster.CardsOf(faction.Key);
                    Assert.That(faction.Cards.Count, Is.EqualTo(cards.Count), faction.Key);
                    int opening = 0;
                    for (int i = 0; i < cards.Count; i++)
                    {
                        Assert.That(faction.Cards[i].Key, Is.EqualTo(cards[i].Key), faction.Key);
                        Assert.That(faction.Cards[i].Flagship, Is.EqualTo(cards[i].Flagship));
                    }
                    for (int i = cards.Count - 1; i >= 0; i--) if (cards[i].Flagship) { opening = i; flagships++; }
                    Assert.That(faction.Opening, Is.EqualTo(opening), faction.Key);
                }
            Assert.That(flagships, Is.GreaterThan(0), "some faction names a flagship");
        }

        [Test]
        public void TheCornersStartOnTheWebsFactions_AndEnglandOpensOnItsFlagship()
        {
            VersusPicker picker = Picker;
            Assert.That(picker.StartFactions, Is.EqualTo(Content.Roster.VersusStart));
            foreach (string key in picker.StartFactions) Assert.That(picker.Faction(key), Is.Not.Null, key);
            var corner = new PickerCorner(picker, picker.StartFactions[0]);
            Assert.That(new PickerCorner(picker, picker.StartFactions[1]).Faction.Key, Is.EqualTo("japanese"));
            Assert.That(corner.Faction.Key, Is.EqualTo("england"));
            Assert.That(corner.At, Is.EqualTo(corner.Faction.Opening));
            Assert.That(corner.Card.Key, Is.EqualTo(corner.Faction.Cards[corner.Faction.Opening].Key));
        }

        [Test]
        public void TurningWraps_AFactionPressedOpensOnItsFlagship_ARegionOnItsFirstFaction()
        {
            var corner = new PickerCorner(Picker, "england");
            int count = corner.Faction.Cards.Count;
            corner.Turn(-corner.At - 1);
            Assert.That(corner.At, Is.EqualTo(count - 1));
            corner.Turn(1);
            Assert.That(corner.At, Is.EqualTo(0));
            Assert.That(corner.PickRegion(corner.Region.Key), Is.False, "the open region does nothing");
            PickerRegion other = Picker.Regions[0].Key == corner.Region.Key ? Picker.Regions[1] : Picker.Regions[0];
            Assert.That(corner.PickRegion(other.Key), Is.True);
            Assert.That(corner.Faction.Key, Is.EqualTo(other.Factions[0].Key));
            Assert.That(corner.At, Is.EqualTo(other.Factions[0].Opening));
        }

        [Test]
        public void MostRosterFighters_AreFoundInSomeFactionsCards()
        {
            VersusFighters fighters = Fighters;
            var corner = new PickerCorner(VersusPicker.Of(fighters), "england");
            int missing = 0;
            foreach (FighterOption option in fighters.Fighters)
            {
                if (!corner.PickWarrior(option.Key)) { missing++; continue; }
                Assert.That(corner.Card.Key == option.Key || corner.Card.Unit == option.Key, Is.True, option.Key);
            }
            Assert.That(missing, Is.LessThan(fighters.Fighters.Count / 4));
        }

        [Test]
        public void Stars_AreOnePlusTheBandsTheRatingReaches_FromTheContentsBands()
        {
            IReadOnlyList<double> bands = Content.Roster.StarBands;
            Assert.That(bands.Count, Is.EqualTo(4));
            Assert.That(Content.Roster.StarsOf(null), Is.EqualTo(0));
            Assert.That(Content.Roster.StarsOf(0), Is.EqualTo(0));
            Assert.That(Content.Roster.StarsOf(bands[0] - 0.1), Is.EqualTo(1));
            Assert.That(Content.Roster.StarsOf(bands[0]), Is.EqualTo(2));
            Assert.That(Content.Roster.StarsOf(bands[3]), Is.EqualTo(5));
            Assert.That(VersusPicker.StarLine(3), Is.EqualTo("★★★☆☆"));
            Assert.That(VersusPicker.StarLine(0), Is.Empty);
            int rated = 0;
            foreach (PickerCard card in Picker.Faction("england").Cards)
            {
                double? rating = Content.Roster.RatingOf(Content.Roster.CardByKey(card.Key).Inputs);
                Assert.That(card.Stars, Is.EqualTo(Content.Roster.StarsOf(rating)), card.Key);
                if (card.Stars > 0) { rated++; Assert.That(card.Rating, Is.Not.Empty); }
            }
            Assert.That(rated, Is.GreaterThan(0));
        }

        [Test]
        public void ThePicksRatingAndStars_AreThoseOfHisInputs_AKeptFighterIncluded()
        {
            VersusFighters fighters = Fighters;
            VersusPicker picker = VersusPicker.Of(fighters);
            int plate = fighters.IndexOf("plate");
            FighterPick roster = FighterPick.Roster(plate);
            Assert.That(picker.Rating(roster), Is.EqualTo(Content.Roster.RatingOf(Content.Warrior("plate"))));
            Assert.That(picker.Stars(roster), Is.GreaterThan(0));
            FighterPick kept = FighterPick.Kept(fighters.Saved(plate));
            Assert.That(picker.Stars(kept), Is.EqualTo(picker.Stars(roster)));
            Assert.That(picker.RatingText(kept), Is.EqualTo(picker.RatingText(roster)).And.Not.Empty);
        }

        [Test]
        public void AnAdjustedFighter_IsNotSaved_OnlyKeepSavesHim()
        {
            VersusFighters fighters = Fighters;
            string stored = null;
            MyFighters mine = fighters.Saves(() => stored, text => stored = text);
            var corner = new PickerCorner(VersusPicker.Of(fighters), "england");
            FighterPick adjusted = FighterPick.Kept(fighters.Saved(fighters.IndexOf("plate")));
            corner.Adjust(adjusted);
            Assert.That(corner.Custom, Is.SameAs(adjusted));
            Assert.That(corner.Adjusted, Is.True);
            Assert.That(corner.Choice, Is.SameAs(adjusted));
            Assert.That(mine.Names().Count, Is.EqualTo(0), "adjusting keeps nothing");
            Assert.That(stored, Is.Null.Or.Empty);
            string name = corner.Keep(mine, corner.Choice);
            Assert.That(name, Is.Not.Null);
            Assert.That(mine.Names(), Is.EqualTo(new[] { name }));
            corner.Turn(1);
            Assert.That(corner.Custom, Is.Null, "turning the carousel puts the roster's card back");
            // the card's picture is his while only his arms differ, and not another man's
            Assert.That(corner.OnCard, Is.True);
            corner.Adjust(adjusted);
            Assert.That(corner.OnCard, Is.True, "the card's man with other arms");
            corner.PickKept(adjusted);
            Assert.That(corner.OnCard, Is.False, "a kept man");
            corner.Adjust(adjusted);
            Assert.That(corner.OnCard, Is.False, "a kept man with other arms");
            Assert.That(mine.Names().Count, Is.EqualTo(1));
        }

        [Test]
        public void ACardOfAFactionsOwnLook_FightsAsThatLook_NotAsThePlainUnit()
        {
            VersusPicker picker = Picker;
            int looks = 0;
            foreach (PickerRegion region in picker.Regions)
                foreach (PickerFaction faction in region.Factions)
                    foreach (PickerCard card in faction.Cards)
                        if (card.Look && looks++ < 5)
                        {
                            FighterPick pick = picker.PickOf(card);
                            Assert.That(pick.IsSaved, Is.True, card.Key);
                            Assert.That(pick.Saved.Title, Is.EqualTo(card.Title));
                        }
            Assert.That(looks, Is.GreaterThan(0));
        }

        [Test]
        public void TheWornArmour_IsFoundAsItsCard()
        {
            VersusFighters fighters = Fighters;
            VersusPicker picker = VersusPicker.Of(fighters);
            ArmourCard card = picker.ArmourOf(FighterPick.Roster(fighters.IndexOf("plate")));
            Assert.That(card, Is.Not.Null);
            Assert.That(card.Name, Is.Not.Empty);
        }
    }
}
