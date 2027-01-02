// The sea round Dunnottar's rock as the swell finds it: the map PlaceSea makes of the story's floor (StorySea) at each of its tides. HACS_SEA_DUMP=folder writes
// each map's depths and how hard a storm's common wave breaks there, as raw floats, to be drawn beside the plan.
using System;
using System.Diagnostics;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Foundation;
using Hacs.Player;
using Hacs.Story;
using Hacs.Viewer.Showcase.Fx;
using Hacs.Viewer.Showcase.Places;
using NUnit.Framework;

namespace Hacs.Places.Tests
{
    public sealed class CastleSeaTests
    {
        private static readonly Lazy<StoryPlace> Place = new Lazy<StoryPlace>(() => StoryPlace.Load(DataFolder.Content(), "dunnottar"));

        // (as PlaceSea.MakeMap has it)
        private static SeaMap Map(Func<double, double, double> ground, Func<double, double, double> floor, double level)
            => new SeaMap(SeaMap.Depths(ground, floor, level), 0f, 0f, 768f, 256, -0.55, -0.83);

        private static void Dump(string name, SeaMap map)
        {
            string folder = Environment.GetEnvironmentVariable("HACS_SEA_DUMP");
            if (string.IsNullOrEmpty(folder)) return;
            using var w = new BinaryWriter(File.Create(Path.Combine(folder, name + ".f32")));
            foreach (float[] of in new[] { map.Depth, map.Time }) foreach (float f in of) w.Write(f);
        }

        [TestCase("low"), TestCase("high")]
        public void TheOpenSeaIsDeepAndUnbrokenAndTheSwellBreaksAtTheRocksFoot(string tide)
        {
            CoastGround coast = StorySea.Coast();
            double level = Place.Value.Water.Levels[tide];
            var clock = Stopwatch.StartNew();
            Func<double, double, double> floor = StorySea.Floor(Place.Value);
            long made = clock.ElapsedMilliseconds;
            SeaMap map = Map(coast.At, floor, level);
            TestContext.Out.WriteLine(tide + ": floor " + made + " ms, map " + (clock.ElapsedMilliseconds - made) + " ms, in " + map.InX.ToString("0.00") + " " + map.InZ.ToString("0.00"));
            Dump("castle-" + tide, map);
            // (a storm's tallest wave and its common one)
            double common = SeaMap.Height(1) * 0.6, tallest = SeaMap.Height(1) * 1.9;
            int open = 0, calm = 0, near = 0, breaks = 0;
            for (int j = 0, k = 0; j < map.N; j++)
                for (int i = 0; i < map.N; i++, k++)
                {
                    double x = (i + 0.5) * 3 - 384, z = (j + 0.5) * 3 - 384;
                    // (the open sea: east of the rock and wide of it north and south)
                    if (x > 300 || x > 20 && Math.Abs(z) > 170) { open++; if (map.Depth[k] > 10 && SeaMap.Broken(tallest, map.Depth[k]) < 0.01f) calm++; }
                    if (x > 0 && x < 280 && Math.Abs(z) < 120 && map.Depth[k] > 0.02f) { near++; if (SeaMap.Broken(common, map.Depth[k]) > 0.5f) breaks++; }
                }
            TestContext.Out.WriteLine("open sea " + calm + " of " + open + " deep and unbroken; about the rock " + breaks + " of " + near + " of the water breaks a common wave");
            Assert.That(calm, Is.EqualTo(open), "the open sea is deep and no wave breaks on it");
            Assert.That(breaks / (double)near, tide == "low" ? Is.InRange(0.05, 0.4) : Is.InRange(0.002, 0.4), "the swell breaks about the rock, and only there");
        }

        // Between the tides PlaceSea keeps a map until the sea has moved 1.7 m, its depths shifted with the tide at once: what that map says breaks must be near what
        // one made for the tide itself says, all the way up, and no open water may ever turn to foam.
        [Test]
        public void AsTheTideCreepsNothingBreaksOnTheOpenSeaAndTheDepthsHold()
        {
            CoastGround coast = StorySea.Coast();
            Func<double, double, double> floor = StorySea.Floor(Place.Value);
            double low = Place.Value.Water.Levels["low"], high = Place.Value.Water.Levels["high"], at = low;
            SeaMap map = Map(coast.At, floor, low);
            int made = 0;
            for (double level = low; level <= high + 1e-9; level += 0.25)
            {
                if (Math.Abs(level - at) > 1.7) { map = Map(coast.At, floor, level); at = level; made++; }
                SeaMap own = Map(coast.At, floor, level);
                int wet = 0, far = 0, open = 0;
                double late = 0;
                for (int k = 0; k < map.Depth.Length; k++)
                {
                    double x = (k % map.N + 0.5) * 3 - 384, z = (k / map.N + 0.5) * 3 - 384, shown = map.Depth[k] + level - at;
                    if (own.Depth[k] > 0.02f) { wet++; if (Math.Abs(shown - own.Depth[k]) > 0.01) far++; }
                    if ((x > 300 || x > 20 && Math.Abs(z) > 170) && (shown < 10 || SeaMap.Broken(SeaMap.Height(1) * 1.9, shown) > 0.01f)) open++;
                    if (x > 0 && x < 280 && Math.Abs(z) < 120 && own.Depth[k] > 0.3f) late = Math.Max(late, Math.Abs(map.Time[k] - own.Time[k]));
                }
                TestContext.Out.WriteLine(level.ToString("0.00") + " (map of " + at.ToString("0.00") + "): " + far + " of " + wet + " wet points have another depth, open sea broken " + open + ", a crest off by at most " + late.ToString("0.0") + " s");
                Assert.That(open, Is.Zero, "the open sea at " + level);
                Assert.That(far / (double)wet, Is.LessThan(0.02), "the depths at " + level);
            }
            TestContext.Out.WriteLine("made again " + made + " times from low water to high");
            Assert.That(made, Is.InRange(1, 3));
        }

        // The other coasts have no floor of their own and no tide: their maps are what they were, to the bit.
        [TestCase("hospitallerFort", null), TestCase("hospitallerFort", "rhodes"), TestCase("coastFort", null), TestCase("coastVillage", null), TestCase("dunnottar", null)]
        public void TheOtherCoastsMapsAreAsTheyWere(string key, string card)
        {
            CoastPlace coast = CoastPlace.For(key, card);
            double sea = coast.Coast.Sea;
            SeaMap now = Map(coast.GroundAt, null, sea + 0f), was = new SeaMap((x, z) => sea - coast.GroundAt(x, z), 0f, 0f, 768f, 256, -0.55, -0.83);
            Assert.That(now.Depth, Is.EqualTo(was.Depth)); Assert.That(now.Time, Is.EqualTo(was.Time));
            Assert.That(now.RiseX, Is.EqualTo(was.RiseX)); Assert.That(now.RiseZ, Is.EqualTo(was.RiseZ));
        }

        [Test]
        public void TheFortsSeaForComparison()
        {
            CoastPlace fort = CoastPlace.For("hospitallerFort", null);
            SeaMap map = Map(fort.GroundAt, null, fort.Coast.Sea);
            Dump("fort", map);
            int wet = 0, breaks = 0;
            foreach (float d in map.Depth) if (d > 0.02f) { wet++; if (SeaMap.Broken(SeaMap.Height(1) * 1.9, d) > 0.5f) breaks++; }
            TestContext.Out.WriteLine("the fort: " + breaks + " of " + wet + " of its water breaks the tallest wave");
            Assert.That(breaks / (double)wet, Is.InRange(0.005, 0.3));
        }
    }
}
