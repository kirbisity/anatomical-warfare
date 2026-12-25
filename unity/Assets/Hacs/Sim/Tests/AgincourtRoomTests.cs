using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>The French at Agincourt have ground behind them: an order to fall back moves them (their rear stood at the field's edge, and nobody stirred).</summary>
    public class AgincourtRoomTests
    {
        [Test]
        public void TheFrenchCanFallBack()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("agincourt", 1);
            double rearmost = men.Min(man => At(man)[0]);
            Dictionary<Fighter, double> from = men.ToDictionary(man => man, man => At(man)[0]);
            Dictionary<Fighter, double> start = world.Fighters.ToDictionary(man => man, man => At(man)[0]);
            Command back = CommandFns.GiveOrder(Ai, world, player, "fallback");
            RunOrders(world, player, 12);
            double went = Mean(men.Where(man => man.State == "up" && man.Mount == null).Select(man => from[man] - At(man)[0]));
            foreach (string corner in new[] { "red", "blue" })
            {
                List<double> foot = world.Fighters.Where(man => man.Corner == corner && man.Mount == null).Select(man => start[man]).OrderBy(x => x).ToList(), horse = world.Fighters.Where(man => man.Corner == corner && man.Mount != null).Select(man => start[man]).OrderBy(x => x).ToList();
                TestContext.Out.WriteLine("room: " + corner + " foot " + foot[0].ToString("0.0") + " | " + foot[1].ToString("0.0") + " .. " + foot[foot.Count - 1].ToString("0.0") + (horse.Count > 0 ? ", horse " + horse[0].ToString("0.0") + " .. " + horse[horse.Count - 1].ToString("0.0") : "") + ", the one ordering at " + start[player].ToString("0.0"));
            }
            TestContext.Out.WriteLine("room: field to -" + world.Arena.HalfX + ", their rearmost man at " + rearmost.ToString("0.0") + "; in 12 s they went back " + went.ToString("0.00") + " m, the order " + JsMath(back.Offset));
            Assert.That(went, Is.GreaterThan(1.5));
            // (And no man starts elsewhere than on the old field, 50 m half long: more room was the wish, not another battle.)
            List<double> riders = world.Fighters.Where(man => man.Mount != null).Select(man => start[man]).ToList();
            Assert.That(riders.Min(), Is.EqualTo(-49.1).Within(0.15));
            Assert.That(riders.Max(), Is.EqualTo(-43.1).Within(0.15));
        }

        private static string JsMath(double[] offset) => offset == null ? "none" : System.Math.Sqrt(offset[0] * offset[0] + offset[1] * offset[1]).ToString("0.00");
    }
}
