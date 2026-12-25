using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>What the general of a side nobody plays keeps in mind between his looks at the field (Unity's own; AI/FieldGeneralFns.cs): when he looks next, when he last gave an order,
    /// and how many looks running he has seen his foot with no enemy before them.</summary>
    public sealed class FieldGeneral
    {
        public double LooksAt, OrderedAt = double.NegativeInfinity;
        public int Unopposed;
        /// <summary>The side's men at the start: under FieldGeneralFns.LeastMen it has no general's orders.</summary>
        public int Men;
    }

    public sealed partial class World
    {
        /// <summary>Each side's general's mind by corner, for the sides nobody plays; null until the first look.</summary>
        public Dictionary<string, FieldGeneral> FieldGenerals { get; internal set; }

        /// <summary>The sides nobody plays are given no orders, as before there were generals: for measuring one against the other (Tests/Bench/GeneralBench.cs).</summary>
        public bool NoFieldGenerals;
    }
}
