// Slice B3-S3 (runner.js): what the chapter machine and its tests call in the battle half, which slice B3-S2 ports (runner.js:258-560: setup, world,
// commandMen, watch, over, outcome, runBattle), the C8 pattern. Each member has the callee's name and shape and throws NotPortedException naming
// its source line, for S2 to replace: S2's `StoryRunner.Battle.cs` declares these members in this same partial class and this file is deleted at the
// join. The one exception is HeadsIn (runner.js:465), pure over the world's events and the heart of test/story-heads.test.js, which is ported
// here as the source has it; S2 may keep this copy or its own.
// The types the members take: StorySetup (SceneSets.cs: the shape of a battle's setup and of a set's), StoryWatch (runner.js:312, below), IStoryBattle
// (StoryRunner.Chapter.cs), and the outcome in the chapters' shape (a plain JsValue: `{ hero, leftPlace, won, comrades, detail }`).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Game.Story
{
    /// <summary>runner.js:312 storyWatch's object: where he stands against his place, step by step.</summary>
    public sealed class StoryWatch
    {
        public double Away, Longest, Farthest;
        public double? Distance;
        public string Way;
        public JsValue ToPlace = JsValue.Null;
        public List<int> Mates;
        public double[] Carried;
        public JsValue LeftPlace = JsValue.Null;
        public double? DecidedAt, DownAt;
        public double[] Place;
    }

    public sealed partial class StoryRunner
    {
        private const string Source = "story/runner.js";

        private static NotPortedException Waits(string what, int line) => new NotPortedException(Source + ":" + line + " " + what + " (B3-S2)");

        /// <summary>runner.js:258 storyBattleSetup(run, seed, deploy): the battle's setup for this life, kept on the run.</summary>
        public StorySetup BattleSetup(StoryRun run, double seed = 1, JsValue deploy = default) => throw Waits("storyBattleSetup", 258);

        /// <summary>runner.js:278 storyBattleWorld(setup, life): the world for a setup, the orders his rank lets him give set on it.</summary>
        public World BattleWorld(StorySetup setup, JsValue life) => throw Waits("storyBattleWorld", 278);

        /// <summary>runner.js:292 storyCommandMen(world, setup, life): whom he commands, as his rank says.</summary>
        public List<int> CommandMen(World world, StorySetup setup, JsValue life) => throw Waits("storyCommandMen", 292);

        /// <summary>runner.js:311 storyWatch(setup).</summary>
        public StoryWatch Watch(StorySetup setup) => throw Waits("storyWatch", 311);

        /// <summary>runner.js:321 storyPlaceOf(world, hero, watch): his place now.</summary>
        public double[] PlaceOf(World world, Fighter hero, StoryWatch watch) => throw Waits("storyPlaceOf", 321);

        /// <summary>runner.js:341 storyIsStorm(setup): a storm of walls.</summary>
        public bool IsStorm(StorySetup setup) => throw Waits("storyIsStorm", 341);

        /// <summary>runner.js:344 storyWatchStep(watch, world, setup, dt).</summary>
        public StoryWatch WatchStep(StoryWatch watch, World world, StorySetup setup, double dt) => throw Waits("storyWatchStep", 344);

        /// <summary>runner.js:441 storyReadOutcome(world, setup, watch): the battle as the story reads it, in the chapters' shape.</summary>
        public JsValue ReadOutcome(World world, StorySetup setup, StoryWatch watch) => throw Waits("storyReadOutcome", 441);

        /// <summary>runner.js:499 storyBattleDone(run, outcome): the outcome into the life and the run (the hero fallen ends the life; judgement cards).</summary>
        public StoryNow BattleDone(StoryRun run, JsValue outcome) => throw Waits("storyBattleDone", 499);

        /// <summary>runner.js:544 storyRunBattle(battle, life, seed, ...): a chapter's battle fought headless.</summary>
        public (World World, StorySetup Setup, StoryWatch Watch, JsValue Outcome) RunBattle(IStoryBattle battle, JsValue life, double seed = 1) => throw Waits("storyRunBattle", 544);

        // ---- runner.js:465 storyHeadsIn (ported here: the heads test is this slice's) -----------------------------------------------------

        /// <summary>The heads taken so far, read on from where the last call left off: `keep` holds the place in the events and the men counted.</summary>
        public sealed class HeadsKeep
        {
            public HashSet<int> Seen;
            public int Cursor;
        }

        /// <summary>runner.js:459 storyHeroKill: an enemy put out of the fight by the hero's own hand (a head of his).</summary>
        private static bool HeroKill(World world, Fighter hero, SimEvent evt)
        {
            if (evt.Attacker != hero.Id || evt.Fighter == null || evt.Fighter.Value == hero.Id) return false;
            // (`STORY_OUT_KINDS.has(event.kind)`: killed, bledOut, died, drowned, knockout, out, severed, finished, fell.)
            switch (evt.Kind)
            {
                case "killed": case "bledOut": case "died": case "drowned": case "knockout": case "out": case "severed": case "finished": case "fell": break;
                default: return false;
            }
            int index = (int)evt.Fighter.Value;
            // (`world.fighters[event.fighter]?.corner !== hero.corner`: no such man is not the hero's corner.)
            return index < 0 || index >= world.Fighters.Count || world.Fighters[index].Corner != hero.Corner;
        }

        /// <summary>runner.js:465 storyHeadsIn(world, hero, keep): the heads the hero has taken in this battle so far, each man once.</summary>
        public int HeadsIn(World world, Fighter hero, HeadsKeep keep)
        {
            if (hero == null) return 0;
            keep.Seen ??= new HashSet<int>();
            // (A world whose events were trimmed: read them again from the first; the set keeps each man once.)
            if (keep.Cursor > world.Events.Count) keep.Cursor = 0;
            for (; keep.Cursor < world.Events.Count; keep.Cursor += 1)
            {
                SimEvent evt = world.Events[keep.Cursor];
                if (HeroKill(world, hero, evt)) keep.Seen.Add((int)evt.Fighter.Value);
            }
            return keep.Seen.Count;
        }
    }
}
