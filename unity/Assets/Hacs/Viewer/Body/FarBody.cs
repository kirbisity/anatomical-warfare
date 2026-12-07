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

        /// <summary>Simplify <paramref name="skin"/>, every vertex coloured <paramref name="colour"/> (rgb 0..1, float32 as the JS's Float32Array).</summary>
        public static FarMesh Build(LoftMesh skin, float[] colour) =>
            Build(skin.Vertices, skin.Positions, skin.Normals, skin.SkinIndex, skin.SkinWeight, skin.Indices, colour, null, null);

        /// <summary>
        /// Slice P1e, the far body of a man in his kit: simplifyTemplate on the dressed body (the lofted armour's final arrays, <paramref name="colours"/> its paint, a
        /// vertex's three), as the page makes a dressed template's far body from its near one. A vertex that is not skin (<paramref name="skin"/> false) merges
        /// only with those facing its way (CROWD_VIEW.farFacings 6: the axis its normal is nearest), so a coat's two sides stay two.
        /// The page's baked template is another mesh than the lofted armour (its helmet and hair `variant`, its steel drawn apart), so this is the page's rule on
        /// this port's mesh, not its far body vertex for vertex.
        /// </summary>
        public static FarMesh Build(FitFinal kit, float[] colours, bool[] skin) =>
            Build(kit.Vertices, kit.Positions, kit.Normals, kit.SkinIndex, kit.SkinWeight, kit.Indices, null, colours, skin);

        /// <summary>
        /// crowdview.js clusterColors (:171): a far body's colours for another colouring of its shape (<paramref name="colours"/>, the near body's, vertex by
        /// vertex): each far vertex the mean of the near ones merged into it.
        /// </summary>
        public static float[] ClusterColors(FarMesh far, float[] colours)
        {
            var members = new int[far.Vertices];
            foreach (int cluster in far.ClusterOf) members[cluster]++;
            var into = new float[far.Vertices * 3];
            for (int vertex = 0; vertex < far.ClusterOf.Length; vertex++)
            {
                int cluster = far.ClusterOf[vertex];
                for (int axis = 0; axis < 3; axis++) into[cluster * 3 + axis] = (float)(into[cluster * 3 + axis] + (double)colours[vertex * 3 + axis] / members[cluster]);
            }
            return into;
        }

        /// <summary><paramref name="colour"/>: one colour for every vertex (a bare skin), or <paramref name="colours"/>, a vertex's own; <paramref name="skin"/>: null, all skin.</summary>
        private static FarMesh Build(int count, float[] position, float[] normal, int[] skinIndex, float[] skinWeight, int[] indices, float[] colour, float[] colours, bool[] skin)
        {
            double cell = FarCell, colorStep = FarColorStep;
            var clusterOf = new int[count];
            var keys = new Dictionary<long, int>();
            var first = new List<int>();
            var members = new List<int>();
            long colorLevels = (long)Math.Ceiling(1 / colorStep);
            for (int vertex = 0; vertex < count; vertex++)
            {
                // (crowdview.js :613: `facings < 6 || template.vertexSegment[vertex] ? 0 : ...`: skin merges at any facing)
                long facing = 0;
                if (skin != null && !skin[vertex])
                {
                    float nx = normal[vertex * 3], ny = normal[vertex * 3 + 1], nz = normal[vertex * 3 + 2];
                    float ax = Math.Abs(nx), ay = Math.Abs(ny), az = Math.Abs(nz);
                    facing = ax >= ay && ax >= az ? (nx > 0 ? 0 : 1) : ay >= az ? (ny > 0 ? 2 : 3) : nz > 0 ? 4 : 5;
                }
                // One number for the cell, strongest bone, colour class and facing (and the variant, 0: no helmet on a bare skin).
                long key = 0;
                double size = skinIndex[vertex * 4] == Rig.Head ? cell * FarHeadCell : cell;
                for (int axis = 0; axis < 3; axis++) key = key * 256 + (long)Math.Min(255, Math.Max(0, Math.Floor(position[vertex * 3 + axis] / size) + 128));
                key = key * 32 + skinIndex[vertex * 4];
                for (int axis = 0; axis < 3; axis++) key = key * colorLevels + (long)Math.Min(colorLevels - 1, Math.Floor((colours != null ? colours[vertex * 3 + axis] : colour[axis]) / colorStep));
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
                    outColors[cluster * 3 + axis] = (float)(outColors[cluster * 3 + axis] + (colours != null ? colours[vertex * 3 + axis] : colour[axis]) / merged);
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
