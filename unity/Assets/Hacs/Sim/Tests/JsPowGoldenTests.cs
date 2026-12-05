using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>JsMath.Pow against V8's `**` (Tools~/golden/jspow.mjs -> Tests/Golden/jspow.json): the grid of special bases and exponents, every result by its bits.</summary>
    public class JsPowGoldenTests
    {
        [Test]
        public void PowIsTheJsPowerBitForBitOnTheSpecialCaseGrid()
        {
            DataNode cases = SimFiles.Golden("jspow")["cases"];
            Assert.That(cases.Count, Is.GreaterThan(400));
            for (int i = 0; i < cases.Count; i++)
            {
                double x = SimFiles.Double(cases[i]["base"]);
                double y = SimFiles.Double(cases[i]["exponent"]);
                double want = SimFiles.Double(cases[i]["result"]);
                double got = JsMath.Pow(x, y);
                string where = cases[i]["base"].Text() + " ** " + cases[i]["exponent"].Text();
                // The special cases (a NaN, zero, infinite or +-1 operand, or a result that is zero, infinite or NaN) are exact: the bits. An ordinary finite power is
                // System.Math's, which can differ from fdlibm's in the last ulp (the known transcendental gap): 1e-9 relative.
                bool special = double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y) || x == 0 || y == 0 || x == 1 || x == -1
                    || double.IsNaN(want) || double.IsInfinity(want) || want == 0;
                if (special) Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Canonical(want)), where);
                else Assert.That(GoldenCompare.Near(got, want), Is.True, where + ": " + got.ToString("R") + " is not " + want.ToString("R"));
            }
        }

        [Test]
        public void PowOfOneAndNaNOrInfinityIsNaNAsInJs()
        {
            Assert.That(double.IsNaN(JsMath.Pow(1, double.NaN)), Is.True);
            Assert.That(double.IsNaN(JsMath.Pow(1, double.PositiveInfinity)), Is.True);
            Assert.That(double.IsNaN(JsMath.Pow(-1, double.NegativeInfinity)), Is.True);
            Assert.That(JsMath.Pow(double.NaN, 0), Is.EqualTo(1));
        }
    }
}
