using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    public sealed partial class Command
    {
        /// <summary>
        /// A fall back's pace now (m/s; Unity's own: CommandFns.KeepPace), NaN before its first look; when that look was (world.Time); and whether an enemy is near any man of it (CommandFns.EaseFrom).
        /// </summary>
        internal double Pace = double.NaN, PaceAt = double.NegativeInfinity;
        internal bool FoeNear;

        /// <summary>A fall back: the way to the enemy as it was when the order came, and by how much (rad) the line turns aside for what bars its way (CommandFns.WayBack).</summary>
        internal double[] SetWay;
        internal double Aside;

        // (The list the men's paces are sorted in, kept so that no look makes a new one.)
        internal readonly List<double> Paces = new List<double>();
    }
}
