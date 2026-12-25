// The module on its small test yard, as a graph (no world): facts, doors and keys, triggers, the bell and the tide, fires with save and
// load, things taken, the one context action, an ending read from the facts, a death, the watch relieved. Data: stories/yard.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hacs.Sim;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryYardTests
    {
        private static StoryLevel Yard() => StoryLevel.Load(StoryFiles.Content, "yard");

        private static StoryMove Move(StoryRun run, string text) =>
            run.Moves().Find(m => m.ToString() == text) ?? throw new AssertionException("no move '" + text + "' in " + run.Facts.Area + ": " + string.Join(", ", run.Moves()));

        private static void Go(StoryRun run, params string[] moves)
        {
            foreach (string move in moves) run.Do(Move(run, move));
        }

        private static bool Can(StoryRun run, string text) => run.Moves().Exists(m => m.ToString() == text);

        [Test]
        public void ARunBeginsAtTheStartAtTheStartTideWithNothing()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Assert.That(run.Facts.Area, Is.EqualTo("lane"));
            Assert.That(StoryClock.Tide(level, run.Facts), Is.EqualTo("high"));
            Assert.That(StoryClock.BellOfDay(level, run.Facts), Is.EqualTo(0));
            Assert.That(run.Facts.Held, Is.Empty);
            Assert.That(run.Ended, Is.Null);
            Assert.That(run.LastSave, Is.Not.Null);
        }

        [Test]
        public void ADoorWithAKeyOpensOnlyToTheKey()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Go(run, "court");
            Assert.That(Can(run, "lodge"), Is.False);
            Assert.That(StoryRules.CanPass(level, level.Link("court", "lodge"), "court", run.Facts, out string why), Is.False);
            Assert.That(why, Is.EqualTo("key"));
            Go(run, "take key", "lodge");
            Assert.That(run.Facts.Area, Is.EqualTo("lodge"));
            Assert.That(run.Facts.Marks, Does.Contain("unlocked.court-lodge"));
        }

        [Test]
        public void ADoorBarredOnOneSideOpensFromThatSideAndStaysOpen()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Go(run, "wait");
            Assert.That(StoryClock.Tide(level, run.Facts), Is.EqualTo("low"));
            Go(run, "ford");
            Assert.That(Can(run, "lodge"), Is.False, "the bar is on the lodge's side");
            Assert.That(StoryRules.CanPass(level, level.Link("lodge", "ford"), "ford", run.Facts, out string why), Is.False);
            Assert.That(why, Is.EqualTo("side"));
            Go(run, "lane", "court", "take key", "lodge", "ford");
            Assert.That(run.Facts.Flags, Does.Contain("bar_off"));
            Assert.That(Can(run, "lodge"), Is.True, "opened once from its side, it stays open");
        }

        [Test]
        public void TheTideGatesTheFordAndTheBellMovesIt()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Assert.That(Can(run, "ford"), Is.False);
            Assert.That(StoryClock.BellsUntil(level, run.Facts, "low"), Is.EqualTo(1));
            Go(run, "wait");
            Assert.That(Can(run, "ford"), Is.True);
            Assert.That(run.Facts.Bells, Is.EqualTo(1));
            Go(run, "wait");
            Assert.That(Can(run, "ford"), Is.False);
            Assert.That(StoryClock.BellOfDay(level, run.Facts), Is.EqualTo(2));
        }

        [Test]
        public void ATriggerFiresOnTheWayInOnceOrEachTimeAsItsDataSays()
        {
            StoryRun run = StoryRun.Begin(Yard());
            Go(run, "court", "take key", "lodge");
            Assert.That(run.Facts.Flags, Does.Contain("seen_lodge"));
            Assert.That(run.Told.Count(t => t.Word == "say.lodge"), Is.EqualTo(1));
            Go(run, "court", "lodge");
            Assert.That(run.Told.Count(t => t.Word == "say.lodge"), Is.EqualTo(1), "once");
            Go(run, "ford", "lodge", "ford");
            Assert.That(run.Told.Count(t => t.Word == "say.ford"), Is.EqualTo(2), "each time");
            Assert.That(run.Facts.Rooms, Is.EqualTo(7));
        }

        [Test]
        public void TheOneContextActionIsTheFirstThingThereIsToDoByTheLevelsOrder()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            // The lane: a coat to take, a fire, and the tide holding the ford.
            Assert.That(run.Context().ToString(), Is.EqualTo("take coat"));
            run.Do(run.Context());
            Assert.That(run.Context().ToString(), Is.EqualTo("rest"));
            Go(run, "court");
            Assert.That(run.Context().ToString(), Is.EqualTo("!raise"));
            run.Do(run.Context());
            Assert.That(run.Context().ToString(), Is.EqualTo("take key"));
            run.Do(run.Context());
            run.Do(run.Context());
            Assert.That(run.Facts.Held, Is.EquivalentTo(new[] { "bowl", "coat", "key" }));
            // Now the locked door is the thing to do, before the fire.
            Assert.That(run.Context().ToString(), Is.EqualTo("lodge"));
            Assert.That(run.Context().Word, Is.EqualTo("act.open"));
            // What is at hand narrows it: at the fire, the fire.
            Assert.That(StoryRules.Context(level, run.Facts, move => move.Kind == StoryMoveKind.Rest).ToString(), Is.EqualTo("rest"));
            Assert.That(StoryRules.Context(level, run.Facts, move => false), Is.Null);
        }

        [Test]
        public void ARestMovesBellAndTideRelievesTheWatchAndSaves()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Go(run, "court", "take key", "!raise", "lodge", "court");
            run.Facts.Dead.UnionWith(new[] { "g1", "captain", "cook" });
            run.Facts.Marks.Add("serves.cook");
            string before = run.LastSave;
            Go(run, "rest");
            Assert.That(run.Facts.Bells, Is.EqualTo(1));
            Assert.That(StoryClock.Tide(level, run.Facts), Is.EqualTo("low"));
            Assert.That(run.Facts.Fire, Is.EqualTo("court"));
            Assert.That(run.Facts.Flags, Does.Not.Contain("gate_up"), "the gate is shut again behind the relief");
            Assert.That(run.Facts.Marks, Does.Not.Contain("unlocked.court-lodge"), "the key's door is locked again");
            Assert.That(run.Facts.Held, Does.Contain("key"), "what is carried is kept");
            Assert.That(run.Facts.Flags, Does.Contain("seen_lodge"), "what is known is kept");
            Assert.That(run.Facts.Dead, Is.EquivalentTo(new[] { "captain", "cook" }), "the posts are filled; the named man and the one who only served stay dead");
            Assert.That(run.LastSave, Is.Not.EqualTo(before));
            Assert.That(StorySave.Of(run.LastSave).Facts.Same(run.Facts), Is.True);
            Assert.That(run.Told.Last().Type, Is.EqualTo("rested"));
        }

        [Test]
        public void WhatARestMovesIsTheLevelsSetting()
        {
            DataNode root = StoryFiles.Content.Parse("stories/yard/level.json");
            // (whatever ends the file's lines on this machine)
            string bellAlone = Regex.Replace(StoryFiles.Content.Read("stories/yard/level.json"), "\"rest_moves\":\\s*\\[\\s*\"bell\",\\s*\"tide\"\\s*\\]", "\"rest_moves\": [\"bell\"]");
            Assert.That(bellAlone, Is.Not.EqualTo(StoryFiles.Content.Read("stories/yard/level.json")));
            string text = bellAlone.Replace("\"dead_stay_dead\": false", "\"dead_stay_dead\": true");
            Assert.That(text, Is.Not.EqualTo(bellAlone));
            StoryLevel level = StoryLevel.Of(Data.Parse(text, "yard-variant"));
            StoryRun run = StoryRun.Begin(level);
            run.Facts.Dead.Add("g1");
            Go(run, "rest");
            Assert.That(run.Facts.Bells, Is.EqualTo(1));
            Assert.That(StoryClock.Tide(level, run.Facts), Is.EqualTo("high"), "this level's rest moves the bell alone");
            Assert.That(run.Facts.Dead, Does.Contain("g1"), "and in this level the dead stay dead");
            Assert.That(root["settings"]["dead_stay_dead"].Bool(), Is.False);
        }

        [Test]
        public void ADeathWakesAtTheLastFireWithItsFactsAndIsCounted()
        {
            StoryLevel level = Yard();
            StoryRun run = StoryRun.Begin(level);
            Go(run, "court", "take key", "rest", "!raise", "lodge", "!ring_bell");
            run.Facts.Dead.UnionWith(new[] { "g2", "captain" });
            run.Facts.Fell["captain"] = new[] { 22.5, 0, -13 };
            run.Die();
            Assert.That(run.Facts.Area, Is.EqualTo("court"));
            Assert.That(run.Facts.Deaths, Is.EqualTo(1));
            Assert.That(run.Facts.Held, Does.Contain("key"));
            Assert.That(run.Facts.Flags, Does.Not.Contain("bell_rung"), "what was done since the fire is undone");
            Assert.That(run.Facts.Flags, Does.Not.Contain("gate_up"));
            Assert.That(run.Facts.Dead, Is.EquivalentTo(new[] { "captain" }), "the named man stays dead, where he fell");
            Assert.That(run.Facts.Fell["captain"], Is.EqualTo(new[] { 22.5, 0, -13 }));
            Assert.That(run.Told.Last().Type, Is.EqualTo("death"));
            run.Die();
            Assert.That(run.Facts.Deaths, Is.EqualTo(2));
            Assert.That(run.Facts.Dead, Is.EquivalentTo(new[] { "captain" }));
        }

        [Test]
        public void TheEndingIsReadFromTheFactsWhereTheStoryIsLeft()
        {
            StoryRun run = StoryRun.Begin(Yard());
            Go(run, "court", "take key", "lodge");
            Assert.That(run.Ended, Is.Null);
            Go(run, "!ring_bell", "court");
            Assert.That(run.Ended, Is.Null, "the bell is rung, and the court is not the way out");
            Go(run, "lane");
            Assert.That(run.Ended?.Id, Is.EqualTo("out"));
            Assert.That(run.Told.Last().Word, Is.EqualTo("end.out"));
            Assert.That(run.Moves(), Is.Empty);
            Assert.Throws<InvalidOperationException>(() => run.Do(new StoryMove { Kind = StoryMoveKind.Wait }));
        }

        [Test]
        public void ASaveMadeInAnyStateOfTheYardLoadsToTheSameFacts()
        {
            StoryLevel level = Yard();
            StoryWalk walk = StoryWalk.Of(level, pastEndings: true);
            Assert.That(walk.States.Count, Is.GreaterThan(50));
            foreach (KeyValuePair<long, StoryFacts> state in walk.States)
            {
                string text = new StorySave { Level = level.Id, Facts = state.Value }.ToText();
                StoryRun loaded = StoryRun.Load(level, text);
                Assert.That(loaded.Facts.Same(state.Value), Is.True, text);
                Assert.That(level.KeyOf(loaded.Facts), Is.EqualTo(state.Key));
                Assert.That(loaded.Save(), Is.EqualTo(text));
            }
            Assert.That(walk.States.Values.Select(f => f.Area).Distinct().Count(), Is.EqualTo(level.Areas.Count));
        }

        [Test]
        public void ASaveKeepsEveryKindOfFact()
        {
            var facts = new StoryFacts { Area = "court", Bells = 5, TideBells = 3, Fire = "lane", Deaths = 2, Rooms = 9 };
            facts.Held.UnionWith(new[] { "key", "a \"quoted\" thing" });
            facts.Flags.Add("bar_off");
            facts.Marks.UnionWith(new[] { "fired.lodge", "steel_up" });
            facts.Dead.Add("captain");
            facts.Fell["captain"] = new[] { 1.25, -0.5, 1e-7 };
            StorySave back = StorySave.Of(new StorySave { Level = "yard", Facts = facts }.ToText());
            Assert.That(back.Facts.Same(facts), Is.True);
            Assert.That(back.World, Is.Null);
            Assert.That(back.Minds, Is.Null);
            facts.Fell["captain"][2] = 2e-7;
            Assert.That(back.Facts.Same(facts), Is.False);
            Assert.Throws<FormatException>(() => StoryRun.Load(Yard(), new StorySave { Level = "elsewhere", Facts = facts }.ToText()));
        }

        [Test]
        public void TheYardsWrittenWaysWalkToTheEnding()
        {
            StoryLevel level = Yard();
            foreach (KeyValuePair<string, List<string>> way in level.Ways)
                Assert.That(StoryDunnottarTests.WalkWay(level, way.Key, out int _), Is.EqualTo("out"), way.Key);
        }

        [Test]
        public void EveryLineTheYardCanSayIsThereInEnglishAndChinese()
        {
            StoryDunnottarTests.WordsComplete(Yard(), StoryWords.Load(StoryFiles.Content, "yard"));
        }

        [Test]
        public void ALevelsFaultsAreNamed()
        {
            string text = StoryFiles.Content.Read("stories/yard/level.json").Replace("\"item\": \"key\"", "\"item\": \"crowbar\"");
            FormatException fault = Assert.Throws<FormatException>(() => StoryLevel.Of(Data.Parse(text, "yard-broken")));
            Assert.That(fault.Message, Does.Contain("crowbar"));
        }
    }
}
