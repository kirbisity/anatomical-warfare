using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The Japanese of 1575 to 1600 as they are dressed since 2026-12-25: no ō-yoroi in the battles of those years, most of them ashigaru, some of those bare-headed; what the munition armour covers is what is modelled of it.</summary>
    public class JapaneseFootTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        [Test]
        public void NoOyoroiInTheBattlesOfTheGunpowderAge([Values("sekigahara", "nagashino", "pyongyang", "byeokjegwan")] string battle)
        {
            int ashigaru = 0, bare = 0, samurai = 0;
            for (uint seed = 1; seed <= 12; seed++)
            {
                CastSides cast = OrdersTool.Levels.BattleOf(battle).Cast(Rng.Seeded(seed));
                foreach (BodyInputs man in cast["red"].Concat(cast["blue"])) // js-for-of
                {
                    Assert.That(man.Outfit.Kind, Is.Not.EqualTo("samurai"), man.Name);
                    if (man.Outfit.Kind == "samuraiTosei") samurai++;
                    if (man.Outfit.Kind != "ashigaru") continue;
                    ashigaru++;
                    if (man.Outfit.Design >= 5) bare++;
                }
            }
            Assert.That(ashigaru, Is.GreaterThan(samurai), "most of them ashigaru (Nagashino 45 to 25, Sekigahara 57 to 12)");
            Assert.That(samurai, Is.GreaterThan(0));
            Assert.That((double)bare / ashigaru, Is.InRange(0.08, 0.3), "a headband now and then");
        }

        [Test]
        public void TheMunitionArmourStopsWhereItsIronIs()
        {
            ArmourBuild build = T.ArmourBuild.Of("okegawa"), tosei = T.ArmourBuild.Of("toseiDo");
            Assert.That(build.At(ArmourPlace.UpperArm), Is.Null, "a cloth sleeve");
            Assert.That(build.At(ArmourPlace.Neck), Is.Null);
            foreach (int place in new[] { ArmourPlace.Trunk, ArmourPlace.Hips, ArmourPlace.Thigh, ArmourPlace.Forearm }) // js-for-of
                Assert.That(build.At(place).PointJoules("iron"), Is.GreaterThan(0).And.LessThan(tosei.At(place).PointJoules("iron")), ArmourPlace.Name(place));
        }
    }
}
