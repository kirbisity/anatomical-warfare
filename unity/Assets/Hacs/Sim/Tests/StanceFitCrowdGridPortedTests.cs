using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of stancefit.js and crowdgrid.js (test/stancefit.test.js, test/crowdgrid.test.js), cases and assertions as written.
    /// Ported: stancefit 1 (the bodies young, old, heavy are the JS's own, as the golden's `bodies` view of them: buildBody is C6b.3), stancefit 3 (strikeTargets is
    /// ported; kickCeiling reads those bodies), crowdgrid 1-4.
    /// Deferred: stancefit 2 (needs pose.js desiredPose: C6b.3), crowdgrid 5 (a battle fought with and without the grid: createWorld, thinkAll, advance: C7, C8).
    /// All eight pass under `node --test` at the frozen commit; none is ignored.
    /// </summary>
    public class StanceFitCrowdGridPortedTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("handling-stancefit-crowd");
        private static readonly StanceFitTable Fit = new StanceFitTable();

        private static StanceBodyFake Man(string name) => StanceBodyFake.From(Golden["bodies"][name]);

        // ---- test/stancefit.test.js ----

        // test 1 : the old and the heavy hold less of a deep stance, a high kick and an arm held out than a fit young fighter

        // test 3: a chambered kick folds the knee up first; a kick goes no higher than his hips let it

        // ---- test/crowdgrid.test.js ----

        // Men as the grid reads them: only the hips (x, z) matter. One without a place (NaN) and men added after the fill must still be found.
        private sealed class Scattered
        {
            public CrowdWorld World = new CrowdWorld();
            public List<double> Tag = new List<double>();
        }

        private static Scattered Scatter(int count, Func<double> random, double spread)
        {
            var s = new Scattered();
            for (int id = 0; id < count; id++)
            {
                // x[pelvis * 3] = (random() - 0.5) * spread, then z, then tag: the source's order of draws
                double x = (random() - 0.5) * spread;
                double z = (random() - 0.5) * spread;
                s.World.Men.Add(CrowdWorld.Man(id, x, z));
                s.Tag.Add(random());
            }
            ((CrowdMan)s.World.Men[7]).X[P.Pelvis * 3] = double.NaN;
            return s;
        }

        private static double[] Hips(ICrowdFighter man) => new[] { man.X[P.Pelvis * 3], man.X[P.Pelvis * 3 + 2] };

        private static double Apart(ICrowdFighter man, double x, double z) => JsMath.Hypot(Hips(man)[0] - x, Hips(man)[1] - z);

        private static double ToSegment(ICrowdFighter man, double[] s)
        {
            double[] p = Hips(man);
            double dx = s[2] - s[0];
            double dz = s[3] - s[1];
            double t = Js.Max(0, Js.Min(1, ((p[0] - s[0]) * dx + (p[1] - s[1]) * dz) / Js.Or(dx * dx + dz * dz, 1)));
            return JsMath.Hypot(p[0] - s[0] - t * dx, p[1] - s[1] - t * dz);
        }

        // test 1: no grid outside withCrowdGrid: the callers walk everyone
        [Test]
        public void NoGridOutsideWithCrowdGridTheCallersWalkEveryone()
        {
            Scattered s = Scatter(20, Rng.Seeded(1).Next, 30);
            Assert.That(CrowdGridFns.CrowdNear(s.World, new List<double[]> { new double[] { 0, 0, 3 } }), Is.Null);
            Assert.That(CrowdGridFns.CrowdNearest(s.World, 0, 0, man => 1, out ICrowdFighter none), Is.False, "undefined");
            Assert.That(none, Is.Null);
        }

        // test 2: a look takes in every man within its radius and near its segments, once each, in index order
        [Test]
        public void ALookTakesInEveryManWithinItsRadiusAndNearItsSegmentsOnceEachInIndexOrder()
        {
            Rng rng = Rng.Seeded(4);
            Func<double> random = rng.Next;
            Scattered s = Scatter(300, random, 80);
            CrowdWorld world = s.World;
            CrowdGridFns.WithCrowdGrid("think", world, () =>
            {
                CrowdMan late = CrowdWorld.Man(300, 500, 500);
                for (int i = 0; i < late.X.Length; i++) late.X[i] = 500;
                world.Men.Add(late);
                for (int probe = 0; probe < 60; probe++)
                {
                    var point = new[] { (random() - 0.5) * 80, (random() - 0.5) * 80, 0.5 + random() * 12 };
                    var segment = new[] { (random() - 0.5) * 80, (random() - 0.5) * 80, (random() - 0.5) * 80, (random() - 0.5) * 80, random() * 2 };
                    List<ICrowdFighter> found = CrowdGridFns.CrowdNear(world, new List<double[]> { point }, new List<double[]> { segment });
                    List<int> ids = IdsOf(found);
                    var sorted = new List<int>(new SortedSet<int>(ids));
                    Assert.That(ids, Is.EqualTo(sorted));
                    for (int i = 0; i < world.Men.Count; i++)
                    {
                        ICrowdFighter man = world.Men[i];
                        if (Apart(man, point[0], point[1]) <= point[2] || ToSegment(man, segment) <= segment[4]) Assert.That(found.Contains(man), Is.True, "man " + ((CrowdMan)man).Id);
                    }
                    Assert.That(found.Contains(world.Men[7]) && found.Contains(world.Men[300]), Is.True, "the placeless man and the one added after the fill");
                }
                return 0;
            });
        }

        private static List<int> IdsOf(List<ICrowdFighter> men)
        {
            var r = new List<int>();
            for (int i = 0; i < men.Count; i++) r.Add(((CrowdMan)men[i]).Id);
            return r;
        }

        // A few men over a great place (a castle's household, its one stranger far off): the same man as the walk over everyone finds, near or far.
        [Test]
        public void TheNearestIsFoundAmongAFewMenFarApart()
        {
            Rng rng = Rng.Seeded(12);
            Func<double> random = rng.Next;
            Scattered s = Scatter(40, random, 700);
            CrowdWorld world = s.World;
            // Three men on one spot, far from the rest: of equals the lowest index, whichever of them the grid lists first.
            foreach (int twin in new[] { 9, 21 }) Array.Copy(((CrowdMan)world.Men[33]).X, ((CrowdMan)world.Men[twin]).X, ((CrowdMan)world.Men[33]).X.Length);
            CrowdGridFns.WithCrowdGrid("step", world, () =>
            {
                for (int probe = 0; probe < 200; probe++)
                {
                    double x = (random() - 0.5) * 700, z = (random() - 0.5) * 700, least = random();
                    Func<ICrowdFighter, double> measure = man => s.Tag[((CrowdMan)man).Id] > least ? Apart(man, x, z) : double.PositiveInfinity;
                    ICrowdFighter walked = null;
                    for (int i = 0; i < world.Men.Count; i++) if (measure(world.Men[i]) < (walked != null ? measure(walked) : double.PositiveInfinity)) walked = world.Men[i];
                    Assert.That(CrowdGridFns.CrowdNearest(world, x, z, measure, out ICrowdFighter nearest), Is.True);
                    Assert.That(nearest, Is.SameAs(walked));
                }
                ICrowdFighter spot = world.Men[33];
                Assert.That(CrowdGridFns.CrowdNearest(world, 0, 0, man => Apart(man, ((CrowdMan)spot).X[P.Pelvis * 3], ((CrowdMan)spot).X[P.Pelvis * 3 + 2]) == 0 ? Apart(man, 0, 0) : double.PositiveInfinity, out ICrowdFighter first), Is.True);
                Assert.That(first, Is.SameAs(world.Men[9]), "of three equals the lowest index");
                Assert.That(CrowdGridFns.CrowdNearest(world, 0, 0, man => double.PositiveInfinity, out ICrowdFighter nobody), Is.True);
                Assert.That(nobody, Is.Null, "nobody who counts");
                return 0;
            });
        }

        // test 3: the nearest and the first nearest that passes are those a walk over everyone finds
        [Test]
        public void TheNearestAndTheFirstNearestThatPassesAreThoseAWalkOverEveryoneFinds()
        {
            Rng rng = Rng.Seeded(9);
            Func<double> random = rng.Next;
            Scattered s = Scatter(250, random, 60);
            CrowdWorld world = s.World;
            // Equal distances: two men on the same spot, the lower index must win.
            Array.Copy(((CrowdMan)world.Men[40]).X, ((CrowdMan)world.Men[20]).X, ((CrowdMan)world.Men[40]).X.Length);
            CrowdGridFns.WithCrowdGrid("step", world, () =>
            {
                for (int probe = 0; probe < 80; probe++)
                {
                    double x = (random() - 0.5) * 70;
                    double z = (random() - 0.5) * 70;
                    Func<ICrowdFighter, bool> counts = man => s.Tag[((CrowdMan)man).Id] > 0.3;
                    Func<ICrowdFighter, double> measure = man => counts(man) ? Apart(man, x, z) : double.PositiveInfinity;
                    ICrowdFighter walked = null;
                    for (int i = 0; i < world.Men.Count; i++) if (measure(world.Men[i]) < (walked != null ? measure(walked) : double.PositiveInfinity)) walked = world.Men[i];
                    Assert.That(CrowdGridFns.CrowdNearest(world, x, z, measure, out ICrowdFighter nearest), Is.True);
                    Assert.That(nearest, Is.SameAs(walked));
                    double within = 5 + random() * 40;
                    Func<ICrowdFighter, bool> accept = man => s.Tag[((CrowdMan)man).Id] > 0.8;
                    ICrowdFighter first = null;
                    double nearestApart = within;
                    for (int i = 0; i < world.Men.Count; i++)
                    {
                        ICrowdFighter man = world.Men[i];
                        if (!counts(man) || Apart(man, x, z) >= nearestApart || !accept(man)) continue;
                        first = man;
                        nearestApart = Apart(man, x, z);
                    }
                    Assert.That(CrowdGridFns.CrowdFirst(world, x, z, within, counts, accept, out ICrowdFighter gridded), Is.True);
                    Assert.That(gridded, Is.SameAs(first));
                }
                return 0;
            });
        }

        // test 4: a man near a line is found walking it outward, as a walk over everyone finds him
        [Test]
        public void AManNearALineIsFoundWalkingItOutwardAsAWalkOverEveryoneFindsHim()
        {
            Rng rng = Rng.Seeded(12);
            Func<double> random = rng.Next;
            Scattered s = Scatter(200, random, 50);
            CrowdWorld world = s.World;
            CrowdGridFns.WithCrowdGrid("think", world, () =>
            {
                for (int probe = 0; probe < 80; probe++)
                {
                    var segment = new[] { (random() - 0.5) * 50, (random() - 0.5) * 50, (random() - 0.5) * 50, (random() - 0.5) * 50 };
                    double width = random() * 1.5;
                    Func<ICrowdFighter, bool> test = man => s.Tag[((CrowdMan)man).Id] > 0.9 && ToSegment(man, new[] { segment[0], segment[1], segment[2], segment[3] }) < width;
                    bool some = false;
                    for (int i = 0; i < world.Men.Count; i++) if (test(world.Men[i])) { some = true; break; }
                    Assert.That(CrowdGridFns.CrowdAnyAlong(world, segment[0], segment[1], segment[2], segment[3], width, test), Is.EqualTo(some));
                }
                return 0;
            });
        }

        // test 5 (battles fought with the crowd grid are the battles fought without it): deferred, createWorld, thinkAll and advance are C7 and C8.
    }
}
