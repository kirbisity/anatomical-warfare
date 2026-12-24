// Allocation lane (Unity's own): V3's arithmetic for a function that is asked both by a caller with a pool to put the answer in and by one that keeps it.
// With a pool the answer is a slot of it (V3Pool); with none, a new array, as V3 gives. The numbers are the same either way.
namespace Hacs.Sim
{
    internal static class V3In
    {
        public static double[] Of(V3Pool v, double x, double y, double z) => v != null ? v.Of(x, y, z) : new[] { x, y, z };
        public static double[] Point(V3Pool v, double[] array, int index) => Of(v, array[index * 3], array[index * 3 + 1], array[index * 3 + 2]);
        public static double[] Add(V3Pool v, double[] a, double[] b) => v != null ? v.Add(a, b) : V3.Add(a, b);
        public static double[] Sub(V3Pool v, double[] a, double[] b) => v != null ? v.Sub(a, b) : V3.Sub(a, b);
        public static double[] Scale(V3Pool v, double[] a, double s) => v != null ? v.Scale(a, s) : V3.Scale(a, s);
        public static double[] Cross(V3Pool v, double[] a, double[] b) => v != null ? v.Cross(a, b) : V3.Cross(a, b);
        public static double[] Normalize(V3Pool v, double[] a) => v != null ? v.Normalize(a) : V3.Normalize(a);
        public static double[] Lerp(V3Pool v, double[] a, double[] b, double t) => v != null ? v.Lerp(a, b, t) : V3.Lerp(a, b, t);
    }
}
