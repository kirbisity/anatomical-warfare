using System.Collections.Generic;
using Hacs.Game.Story;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;
using CollectionAssert = NUnit.Framework.Legacy.CollectionAssert;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/story-heads.test.js (slice B3-S3), its one case: the heads he takes (runner.js:465 storyHeadsIn): only enemy men he put out himself, each once,
    /// read on from where the last call left off. The source's world is `{ fighters, events }`; here a real world of four men (the same ids and corners).
    /// </summary>
    public class StoryHeadsTests
    {
        private static SimEvent Killed(double fighter, double attacker) => new SimEvent { Kind = "killed", Fighter = fighter, Attacker = attacker };

        [Test]
        public void HisOwnEnemyKillsEachManOnceReadOnFromWhereTheLastCallLeftOff()
        {
            var m = new StoryMachine();
            BodyInputsFor(m, out List<WorldEntry> men);
            World world = Engine.Sim.CreateWorld(StoryMachine.T, men, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            Fighter hero = world.Fighters[0];
            Assert.AreEqual("red", hero.Corner);
            Assert.AreEqual("blue", world.Fighters[1].Corner);
            Assert.AreEqual("blue", world.Fighters[2].Corner);
            Assert.AreEqual("red", world.Fighters[3].Corner);
            world.Events.Clear();
            var keep = new StoryRunner.HeadsKeep();
            Assert.AreEqual(0, m.Runner.HeadsIn(world, hero, keep));
            world.Events.Add(Killed(1, 0));
            world.Events.Add(Killed(2, 3));
            world.Events.Add(Killed(3, 0));
            Assert.AreEqual(1, m.Runner.HeadsIn(world, hero, keep), "his own man and another's kill do not count");
            world.Events.Add(Killed(1, 0));
            world.Events.Add(Killed(2, 0));
            Assert.AreEqual(2, m.Runner.HeadsIn(world, hero, keep), "a man finished off again counts once");
        }

        private static void BodyInputsFor(StoryMachine m, out List<WorldEntry> men)
        {
            var rng = Rng.Seeded(1);
            men = new List<WorldEntry>();
            foreach (string corner in new[] { "red", "blue", "blue", "red" })
                men.Add(new WorldEntry { Inputs = StoryMachine.Cast.MingSoldier(rng, "spear", "garrison", "ming"), Corner = corner });
        }
    }
}
