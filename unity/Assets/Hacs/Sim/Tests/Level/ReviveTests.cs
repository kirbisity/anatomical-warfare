// Slice B3-S: physics.js reviveFighter and reclothe (Physics/Revive.cs), the source's own test of them (test/overdraft.test.js:352, its case
// as there), and reclothe's radii (Physics/RevivePending.cs's copy of physics.js:140 particleRadii, until Fighters.ParticleRadii is reachable)
// held to createFighter's own on every preset. The goldens on real calls are ReviveGoldenTests.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class ReviveTests
    {
        private static readonly Tables T = HorsesFixture.T;

        /// <summary>test/overdraft.test.js:17 duel(seed): the heavy against the sumo wrestler, each a clone of his preset.</summary>
        private static World Duel(uint seed, string red = "heavy", string blue = "sumo")
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[red]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[blue]), Corner = "blue" },
            };
            // (armycost.js kitLevel picks a side's general; each side here is one man, so he is picked whatever his level.)
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = seed, KitLevel = _ => 0 });
        }

        /// <summary>test/overdraft.test.js:352 'reviving a fighter keeps the player flag; a new fighter has none'.</summary>
        [Test]
        public void RevivingAFighterKeepsThePlayerFlagANewFighterHasNone()
        {
            World world = Duel(3);
            Fighter me = world.Fighters[0];
            Fighter him = world.Fighters[1];
            me.Player = true;
            Revive.ReviveFighter(world, me, BodyInputsClone.Of(T.Body.Presets["heavy"]), new double[] { 0, 0, 0 }, 0, Revive.ShieldChoice.AsStyled);
            Assert.That(me.Player, Is.EqualTo(true));
            Assert.That(him.Player != true, Is.True);
        }

        /// <summary>
        /// reclothe's radii are particleRadii(buildBody(inputs)) (physics.js:2204), made by RevivePending's copy of Fighters.ParticleRadii: a man
        /// put in his own clothes again has, on every particle, the radius createFighter gave him (physics.js:140 through Fighters), bit for bit,
        /// for every preset (each made alone by createFighter on a world of his own, as createWorld makes a man on foot).
        /// </summary>
        [Test]
        public void ReclothedInHisOwnClothesEveryPresetKeepsHisRadii()
        {
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                var world = new World(T);
                Fighter man = Fighters.CreateFighter(T, world.Memo, BodyInputsClone.Of(presets.ValueAt(i)), 0, "red", 0, 0, Rng.Seeded(1));
                double[] made = (double[])man.Radius.Clone();
                Revive.Reclothe(world, man, man.Body.Inputs);
                Assert.That(man.Radius.Length, Is.EqualTo(made.Length), presets.KeyAt(i));
                for (int p = 0; p < made.Length; p++)
                    Assert.That(System.BitConverter.DoubleToInt64Bits(man.Radius[p]), Is.EqualTo(System.BitConverter.DoubleToInt64Bits(made[p])), presets.KeyAt(i) + " particle " + p);
            }
            Assert.That(presets.Count, Is.GreaterThan(0));
        }
    }
}
