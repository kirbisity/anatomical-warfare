// The engine contract's views of how a weapon is held (ENGINE-ARCHITECTURE.md 9.2), in a file of their own beside BoutViews.cs (the engine
// director's review 4, section 3: the contract is the files of views a presentation reads, found from IBoutView's; Tests/ContractArchitectureTests.cs).
// Slice B2-3's arms (hrpl.mjs armsChannels: weaponview.js updateArms, drawHeld) read of a weapon in the hand, beyond IHeldView, how it is turned and
// gripped there: its turn, a bow's facing, how its spec says its edge is drawn, and where a sliding grip holds it. Interfaces and plain types
// naming no engine type, as BoutViews.cs; RACE's implementation is Engine/Views.cs.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>How a weapon in the hand is turned and gripped, as a view draws it (weaponview.js drawHeld's reads of the weapon), got from IHeldView.Wield.</summary>
    public interface IWieldView
    {
        /// <summary>Its turn, rad/s about each axis (weapon.spin), read-only; or null.</summary>
        IReadOnlyList<double> Spin { get; }
        /// <summary>The way a bow's back faces, toward the mark (weapon.facing), read-only; or null.</summary>
        IReadOnlyList<double> Facing { get; }
        /// <summary>A bow (spec.bow): drawn with its back to the mark.</summary>
        bool Bow { get; }
        /// <summary>Drawn sights up, as a gun is (spec.edgeUp).</summary>
        bool EdgeUp { get; }
        /// <summary>A polearm's blade, which leads in a cut and hangs down at rest (spec.edgeLeads).</summary>
        bool EdgeLeads { get; }
        /// <summary>Where a sliding grip holds it (polegrip.js gripDrawing); null without one.</summary>
        HeldGrip? Grip { get; }
    }

    /// <summary>A sliding grip as drawn (polegrip.js gripDrawing): whether the weapon is turned end for end, and how far (m) it is moved along its pointing.</summary>
    public struct HeldGrip
    {
        public bool Flipped;
        public double Shift;
    }
}
