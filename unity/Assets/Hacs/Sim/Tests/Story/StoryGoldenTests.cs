using System;
using System.Collections.Generic;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B3-S1's goldens, against the live source (Tools~/golden/story-life.mjs, story-when.mjs):
    /// - story-life: the men a life draws, in the order it draws them (storyNewLife, storyEnterChapter with COMRADES; storyHeroInputs and
    ///   storyComradeFighter at every chapter and in later years), each man's inputs with every number's bits, and the save text
    ///   (JSON.stringify) of the life made, entered through all eight chapters, dead, and begun anew from the record's seed; storyLuckText; storyHash past ASCII.
    /// - story-when: every function the story's data holds, asked of the same lives and outcomes as the source asks it.
    /// </summary>
    public class StoryGoldenTests
    {
        /// <summary>run.mjs f64: "&lt;JS text&gt; &lt;bits hex&gt;" (-0 as "-0"; JS's one NaN, 7ff8000000000000).</summary>
        private static string F64(double x)
        {
            string text = x == 0 && 1 / x < 0 ? "-0" : Js.NumberToString(x);
            string bits = double.IsNaN(x) ? "7ff8000000000000" : BitConverter.DoubleToInt64Bits(x).ToString("x16");
            return text + " " + bits;
        }

        private static string Bits(JsValue value) => StoryJs.Stringify(value, F64);

        private static string Bits(Hacs.Sim.Body.BodyInputs inputs) => Bits(StoryJs.Of(inputs));

        /// <summary>The first place two texts differ, for a failure's message.</summary>
        private static string Where(string want, string have)
        {
            if (have == null) return "null";
            int i = 0;
            while (i < want.Length && i < have.Length && want[i] == have[i]) i++;
            int from = Math.Max(0, i - 60);
            return "at " + i + ": want ..." + want.Substring(from, Math.Min(want.Length, i + 60) - from) + "... have ..." + have.Substring(from, Math.Min(have.Length, i + 60) - from) + "...";
        }

        private static void Same(List<string> differences, string where, string want, string have)
        {
            if (want != have) differences.Add(where + ": " + Where(want, have));
        }

        [Test]
        public void TheMenALifeDrawsInDrawOrderAndItsSaveTextAreTheSources()
        {
            DataNode golden = SimFiles.Golden("story-life");
            var differences = new List<string>();
            foreach (DataNode run in golden["runs"].Items)
            {
                StoryLife story = StoryLifeTests.Life();
                StoryChaptersTables tables = StoryChaptersTables.Load();
                double? seed = run["seed"].IsNull ? (double?)null : run["seed"].Number();
                JsValue family = run["family"].Bool() ? tables.StoryFamily : JsValue.Undefined;
                JsValue hero = run["hero"].Bool() ? tables.StoryHero : JsValue.Undefined;
                string name = "run seed " + (seed.HasValue ? Js.NumberToString(seed.Value) : "null");
                JsValue life = story.NewLife(JsValue.Null, seed, family, hero);
                Same(differences, name + " made json", run["made"]["json"].Text(), StoryJs.Stringify(life));
                Same(differences, name + " made bits", run["made"]["bits"].Text(), Bits(life));
                List<JsValue> chapters = StoryJs.ListOf(tables.Chapters);
                for (int c = 0; c < chapters.Count; c++)
                {
                    DataNode want = run["chapters"][c];
                    story.EnterChapter(life, chapters[c], tables.Comrades);
                    Same(differences, name + " chapter " + (c + 1) + " hero", want["hero"].Text(), Bits(story.HeroInputs(life)));
                    List<JsValue> comrades = StoryJs.ListOf(StoryJs.Get(life, "comrades"));
                    if (comrades.Count != want["comrades"].Count) differences.Add(name + " chapter " + (c + 1) + ": " + comrades.Count + " comrades, not " + want["comrades"].Count);
                    for (int k = 0; k < comrades.Count && k < want["comrades"].Count; k++)
                    {
                        string have = Bits(story.ComradeFighter(comrades[k], StoryJs.Get(chapters[c], "year").Number));
                        Same(differences, name + " chapter " + (c + 1) + " comrade " + StoryJs.Get(comrades[k], "id").Text, want["comrades"][k].Text(), have);
                    }
                }
                double[] years = { 1570, 1590, 1610, 1630, 1660 };
                for (int y = 0; y < years.Length; y++) Same(differences, name + " year " + years[y], run["years"][y].Text(), Bits(story.HeroInputs(life, years[y])));
                Same(differences, name + " entered", run["entered"].Text(), StoryJs.Stringify(life));
                story.Die(life, StoryJs.Obj(("where", StoryLifeTests.Pair("浑河", "the Hun River")), ("kind", JsValue.Of("battle"))));
                Same(differences, name + " dead", run["dead"].Text(), StoryJs.Stringify(life));
                life = story.BeginAnew(life, family: family);
                story.EnterChapter(life, chapters[0], tables.Comrades);
                Same(differences, name + " anew", run["anew"].Text(), StoryJs.Stringify(life));
            }
            foreach (DataNode luck in golden["luck"].Items)
            {
                double odds = SimFiles.Double(luck["odds"]);
                Same(differences, "luck " + luck["odds"].Text(), luck["text"].Text(), StoryJs.Stringify(StoryLife.LuckText(odds, 100 / odds)));
            }
            foreach (DataNode hash in golden["hashes"].Items)
            {
                string text = hash["text"].Text();
                Same(differences, "hash " + StoryJs.Stringify(JsValue.Of(text)), Js.NumberToString(hash["hash"].Number()), Js.NumberToString(StoryLife.Hash(text)));
            }
            Assert.That(differences, Is.Empty, string.Join("\n", differences));
        }

        [Test]
        public void EveryFunctionOfTheDataAnswersAsTheSourcesDoes()
        {
            DataNode golden = SimFiles.Golden("story-when");
            StoryChaptersTables tables = StoryChaptersTables.Load();
            var story = new StoryChapters(tables, new StoryRanks(tables));
            var functions = new Dictionary<string, StoryFn>();
            foreach (StoryFn fn in tables.Functions) functions[fn.Key] = fn;
            JsValue Value(DataNode text) => text.Text() == "undefined" ? JsValue.Undefined : StoryJs.Parse(text.Text());
            var lives = new List<JsValue>();
            foreach (DataNode life in golden["lives"].Items) lives.Add(Value(life));
            var outcomes = new List<JsValue>();
            foreach (DataNode outcome in golden["outcomes"].Items) outcomes.Add(Value(outcome));
            var differences = new List<string>();
            int asked = 0;
            foreach (KeyValuePair<string, DataNode> entry in golden["answers"].Members)
            {
                Assert.That(functions.ContainsKey(entry.Key), Is.True, "no function " + entry.Key + " in the tables");
                JsValue fn = JsValue.OfObject(functions[entry.Key]);
                string want = entry.Value.Text();
                var have = new List<char>(want.Length);
                var values = new List<string>();
                for (int l = 0; l < lives.Count; l++)
                {
                    for (int o = 0; o < outcomes.Count; o++)
                    {
                        JsValue result;
                        try
                        {
                            result = story.Call(fn, lives[l], outcomes[o]);
                        }
                        catch (StoryTypeError)
                        {
                            have.Add('x');
                            continue;
                        }
                        asked++;
                        if (result.Kind == JsKind.Bool) have.Add(result.Bool ? 't' : 'f');
                        else
                        {
                            have.Add('o');
                            values.Add(StoryJs.Stringify(result) ?? "undefined");
                        }
                    }
                }
                string answers = new string(have.ToArray());
                if (answers != want)
                {
                    int i = 0;
                    while (i < want.Length && i < answers.Length && want[i] == answers[i]) i++;
                    differences.Add(entry.Key + ": life " + (i / outcomes.Count) + " outcome " + (i % outcomes.Count) + ": " + (i < want.Length ? want[i] : '-') + ", not " + (i < answers.Length ? answers[i] : '-'));
                }
                var wantValues = new List<string>();
                if (golden["values"].Has(entry.Key)) foreach (DataNode value in golden["values"][entry.Key].Items) wantValues.Add(value.Text());
                if (string.Join("\n", wantValues) != string.Join("\n", values)) differences.Add(entry.Key + ": its values differ");
            }
            Assert.That(golden["answers"].Count, Is.EqualTo(tables.Functions.Count), "every function asked");
            Assert.That(differences, Is.Empty, string.Join("\n", differences));
            Assert.That(asked, Is.GreaterThan(0));
        }
    }
}
