// The pace of a march (Unity's own; the source's goes at one pace for fresh men and blown, on turf and in mud, and halts when half of them have fallen behind). The line goes as fast as the slower
// men of it can keep up without losing their breath, never faster than the order's own pace: on firm ground as it did, in deep mud slower, and it arrives with breath to fight.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>
        /// How fast (m/s) a man can go on where he stands without losing breath: his own easy walk (his legs, his load, the ground's drag), and through mud no faster than his breathing pays for, which
        /// is what is left to a man who has none (MoveRoot's spent man).
        /// </summary>
        internal static double KeepablePace(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            double walk = GaitFns.PreferredWalk(world, fighter);
            double sunk = fighter.Mired != null && fighter.Mired.Sunk > 0 ? fighter.Mired.Sunk : 0;
            if (sunk <= 0 || fighter.Body.Gear.Machine) return walk;
            return Js.Min(walk, FieldWorks.SpentPace(config, fighter, sunk, config.World.StaminaRecovery * (fighter.Body.Aerobic ?? 1) * HeatFns.HeatRecovery(config, fighter)));
        }

        /// <summary>
        /// Every DRILL `reviewEvery` s of a march: the share of the advance's pace its slowest tenth can keep (one man at the least is not waited for: a lame man does not hold the line). The fall back
        /// goes at the same share of its own pace, so it is always slower than the same line's advance.
        /// </summary>
        private static void KeepPace(AiData d, World world, Command command)
        {
            if (world.Time - command.PaceAt < d.Formation.Drill.ReviewEvery && world.Time >= command.PaceAt) return;
            command.PaceAt = world.Time;
            command.Paces.Clear();
            for (int i = 0; i < command.Marching.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)command.Marching[i]];
                if (fighter.Mount == null) command.Paces.Add(KeepablePace(world, fighter));
            }
            command.PaceShare = 1;
            if (command.Paces.Count == 0) return;
            Js.StableSort(command.Paces, (a, b) => a - b);
            int slow = command.Paces.Count < 4 ? 0 : System.Math.Max(1, command.Paces.Count / 10);
            command.PaceShare = Js.Min(1, command.Paces[slow] / d.Command.Command.March.Advance);
        }
    }
}
