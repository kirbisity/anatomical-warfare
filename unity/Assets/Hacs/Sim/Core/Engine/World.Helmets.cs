using System;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class World
    {
        /// <summary>WorldOptions.HelmetHigh, for the men who go under something low (Physics/Intent.LowOver.cs).</summary>
        internal Func<BodyInputs, double[]> HelmetHigh;
    }
}
