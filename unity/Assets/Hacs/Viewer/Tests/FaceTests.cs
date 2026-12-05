using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The heads against the JS (Tests/Golden/head.json, written by unity/Tools~/golden/head.mjs from src/facemorph.js, facebases.js, faceheads.js,
    /// headlattice.js, photohair.js, photoface.js and basebody.js on the men of the recorded pilot fights and named edge cases). Counts and index
    /// lists exact (an index list by its length and FNV-1a hash); positions, normals, tangents and colours within 1e-5 (the bar; the numbers printed
    /// say how near they come, and how many are bit for bit the JS's).
    /// </summary>
    public class FaceTests
    {
        private const double Tolerance = 1e-5;

        // ---- the golden's shape (JsonUtility: no arrays of arrays, no nulls)
        [Serializable] private class Golden { public GMorph morph; public GBases bases; public GLattice lattice; public GHead[] heads; public GJaw jaw; public GScalp[] scalps; public GCovers covers; public GPainted[] painted; public GCast[] casts; }
        [Serializable] private class GMorph { public GMorphWeights[] weights; public string points; public GMorphSet[] sets; }
        [Serializable] private class GMorphWeights { public string key; public bool female; public string inputs, weights; }
        [Serializable] private class GMorphSet { public string weights, moved, marks; }
        [Serializable] private class GBases { public string[] names; public GBaseSet[] sets; public GShape[] shapes; public GResidual[] residuals; }
        [Serializable] private class GBaseSet { public string id; public bool female; public string weights; }
        [Serializable] private class GShape { public string faceId, set; public bool female; public string weights, residual, relief; }
        [Serializable] private class GResidual { public string id; public bool has; public int count; public long hash; public string data; }
        [Serializable] private class GList { public int count; public long hash; }
        [Serializable] private class GLattice
        {
            public string dus; public GMirror mirror; public GShares[] shares; public GLip[] lips; public GThinned[] thinned; public int[] thinnedSmall;
            public GIndices[] indices; public int[] indicesSmall; public GGrid grid; public GLift[] lifts; public GTable[] tables;
        }
        [Serializable] private class GMirror { public int rows, columns; public string whole; }
        [Serializable] private class GShares { public string weights; public bool given; public string male, female; }
        [Serializable] private class GLip { public string mouth; public int[] rows; }
        [Serializable] private class GThinned { public int rows, stride, step; public int[] keep; public int count; public long hash; }
        [Serializable] private class GIndices { public int rows, stride, count; public long hash; }
        [Serializable] private class GGrid { public int rows, stride; public string points, normals, tangents; }
        [Serializable] private class GLift { public string from, to, lift; public int count; }
        [Serializable] private class GTable { public string sex; public int @base; public string points; }
        [Serializable]
        private class GHead
        {
            public string key; public bool female, coarse; public int step; public string radius, jitter; public bool hasWeights; public string weights, residual; public bool hasMorph; public string morph;
            public int vertices, stride; public GList indices, far; public string scalars, positions, uvs, normals, tangents, colors;
        }
        [Serializable] private class GJaw { public string angles; public GJawLine[] lines; }
        [Serializable] private class GJawLine { public bool female, hasMorph; public string morph, line; }
        [Serializable] private class GScalp { public string style; public bool female; public string age, seed, length, shaved, stubble, scalp; }
        [Serializable] private class GCovers { public string points; public GCoverScalp[] scalps; }
        [Serializable] private class GCoverScalp { public string style; public bool female; public string age, seed, cover; }
        [Serializable] private class GPainted { public string key; public int vertices; public string scalp, colours; }
        [Serializable]
        private class GCast
        {
            public string key; public bool female; public string radius, helm; public int helmFlags; public string morph; public bool hasCast; public int face; public string faceId;
            public long[] colours; public string numbers, hairStyle, facialHair, hairLength, hairScalp;
        }

        private static Golden _golden;
        private static FaceData _data;

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load()
        {
            if (_golden != null) return _golden;
            _data = FaceData.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-faces.bytes")));
            _golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "head.json")));
            return _golden;
        }

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }

        private static long Fnv(int[] indices)
        {
            uint hash = 0x811c9dc5;
            foreach (int index in indices)
            {
                for (int shift = 0; shift < 32; shift += 8) { hash ^= (uint)((index >> shift) & 255); hash = unchecked(hash * 0x01000193); }
            }
            return hash;
        }

        private static long FnvBits(float[] values)
        {
            var ints = new int[values.Length];
            for (int i = 0; i < values.Length; i++) ints[i] = BitConverter.SingleToInt32Bits(values[i]);
            return Fnv(ints);
        }

        /// <summary>The largest difference, and how many are the same bit for bit.</summary>
        private static double Near(string what, double[] want, double[] got, double tolerance)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": lengths");
            double most = 0;
            int exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Math.Abs(want[i] - got[i]);
                if (double.IsNaN(d)) { if (double.IsNaN(want[i]) && double.IsNaN(got[i])) { exact++; continue; } d = double.PositiveInfinity; }
                if (BitConverter.DoubleToInt64Bits(want[i]) == BitConverter.DoubleToInt64Bits(got[i])) exact++;
                most = Math.Max(most, d);
            }
            TestContext.WriteLine(what + ": max diff " + most + ", " + exact + "/" + want.Length + " exact");
            Assert.LessOrEqual(most, tolerance, what);
            return most;
        }

        private static double Near(string what, float[] want, float[] got, double tolerance) => Near(what, Widen(want), Widen(got), tolerance);
        private static double[] Widen(float[] a) { var o = new double[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = a[i]; return o; }
        private static double[] Narrow(double[] a) { var o = new double[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = (float)a[i]; return o; }

        private static MorphWeights WeightsOf(double[] w, bool female = false) => new MorphWeights { Gaunt = w[0], Full = w[1], Defined = w[2], Square = w[3], Sag = w[4], Female = female };

        // ---- facemorph

        [Test]
        public void MorphWeightsAreTheJsOwn()
        {
            Golden g = Load();
            double most = 0;
            foreach (GMorphWeights c in g.morph.weights)
            {
                MorphWeights w = FaceMorph.Weights(c.female, F64s(c.inputs));
                most = Math.Max(most, Near(c.key + " morph weights", F64s(c.weights), new[] { w.Gaunt, w.Full, w.Defined, w.Square, w.Sag }, 1e-12));
            }
            TestContext.WriteLine("morph weights, " + g.morph.weights.Length + " bodies: max diff " + most);
        }

        [Test]
        public void MorphedPointsAndMarksAreTheJsOwn()
        {
            Golden g = Load();
            double[] points = F64s(g.morph.points);
            int n = points.Length / 3;
            foreach (GMorphSet s in g.morph.sets)
            {
                MorphWeights w = WeightsOf(F64s(s.weights));
                var moved = new double[n * 3];
                var marks = new double[n * 3];
                for (int k = 0; k < n; k++)
                {
                    FaceMorph.HeadPoint(points[k * 3], points[k * 3 + 1], points[k * 3 + 2], w, out moved[k * 3], out moved[k * 3 + 1], out moved[k * 3 + 2]);
                    FaceMorph.Marks(points[k * 3], points[k * 3 + 1], points[k * 3 + 2], w, out marks[k * 3], out marks[k * 3 + 1], out marks[k * 3 + 2]);
                }
                Near("morphHeadPoint " + s.weights.Substring(0, 8), F64s(s.moved), moved, 1e-12);
                Near("faceMarks " + s.weights.Substring(0, 8), F64s(s.marks), marks, 1e-12);
            }
        }

        // ---- facebases and faceheads

        [Test]
        public void BaseWeightsAreTheJsOwn()
        {
            Golden g = Load();
            CollectionAssert.AreEqual(g.bases.names, _data.Bases, "the bases");
            foreach (GBaseSet s in g.bases.sets) Near("baseWeightsFor " + s.id + (s.female ? " f" : " m"), F64s(s.weights), FaceBases.WeightsFor(_data, s.id, s.female), 1e-15);
        }

        [Test]
        public void ShapesForCastAreTheJsOwn()
        {
            Golden g = Load();
            Assert.AreEqual(_data.FaceIds.Length, g.bases.shapes.Length, "every face of the manifest");
            foreach (GShape s in g.bases.shapes)
            {
                HeadShape shape = FaceBases.ShapeForCast(_data, s.set, s.faceId, s.female);
                Assert.AreEqual(s.set, shape.Set, s.faceId + " set");
                Assert.AreEqual(s.residual, shape.Residual ?? "", s.faceId + " residual");
                Assert.AreEqual(s.relief, shape.Relief, s.faceId + " relief");
                Near("shapeForCast " + s.faceId, F64s(s.weights), shape.Weights, 1e-15);
            }
        }

        [Test]
        public void FaceHeadResidualsAreTheJsOwn()
        {
            Golden g = Load();
            int whole = 0;
            foreach (GResidual r in g.bases.residuals)
            {
                float[] got = FaceBases.Residual(_data, r.id);
                Assert.AreEqual(r.has, got != null, r.id + ": has a head of its own");
                if (!r.has) continue;
                Assert.AreEqual(r.count, got.Length, r.id + " length");
                Assert.AreEqual(r.hash, FnvBits(got), r.id + " bits");
                if (!string.IsNullOrEmpty(r.data)) { Near(r.id + " residual", F32s(r.data), got, 0); whole++; }
            }
            Assert.GreaterOrEqual(whole, 2);
        }

        // ---- the lattice's functions

        [Test]
        public void LatticeFunctionsAreTheJsOwn()
        {
            Golden g = Load();
            GLattice l = g.lattice;
            Near("mirrorShares", F64s(l.dus), HeadLattice.MirrorShares(_data.Lattices[0].Dus), 0);
            // mirrorLattice: the golden's half is built here as the script builds it
            int rows = l.mirror.rows, columns = l.mirror.columns;
            var half = new double[rows * columns * 3];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    half[(row * columns + column) * 3] = row * 0.31 + column * 0.07;
                    half[(row * columns + column) * 3 + 1] = row - column * 0.5 + 0.1;
                    half[(row * columns + column) * 3 + 2] = 0.2 * column + 0.01 * row;
                }
            Near("mirrorLattice", F64s(l.mirror.whole), HeadLattice.MirrorLattice(half, rows, columns), 0);
            foreach (GShares s in l.shares)
            {
                double[] weights = s.given ? F64s(s.weights) : null;
                Near("latticeShares male", F64s(s.male), HeadLattice.LatticeShares(_data, _data.Lattices[0], weights), 1e-15);
                Near("latticeShares female", F64s(s.female), HeadLattice.LatticeShares(_data, _data.Lattices[1], weights), 1e-15);
            }
            foreach (GLip lip in l.lips)
            {
                HeadLattice.LipRows(_data.Lattices[0].Rows, F64(lip.mouth), out int upper, out int lower);
                Assert.AreEqual(lip.rows[0], upper, "lip rows " + lip.mouth);
                Assert.AreEqual(lip.rows[1], lower, "lip rows " + lip.mouth);
            }
            foreach (GThinned t in l.thinned)
            {
                int[] got = HeadLattice.ThinnedIndices(t.rows, t.stride, t.step, t.keep);
                Assert.AreEqual(t.count, got.Length, "thinnedIndices " + t.rows + "x" + t.stride + "/" + t.step + ": count");
                Assert.AreEqual(t.hash, Fnv(got), "thinnedIndices " + t.rows + "x" + t.stride + "/" + t.step + ": indices");
            }
            CollectionAssert.AreEqual(l.thinnedSmall, HeadLattice.ThinnedIndices(10, 13, 2, new[] { 5 }), "thinnedIndices (10, 13, 2, [5])");
            foreach (GIndices i in l.indices)
            {
                int[] got = HeadLattice.LatticeIndices(i.rows, i.stride);
                Assert.AreEqual(i.count, got.Length, "latticeIndices count");
                Assert.AreEqual(i.hash, Fnv(got), "latticeIndices " + i.rows + "x" + i.stride);
            }
            CollectionAssert.AreEqual(l.indicesSmall, HeadLattice.LatticeIndices(6, 9), "latticeIndices (6, 9)");
        }

        [Test]
        public void GridNormalsAndTangentsAreTheJsOwn()
        {
            GGrid grid = Load().lattice.grid;
            double[] points = F64s(grid.points);
            float[] normals = HeadLattice.GridNormals(points, grid.rows, grid.stride);
            Near("gridNormals", F32s(grid.normals), normals, 1e-6);
            Near("gridTangents", F32s(grid.tangents), HeadLattice.GridTangents(points, normals, grid.rows, grid.stride), 1e-6);
        }

        [Test]
        public void GroundLiftAndTablePointsAreTheJsOwn()
        {
            GLattice l = Load().lattice;
            foreach (GLift lift in l.lifts)
                Near("groundLift " + lift.count, F32s(lift.lift), HeadLattice.GroundLift(F64s(lift.from), F64s(lift.to), _data.Polars, _data.Azimuths), 1e-6);
            foreach (GTable t in l.tables)
            {
                double[] want = F64s(t.points);
                float[] table = _data.Lattices[t.sex == "male" ? 0 : 1].Table[t.@base];
                var got = new double[want.Length];
                int k = 0;
                foreach (double[] d in Directions())
                {
                    HeadLattice.TablePoint(table, _data.Polars, _data.Azimuths, d[0], d[1], d[2], out got[k * 3], out got[k * 3 + 1], out got[k * 3 + 2]);
                    k++;
                }
                Near("tablePoint " + t.sex + " " + t.@base, want, got, 1e-12);
            }
        }

        /// <summary>The golden's directions (head.mjs: a stream of its own, then fixed ones), rebuilt here.</summary>
        private static System.Collections.Generic.IEnumerable<double[]> Directions()
        {
            uint state = 99;
            double Next() { state = unchecked(state * 1664525u + 1013904223u); return state / 4294967296.0; }
            for (int k = 0; k < 60; k++) yield return new[] { Next() * 2 - 1, Next() * 2 - 1, Next() * 2 - 1 };
            yield return new double[] { 1, 0, 0 }; yield return new double[] { 0, 1, 0 }; yield return new double[] { 0, -1, 0 }; yield return new double[] { 0, 0, 1 };
            yield return new double[] { 0, 0, -1 }; yield return new double[] { -1, 0, 0 }; yield return new double[] { 0, 0, 0 }; yield return new double[] { 3, -2, 0.5 };
        }

        // ---- the heads

        private static LatticeHead BuildHead(GHead c)
        {
            float[] residual = string.IsNullOrEmpty(c.residual) ? null : FaceBases.Residual(_data, c.residual);
            MorphWeights? morph = c.hasMorph ? WeightsOf(F64s(c.morph), c.female) : (MorphWeights?)null;
            return HeadLattice.Build(_data, F64s(c.radius)[0], morph, c.hasWeights ? F64s(c.weights) : null, residual, F64s(c.jitter), c.coarse, c.female);
        }

        [Test]
        public void LatticeHeadsAreTheJsOwn()
        {
            Golden g = Load();
            // (The jaw lines are kept by key, so the heads are built from none and in the golden's order.)
            HeadJaw.Forget();
            double worstPosition = 0, worstNormal = 0, worstTangent = 0, worstColour = 0;
            long exactPositions = 0, positions = 0;
            foreach (GHead c in g.heads)
            {
                LatticeHead head = BuildHead(c);
                Assert.AreEqual(c.vertices, head.Vertices, c.key + ": vertices");
                Assert.AreEqual(c.stride, head.Stride, c.key + ": stride");
                Assert.AreEqual(c.indices.count, head.Indices.Length, c.key + ": triangle corners");
                Assert.AreEqual(c.indices.hash, Fnv(head.Indices), c.key + ": triangles");
                if (c.far.count < 0) Assert.IsNull(head.FarIndices, c.key + ": no far triangles");
                else
                {
                    Assert.AreEqual(c.far.count, head.FarIndices.Length, c.key + ": far corners");
                    Assert.AreEqual(c.far.hash, Fnv(head.FarIndices), c.key + ": far triangles");
                }
                double[] scalars = F64s(c.scalars);
                Assert.AreEqual(scalars[0], head.MouthY, 1e-12, c.key + ": mouthY");
                Assert.AreEqual(scalars[1], head.EarZ, 1e-12, c.key + ": earZ");
                float[] position = F32s(c.positions);
                var got = Narrow(head.Positions);
                double most = Near(c.key + " positions", Widen(position), got, Tolerance);
                worstPosition = Math.Max(worstPosition, most);
                for (int i = 0; i < position.Length; i++) { positions++; if (BitConverter.SingleToInt32Bits(position[i]) == BitConverter.SingleToInt32Bits((float)got[i])) exactPositions++; }
                // the sampled vertices (every step-th: all, for a head written whole)
                int n = (head.Vertices + c.step - 1) / c.step;
                float[] normals = F32s(c.normals), tangents = F32s(c.tangents), colours = F32s(c.colors);
                double[] uvs = F64s(c.uvs);
                Assert.AreEqual(n * 3, normals.Length, c.key + ": sample size");
                var gotN = new float[n * 3]; var gotT = new float[n * 4]; var gotC = new float[n * 3]; var gotU = new double[n * 2];
                for (int s = 0, v = 0; v < head.Vertices; s++, v += c.step)
                {
                    for (int a = 0; a < 3; a++) { gotN[s * 3 + a] = head.Normals[v * 3 + a]; gotC[s * 3 + a] = (float)head.Colors[v * 3 + a]; }
                    for (int a = 0; a < 4; a++) gotT[s * 4 + a] = head.Tangents[v * 4 + a];
                    gotU[s * 2] = head.Uvs[v * 2]; gotU[s * 2 + 1] = head.Uvs[v * 2 + 1];
                }
                worstNormal = Math.Max(worstNormal, Near(c.key + " normals", normals, gotN, Tolerance));
                worstTangent = Math.Max(worstTangent, Near(c.key + " tangents", tangents, gotT, Tolerance));
                worstColour = Math.Max(worstColour, Near(c.key + " colours", colours, gotC, Tolerance));
                Near(c.key + " uvs", uvs, gotU, 0);
            }
            TestContext.WriteLine("lattice heads (" + g.heads.Length + "): max diff positions " + worstPosition + " (" + exactPositions + "/" + positions + " bit for bit), normals " + worstNormal + ", tangents " + worstTangent + ", colours " + worstColour);
        }

        [Test]
        public void JawLinesAreTheJsOwnAndKeptByKey()
        {
            Golden g = Load();
            double[] angles = F64s(g.jaw.angles);
            HeadJaw.Forget();
            // (The head cases asked first, in the golden's order, then the extras: the second of the pair with one key gets the first's line, as in the JS.)
            foreach (GJawLine l in g.jaw.lines)
            {
                HeadJaw jaw = HeadJaw.Of(_data, l.female, l.hasMorph ? WeightsOf(F64s(l.morph), l.female) : (MorphWeights?)null);
                var got = new double[angles.Length * 5];
                for (int k = 0; k < angles.Length; k++)
                {
                    JawPoint p = jaw.At(angles[k]);
                    got[k * 5] = p.Y; got[k * 5 + 1] = p.R; got[k * 5 + 2] = p.Fill; got[k * 5 + 3] = p.Slope; got[k * 5 + 4] = p.Wall;
                }
                Near("headJawLine " + (l.female ? "f " : "m ") + l.morph.Substring(0, 6), F64s(l.line), got, 1e-12);
            }
        }

        // ---- the scalp and the painting

        [Test]
        public void ScalpsAreTheJsOwn()
        {
            Golden g = Load();
            foreach (GScalp s in g.scalps)
            {
                Scalp scalp = HeadPaint.ScalpOf(s.length, s.shaved, F64(s.stubble), s.female, F64(s.age), new HeadPaint.Draws(F64(s.seed)));
                Near("photoScalp " + s.style + (s.female ? " f " : " m ") + s.age.Substring(0, 2), F64s(s.scalp), new[] { scalp.Hairline, scalp.Temple, scalp.Sideburn, scalp.Nape, scalp.Density, scalp.Crown, scalp.Seed }, 1e-12);
            }
            double[] points = F64s(g.covers.points);
            foreach (GCoverScalp c in g.covers.scalps)
            {
                GScalp s = Array.Find(g.scalps, x => x.style == c.style && x.female == c.female && x.age == c.age && x.seed == c.seed);
                Scalp scalp = HeadPaint.ScalpOf(s.length, s.shaved, F64(s.stubble), s.female, F64(s.age), new HeadPaint.Draws(F64(s.seed)));
                var got = new double[points.Length / 2];
                for (int k = 0; k < got.Length; k++) got[k] = HeadPaint.Cover(points[k * 2], points[k * 2 + 1], scalp);
                Near("scalpCover " + c.style, F64s(c.cover), got, 1e-12);
            }
        }

        private static FaceRecord RecordOf(GCast c)
        {
            double[] numbers = c.hasCast ? F64s(c.numbers) : null;
            var record = new FaceRecord { HelmKind = c.helm, HelmFlags = c.helmFlags };
            double[] morph = F64s(c.morph);
            for (int k = 0; k < 6; k++) record.Morph[k] = morph[k];
            if (!c.hasCast) return record;
            var cast = new FaceCast
            {
                Face = c.face, FaceId = c.faceId, Skin = Argb(c.colours[0]), Hair = Argb(c.colours[1]), Paint = Argb(c.colours[2]), Age = numbers[9], HairStubble = numbers[10],
                HairStyle = c.hairStyle, FacialHair = c.facialHair, HairLength = c.hairLength, HairScalp = c.hairScalp,
            };
            for (int k = 0; k < 3; k++) cast.Jitter[k] = numbers[k];
            for (int k = 0; k < 6; k++) cast.Detail[k] = numbers[3 + k];
            record.Cast = cast;
            return record;
        }

        private static int Pack(Color32 c) => (c.a << 24) | (c.r << 16) | (c.g << 8) | c.b;
        private static Color32 Argb(long v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24));

        [Test]
        public void PaintedCrowdHeadsAreTheJsOwn()
        {
            Golden g = Load();
            foreach (GPainted p in g.painted)
            {
                GCast c = Array.Find(g.casts, x => x.key == p.key);
                HeadJaw.Forget();
                HeadGeometry head = HeadGeometries.Build(_data, RecordOf(c), c.female, F64s(c.radius)[0], true);
                Assert.AreEqual(p.vertices, head.SkullVertices, p.key + ": vertices");
                var got = new float[p.vertices * 3];
                Array.Copy(head.Colours, got, got.Length);
                Near(p.key + " painted colours", F32s(p.colours), got, Tolerance);
                double[] scalp = F64s(p.scalp);
                Assert.AreEqual(scalp[0], head.Scalp.Hairline, 1e-12, p.key + " hairline");
                Assert.AreEqual(scalp[6], head.Scalp.Seed, 1e-12, p.key + " seed");
            }
        }

        // ---- the casts: what the replays record

        [Test]
        public void ThePilotReplaysRecordTheGoldenCasts()
        {
            Golden g = Load();
            int compared = 0;
            foreach (GCast c in g.casts)
            {
                int slash = c.key.IndexOf('/');
                if (slash < 0) continue;
                string fight = c.key.Substring(0, slash);
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", fight + ".bytes"));
                FaceRecord got = replay.Fighter(int.Parse(c.key.Substring(slash + 1))).Body.Face;
                Assert.NotNull(got, c.key + ": a v7 replay records his face");
                FaceRecord want = RecordOf(c);
                Assert.AreEqual(want.HelmKind, got.HelmKind, c.key);
                Assert.AreEqual(want.HelmFlags, got.HelmFlags, c.key);
                CollectionAssert.AreEqual(want.Morph, got.Morph, c.key + " morph");
                Assert.AreEqual(want.Cast != null, got.Cast != null, c.key + " cast");
                if (want.Cast != null)
                {
                    Assert.AreEqual(want.Cast.Face, got.Cast.Face, c.key);
                    Assert.AreEqual(Pack(want.Cast.Skin), Pack(got.Cast.Skin), c.key + " skin");
                    Assert.AreEqual(Pack(want.Cast.Hair), Pack(got.Cast.Hair), c.key + " hair");
                    Assert.AreEqual(Pack(want.Cast.Paint), Pack(got.Cast.Paint), c.key + " paint");
                    CollectionAssert.AreEqual(want.Cast.Jitter, got.Cast.Jitter, c.key);
                    CollectionAssert.AreEqual(want.Cast.Detail, got.Cast.Detail, c.key);
                    Assert.AreEqual(want.Cast.Age, got.Cast.Age, c.key);
                    Assert.AreEqual(want.Cast.HairStyle, got.Cast.HairStyle, c.key);
                    Assert.AreEqual(want.Cast.FacialHair, got.Cast.FacialHair, c.key);
                    Assert.AreEqual(want.Cast.HairLength, got.Cast.HairLength, c.key);
                    Assert.AreEqual(want.Cast.HairScalp, got.Cast.HairScalp, c.key);
                    Assert.AreEqual(want.Cast.HairStubble, got.Cast.HairStubble, c.key);
                    Assert.AreEqual(Pack(want.Cast.Skin), Pack(replay.Fighter(int.Parse(c.key.Substring(slash + 1))).Skin), c.key + ": his body is drawn in the cast's skin");
                    Assert.AreEqual(_data.FaceIds[got.Cast.Face], c.faceId, c.key + " face id");
                }
                compared++;
            }
            Assert.AreEqual(70, compared);
        }
    }
}
