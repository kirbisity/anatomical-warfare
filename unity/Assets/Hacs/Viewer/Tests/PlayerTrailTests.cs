using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Lane smooth-near: the man played read where he is drawn, between two answers (<see cref="PlayerTrail"/>).</summary>
    public sealed class PlayerTrailTests
    {
        [Test]
        public void TheManPlayedIsReadBetweenTwoAnswers()
        {
            var trail = new PlayerTrail();
            trail.Add(10, new LivePlayer { Fighter = 3, MeX = 0, MeY = 1, MeZ = 0, Facing = Math.PI - 0.1, FoeX = double.NaN, IntentX = double.NaN });
            trail.Add(14, new LivePlayer { Fighter = 3, MeX = 4, MeY = 1, MeZ = -2, Facing = -Math.PI + 0.1, FoeX = double.NaN, IntentX = double.NaN });
            LivePlayer mid = trail.At(12);
            Assert.That(mid.MeX, Is.EqualTo(2).Within(1e-9));
            Assert.That(mid.MeZ, Is.EqualTo(-1).Within(1e-9));
            Assert.That(Math.Abs(Math.IEEERemainder(mid.Facing - Math.PI, 2 * Math.PI)), Is.LessThan(1e-9), "turned the short way round, through pi");
            Assert.That(trail.At(20).MeX, Is.EqualTo(4), "past the newest: the newest");
            Assert.That(trail.At(0).MeX, Is.EqualTo(0), "before the oldest: the oldest");
            trail.Add(30, new LivePlayer { Fighter = 5, MeX = 9, FoeX = double.NaN, IntentX = double.NaN });
            Assert.That(trail.At(20).Fighter, Is.EqualTo(5), "another man played: not blended with the one before");
        }
    }
}
