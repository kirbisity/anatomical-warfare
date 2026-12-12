// test/walkfield.test.js (slice B3-S2), its three cases: the same works, men, draws (seededRandom(4)), assertions and tolerances. The first two are
// the walk field's own (a stub world of one man, as the source's `oneMan`; FieldPortedTests deferred them to createWorld's lane, C7.3b, which is
// merged); the third is a story battle thought for as the hero perceives it, on Pyongyang (waits on B7).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class WalkFieldPortedTests
    {
        private static List<double[]> Points(params double[][] points) => new List<double[]>(points);

        private static double[] V(params double[] a) => a;

        private static readonly List<double[]> Profile = Points(V(-2.4, 0), V(-1.6, -1.2), V(-0.5, -1.2), V(0.3, 0.7), V(1.5, 0.7), V(2.6, 0));

        // A palisade with its lower end free and a gap a ladder's width, and apart from it a ditch: walkingDistance is exact for each alone (round a
        // wall's end on flat ground; straight over a ditch), the field is held to it there.
        private static Arena Fenced() => new Arena
        {
            HalfX = 20, HalfZ = 12,
            Works = new Works { Walls = new List<WorksWall> { new WorksWall { Points = Points(V(4, -10), V(4, 12)), Height = 1.8, Kind = "palisade", Gaps = Points(V(14, 15.1)) } } },
        };

        private static Arena Ditched() => new Arena
        {
            HalfX = 20, HalfZ = 12,
            Works = new Works { Ditches = new List<Ditch> { new Ditch { From = V(-2, -12), To = V(-2, 12), Profile = Profile } } },
        };

        // The palisade right across the floor: the gap is the only way.
        private static Arena Closed() => new Arena
        {
            HalfX = 20, HalfZ = 12,
            Works = new Works { Walls = new List<WorksWall> { new WorksWall { Points = Points(V(4, -12), V(4, 12)), Height = 1.8, Kind = "palisade", Gaps = Points(V(16, 17.1)) } } },
        };

        /// <summary>:25 oneMan: one man of `corner` standing at (x, z), in a world of the arena (only what the field reads of him).</summary>
        private static World OneMan(Arena arena, double x, double z, string corner = "blue")
        {
            var man = new Fighter { Id = 0, Corner = corner, State = "up", X = new double[Hacs.Sim.P.Pelvis * 3 + 3] };
            man.X[Hacs.Sim.P.Pelvis * 3] = x;
            man.X[Hacs.Sim.P.Pelvis * 3 + 2] = z;
            return new World { Arena = arena, Fighters = new List<Fighter> { man }, Time = 0, Memo = new MemoTables() };
        }

        /// <summary>:34 the walk field's nearest walk is fieldworks.js walkingDistance to within a cell.</summary>
        [Test]
        public void TheWalkFieldsNearestWalkIsFieldworksWalkingDistanceToWithinACell()
        {
            Rng random = Rng.Seeded(4);
            int compared = 0;
            for (int k = 0; k < 400; k += 1)
            {
                Arena arena = k % 2 != 0 ? Fenced() : Ditched();
                double[] from = { -14 + random.Next() * 26, -9 + random.Next() * 18 };
                double angle = random.Next() * Math.PI * 2;
                double[] to = { from[0] + Math.Cos(angle) * random.Next() * 12, from[1] + Math.Sin(angle) * random.Next() * 12 };
                if (Math.Abs(to[0]) > 19 || Math.Abs(to[1]) > 11) continue;
                World world = OneMan(arena, from[0], from[1]);
                double exact = FieldWorks.WalkingDistance(world, from, to);
                if (exact > WalkFieldSpec.Reach - 2) continue;
                WalkNearest field = WalkFieldFns.NearestWalk(world, "blue", to[0], to[1]);
                string where = "[" + from[0] + "," + from[1] + "] to [" + to[0] + "," + to[1] + "]";
                // (Nothing said: further than `reach` from the works, where the straight line is the walk.)
                if (field == null)
                {
                    Assert.That(Math.Abs(exact - JsMath.Hypot(to[0] - from[0], to[1] - from[1])), Is.LessThan(1e-9), where + ": off the works, straight");
                    continue;
                }
                Assert.That(field.Who, Is.EqualTo(0), where + ": field " + field.Walk + ", exact " + exact.ToString("0.00"));
                // (Never much shorter; longer by at most a cell's diagonal and the grid's bends.)
                Assert.That(field.Walk > exact - 0.1 && field.Walk < exact + WalkFieldSpec.Cell * Math.Sqrt(2), Is.True,
                    where + ": field " + field.Walk.ToString("0.00") + ", exact " + exact.ToString("0.00"));
                compared += 1;
            }
            Assert.That(compared, Is.GreaterThan(200), compared + " compared");
        }

        /// <summary>:58 the field goes round a wall by its gap, narrower than a cell, and says nothing far from the works.</summary>
        [Test]
        public void TheFieldGoesRoundAWallByItsGapNarrowerThanACellAndSaysNothingFarFromTheWorks()
        {
            // Across the palisade at z = -4: through the 1.1 m gap at z 4-5.1, not through the posts.
            World world = OneMan(Closed(), 1, -4);
            WalkNearest across = WalkFieldFns.NearestWalk(world, "blue", 7, -4);
            double round = JsMath.Hypot(4 - 1, 4.55 + 4) + JsMath.Hypot(7 - 4, -4 - 4.55);
            Assert.That(across.Walk > round - 0.5 && across.Walk < round + 1.5, Is.True, "round by the gap: " + across.Walk.ToString("0.00") + " (" + round.ToString("0.00") + " by its middle)");
            // Past `reach` it is beyond: no walk.
            world.Fighters[0].X[Hacs.Sim.P.Pelvis * 3 + 2] = -11;
            world.Time = 1;
            Assert.That(WalkFieldFns.NearestWalk(world, "blue", 7, -11).Walk, Is.EqualTo(double.PositiveInfinity));
            // Of a side with nobody standing: no walk.
            world.Fighters[0].State = "out";
            world.Time = 2;
            Assert.That(WalkFieldFns.NearestWalk(world, "blue", 2, 0).Walk, Is.EqualTo(double.PositiveInfinity));
            // On open ground (no works) the field says nothing: the straight line is the walk.
            Assert.That(WalkFieldFns.NearestWalk(new World { Arena = new Arena { HalfX = 20, HalfZ = 12 }, Fighters = new List<Fighter>(), Time = 0, Memo = new MemoTables() }, "blue", 0, 0), Is.Null);
        }

        /// <summary>:76 a story battle is thought for as the hero perceives it: the men near him or in his view in full, the far ones at a slower beat.</summary>
        [Test]
        public void AStoryBattleIsThoughtForAsTheHeroPerceivesItTheMenNearHimOrInHisViewInFullTheFarOnesAtASlowerBeat()
        {
            // (The source's battle is Pyongyang's: its setup waits on B7.)
            try
            {
                Hacs.Game.Story.StoryBattle battle = StoryBattleFixture.Battle("pyongyang");
                battle.Setup(StoryBattleFixture.Life(battle, "soldier", "front"), 1);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive("waits on B7: places/pyongyang.js pyongyangPlan().outside and the SCENARIOS.pyongyang ground table: " + e.Message);
            }
            Assert.Fail("pyongyang's setup is made now: port walkfield.test.js:76's body (the perceive assertions) here");
        }
    }
}
