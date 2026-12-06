using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public sealed partial class LastGateTables
    {
        /// <summary>lastgate.js:267 LAST_GATE_HEROES: the modes by their heroes, the same object as <see cref="LastGateModes"/>.</summary>
        public TableMap<LastGateMode> LastGateHeroes => LastGateModes;

        /// <summary>lastgate.js:268 LAST_GATE_HERO_KEYS: the same array as <see cref="LastGateModeKeys"/>.</summary>
        public string[] LastGateHeroKeys => LastGateModeKeys;
    }
}
