using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The emblem sheet's layout and each war's emblems (emblems.json, from src/emblems.js and emblems-data.js).</summary>
    public class EmblemsTests
    {
        private static Emblems Load() => Emblems.FromJson(TestData.Read("emblems.json"));

        [Test]
        public void TheSheetIsEightColumnsOf96PixelCells()
        {
            Emblems emblems = Load();
            Assert.That(emblems.CellSize, Is.EqualTo(96));
            Assert.That(emblems.Columns, Is.EqualTo(8));
            Assert.That((emblems.SheetWidth, emblems.SheetHeight), Is.EqualTo((768, 480)));
        }

        [Test]
        public void ACellIsFoundByItsPlaceInTheSheetsKeyList()
        {
            Emblems emblems = Load();
            // emblems-data.js keys, in order: region-europe 0, england 1, france 2 ... romans 9, ... japanese 15
            Assert.That(emblems.TryCell("england", out int x, out int y), Is.True);
            Assert.That((x, y), Is.EqualTo((96, 0)), "index 1: column 1, row 0");
            Assert.That(emblems.TryCell("romans", out x, out y), Is.True);
            Assert.That((x, y), Is.EqualTo((96, 96)), "index 9: column 1, row 1");
            Assert.That(emblems.TryCell("japanese", out x, out y), Is.True);
            Assert.That((x, y), Is.EqualTo((7 * 96, 96)), "index 15: column 7, row 1");
        }

        [Test]
        public void ACellsUvCountsFromTheSheetsBottom_AndARegionHasOneToo()
        {
            Emblems emblems = Load();
            Assert.That(emblems.TryUv("england", out float u, out float v, out float w, out float h), Is.True);
            Assert.That(u, Is.EqualTo(96f / 768f).Within(1e-6f));
            Assert.That(v, Is.EqualTo(1f - 96f / 480f).Within(1e-6f), "row 0 is the sheet's top, so its uv starts one cell below the top");
            Assert.That((w, h), Is.EqualTo((96f / 768f, 96f / 480f)));
            Assert.That(emblems.TryUv("region:nonHistorical", out _, out _, out _, out _), Is.True);
            Assert.That(emblems.TryUv("nobody", out _, out _, out _, out _), Is.False);
        }

        [Test]
        public void EveryEmblemAWarNamesHasACell()
        {
            Emblems emblems = Load();
            foreach (War war in TestData.Catalog().Wars())
                foreach (string key in war.Emblems)
                    Assert.That(emblems.TryCell(key, out _, out _), Is.True, war.Key + " " + key);
            Assert.That(emblems.TryCell("nobody", out _, out _), Is.False);
            Assert.That(emblems.TryCell(null, out _, out _), Is.False);
        }
    }
}
