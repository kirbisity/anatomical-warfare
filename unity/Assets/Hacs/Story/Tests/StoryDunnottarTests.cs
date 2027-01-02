// Dunnottar's own graph, loaded by the module as data (stories/dunnottar/level.json: its 40 areas and 59 links) and walked by the module's
// own rules: every state that can be reached, an ending from each, the way home from each, the three written ways, the loops; and a save
// made in any state loads to the same facts. The numbers are the design's proof's (routes_check.py), reached here by the game's code.
using Hacs.Sim.Foundation;
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StoryDunnottarTests
    {
        private static readonly Lazy<StoryLevel> LevelOnce = new Lazy<StoryLevel>(() => StoryLevel.Load(StoryFiles.Content, "dunnottar"));
        private static readonly Lazy<StoryWalk> WalkOnce = new Lazy<StoryWalk>(() => StoryWalk.Of(LevelOnce.Value));
        private static readonly Lazy<StoryWalk> FreeOnce = new Lazy<StoryWalk>(() => StoryWalk.Of(LevelOnce.Value, pastEndings: true));

        private static StoryLevel Level => LevelOnce.Value;

        [Test]
        public void TheLevelLoadsAsData()
        {
            Assert.That(Level.Areas.Count, Is.EqualTo(40));
            Assert.That(Level.Links.Count, Is.EqualTo(59));
            Assert.That(Level.Loops.Count, Is.EqualTo(7));
            Assert.That(Level.Ends.Select(e => e.Id), Is.EqualTo(new[] { "branks", "brother", "notrace" }));
            Assert.That(Level.Areas.Where(a => a.Fire).Select(a => a.Id), Is.EquivalentTo(new[] { "moor", "stables", "cave", "kitchen", "crypt" }));
            Assert.That(Level.Areas.Max(a => a.Men), Is.LessThanOrEqualTo(Level.Settings.MenMost));
        }

        [Test]
        public void TheOwnersAnswersAreSettingsOfTheData()
        {
            StorySettings set = Level.Settings;
            Assert.That(set.World, Is.EqualTo("invented").Or.EqualTo("history"));
            Assert.That(set.DeadStayDead, Is.False, "the watch comes back at a rest");
            Assert.That(set.StayDead, Is.EquivalentTo(new[] { "sergeant", "lieutenant", "brother" }));
            Assert.That(set.RestResets, Is.EqualTo(new[] { "gate_open" }));
            Assert.That(set.RestRelocks, Is.True);
            Assert.That(set.DeathReturnsTo, Is.EqualTo("last_fire"));
            Assert.That(set.RestMoves, Is.EquivalentTo(new[] { "bell", "tide" }));
            Assert.That(set.EndingsRight, Is.EquivalentTo(new[] { "branks", "brother", "notrace" }), "the dark ending and the short way are both right");
        }

        [Test]
        public void TheModuleWalksEveryStateOfTheGraph()
        {
            StoryWalk walk = WalkOnce.Value;
            Assert.That(walk.States.Count, Is.EqualTo(181248));
            Assert.That(walk.States.Values.Select(f => f.Area).Distinct().Count(), Is.EqualTo(40), "every area is reached");
            var endings = new HashSet<string>();
            foreach (StoryFacts facts in walk.States.Values)
            {
                StoryEnding end = StoryRules.Ending(Level, facts);
                if (end != null) endings.Add(end.Id);
            }
            Assert.That(endings, Is.EquivalentTo(new[] { "branks", "brother", "notrace" }));
        }

        [Test]
        public void FromEveryStateAnEndingCanStillBeReached()
        {
            StoryWalk walk = WalkOnce.Value;
            HashSet<long> canEnd = walk.CanReach(walk.States.Where(s => StoryRules.Ending(Level, s.Value) != null).Select(s => s.Key));
            Assert.That(walk.States.Count - canEnd.Count, Is.EqualTo(0), "states locked out of every ending");
        }

        [Test]
        public void FromEveryStateThePlayerCanWalkBackToTheStart()
        {
            StoryWalk walk = FreeOnce.Value;
            Assert.That(walk.States.Count, Is.EqualTo(182784));
            HashSet<long> home = walk.CanReach(walk.States.Where(s => s.Value.Area == Level.Settings.Start).Select(s => s.Key));
            Assert.That(walk.States.Count - home.Count, Is.EqualTo(0), "states with no way home");
        }

        [Test]
        public void ARestShutsTheGateAgainAndLocksNobodyIn()
        {
            // The rest's own effect is in the walk (StoryRules.Apply relieves the watch): here, that it is.
            StoryFacts facts = StoryRules.Begin(Level);
            facts.Area = "stables";
            facts.Flags.UnionWith(new[] { "gate_open", "arch_open", "postern_open", "trap_open" });
            facts.Marks.Add("unlocked.eastrange-whigs");
            facts.Held.Add("ring");
            facts.Dead.UnionWith(new[] { "sergeant", "gate-1" });
            StoryRules.Apply(Level, facts, new StoryMove { Kind = StoryMoveKind.Rest, Id = "stables" });
            Assert.That(facts.Flags, Is.EquivalentTo(new[] { "arch_open", "postern_open", "trap_open" }), "the gate is shut; the three shortcuts stay open");
            Assert.That(facts.Marks, Does.Not.Contain("unlocked.eastrange-whigs"), "the ring's doors lock again");
            Assert.That(facts.Held, Does.Contain("ring"));
            Assert.That(facts.Dead, Is.EquivalentTo(new[] { "sergeant" }));
            Assert.That(StoryRules.Shut(Level.Link("eastrange", "whigs"), facts), Is.True);
            Assert.That(StoryRules.StandsOpen(Level, Level.Link("masonstair", "keepcellar"), facts), Is.True);
            Assert.That(StoryRules.StandsOpen(Level, Level.Link("fiddle", "gate"), facts), Is.False);
        }

        [Test]
        public void ASaveMadeInAnyStateLoadsToTheSameFacts()
        {
            int checkedStates = 0;
            foreach (StoryWalk walk in new[] { WalkOnce.Value, FreeOnce.Value })
                foreach (KeyValuePair<long, StoryFacts> state in walk.States)
                {
                    string text = new StorySave { Level = Level.Id, Facts = state.Value }.ToText();
                    StorySave back = StorySave.Of(text);
                    if (!back.Facts.Same(state.Value) || Level.KeyOf(back.Facts) != state.Key || back.Facts.ToJson() != state.Value.ToJson()) Assert.Fail("a save does not load to its facts: " + text);
                    checkedStates += 1;
                }
            Assert.That(checkedStates, Is.EqualTo(181248 + 182784));
        }

        [Test]
        public void TheThreeWrittenWaysWalkToTheirEndings()
        {
            Assert.That(WalkWay(Level, "sea", out int sea), Is.EqualTo("brother"));
            Assert.That(WalkWay(Level, "stone", out int stone), Is.EqualTo("branks"));
            Assert.That(WalkWay(Level, "people", out int people), Is.EqualTo("notrace"));
            Assert.That(new[] { sea, stone, people }, Is.EqualTo(new[] { 14, 31, 33 }), "rooms entered");
        }

        [Test]
        public void EveryLoopClosesAndEveryGatedWayHasItsSign()
        {
            StoryWords words = StoryWords.Load(StoryFiles.Content, "dunnottar");
            foreach (KeyValuePair<string, List<string>> loop in Level.Loops)
                for (int i = 0; i < loop.Value.Count; i++)
                    Assert.That(Level.Link(loop.Value[i], loop.Value[(i + 1) % loop.Value.Count]), Is.Not.Null, loop.Key + ": " + loop.Value[i]);
            foreach (StoryLink link in Level.Links)
                if (link.Hidden || link.OneWay || link.OpensFrom != null || link.Needs.Tide != null)
                    Assert.That(words.Has("sign." + link.Key), link.Key + " has no sign");
        }

        [Test]
        public void EveryLineTheLevelCanSayIsThereInEnglishAndChinese()
        {
            WordsComplete(Level, StoryWords.Load(StoryFiles.Content, "dunnottar"));
        }

        [Test]
        public void NoLineOnTheWayInIsLongerThanTwoLines()
        {
            StoryWords words = StoryWords.Load(StoryFiles.Content, "dunnottar");
            foreach (string key in words.Keys())
            {
                // (the opening is spoken to a man standing at a fire: it has a look's room, and must say who is sought and why)
                if ((key.StartsWith("look.", StringComparison.Ordinal) && !key.EndsWith(".name", StringComparison.Ordinal)) || key.StartsWith("card.", StringComparison.Ordinal) || key == "say.begin")
                {
                    Assert.That(words.Say(key, "en").Length, Is.LessThanOrEqualTo(170), key);
                    Assert.That(words.Say(key, "zh").Length, Is.LessThanOrEqualTo(80), key);
                }
                if (!key.StartsWith("say.", StringComparison.Ordinal) || key == "say.begin") continue;
                Assert.That(words.Say(key, "en").Length, Is.LessThanOrEqualTo(90), key);
                Assert.That(words.Say(key, "zh").Length, Is.LessThanOrEqualTo(40), key);
            }
        }

        /// <summary>Every name and line a level's data can ask for is in its words, in both languages, and no two languages share a line.</summary>
        public static void WordsComplete(StoryLevel level, StoryWords words)
        {
            var keys = new List<string> { "act.take", "act.open", "act.rest", "act.wait", "say.rest", "say.death", "say.locked" };
            keys.AddRange(level.Areas.Select(a => "area." + a.Id));
            keys.AddRange(level.Items.Select(i => "item." + i.Id));
            keys.AddRange(level.Actions.Select(a => "act." + a.Id));
            keys.AddRange(level.Ends.Select(e => "end." + e.Id));
            keys.AddRange(level.Triggers.Where(t => t.Say != null).Select(t => t.Say));
            if (level.Settings.StartSay != null) keys.Add(level.Settings.StartSay);
            keys.AddRange(level.Actions.Where(a => a.Say != null).Select(a => a.Say));
            keys.AddRange(level.Looks.SelectMany(l => new[] { "look." + l.Id, "look." + l.Id + ".name" }));
            if (level.Looks.Count > 0) keys.AddRange(new[] { "act.look", "act.read" });
            keys.AddRange(level.Ends.SelectMany(e => e.Card.Select(c => c.Word)));
            if (level.Settings.TideSays) keys.AddRange(level.Tides.Select(t => "tide." + t));
            if (level.Settings.LeaveAsks) keys.AddRange(new[] { "act.leave", "say.not_with_you" });
            if (level.Items.Exists(i => i.Carrier != null)) keys.Add("say.locked_key");
            foreach (string key in keys)
            {
                Assert.That(words.Has(key), key);
                Assert.That(words.Say(key, "en"), Is.Not.Empty, key);
                Assert.That(words.Say(key, "zh"), Is.Not.Empty, key);
                Assert.That(words.Say(key, "zh"), Is.Not.EqualTo(words.Say(key, "en")), key);
                Assert.That(words.Say(key), Is.EqualTo(words.Say(key, "en")), "the game's language today");
            }
        }

        /// <summary>
        /// Walks a written way by its own links and the shared ones, as a player following it would: he takes what lies where he passes, does the
        /// deeds it names ("!deed"), and waits a bell where the tide holds the next step. The ending it reaches (null for none), and the rooms entered.
        /// </summary>
        public static string WalkWay(StoryLevel level, string way, out int rooms)
        {
            var ways = new[] { way };
            StoryFacts facts = StoryRules.Begin(level);
            List<string> route = level.Ways[way];
            rooms = 0;
            for (int i = 1; i < route.Count; i++)
            {
                string step = route[i];
                StoryMove move = null;
                for (int tries = 0; tries < 2 && move == null; tries++)
                {
                    for (;;)
                    {
                        StoryMove take = StoryRules.Moves(level, facts, ways).Find(m => m.Kind == StoryMoveKind.Take);
                        if (take == null) break;
                        StoryRules.Apply(level, facts, take);
                    }
                    move = StoryRules.Moves(level, facts, ways).Find(m => m.ToString() == step);
                    if (move == null && !step.StartsWith("!", StringComparison.Ordinal)) StoryRules.Apply(level, facts, new StoryMove { Kind = StoryMoveKind.Wait });
                }
                if (move == null) Assert.Fail("the way " + way + " cannot do '" + step + "' from " + facts.Area);
                StoryRules.Apply(level, facts, move);
                if (move.Kind == StoryMoveKind.Walk) rooms += 1;
            }
            return StoryRules.Ending(level, facts)?.Id;
        }
    }
}
