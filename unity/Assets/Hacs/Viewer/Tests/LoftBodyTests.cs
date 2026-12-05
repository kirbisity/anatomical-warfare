using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The lofted body against the JS (Tests/Golden/loftbody.json, written by unity/Tools~/golden/loftbody.mjs from src/loftbody.js, rig.js,
    /// crowdview.js on real bodies): the bind pose, the skin in full and a crowd's, the far body, the bones of recorded fights frame by frame,
    /// the skin posed by them, and a crowd man's stretched bone inverses. Counts, triangles and bones exactly; positions, normals and weights
    /// within 1e-5 (they come out the same to the bit; the tolerance is the slice's bar); bone frames within 1e-9 (V8's and .NET's sines
    /// and arctangents differ in the last bit).
    /// </summary>
    public class LoftBodyTests
    {
        private const float Tolerance = 1e-5f;

        [Serializable] private class Golden { public int version; public GBody[] bodies; public GPose[] poses; public GStretched[] stretched; }
        [Serializable] private class GBody { public string key, source; public GRecord record; public string bindPoints, bindFrames; public GMesh full, crowd; public GFar far; }
        [Serializable] private class GRecord { public int flags, template; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
        [Serializable] private class GMesh { public int vertices, triangles; public string positions, normals, indices, skinIndex, skinWeight; }
        [Serializable] private class GFar : GMesh { public string colour, colors, clusterOf; }
        [Serializable] private class GPose { public string body, mesh, replay; public int fighter; public GFrame[] frames; }
        [Serializable] private class GStretched { public string body, template, replay; public int fighter; public string inverses; public GFrame[] frames; }
        [Serializable] private class GFrame { public int frame; public string particles, bones, positions, normals, matrices; }

        private static Golden _golden;
        private static readonly Dictionary<string, BodyRecord> Records = new Dictionary<string, BodyRecord>();
        private static readonly Dictionary<string, LoftMesh> Full = new Dictionary<string, LoftMesh>(), Crowd = new Dictionary<string, LoftMesh>();

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load()
        {
            if (_golden != null) return _golden;
            _golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftbody.json")));
            foreach (GBody body in _golden.bodies) Records[body.key] = RecordOf(body.record);
            return _golden;
        }

        private static GBody Body(string key)
        {
            foreach (GBody body in Load().bodies) if (body.key == key) return body;
            throw new ArgumentException(key);
        }

        private static LoftMesh FullOf(string key) => Full.TryGetValue(key, out LoftMesh m) ? m : Full[key] = LoftBody.Build(Records[key], lowDetail: false);
        private static LoftMesh CrowdOf(string key) => Crowd.TryGetValue(key, out LoftMesh m) ? m : Crowd[key] = LoftBody.Build(Records[key], lowDetail: true);

        // ---- the golden's buffers

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        private static int[] U8s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o; }

        private static BodyRecord RecordOf(GRecord r)
        {
            var record = new BodyRecord { Flags = r.flags, HeightM = F64(r.heightM), NeckIndex = F64(r.neckIndex), BreastplateFrom = F64(r.breastplate[0]), BreastplateTo = F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = F64(r.segments[i]);
            return record;
        }

        private static double MaxDiff(float[] want, float[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++) most = Math.Max(most, Math.Abs((double)want[i] - got[i]));
            return most;
        }

        private static void Exactly(int[] want, int[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what + ": count");
            for (int i = 0; i < want.Length; i++) if (want[i] != got[i]) Assert.Fail(what + " differ at " + i + ": " + want[i] + " vs " + got[i]);
        }

        /// <summary>The largest bone-frame difference from the JS seen so far (printed by each pose test, so the docs can quote it).</summary>
        private static double MostBoneDiff;

        private static void FramesWithin(double[] want, BoneFrame[] frames, double within, string what)
        {
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                BoneFrame f = frames[bone];
                double[] got = { f.Origin.X, f.Origin.Y, f.Origin.Z, f.X.X, f.X.Y, f.X.Z, f.Y.X, f.Y.Y, f.Y.Z, f.Z.X, f.Z.Y, f.Z.Z, f.End.X, f.End.Y, f.End.Z };
                for (int k = 0; k < 15; k++)
                {
                    double d = Math.Abs(want[bone * 15 + k] - got[k]);
                    if (d > MostBoneDiff) MostBoneDiff = d;
                    Assert.AreEqual(want[bone * 15 + k], got[k], within, what + " bone " + Rig.Names[bone] + " value " + k);
                }
            }
        }

        private static void SameMesh(GMesh want, LoftMesh got, string what)
        {
            Assert.AreEqual(want.vertices, got.Vertices, what + ": vertices");
            Assert.AreEqual(want.triangles, got.Triangles, what + ": triangles");
            Exactly(U16s(want.indices), got.Indices, what + ": triangles' corners");
            Exactly(U8s(want.skinIndex), got.SkinIndex, what + ": bones");
            double p = MaxDiff(F32s(want.positions), got.Positions), n = MaxDiff(F32s(want.normals), got.Normals), w = MaxDiff(F32s(want.skinWeight), got.SkinWeight);
            TestContext.WriteLine(what + ": " + got.Vertices + " vertices, " + got.Triangles + " triangles; max diff positions " + p + ", normals " + n + ", weights " + w);
            Assert.LessOrEqual(p, Tolerance, what + ": positions");
            Assert.LessOrEqual(n, Tolerance, what + ": normals");
            Assert.LessOrEqual(w, Tolerance, what + ": weights");
        }

        private static IEnumerable<string> Keys()
        {
            foreach (GBody body in Load().bodies) yield return body.key;
        }

        // ---- the bind pose and the skins

        [TestCaseSource(nameof(Keys))]
        public void BindPoseIsTheJsOwn(string key)
        {
            GBody body = Body(key);
            D3[] points = Rig.BindPoints(Records[key]);
            double[] want = F64s(body.bindPoints);
            for (int p = 0; p < P.Count; p++)
            {
                Assert.AreEqual(want[p * 3], points[p].X, 0, key + " point " + p);
                Assert.AreEqual(want[p * 3 + 1], points[p].Y, 0, key + " point " + p);
                Assert.AreEqual(want[p * 3 + 2], points[p].Z, 0, key + " point " + p);
            }
            LoftMesh skin = body.full.vertices > 0 ? FullOf(key) : CrowdOf(key);
            FramesWithin(F64s(body.bindFrames), skin.BindFrames, 1e-12, key + " bind frames");
        }

        [TestCaseSource(nameof(Keys))]
        public void SkinsAreTheJsLoft(string key)
        {
            GBody body = Body(key);
            if (body.full.vertices > 0) SameMesh(body.full, FullOf(key), key + " in full");
            if (body.crowd.vertices > 0) SameMesh(body.crowd, CrowdOf(key), key + " in a crowd");
        }

        [TestCaseSource(nameof(Keys))]
        public void FarBodiesAreTheJsSimplified(string key)
        {
            GBody body = Body(key);
            if (body.far.vertices == 0) Assert.Pass(key + " is not drawn in a crowd here");
            FarMesh far = FarBody.Build(CrowdOf(key), F32s(body.far.colour));
            Assert.AreEqual(body.far.vertices, far.Vertices, key + " far vertices");
            Assert.AreEqual(body.far.triangles, far.Triangles, key + " far triangles");
            Exactly(U16s(body.far.indices), far.Indices, key + " far triangles' corners");
            Exactly(U16s(body.far.clusterOf), far.ClusterOf, key + " far clusters");
            Exactly(U8s(body.far.skinIndex), far.SkinIndex, key + " far bones");
            Assert.LessOrEqual(MaxDiff(F32s(body.far.positions), far.Positions), Tolerance, key + " far positions");
            Assert.LessOrEqual(MaxDiff(F32s(body.far.normals), far.Normals), Tolerance, key + " far normals");
            Assert.LessOrEqual(MaxDiff(F32s(body.far.skinWeight), far.SkinWeight), Tolerance, key + " far weights");
            Assert.LessOrEqual(MaxDiff(F32s(body.far.colors), far.Colors), 1e-6, key + " far colours");
            Assert.Less(far.Triangles, CrowdOf(key).Triangles / 2, "a far body is a fraction of the near one");
        }

        [Test]
        public void TheOutfitShapesTheSkin()
        {
            Load();
            // the starved man's rib rings, the corset's waist, the gloved forearm: each changes the loft as the JS's does (and the golden says so)
            Assert.Greater(FullOf("starved").Vertices, FullOf("boxer").Vertices, "a starved man's trunk has a ring on each rib and groove");
            Assert.AreEqual(Records["starved"].Flags & BodyRecord.Ribs, BodyRecord.Ribs);
            Assert.AreEqual(1007, CrowdOf("starved").Vertices, "not in a crowd");
            Assert.Greater(FullOf("sumo").Vertices, FullOf("boxer").Vertices, "a hanging belly lofts an apron's rings");
            Assert.IsTrue(Records["ladyAshford"].Has(BodyRecord.Corset));
            Assert.IsTrue(Records["boxer"].Has(BodyRecord.Gloved));
            Assert.IsTrue(Records["duel/0"].Has(BodyRecord.Breastplate), "the knight's plate");
        }

        // ---- posed by the recorded fights

        private static readonly Dictionary<string, RecordedJsFrames> Replays = new Dictionary<string, RecordedJsFrames>();

        private static RecordedJsFrames Replay(string key) =>
            Replays.TryGetValue(key, out RecordedJsFrames r) ? r : Replays[key] = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));

        private static IEnumerable<int> PoseIndices()
        {
            for (int i = 0; i < Load().poses.Length; i++) yield return i;
        }

        [TestCaseSource(nameof(PoseIndices))]
        public void PosedSkinsAreTheJsOwn(int index)
        {
            GPose pose = Load().poses[index];
            LoftMesh skin = pose.mesh == "full" ? FullOf(pose.body) : CrowdOf(pose.body);
            Posed(pose.body + " (" + pose.mesh + ") by " + pose.replay + "/" + pose.fighter, Records[pose.body], skin, Skinning.Inverses(skin.BindFrames), pose.replay, pose.fighter, pose.frames);
        }

        [Test]
        public void ACrowdManOnAnotherMansTemplateIsStretchedToHisBones()
        {
            foreach (GStretched s in Load().stretched)
            {
                BodyRecord own = Records[s.body];
                var ownFrames = new BoneFrame[Rig.BoneCount];
                new Rig(own).BoneFrames(Rig.BindPoints(own), ownFrames);
                LoftMesh template = CrowdOf(s.template);
                double[] inverses = Skinning.StretchedInverses(template.BindFrames, ownFrames, own.Lengths[BodyRecord.HeadRadius] / Records[s.template].Lengths[BodyRecord.HeadRadius]);
                double[] want = F64s(s.inverses);
                for (int i = 0; i < want.Length; i++) Assert.AreEqual(want[i], inverses[i], 1e-12, "inverse element " + i);
                Posed(s.body + " on " + s.template + "'s skin", own, template, inverses, s.replay, s.fighter, s.frames);
            }
        }

        /// <summary>Fighter <paramref name="fighter"/> of a replay read by the viewer's reader from frame 0, his bones carried frame to frame, against the golden's frames.</summary>
        private static void Posed(string what, BodyRecord body, LoftMesh skin, double[] inverses, string replay, int fighter, GFrame[] frames)
        {
            RecordedJsFrames source = Replay(replay);
            FrameBuffer buffer = source.CreateBuffer();
            var rig = new Rig(body);
            BoneFrame[] now = new BoneFrame[Rig.BoneCount], previous = new BoneFrame[Rig.BoneCount];
            bool started = false;
            var points = new D3[P.Count];
            var matrices = new float[Rig.BoneCount * Skinning.Floats];
            var scratch = new double[32];
            var positions = new float[skin.Vertices * 3];
            var normals = new float[skin.Vertices * 3];
            int last = 0;
            foreach (GFrame f in frames) last = Math.Max(last, f.frame);
            for (int frame = 0, next = 0; frame <= last; frame++)
            {
                source.ReadFrame(frame, buffer);
                // the reader's particles are in Unity's axes: z mirrored back to the JS's (exactly: a sign)
                for (int p = 0; p < P.Count; p++)
                {
                    int at = fighter * FrameBuffer.ParticleFloats + p * 3;
                    points[p] = new D3(buffer.Particles[at], buffer.Particles[at + 1], -buffer.Particles[at + 2]);
                }
                rig.BoneFrames(points, now);
                Rig.CoherentFrames(now, started ? previous : null);
                Array.Copy(now, previous, Rig.BoneCount);
                started = true;
                if (next >= frames.Length || frames[next].frame != frame) continue;
                GFrame want = frames[next++];
                double[] particles = F64s(want.particles);
                for (int p = 0; p < P.Count; p++)
                {
                    Assert.AreEqual(particles[p * 3], points[p].X, 0, what + " frame " + frame + " particle " + p);
                    Assert.AreEqual(particles[p * 3 + 1], points[p].Y, 0, what + " frame " + frame + " particle " + p);
                    Assert.AreEqual(particles[p * 3 + 2], points[p].Z, 0, what + " frame " + frame + " particle " + p);
                }
                FramesWithin(F64s(want.bones), now, 1e-9, what + " frame " + frame + " bones");
                Skinning.BoneMatrices(now, inverses, matrices, 0, scratch);
                Assert.LessOrEqual(MaxDiff(F32s(want.matrices), matrices), Tolerance, what + " frame " + frame + " skinning matrices");
                Skinning.Pose(skin.Positions, skin.Normals, skin.SkinIndex, skin.SkinWeight, skin.Vertices, matrices, 0, positions, normals);
                double dp = MaxDiff(F32s(want.positions), positions), dn = MaxDiff(F32s(want.normals), normals);
                TestContext.WriteLine(what + " frame " + frame + ": max diff positions " + dp + ", normals " + dn + "; largest bone-frame diff so far " + MostBoneDiff);
                Assert.LessOrEqual(dp, Tolerance, what + " frame " + frame + " positions");
                Assert.LessOrEqual(dn, Tolerance, what + " frame " + frame + " normals");
            }
        }

        // ---- the replays carry the same bodies

        [Test]
        public void TheReplaysRecordTheGoldenBodies()
        {
            int compared = 0;
            foreach (GBody body in Load().bodies)
            {
                int slash = body.key.IndexOf('/');
                if (slash < 0) continue;
                RecordedJsFrames replay = Replay(body.key.Substring(0, slash));
                FighterInfo info = replay.Fighter(int.Parse(body.key.Substring(slash + 1)));
                BodyRecord want = Records[body.key], got = info.Body;
                Assert.NotNull(got, body.key + ": a v2 or later replay records his body");
                Assert.AreEqual(want.Flags, got.Flags, body.key + " flags");
                Assert.AreEqual(body.record.template, info.Template, body.key + " template");
                Assert.AreEqual(want.HeightM, got.HeightM, 0, body.key);
                Assert.AreEqual(want.NeckIndex, got.NeckIndex, 0, body.key);
                Assert.AreEqual(want.BreastplateFrom, got.BreastplateFrom, 0, body.key);
                Assert.AreEqual(want.BreastplateTo, got.BreastplateTo, 0, body.key);
                CollectionAssert.AreEqual(want.Lengths, got.Lengths, body.key + " lengths");
                CollectionAssert.AreEqual(want.Segments, got.Segments, body.key + " segments");
                compared++;
            }
            Assert.AreEqual(7, compared);
        }

        // ---- the Unity mesh: mirrored, and still facing out

        [Test]
        public void TheViewerShadersCompile()
        {
            // (an imported shader with errors is still found by name, and draws nothing: Shader.Find alone does not say)
            foreach (string name in new[] { BattleViewer.InstancedShader, BattleViewer.SkinnedShader })
            {
                Shader shader = Shader.Find(name);
                Assert.NotNull(shader, name);
                var errors = new System.Text.StringBuilder();
                foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errors.Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append('\n');
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), name + ":\n" + errors);
            }
        }

        [Test]
        public void TheUnityMeshFacesOutAfterTheMirror()
        {
            Load();
            LoftMesh skin = FullOf("duel/0");
            Mesh mesh = BodyMeshes.Of(skin, "test");
            try
            {
                Vector3[] points = mesh.vertices, normals = mesh.normals;
                int[] triangles = mesh.triangles;
                Assert.AreEqual(skin.Indices.Length, triangles.Length);
                Assert.AreEqual(-skin.Positions[2], points[0].z, 0, "z mirrored");
                int outward = 0;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                    // Unity's front face: clockwise seen from outside, its outward normal (b - a) x (c - a); the lofted normals point out
                    Vector3 face = Vector3.Cross(b - a, c - a);
                    Vector3 mean = normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]];
                    if (Vector3.Dot(face, mean) > 0) outward++;
                }
                Assert.Greater(outward, triangles.Length / 3 * 0.99, "the triangles face the way their normals do: out");
                var uv = new List<Vector4>();
                mesh.GetUVs(2, uv);
                Assert.AreEqual(skin.SkinIndex[0], (int)uv[0].x, "the bones in uv2");
                mesh.GetUVs(3, uv);
                Assert.AreEqual(skin.SkinWeight[0], uv[0].x, 0, "the weights in uv3");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        // ---- per frame: nothing allocated

        /// <summary>
        /// The real <see cref="BodyRenderer.Draw"/> on a built renderer: each man's particles read, his bones framed and coherent, his skinning rows
        /// written, his draw chosen and the instanced calls counted, for 200 frames, allocate nothing. Under -nographics (the null device) the renderer
        /// has no ComputeBuffer, and Flush does not call Graphics.DrawMeshInstanced: that tail (the buffer upload, the property block, the draw call)
        /// cannot run here and is covered only by the captures and the bench.
        /// </summary>
        [Test]
        public void PosingAManAllocatesNothing()
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Inconclusive("needs the null graphics device (-nographics): with a device Draw would draw");
            RecordedJsFrames source = Replay("duel");
            var bodies = new BodyRenderer(null);
            var cameraObject = new GameObject("test camera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = OrbitRig.FieldOfView;
                camera.aspect = 16f / 9f;
                bodies.Build(source);
                FrameBuffer frame = source.CreateBuffer();
                source.ReadFrame(0, frame);
                camera.transform.position = frame.Particle(0, P.Pelvis) + new Vector3(0, 2, -6);
                camera.transform.LookAt(frame.Particle(0, P.Pelvis));
                bodies.Draw(source, frame, camera);
                Assert.Greater(bodies.Calls, 0, "the null path still counts its calls");
                long before = GC.GetAllocatedBytesForCurrentThread();
                int posed = 0;
                for (int f = 1; f < 200; f++)
                {
                    source.ReadFrame(f, frame);
                    bodies.Draw(source, frame, camera);
                    posed += bodies.PosedMen;
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.Greater(posed, 0, "men were posed");
                Assert.AreEqual(0, allocated, "two hundred frames of Draw allocate nothing");
            }
            finally
            {
                bodies.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
