// The tables of physics/mounted.js a horse holds (slice C7.5b; the E4a merge): HORSE_SHAPE (:39) and GAITS (:67), the live module's values
// (gen-mounted.mjs -> MountedTables.g.cs) as a robot dog's classes: a horse's `shape` and `gaits` hold these objects by reference
// (createHorse :136 `shape: breed.shape ?? HORSE_SHAPE, gaits: breed.gaits ?? GAITS`), so a Tables holds one of each, made with it and never
// written (a field initializer: Load and With need no step).
namespace Hacs.Sim.Engine
{
    public sealed partial class Tables
    {
        /// <summary>mounted.js:39 HORSE_SHAPE: a horse's shape in units of its withers (x forward, y up, z to its left).</summary>
        public readonly DogShape HorseShape = MountedTables.HorseShape();

        /// <summary>mounted.js:67 GAITS: by speed (m/s, up to), strides a second, each hoof's share of the stride down, when each leg comes down.</summary>
        public readonly DogGait[] Gaits = MountedTables.Gaits();
    }
}
