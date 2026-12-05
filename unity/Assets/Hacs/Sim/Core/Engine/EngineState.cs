// Interface stub (unity/ENGINE-DESIGN.md section 1.3). What the source keeps in module-level variables, per world.
// A fresh World has these as a fresh JS process has them; a snapshot does not carry them (src/simsnapshot.js writes `world` only).
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// Former module state of the stepping modules. Partial: a satellite's own module state goes in its own file
    /// (EngineState.CrowdGrid.cs, EngineState.Ai.cs ...). `Carried` fields can change a later step's result; the rest
    /// are refilled before they are read within one step (scratch), and are here only because statics are banned.
    /// </summary>
    public sealed partial class EngineState
    {
        // ---- carried from step to step ----
        /// <summary>
        /// physics.js:5070 `stepStamp`: counts outer steps (in the source, any world's), +1 at :5079; stamps limbCache :6819-6827,
        /// which a snapshot does carry (`fighter.limbCache.stamp`). Per world here: a cache is one man's, and a stamp that
        /// differs only makes limbShares work its shares out again.
        /// </summary>
        [Carried] public int StepStamp;

        // ---- kept between steps by the source, but refilled before every read in physics.js ----
        /// <summary>
        /// physics.js:6018 `seenExchanges`: cleared and refilled by markSeenExchanges :6046 (called at :5920 when the fight is
        /// watched), read only by unseenExchange :6086 (called at :5951 under the same `played`). Membership only (`has`): no order.
        /// </summary>
        public readonly HashSet<int> SeenExchanges = new HashSet<int>();
        /// <summary>physics.js:6021-6023 `watchX`, `watchZ`, `watchFar`: set at :6051-6054, read by watched :6029 and horseWatched :6158.</summary>
        public double WatchX;
        public double WatchZ;
        public double WatchFar = double.PositiveInfinity;
        /// <summary>physics.js:8013 `crowdNeighbours`: emptied per man by physicalMen :5296, filled and read by collideCrowd :8073-8112.</summary>
        public readonly List<List<int>> CrowdNeighbours = new List<List<int>>();

        // ---- one step's (filled by physicalMen :5262 after chooseDetail, read by every substep) ----
        /// <summary>physics.js:5250 `stepEvery` (Uint8Array, grown to count * 2 at :5266).</summary>
        public byte[] StepEvery = new byte[0];
        /// <summary>physics.js:5251 `posed`.</summary>
        public byte[] Posed = new byte[0];
        /// <summary>physics.js:5252-5253 `bodies`, `bodyIndex`.</summary>
        public readonly List<Fighter> Bodies = new List<Fighter>();
        public readonly List<int> BodyIndex = new List<int>();
        /// <summary>The step's locals shared by its phases (physics.js:5120-5121 `h`, `stride`).</summary>
        public double H;
        public int Stride;

        // ---- one substep's ----
        /// <summary>physics.js:5068 `moving`, :5254 `movingSpan`.</summary>
        public readonly List<Fighter> Moving = new List<Fighter>();
        public readonly List<double> MovingSpan = new List<double>();
        /// <summary>physics.js:6592-6593 `motorAim`, `motorVelocity`; :6695-6696 `want`, `accelerations`.</summary>
        public readonly double[] MotorAim = new double[3];
        public readonly double[] MotorVelocity = new double[3];
        public readonly double[] Want = new double[3];
        public readonly double[] Accelerations = new double[P.Count * 3];
        /// <summary>physics.js:8201 `segmentPair`.</summary>
        public readonly double[] SegmentPair = new double[12];
        /// <summary>physics.js:8010-8012 `crowdHipX`, `crowdHipZ`, `crowdBeyond` (grown to count * 2 at :8030).</summary>
        public double[] CrowdHipX = new double[0];
        public double[] CrowdHipZ = new double[0];
        public double[] CrowdBeyond = new double[0];

        // ---- chooseDetail's (physics.js:5902-5904) ----
        /// <summary>`detailBefore`: each man's detail as the step began (null = undefined).</summary>
        public readonly List<string> DetailBefore = new List<string>();
        /// <summary>`targetedIds`.</summary>
        public readonly HashSet<int> TargetedIds = new HashSet<int>();
    }

    /// <summary>Marks module state that outlives a step: a phase probe must dump it, and a parity run must set it.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class CarriedAttribute : System.Attribute { }

    /// <summary>
    /// The source's module-level memo caches (WeakMap / Map by object identity), one member per source site, added by the
    /// slice that ports the site. The same key gives the same object within a world, as in the source within a process.
    /// Sites: design section 1.3.
    /// </summary>
    public sealed partial class MemoTables
    {
    }
}
