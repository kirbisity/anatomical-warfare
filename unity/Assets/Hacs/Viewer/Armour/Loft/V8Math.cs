using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// Math.sin, Math.cos, Math.atan and Math.atan2 as V8 computes them (fdlibm's, bit for bit), for the fit and the finish: the simulation's
    /// V8Ieee754 (slice M1; the viewer depends on the sim, not the other way round). .NET's own differ from them in the last bit now and then, and
    /// the fit decides on thresholds (which cell of angle a point lies in, which side of a ring it lies) where a last bit flips a whole point's
    /// place by centimetres: with these the fit is bit-exact, with Math.Sin and the rest eight points of a man were off by up to 2 mm. Checked
    /// against Node's Math by Tests/Golden/v8math.json (unity/Tools~/golden/v8math.mjs) and the sim's Tests/Golden/v8ieee.json.
    /// </summary>
    public static class V8Math
    {
        public static double Sin(double x) => V8Ieee754.Sin(x);

        public static double Cos(double x) => V8Ieee754.Cos(x);

        public static double Atan(double x) => V8Ieee754.Atan(x);

        public static double Atan2(double y, double x) => V8Ieee754.Atan2(y, x);
    }
}
