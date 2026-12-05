// artillery.js's module memo (slice C7.5e; ENGINE-DESIGN 1.4: "identity memo if arrows or balls hold the object").
// Verdict: an IDENTITY memo. Every ball of a gun and load holds GUN_PROJECTILES' one object (artillery.js:362, :379), and ballistics.js keys its
// drag-shape and range-table caches by it (in the port, fields of the Projectile itself). So after a probe is loaded, a new shot must take the
// object the balls already in the air hold, or the snapshot's sharing differs. It is held here as a get-only property (transparent: not dumped)
// until a probe hook exposes GUN_PROJECTILES (probe/hooks.mjs, gen-shape's probe list): then it becomes a [Memo("artillery")] field.
namespace Hacs.Sim.Engine
{
    public sealed partial class MemoTables
    {
        /// <summary>artillery.js:381 `GUN_PROJECTILES`: each gun's projectile by `kind:load`.</summary>
        public Physics.ArtilleryMemo Artillery { get; } = new Physics.ArtilleryMemo();
    }
}
