// Slice B5s: a placeholder of the C8 pattern in a folder another lane holds (Content/Scenarios*, B6d's tonight), for B6d to fold in. command.test.js
// casts the legion's sides at any size (`legionSides(seededRandom(seed), count)`, scenarios.js:33, an export of the module), which
// Scenarios.Casts.cs ports as the private LegionSides for the level's own cast: this reaches it from outside, nothing more. Once
// Scenarios.Casts.cs makes LegionSides public, this file goes and Tests/CommandSourceTests.cs calls it by its own name.
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class Scenarios
    {
        /// <summary>scenarios.js:33 legionSides(random, count): Rome against Han, `count` a side (Scenarios.Casts.cs LegionSides).</summary>
        public CastSides LegionSidesOf(Rng random, int count) => LegionSides(random, count);
    }
}
