using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A horse's hide as the JS view builds it: the user's model as one skinned mesh over fifteen bones (horseview.js buildBaseHorse): positions
    /// (the model's points times the withers, its tail beyond the dock folded into the dock's end), normals (three.js computeVertexNormals), the
    /// coat's colour of each point (baseHorseColours), texture coordinates, two bones a point, and the bones' inverses (the leg pieces
    /// stretched to the game's lengths). The rig numbers the pose needs (horsemesh.js buildHorseModel `rig` with the model's fit) are here too.
    /// Bones: 0 the frame (trunk), 1 the neck, 2 the head, then for each leg (lFore rFore lHind rHind) its upper leg, cannon and pastern.
    /// </summary>
    public sealed class HorseModel
    {
        public const int BoneCount = 15;
        public static readonly string[] LegKeys = { "lFore", "rFore", "lHind", "rHind" };

        // horsemesh.js LEG: the lengths of a leg's pieces in withers
        public const double UpperLength = 0.33, CannonLength = 0.26, PasternLength = 0.115, HoofLength = 0.045;

        public double Withers;
        public HorseCoat Coat;
        /// <summary>rig.neckPivot (the fit's, times the withers), and rig.poll (from the neck pivot to the poll, times the withers).</summary>
        public double[] NeckPivot, Poll;
        /// <summary>rig.lengths: upper, cannon, pastern, hoof in metres.</summary>
        public double Upper, Cannon, Pastern, Hoof;
        /// <summary>Each leg's root as modelled, times the withers (base.roots).</summary>
        public double[][] Roots;

        public int Vertices;
        public float[] Positions, Normals, Colours, Uvs;
        public int[] Triangles, SkinIndex;
        public float[] SkinWeight;
        /// <summary>The bones' inverses, 15 matrices of 16 doubles (three.js column-major).</summary>
        public double[] Inverses;

        /// <summary>horsemesh.js hmScale3 of a double[3].</summary>
        private static double[] Scale3(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };

        /// <summary>The model for a horse of <paramref name="withers"/> m in the coat <paramref name="coatRgb"/> (24 bits) and <paramref name="seed"/>.</summary>
        public static HorseModel Build(double withers, int coatRgb, int seed)
        {
            double W = withers;
            HorseBaseMesh mesh = HorseBase.Mesh();
            HorseFit fit = HorseBase.Fit();
            var model = new HorseModel { Withers = W, Coat = HorseCoats.Coat(coatRgb, seed) };
            // rig (horsemesh.js:1038): the fit's neck pivot and poll, the pieces' lengths
            model.NeckPivot = Scale3(fit.NeckPivot, W);
            model.Poll = Scale3(new[] { fit.Poll[0] - fit.NeckPivot[0], fit.Poll[1] - fit.NeckPivot[1], fit.Poll[2] - fit.NeckPivot[2] }, W);
            model.Upper = UpperLength * W;
            model.Cannon = CannonLength * W;
            model.Pastern = PasternLength * W;
            model.Hoof = HoofLength * W;

            int count = mesh.Count;
            model.Vertices = count;
            var positions = new float[count * 3];
            double[] tip = HorseBaseData.DockEnd;
            for (int vertex = 0; vertex < count; vertex++)
            {
                double fold = mesh.Tail[vertex];
                for (int axis = 0; axis < 3; axis++) positions[vertex * 3 + axis] = (float)((mesh.Points[vertex * 3 + axis] * (1 - fold) + tip[axis] * fold) * W);
            }
            model.Positions = positions;
            model.Uvs = mesh.Uvs;
            model.Triangles = mesh.Triangles;
            model.SkinIndex = new int[count * 4];
            model.SkinWeight = new float[count * 4];
            for (int vertex = 0; vertex < count; vertex++)
            {
                double first = mesh.Weights[vertex * 3 + 2] / 255.0;
                model.SkinIndex[vertex * 4] = mesh.Weights[vertex * 3];
                model.SkinIndex[vertex * 4 + 1] = mesh.Weights[vertex * 3 + 1];
                model.SkinWeight[vertex * 4] = (float)first;
                model.SkinWeight[vertex * 4 + 1] = (float)(1 - first);
            }
            model.Colours = Paint(mesh, fit, model.Coat);
            model.Normals = VertexNormals(positions, model.Triangles, count);
            model.Roots = new double[4][];
            for (int leg = 0; leg < 4; leg++) model.Roots[leg] = Scale3(HorseBaseData.Legs[leg][0], W);
            model.Inverses = BindInverses(model);
            return model;
        }

        /// <summary>
        /// three.js r128 BufferGeometry.computeVertexNormals on an indexed geometry: each triangle's (pC - pB) x (pA - pB) added into its three
        /// corners' float32 normals in order, then each normalised (divideScalar: times 1 / length).
        /// </summary>
        public static float[] VertexNormals(float[] positions, int[] indices, int count)
        {
            var normals = new float[count * 3];
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                double cbx = (double)positions[c * 3] - positions[b * 3], cby = (double)positions[c * 3 + 1] - positions[b * 3 + 1], cbz = (double)positions[c * 3 + 2] - positions[b * 3 + 2];
                double abx = (double)positions[a * 3] - positions[b * 3], aby = (double)positions[a * 3 + 1] - positions[b * 3 + 1], abz = (double)positions[a * 3 + 2] - positions[b * 3 + 2];
                double x = cby * abz - cbz * aby, y = cbz * abx - cbx * abz, z = cbx * aby - cby * abx;
                for (int k = 0; k < 3; k++)
                {
                    int v = (k == 0 ? a : k == 1 ? b : c) * 3;
                    normals[v] = (float)(normals[v] + x);
                    normals[v + 1] = (float)(normals[v + 1] + y);
                    normals[v + 2] = (float)(normals[v + 2] + z);
                }
            }
            for (int v = 0; v < count; v++)
            {
                double x = normals[v * 3], y = normals[v * 3 + 1], z = normals[v * 3 + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                double inverse = 1 / length;
                normals[v * 3] = (float)(x * inverse);
                normals[v * 3 + 1] = (float)(y * inverse);
                normals[v * 3 + 2] = (float)(z * inverse);
            }
            return normals;
        }

        private static double Smooth(double t)
        {
            double c = Math.Max(0, Math.Min(1, t));
            return c * c * (3 - 2 * c);
        }

        private static double[] Mix(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };

        /// <summary>horseview.js baseHorseColours: each point's own colour of the coat.</summary>
        private static float[] Paint(HorseBaseMesh mesh, HorseFit fit, HorseCoat coat)
        {
            int count = mesh.Count;
            var colours = new float[count * 3];
            double[] white = { 0.93, 0.91, 0.86 }, horn = { 0.72, 0.66, 0.58 };
            double headX = fit.Muzzle[0] - fit.Poll[0], headY = fit.Muzzle[1] - fit.Poll[1];
            double headSquared = headX * headX + headY * headY;
            if (headSquared == 0) headSquared = 1;
            string[] parts = HorseBaseData.Parts;
            for (int v = 0; v < count; v++)
            {
                double x = mesh.Points[v * 3], y = mesh.Points[v * 3 + 1];
                string part = parts[mesh.Weights[v * 3]];
                double[] colour = coat.Body;
                if (part == "body" && mesh.Dock[v] != 0) colour = coat.Mane;
                else if (part == "body")
                {
                    double top = fit.BodyY(x, Math.PI / 2), bottom = fit.BodyY(x, -Math.PI / 2);
                    double down = ((top + bottom) / 2 - y) / ((top - bottom) / 2);
                    colour = Mix(colour, coat.Belly, Smooth(down * 1.4 - 0.3));
                }
                else if (part == "head")
                {
                    double along = ((x - fit.Poll[0]) * headX + (y - fit.Poll[1]) * headY) / headSquared;
                    if (coat.Type == "bay" || coat.Type == "dun") colour = Mix(colour, coat.Points, Smooth((along - 0.33) / 0.54) * 0.4);
                    colour = Mix(colour, coat.Muzzle, Smooth((along - 0.77) / 0.14));
                }
                else if (part != "neck")
                {
                    int leg = Array.IndexOf(LegKeys, part.Substring(0, part.IndexOf('.')));
                    double root = HorseBaseData.Legs[leg][0][1];
                    double global = Math.Max(0, Math.Min(1, (root - y) / root));
                    int sock = coat.Socks[leg];
                    if (coat.Type != "chestnut") colour = Mix(colour, coat.Points, Smooth((global - 0.3) / 0.2) * (coat.Type == "grey" ? 0.5 : 1));
                    if (sock != 0 && global > (sock == 3 ? 0.58 : 0.82)) colour = white;
                    if (global > 0.94) colour = sock != 0 ? horn : coat.Hoof;
                }
                colours[v * 3] = (float)colour[0];
                colours[v * 3 + 1] = (float)colour[1];
                colours[v * 3 + 2] = (float)colour[2];
            }
            return colours;
        }

        /// <summary>buildBaseHorse's bind: the frame, the neck at the model's neck root, the head at its poll, each leg piece along the model's bone, stretched to the game's length.</summary>
        private static double[] BindInverses(HorseModel model)
        {
            double W = model.Withers;
            var inverses = new double[BoneCount * 16];
            var m = new double[16];
            var s = new double[16];
            var f = new double[16];
            Three.Identity(inverses, 0);
            Three.Translation(m, model.NeckPivot[0], model.NeckPivot[1], model.NeckPivot[2]);
            Skinning.Invert(m, 0, inverses, 16);
            Three.Translation(m, model.NeckPivot[0] + model.Poll[0], model.NeckPivot[1] + model.Poll[1], model.NeckPivot[2] + model.Poll[2]);
            Skinning.Invert(m, 0, inverses, 32);
            double[] forward = { 1, 0, 0 };
            double[] lengths = { model.Upper, model.Cannon, model.Pastern + model.Hoof };
            int bone = 3;
            for (int leg = 0; leg < 4; leg++)
            {
                double[][] j = HorseBaseData.Legs[leg];
                // pieces: root to knee, knee to fetlock, fetlock to hoof
                for (int piece = 0; piece < 3; piece++)
                {
                    double[] from = Scale3(j[piece], W), to = Scale3(j[piece + 1], W);
                    Three.BaseFrame(from, to, forward, f);
                    double dx = to[0] - from[0], dy = to[1] - from[1], dz = to[2] - from[2];
                    double modelled = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (modelled == 0) modelled = 1e-6;
                    Skinning.Invert(f, 0, m, 0);
                    Three.Scale(s, 1, lengths[piece] / modelled, 1);
                    Skinning.Multiply(s, 0, m, 0, inverses, bone * 16);
                    bone++;
                }
            }
            return inverses;
        }
    }
}
