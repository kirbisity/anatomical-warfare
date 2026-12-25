using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The simulation's things as they are drawn (<see cref="SimSpace"/> says how its space lies in the world): points, frames and the winding of the meshes modelled in its axes (x ahead, y up,
    /// z to the left; triangles counter-clockwise seen from outside in the page's right-handed picture, which is clockwise, Unity's front, when they are drawn as they are).
    /// </summary>
    public static class SimDrawn
    {
        /// <summary>The second and third corner of a triangle of the simulation's axes as Unity takes it: triangle[t + 1] = from[t + B], triangle[t + 2] = from[t + C].</summary>
        public static readonly int B = SimSpace.True ? 1 : 2, C = SimSpace.True ? 2 : 1;

        /// <summary>The sign of what turns, a tangent's handedness or an angle about an axis worked out in the page's axes, in the drawn world: 1; -1 with the old hands.</summary>
        public static float Hand => SimSpace.Side;

        /// <summary>
        /// The cross product of two drawn ways of a man or his things. The formulas that use it were written for the old picture, where every man was his mirror image: here it is what it was
        /// there, seen in the mirror, so what was on his left, ahead of him or outward of a plate still is.
        /// </summary>
        public static Vector3 Cross(Vector3 a, Vector3 b) => Vector3.Cross(b, a) * Hand;

        /// <summary>The drawn z of the simulation's, or back (SimSpace.Z).</summary>
        public static float Z(float z) => SimSpace.Side * z;
        public static double Z(double z) => SimSpace.Side * z;

        public static Vector3 At(double x, double y, double z) => new Vector3((float)x, (float)y, (float)Z(z));
        public static Vector3 At(in D3 p) => At(p.X, p.Y, p.Z);
        /// <summary>A drawn point in the simulation's axes.</summary>
        public static D3 Sim(Vector3 p) => new D3(p.x, p.y, Z(p.z));

        /// <summary>The way a man looks (not a unit), flat, from where his hips (or shoulders) are drawn.</summary>
        public static Vector3 Ahead(Vector3 left, Vector3 right) => Cross(left - right, Vector3.up);

        /// <summary>His left as drawn, a man looking along <paramref name="ahead"/> (flat).</summary>
        public static Vector3 Left(Vector3 ahead) => Cross(Vector3.up, ahead);

        /// <summary>The frame's x, y and z (the simulation's axes; a thing's own points in its own such axes) as a matrix's first three columns, its place left to the caller.</summary>
        public static Matrix4x4 Turn(in D3 x, in D3 y, in D3 z, double scale = 1)
        {
            float side = SimSpace.Side;
            var m = new Matrix4x4();
            m.SetColumn(0, new Vector4((float)(x.X * scale), (float)(x.Y * scale), side * (float)(x.Z * scale), 0));
            m.SetColumn(1, new Vector4((float)(y.X * scale), (float)(y.Y * scale), side * (float)(y.Z * scale), 0));
            m.SetColumn(2, new Vector4(side * (float)(z.X * scale), side * (float)(z.Y * scale), (float)(z.Z * scale), 0));
            return m;
        }
    }
}
