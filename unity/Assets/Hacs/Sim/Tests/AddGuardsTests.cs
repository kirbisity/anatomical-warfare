using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// battlegeneral.js:177 addGuards through physics.js joinWorld (Revive.JoinWorld), the engine's own mechanism, on a plain two-a-side world: the
    /// source's own addGuards cases (battlegeneral.test.js :79 to :506) run a custom battle's world (custombattle.js, B6d), which this lane does not
    /// hold: they stay in BattleGeneralSourceTests, Ignored with that. What is held here is the mechanism they rest on: new men added on top of a
    /// side, each at his own place round the general (guardSlot), named afresh, his guardInputs from the retainer when it is no better than him.
    /// </summary>
    public class AddGuardsTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static World Side()
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["street"]), Corner = "blue" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["street"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 40, HalfZ = 40 } }));
        }

        private static OrderedMap<string, double> Counts(double red) => new OrderedMap<string, double>(jsObjectKeys: true) { ["red"] = red };

        [Test]
        public void ACustomBattlesGuardsAreNewMenOnTopOfHisSide_EachAtHisOwnPlaceRoundHim_NamedAfreshAndHisOwnKind()
        {
            World world = Side();
            Fighter general = world.Fighters[0];
            double[] at = BattleGeneralFns.SpotOf(general);
            int before = world.Fighters.Count;
            BattleGeneralFns.ArmGenerals(Ai, world, "red", 0, true, Counts(2), (inputs, than) => true);
            Assert.That(world.Fighters.Count, Is.EqualTo(before + 2), "added on top of his men, none drawn from them");
            Assert.That(world.Commanders["red"], Is.EqualTo((double?)general.Id));
            double ring = Ai.BattleGeneral.BattleGeneral.Ring;
            for (int index = 0; index < 2; index++)
            {
                Fighter guard = world.Fighters[before + index];
                Assert.That(guard.Id, Is.EqualTo((double)(before + index)));
                Assert.That(guard.Corner, Is.EqualTo("red"));
                Assert.That(guard.GuardOf, Is.EqualTo((double?)general.Id));
                Assert.That(guard.GuardIndex, Is.EqualTo((double?)index));
                Assert.That(guard.GuardRing, Is.EqualTo((double?)ring));
                double[] slot = BattleGeneralFns.GuardSlot(Ai, at, general.Yaw, index, ring);
                double[] stands = BattleGeneralFns.SpotOf(guard);
                Assert.That(JsMath.Hypot(stands[0] - slot[0], stands[1] - slot[1]) < 0.5, Is.True, "guard " + index + " stands at his slot (" + stands[0] + ", " + stands[1] + " against " + slot[0] + ", " + slot[1] + ")");
            }
            string name = general.Body.Inputs.Name;
            // (Both his knights bear one name: the first guard is that name's 2, the next its 3: freshName.)
            Assert.That(world.Fighters[before].Body.Inputs.Name, Is.EqualTo(name + " 2"), "a name not yet in the fight");
            Assert.That(world.Fighters[before + 1].Body.Inputs.Name, Is.EqualTo(name + " 3"));
            Assert.That(world.Fighters.Skip(before).All(guard => guard.Body.Inputs.Style == general.Body.Inputs.Style), Is.True, "no retainer: his own kind");
        }

        [Test]
        public void AGuardIsHisRetainersWhenNoBetterEquippedThanHim_ElseHisGeneralsOwnKind_NeverLeading()
        {
            World world = Side();
            Fighter general = world.Fighters[0];
            int before = world.Fighters.Count;
            var asked = new List<double>();
            Func<BodyInputs, double, BodyInputs> retainer = (own, index) =>
            {
                asked.Add(index);
                BodyInputs man = BodyInputsClone.Of(T.Body.Presets["street"]);
                man.Name = "Retainer";
                man.Leads = true;
                return man;
            };
            BattleGeneralFns.ArmGenerals(Ai, world, "red", 0, true, Counts(2), (inputs, than) => inputs.Name == "Retainer", retainer);
            Assert.That(asked, Is.EqualTo(new List<double> { 0, 1 }), "asked of the general's inputs, by index");
            Assert.That(world.Fighters[before].Body.Inputs.Name, Is.EqualTo("Retainer"));
            Assert.That(world.Fighters[before + 1].Body.Inputs.Name, Is.EqualTo("Retainer 2"), "named afresh, the first taken");
            Assert.That(world.Fighters[before].Body.Inputs.Leads, Is.Null, "never leading");

            // A retainer better equipped than he is: the general's own kind instead.
            World second = Side();
            BattleGeneralFns.ArmGenerals(Ai, second, "red", 0, true, Counts(1), (inputs, than) => false, retainer);
            Assert.That(second.Fighters[before].Body.Inputs.Name, Does.StartWith(second.Fighters[0].Body.Inputs.Name));
            Assert.That(second.Fighters[before].Body.Inputs.Style, Is.EqualTo(second.Fighters[0].Body.Inputs.Style));
        }
    }
}
