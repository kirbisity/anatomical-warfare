using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>A man on foot turns to the enemy he can strike from where he stands before one he would have to go to, however many of his comrades are at the near one; not through a comrade.</summary>
    public class InReachFirstTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        /// <summary>One man of red with his eyes on an enemy beyond his reach, another enemy at `near` of his reach; four comrades on that one, one of them in his line or not.</summary>
        private static (World World, Fighter Man, Fighter Near, Fighter Far) Press(double near, bool comradeBetween)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 7; i++) entries.Add(new WorldEntry { Inputs = Body.BodyInputsClone.Of(T.Body.Presets["contender"]), Corner = i < 5 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 20, HalfZ = 20 } });
            Fighter man = world.Fighters[0], close = world.Fighters[5], far = world.Fighters[6];
            double reach = Wounding.ReachOf(man), at = near * reach;
            Engine.Sim.PlaceFighter(man, 0, 0);
            Engine.Sim.PlaceFighter(close, at, 0);
            Engine.Sim.PlaceFighter(far, 0, reach + 0.7);
            for (int i = 1; i < 5; i++)
            {
                double angle = -1.2 + 0.8 * (i - 1);
                Engine.Sim.PlaceFighter(world.Fighters[i], comradeBetween && i == 1 ? at / 2 : at + 1.6 * Math.Cos(angle), comradeBetween && i == 1 ? 0 : 1.6 * Math.Sin(angle) + (i < 3 ? -0.5 : 0.5));
                world.Fighters[i].Focus = close.Id;
            }
            man.Focus = far.Id;
            AiFns.KeepLeaders(Ai, world);
            return (world, man, close, far);
        }

        [Test]
        public void TheOneWithinReachComesBeforeTheOneBeyondIt()
        {
            (World world, Fighter man, Fighter near, _) = Press(0.8, false);
            Assert.That(AiFns.ChooseFocus(Ai, world, man), Is.SameAs(near));
            Assert.That(AiFns.ChooseFocus(Ai, world, man), Is.SameAs(near), "and he stays with him");
        }

        [Test]
        public void NotWhereAComradeStandsBetween()
        {
            (World world, Fighter man, _, Fighter far) = Press(0.95, true);
            Assert.That(AiFns.ChooseFocus(Ai, world, man), Is.SameAs(far));
        }
    }
}
