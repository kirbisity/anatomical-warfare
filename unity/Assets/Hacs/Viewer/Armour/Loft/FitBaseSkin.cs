using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// loftbody.js addBaseSkin (:3384-3436): the base mesh, placed on this body's rings (by <see cref="BaseBody"/>: slice G3's port of
    /// placeBaseBody), added to the lofted pieces as the skin: each drawn point with its part's bones, its place along and round the part, and
    /// what the fit will ask of the skin (`mesh.base`: the points wholly on their part, the arm's skin, the belly's swell).
    /// </summary>
    public static class FitBaseSkin
    {
        /// <summary>
        /// Add the base skin of <paramref name="body"/> to <paramref name="mesh"/>, after the pieces. <paramref name="parts"/> answers the trunk's `bones`;
        /// <paramref name="placedPositions"/> the drawn points as placeBaseBody places them (xyz, float32), or null to place them here; <paramref name="textured"/>
        /// (loftbody.js `textured`, true for a man drawn in full in the base style): the skin's points take their coordinates in the skin's map (baseBodyUvs).
        /// </summary>
        public static void Add(FitMesh mesh, BodyRecord body, BaseRig rig, IFitParts parts, FitPart[] partList, FitSpec spec, float[] placedPositions = null, bool textured = true)
        {
            BaseRecord rec = body.Base ?? throw new InvalidOperationException("no base record");
            // (placeBaseBody's points, slice G3's port, with the neck's top run up under the photo head, neckUnderHead, slice G5a's; a caller that has the
            // points passes them, and puts in the neck's walls itself.)
            int[] neckSources = new int[0];
            double[] neckShares = new double[0], neckNormals = new double[0];
            float[] weightPoints = placedPositions;
            float[] placed = placedPositions ?? BaseBody.DrawnForLoft(body, rig, out neckSources, out neckShares, out neckNormals, out weightPoints);
            mesh.Mended = BodyForm.Cut && !ReferenceEquals(placed, weightPoints);
            float[] uvs = textured ? BaseBodyUvs(rig) : null;
            int start = mesh.Count;
            int render = rig.Render;
            mesh.Grow(render);
            mesh.Count = start + render;
            var partOfName = new Dictionary<string, FitPart>();
            foreach (FitPart p in partList) partOfName[p.Name] = p;
            for (int index = 0; index < render; index++)
            {
                int v = start + index;
                string name = BaseRig.Names[rig.RenderPart[index]];
                mesh.Positions[v * 3] = placed[index * 3];
                mesh.Positions[v * 3 + 1] = placed[index * 3 + 1];
                mesh.Positions[v * 3 + 2] = placed[index * 3 + 2];
                // (the weights' points: as placed, before BodyForm's mend)
                mesh.WeightPositions[v * 3] = weightPoints[index * 3];
                mesh.WeightPositions[v * 3 + 1] = weightPoints[index * 3 + 1];
                mesh.WeightPositions[v * 3 + 2] = weightPoints[index * 3 + 2];
                mesh.Colors[v] = "skin";
                // `parts[name].bones ? parts[name].bones(t, cos(angle)) : null`: only the trunk has them
                if (partOfName.TryGetValue(name, out FitPart part) && part.HasBones)
                    parts.Bones(part, rig.RenderT[index], PageMath.Cos(rig.RenderAngle[index]), out mesh.BoneMask[v], out mesh.BoneChest[v]);
                else { mesh.BoneMask[v] = -1; mesh.BoneChest[v] = false; }
                mesh.Stiff[v] = 0;
                mesh.RingT[v] = rig.RenderT[index];
                mesh.RingA[v] = rig.RenderAngle[index];
                if (uvs != null) { mesh.Uvs[v * 2] = uvs[index * 2]; mesh.Uvs[v * 2 + 1] = uvs[index * 2 + 1]; }
            }
            // (Every copy of one point, drawn in two tiles or either side of a seam, takes the bones of the copy in its own part's tile.)
            var ownMask = new int[rig.Sources];
            var ownChest = new bool[rig.Sources];
            var has = new bool[rig.Sources];
            for (int index = 0; index < render; index++)
            {
                int source = rig.RenderSource[index];
                if (rig.RenderPart[index] == rig.Part[source] || !has[source])
                {
                    has[source] = true;
                    ownMask[source] = mesh.BoneMask[start + index];
                    ownChest[source] = mesh.BoneChest[start + index];
                }
            }
            for (int index = 0; index < render; index++)
            {
                int source = rig.RenderSource[index];
                mesh.BoneMask[start + index] = ownMask[source];
                mesh.BoneChest[start + index] = ownChest[source];
            }
            // (Each drawn point's bone-heat weights, by its source: baseHeatWeights.)
            mesh.Heat = new (int[], double[])[start + render];
            mesh.HasHeat = new bool[start + render];
            var heatOf = new (int[] bones, double[] weights)[rig.Sources];
            var heatHas = new bool[rig.Sources];
            for (int s = 0; s < rig.Sources; s++)
            {
                int from = rig.HeatStart[s], to = rig.HeatStart[s + 1];
                if (to == from) continue;
                var bones = new int[to - from];
                var weights = new double[to - from];
                for (int h = from; h < to; h++) { bones[h - from] = rig.HeatBone[h]; weights[h - from] = rig.HeatWeight[h]; }
                heatOf[s] = (bones, weights);
                heatHas[s] = true;
            }
            for (int index = 0; index < render; index++)
            {
                int source = rig.RenderSource[index];
                if (!heatHas[source]) continue;
                mesh.Heat[start + index] = heatOf[source];
                mesh.HasHeat[start + index] = true;
            }
            int firstIndex = mesh.Indices.Count;
            for (int i = 0; i < rig.Triangles.Length; i++) mesh.Indices.Add(start + rig.Triangles[i]);
            for (int p = 0; p < BaseRig.PartCount; p++)
            {
                mesh.Parts[BaseRig.Names[p]] = new[] { start + rig.Ranges[p * 2], start + rig.Ranges[p * 2 + 1] };
                mesh.PartOrder.Add(BaseRig.Names[p]);
            }
            // (`own`: the points wholly on their part, not blending into a neighbour across a joint: what the clothes are fitted to.)
            var own = new byte[render];
            for (int index = 0; index < render; index++)
            {
                int source = rig.RenderSource[index];
                own[index] = (byte)(rig.Part2[source] == rig.Part[source] || rig.Blend[source] < spec.OwnBlend ? 1 : 0);
            }
            // (`swell`: how far the belly dome stands each point out: none on a body mixed of the family builds, as every body here is: BASE_BODY.family.use.)
            var swell = new double[render];
            // (`armSkin`: points that are an arm's or blend into one, across the armpit: keepLayersInside.)
            var armSkin = new byte[render];
            for (int index = 0; index < render; index++)
            {
                int source = rig.RenderSource[index];
                armSkin[index] = (byte)(IsArm(rig.Part[source]) || (rig.Blend[source] > 0 && IsArm(rig.Part2[source])) ? 1 : 0);
            }
            mesh.Base = new FitBase
            {
                Start = start, Count = render, Sources = rig.Sources, Source = rig.RenderSource, Own = own, Swell = swell, ArmSkin = armSkin,
                Family = true, HerShare = Math.Min(1, Math.Max(0, rec.Family[0])), TrianglesFrom = firstIndex, TrianglesTo = mesh.Indices.Count,
                NeckSources = neckSources, NeckShares = neckShares, NeckNormals = neckNormals,
            };
        }

        private static bool IsArm(int part) => part == BaseRig.LUpper || part == BaseRig.LFore || part == BaseRig.RUpper || part == BaseRig.RFore;

        /// <summary>
        /// basebody.js baseBodyUvs (:1862): each drawn point's coordinates in the skin's map, by its part's tile (skindetail.js detailUv: across by its
        /// share of the way round, `u`, up by its t over the tile's span), as a Float32Array.
        /// </summary>
        public static float[] BaseBodyUvs(BaseRig rig)
        {
            var uvs = new float[rig.Render * 2];
            for (int index = 0; index < rig.Render; index++)
            {
                int tile = Array.IndexOf(FitFinishTables.TileNames, BaseRig.Names[rig.RenderPart[index]]);
                if (tile < 0) throw new InvalidOperationException("no skin tile " + BaseRig.Names[rig.RenderPart[index]]);
                double inner = FitFinishTables.TileW[tile] - 2 * FitFinishTables.DetailGutter;
                double tall = FitFinishTables.TileH[tile] - 2 * FitFinishTables.DetailGutter;
                double from = FitFinishTables.TileFrom[tile], to = FitFinishTables.TileTo[tile];
                double around = rig.RenderU[index], t = rig.RenderT[index];
                double up = Math.Min(1, Math.Max(0, (t - from) / (to - from)));
                uvs[index * 2] = (float)((FitFinishTables.TileX[tile] + FitFinishTables.DetailGutter + 0.5 + around * (inner - 1)) / FitFinishTables.DetailWidth);
                uvs[index * 2 + 1] = (float)((FitFinishTables.TileY[tile] + FitFinishTables.DetailGutter + 0.5 + up * (tall - 1)) / FitFinishTables.DetailHeight);
            }
            return uvs;
        }

    }
}
