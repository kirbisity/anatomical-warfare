using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// JsNumber.Parse is the nearest double (ties to even) with -0 kept, as JS Number("...") reads a literal; Unity's Mono double.Parse
    /// rounds some literals one ulp off and reads "-0" as 0. The expected bit patterns are the IEEE 754 doubles of the literals.
    /// </summary>
    public class JsNumberTests
    {
        [TestCase("0", 0x0000000000000000L)]
        [TestCase("-0", unchecked((long)0x8000000000000000UL))]
        [TestCase("-0.0", unchecked((long)0x8000000000000000UL))]
        [TestCase("0.1", 0x3FB999999999999AL)]                   // 0.1 = 0x1.999999999999ap-4
        [TestCase("1", 0x3FF0000000000000L)]
        [TestCase("-1.5e2", unchecked((long)0xC062C00000000000UL))]
        [TestCase("2.2250738585072014e-308", 0x0010000000000000L)]   // the smallest normal double
        [TestCase("5e-324", 0x0000000000000001L)]                 // the smallest subnormal
        [TestCase("1.7976931348623157e308", 0x7FEFFFFFFFFFFFFFL)]  // the largest double
        [TestCase("1e23", 0x44B52D02C7E14AF6L)]                  // 1e23 lies between two doubles: the nearer is 0x1.52d02c7e14af6p+76
        [TestCase("9007199254740993", 0x4340000000000000L)]       // 2^53 + 1: a tie, to even (2^53)
        [TestCase("1e400", 0x7FF0000000000000L)]                 // past the largest: Infinity
        public void ReadsTheNearestDouble(string literal, long bits)
        {
            Assert.That(BitConverter.DoubleToInt64Bits(JsNumber.Parse(literal)), Is.EqualTo(bits));
        }

        [TestCase("")]
        [TestCase("-")]
        [TestCase("1.2.3")]
        [TestCase("1e")]
        [TestCase("abc")]
        public void RejectsWhatIsNotANumber(string literal)
        {
            Assert.Throws<FormatException>(() => JsNumber.Parse(literal));
        }

        [Test]
        public void TheJsonReaderUsesIt()
        {
            // icons.json's stroke width is read as a number: "-0" must come back as -0 (float keeps the sign)
            const string json = "{\"style\":{\"viewBox\":\"0 0 24 24\",\"fill\":\"none\",\"stroke\":\"currentColor\",\"strokeWidth\":-0,\"linecap\":\"round\",\"linejoin\":\"round\"},\"icons\":{}}";
            float width = IconSet.FromJson(json).Style.StrokeWidth;
            Assert.That(width, Is.EqualTo(0f));
            Assert.That(float.IsNegative(width), Is.True);
        }
    }
}
