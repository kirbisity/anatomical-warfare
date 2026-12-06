// Slice C7.3b (intent): what its code calls that is not its own, in one place, so integration is one file's work.
// (1) Placeholders (D20): none compiled yet; updateIntent (not yet in the build) reaches C7.1 part 2 (physics.js :298-1906, :2109-2945).
// (2) Adapters to merged code: Fighter as overdraft.js's IOverdraftFighter (nothing on Fighter implements it yet; FieldWorks has the same),
//     and C7.2's verbatim copy of bladeFor (SolverPending), which I1 replaces with C7.1's.
// (3) Census stand-ins (D19): keys the census never saw; deflect.js:96's event.big is a CensusGap throw (IntentDeflect.cs BreakOpen),
//     its tripwire IntentStandInTests.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class IntentFns
    {
        // ---- (2) adapters ----------------------------------------------------------------------------------------------------------------

        /// <summary>overdraft.js:35 drawStamina(fighter, amount), on a Fighter.</summary>
        internal static void DrawStamina(World world, Fighter fighter, double amount) => Overdraft.DrawStamina(world.Tables.Config, new StaminaOf(fighter), amount);

        /// <summary>overdraft.js:12 overdraws(fighter), on a Fighter.</summary>
        internal static bool Overdraws(Fighter fighter) => fighter.Player == true || fighter.Overdraw == true;

        /// <summary>A Fighter as IOverdraftFighter: drawStamina reads player, overdraw, stamina and faintGrace and writes stamina and faintDue (true only).</summary>
        private sealed class StaminaOf : IOverdraftFighter
        {
            private readonly Fighter _fighter;

            public StaminaOf(Fighter fighter) { _fighter = fighter; }

            public bool Player => _fighter.Player == true;
            public bool Overdraw => _fighter.Overdraw == true;
            public double Stamina { get => _fighter.Stamina; set => _fighter.Stamina = value; }
            public double? FaintGrace => _fighter.FaintGrace;
            public bool FaintDue { get => JsTruth.Of(_fighter.FaintDue); set => _fighter.FaintDue = JsValue.Of(value); }
            public double? WindDebt { get => _fighter.WindDebt; set => _fighter.WindDebt = value ?? double.NaN; }
            public double? Blackout => _fighter.Blackout.Kind == JsKind.Number ? _fighter.Blackout.Number : (double?)null;
        }

        /// <summary>physics.js:452 bladeFor(fighter, spec) (C7.1's): C7.2's verbatim copy, SolverPending.BladeFor, until I1.</summary>
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec) => SolverPending.BladeFor(fighter, spec);
    }
}
