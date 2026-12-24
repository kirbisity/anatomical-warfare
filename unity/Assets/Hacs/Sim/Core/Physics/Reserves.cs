// The slow reserves (Unity's own: the web's man was as fresh after a day's march as before it). The stamina bar is the quick one, back in seconds. Under it lie two that come back in
// hours: the carbohydrate his muscles and liver hold, and his body's water. The work and the sweat the heat already reckons (Heat.cs) draw them down, in a march or in a battle by the
// same step, and what is gone of them lowers how fast the bar comes back and how full it can be.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Reserves
    {
        /// <summary>J a kg of body: some 500 g in the muscles and 100 g in the liver of an 80 kg man, 17 kJ a gram.</summary>
        private const double StoreJoules = 125000;

        /// <summary>J a kg of sweat: water's heat of evaporation at the skin (physics-config heat's own figure, 2.43 kJ/g).</summary>
        private const double SweatJoules = 2430000;

        /// <summary>
        /// Sustainable power lost over a store spent, and the bar's own size: after 3 h at ~62% of his ceiling on water alone, critical power was down 14.7% and the work above it (the
        /// bar) 22% (cyclists, PMC13282445); by the reckoning here that spends 0.46 of the store, so 0.32 and 0.48 for all of it. Past `Wall` what is left falls to what fat alone
        /// carries, about half his ceiling (fat's most is ~32 kJ a minute: van Loon 2001). The second study's 9% after 2 h of heavy work is the same line (0.45 spent: 14%) read a little low.
        /// </summary>
        private const double PowerLost = 0.32, BarLost = 0.48, Wall = 0.8, WallLost = 0.2;

        /// <summary>
        /// Water: 4% of the body's weight lost cost a time trial 3% in air of 10 degrees and 23% at 40 (Kenefick 2010, by its abstract's ends; between them taken as growing by the same share a
        /// degree); less water, less in proportion; no more than `DryMost` is reckoned.
        /// </summary>
        private const double DryAt = 0.04, DryLossCool = 0.03, DryPerDegree = 0.0679, DryMost = 0.1;

        /// <summary>Fed, the store is full again in 20 to 24 h (Burke 2017: 5-6 mmol/kg an hour); with nothing to eat it comes back at about a tenth of that (~2 mmol/kg dry an hour).</summary>
        private const double RefillFed = 1.0 / 22, RefillUnfed = 0.004;

        /// <summary>Five days without food took ~30% of the muscles' store (Hultman and Bergstrom 1967).</summary>
        private const double StarvedLost = 0.3;

        /// <summary>The body's weight lost a day at rest with nothing to drink: breath and skin ~0.9 L, the kidneys' least ~0.5, of 70 kg (textbook physiology; a round estimate).</summary>
        private const double RestingDry = 0.02;

        /// <summary>W a kg above rest that riding at a walk costs the rider: 0.70 L of oxygen a minute (Devienne and Guezennec 2000) less his rest.</summary>
        private const double RidingWatts = 2;

        /// <summary>
        /// His reserves after `dt` s of work at `watts` in all (rest too), sweating `sweat` W of evaporation, `drank` of it made good. The share of the work that carbohydrate pays goes as
        /// the work over his ceiling (a quarter of it at a quarter, two thirds at two thirds: Romijn 1993, van Loon 2001). By it the work men can keep up for 4, 8, 10 and 12 h (45, 33, 30.5 and
        /// 28% of the ceiling: Rodgers 1986) each spend about a third of the store.
        /// </summary>
        public static void Step(Config config, Fighter fighter, double watts, double sweat, double air, double dt, double drank)
        {
            Heat heat = fighter.Heat;
            CfgWorldHeat spec = config.World.Heat;
            double kg = Js.Coalesce(fighter.Body.BodyMassKg, double.NaN);
            double ceiling = spec.StaminaJoules * config.World.StaminaRecovery * Js.Max(0.1, Js.Coalesce(fighter.Body.Aerobic, 1)) + spec.RestWatts * kg;
            heat.Stores = Js.Max(0, heat.Stores - watts * Js.Min(1, watts / ceiling) * dt / (StoreJoules * kg));
            heat.Dry += sweat * (1 - drank) * dt / (SweatJoules * kg);
            heat.Wind = WindOf(heat, air);
        }

        /// <summary>How fast his bar comes back, for what his reserves have left: 1 fresh.</summary>
        private static double WindOf(Heat heat, double air)
        {
            double spent = 1 - heat.Stores;
            double fuel = 1 - PowerLost * spent - WallLost * Js.Max(0, spent - Wall) / (1 - Wall);
            double water = 1 - Js.Min(DryMost, heat.Dry) / DryAt * DryLossCool * JsMath.Exp(DryPerDegree * (Js.Max(10, Js.Min(40, air)) - 10));
            return fuel * water;
        }

        /// <summary>How full his bar can be for what is left of his store.</summary>
        public static double BarOf(Fighter fighter) => fighter.Heat == null ? 1 : 1 - BarLost * (1 - fighter.Heat.Stores);

        /// <summary>
        /// The way a man came before the battle (a level's `marched`; physics.js:2528 marchBefore, and on): `metres` at `pace` m/s over the ground where he stands or over ground
        /// `ground` times as dear as a road (Pandolf: a dirt road 1.1, bog 1.8, loose sand 2.1), on his own feet or his horse's, `drank` of his sweat made good on the way and after (1: all, as a
        /// man with water to hand), after days on `fed` of his food, and then `restHours` before it began. All by the battle's own step: his slog through the mud there, his heat, his
        /// kit's cost, his recovery, his reserves. (What the march took out of his horse is not reckoned.)
        /// </summary>
        public static void March(World world, Fighter fighter, MarchOrder march)
        {
            Config config = world.Tables.Config;
            double metres = march.Metres ?? double.NaN;
            double pace = march.Pace ?? double.NaN;
            double fed = march.Fed ?? 1, drank = march.Drank ?? 1, ground = march.Ground ?? 1;
            bool rides = fighter.Mount != null;
            GridWorks works = rides ? null : FieldWorks.WorksOf(world.Memo, world.Arena);
            // (A long march is not all over the field's own mud: that is a walk up to it, as Agincourt's.)
            double sunk = works != null && march.Ground == null ? FieldWorks.FootSink(config, works, fighter, fighter.Root[0], fighter.Root[1]) : 0;
            double kg = Js.Coalesce(fighter.Body.BodyMassKg, double.NaN);
            if (march.Fed != null) fighter.Heat.Stores = Js.Min(fighter.Heat.Stores, 1 - StarvedLost * (1 - fed));
            double[] kept = (double[])fighter.RootVelocity.Clone();
            double time = metres / pace;
            double step = time > 1200 ? 5 : 0.5;
            fighter.RootVelocity = new[] { pace, 0.0 };
            // (What dearer ground adds to moving him and his kit; in the saddle, what riding is.)
            double extra = rides ? RidingWatts * kg : (ground - 1) * (HeatFns.MovingWatts(config, fighter) + HeatFns.LoadWatts(config, fighter));
            HeatFns.HeatMark(fighter);
            for (double t = 0; t < time; t += step) Walked(world, fighter, sunk, extra, step, drank);
            fighter.RootVelocity = new[] { 0.0, 0 };
            double rest = (march.RestHours ?? 0) * 3600;
            for (double t = 0; t < rest; t += 10)
            {
                // (The heat's sweat at rest is what holds him at 37 degrees in its sum, not what he loses: his day's loss at rest is reckoned by itself.)
                Walked(world, fighter, 0, 0, 10, 1);
                fighter.Heat.Dry += (1 - drank) * RestingDry * 10 / 86400;
                fighter.Heat.Stores = Js.Min(1, fighter.Heat.Stores + (RefillUnfed + (RefillFed - RefillUnfed) * fed) * 10 / 3600);
                // (With water to hand he drinks what he lacks in an hour or so.)
                fighter.Heat.Dry *= 1 - drank * 10 / 3600;
            }
            fighter.RootVelocity = kept;
            fighter.Heat.Spare = 1;
            if (march.Then != null) March(world, fighter, march.Then);
        }

        private static void Walked(World world, Fighter fighter, double sunk, double extra, double step, double drank)
        {
            Config config = world.Tables.Config;
            if (sunk > 0) fighter.Stamina = Js.Max(0, fighter.Stamina - FieldWorks.SlogCost(config, fighter, sunk) * step);
            HeatFns.StepHeat(world, fighter, step, extra, drank);
            fighter.Stamina = Js.Min(BarOf(fighter), fighter.Stamina + config.World.StaminaRecovery * (fighter.Body.Aerobic ?? double.NaN) * HeatFns.HeatRecovery(config, fighter) * Overdraft.RecoveryShare(config, fighter.Stamina) * step);
            HeatFns.HeatMark(fighter);
        }
    }
}
