using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Crowd
{
    /// <summary>
    /// A coarser copy of a template by vertex clustering: src/crowdview.js simplifyTemplate (:598). Vertices in the same cell with the same strongest
    /// bone, colour class, facing and head variant become one (position, colour and skin weights averaged, normals summed and made unit), and
    /// triangles that fall in on themselves or repeat are dropped. Its bones are the template's, so the same skeleton poses both. The general form
    /// of Body/FarBody.cs (which is this for bare skin of one colour): per-vertex colours, the six facings (bare skin merges at any facing),
    /// the template's variant and skin marks.
    /// </summary>
    public static class CrowdFar
    {
        public static CrowdFarBody Simplify(CrowdTemplate template, CrowdConfig config = null, double? cellOverride = null)
        {
            config ??= CrowdConfig.Page;
            double cell = cellOverride ?? config.FarCell, colorStep = config.FarColorStep;
            int facings = config.FarFacings;
            float[] position = template.Position, normal = template.Normal, skinWeight = template.SkinWeight, colors = template.Colors;
            ushort[] skinIndex = template.SkinIndex;
            byte[] variant = template.Variant;
            int count = position.Length / 3;
            var clusterOf = new int[count];
            var keys = new Dictionary<long, int>();
            // Per cluster: its first vertex (whose bones it keeps) and the number it merged.
            var first = new List<int>();
            var members = new List<int>();
            long colorLevels = (long)Math.Ceiling(1 / colorStep);
            for (int vertex = 0; vertex < count; vertex++)
            {
                double nx = normal[vertex * 3], ny = normal[vertex * 3 + 1], nz = normal[vertex * 3 + 2];
                double ax = Math.Abs(nx), ay = Math.Abs(ny), az = Math.Abs(nz);
                long facing = facings < 6 || template.VertexSegment[vertex] >= 0 ? 0 : ax >= ay && ax >= az ? (nx > 0 ? 0 : 1) : ay >= az ? (ny > 0 ? 2 : 3) : nz > 0 ? 4 : 5;
                // One number for the cell, strongest bone, colour class and facing.
                long key = 0;
                // A head has smaller cells: a helmet or a face is read from afar, and is a few hundred triangles in a small space.
                double size = skinIndex[vertex * 4] == CrowdConstants.BoneHead ? cell * config.FarHeadCell : cell;
                for (int axis = 0; axis < 3; axis++) key = key * 256 + (long)Math.Min(255, Math.Max(0, Math.Floor(position[vertex * 3 + axis] / size) + 128));
                key = key * 32 + skinIndex[vertex * 4];
                for (int axis = 0; axis < 3; axis++) key = key * colorLevels + (long)Math.Min(colorLevels - 1, Math.Floor(colors[vertex * 3 + axis] / colorStep));
                key = key * 8 + facing;
                // A helmet's vertex and the hair under it never merge: each must go with its own head.
                key = key * 3 + (variant != null ? variant[vertex] : 0);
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
            var outIndex = new ushort[total * 4];
            var outWeight = new float[total * 4];
            var outColors = new float[total * 3];
            var outSegment = new short[total];
            for (int i = 0; i < total; i++) outSegment[i] = -1;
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
                    outColors[cluster * 3 + axis] = (float)(outColors[cluster * 3 + axis] + colors[vertex * 3 + axis] / merged);
                }
                // His weights go to the bones the cluster keeps (those of its first vertex).
                for (int slot = 0; slot < 4; slot++)
                {
                    double weight = skinWeight[vertex * 4 + slot];
                    if (weight <= 0) continue;
                    for (int kept = 0; kept < 4; kept++)
                    {
                        if (outIndex[cluster * 4 + kept] == skinIndex[vertex * 4 + slot])
                        {
                            outWeight[cluster * 4 + kept] = (float)(outWeight[cluster * 4 + kept] + weight);
                            break;
                        }
                    }
                }
                if (outSegment[cluster] < 0) outSegment[cluster] = template.VertexSegment[vertex];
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
            int[] Remap(int[] indices)
            {
                var seen = new HashSet<long>();
                var kept = new List<int>();
                long baseOf = total + 1;
                for (int corner = 0; corner + 2 < indices.Length; corner += 3)
                {
                    int a = clusterOf[indices[corner]], b = clusterOf[indices[corner + 1]], c = clusterOf[indices[corner + 2]];
                    if (a == b || b == c || a == c) continue;
                    // The same triangle, whichever corner it starts from.
                    int x, y, z;
                    if (a < b && a < c) { x = a; y = b; z = c; }
                    else if (b < c) { x = b; y = c; z = a; }
                    else { x = c; y = a; z = b; }
                    long id = (x * baseOf + y) * baseOf + z;
                    if (!seen.Add(id)) continue;
                    kept.Add(a);
                    kept.Add(b);
                    kept.Add(c);
                }
                return kept.ToArray();
            }
            byte[] outVariant = null;
            if (variant != null)
            {
                outVariant = new byte[total];
                for (int cluster = 0; cluster < total; cluster++) outVariant[cluster] = variant[first[cluster]];
            }
            return new CrowdFarBody
            {
                Vertices = total, Position = outPosition, Normal = outNormal, SkinIndex = outIndex, SkinWeight = outWeight, Colors = outColors,
                BodyIndex = Remap(template.BodyIndex), SteelIndex = Remap(template.SteelIndex), BodyOutlineIndex = Remap(template.BodyOutlineIndex), SteelOutlineIndex = Remap(template.SteelOutlineIndex),
                VertexSegment = outSegment, Variant = outVariant, ClusterOf = clusterOf, Members = members.ToArray(),
            };
        }
    }
}
