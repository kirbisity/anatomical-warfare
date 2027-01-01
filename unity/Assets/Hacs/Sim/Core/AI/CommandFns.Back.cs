// The way of a fall back (Unity's own): away from the enemy as he stood when it was ordered, for as long as he is upon them, and round what bars it.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>How far back a line looks for what bars its way (m), and by how much at a time and at most it turns aside for it (rad).</summary>
        private const double BackLook = 6, BackTurn = 0.25, BackTurnMost = 1.25;

        /// <summary>
        /// The way to the enemy they go back from: with him near, as it was when the order came: the way its giver looked if that was toward him, else to his line's middle (taken anew, that middle led a
        /// line mixed up with him along its own front). Clear of him, `now`, the way he stands. Turned aside where a wall, a house or a ditch bars their way back.
        /// </summary>
        private static double[] WayBack(AiData d, World world, Command command, List<double[]> places, double[] now)
        {
            if (command.SetWay == null) command.SetWay = command.Dir != null && command.Dir[0] * now[0] + command.Dir[1] * now[1] > 0 ? command.Dir : now;
            double[] way = command.FoeNear ? command.SetWay : now;
            // (As often as the pace is looked at.)
            if (command.PaceAt == world.Time) command.Aside = AsideFrom(d, world, command, places, way);
            return command.Aside == 0 ? way : TurnedToward(way, new[] { -way[1] * Js.Sign(command.Aside), way[0] * Js.Sign(command.Aside) }, System.Math.Abs(command.Aside));
        }

        /// <summary>By how much (rad, + one way, - the other) they turn aside: not at all where nobody's way is barred, else as little as leaves the fewest barred, the side they turned to kept to.</summary>
        private static double AsideFrom(AiData d, World world, Command command, List<double[]> places, double[] way)
        {
            int least = Barred(d, world, places, way, false);
            if (least == 0) return 0;
            double best = 0, side = command.Aside < 0 ? -1 : 1;
            for (double turn = BackTurn; turn <= BackTurnMost + 1e-9; turn += BackTurn)
                for (int s = 0; s < 2; s++)
                {
                    double aside = s == 0 ? side : -side;
                    int barred = Barred(d, world, places, TurnedToward(way, new[] { -way[1] * aside, way[0] * aside }, turn), true);
                    if (barred >= least) continue;
                    least = barred;
                    best = aside * turn;
                }
            return best;
        }

        /// <summary>How many of the places have something in their way back within BackLook m; the field's edge counts only where they turn aside (`edges`): straight back it stops them, it is not gone round.</summary>
        private static int Barred(AiData d, World world, List<double[]> places, double[] heading, bool edges)
        {
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            int barred = 0;
            for (int i = 0; i < places.Count; i++)
            {
                double far = 0;
                bool shut = false;
                for (double at = 1; at <= BackLook && !shut; at += 1)
                {
                    double x = places[i][0] - heading[0] * at, z = places[i][1] - heading[1] * at;
                    if (OffField(d, world, x, z))
                    {
                        shut = edges;
                        break;
                    }
                    shut = plan != null && !GroundPlanFns.GroundOpen(plan, x, z);
                    far = at;
                }
                if (!shut && far > 0 && world.Arena?.Works != null)
                    shut = FieldWorks.WalkingDistance(world, places[i], new[] { places[i][0] - heading[0] * far, places[i][1] - heading[1] * far }) > far + d.Command.Command.March.Slack;
                if (shut) barred++;
            }
            return barred;
        }

        private static bool OffField(AiData d, World world, double x, double z)
        {
            double edge = d.Command.Command.March.Edge;
            return world.Arena != null && (System.Math.Abs(x) > world.Arena.HalfX - edge || System.Math.Abs(z) > world.Arena.HalfZ - edge);
        }

        /// <summary>
        /// Who was stopped by a wall or a house and has open ground at his place in the line by now, the line gone on, goes on with it, round what stopped him: where the way there is no more than twice
        /// as long as the straight one. Who stopped at the field's edge stays there.
        /// </summary>
        private static void GoOnRound(AiData d, World world, Command command)
        {
            if (command.Stopped == null || command.PaceAt != world.Time) return;
            OrderGiven going = OrderGiven.Of(command);
            going.Stopped = null;
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            for (int i = 0; i < command.Marching.Count; i++)
            {
                double id = command.Marching[i];
                if (!command.Stopped.ContainsKey(id)) continue;
                Fighter man = world.Fighters[(int)id];
                double[] place = MarchPlace(world, going, man), me = CommandAt(man);
                if (place == null || OffField(d, world, place[0], place[1]) || (plan != null && !GroundPlanFns.GroundOpen(plan, place[0], place[1]))) continue;
                double straight = CommandApart(me, place);
                if (straight < 1 || (world.Arena?.Works != null && FieldWorks.WalkingDistance(world, me, place) > 2 * straight)) continue;
                // (Not one whom a man at the edge stopped: his place in the line is no way behind him.)
                if (ShutBehind(d, world, place, command.Heading)) continue;
                command.Stopped.Remove(id);
            }
        }
    }
}
