// The tables of flame.js, artillery.js and tableduel.js (slice C7.5e), and moves.js's (STYLES: tableduel.js ghostable reads it).
// Tables.cs's Load builds them, its constructor and With carry them. TABLE_DUEL itself is the Config's (a per-fight switch: Config.TableDuel.cs).
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>physics/flame.js FLAME.</summary>
        public readonly Physics.FlameTable Flame;

        /// <summary>physics/artillery.js ARTILLERY.</summary>
        public readonly Physics.ArtilleryTable Artillery;

        /// <summary>tableduel.js:92 `strengths` (strengthTables over RATINGS): a lazy constant of the source, built here once (ENGINE-DESIGN 1.4).</summary>
        public readonly Physics.TableStrengths TableStrengths;

        /// <summary>moves.js: MOVES, STYLES (Sim/Data/moves.json).</summary>
        public readonly Moves Moves;
    }
}
