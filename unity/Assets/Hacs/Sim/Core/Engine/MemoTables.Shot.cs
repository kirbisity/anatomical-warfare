// Slice C7.5c: the shot modules' memos (ENGINE-DESIGN 1.4), transparent: their values are made from the tables alone, so a world that
// starts them empty (a loaded probe) reckons what one that kept them would. Get-only, as Weapons and Outfits in EngineState.cs: the codec,
// the probe list (probefields.mjs) and EngineFrameTests see public fields only.
namespace Hacs.Sim.Engine
{
    public sealed partial class MemoTables
    {
        /// <summary>ranged.js:562 ARROW_PROJECTILES, :230 referenceSegments, and the ballistics projectile of each gun's table projectile (Physics/Ranged.cs ShotMemo).</summary>
        public Physics.ShotMemo Shot { get; } = new Physics.ShotMemo();
    }
}
