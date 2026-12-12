using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The data loader, on the exported data (Sim/Data) and on small documents.</summary>
    public class DataTests
    {
        private static string[] Files() => Directory.GetFiles(Path.Combine(SimFiles.Root, "Data"), "*.json");

        private static DataNode Table(string json) => Data.Parse("{\"version\":1,\"tables\":" + json + "}", "t.json")["tables"];

        private static void Walk(DataNode node, Action<DataNode> visit)
        {
            visit(node);
            if (node.IsObject) foreach (var member in node.Members) Walk(member.Value, visit);
            else if (node.IsArray || node.IsSet) foreach (DataNode item in node.Items) Walk(item, visit);
        }

        private static bool IsIndexKey(string key) => uint.TryParse(key, out uint n) && n != uint.MaxValue && n.ToString() == key;

        [Test]
        public void EveryDataFileLoads()
        {
            Assert.That(Files().Length, Is.GreaterThan(20));
            foreach (string file in Files()) Assert.DoesNotThrow(() => Data.Parse(File.ReadAllText(file), Path.GetFileName(file)), file);
        }

        [Test]
        public void NonFiniteNumbersAreAsManyAsTheManifestCounts()
        {
            int expected = 0, found = 0;
            foreach (var file in Data.Parse(SimFiles.Read("Data", "manifest.json"), "manifest.json")["files"].Members) expected += file.Value["nonFinite"].Int();
            foreach (string file in Files())
                Walk(Data.Parse(File.ReadAllText(file), Path.GetFileName(file)), n =>
                {
                    if (n.IsNumber && (double.IsNaN(n.Number()) || double.IsInfinity(n.Number()))) found++;
                });
            Assert.That(expected, Is.GreaterThan(0));
            Assert.That(found, Is.EqualTo(expected));
        }

        [Test]
        public void ObjectsListIntegerLikeKeysFirstAscendingAsJsObjectKeysDo()
        {
            int seen = 0;
            foreach (string file in Files())
                Walk(Data.Parse(File.ReadAllText(file), Path.GetFileName(file)), n =>
                {
                    if (!n.IsObject) return;
                    long last = -1;
                    bool rest = false;
                    foreach (var member in n.Members)
                    {
                        if (!IsIndexKey(member.Key)) { rest = true; continue; }
                        seen++;
                        Assert.That(rest, Is.False, n.Path + " has an integer-like key after others");
                        Assert.That(long.Parse(member.Key), Is.GreaterThan(last), n.Path);
                        last = long.Parse(member.Key);
                    }
                });
            Assert.That(seen, Is.GreaterThan(0), "the data does hold integer-like keys (WORLD.tiers.stride): the order matters");
        }

        [Test]
        public void ANumberObjectIsADoubleAndASetObjectIsASet()
        {
            DataNode t = Table("{\"a\":{\"$number\":\"Infinity\"},\"b\":{\"$number\":\"-Infinity\"},\"c\":{\"$number\":\"NaN\"},\"s\":{\"$set\":[3,\"x\",{\"k\":1}]},\"e\":{\"$set\":[]}}");
            Assert.That(t["a"].Number(), Is.EqualTo(double.PositiveInfinity));
            Assert.That(t["b"].Number(), Is.EqualTo(double.NegativeInfinity));
            Assert.That(double.IsNaN(t["c"].Number()));
            Assert.That(t["s"].IsSet);
            Assert.That(t["s"].Items.Count, Is.EqualTo(3));
            Assert.That(t["s"][2]["k"].Int(), Is.EqualTo(1));
            Assert.That(t["s"][2].Path, Is.EqualTo("t.json.tables.s{2}"));
            Assert.That(t["e"].Count, Is.EqualTo(0));
        }

        [Test]
        public void NegativeZeroInTheTablesKeepsItsSign()
        {
            double zero = Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"]["MOVES"]["maceOverheadLeft"]["mid"][2].Number();
            Assert.That(zero == 0 && double.IsNegative(zero), Is.True, "MOVES.maceOverheadLeft.mid[2] is -0 in the source");
            Assert.That(double.IsNegative(Table("{\"z\":{\"$number\":\"-0\"}}")["z"].Number()));
            Assert.That(Table("{\"z\":0}")["z"].Number(), Is.EqualTo(0.0));
            Assert.That(double.IsNegative(Table("{\"z\":0}")["z"].Number()), Is.False);
            Assert.That(Table("{\"z\":-0}")["z"].Number() == 0 && double.IsNegative(Table("{\"z\":-0}")["z"].Number()));
        }

        [Test]
        public void ABoolIsABool()
        {
            Assert.That(Table("{\"t\":true,\"n\":1}")["t"].IsBool && !Table("{\"t\":true,\"n\":1}")["n"].IsBool);
        }

        [Test]
        public void AMissingFieldThrowsWithItsPath()
        {
            DataNode weapons = Data.Parse(DataFolder.Content().Read(WeaponsTables.File), "weapons.json")["tables"]["WEAPONS"];
            var first = new List<KeyValuePair<string, DataNode>>(weapons.Members)[0];
            var e = Assert.Throws<FormatException>(() => { var _ = first.Value["noSuchField"]; });
            Assert.That(e.Message, Is.EqualTo("weapons.json.tables.WEAPONS." + first.Key + ".noSuchField is missing"));
            e = Assert.Throws<FormatException>(() => first.Value["label"].Number());
            Assert.That(e.Message, Does.StartWith("weapons.json.tables.WEAPONS." + first.Key + ".label is "));
            e = Assert.Throws<FormatException>(() => { var _ = Table("[1]")[1]; });
            Assert.That(e.Message, Is.EqualTo("t.json.tables[1] is missing"));
        }

        [Test]
        public void TypesAreAskedForNotGuessed()
        {
            DataNode t = Table("{\"n\":1.5,\"s\":\"x\",\"z\":null,\"b\":true}");
            Assert.Throws<FormatException>(() => t["n"].Int());
            Assert.Throws<FormatException>(() => t["n"].Text());
            Assert.Throws<FormatException>(() => t["s"].Number());
            Assert.Throws<FormatException>(() => t["z"].Number());
            Assert.Throws<FormatException>(() => t["z"].Text());
            Assert.Throws<FormatException>(() => t["b"].Number());
            Assert.That(t["z"].IsNull);
            Assert.That(t.Has("n") && !t.Has("q"));
        }

        [TestCase("{\"version\":2,\"tables\":{}}")]
        [TestCase("{\"tables\":{}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":1,\"a\":2}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":{\"$number\":\"huge\"}}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":{\"$number\":\"NaN\",\"b\":1}}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":{\"$set\":3}}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":{\"$set\":[],\"b\":1}}}")]
        [TestCase("{\"version\":1,\"tables\":{}} x")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":01}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":5.}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":.5}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":-}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":1e}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":\"x\ty\"}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":\"\\u12g4\"}}")]
        [TestCase("{\"version\":1,\"tables\":{\"a\":\"\\u12\"}}")]
        [TestCase("")]
        public void MalformedOrUnknownDocumentsThrow(string text)
        {
            Assert.Throws<FormatException>(() => Data.Parse(text, "bad.json"));
        }
    }
}
