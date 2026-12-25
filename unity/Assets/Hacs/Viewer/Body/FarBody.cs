using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A crowd man's far body: src/crowdview.js simplifyTemplate (:598-708) on his crowd skin. Vertices in the same cell (CROWD_VIEW.farCell,
    /// 10 cm; a head's 0.6 of it), with the same strongest bone and colour class, become one (position, colour and weights averaged, the
    /// normals summed and made unit); triangles that fall in on themselves or repeat are dropped. Bare skin merges at any facing (its
    /// render.js vertexSegment is never null), so the facing term is 0 throughout. The bones are the skin's: the same skeleton poses both.
    /// </summary>
    public static class FarBody
    {
        // crowdview.js CROWD_VIEW
        public const double FarCell = 0.1, FarColorStep = 0.12, FarHeadCell = 0.6;
        /// <summary>A dressed man's cell: at 10 cm a sash, a jacket's hem and the robe under them met in teeth as long, black rags at every waist twelve metres off.</summary>
        public static readonly double DressedCell = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFarAsBefore") >= 0 ? FarCell : 0.06;   // (a timing's switch)

        /// <summary>Simplify <paramref name="skin"/>, every vertex coloured <paramref name="colour"/> (rgb 0..1, float32 as the JS's Float32Array).</summary>
        public static FarMesh Build(LoftMesh skin, float[] colour) =>
            Simplify(skin.Vertices, skin.Positions, skin.Normals, skin.Indices, skin.SkinIndex, skin.SkinWeight, colour, 0, FarCell);

        /// <summary>
        /// (mac/crowdlooks) A dressed crowd body simplified the same way, each vertex its own colour (<paramref name="colours"/>: rgb a vertex), so the
        /// colour classes keep his clothes apart from his skin: the far body of a crowd man in his clothes.
        /// </summary>
        public static FarMesh BuildPainted(int count, float[] position, float[] normal, int[] indices, int[] skinIndex, float[] skinWeight, float[] colours) =>
            Simplify(count, position, normal, indices, skinIndex, skinWeight, colours, 3, DressedCell);

        /// <summary>The simplification; vertex v's colour is <paramref name="colours"/>[v * <paramref name="stride"/> + axis] (stride 0: one colour for all).</summary>
        private static FarMesh Simplify(int count, float[] position, float[] normal, int[] indices, int[] skinIndex, float[] skinWeight, float[] colours, int stride, double cell)
        {
            double colorStep = FarColorStep;
            var clusterOf = new int[count];
            var keys = new Dictionary<long, int>();
            var first = new List<int>();
            var members = new List<int>();
            long colorLevels = (long)Math.Ceiling(1 / colorStep);
            for (int vertex = 0; vertex < count; vertex++)
            {
                const long facing = 0;
                // One number for the cell, strongest bone, colour class and facing (and the variant, 0: no helmet on a bare skin).
                long key = 0;
                double size = skinIndex[vertex * 4] == Rig.Head ? cell * FarHeadCell : cell;
                for (int axis = 0; axis < 3; axis++) key = key * 256 + (long)Math.Min(255, Math.Max(0, Math.Floor(position[vertex * 3 + axis] / size) + 128));
                key = key * 32 + skinIndex[vertex * 4];
                for (int axis = 0; axis < 3; axis++) key = key * colorLevels + (long)Math.Min(colorLevels - 1, Math.Floor(colours[vertex * stride + axis] / colorStep));
                key = key * 8 + facing;
                key = key * 3 + 0;
                if (!keys.TryGetValue(key, out int cluster))
                {
                    cluster = first.Count;
                    keys.Add(key, cluster);
                    first.Add(vertex);
                    members.Add(0);
                }
                clusterOf[vertex] = cluster;
                members[cluster] += 1;
            }
            int total = first.Count;
            var outPosition = new float[total * 3];
            var outNormal = new float[total * 3];
            var outIndex = new int[total * 4];
            var outWeight = new float[total * 4];
            var outColors = new float[total * 3];
            for (int cluster = 0; cluster < total; cluster++)
                for (int slot = 0; slot < 4; slot++) outIndex[cluster * 4 + slot] = skinIndex[first[cluster] * 4 + slot];
            for (int vertex = 0; vertex < count; vertex++)
            {
                int cluster = clusterOf[vertex];
                double merged = members[cluster];
                for (int axis = 0; axis < 3; axis++)
                {
                    outPosition[cluster * 3 + axis] = (float)(outPosition[cluster * 3 + axis] + position[vertex * 3 + axis] / merged);
                    outNormal[cluster * 3 + axis] = (float)(outNormal[cluster * 3 + axis] + (double)normal[vertex * 3 + axis]);
                    outColors[cluster * 3 + axis] = (float)(outColors[cluster * 3 + axis] + colours[vertex * stride + axis] / merged);
                }
                // His weights go to the bones the cluster keeps (those of its first vertex).
                for (int slot = 0; slot < 4; slot++)
                {
                    float weight = skinWeight[vertex * 4 + slot];
                    if (weight <= 0) continue;
                    for (int kept = 0; kept < 4; kept++)
                    {
                        if (outIndex[cluster * 4 + kept] == skinIndex[vertex * 4 + slot])
                        {
                            outWeight[cluster * 4 + kept] = (float)(outWeight[cluster * 4 + kept] + (double)weight);
                            break;
                        }
                    }
                }
            }
            for (int cluster = 0; cluster < total; cluster++)
            {
                double length = JsMath.Hypot(outNormal[cluster * 3], outNormal[cluster * 3 + 1], outNormal[cluster * 3 + 2]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                double sum = 0;
                for (int slot = 0; slot < 4; slot++) sum += outWeight[cluster * 4 + slot];
                for (int axis = 0; axis < 3; axis++) outNormal[cluster * 3 + axis] = (float)(outNormal[cluster * 3 + axis] / length);
                for (int slot = 0; slot < 4; slot++) outWeight[cluster * 4 + slot] = sum > 0 ? (float)(outWeight[cluster * 4 + slot] / sum) : slot == 0 ? 1 : 0;
            }
            // the triangles: none fallen in on itself, none twice (the same triangle, whichever corner it starts from)
            var seen = new HashSet<long>();
            var kept3 = new List<int>();
            long baseOf = total + 1;
            for (int corner = 0; corner + 2 < indices.Length; corner += 3)
            {
                int a = clusterOf[indices[corner]], b = clusterOf[indices[corner + 1]], c = clusterOf[indices[corner + 2]];
                if (a == b || b == c || a == c) continue;
                int x, y, z;
                if (a < b && a < c) { x = a; y = b; z = c; }
                else if (b < c) { x = b; y = c; z = a; }
                else { x = c; y = a; z = b; }
                long id = (x * baseOf + y) * baseOf + z;
                if (!seen.Add(id)) continue;
                kept3.Add(a); kept3.Add(b); kept3.Add(c);
            }
            return new FarMesh(total, outPosition, outNormal, kept3.ToArray(), outIndex, outWeight, outColors, clusterOf);
        }
    }

    /// <summary>A far body (<see cref="FarBody.Build"/>), in the JS world's axes.</summary>
    public sealed class FarMesh
    {
        public readonly int Vertices;
        public readonly float[] Positions, Normals, Colors;
        public readonly int[] Indices, SkinIndex;
        public readonly float[] SkinWeight;
        /// <summary>Which far vertex each skin vertex went into.</summary>
        public readonly int[] ClusterOf;

        public int Triangles => Indices.Length / 3;

        public FarMesh(int vertices, float[] positions, float[] normals, int[] indices, int[] skinIndex, float[] skinWeight, float[] colors, int[] clusterOf)
        {
            Vertices = vertices;
            Positions = positions;
            Normals = normals;
            Indices = indices;
            SkinIndex = skinIndex;
            SkinWeight = skinWeight;
            Colors = colors;
            ClusterOf = clusterOf;
        }
    }
}
