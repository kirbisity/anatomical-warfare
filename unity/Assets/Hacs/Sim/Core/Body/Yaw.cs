// src/pose.js:131-159 (slice C6a): a fighter's yaw, its cosine and sine, and the turn of a vector about the vertical. The source keeps the last
// angle's cosine and sine in module variables (lastYaw/Cos/Sin, :131-139); they are always cos and sin of the last angle (the cache starts at
// 0, 1, 0, which they are; NaN is kept by Object.is and its sine and cosine are NaN), so computing them each time gives the same numbers and
// leaves no module state (ENGINE-DESIGN 1.3).
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static class Yaw
    {
        /// <summary>yawCos: cos(angle), as Rotate takes it.</summary>
        public static double Cos(double angle) => JsMath.Cos(angle);

        /// <summary>yawSin: sin(angle), as Rotate takes it.</summary>
        public static double Sin(double angle) => JsMath.Sin(angle);

        /// <summary>yawRotate: a vector turned about the vertical axis; a positive angle brings the left side (+z) forward (+x). A new array.</summary>
        public static double[] Rotate(double[] point, double angle)
        {
            double cos = JsMath.Cos(angle);
            double sin = JsMath.Sin(angle);
            return new[] { point[0] * cos + point[2] * sin, point[1], -point[0] * sin + point[2] * cos };
        }
    }
}
