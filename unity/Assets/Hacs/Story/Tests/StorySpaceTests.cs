// The story's space rule (StorySpace): a story written in the picture's own plan is read as ever; one written in a place's plan (The Last Night in
// Pyongyang's town: x east of the town's corner, z south) is turned once as it is read, and stands where that place is drawn.
using System;
using Hacs.Sim;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    public class StorySpaceTests
    {
        [TearDown]
        public void Back() => StorySpace.Written();

        [Test]
        public void TheCastlesPlanIsThePicturesOwn()
        {
            StoryPlace.Load(DataFolder.Content(), "lastnight");
            StoryPlace castle = StoryPlace.Load(DataFolder.Content(), "dunnottar");
            Assert.That(StorySpace.South, Is.False);
            Assert.That(StorySpace.East, Is.EqualTo(0));
            Assert.That(StorySpace.Ground(12, -7), Is.EqualTo(new[] { 12.0, -7.0 }));
            Assert.That(StorySpace.Yaw(0.4), Is.EqualTo(-0.4));
            double[] rows = { 1, 2, 3, 4 };
            Assert.That(StorySpace.Heights(rows, 2), Is.SameAs(rows));
            Assert.That(castle.Ground.Count, Is.GreaterThan(100));
        }

        [Test]
        public void ATownsPlanIsTurnedOverOnceAsEveryPlacesGroundIs()
        {
            StorySpace.Written(Data.ParseJson(@"{ ""plan"": { ""east"": 60, ""second"": ""south"" } }", "plan"));
            // (where the town's drawing puts the same point of its plan: x less its shift, z turned over by the simulation's own rule)
            Assert.That(StorySpace.Ground(22.7, 29.1), Is.EqualTo(new[] { 22.7 - 60, SimSpace.Plan(29.1) }));
            double[] back = StorySpace.Plan(22.7 - 60, SimSpace.Plan(29.1));
            Assert.That(back[0], Is.EqualTo(22.7).Within(1e-12)); Assert.That(back[1], Is.EqualTo(29.1).Within(1e-12));
            // a man who faces south in the plan (its +z: the file's facing pi/2) looks along the simulation's (cos y, -sin y), which must be the turned south
            double yaw = StorySpace.Yaw(Math.PI / 2);
            double[] south = StorySpace.Ground(60, 1);
            Assert.That(Math.Cos(yaw), Is.EqualTo(south[0]).Within(1e-12));
            Assert.That(-Math.Sin(yaw), Is.EqualTo(south[1]).Within(1e-12));
            Assert.That(StorySpace.FacingOf(south[0], south[1]), Is.EqualTo(Math.PI / 2).Within(1e-12));
            Assert.That(StorySpace.Heights(new double[] { 1, 2, 3, 4, 5, 6 }, 2), Is.EqualTo(new double[] { 5, 6, 3, 4, 1, 2 }));
        }

        [Test]
        public void TheLastNightStandsWhereTheTownIsDrawn()
        {
            DataFolder content = DataFolder.Content();
            StoryPlace place = StoryPlace.Load(content, "lastnight");
            Assert.That(StorySpace.South, Is.True);
            // the room one wakes in: the town's plan (20.75, 28.7), drawn by the town at (20.75 - 60, -28.7)
            Assert.That(place.StartAt[0], Is.EqualTo(20.75 - StorySpace.East).Within(1e-9));
            Assert.That(SimSpace.Z(place.StartAt[2]), Is.EqualTo(-28.7).Within(1e-9));
            // the level's points are turned by the same plan, whichever of the two is read first
            StorySpace.Written();
            StoryLevel.Load(content, "lastnight");
            Assert.That(StorySpace.South, Is.True);
        }
    }
}
