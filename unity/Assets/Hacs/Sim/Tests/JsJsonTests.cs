using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Foundation/JsJson.cs against JSON.stringify (Tools~/golden/jsjson.mjs -> Tests/Golden/jsjson.json; the engine director's review 1, F5): every
    /// escape a string can need, the numbers' text, and whole documents made by the writer's calls. Strings by their UTF-16 code units.
    /// </summary>
    public class JsJsonTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("jsjson");

        private static string Text(DataNode units) => new string(units.Items.Select(unit => (char)unit.Int()).ToArray());

        [Test]
        public void StringsAreEscapedAsJsonStringifyEscapesThem()
        {
            IReadOnlyList<DataNode> cases = Golden["strings"].Items;
            Assert.That(cases.Count, Is.GreaterThan(40));
            foreach (DataNode entry in cases)
            {
                string text = Text(entry["units"]);
                Assert.That(JsJson.Quoted(text), Is.EqualTo(Text(entry["expect"])), entry.Path);
                Assert.That(new JsJson().String(text).Text, Is.EqualTo(Text(entry["expect"])), entry.Path + " (as a value)");
            }
        }

        [Test]
        public void NumbersAreWrittenAsJsonStringifyWritesThem()
        {
            foreach (DataNode entry in Golden["numbers"].Items)
            {
                double x = SimFiles.Double(entry["x"]);
                Assert.That(JsJson.NumberText(x), Is.EqualTo(entry["expect"].Text()), entry.Path);
                Assert.That(new JsJson().Number(x).Text, Is.EqualTo(entry["expect"].Text()), entry.Path + " (as a value)");
            }
        }

        [Test]
        public void DocumentsAreJsonStringifysText()
        {
            foreach (DataNode entry in Golden["documents"].Items)
            {
                var json = new JsJson();
                foreach (DataNode call in entry["calls"].Items)
                {
                    IReadOnlyList<DataNode> parts = call.Items;
                    switch (parts[0].Text())
                    {
                        case "open": json.Open(); break;
                        case "close": json.Close(); break;
                        case "openArray": json.OpenArray(); break;
                        case "closeArray": json.CloseArray(); break;
                        case "key": json.Key(Text(parts[1])); break;
                        case "string": json.String(Text(parts[1])); break;
                        case "number": json.Number(SimFiles.Double(parts[1])); break;
                        case "bool": json.Bool(parts[1].Bool()); break;
                        case "null": json.Null(); break;
                        default: Assert.Fail(entry.Path + ": a call " + parts[0].Text()); break;
                    }
                }
                Assert.That(json.Text, Is.EqualTo(Text(entry["expect"])), entry.Path);
            }
        }

        /// <summary>The members in one call (the feel and look packets' form) write what the calls one by one write.</summary>
        [Test]
        public void TheOneCallMembersAreTheCallsOneByOne()
        {
            string short_ = new JsJson().Open().Value("a", "x").Value("b", true).Value("c", -0.0).Null("d").Value("e", new[] { 1.0, double.NaN }).Object("f").Value("g", 1).Close().Close().Text;
            string long_ = new JsJson().Open().Key("a").String("x").Key("b").Bool(true).Key("c").Number(-0.0).Key("d").Null().Key("e").OpenArray().Number(1).Number(double.NaN).CloseArray()
                .Key("f").Open().Key("g").Number(1).Close().Close().Text;
            Assert.That(short_, Is.EqualTo(long_));
        }
    }
}
