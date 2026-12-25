using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>A man far ahead of his leader waits for him on the way to the enemy, not with the enemy before him.</summary>
    public class LeaderPullTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        [TestCase(30.0, true)]
        [TestCase(8.0, false)]
        public void HeEasesHisAdvanceFarFromTheEnemyAndGoesInNearHim(double enemyAt, bool eases)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 6; i++) entries.Add(new WorldEntry { Inputs = Body.BodyInputsClone.Of(T.Body.Presets["contender"]), Corner = i < 5 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 60, HalfZ = 20 } });
            Fighter leader = world.Fighters[0], man = world.Fighters[1], foe = world.Fighters[5];
            for (int i = 2; i < 5; i++) Engine.Sim.PlaceFighter(world.Fighters[i], -24, i * 2);
            Engine.Sim.PlaceFighter(leader, -25, 0);
            Engine.Sim.PlaceFighter(man, 0, 0);
            Engine.Sim.PlaceFighter(foe, enemyAt, 0);
            AiFns.KeepLeaders(Ai, world);
            Assert.That(world.Leaders["red"].General ?? world.Leaders["red"].LeaderValue, Is.SameAs(leader));
            man.Focus = foe.Id;
            man.Move = 1;
            AiFns.KeepWithLeader(Ai, world, man);
            Assert.That(man.Move, eases ? Is.LessThan(0.5) : Is.EqualTo(1));
        }
    }
}
