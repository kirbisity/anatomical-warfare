using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public class JsonTests
    {
        [Test]
        public void ReadsEveryValueKind()
        {
            var map = Json.Object(Json.Parse(" { \"s\": \"a\\\"b\\\\c\\/d\\n\\t\\u00e9\\u4e2d\", \"n\": -1.5e2, \"t\": true, \"f\": false, \"z\": null, \"l\": [1, [], {}], \"o\": {} } "), "root");
            Assert.That(map["s"], Is.EqualTo("a\"b\\c/d\n\té中"));
            Assert.That(map["n"], Is.EqualTo(-150.0));
            Assert.That(map["t"], Is.EqualTo(true));
            Assert.That(map["f"], Is.EqualTo(false));
            Assert.That(map["z"], Is.Null);
            Assert.That(((List<object>)map["l"]).Count, Is.EqualTo(3));
            Assert.That(((Dictionary<string, object>)map["o"]).Count, Is.EqualTo(0));
        }

        [Test]
        public void KeepsUnicodeAsWritten()
        {
            Assert.That(Json.Parse("\"战役模式 – ·\""), Is.EqualTo("战役模式 – ·"));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("{\"a\" 1}")]
        [TestCase("[1,]")]
        [TestCase("[1 2]")]
        [TestCase("\"open")]
        [TestCase("\"\\q\"")]
        [TestCase("\"\\u12\"")]
        [TestCase("tru")]
        [TestCase("1 2")]
        [TestCase("-")]
        public void RejectsMalformedText(string text)
        {
            Assert.Throws<FormatException>(() => Json.Parse(text));
        }

        [Test]
        public void ParsesTheRealExports()
        {
            foreach (string file in new[] { "ui-strings.json", "names.json", "catalog.json", "icons.json" })
                Assert.That(Json.Parse(TestData.Read(file)), Is.InstanceOf<Dictionary<string, object>>(), file);
        }
    }
}
