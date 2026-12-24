// Slice C7.1 part 3: armourCoverOf's cache on a man's kit (src/physics.js:1099-1121), held by the census' GearTraits (gen-shape fills the
// partial; only Core/Engine may declare its other parts).
namespace Hacs.Sim.Engine
{
    public sealed partial class GearTraits
    {
        /// <summary>armourCoverOf's cache (physics.js:1119 `Object.defineProperty(gear, 'coverCache', ...)`, not enumerable): not a key of any record.</summary>
        internal Physics.Arms.KitCover CoverCache;

        /// <summary>Whether CoverCache holds the answer (the source's `gear.coverCache !== undefined`; the answer itself may be null).</summary>
        internal bool CoverCached;

        /// <summary>What each place of the kit stops of a point (Arms.Built), read once from its build: not a key of any record, made again where it is missing.</summary>
        internal Physics.Arms.BuiltProof[] Proof;

        /// <summary>How he sits a horse by his kit and people (Mounted.SeatFor), looked up once: not a key of any record, looked up again where it is missing.</summary>
        internal RiderSeat Seat;

        /// <summary>Whether Seat holds the answer (which may be null).</summary>
        internal bool SeatKnown;
    }
}
