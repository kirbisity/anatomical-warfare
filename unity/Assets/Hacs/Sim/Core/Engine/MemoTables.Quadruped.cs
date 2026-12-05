// quadruped.js's module memo (slice C7.5a; ENGINE-DESIGN 1.4 lists QUAD_BODIES as transparent: the code says otherwise).
// Verdict: NOT transparent. QUAD_BODIES (quadruped.js:64, a WeakMap by body) keeps an entry until the body's gear.foot or gear.accel
// changes (:77-78), but quadBody reads `body.masses`, which physics.js:300-303 addParticleMass changes when a weapon or shield is taken
// up or let go: the entry keeps the figures of the masses it was made with, and a continuous run reads those. Kept here as the source
// keeps it. Not dumped: a get-only property, as MemoTables.Artillery, until a probe hook exposes QUAD_BODIES (probe/hooks.mjs makes it a
// Map; gen-shape's probe list): then it becomes a [Memo("quadruped")] field. Until then a loaded world starts with it empty, as a JS
// save/load does (simsnapshot.js does not carry it), so a loaded world may differ from the continuous run it was taken from.
namespace Hacs.Sim.Engine
{
    public sealed partial class MemoTables
    {
        /// <summary>quadruped.js:64 `QUAD_BODIES`: quadBody's figures by body.</summary>
        public Physics.QuadrupedMemo Quadruped { get; } = new Physics.QuadrupedMemo();
    }
}
