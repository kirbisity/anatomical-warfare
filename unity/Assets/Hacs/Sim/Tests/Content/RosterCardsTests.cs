// Slice B6c: the whole roster from its data (RosterCards, gen-roster.mjs) against what C9a's Roster builds line for line for the four
// entries the flagship duels name: the same title and the same inputs, key for key in their order. And the counts and order the source has.
using Hacs.Content;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class RosterCardsTests
    {
        [Test]
        public void TheFourEntriesC9aBuildsAreTheDatasOwn_KeyForKey()
        {
            var built = new Roster(FactionsTests.T, RosterTables.Load(null));
            for (int i = 0; i < built.Warriors.Count; i++)
            {
                RosterEntry entry = built.Warriors[i];
                RosterCard card = FactionsTests.R.Warrior(entry.Key);
                Assert.That(card, Is.Not.Null, entry.Key);
                Assert.That(card.Title, Is.EqualTo(entry.Title), entry.Key + ": title");
                Assert.That(JsPlain.Of(card.Inputs), Is.EqualTo(JsPlain.Of(entry.Inputs)), entry.Key + ": inputs");
            }
        }

        [Test]
        public void TheRosterHasEveryWarriorAndCardInTheSourcesOrder()
        {
            // (roster.js at 515af919: 134 warriors, sorted heaviest armour first, and 143 cards; the Bascinet Knight, Unity's own, makes one more of each.)
            Assert.That(FactionsTests.R.Warriors.Count, Is.EqualTo(135));
            Assert.That(FactionsTests.R.Cards.Count, Is.EqualTo(144));
            Assert.That(FactionsTests.R.CardsOf("knights")[0].Faction, Is.EqualTo("england"), "an old key is the faction it stands for now");
            // The boxer's outfit holds undefined (`outfit: changes.outfit ?? base.outfit`, PRESETS.heavy has none): a key, last, undefined.
            RosterCard boxer = FactionsTests.R.Warrior("boxer");
            Assert.That(boxer.Inputs.Has("outfit") && boxer.Inputs.IsUndefined("outfit"), "boxer.inputs.outfit holds undefined");
        }
    }
}
