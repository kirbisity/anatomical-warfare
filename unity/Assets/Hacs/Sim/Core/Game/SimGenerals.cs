// src/sim.js:87 (slice B5s): createSim's call of battlegeneral.js armGenerals, `armGenerals(world, { playerCorner, playerIndex, custom, retainer:
// guardRetainer, guards })`, made on the engine's (AI/BattleGeneralFns.Arm.cs) with what armGenerals reads of the content by import: armycost.js
// noBetterKit (Content/Cost/ArmyCost.cs, over the world's memos) and randomarmy.js guardRetainer (a custom battle's new guards: not ported,
// BattleGeneralFns.AddGuards throws). SimSetup.CreateSim takes it as its ArmGeneralsCall, as it takes SimWorld.CreateWorld for createWorld.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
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
        public static SimSetup.ArmGeneralsCall Of(AiData ai, WorldContent content) => (world, playerCorner, playerIndex, custom, guards) =>
            BattleGeneralFns.ArmGenerals(ai, world, playerCorner, playerIndex, custom, CountsOf(guards),
                (inputs, than) => content.Cost.NoBetterKit(world.Memo, inputs, than));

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
