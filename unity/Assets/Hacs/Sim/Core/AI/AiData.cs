// The AI machinery's tables (slice C8a): one object holding the generated table classes of the AI cluster's modules (gen-ai.mjs), so a
// function reads `d.Ai.Ai.Rout.Within` as ai.js reads `AI.rout.within`. Immutable after Load, shared by every world of a run as Engine.Tables
// is; until the lead adds it to Engine.Tables (a seam: Tables is Track A's), functions take it as their first argument.
// The game's tables the cluster's modules hold are not here: the Last Stand's are Hacs.Game's (Core/Game/LastGate/), MATCHUPS Hacs.Content's
// (Core/Content/); no AI file names their types (ENGINE-ARCHITECTURE.md section 8).
using System;

namespace Hacs.Sim.AI
{
    public sealed class AiData
    {
        /// <summary>ai.js AI.</summary>
        public readonly AiTables Ai;
        /// <summary>command.js COMMAND, ORDER_SHAPES, BLOCK_SHAPES, SHAPE_BLOCK_MEN, COMMAND_GROUPS, COMMAND_ORDERS, MARCH_ORDERS and the two keys.</summary>
        public readonly CommandTables Command;
        /// <summary>formation.js DRILL, WINGS.</summary>
        public readonly FormationTables Formation;
        /// <summary>finisher.js FINISHER.</summary>
        public readonly FinisherTables Finisher;
        /// <summary>fearmap.js FEAR_MAP.</summary>
        public readonly FearMapTables FearMap;
        /// <summary>finalcharge.js FINAL_CHARGE.</summary>
        public readonly FinalChargeTables FinalCharge;
        /// <summary>battlegeneral.js BATTLE_GENERAL.</summary>
        public readonly BattleGeneralTables BattleGeneral;
        /// <summary>parrykeen.js PARRY_KEEN.</summary>
        public readonly ParryKeenTables ParryKeen;
        /// <summary>movefit.js MOVE_FIT.</summary>
        public readonly MoveFitTables MoveFit;
        /// <summary>riding.js RIDING.</summary>
        public readonly RidingTables Riding;
        /// <summary>doctrine.js DOCTRINE.</summary>
        public readonly DoctrineTables Doctrine;

        private AiData(Func<string, string> readData)
        {
            // In the modules' import order (a leaf before the module that imports it): movefit, parrykeen, finisher, fearmap, formation,
            // finalcharge, battlegeneral, command, riding, doctrine, then ai.js. None reads another's table at load.
            MoveFit = MoveFitTables.Load(readData);
            ParryKeen = ParryKeenTables.Load(readData);
            Finisher = FinisherTables.Load(readData);
            FearMap = FearMapTables.Load(readData);
            Formation = FormationTables.Load(readData);
            FinalCharge = FinalChargeTables.Load(readData);
            BattleGeneral = BattleGeneralTables.Load(readData);
            Command = CommandTables.Load(readData);
            Riding = RidingTables.Load(readData);
            Doctrine = DoctrineTables.Load(readData);
            Ai = AiTables.Load(readData);
        }

        /// <summary>Builds the tables (none is in Sim/Data: each is its generated file's own values; <paramref name="readData"/> as Tables.Load's).</summary>
        public static AiData Load(Func<string, string> readData) => new AiData(readData);
    }
}
