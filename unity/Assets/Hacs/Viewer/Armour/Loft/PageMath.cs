namespace Hacs.Viewer
{
    /// <summary>
    /// The page's trigonometry, one door for the viewer's ports of the page's geometry: Math.sin and Math.cos as the page's Chrome gives them
    /// (correctly rounded, glibc's: the golden tools install the same, unity/Tools~/threelite.mjs installPageMath), Math.atan and Math.atan2 as V8
    /// computes them. Sin and Cos are L3's own code (Env/Plants/RoundedSin.cs: double-double argument reduction and Taylor series); Atan and Atan2
    /// are <see cref="V8Math"/>'s (a port of fdlibm, kept to the lofted armour: adopting fdlibm-derived maths is the user's decision pending,
    /// PARITY.md's bit-exact maths spike, D26). .NET's Math.Sin, Math.Cos and Math.Atan2 are within an ulp and not always these.
    /// </summary>
    public static class PageMath
    {
        public static double Sin(double x) => Hacs.Viewer.Env.Plants.RoundedSin.Sin(x);
        public static double Cos(double x) => Hacs.Viewer.Env.Plants.RoundedSin.Cos(x);
        public static double Atan(double x) => V8Math.Atan(x);
        public static double Atan2(double y, double x) => V8Math.Atan2(y, x);
    }
}
