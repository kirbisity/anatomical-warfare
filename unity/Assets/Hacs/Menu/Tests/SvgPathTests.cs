using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    public class SvgPathTests
    {
        private static string Show(string d) =>
            string.Join(" ", SvgPath.Parse(d).Select(c => c.Op + (c.Args.Length == 0 ? "" : "(" + string.Join(",", c.Args.Select(a => a.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))) + ")")));

        [Test]
        public void MoveAndLineAbsolute() => Assert.That(Show("M1 2L3 4"), Is.EqualTo("M(1,2) L(3,4)"));

        [Test]
        public void MoveAndLineRelative() => Assert.That(Show("m1 2l3 4"), Is.EqualTo("M(1,2) L(4,6)"));

        [Test]
        public void HorizontalAndVerticalBecomeLines()
        {
            Assert.That(Show("M1 2H5V9"), Is.EqualTo("M(1,2) L(5,2) L(5,9)"));
            Assert.That(Show("M1 2h5v7"), Is.EqualTo("M(1,2) L(6,2) L(6,9)"));
        }

        [Test]
        public void CubicAbsoluteAndRelative()
        {
            Assert.That(Show("M0 0C1 2 3 4 5 6"), Is.EqualTo("M(0,0) C(1,2,3,4,5,6)"));
            Assert.That(Show("M10 10c1 2 3 4 5 6"), Is.EqualTo("M(10,10) C(11,12,13,14,15,16)"));
        }

        [Test]
        public void SmoothCubicReflectsThePreviousControlPoint()
        {
            // After C ... 2 2 4 4 the control point (2,2) reflects through the end (4,4) to (6,6).
            Assert.That(Show("M0 0C1 1 2 2 4 4S6 6 8 8"), Is.EqualTo("M(0,0) C(1,1,2,2,4,4) C(6,6,6,6,8,8)"));
            Assert.That(Show("M0 0s6 6 8 8"), Is.EqualTo("M(0,0) C(0,0,6,6,8,8)"), "no previous cubic: the control point is the current point");
            Assert.That(Show("M0 0C1 1 2 2 4 4s2 2 4 4"), Is.EqualTo("M(0,0) C(1,1,2,2,4,4) C(6,6,6,6,8,8)"));
        }

        [Test]
        public void QuadraticAndSmoothQuadratic()
        {
            Assert.That(Show("M0 0Q1 2 3 4"), Is.EqualTo("M(0,0) Q(1,2,3,4)"));
            Assert.That(Show("M1 1q1 2 3 4"), Is.EqualTo("M(1,1) Q(2,3,4,5)"));
            Assert.That(Show("M0 0Q1 2 3 4T6 8"), Is.EqualTo("M(0,0) Q(1,2,3,4) Q(5,6,6,8)"));
        }

        [Test]
        public void ArcAbsoluteAndRelative()
        {
            Assert.That(Show("M0 0A5 6 30 1 0 7 8"), Is.EqualTo("M(0,0) A(5,6,30,1,0,7,8)"));
            Assert.That(Show("M1 1a5 6 30 0 1 7 8"), Is.EqualTo("M(1,1) A(5,6,30,0,1,8,9)"));
        }

        [Test]
        public void ArcFlagsMayRunTogetherWithTheNextNumber()
        {
            Assert.That(Show("M0 0a2 2 0 011 1"), Is.EqualTo("M(0,0) A(2,2,0,0,1,1,1)"));
            Assert.That(Show("M0 0a2 2 0 1,0-1 1"), Is.EqualTo("M(0,0) A(2,2,0,1,0,-1,1)"));
        }

        [Test]
        public void CloseReturnsToTheSubpathStart()
        {
            Assert.That(Show("M2 3L5 5zl1 1"), Is.EqualTo("M(2,3) L(5,5) Z L(3,4)"));
            Assert.That(Show("M2 3L5 5ZM9 9z"), Is.EqualTo("M(2,3) L(5,5) Z M(9,9) Z"));
        }

        [Test]
        public void ImplicitRepeatsAfterMAreLines()
        {
            Assert.That(Show("M1 2 3 4 5 6"), Is.EqualTo("M(1,2) L(3,4) L(5,6)"));
            Assert.That(Show("m1 2 3 4 5 6"), Is.EqualTo("M(1,2) L(4,6) L(9,12)"));
        }

        [Test]
        public void ImplicitRepeatsOfOtherCommands()
        {
            Assert.That(Show("M0 0L1 1 2 2"), Is.EqualTo("M(0,0) L(1,1) L(2,2)"));
            Assert.That(Show("M0 0h1 2 3"), Is.EqualTo("M(0,0) L(1,0) L(3,0) L(6,0)"));
            Assert.That(Show("M0 0c1 1 2 2 3 3 1 1 2 2 3 3"), Is.EqualTo("M(0,0) C(1,1,2,2,3,3) C(4,4,5,5,6,6)"));
        }

        [Test]
        public void CompactNumbers()
        {
            Assert.That(Show("M1.5.5L-.5-.5"), Is.EqualTo("M(1.5,0.5) L(-0.5,-0.5)"));
            Assert.That(Show("M1e1,2E-1"), Is.EqualTo("M(10,0.2)"));
            Assert.That(Show("M+1 +2"), Is.EqualTo("M(1,2)"));
        }

        [Test]
        public void CommasAndWhitespaceSeparate() => Assert.That(Show(" M 1 , 2\n\tL\r\n3,4 "), Is.EqualTo("M(1,2) L(3,4)"));

        [Test]
        public void EmptyPathHasNoCommands()
        {
            Assert.That(SvgPath.Parse("").Count, Is.EqualTo(0));
            Assert.That(SvgPath.Parse("   ").Count, Is.EqualTo(0));
            Assert.That(SvgPath.Parse(null).Count, Is.EqualTo(0));
        }

        [TestCase("L1 2")]
        [TestCase("M1")]
        [TestCase("M1 2L3")]
        [TestCase("M1 2X3 4")]
        [TestCase("M1 2z3 4")]
        [TestCase("M0 0A1 1 0 2 0 1 1")]
        [TestCase("1 2")]
        public void RejectsMalformedPaths(string d)
        {
            Assert.Throws<FormatException>(() => SvgPath.Parse(d));
        }

        [Test]
        public void EveryRealIconParses()
        {
            // The exported file's lines, read with no JSON reader: icons are `    "name": "d",` between "icons" and its close.
            string text = TestData.Read("icons.json").Replace("\r\n", "\n");
            int from = text.IndexOf("\"icons\": {", StringComparison.Ordinal);
            int to = text.IndexOf("\n  }", from, StringComparison.Ordinal);
            var icons = Regex.Matches(text.Substring(from, to - from), "^    \"([^\"]+)\": \"([^\"]*)\"", RegexOptions.Multiline);
            Assert.That(icons.Count, Is.EqualTo(97));
            foreach (Match icon in icons)
            {
                var commands = SvgPath.Parse(icon.Groups[2].Value);
                Assert.That(commands.Count, Is.GreaterThan(0), icon.Groups[1].Value);
                Assert.That(commands[0].Op, Is.EqualTo('M'), icon.Groups[1].Value);
            }

            var emblem = Regex.Matches(text.Substring(text.IndexOf("\"emblem\"", StringComparison.Ordinal)), "\"d\": \"([^\"]*)\"");
            Assert.That(emblem.Count, Is.GreaterThan(0));
            foreach (Match shape in emblem) Assert.That(SvgPath.Parse(shape.Groups[1].Value).Count, Is.GreaterThan(0));
        }

        [Test]
        public void ARealIconParsesToTheDrawnShape()
        {
            // 'banner': <path d="M6 3v18"/><path d="M6 4.5h12.5l-3 3.5 3 3.5H6"/> exported as one d.
            Assert.That(Show("M6 3v18 M6 4.5h12.5l-3 3.5 3 3.5H6"),
                Is.EqualTo("M(6,3) L(6,21) M(6,4.5) L(18.5,4.5) L(15.5,8) L(18.5,11.5) L(6,11.5)"));
        }
    }
}
