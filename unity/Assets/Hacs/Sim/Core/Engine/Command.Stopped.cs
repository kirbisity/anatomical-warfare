using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    public sealed partial class Command
    {
        /// <summary>
        /// Falling back (Unity's own): the men who can go no further, by id in the order they stopped, each with the place (x, z) where he did; the others go on (CommandFns.MarchOn). Null: nobody
        /// has. The places are kept as they are: whoever reads one does not write to it.
        /// </summary>
        public OrderedMap<double, double[]> Stopped { get; internal set; }

        // (The march's own lists of a step, kept with the order so that no step makes new ones: the men on it by id, and which of them still go on.)
        internal readonly List<double> Marching = new List<double>();
        internal readonly List<int> Going = new List<int>();
    }
}
