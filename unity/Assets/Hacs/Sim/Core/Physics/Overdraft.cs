// src/physics/overdraft.js (slice C3a): the stamina overdraft, past empty a man keeps going, weaker, until he faints. Numbers are WORLD.overdraft's and WORLD.wind's.
// No module state in the source. The fighter fields it reads and writes are the IOverdraftFighter seam below.

using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>The fighter fields overdraft.js reads and writes (JS names in PascalCase). Null is JS undefined.</summary>
    // SEAM (C7.1): the engine's Fighter implements this.
    public interface IOverdraftFighter
    {
        /// <summary>`fighter.player`.</summary>
        bool Player { get; }
        /// <summary>`fighter.overdraw`.</summary>
        bool Overdraw { get; }
        double Stamina { get; set; }
        double? FaintGrace { get; }
        bool FaintDue { get; set; }
        double? WindDebt { get; set; }
        double? Blackout { get; }
    }

    /// <summary>The stamina bar's two parts (staminaBar): `fill` the stamina left above empty, `debt` how deep below it he is.</summary>
    public sealed class StaminaBar
    {
        public double Fill, Debt;
    }

    public static class Overdraft
    {
        /// <summary>Whether this man may draw past empty now: the man played, or one driving himself on (`overdraw`).</summary>
        public static bool Overdraws(IOverdraftFighter fighter) => fighter.Player || fighter.Overdraw;

        /// <summary>How deep in the overdraft a stamina is: 0 at empty or above, 1 at the floor.</summary>
        public static double OverdraftDepth(Config config, double stamina) => Js.Max(0, Js.Min(1, stamina / config.World.Overdraft.Floor));

        /// <summary>The muscles' share for a stamina: 0.55 + 0.45 × stamina from empty up, and from empty down a straight line on to `forceAtFloor` at the floor.</summary>
        public static double FatigueScale(Config config, double stamina)
        {
            if (stamina >= 0) return 0.55 + 0.45 * stamina;
            return 0.55 - (0.55 - config.World.Overdraft.ForceAtFloor) * OverdraftDepth(config, stamina);
        }

        /// <summary>
        /// Draw `amount` of stamina. Anyone else stops at empty; the player goes on down to the floor, and a draw that would take him past it holds him there
        /// and marks him to faint (`faintDue`), unless he has only just woken (`faintGrace`).
        /// </summary>
        public static void DrawStamina(Config config, IOverdraftFighter fighter, double amount)
        {
            if (!Overdraws(fighter))
            {
                fighter.Stamina = Js.Max(Js.Min(0, fighter.Stamina), fighter.Stamina - amount);
                return;
            }
            double next = fighter.Stamina - amount;
            if (next < config.World.Overdraft.Floor)
            {
                if (!(fighter.FaintGrace > 0)) fighter.FaintDue = true;
                fighter.Stamina = config.World.Overdraft.Floor;
            }
            else fighter.Stamina = next;
        }

        /// <summary>
        /// The wind a blow to the body takes, `demand` being the old cost. A blow (a shove, `push`, takes less) loses at most WORLD.wind's cap of the bar, and
        /// hits alone never bring him below its floor. Never faints the player.
        /// </summary>
        public static void TakeWind(Config config, IOverdraftFighter fighter, double demand, bool push)
        {
            CfgWorldWind wind = config.World.Wind;
            double cap = push ? wind.PushCap : wind.BlowCap;
            double share = push ? wind.PushShare : 1;
            double loss = cap * (1 - JsMath.Exp(-(demand * share) / cap));
            double after = Js.Min(fighter.Stamina, Js.Max(wind.Floor, fighter.Stamina - loss));
            // (What it took is owed back: physics.js gives it back over `returnSeconds`.)
            fighter.WindDebt = Js.Coalesce(fighter.WindDebt, 0) + (fighter.Stamina - after);
            fighter.Stamina = after;
        }

        /// <summary>The share of the usual recovery he gets now: a quarter below empty, all of it from empty up.</summary>
        public static double RecoveryShare(Config config, double stamina) => stamina < 0 ? config.World.Overdraft.RecoveryShare : 1;

        /// <summary>How much of the screen the overdraft takes, 0 (clear) to 1 (black): a function of stamina alone, rising with the depth.</summary>
        public static double OverdraftScreen(Config config, double stamina) => JsMath.Pow(OverdraftDepth(config, stamina), config.World.Overdraft.Screen.Curve);

        /// <summary>The screen as the player sees it: the overdraft's, or the black of a faint while it lasts (`blackout`), whichever is more.</summary>
        public static double FadeOf(Config config, IOverdraftFighter fighter) => Js.Max(OverdraftScreen(config, fighter.Stamina), Js.Coalesce(fighter.Blackout, 0));

        /// <summary>The stamina bar's two parts, shares of the bar.</summary>
        public static StaminaBar StaminaBarOf(Config config, double stamina) => new StaminaBar { Fill = Js.Max(0, Js.Min(1, stamina)), Debt = OverdraftDepth(config, stamina) };
    }
}
