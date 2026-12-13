using System;
using System.Linq;
using Hacs.Viewer.Land;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // Each place's ground from its own source numbers (slice L0 session 3): the stage's Terrains are the source's land (PLACE_ENV terrain) beyond the floor, so two
    // places with other numbers have other heights, colours and layers; and over the fought floor the near Terrain is the sim's own ground (the lie) to the bit, which
    // the Terrain's 16-bit heights then hold to under a centimetre.
    public sealed class PlaceLandTests
    {
        // (a floor of the field's size; the stage keeps the land level out to the place's keep or the floor's edge and 2 m, as LandView does)
        private const double HalfX = 60, HalfZ = 40;

        private static (Func<double, double, double> ground, LieField lie) Ground(LandPlace place)
        {
            LieField lie = EnvLie.Of(place, LieArena.Of(HalfX, HalfZ));
            double keepX = Math.Max(double.IsNaN(place.KeepX) ? 0 : place.KeepX, HalfX + 2), keepZ = Math.Max(double.IsNaN(place.KeepZ) ? 0 : place.KeepZ, HalfZ + 2);
            var height = new HeightField(place, keepX, keepZ, lie);
            return ((x, z) => height.At(x, -z), lie);
        }

        private static double[] Near(LandPlace place) =>
            PlaceRelief.Heights(Ground(place).ground, HalfX, HalfZ, EnvLie.Margin, PlaceRelief.For(PlaceLookApplier.Resolve(place.Name).Family, true));

        // (each place's land made once for every pair it is in: its near and far heights and its layers' shares, the costly part)
        private sealed class Made { public double[] Near, Far; public float[] Shares; }
        private static readonly System.Collections.Generic.Dictionary<string, Made> MadeOf = new System.Collections.Generic.Dictionary<string, Made>();

        private static Made Of(LandPlace place)
        {
            if (MadeOf.TryGetValue(place.Name, out Made made)) return made;
            Func<double, double, double> ground = Ground(place).ground;
            PlaceRelief.Recipe recipe = PlaceRelief.For(PlaceLookApplier.Resolve(place.Name).Family, true);
            double[] near = PlaceRelief.Heights(ground, HalfX, HalfZ, EnvLie.Margin, recipe);
            made = new Made
            {
                Near = near,
                Far = PlaceRelief.FarHeights(ground, near, recipe),
                // (the layers as the stage lays them: over the land's near map, its worn patches, and beyond it the land's far wear)
                Shares = Shares(PlaceGround.Splat(65, PlaceRelief.Samples, PlaceRelief.Size, near, place, Map(place))),
            };
            return MadeOf[place.Name] = made;
        }

        // One pair a case, so each has its own time (the five together ran past NUnit's 180 s with three editors on the machine).
        [TestCase("carrhae", "plain")]
        [TestCase("mobei", "carrhae")]
        [TestCase("field", "catalaunian")]
        [TestCase("agincourt", "sarhu")]
        [TestCase("cerignola", "pearlRiver")]
        public void TwoPlacesWithOtherNumbersHaveOtherHeightsColoursAndLayers(string a, string b)
        {
            {
                LandPlace pa = LandPlaces.Find(a), pb = LandPlaces.Find(b);
                Made ma = Of(pa), mb = Of(pb);
                double[] ha = ma.Near, hb = mb.Near;
                double most = 0;
                for (int k = 0; k < ha.Length; k++) most = Math.Max(most, Math.Abs(ha[k] - hb[k]));
                Assert.That(most, Is.GreaterThan(1.0), a + " and " + b + ": their near land differs (most " + most + " m)");
                double[] fa = ma.Far, fb = mb.Far;
                Assert.That(fa.Max() - fa.Min(), Is.Not.EqualTo(fb.Max() - fb.Min()).Within(1.0), a + " and " + b + ": their far land (ridges, mountains) differs");
                Assert.That(PlaceGround.ColoursOf(pa), Is.Not.EqualTo(PlaceGround.ColoursOf(pb)), a + " and " + b + ": their ground colours differ");
                float[] sa = ma.Shares, sb = mb.Shares;
                string shares = " (grass, dry, soil, rock: " + string.Join(", ", sa) + " against " + string.Join(", ", sb) + ")";
                if (FarWorn(pa) >= 1 && FarWorn(pb) >= 1)
                {
                    // (two lands worn bare beyond their maps (Wear 1 and over: the desert and the gravel) are soil nearly all over by the source's own rule; their soil is
                    // what differs, its colour)
                    Assert.That(sa[2], Is.GreaterThan(0.9f), a + ": worn bare" + shares);
                    Assert.That(sb[2], Is.GreaterThan(0.9f), b + ": worn bare" + shares);
                    Assert.That(PlaceGround.ColoursOf(pa)[2], Is.Not.EqualTo(PlaceGround.ColoursOf(pb)[2]), a + " and " + b + ": their bare ground's colour differs");
                    return;
                }
                Assert.That(Enumerable.Range(0, 4).Max(r => Math.Abs(sa[r] - sb[r])), Is.GreaterThan(0.02f), a + " and " + b + ": their layers lie otherwise" + shares);
            }
        }

        // the land's near map as its LandView builds it (no shadows or footprints stood on the stage), and the source's wear beyond it (envTerrain's far worn)
        private static NearMapData Map(LandPlace place)
        {
            double keepX = Math.Max(double.IsNaN(place.KeepX) ? 0 : place.KeepX, HalfX + 2), keepZ = Math.Max(double.IsNaN(place.KeepZ) ? 0 : place.KeepZ, HalfZ + 2);
            var height = new HeightField(place, keepX, keepZ, EnvLie.Of(place, LieArena.Of(HalfX, HalfZ)));
            return NearMapBuilder.Build(place, height, LandView.SunWay(place), new NearShadow[0], new NearFootprint[0]);
        }

        private static double FarWorn(LandPlace place) => Math.Min(1, Math.Max(0, (place.Wear - 0.5) * 2));

        private static float[] Shares(float[,,] splat)
        {
            int n = splat.GetLength(0);
            var share = new float[4];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                    for (int r = 0; r < 4; r++) share[r] += splat[z, x, r] / (n * n);
            return share;
        }

        [Test]
        public void OverTheFoughtFloorTheNearTerrainIsTheSimsGroundToACentimetre()
        {
            foreach (LandPlace place in LandPlaces.All)
            {
                (Func<double, double, double> ground, LieField lie) = Ground(place);
                double[] h = Near(place);
                int checkedSamples = 0;
                for (int j = 0; j < PlaceRelief.Samples; j++)
                    for (int i = 0; i < PlaceRelief.Samples; i++)
                    {
                        double x = PlaceRelief.X(i), z = PlaceRelief.X(j);
                        if (Math.Abs(x) > HalfX + EnvLie.Margin || Math.Abs(z) > HalfZ + EnvLie.Margin) continue;
                        // (the sim's ground: the lie's own field where it has one (the physics reads it), else the land's height there)
                        double sim = lie != null && EnvLie.At(lie, x, -z, out double inField) ? inField : ground(x, z);
                        Assert.AreEqual(sim, h[j * PlaceRelief.Samples + i], 0.0, place.Name + " at (" + x + ", " + z + ")");
                        checkedSamples++;
                    }
                Assert.That(checkedSamples, Is.EqualTo((int)(2 * (HalfX + EnvLie.Margin) + 1) * (int)(2 * (HalfZ + EnvLie.Margin) + 1)), place.Name);
                // (the Terrain keeps its heights in 16 bits over the range of its samples (0..32766): a step must be under a centimetre)
                double range = h.Max() - h.Min();
                Assert.That(range / 32766.0, Is.LessThan(0.01), place.Name + ": the near Terrain's 16-bit step over its " + range + " m");
            }
        }
    }
}
