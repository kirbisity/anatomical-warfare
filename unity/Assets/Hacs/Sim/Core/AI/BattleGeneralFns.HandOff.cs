// src/battlegeneral.js:85-107 handOffTarget (slice B5s), line for line: the man the player wakes as when his man falls (main.js, the hand-off).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class BattleGeneralFns
    {
        /// <summary>
        /// battlegeneral.js:91 handOffTarget: the nearest of `fallen`'s side still on his feet (not fled, not crawling), or null. An ordinary
        /// soldier: never the side's living general (world.commanders), nor the AI successor leading the side after its commander fell
        /// (world.generals, ai.js keepGenerals).
        /// </summary>
        public static Fighter HandOffTarget(World world, Fighter fallen)
        {
            double[] at = SpotOf(fallen);
            double? general = AiFns.CommanderOf(world, fallen.Corner);
            // (:96 `world.generals?.[fallen.corner]?.id ?? null`)
            General led = world.Generals != null && world.Generals.TryGetValue(fallen.Corner, out General found) ? found : null;
            double? leader = led?.Id;
            Fighter best = null;
            double least = double.PositiveInfinity;
            foreach (Fighter fighter in world.Fighters) // js-for-of (a read)
            {
                if (ReferenceEquals(fighter, fallen) || fighter.Id == general || fighter.Id == leader || fighter.Corner != fallen.Corner || fighter.State != "up" || fighter.Fled == true || fighter.Crawling == true) continue;
                double apart = JsMath.Hypot(fighter.X[P.Pelvis * 3] - at[0], fighter.X[P.Pelvis * 3 + 2] - at[1]);
                if (apart < least)
                {
                    least = apart;
                    best = fighter;
                }
            }
            return best;
        }
    }
}
