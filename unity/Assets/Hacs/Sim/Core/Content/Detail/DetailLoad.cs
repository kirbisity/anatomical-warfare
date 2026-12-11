// src/detailload.js (slice B6b): the simulation's load shed by a cost model, not by the clock (the web source's rule, KB spec
// 2026-11-26-native-port: what changes a fight's outcome is decided from the fight itself). modelledCost (:63), keepDetailLoad (:85) and
// simBudgetOf (:58) over DetailLoadTables.g.cs (gen-detailload.mjs), line for line, and worldDetailShare (:104) over the state it keeps.
// The world's own state, `world.detailLoad` (:105 `world.detailLoad ??= newDetailLoad()`), is a key the engine's World does not hold yet: the
// state is DetailLoadState here and the caller (the step) keeps one per world until Engine/World.Fields has it (unity/Docs~/lead/needs/b6b.md).
using System;
using Hacs.Sim.Engine;

namespace Hacs.Content
{
    /// <summary>detailload.js newDetailLoad(): `{ share: 1, smoothed: null, slowFor: 0, easyFor: 0 }`.</summary>
    public sealed class DetailLoadState
    {
        public double Share = 1;
        public double? Smoothed;
        public double SlowFor;
        public double EasyFor;
    }

    public sealed class DetailLoad
    {
        private readonly DetailLoadTables _tables;

        public DetailLoad(DetailLoadTables tables)
        {
            _tables = tables;
        }

        /// <summary>:58 simBudgetOf(quality): a quality tier's budget by its name (anything unknown, or none, is `high`).</summary>
        public SimBudget BudgetOf(string quality) => quality != null && _tables.SimBudget.TryGetValue(quality, out SimBudget budget) ? budget : _tables.SimBudget["high"];

        /// <summary>:63 modelledCost(load, cost): a step's cost (ms on the reference machine) from its counts.</summary>
        public double ModelledCost(StepLoad load)
        {
            SimCost cost = _tables.SimCost;
            return cost.Base + cost.Full * load.Full + cost.Unseen * load.Unseen + cost.Coarse * load.Coarse + cost.Pose * load.Pose + cost.HorseFull * load.HorseFull + cost.HorseCoarse * load.HorseCoarse;
        }

        private static double Round(double share) => Math.Round(share * 1000, MidpointRounding.AwayFromZero) / 1000;

        /// <summary>:85 keepDetailLoad(load, cost, seconds, budget): one step's measure; the share after it (`load.Share`, changed in place).</summary>
        public double Keep(DetailLoadState load, double cost, double seconds, SimBudget budget)
        {
            DetailLoadConfig config = _tables.DetailLoad;
            if (!(cost >= 0)) return load.Share;
            load.Smoothed = load.Smoothed == null ? cost : load.Smoothed + (cost - load.Smoothed) * config.Smoothing;
            load.SlowFor = load.Smoothed > budget.Ms ? load.SlowFor + seconds : 0;
            load.EasyFor = load.Smoothed <= budget.Ms * config.EasyShare ? load.EasyFor + seconds : 0;
            if (load.SlowFor >= config.SlowSeconds && load.Share > budget.Floor)
            {
                load.Share = Round(Math.Max(budget.Floor, load.Share - config.By));
                load.SlowFor = 0;
            }
            else if (load.EasyFor >= config.EasySeconds && load.Share < 1)
            {
                load.Share = Round(Math.Min(1, load.Share + config.By));
                load.EasyFor = 0;
            }
            return load.Share;
        }

        /// <summary>:104 worldDetailShare(world, seconds): a large battle's share for the step about to be taken, from the last step's counts (none yet: the share as it is).</summary>
        public double WorldDetailShare(DetailLoadState load, StepLoad stepLoad, string simQuality, double seconds)
        {
            if (stepLoad == null) return load.Share;
            return Keep(load, ModelledCost(stepLoad), seconds, BudgetOf(simQuality));
        }
    }
}
