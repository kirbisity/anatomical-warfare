// duel-sight (the port's own): what a man sees through the opening of what he wears on his head.
using System;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class World
    {
        /// <summary>WorldOptions.HelmetSight, for the men who are struck at (Physics/Sight.cs).</summary>
        internal Func<BodyInputs, double[]> HelmetSight;
    }

    public sealed partial class Fighter
    {
        /// <summary>
        /// The opening of his head piece as he was last asked (Physics/Sight.cs): how far to each side, up and down he sees through it (rad); null: an open
        /// face, or nothing measured. Kept with the outfit it was asked for, so a man made again in other kit is asked again. No snapshot or copy reads it.
        /// </summary>
        internal double[] HelmSight;
        internal BodyInputs HelmSightFor;
    }
}
