// audio/surface.js's module memos (slice SURF): `watersOf` (:55, a stage's bodies of water by its def) and `stylesOf` (:56, each floor part's
// style by the terrain), two WeakMaps (Physics/Surface.cs SurfaceMemo). Both are read only under world.stage, whose water throws until IStage.
// Get-only, as MemoTables.Artillery: the codec, the probe list and EngineFrameTests see public fields only.
namespace Hacs.Sim.Engine
{
    public sealed partial class MemoTables
    {
        /// <summary>audio/surface.js:55-56 `watersOf`, `stylesOf`.</summary>
        public Physics.SurfaceMemo Surface { get; } = new Physics.SurfaceMemo();
    }
}
