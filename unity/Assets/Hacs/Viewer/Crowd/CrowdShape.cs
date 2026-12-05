using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Crowd
{
    /// <summary>
    /// What shares a template's shape: crowdview.js topologyOf (:150), keptOf (:558), clusterColors (:171), withoutVariant and onlyVariant (:188, :193),
    /// and render.js splitHeads (:3602) and farTemplate (:3626): the pieces shareShape (:3564) puts together.
    /// </summary>
    public static class CrowdShape
    {
        /// <summary>
        /// A number for what a template is made of (topologyOf): its vertex count, its triangles (each index) and which head each vertex goes with
        /// (FNV-1a: `hash ^= value; hash = Math.imul(hash, 16777619) >>> 0`, in 32 bits).
        /// </summary>
        public static uint TopologyOf(CrowdTemplate template)
        {
            uint hash = 2166136261;
            hash = (hash ^ (uint)template.Vertices) * 16777619u;
            for (int which = 0; which < 4; which++)
            {
                int[] indices = template.IndexArray(which);
                hash = (hash ^ (uint)indices.Length) * 16777619u;
                for (int at = 0; at < indices.Length; at++) hash = (hash ^ (uint)indices[at]) * 16777619u;
            }
            if (template.Variant != null) foreach (byte variant in template.Variant) hash = (hash ^ variant) * 16777619u;
            if (template.VertexSegment != null) foreach (short segment in template.VertexSegment) hash = (hash ^ (segment >= 0 ? 1u : 0u)) * 16777619u;
            return hash;
        }

        /// <summary>A per-vertex array (`width` numbers a vertex) cut to the vertices `kept` (keptOf).</summary>
        public static float[] KeptOf(float[] array, int[] kept, int width = 1)
        {
            if (array == null) return null;
            var result = new float[kept.Length * width];
            for (int to = 0; to < kept.Length; to++) for (int axis = 0; axis < width; axis++) result[to * width + axis] = array[kept[to] * width + axis];
            return result;
        }

        public static ushort[] KeptOf(ushort[] array, int[] kept, int width = 1)
        {
            if (array == null) return null;
            var result = new ushort[kept.Length * width];
            for (int to = 0; to < kept.Length; to++) for (int axis = 0; axis < width; axis++) result[to * width + axis] = array[kept[to] * width + axis];
            return result;
        }

        public static short[] KeptOf(short[] array, int[] kept, int width = 1)
        {
            if (array == null) return null;
            var result = new short[kept.Length * width];
            for (int to = 0; to < kept.Length; to++) for (int axis = 0; axis < width; axis++) result[to * width + axis] = array[kept[to] * width + axis];
            return result;
        }

        public static byte[] KeptOf(byte[] array, int[] kept, int width = 1)
        {
            if (array == null) return null;
            var result = new byte[kept.Length * width];
            for (int to = 0; to < kept.Length; to++) for (int axis = 0; axis < width; axis++) result[to * width + axis] = array[kept[to] * width + axis];
            return result;
        }

        /// <summary>
        /// A far body's colours for another colouring of its template (`colors`, the near body's, vertex by vertex): each of the far body's vertices the
        /// mean of the near ones it was merged from (clusterColors).
        /// </summary>
        public static float[] ClusterColors(CrowdFarBody far, float[] colors)
        {
            var result = new float[far.Vertices * 3];
            for (int vertex = 0; vertex < far.ClusterOf.Length; vertex++)
            {
                int cluster = far.ClusterOf[vertex];
                for (int axis = 0; axis < 3; axis++) result[cluster * 3 + axis] = (float)(result[cluster * 3 + axis] + (double)colors[vertex * 3 + axis] / far.Members[cluster]);
            }
            return result;
        }

        /// <summary>The triangles of `indices` (a flat index) whose vertices are not of `variant` (withoutVariant).</summary>
        public static int[] WithoutVariant(int[] indices, byte[] vertexVariant, byte variant) => KeepTriangles(indices, vertexVariant, variant, true);

        /// <summary>The triangles of `indices` drawn only with `variant` (onlyVariant).</summary>
        public static int[] OnlyVariant(int[] indices, byte[] vertexVariant, byte variant) => KeepTriangles(indices, vertexVariant, variant, false);

        // (A triangle's vertices all come from one mesh, so one has the variant of all three.)
        private static int[] KeepTriangles(int[] indices, byte[] vertexVariant, byte variant, bool without)
        {
            var kept = new List<int>(indices.Length);
            for (int corner = 0; corner + 2 < indices.Length; corner += 3)
            {
                bool keep = without ? vertexVariant[indices[corner]] != variant : vertexVariant[indices[corner]] == variant;
                if (!keep) continue;
                kept.Add(indices[corner]);
                kept.Add(indices[corner + 1]);
                kept.Add(indices[corner + 2]);
            }
            return kept.ToArray();
        }

        private static bool HasHelmetVariant(byte[] variant)
        {
            if (variant == null) return false;
            foreach (byte value in variant) if (value != CrowdConstants.VariantAlways) return true;
            return false;
        }

        /// <summary>
        /// A template baked with both heads: its indices drawn helmed, and apart (`Bare`) the triangles a man shows once his helmet is knocked off
        /// (render.js splitHeads). A template with no helmet has none.
        /// </summary>
        public static void SplitHeads(CrowdTemplate template)
        {
            template.Bare = null;
            if (!HasHelmetVariant(template.Variant)) return;
            var bare = new CrowdIndices();
            bare.BodyIndex = OnlyVariant(template.BodyIndex, template.Variant, CrowdConstants.VariantBare);
            bare.SteelIndex = OnlyVariant(template.SteelIndex, template.Variant, CrowdConstants.VariantBare);
            bare.BodyOutlineIndex = OnlyVariant(template.BodyOutlineIndex, template.Variant, CrowdConstants.VariantBare);
            bare.SteelOutlineIndex = OnlyVariant(template.SteelOutlineIndex, template.Variant, CrowdConstants.VariantBare);
            template.BodyIndex = WithoutVariant(template.BodyIndex, template.Variant, CrowdConstants.VariantBare);
            template.SteelIndex = WithoutVariant(template.SteelIndex, template.Variant, CrowdConstants.VariantBare);
            template.BodyOutlineIndex = WithoutVariant(template.BodyOutlineIndex, template.Variant, CrowdConstants.VariantBare);
            template.SteelOutlineIndex = WithoutVariant(template.SteelOutlineIndex, template.Variant, CrowdConstants.VariantBare);
            template.Bare = bare;
        }

        /// <summary>render.js splitHeads on a far body.</summary>
        public static void SplitHeads(CrowdFarBody far)
        {
            far.Bare = null;
            if (!HasHelmetVariant(far.Variant)) return;
            var bare = new CrowdIndices();
            bare.BodyIndex = OnlyVariant(far.BodyIndex, far.Variant, CrowdConstants.VariantBare);
            bare.SteelIndex = OnlyVariant(far.SteelIndex, far.Variant, CrowdConstants.VariantBare);
            bare.BodyOutlineIndex = OnlyVariant(far.BodyOutlineIndex, far.Variant, CrowdConstants.VariantBare);
            bare.SteelOutlineIndex = OnlyVariant(far.SteelOutlineIndex, far.Variant, CrowdConstants.VariantBare);
            far.BodyIndex = WithoutVariant(far.BodyIndex, far.Variant, CrowdConstants.VariantBare);
            far.SteelIndex = WithoutVariant(far.SteelIndex, far.Variant, CrowdConstants.VariantBare);
            far.BodyOutlineIndex = WithoutVariant(far.BodyOutlineIndex, far.Variant, CrowdConstants.VariantBare);
            far.SteelOutlineIndex = WithoutVariant(far.SteelOutlineIndex, far.Variant, CrowdConstants.VariantBare);
            far.Bare = bare;
        }

        /// <summary>
        /// The template's far body (render.js farTemplate :3626): <see cref="CrowdFar.Simplify"/>, then the steel joined to the body's indices if
        /// the far steel is not drawn apart (CROWD_VIEW.farSteelApart).
        /// </summary>
        public static CrowdFarBody FarTemplate(CrowdTemplate template, CrowdConfig config = null, double? cell = null)
        {
            config ??= CrowdConfig.Page;
            CrowdFarBody far = CrowdFar.Simplify(template, config, cell);
            if (!config.FarSteelApart)
            {
                far.BodyIndex = Joined(far.BodyIndex, far.SteelIndex);
                far.BodyOutlineIndex = Joined(far.BodyOutlineIndex, far.SteelOutlineIndex);
                far.SteelIndex = new int[0];
                far.SteelOutlineIndex = new int[0];
            }
            return far;
        }

        private static int[] Joined(int[] a, int[] b)
        {
            var both = new int[a.Length + b.Length];
            Array.Copy(a, 0, both, 0, a.Length);
            Array.Copy(b, 0, both, a.Length, b.Length);
            return both;
        }
    }
}
