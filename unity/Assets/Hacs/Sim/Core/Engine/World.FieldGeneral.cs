using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>What the general of a side nobody plays keeps in mind between his looks at the field (Unity's own; AI/FieldGeneralFns.cs).</summary>
    public sealed class FieldGeneral
    {
        /// <summary>When he looks next, and when he last gave an order (s).</summary>
        public double LooksAt, OrderedAt = double.NegativeInfinity;
        /// <summary>How many looks running he has seen his foot with no enemy before them.</summary>
        public int Unopposed;
        /// <summary>Whether he has given the plan he came with (his first look's orders).</summary>
        public bool Planned;
        /// <summary>The side's men at the start (under FieldGeneralFns.LeastMen it has no general's orders), and the enemy's he counted at his first look.</summary>
        public int Men, Theirs;
        /// <summary>The man he is (FieldGeneralFns.TemperOf): how bold and how quick, each 0 to 1; null until his first look.</summary>
        public double? Bold, Quick;
        /// <summary>What he means to do: "attack" (lead his foot at them) or "stand" (hold his ground with his shot and let them come); null until he has judged.</summary>
        public string Stance;
        /// <summary>Since when his foot have been at the enemy without a break (s; null: they are not), and when he sent his horse in (s; null: not yet).</summary>
        public double? FootAtItSince, HorseSentAt;
    }

    public sealed partial class World
    {
        /// <summary>Each side's general's mind by corner, for the sides nobody plays; null until the first look.</summary>
        public Dictionary<string, FieldGeneral> FieldGenerals { get; internal set; }

        /// <summary>The sides nobody plays are given no orders, as before there were generals: for measuring one against the other (Tests/Bench/GeneralBench.cs).</summary>
        public bool NoFieldGenerals;
    }
}
