using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// What the chapter machine's tests (slice B3-S3: story-runner, story-scenes, story-heads, story-ranks, interlude) share: the story's modules as a test imports
    /// them (one set per test, its own tables), the stub battle, the life of `lifeAt`, and the wait on another lane's port.
    /// </summary>
    internal sealed class StoryMachine
    {
        private static readonly Lazy<CastMakers> CastLazy = new Lazy<CastMakers>(() => new CastMakers(StoryLifeTests.T, CastTables.Load()));
        internal static Tables T => StoryLifeTests.T;
        internal static CastMakers Cast => CastLazy.Value;

        public readonly StoryChaptersTables Chapters = StoryChaptersTables.Load();
        public readonly StoryScenesTables Scenes = StoryScenesTables.Load();
        public readonly StoryRanks Ranks;
        public readonly StoryLife Life;
        public readonly StoryDeploy Deploy;
        public readonly StoryChapters Kit;
        public readonly StoryRunner Runner;
        public readonly StoryStage Stage;
        public readonly StorySets Sets;
        public readonly StoryFinale Finale;
        public readonly SetSpec SetSpec;

        public StoryMachine()
        {
            Ranks = new StoryRanks(Chapters);
            Life = new StoryLife(T, Cast, Chapters, Ranks);
            Deploy = new StoryDeploy(Chapters, Ranks);
            Kit = new StoryChapters(Chapters, Ranks);
            Runner = new StoryRunner(Life, Ranks, Deploy, Kit, Scenes);
            SetSpec = new SetSpec(Scenes.StorySet);
            Stage = new StoryStage(Scenes, Runner, SetSpec);
            Sets = new StorySets(T, Cast, Life, Scenes, SetSpec);
            Finale = new StoryFinale(Scenes, Runner);
        }

        internal static JsValue S(JsValue value, params string[] path) => StoryLifeTests.S(value, path);

        /// <summary>`CHAPTERS.find((each) => each.n === n)`.</summary>
        public JsValue ChapterN(double n)
        {
            foreach (JsValue each in StoryJs.ListOf(Chapters.Chapters)) if (S(each, "n").Number == n) return each;
            return JsValue.Undefined;
        }

        /// <summary>`CHAPTERS.find((each) => each.battle === id)`.</summary>
        public JsValue ChapterOfBattle(string id)
        {
            foreach (JsValue each in StoryJs.ListOf(Chapters.Chapters)) if (StoryJs.Same(StoryJs.Get(each, "battle"), id)) return each;
            return JsValue.Undefined;
        }

        /// <summary>`storyNewLife(null, { seed, family: STORY_FAMILY, hero: STORY_HERO })`.</summary>
        public JsValue NewLife(double seed) => Life.NewLife(JsValue.Null, seed, Chapters.StoryFamily, Chapters.StoryHero);

        /// <summary>
        /// story-scenes.test.js:28 lifeAt: a life entered to chapter `n` (every comrade who joins by then), then `effects` (flags, family, `dies`) and the men who
        /// `fell` in n.
        /// </summary>
        public JsValue LifeAt(double n, double seed = 5, JsValue effects = default, params string[] fell)
        {
            JsValue life = NewLife(seed);
            foreach (JsValue chapter in StoryJs.ListOf(Chapters.Chapters)) if (S(chapter, "n").Number <= n) Life.EnterChapter(life, chapter, Chapters.Comrades);
            Life.ApplyEffects(life, effects.Kind == JsKind.Undefined ? StoryJs.Obj() : effects);
            foreach (string id in fell) Life.MarkDead(life, JsValue.Of(id), default, default, Pair("战死", "killed"));
            return life;
        }

        internal static JsValue Pair(string zh, string en) => StoryLifeTests.Pair(zh, en);

        /// <summary>
        /// Runs a test body that reaches a part another lane ports: its NotPortedException (the placeholder, naming the source line and the lane) ends the test
        /// as inconclusive, so the join turns it into a run by swapping the placeholder; any other exception is a failure.
        /// </summary>
        internal static void Waiting(Action body)
        {
            try
            {
                body();
            }
            catch (NotPortedException waits)
            {
                Assert.Inconclusive("waits: " + waits.Message);
            }
        }
    }

    /// <summary>A battle as the chapter machine holds it (the test's stub: `{ id: 'stub', setup, seconds: 1 }` with no deploy).</summary>
    internal sealed class StubBattle : IStoryBattle
    {
        public string Id { get; }

        public JsValue Data { get; }

        public StubBattle(string id)
        {
            Id = id;
            Data = StoryJs.Obj(("id", JsValue.Of(id)), ("seconds", JsValue.Of(1)));
        }
    }
}
