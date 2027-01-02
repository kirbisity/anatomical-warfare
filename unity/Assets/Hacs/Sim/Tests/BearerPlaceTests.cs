using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The flag's bearer and his general's guards in Battle Mode (BattleGeneralFns.ArmGenerals): every man who stands by a general has a place of his own
    /// round him. A side of 160 men or more gives its general five guards (BATTLE_GENERAL guardsMost), as many as the ring has bearings (slots), and the
    /// bearer's own place is the fifth of them (Worlds.BearerPlace).
    /// </summary>
    public class BearerPlaceTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static World Sides(int men)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < men; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "red" });
            for (int i = 0; i < men; i++) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" });
            return Engine.Sim.CreateWorld(T, entries, Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = 4, Arena = new Arena { HalfX = 120, HalfZ = 120 } }));
        }

        [TestCase(20)]
        [TestCase(160)]
        public void EveryManWhoStandsByAGeneralHasAPlaceOfHisOwn(int men)
        {
            World world = Sides(men);
            Assert.That(world.Generals, Is.Not.Null, "a side of knights has a flag and a man to bear it");
            BattleGeneralFns.ArmGenerals(Ai, world, null, -1, false, null, (inputs, than) => true);
            foreach (string corner in new[] { "red", "blue" })
            {
                Fighter general = world.Fighters[(int)world.Commanders[corner].Value];
                Fighter bearer = world.Fighters[(int)world.Standards[corner].Leader];
                Assert.That(bearer.GuardOf, Is.EqualTo((double?)general.Id), "the bearer is his general's man");
                double[] at = BattleGeneralFns.SpotOf(general);
                var places = new List<double[]>();
                int by = 0;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.GuardOf != general.Id) continue;
                    by++;
                    double[] place = BattleGeneralFns.GuardSlot(Ai, at, general.Yaw, man.GuardIndex ?? 0, man.GuardRing);
                    foreach (double[] taken in places)
                        Assert.That(JsMath.Hypot(taken[0] - place[0], taken[1] - place[1]), Is.GreaterThan(1.0), corner + ": man " + man.Id + " (place " + man.GuardIndex + ") is sent to another's place");
                    places.Add(place);
                }
                Assert.That(by, Is.EqualTo(1 + (int)BattleGeneralFns.GuardCount(Ai, men)), "the bearer and the guards");
            }
        }
    }
}
