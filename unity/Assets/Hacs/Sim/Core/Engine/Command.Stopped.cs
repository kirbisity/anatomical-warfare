using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    public sealed partial class Command
    {
        /// <summary>Falling back (Unity's own): the men who can go no further, by id, each with the place (x, z) where he stopped; the others go on (CommandFns.MarchOn). Null: nobody has.</summary>
        internal Dictionary<double, double[]> Stopped;
    }
}
