using System;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The JSON reader, tested through its public callers: Strings.FromJson and MenuCatalog.FromJson.</summary>
    public class JsonTests
    {
        private static string Read(string uiJson) => Strings.FromJson(uiJson, "{}", Lang.En).T("k");

        [Test]
        public void ReadsEveryEscape()
        {
            Assert.That(Read("{\"k\":{\"en\":\"a\\\"b\\\\c\\/d\\n\\t\\r\\b\\f\\u00e9\\u4e2d\",\"zh\":\"\"}}"), Is.EqualTo("a\"b\\c/d\n\t\r\b\fé中"));
        }

        [Test]
        public void KeepsUnicodeAsWritten()
        {
            Assert.That(Read("{\"k\":{\"en\":\"战役模式 – ·\"}}"), Is.EqualTo("战役模式 – ·"));
        }

        [Test]
        public void SurrogatePairsRoundTrip()
        {
            Assert.That(Read("{\"k\":{\"en\":\"\\ud83d\\ude00\"}}"), Is.EqualTo("\U0001F600"), "escaped pair");
            Assert.That(Read("{\"k\":{\"en\":\"😀\"}}"), Is.EqualTo("\U0001F600"), "raw character");
        }

        [Test]
        public void SkipsEveryValueKindItDoesNotRead()
        {
            const string json = "{\"k\":{\"en\":\"x\",\"n\":-1.5e2,\"t\":true,\"f\":false,\"z\":null,\"l\":[1,[],{}],\"o\":{}}}";
            Assert.That(Read(" \n" + json + "\t "), Is.EqualTo("x"));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("{\"a\" 1}")]
        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\":[1,]}")]
        [TestCase("{\"a\":[1 2]}")]
        [TestCase("{\"a\":\"open}")]
        [TestCase("{\"a\":\"\\q\"}")]
        [TestCase("{\"a\":\"\\u12\"}")]
        [TestCase("{\"a\":tru}")]
        [TestCase("{\"a\":-}")]
        [TestCase("{} {}")]
        public void RejectsMalformedText(string text)
        {
            Assert.Throws<FormatException>(() => Strings.FromJson(text, "{}", Lang.En));
            Assert.Throws<FormatException>(() => MenuCatalog.FromJson(text));
        }

        [Test]
        public void ParsesTheRealExports()
        {
            Assert.DoesNotThrow(() => TestData.LoadStrings(Lang.En));
            Assert.DoesNotThrow(() => TestData.Catalog());
        }
    }
}
