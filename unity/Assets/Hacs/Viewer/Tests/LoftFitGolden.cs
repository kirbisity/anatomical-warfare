using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Tests
{
    // The goldens of slice G4-W1b as plain data (no UnityEngine, so the scratch harness reads them with System.Text.Json and the Unity tests
    // with JsonUtility): Tests/Golden/loftfit.json (unity/Tools~/golden/loftfit.mjs: what the fit and finish need of the lofted pieces, and the
    // oracle for the closures) and the stages of Tests/Golden/loftarmour.json (loftarmour.mjs: the expected arrays). Public fields, as both readers need.

    [Serializable] public class GFit { public int version; public GFitLoft loft; public GFitBody[] bodies; }
    [Serializable] public class GFitLoft { public string[] tileNames; public string tileSizes; public string[] numberPaths; public int[] numberCounts; public string numbers; public string[] stringPaths; public int[] stringCounts; public string[] strings; }
    [Serializable] public class GFitRings { public int count; public string center, depthAxis, widthAxis, alongRings, along, scalars, piece, kind, flags; public string[] kindNames; }
    [Serializable] public class GFitHung { public string vertices, values; }
    [Serializable] public class GFitBodyFall { public string bodies, values; }
    [Serializable] public class GFitTile { public int start, rows, stride; public string tile; }
    [Serializable] public class GFitGrid { public string vertices, rings; }
    [Serializable] public class GFitCaps { public string center, from, count, away; }
    [Serializable] public class GFitBoards { public string from, to, vectors, scalars; }
    [Serializable] public class GFitRingPoints { public string rings, counts, points; }
    [Serializable] public class GFitRiders { public string vertices, angles, centres, underCounts, underRings, underWeights; }
    [Serializable] public class GFitPart { public string name, a, b, forward; public bool hasSwell, hasBulged, hasBones; }
    [Serializable] public class GFitOracle { public string part, fn, a, b, value; public int count; }
    [Serializable] public class GFitCut { public string key, cut; }
    [Serializable] public class GFitDrape { public string role, swing, air; }
    [Serializable] public class GFitBase { public int start, count, sources; public double herShare; public bool family; public int[] triangles; public string own, armSkin, swell, boneMasks, boneChest, neckSources, neckShares, neckNormals, positions; public int heatCount; }
    [Serializable] public class GFitPartRange { public string name; public int from, to; }
    [Serializable] public class GFitFit { public string wornPartVertices; public string[] wornPartNames; public string onSkin, underLayer, collarBare, collarUnder; public string[] armFlesh; public GFitPartRange[] parts; }
    [Serializable] public class GFitCovered { public string name, values; }
    [Serializable] public class GFitContext { public string faction, outfit; }
    [Serializable] public class GFitFalls { public string vertices, rings, angles, points, hang, fall; }
    [Serializable]
    public class GFitFinish
    {
        public string frames, points, kindBodies, retiled, heatCounts, heatSums, skinHeatSum, relaxDigest;
        public string[] kindNames;
        public GFitFalls falls;
        public int skinHeatCount, relaxMoved;
    }

    [Serializable]
    public class GFitBody
    {
        public string key, sex;
        public bool armoured, tight, ribBand, faceted, lowDetail, hideCovered;
        public double bodyHeightM;
        public int vertices, finalVertices;
        public GFitRings rings;
        public string ringIds, boneMasks, boneChest, welds, held, cover;
        public GFitHung hung;
        public GFitBodyFall bodyFall;
        public GFitTile[] wornTiles;
        public string[] coverNames;
        public int[] coverCounts;
        public GFitGrid gridRing;
        public GFitCaps caps;
        public GFitBoards boards;
        public GFitRingPoints ringPoints;
        public GFitRiders riders;
        public GFitPart[] parts;
        public GFitOracle oracle;
        public GFitCut[] cuts;
        public GFitDrape[] clothDrape;
        public GFitBase @base;
        public GFitFit fit;
        public GFitCovered[] covered;
        public GFitContext clothContext;
        public GFitFinish finish;
    }

    // ---- loftarmour.json (the stages and the final arrays)
    [Serializable] public class GArm { public int version; public string[] roles; public GArmBody[] bodies; }
    [Serializable] public class GArmPre { public int vertices; public string positions, weightPositions, indices, colors, bones, stiff, ringT, ringA, uvs; public int[] boneLists, stiffKinds; public string[] stiffKindNames; }
    [Serializable] public class GArmFit { public int vertices; public string positions, weightPositions; }
    [Serializable] public class GArmStages { public GArmPre pre; public GArmFit fit; }
    [Serializable]
    public class GArmFinal
    {
        public int vertices, hiddenTriangles;
        public string positions, normals, indices, regions, uvs, skinIndex, skinWeight, sway, air, rigid, covered;
        public string[] coveredParts;
        public int[] coveredCounts;
    }
    [Serializable]
    public class GArmBody
    {
        public string key, sex, look;
        public GArmRecord record;
        public GArmBase @base;
        public string bindFrames;
        public GArmStages stages;
        public GArmFinal final;
    }
    [Serializable] public class GArmRecord { public int flags, template; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
    [Serializable] public class GArmBase { public string scalars, rings; }

    /// <summary>Decoders of the goldens' buffers (little-endian base64), shared by the harness and the Unity tests.</summary>
    public static class GoldenBuf
    {
        public static byte[] Bytes(string b64) => Convert.FromBase64String(b64 ?? "");
        public static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        public static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        public static int[] I32s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        public static int[] U16s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        public static int[] U8s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o; }
        public static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), System.Globalization.NumberStyles.HexNumber));
    }

    /// <summary>The oracle: the closures' answers as the JS gave them, keyed by what was asked (a question it has no answer to throws).</summary>
    public sealed class OracleParts : IFitParts
    {
        private readonly Dictionary<(int, int, long, long), double> _answers = new Dictionary<(int, int, long, long), double>();
        // (The trunk's bones are asked (t, cos(angle)): V8's cos and .NET's differ in the last bit now and then, so the angle's cosine is matched within 1e-12.)
        private readonly Dictionary<(int, long), List<(double front, double value)>> _bones = new Dictionary<(int, long), List<(double, double)>>();
        private readonly Dictionary<string, string> _cuts = new Dictionary<string, string>();
        public int Asked;

        public OracleParts(GFitBody body, FitPart[] parts)
        {
            int[] part = GoldenBuf.I32s(body.oracle.part), fn = GoldenBuf.I32s(body.oracle.fn);
            double[] a = GoldenBuf.F64s(body.oracle.a), b = GoldenBuf.F64s(body.oracle.b), value = GoldenBuf.F64s(body.oracle.value);
            for (int i = 0; i < part.Length; i++)
            {
                if (fn[i] == 5) { if (!_bones.TryGetValue((part[i], BitConverter.DoubleToInt64Bits(a[i])), out var list)) _bones[(part[i], BitConverter.DoubleToInt64Bits(a[i]))] = list = new List<(double, double)>(); list.Add((b[i], value[i])); }
                else _answers[(part[i], fn[i], BitConverter.DoubleToInt64Bits(a[i]), BitConverter.DoubleToInt64Bits(b[i]))] = value[i];
            }
            foreach (GFitCut cut in body.cuts) _cuts[cut.key] = cut.cut == "" ? null : cut.cut;
        }

        private double Ask(FitPart part, int fn, double a, double b)
        {
            Asked++;
            if (_answers.TryGetValue((part.Index, fn, BitConverter.DoubleToInt64Bits(a), BitConverter.DoubleToInt64Bits(b)), out double v)) return v;
            throw new InvalidOperationException("the oracle has no answer: " + part.Name + " fn " + fn + " at " + a + ", " + b);
        }

        public double Depth(FitPart part, double t) => Ask(part, 0, t, 0);
        public double Width(FitPart part, double t) => Ask(part, 1, t, 0);
        public double Offset(FitPart part, double t) => Ask(part, 2, t, 0);
        public double Bulged(FitPart part, double t) => Ask(part, 3, t, 0);
        public void Bones(FitPart part, double t, double front, out int mask, out bool chestOnly)
        {
            Asked++;
            double v = double.NaN;
            if (_bones.TryGetValue((part.Index, BitConverter.DoubleToInt64Bits(t)), out var list)) foreach (var (f, value) in list) if (Math.Abs(f - front) < 1e-12) { v = value; break; }
            if (double.IsNaN(v)) throw new InvalidOperationException("the oracle has no bones for " + part.Name + " at " + t + ", " + front);
            long packed = (long)v;
            chestOnly = (packed & 1) != 0;
            mask = (int)(packed >> 1);
        }
        public string CutOf(string role, string part) => _cuts.TryGetValue(role + "|" + part, out string c) ? c : throw new InvalidOperationException("the oracle has no cut for " + role + "|" + part);
    }

    /// <summary>Makes the <see cref="FitMesh"/> of the stage `pre` of a duel man from the goldens.</summary>
    public static class FitGoldenLoader
    {
        public static FitTables Tables(GFitLoft loft) => new FitTables(loft.numberPaths, loft.numberCounts, GoldenBuf.F64s(loft.numbers), loft.stringPaths, loft.stringCounts, loft.strings);

        public static FitPart[] PartsOf(GFitBody fb)
        {
            var list = new FitPart[fb.parts.Length];
            for (int i = 0; i < list.Length; i++)
            {
                GFitPart p = fb.parts[i];
                double[] a = GoldenBuf.F64s(p.a), b = GoldenBuf.F64s(p.b), f = GoldenBuf.F64s(p.forward);
                list[i] = new FitPart { Name = p.name, Index = i, A = new D3(a[0], a[1], a[2]), B = new D3(b[0], b[1], b[2]), Forward = new D3(f[0], f[1], f[2]), HasSwell = p.hasSwell, HasBulged = p.hasBulged, HasBones = p.hasBones };
            }
            return list;
        }

        public static BodyRecord Record(GArmBody g)
        {
            GArmRecord r = g.record;
            var record = new BodyRecord { Flags = r.flags, HeightM = GoldenBuf.F64(r.heightM), NeckIndex = GoldenBuf.F64(r.neckIndex), BreastplateFrom = GoldenBuf.F64(r.breastplate[0]), BreastplateTo = GoldenBuf.F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = GoldenBuf.F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = GoldenBuf.F64(r.segments[i]);
            var b = new BaseRecord();
            b.SetScalars(GoldenBuf.F64s(g.@base.scalars));
            double[] rings = GoldenBuf.F64s(g.@base.rings);
            Array.Copy(rings, b.Rings, rings.Length);
            record.Base = b;
            return record;
        }

        private static D3 V(double[] a, int i) => new D3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);

        public static FitMesh Mesh(GFitBody fb, GArmBody ab, string[] roles)
        {
            GArmPre pre = ab.stages.pre;
            int n = pre.vertices;
            var mesh = new FitMesh { Count = n, Positions = GoldenBuf.F64s(pre.positions), WeightPositions = GoldenBuf.F64s(pre.weightPositions) };
            foreach (int i in GoldenBuf.U16s(pre.indices)) mesh.Indices.Add(i);
            int[] colors = GoldenBuf.U16s(pre.colors);
            mesh.Colors = new string[n];
            for (int i = 0; i < n; i++) mesh.Colors[i] = roles[colors[i]];
            mesh.BoneMask = GoldenBuf.I32s(fb.boneMasks);
            int[] chest = GoldenBuf.U8s(fb.boneChest);
            mesh.BoneChest = new bool[n];
            for (int i = 0; i < n; i++) mesh.BoneChest[i] = chest[i] != 0;
            mesh.Stiff = GoldenBuf.U16s(pre.stiff);
            for (int i = 0; i < pre.stiffKinds.Length; i++) mesh.Kinds[pre.stiffKinds[i]] = pre.stiffKindNames[i];
            mesh.RingT = GoldenBuf.F64s(pre.ringT);
            mesh.RingA = GoldenBuf.F64s(pre.ringA);
            mesh.Uvs = GoldenBuf.F64s(pre.uvs);
            mesh.RingOf = GoldenBuf.I32s(fb.ringIds);
            // rings
            GFitRings gr = fb.rings;
            double[] center = GoldenBuf.F64s(gr.center), depthAxis = GoldenBuf.F64s(gr.depthAxis), widthAxis = GoldenBuf.F64s(gr.widthAxis), scalars = GoldenBuf.F64s(gr.scalars), along = GoldenBuf.F64s(gr.along);
            int[] alongRings = GoldenBuf.I32s(gr.alongRings), piece = GoldenBuf.I32s(gr.piece), kind = GoldenBuf.I32s(gr.kind), flags = GoldenBuf.I32s(gr.flags);
            mesh.Rings = new FitRing[gr.count];
            for (int i = 0; i < gr.count; i++)
            {
                mesh.Rings[i] = new FitRing
                {
                    Id = i, Center = V(center, i), DepthAxis = V(depthAxis, i), WidthAxis = V(widthAxis, i), Depth = scalars[i * 3], Width = scalars[i * 3 + 1], T = scalars[i * 3 + 2],
                    Piece = piece[i], Kind = kind[i] < 0 ? null : gr.kindNames[kind[i]], Free = (flags[i] & 1) != 0, Collar = (flags[i] & 2) != 0, Band = (flags[i] & 4) != 0, Over = (flags[i] & 8) != 0, Torn = (flags[i] & 16) != 0,
                };
            }
            for (int k = 0; k < alongRings.Length; k++) { mesh.Rings[alongRings[k]].HasAlong = true; mesh.Rings[alongRings[k]].Along = V(along, k); }
            int[] welds = GoldenBuf.I32s(fb.welds);
            for (int i = 0; i + 1 < welds.Length; i += 2) mesh.Welds.Add(new[] { welds[i], welds[i + 1] });
            int[] hv = GoldenBuf.I32s(fb.hung.vertices);
            double[] hx = GoldenBuf.F64s(fb.hung.values);
            for (int i = 0; i < hv.Length; i++) mesh.Hung[hv[i]] = hx[i];
            foreach (int v in GoldenBuf.I32s(fb.held)) mesh.Held.Add(v);
            int[] fall = GoldenBuf.I32s(fb.bodyFall.bodies);
            double[] fallValues = GoldenBuf.F64s(fb.bodyFall.values);
            for (int i = 0; i < fall.Length; i++) mesh.BodyFall[fall[i]] = new[] { fallValues[i * 3], fallValues[i * 3 + 1], fallValues[i * 3 + 2] };
            foreach (GFitTile t in fb.wornTiles) mesh.WornTiles.Add((t.start, t.rows, t.stride, t.tile));
            double[] cover = GoldenBuf.F64s(fb.cover);
            int at = 0;
            for (int i = 0; i < fb.coverNames.Length; i++)
            {
                var list = new List<double[]>();
                for (int k = 0; k < fb.coverCounts[i]; k++) { list.Add(new[] { cover[at], cover[at + 1] }); at += 2; }
                mesh.Cover[fb.coverNames[i]] = list;
                mesh.CoverOrder.Add(fb.coverNames[i]);
            }
            int[] gv = GoldenBuf.I32s(fb.gridRing.vertices), gring = GoldenBuf.I32s(fb.gridRing.rings);
            for (int i = 0; i < gv.Length; i++) mesh.GridRing.Add((gv[i], gring[i]));
            int[] capCenter = GoldenBuf.I32s(fb.caps.center), capFrom = GoldenBuf.I32s(fb.caps.from), capCount = GoldenBuf.I32s(fb.caps.count);
            double[] capAway = GoldenBuf.F64s(fb.caps.away);
            for (int i = 0; i < capCenter.Length; i++) mesh.Caps.Add((capCenter[i], capFrom[i], capCount[i], V(capAway, i)));
            int[] bFrom = GoldenBuf.I32s(fb.boards.from), bTo = GoldenBuf.I32s(fb.boards.to);
            double[] bVec = GoldenBuf.F64s(fb.boards.vectors), bSc = GoldenBuf.F64s(fb.boards.scalars);
            for (int i = 0; i < bFrom.Length; i++)
            {
                double clear = bSc[i * 6 + 2], oneStand = bSc[i * 6 + 3];
                mesh.Boards.Add(new FitBoard { From = bFrom[i], To = bTo[i], Origin = V(bVec, i * 4), Axis = V(bVec, i * 4 + 1), Fore = V(bVec, i * 4 + 2), Out = V(bVec, i * 4 + 3), Length = bSc[i * 6], Half = bSc[i * 6 + 1], Clear = clear, Bow = clear - oneStand, Over = bSc[i * 6 + 4], Give = bSc[i * 6 + 5] });
            }
            int[] rpRing = GoldenBuf.I32s(fb.ringPoints.rings), rpCount = GoldenBuf.I32s(fb.ringPoints.counts), rpPoints = GoldenBuf.I32s(fb.ringPoints.points);
            at = 0;
            for (int i = 0; i < rpRing.Length; i++)
            {
                var pts = new int[rpCount[i]];
                Array.Copy(rpPoints, at, pts, 0, pts.Length);
                at += pts.Length;
                mesh.RingPoints[rpRing[i]] = pts;
            }
            int[] rv = GoldenBuf.I32s(fb.riders.vertices), ruc = GoldenBuf.I32s(fb.riders.underCounts), rur = GoldenBuf.I32s(fb.riders.underRings);
            double[] ra = GoldenBuf.F64s(fb.riders.angles), rc = GoldenBuf.F64s(fb.riders.centres), ruw = GoldenBuf.F64s(fb.riders.underWeights);
            at = 0;
            for (int i = 0; i < rv.Length; i++)
            {
                var rider = new FitRider { Vertex = rv[i], Angle = ra[i], Centre = V(rc, i), Rings = new int[ruc[i]], Weights = new double[ruc[i]], Was = new double[ruc[i]] };
                for (int k = 0; k < ruc[i]; k++) { rider.Rings[k] = rur[at]; rider.Weights[k] = ruw[at * 2]; rider.Was[k] = ruw[at * 2 + 1]; at++; }
                mesh.Riders.Add(rider);
            }
            // (The hung bags' points, for fallOf: none of the duel men's.)
            if (fb.finish != null)
            {
                int[] fv = GoldenBuf.I32s(fb.finish.falls.vertices), fr = GoldenBuf.I32s(fb.finish.falls.rings), fp = GoldenBuf.I32s(fb.finish.falls.points);
                double[] fa = GoldenBuf.F64s(fb.finish.falls.angles), fh = GoldenBuf.F64s(fb.finish.falls.hang), ff = GoldenBuf.F64s(fb.finish.falls.fall);
                for (int i = 0; i < fv.Length; i++)
                {
                    mesh.Falls.Add((fv[i], fr[i], fa[i], fp[i]));
                    mesh.Rings[fr[i]].Hang = fh[i];
                    mesh.Rings[fr[i]].Fall = ff[i];
                }
            }
            return mesh;
        }

        /// <summary>The neck's top's normals as the head's wall (basebody.js neckUnderHead's, slice G5a's): the golden's, put on the mesh's base skin.</summary>
        public static void NeckNormals(GFitBody fb, FitMesh mesh)
        {
            mesh.Base.NeckSources = GoldenBuf.I32s(fb.@base.neckSources);
            mesh.Base.NeckShares = GoldenBuf.F64s(fb.@base.neckShares);
            mesh.Base.NeckNormals = GoldenBuf.F64s(fb.@base.neckNormals);
        }

        /// <summary>What the finish reads beside the mesh, for a duel man: the loft's joints and frames from his record, his look and context, the rig's heat bones.</summary>
        public static FitFinishInputs FinishInputs(GFitBody fb, GArmBody ab, BaseRig rig, BodyRecord record)
        {
            FitFinishInputs.LoftJoints(record, rig, out D3[] points, out BoneFrame[] frames);
            return new FitFinishInputs
            {
                Frames = frames, Points = points, Look = PaintJson.Parse(ab.look), Faction = fb.clothContext.faction, Outfit = fb.clothContext.outfit,
                Tight = fb.tight, RibBand = fb.ribBand, HideCovered = fb.hideCovered, HeatBoneNames = FitFinishInputs.HeatNamesOf(rig), SkinRig = rig,
            };
        }
    }
}
