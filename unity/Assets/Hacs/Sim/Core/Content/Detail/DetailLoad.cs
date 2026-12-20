// src/detailload.js (slice B6b): the simulation's load shed by a cost model, not by the clock (the web source's rule, KB spec
// 2026-11-26-native-port: what changes a fight's outcome is decided from the fight itself). modelledCost (:63), keepDetailLoad (:85) and
// simBudgetOf (:58) over DetailLoadTables.g.cs (gen-detailload.mjs), line for line, and worldDetailShare (:107) over the state it keeps.
// The world's own state, `world.detailLoad` (:108 `world.detailLoad ??= newDetailLoad()`), is the census' World.DetailLoad since B-CEN (its class
// DetailLoadState, shape-overrides ADDED: the literal's four keys); the step (sim.js:204 thinkStep, Game/SimStep.cs) asks it of the world.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class DetailLoadModel
    {
        private readonly DetailLoadTables _tables;

        public DetailLoadModel(DetailLoadTables tables)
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

        private static double Round(double share) => Js.Round(share * 1000) / 1000;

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
                load.Share = Round(Js.Max(budget.Floor, load.Share - config.By));
                load.SlowFor = 0;
            }
            else if (load.EasyFor >= config.EasySeconds && load.Share < 1)
            {
                load.Share = Round(Js.Min(1, load.Share + config.By));
                load.EasyFor = 0;
            }
            return load.Share;
        }

        /// <summary>:79 newDetailLoad(): `{ share: 1, smoothed: null, slowFor: 0, easyFor: 0 }`.</summary>
        public static DetailLoadState NewDetailLoad() => new DetailLoadState { Share = 1, Smoothed = null, SlowFor = 0, EasyFor = 0 };

        /// <summary>
        /// :107 worldDetailShare(world, seconds): a large battle's share for the step about to be taken, from the last step's counts (world.stepLoad;
        /// none yet: the share as it is), the world's own state (world.detailLoad, made on the first ask) walked against its quality's budget.
        /// </summary>
        public double WorldDetailShare(World world, double seconds)
        {
            // (`world.detailLoad ??= newDetailLoad()`: the key added on the first write.)
            if (world.DetailLoad == null)
            {
                world.DetailLoad = NewDetailLoad();
                world.JsSet("detailLoad");
            }
            DetailLoadState load = world.DetailLoad;
            return WorldDetailShare(load, world.StepLoad, world.SimQuality, seconds);
        }

        /// <summary>(lane pace) The pace tables (levels and the controller's thresholds).</summary>
        public PaceTables Pace => _tables.Pace;

        /// <summary>
        /// (lane pace) The step's pace level put in force on the world (world.Engine.Pace): the level's levers copied from its row. Level 0 (or below)
        /// is the simulation as it is; a level past the deepest is the deepest.
        /// </summary>
        public void ApplyPace(World world, int level)
        {
            PaceNow now = world.Engine.Pace;
            PaceTables tables = _tables.Pace;
            int at = level <= 0 ? 0 : level > tables.Deepest ? tables.Deepest : level;
            if (at == now.Level) return;
            PaceLevel row = tables.At(at);
            now.Level = at;
            now.ShareCap = row.ShareCap;
            now.BeatScale = row.BeatScale;
            now.PoseEvery = row.PoseEvery;
            now.RootEvery = row.RootEvery;
            now.FrameEvery = row.FrameEvery;
            now.HoldUnperceived = row.HoldUnperceived;
            now.NearFar = tables.NearFar;
            now.InFullFloor = tables.InFullFloor;
        }

        /// <summary>worldDetailShare's walk over a given state, step load and quality (DetailLoadTests replays the probe's scripts through it).</summary>
        public double WorldDetailShare(DetailLoadState load, StepLoad stepLoad, string simQuality, double seconds)
        {
            if (stepLoad == null) return load.Share;
            return Keep(load, ModelledCost(stepLoad), seconds, BudgetOf(simQuality));
        }
    }
}
