// Interface stub (unity/ENGINE-DESIGN.md section 1.3). What the source keeps in module-level variables, per world.
// A fresh World has these as a fresh JS process has them. src/simsnapshot.js does not write them (it writes `world`);
// a parity probe does, beside the world, in the one row table (design 4.4).
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>How long a module-level value means something. The probes' dump list is derived from it (design 4.4).</summary>
    public enum Lifetime
    {
        /// <summary>Written before it is read within one call: never dumped.</summary>
        Scratch,
        /// <summary>Crosses phases inside one substep: dumped at substep-phase boundaries.</summary>
        Substep,
        /// <summary>Crosses phases inside one step (or one think): dumped at every phase boundary.</summary>
        Step,
        /// <summary>Outlives the step: dumped at every boundary, and with every whole-step snapshot.</summary>
        Carried,
    }

    /// <summary>A module-level value's lifetime and the module it was in (the JS hook that can see it: one per module).</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class LivesAttribute : System.Attribute
    {
        public readonly Lifetime Lifetime;
        public LivesAttribute(Lifetime lifetime) { Lifetime = lifetime; }
    }

    /// <summary>
    /// Former module state, one member per source module (`Physics` for physics.js; `CrowdGrid`, `Ai`, `WalkField` ... are
    /// added as partials by the slices that port them). A probe's `engine` object has the same shape: `{ physics: {...}, crowdgrid: {...} }`.
    /// </summary>
    public sealed partial class EngineState
    {
        public PhysicsState Physics = new PhysicsState();
    }

    /// <summary>physics.js's module-level variables. Every field carries its lifetime; keys are the source's names.</summary>
    public sealed class PhysicsState
    {
        /// <summary>
        /// :5070 `stepStamp`: +1 at :5079 (in the source, for any world's step); stamps limbCache :6819-6827, which a snapshot
        /// carries (`fighter.limbCache.stamp`). Per world here: a stamp that differs only makes limbShares work the shares out again.
        /// </summary>
        [Lives(Lifetime.Carried)] public int StepStamp;

        // ---- one step's: filled by physicalMen :5262 after chooseDetail, read by every substep (:5136-5177, :8039-8112) ----
        [Lives(Lifetime.Step)] public byte[] StepEvery = new byte[0];                 // :5250 Uint8Array, grown to count * 2 at :5266
        [Lives(Lifetime.Step)] public byte[] Posed = new byte[0];                     // :5251
        /// <summary>:5252-5253. The same Fighter objects as world.Fighters: one row table keeps them shared.</summary>
        [Lives(Lifetime.Step)] public List<Fighter> Bodies = new List<Fighter>();
        [Lives(Lifetime.Step)] public List<int> BodyIndex = new List<int>();
        /// <summary>:8013 `crowdNeighbours`: emptied per man by physicalMen :5296, filled and read by collideCrowd :8073-8112.</summary>
        [Lives(Lifetime.Step)] public List<List<int>> CrowdNeighbours = new List<List<int>>();
        /// <summary>stepWorld's locals that its phases share (:5120-5121 `h`, `stride`): not module state in the source; the probe dumps them all the same.</summary>
        [Lives(Lifetime.Step)] public double H;
        [Lives(Lifetime.Step)] public int Stride;

        // ---- one substep's ----
        [Lives(Lifetime.Substep)] public List<Fighter> Moving = new List<Fighter>();  // :5068, filled :5131-5140, read :5141-5155
        [Lives(Lifetime.Substep)] public List<double> MovingSpan = new List<double>(); // :5254

        // ---- kept between steps by the source, but refilled before every read in physics.js ----
        /// <summary>
        /// :6018 `seenExchanges`: cleared and refilled by markSeenExchanges :6046 (called at :5920), read only by unseenExchange
        /// :6086 (called at :5951 under the same `played`). Membership only (`has`): no order.
        /// </summary>
        [Lives(Lifetime.Scratch)] public OrderedSet<int> SeenExchanges = new OrderedSet<int>();
        /// <summary>:6021-6023: set at :6051-6054, read by watched :6029 and horseWatched :6158 within the same chooseDetail.</summary>
        [Lives(Lifetime.Scratch)] public double WatchX;
        [Lives(Lifetime.Scratch)] public double WatchZ;
        [Lives(Lifetime.Scratch)] public double WatchFar = double.PositiveInfinity;
        [Lives(Lifetime.Scratch)] public List<string> DetailBefore = new List<string>();   // :5902
        [Lives(Lifetime.Scratch)] public OrderedSet<int> TargetedIds = new OrderedSet<int>();    // :5904

        // ---- scratch ----
        [Lives(Lifetime.Scratch)] public double[] MotorAim = new double[3];           // :6592
        [Lives(Lifetime.Scratch)] public double[] MotorVelocity = new double[3];      // :6593
        [Lives(Lifetime.Scratch)] public double[] Want = new double[3];               // :6695
        [Lives(Lifetime.Scratch)] public double[] Accelerations = new double[P.Count * 3]; // :6696
        [Lives(Lifetime.Scratch)] public double[] SegmentPair = new double[12];       // :8201
        [Lives(Lifetime.Scratch)] public double[] CrowdHipX = new double[0];          // :8010, refilled each substep :8038-8048
        [Lives(Lifetime.Scratch)] public double[] CrowdHipZ = new double[0];          // :8011
        [Lives(Lifetime.Scratch)] public double[] CrowdBeyond = new double[0];        // :8012
    }

    /// <summary>
    /// The source's module-level memo caches, one member per source site, added by the slice that ports the site, each
    /// with its verdict (design 1.4). An identity memo (the same key must give the same object: polegrip.js:30, :34) is
    /// state: a probe dumps it and Load sets it. A transparent memo is not dumped and refills itself.
    /// </summary>
    public sealed partial class MemoTables
    {
    }
}
