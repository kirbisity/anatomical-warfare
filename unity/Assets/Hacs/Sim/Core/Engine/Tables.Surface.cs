// audio/surface.js's tables (slice SURF): STYLE_SURFACE and PLACE_SURFACE, a game's (scratchpad engine-review/REVIEW-1.md 3.2), generated
// (Tools~/gen-surface.mjs, Physics/SurfaceTables.g.cs). Made by a field initializer, so every constructor (Load, With) has them; nothing writes
// them. Slice S2 moves them to the pack (Tests/SurfaceArchitectureTests.cs keeps their baseline row).
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>audio/surface.js STYLE_SURFACE, PLACE_SURFACE (Physics/Surface.cs reads them).</summary>
        public readonly Physics.SurfaceTables Surface = new Physics.SurfaceTables();
    }
}
