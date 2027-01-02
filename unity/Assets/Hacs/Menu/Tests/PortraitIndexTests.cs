using System.IO;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The portrait sheets' index (GameAssets/portraits/index.json, src/portraits.js portraitFor): where each man's picture lies.</summary>
    public class PortraitIndexTests
    {
        private static PortraitIndex Index() =>
            PortraitIndex.FromJson(File.ReadAllText(Path.Combine(TestData.Directory, "..", "..", "GameAssets", "portraits", "index.json")));

        [Test]
        public void TheIndex_HoldsTheTwoSheetsMen_EachInTheCellItsPositionSays()
        {
            PortraitIndex index = Index();
            // (the web's 423; 12-25 the Green Standard's brigandine set; 12-26 the seven sets that had no portrait)
            Assert.That(index.Counts, Is.EqualTo((431, 144)));
            Assert.That(index.TryCell(PortraitIndex.SetKey("greenStandard", "brigandine"), out PortraitCell last), Is.True);
            Assert.That((last.Large, last.Column, last.Row), Is.EqualTo((false, 9, 23)));
            // 'maximilian' is the second man of the card sheet's first row (the card sheet is preferred where a man is in both)
            Assert.That(index.TryCell("maximilian", out PortraitCell cell), Is.True);
            Assert.That(cell.Large, Is.True);
            Assert.That(cell.Width, Is.EqualTo(300));
            Assert.That(cell.Height, Is.EqualTo(380));
            Assert.That(cell.Columns, Is.EqualTo(12));
            Assert.That(cell.Rows, Is.EqualTo(12));
            Assert.That((cell.Column, cell.Row), Is.EqualTo((1, 0)));
        }

        [Test]
        public void ARankOrASet_IsInTheSmallSheet_AtItsCell_AndAManInNeitherHasNone()
        {
            PortraitIndex index = Index();
            Assert.That(index.TryCell("rank:legion/legionary", out PortraitCell rank), Is.True);
            Assert.That(rank.Large, Is.False);
            Assert.That((rank.Width, rank.Height, rank.Columns, rank.Rows), Is.EqualTo((64, 80, 18, 24)));
            Assert.That(index.TryCell(PortraitIndex.SetKey("knight", "sallet"), out PortraitCell set), Is.True);
            Assert.That(set.Column, Is.InRange(0, 17));
            Assert.That(set.Row, Is.InRange(0, 23));
            Assert.That(index.TryCell("nobody", out _), Is.False);
            Assert.That(index.TryCell(null, out _), Is.False);
        }

        [Test]
        public void ARanksKey_IsItsUnitsArmyAndRank_WhateverItsStyle()
        {
            Assert.That(PortraitIndex.RankKey("legion.legionary.sword"), Is.EqualTo("rank:legion/legionary"));
            Assert.That(PortraitIndex.RankKey("legion.legionary"), Is.EqualTo("rank:legion/legionary"));
            Assert.That(PortraitIndex.RankKey("plate"), Is.Null);
        }
    }
}
