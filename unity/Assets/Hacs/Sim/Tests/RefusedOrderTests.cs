using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>An order that cannot be done says why, once: it was dropped without a word.</summary>
    public class RefusedOrderTests
    {
        [Test]
        public void FallBackAtTheFieldsEdgeSaysThereIsNoRoomAndSaysItOnce()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("wokou", 2);
            player.Player = true;
            CommandFns.GiveOrder(Ai, world, player, "hold");
            RunOrders(world, player, 0.5);
            Assert.That(world.Refused, Is.Null, "a hold is done");
            Command back = CommandFns.GiveOrder(Ai, world, player, "fallback");
            for (int i = 0; i < 60 && world.Refused == null; i++) RunOrders(world, player, 1);
            RunOrders(world, player, 2);
            Assert.That(world.Refused?.Why, Is.EqualTo("noRoom"));
            Assert.That(world.Refused.By, Is.EqualTo(player.Id));
            Assert.That(world.Refused.Serial, Is.EqualTo(back.Serial));
            Assert.That(world.Refused.Number, Is.EqualTo(1), "told once for the one order");
        }

        [Test]
        public void AComputerGeneralsRefusedOrderIsToldToNobody()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("legion", 1);
            player.Player = false;
            CommandFns.GiveOrder(Ai, world, player, "advance", null, "horse");
            Assert.That(world.Refused, Is.Null);
            player.Player = true;
            CommandFns.GiveOrder(Ai, world, player, "advance", null, "horse");
            Assert.That(world.Refused?.Number, Is.EqualTo(1));
        }

        [Test]
        public void TheHorseAreNotMarchedAndNobodyLeftDoesNotHear()
        {
            (World world, Fighter player, List<Fighter> men) = OrderBattle("legion", 1);
            player.Player = true;
            Assert.That(CommandFns.GiveOrder(Ai, world, player, "advance", null, "horse"), Is.Null);
            Assert.That(world.Refused?.Why, Is.EqualTo("horse"));
            foreach (Fighter man in men) man.Panicked = true;
            CommandFns.GiveOrder(Ai, world, player, "advance");
            Assert.That(world.Refused.Why, Is.EqualTo("nobody"));
            Assert.That(world.Refused.Number, Is.EqualTo(2));
        }
    }
}
