namespace Hacs.Sim.Engine
{
    /// <summary>The stretches of a wall that join end to end, as one: a wall drawn over several points bends where they meet, and does not stop there.</summary>
    public sealed class WallRun
    {
        /// <summary>From its one end to its other (m).</summary>
        public double Length;
        /// <summary>It comes back to where it began: it has no end to go round.</summary>
        public bool Closed;
    }

    public sealed partial class Wall
    {
        /// <summary>(Unity's own.) The run this stretch is part of, null for a stretch by itself.</summary>
        internal WallRun Run;
        /// <summary>How far along its run it begins (m); every stretch of a run goes the same way along it.</summary>
        internal double RunFrom;
    }
}
