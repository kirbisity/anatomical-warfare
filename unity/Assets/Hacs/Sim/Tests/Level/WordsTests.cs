// Slice B3-S: src/i18n/words.js t, pick, tname and getLang (Game/Words/Words.cs GameWords, over WordsTables.g.cs) against the JS by key
// (Tests/Golden/words.json, written by unity/Tools~/golden/words.mjs): every key the modes ask for, with each kind of var t meets, with
// none and with no vars; a name the vars lack; pick and tname of a string, of nothing and of { en, zh }. The language is the source's
// default, 'en', which the simulation keeps (delegated 2026-12-11). The golden's unknown key (the JS gives the key itself) is held to a
// NotPorted throw instead: any key outside WordsTables is refused, never answered with the key (the lead, 2026-12-12).
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class WordsTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("words");

        private static string TextOrNull(DataNode node) => node.IsNull ? null : node.Text();

        [Test]
        public void TheLanguageIsTheSourcesDefault()
        {
            Assert.That(GameWords.GetLang(), Is.EqualTo(Golden["lang"].Text()));
        }

        [Test]
        public void TheKeysAreTheGoldensInTheirOrder()
        {
            DataNode keys = Golden["keys"];
            string[] mine = WordsTables.Keys();
            Assert.That(mine.Length, Is.EqualTo(keys.Count));
            for (int i = 0; i < keys.Count; i++) Assert.That(mine[i], Is.EqualTo(keys[i].Text()), "key " + i);
        }

        /// <summary>A var as the golden writes it: [name, kind, value].</summary>
        private static (string Name, object Value) Var(DataNode v)
        {
            string kind = v[1].Text();
            switch (kind)
            {
                case "s": return (v[0].Text(), v[2].Text());
                case "n": return (v[0].Text(), SimFiles.Double(v[2]));
                case "b": return (v[0].Text(), v[2].Bool());
                case "null": return (v[0].Text(), null);
                case "u": return (v[0].Text(), JsValue.Undefined);
                default: throw new System.InvalidOperationException("words golden: a var of kind " + kind);
            }
        }

        [Test]
        public void TByKey()
        {
            DataNode cases = Golden["cases"];
            Assert.That(cases.Count, Is.GreaterThan(0));
            int refusedKeys = 0;
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                string key = c["key"].Text();
                (string Name, object Value)[] vars = null;
                if (!c["vars"].IsNull)
                {
                    vars = new (string Name, object Value)[c["vars"].Count];
                    for (int k = 0; k < vars.Length; k++) vars[k] = Var(c["vars"][k]);
                }
                if (WordsTables.English(key) == null)
                {
                    // (The JS gives the key itself; the C# refuses a key it did not take, with or without vars.)
                    string refused = vars == null ? Assert.Throws<NotPortedException>(() => GameWords.T(key)).Message
                        : Assert.Throws<NotPortedException>(() => GameWords.T(key, vars)).Message;
                    Assert.That(refused, Does.Contain("i18n/words.js:30 t('" + key + "')"), "case " + i);
                    refusedKeys++;
                    continue;
                }
                string text = vars == null ? GameWords.T(key) : GameWords.T(key, vars);
                Assert.That(text, Is.EqualTo(c["text"].Text()), "case " + i + ": " + key);
            }
            Assert.That(refusedKeys, Is.EqualTo(2), "the golden's two calls of an unknown key (no.such.key, with vars and without) are refused");
        }

        [Test]
        public void PickAndTName()
        {
            DataNode picks = Golden["picks"];
            for (int i = 0; i < picks.Count; i++)
            {
                DataNode p = picks[i];
                string text = p.Has("string") ? GameWords.Pick(TextOrNull(p["string"])) : GameWords.Pick(TextOrNull(p["en"]), TextOrNull(p["zh"]));
                Assert.That(text, Is.EqualTo(p["text"].Text()), "pick " + i);
            }
            DataNode names = Golden["names"];
            for (int i = 0; i < names.Count; i++)
            {
                DataNode n = names[i];
                string text = n.Has("name") ? GameWords.TName(TextOrNull(n["name"])) : GameWords.TName(TextOrNull(n["en"]), TextOrNull(n["zh"]));
                Assert.That(text, Is.EqualTo(n["text"].Text()), "tname " + i);
            }
        }
    }
}
