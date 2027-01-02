using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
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
        private static readonly Tables Plain = Tables.Load(name => SimFiles.Read("Data", name));

        [TestCase(30.0, true)]
        [TestCase(8.0, false)]
        public void HeEasesHisAdvanceFarFromTheEnemyAndGoesInNearHim(double enemyAt, bool eases)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 6; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(Plain.Body.Presets["contender"]), Corner = i < 5 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(Plain, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 60, HalfZ = 20 } });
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

        /// <summary>
        /// The man played stands and gets his breath 20 m behind his front, no order given, the enemy 10 m before it: his men do not look on, they go in and fight. (The enemy stand where they are here, so
        /// that the lines meet only if his men go.)
        /// </summary>
        [Test]
        public void WhileTheManPlayedStandsFarBehindHisFrontFightsTheEnemyBeforeIt()
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 9) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 16) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(inputs), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = 1, Arena = new Arena { HalfX = 40, HalfZ = 20 } }));
            Fighter player = world.Fighters[0];
            player.Player = true;
            Engine.Sim.PlaceFighter(player, -20, 0);
            for (int i = 1; i < 9; i++) Engine.Sim.PlaceFighter(world.Fighters[i], 0, (i - 4.5) * 1.6);
            AiFns.KeepLeaders(Ai, world);
            Assert.That(world.Leaders["red"].General ?? world.Leaders["red"].LeaderValue, Is.SameAs(player), "he leads them");
            var stand = new OrderedSet<double> { player.Id };
            for (int i = 9; i < 16; i++)
            {
                Engine.Sim.PlaceFighter(world.Fighters[i], 10, (i - 12) * 1.8);
                stand.Add(world.Fighters[i].Id);
            }
            Engine.Sim.Advance(world, 15, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, stand);
                foreach (Fighter man in current.Fighters)
                    if (stand.Contains(man.Id)) { man.Move = 0; man.Strafe = 0; }
            });
            Assert.That(player.X[P.Pelvis * 3], Is.LessThan(-18), "he stands where he stood");
            Assert.That(CommandFns.StandingOrder(world, "red"), Is.EqualTo("free"), "no order given");
            Assert.That(world.Fighters.FindAll(man => man.Corner == "red" && man != player && man.Stats.Thrown > 0).Count, Is.GreaterThanOrEqualTo(5), "of his eight men at blows");
        }
    }
}
