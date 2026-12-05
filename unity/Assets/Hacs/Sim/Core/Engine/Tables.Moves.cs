// moves.js's tables on Tables (C2's Moves, read from Sim/Data/moves.json), for the modules that look a man's style or a move up by key
// (STYLES[fighter.style], MOVES[name]): added by slice C7.5a (grappling.js, quadruped.js). Tables.cs's Load builds it, its constructor and With carry it.
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>moves.js: MOVES, DEFENCES, STYLES, STRATEGIES and the lists derived from them.</summary>
        public readonly Moves Moves;
    }
}
