// What the story's battles are made with (slice B3-S2): the tables and cast makers, the life's readers (storyHeroInputs, storyComradeFighter) and the
// placers the Korea and Liaodong battles share. One kit builds the registry of battles (StoryBattles), as the source's modules share their imports.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Engine;

namespace Hacs.Game.Story
{
    public sealed class StoryBattleKit
    {
        public readonly Tables T;
        public readonly CastMakers Cast;
        public readonly StoryLife Life;
        public readonly StoryDeploy Deploy;
        public readonly StoryKorea Korea;
        public readonly StoryNorth North;
        public readonly QiJiguang Qi;
        public readonly ScenariosTables Scenarios;
        public readonly Hacs.Sim.AI.AiData Ai;

        public StoryBattleKit(Tables t, CastMakers cast, StoryLife life, StoryDeploy deploy, ScenariosTables scenarios, Hacs.Sim.AI.AiData ai)
        {
            T = t;
            Cast = cast;
            Life = life;
            Deploy = deploy;
            Scenarios = scenarios;
            Ai = ai;
            Korea = new StoryKorea(t, cast);
            North = new StoryNorth(t);
            Qi = new QiJiguang(cast, scenarios);
        }

        /// <summary>The army's coat colour for each kit (the Korea battles' `design`: Ming kits, 0 for the elite infantry's olive coat, 3 the brigandine, 5 the household's crimson).</summary>
        public static readonly IReadOnlyDictionary<string, double> KoreaDesign = new Dictionary<string, double>
        {
            ["mingEliteInfantry"] = 0, ["mingBrigandine"] = 3, ["mingElite"] = 5, ["mingGarrison"] = 0,
        };
    }
}
