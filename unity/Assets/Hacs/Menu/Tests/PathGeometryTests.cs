using System;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public class PathGeometryTests
    {
        private static PathCommand[] Draw(string d) => PathGeometry.ToDrawable(SvgPath.Parse(d)).ToArray();

        private static PathCommand Last(PathCommand[] cmds) => cmds[cmds.Length - 1];

        // The cubic's point at t, starting from (x0, y0).
        private static double[] At(double x0, double y0, float[] c, double t)
        {
            double u = 1 - t;
            return new[]
            {
                u * u * u * x0 + 3 * u * u * t * c[0] + 3 * u * t * t * c[2] + t * t * t * c[4],
                u * u * u * y0 + 3 * u * u * t * c[1] + 3 * u * t * t * c[3] + t * t * t * c[5],
            };
        }

        [Test]
        public void NonArcsPassThrough()
        {
            var cmds = Draw("M1 2L3 4C1 2 3 4 5 6Q1 2 3 4Z");
            Assert.That(string.Concat(cmds.Select(c => c.Op)), Is.EqualTo("MLCQZ"));
        }

        [Test]
        public void QuarterCircleIsOneCubicWithExactEndpointsAndMidpointOnTheCircle()
        {
            var cmds = Draw("M10 0A10 10 0 0 1 0 10");
            Assert.That(cmds.Length, Is.EqualTo(2));
            Assert.That(cmds[1].Op, Is.EqualTo('C'));
            Assert.That(cmds[1].Args[4], Is.EqualTo(0f));
            Assert.That(cmds[1].Args[5], Is.EqualTo(10f));
            double[] mid = At(10, 0, cmds[1].Args, 0.5);
            Assert.That(mid[0], Is.EqualTo(Math.Sqrt(0.5) * 10).Within(1e-3));
            Assert.That(mid[1], Is.EqualTo(Math.Sqrt(0.5) * 10).Within(1e-3));
        }

        [Test]
        public void SweepFlagPicksTheSideOfTheChord()
        {
            var cmds = Draw("M10 0A10 10 0 0 0 0 10");
            double[] mid = At(10, 0, cmds[1].Args, 0.5);
            Assert.That(mid[0], Is.EqualTo(10 - Math.Sqrt(0.5) * 10).Within(1e-3), "centre (10,10): the arc bulges toward the origin");
            Assert.That(mid[1], Is.EqualTo(10 - Math.Sqrt(0.5) * 10).Within(1e-3));
        }

        [Test]
        public void FullCircleAsTwoArcsIsFourCubicsAllOnTheCircle()
        {
            var cmds = Draw("M19 32A13 13 0 1 0 45 32A13 13 0 1 0 19 32Z");
            Assert.That(cmds.Count(c => c.Op == 'C'), Is.EqualTo(4));
            Assert.That(cmds.Any(c => c.Op == 'A'), Is.False);
            double x = 19, y = 32;
            foreach (var c in cmds.Where(c => c.Op == 'C'))
            {
                for (int i = 1; i <= 4; i++)
                {
                    double[] p = At(x, y, c.Args, i / 4.0);
                    Assert.That(Math.Sqrt((p[0] - 32) * (p[0] - 32) + (p[1] - 32) * (p[1] - 32)), Is.EqualTo(13).Within(0.01));
                }
                x = c.Args[4];
                y = c.Args[5];
            }
            Assert.That(x, Is.EqualTo(19f));
            Assert.That(y, Is.EqualTo(32f));
        }

        [Test]
        public void LargeArcOverNinetyDegreesSplits()
        {
            var cmds = Draw("M10 0A10 10 0 1 1 0 -10"); // 270 degrees
            Assert.That(cmds.Count(c => c.Op == 'C'), Is.EqualTo(3));
            Assert.That(Last(cmds).Args[4], Is.EqualTo(0f));
            Assert.That(Last(cmds).Args[5], Is.EqualTo(-10f));
        }

        [Test]
        public void ZeroRadiusIsALine()
        {
            var cmds = Draw("M0 0A0 5 0 0 1 7 8");
            Assert.That(string.Concat(cmds.Select(c => c.Op)), Is.EqualTo("ML"));
            Assert.That(cmds[1].Args, Is.EqualTo(new[] { 7f, 8f }));
        }

        [Test]
        public void RadiiTooSmallScaleUpToAHalfCircle()
        {
            var cmds = Draw("M0 0A1 1 0 0 1 10 0"); // needs r=5: a half circle, centre (5,0)
            Assert.That(cmds.Count(c => c.Op == 'C'), Is.EqualTo(2));
            double[] p = At(0, 0, cmds[1].Args, 0.5);
            Assert.That(Math.Sqrt((p[0] - 5) * (p[0] - 5) + p[1] * p[1]), Is.EqualTo(5).Within(1e-3));
            Assert.That(Last(cmds).Args[4], Is.EqualTo(10f));
            Assert.That(Last(cmds).Args[5], Is.EqualTo(0f));
        }

        [Test]
        public void RotatedEllipseEndsWhereItShould()
        {
            var cmds = Draw("M0 0A10 5 30 0 1 8 6");
            Assert.That(Last(cmds).Args[4], Is.EqualTo(8f));
            Assert.That(Last(cmds).Args[5], Is.EqualTo(6f));
        }

        [Test]
        public void EveryIconDrawsWithoutArcs()
        {
            var set = IconSet.FromJson(TestData.Read("icons.json"));
            Assert.That(set.Names.Count(), Is.GreaterThan(50));
            foreach (string name in set.Names)
            {
                var cmds = set.Commands(name);
                Assert.That(cmds.Count, Is.GreaterThan(0), name);
                Assert.That(cmds.Any(c => c.Op == 'A'), Is.False, name);
                Assert.That(cmds[0].Op, Is.EqualTo('M'), name);
            }
        }

        [Test]
        public void StrokeWidthsAreOwnOrDefault()
        {
            var set = IconSet.FromJson(TestData.Read("icons.json"));
            Assert.That(set.StrokeWidth("line"), Is.EqualTo(2.6f));
            Assert.That(set.StrokeWidth("trophy"), Is.EqualTo(1.5f));
            Assert.That(set.Has("nope"), Is.False);
            Assert.That(set.Commands("nope"), Is.Null);
        }

        [Test]
        public void StyleIsTheIconsSharedSvgAttributes()
        {
            var style = IconSet.FromJson(TestData.Read("icons.json")).Style;
            Assert.That(style.ViewBox, Is.EqualTo(24f));
            Assert.That(style.Fill, Is.EqualTo("none"));
            Assert.That(style.Stroke, Is.EqualTo("currentColor"));
            Assert.That(style.StrokeWidth, Is.EqualTo(1.5f));
            Assert.That(style.LineCap, Is.EqualTo("round"));
            Assert.That(style.LineJoin, Is.EqualTo("round"));
            Assert.That(IconSet.FromJson(TestData.Read("icons.json")).Emblem.LineCap, Is.EqualTo("round"));
        }

        [Test]
        public void EmblemLoads()
        {
            var e = IconSet.FromJson(TestData.Read("icons.json")).Emblem;
            Assert.That(e.ViewBox, Is.EqualTo(64f));
            Assert.That(e.Stroke, Is.EqualTo("#d8b25e"));
            Assert.That(e.StrokeWidth, Is.EqualTo(2f));
            Assert.That(e.Shapes.Count, Is.EqualTo(6));
            Assert.That(e.Shapes[1].StrokeWidth, Is.EqualTo(1f));
            Assert.That(e.Shapes[1].Opacity, Is.EqualTo(0.7f));
            Assert.That(e.Shapes[0].StrokeWidth, Is.Null);
            Assert.That(e.Shapes.SelectMany(s => s.Commands).Any(c => c.Op == 'A'), Is.False);
        }
    }
}
