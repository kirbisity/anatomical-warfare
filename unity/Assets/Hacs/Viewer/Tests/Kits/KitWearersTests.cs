using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Who wears which kit (<see cref="KitWearers"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitWearersTests
    {
        private static KitWearers Table() => new KitWearers(new Dictionary<string, string> { { "mingElite/0", "Ming" }, { "knight/0@plate", "Knight" }, { "knight/*@plate", "Knight" }, { "tosei/2@sekigahara", "Samurai" } });

        [Test]
        public void AnOutfitsEntryHoldsAnywhere()
        {
            KitWearers table = Table();
            Assert.That(table.Of("mingElite", 0), Is.EqualTo("Ming"));
            Assert.That(table.Of("mingElite", 1), Is.Null);
            table.Fight("tumu");
            Assert.That(table.Of("mingElite", 0), Is.EqualTo("Ming"));
        }

        [Test]
        public void ACardsKitIsItsOwnMansOnly()
        {
            KitWearers table = Table();
            Assert.That(table.Of("knight", 0), Is.Null, "no fight");
            table.Fight("agincourt");
            Assert.That(table.Of("knight", 0), Is.Null, "the same outfit in a battle");
            table.Fight(red: "plate", blue: "tosei");
            Assert.That(table.Of("knight", 3, 0), Is.EqualTo("Knight"), "in whichever design the dice gave him");
            Assert.That(table.Of("knight", 3, 1), Is.Null, "the other corner");
            table.Fight(red: "plate", redChosen: true);
            Assert.That(table.Of("knight", 3, 0), Is.Null, "an armour the player picked is the one he sees");
            Assert.That(table.Of("knight", 0, 0), Is.EqualTo("Knight"));
            table.Fight();
            Assert.That(table.Of("knight", 0, 0), Is.Null, "the next fight has forgotten it");
        }

        [Test]
        public void ABattlesKitIsThatBattlesOnly()
        {
            KitWearers table = Table();
            table.Fight("sekigahara");
            Assert.That(table.Of("tosei", 2), Is.EqualTo("Samurai"));
            Assert.That(table.Of("tosei", 3), Is.Null);
            table.Fight("mohi");
            Assert.That(table.Of("tosei", 2), Is.Null);
        }
    }
}
