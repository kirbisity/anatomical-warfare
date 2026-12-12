// src/sim.js:87 (slice B5s): createSim's call of battlegeneral.js armGenerals, `armGenerals(world, { playerCorner, playerIndex, custom, retainer:
// guardRetainer, guards })`, made on the engine's (AI/BattleGeneralFns.Arm.cs) with what armGenerals reads of the content by import: armycost.js
// noBetterKit (Content/Cost/ArmyCost.cs, over the world's memos) and randomarmy.js guardRetainer (a custom battle's new guards: Content/Setups/RandomArmy.cs GuardRetainer, handed in as `retainer`;
// handed none, a custom battle's call throws). SimSetup.CreateSim takes it as its ArmGeneralsCall, as it takes SimWorld.CreateWorld for createWorld.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public static class SimGenerals
    {
        /// <summary>
        /// sim.js:87 armGenerals as createSim calls it, over <paramref name="content"/> (its kit level: noBetterKit). A level's `guards` (each
        /// side's count: a scenarios.js level's LevelPlain, or a recorded setup's DataNode) are read as numbers by corner.
        /// </summary>
        public static SimSetup.ArmGeneralsCall Of(AiData ai, WorldContent content) => Of(ai, content, null);

        /// <summary>
        /// <see cref="Of(AiData, WorldContent)"/> with a custom battle's retainers: <paramref name="retainer"/> is randomarmy.js guardRetainer
        /// (RandomArmy.GuardRetainer, `(general, index)`), handed to armGenerals for a custom battle only. Null: a custom battle throws, as the
        /// source's guards are not the general's own kind.
        /// </summary>
        public static SimSetup.ArmGeneralsCall Of(AiData ai, WorldContent content, Func<BodyInputs, int, BodyInputs> retainer) => (world, playerCorner, playerIndex, custom, guards) =>
            BattleGeneralFns.ArmGenerals(ai, world, playerCorner, playerIndex, custom, CountsOf(guards),
                (inputs, than) => content.Cost.NoBetterKit(world.Memo, inputs, than),
                // (A custom battle's guards are made by randomarmy.js guardRetainer, the random armies' content, handed in as `retainer`. Handed none, a
                // custom battle would draw its guards as the general's own kind, which is not what the source does there.)
                !custom ? null
                : retainer != null ? (Func<BodyInputs, double, BodyInputs>)((general, index) => retainer(general, (int)index))
                : throw new NotPortedException("sim.js:87 randomarmy.js guardRetainer (a custom battle's retainers: hand RandomArmy.GuardRetainer to SimGenerals.Of)"));

        /// <summary>`guards`: `{ [corner]: count }`, or null (none: guardCount).</summary>
        private static OrderedMap<string, double> CountsOf(object guards)
        {
            if (guards == null) return null;
            var counts = new OrderedMap<string, double>(jsObjectKeys: true);
            if (guards is LevelPlain plain)
            {
                if (plain.IsNullish) return null;
                for (int i = 0; i < plain.Keys.Count; i++) counts[plain.Keys[i]] = plain[plain.Keys[i]].Number();
                return counts;
            }
            if (guards is DataNode node)
            {
                if (node.IsNull) return null;
                foreach (KeyValuePair<string, DataNode> member in node.Members) counts[member.Key] = member.Value.Number(); // js-for-of (a read)
                return counts;
            }
            throw new NotPortedException("sim.js:87 armGenerals' `guards` of a " + guards.GetType().Name + " (a level's counts by corner are read from its data)");
        }
    }
}
