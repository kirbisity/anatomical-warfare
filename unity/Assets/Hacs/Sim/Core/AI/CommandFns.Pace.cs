// The pace of a fall back (Unity's own; the source's goes at one pace, 0.35 m/s, for fresh men and blown, on turf and in mud, with the enemy at its heels or far off). Slower than the same line could
// go forward (the owner's word): a step back at a time with the enemy near, and once clear of him they turn round and walk; as fast as the slower men of it can and still have wind to fight with.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>
        /// Falling back. The owner's word (2026-11-28, src/command.js): slower than going forward. True (the lead, 12-25): a step at a time at a share of the line's own pace with the enemy near, and
        /// clear of him they turn round and walk. False: as it was, always a step at a time with every face to him, at COMMAND.march `fallBack` (0.35 m/s, well under half the advance) at the most.
        /// </summary>
        internal static readonly bool TheyTurnAndWalk = true;

        /// <summary>A line that has turned to walk away faces the enemy again when he is nearer than this (m): some strides inside EaseFrom, where it turned.</summary>
        private const double FaceAgainFrom = 11;

        /// <summary>Falling back clear of the enemy: the share of the same line's advance they walk away at.</summary>
        private const double WalkAwayShare = 0.9;

        /// <summary>
        /// How fast (m/s) a man can go for `way` m more and have a rested man's wind at its end (AI.breather `until`), or lose none where he has less: no faster than his own easy walk (his legs, his
        /// load) or than `most`. Through mud he walks harder than is easy there, and pays for it in breath; on guard (`guarded`), in the fight's footwork, he goes no faster than its drag lets him. The simulation charges a walk's breath in mud alone (FieldWorks.SlogCost); on firm ground his breath pays for it.
        /// </summary>
        internal static double KeepablePace(AiData d, World world, Fighter fighter, double way, double most, bool guarded)
        {
            Config config = world.Tables.Config;
            double walk = Js.Min(most, GaitFns.PreferredWalk(world, fighter));
            double sunk = fighter.Mired != null && fighter.Mired.Sunk > 0 ? fighter.Mired.Sunk : 0;
            if (sunk <= 0 || fighter.Body.Gear.Machine) return walk;
            if (!guarded && fighter.Wading?.Base != null && fighter.Body.Gear.Foot > 0)
                walk = Js.Min(most, GaitFns.PreferredWalk(world, fighter) * Js.Min(1, fighter.Wading.Base.Foot) / Js.Min(1, fighter.Body.Gear.Foot));
            double recovery = config.World.StaminaRecovery * (fighter.Body.Aerobic ?? 1) * HeatFns.HeatRecovery(config, fighter);
            double spare = Js.Max(0, fighter.Stamina - d.Ai.Ai.Breather.Until);
            // (What a metre costs him over what he breathes in on it grows with his pace: the fastest at which the way costs no more than he has to spare.)
            bool Pays(double pace) => (FieldWorks.SlogCost(config, fighter, sunk, pace) - recovery) / pace * way <= spare;
            if (Pays(walk)) return walk;
            double low = 0, high = walk;
            for (int k = 0; k < 12; k += 1)
            {
                double mid = (low + high) / 2;
                if (Pays(mid)) low = mid;
                else high = mid;
            }
            return low;
        }

        /// <summary>
        /// Every DRILL `reviewEvery` s of a fall back: its pace, a share of what its slowest tenth could keep going forward (one man at the least is not waited for: a lame man does not hold the line).
        /// </summary>
        private static void KeepPace(AiData d, World world, string corner, Command command)
        {
            if (world.Time - command.PaceAt < d.Formation.Drill.ReviewEvery && world.Time >= command.PaceAt) return;
            command.PaceAt = world.Time;
            var spec = d.Command.Command.March;
            double near = NearestFoeOf(world, corner, command);
            // (Turned to walk, they face about again only for one who is clearly nearer than the line they turned at: at that line itself they would turn to and fro.)
            bool walking = command.Pace >= 0 && !command.FoeNear;
            command.FoeNear = near <= (walking ? FaceAgainFrom : EaseFrom);
            // (The way reckoned with: what he would have to go forward to where a charge begins, so that they go at a share of that pace; and never less than till they are clear.)
            double way = Js.Max(EaseFrom, near - spec.ChargeAt);
            command.Paces.Clear();
            for (int i = 0; i < command.Marching.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)command.Marching[i]];
                if (fighter.Mount == null) command.Paces.Add(KeepablePace(d, world, fighter, way, spec.Advance, command.FoeNear));
            }
            double pace = spec.Advance;
            if (command.Paces.Count > 0)
            {
                Js.StableSort(command.Paces, (a, b) => a - b);
                pace = command.Paces[command.Paces.Count < 4 ? 0 : (int)Js.Max(1, command.Paces.Count / 10)];
            }
            // (No step back has a pace of its own in the body: a step aside's share of it, the ground as little seen.)
            double step = pace * world.Tables.Config.World.SidestepShare;
            command.Pace = !TheyTurnAndWalk ? Js.Min(spec.FallBack, step) : command.FoeNear ? step : pace * WalkAwayShare;
        }

        /// <summary>How far (m) the nearest enemy still in the fight stands from any man on the march; infinite with none.</summary>
        private static double NearestFoeOf(World world, string corner, Command command)
        {
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter foe = world.Fighters[i];
                if (foe.Corner == corner || foe.Corner == "grey" || foe.State != "up" || foe.Crawling == true || foe.Fled == true || foe.Panicked == true || foe.Yielded != null || foe.Hidden == true || foe.Dormant == true) continue;
                for (int m = 0; m < command.Marching.Count; m++) nearest = Js.Min(nearest, ApartSquared(world.Fighters[(int)command.Marching[m]], foe));
            }
            return JsMath.Sqrt(nearest);
        }
    }
}
