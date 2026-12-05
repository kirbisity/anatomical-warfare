// Slice C7.5c: the shot modules' own tables (Physics/ShotTables.cs: suppression.js, cover.js, ranged.js, net.js, throwable.js,
// beltpistol.js), made with each Tables and immutable after. A property, not a field: the tables' identity walk (SnapshotTables, which
// binds the probe's table rows) reads the generated modules' public fields only, and these are not rows of any snapshot.
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>The module tables of the shot modules (C7.5c).</summary>
        public Physics.ShotTables Shot { get; } = new Physics.ShotTables();
    }
}
