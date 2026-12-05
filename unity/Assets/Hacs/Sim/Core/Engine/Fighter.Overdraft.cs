// The fighter's fields of src/physics/overdraft.js (slice C3a), in the source's names (physics/overdraft.js, physics.js:5384-5407, ai.js:4698, control.js:1536).
namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        /// <summary>`fighter.player`: the man played (control.js directFighter): he may draw past empty.</summary>
        public bool Player;
        /// <summary>`fighter.overdraw`: a man driving himself on past his breath (ai.js). The player flag is the other way in.</summary>
        public bool Overdraw;
        /// <summary>`fighter.faintGrace` (s): null until the first step sets it; `!(faintGrace > 0)` is true for null.</summary>
        public double? FaintGrace;
        /// <summary>`fighter.faintDue`: a draw past the floor marked him to faint (physics.js takes him down).</summary>
        public bool FaintDue;
        /// <summary>`fighter.windDebt`: the wind taken, owed back; null until the first blow (`?? 0`).</summary>
        public double? WindDebt;
        /// <summary>`fighter.blackout`: the black of a faint while it lasts; null until set (`?? 0`).</summary>
        public double? Blackout;
    }
}
