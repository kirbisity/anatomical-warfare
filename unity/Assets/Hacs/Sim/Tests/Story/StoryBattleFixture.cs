// What the story-battle tests share (slice B3-S2): the source's modules as a test imports them, built once. T, the cast makers, the kit the battles are
// made with (StoryBattleKit), STORY_BATTLES (StoryBattles), the runner's battle half and tools/storynorth.js (StoryNorthLife); `Made` is createWorld of
// a setup as the game's content gives it (PLACE_ENV's lie, armycost.js kitLevel: WorldContent.Given).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Story;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    internal static class StoryBattleFixture
    {
        public static Tables T => StoryLifeTests.T;
        public static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        public static readonly Lazy<CastMakers> Cast = new Lazy<CastMakers>(() => new CastMakers(T, CastTables.Load()));
        public static readonly Lazy<StoryChaptersTables> Chapters = new Lazy<StoryChaptersTables>(() => StoryChaptersTables.Load());
        public static readonly Lazy<StoryRanks> Ranks = new Lazy<StoryRanks>(() => new StoryRanks(Chapters.Value));
        public static readonly Lazy<StoryDeploy> Deploy = new Lazy<StoryDeploy>(() => new StoryDeploy(Chapters.Value, Ranks.Value));
        public static readonly Lazy<StoryBattleKit> Kit = new Lazy<StoryBattleKit>(() =>
            new StoryBattleKit(T, Cast.Value, new StoryLife(T, Cast.Value, Chapters.Value, Ranks.Value), Deploy.Value, ScenariosTables.Load(), Ai));
        public static readonly Lazy<StoryBattles> Battles = new Lazy<StoryBattles>(() => new StoryBattles(Kit.Value));
        public static readonly Lazy<StoryNorthLife> North = new Lazy<StoryNorthLife>(() => new StoryNorthLife(T, Cast.Value, Ai));
        public static readonly Lazy<WorldContent> Content = new Lazy<WorldContent>(() => WorldContent.Load(T));

        public static StoryBattle Battle(string id) => Battles.Value.Get(id) ?? throw new ArgumentException("no story battle " + id);

        /// <summary>storyNorthLife(battle, { rank, place }) (tools/storynorth.js:15).</summary>
        public static JsValue Life(StoryBattle battle, string rank = "squadLeader", string place = "front") => North.Value.Life(battle, rank, place);

        /// <summary>createWorld(setup.fighters, setup.options) with the content's lie and kit level given (the options are the setup's own, which the content is given to).</summary>
        public static World Made(StorySetup setup)
        {
            var entries = new List<WorldEntry>(setup.Fighters.Count);
            foreach (StoryFighter fighter in setup.Fighters) entries.Add(new WorldEntry { Inputs = fighter.Inputs, Corner = fighter.Corner });
            return Hacs.Sim.Engine.Sim.CreateWorld(T, entries, Content.Value.Given(setup.Options));
        }
    }
}
