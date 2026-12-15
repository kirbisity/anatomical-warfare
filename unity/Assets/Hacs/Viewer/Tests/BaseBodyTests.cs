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
    /// The base body against the JS (Tests/Golden/basebody.json, written by unity/Tools~/golden/basebody.mjs from src/loftbody.js and
    /// src/basebody.js on the men of the recorded pilot fights and named roster men): the joints the skin is bound to, the bind frames, and the
    /// skin's drawn points, normals, bones and weights. The triangles are the baked sex's (the golden writes them once, after checking each man's);
    /// bone indices exactly; positions, normals and weights within 1e-5 (the bar; the numbers printed say how near they come).
    /// </summary>
    public class BaseBodyTests
    {
        private const float Tolerance = 1e-5f;

        [Serializable] private class Golden { public int version; public GTopology topology; public GBody[] bodies; public GNeck[] neckJoin; }
        [Serializable] private class GNeck { public string key; public bool female; public string morph, changed, positions, normals; }
        [Serializable] private class GTopology { public GSex male, female; }
        [Serializable] private class GSex { public string indices, uvs; }
        [Serializable] private class GBody
        {
            public string key, source, sex;
            public GRecord record;
            public GBase @base;
            public GJoints joints;
            public GExtras extras;
            public string bindFrames, positions, normals, skinIndex, skinWeight;
            public int vertices;
        }
        [Serializable] private class GRecord { public int flags, template; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
        [Serializable] private class GBase { public string scalars, rings; }
        [Serializable] private class GJoints { public string loft, skin, bind, reach; }
        [Serializable] private class GExtras { public string gameHead, boundNeck, boundHead; }

        private static Golden _golden;
        private static BaseRig[] _rigs;
        private static readonly Dictionary<string, BodyRecord> Records = new Dictionary<string, BodyRecord>();
        private static readonly Dictionary<string, LoftMesh> Meshes = new Dictionary<string, LoftMesh>();

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load()
        {
            if (_golden != null) return _golden;
            _rigs = BaseRig.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-basebody.bytes")));
            _golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "basebody.json")));
            foreach (GBody body in _golden.bodies) Records[body.key] = RecordOf(body);
            return _golden;
        }

        private static GBody Body(string key)
        {
            foreach (GBody body in Load().bodies) if (body.key == key) return body;
            throw new ArgumentException(key);
        }

        private static BaseRig RigOf(GBody body) => _rigs[body.sex == "female" ? 1 : 0];
        private static LoftMesh MeshOf(string key) => Meshes.TryGetValue(key, out LoftMesh m) ? m : Meshes[key] = BaseBody.Build(Records[key], RigOf(Body(key)));

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        private static int[] U8s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o; }

        private static BodyRecord RecordOf(GBody g)
        {
            GRecord r = g.record;
            var record = new BodyRecord { Flags = r.flags, HeightM = F64(r.heightM), NeckIndex = F64(r.neckIndex), BreastplateFrom = F64(r.breastplate[0]), BreastplateTo = F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = F64(r.segments[i]);
            var b = new BaseRecord();
            b.SetScalars(F64s(g.@base.scalars));
            double[] rings = F64s(g.@base.rings);
            Array.Copy(rings, b.Rings, rings.Length);
            record.Base = b;
            return record;
        }

        private static IEnumerable<string> Keys()
        {
            foreach (GBody body in Load().bodies) yield return body.key;
        }

        private static double MaxDiff(float[] want, float[] got, out int exact)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Math.Abs((double)want[i] - got[i]);
                if (d == 0) exact++;
                most = Math.Max(most, d);
            }
            return most;
        }

        // ---- the baked data

        [Test]
        public void TheBakedMeshesAreTheTwoSexes()
        {
            Load();
            Assert.AreEqual(2, _rigs.Length);
            Assert.AreEqual(4340, _rigs[0].Sources, "the man's points to place");
            Assert.AreEqual(5119, _rigs[0].Render, "the man's drawn points");
            Assert.AreEqual(4280, _rigs[1].Sources, "the woman's");
            Assert.AreEqual(4993, _rigs[1].Render);
            Assert.AreEqual(1.782, _rigs[0].Height, 1e-12);
            Assert.AreEqual(1.6632, _rigs[1].Height, 1e-12);
            Assert.AreEqual(_rigs[0].Render, _rigs[0].Ranges[19], "the last part ends at the last drawn point");
        }

        // ---- the joints and the skin

        [TestCaseSource(nameof(Keys))]
        public void JointsAreTheJsOwn(string key)
        {
            GBody g = Body(key);
            BodyRecord body = Records[key];
            BaseRecord rec = body.Base;
            BaseBody.BindJoints joints = BaseBody.BindJointsOf(RigOf(g), Rig.BindPoints(body), body.HeightM, rec.Apart, rec.WristToFist);
            void Same(string what, string b64, D3[] got)
            {
                double[] want = F64s(b64);
                double most = 0;
                for (int p = 0; p < P.Count; p++)
                {
                    most = Math.Max(most, Math.Abs(want[p * 3] - got[p].X));
                    most = Math.Max(most, Math.Abs(want[p * 3 + 1] - got[p].Y));
                    most = Math.Max(most, Math.Abs(want[p * 3 + 2] - got[p].Z));
                }
                TestContext.WriteLine(key + " " + what + " joints: max diff " + most);
                Assert.LessOrEqual(most, 1e-12, key + " " + what + " joints");
            }
            Same("loft", g.joints.loft, joints.Loft);
            Same("skin", g.joints.skin, joints.Skin);
            Same("bind", g.joints.bind, joints.Bind);
            double[] reach = F64s(g.joints.reach);
            Assert.AreEqual(reach[0], joints.Extra[0], 1e-12, "left forearm's reach");
            Assert.AreEqual(reach[1], joints.Extra[1], 1e-12, "right forearm's reach");
            Assert.AreEqual(reach[2], joints.Within[0], 1e-12, "left upper arm's");
            Assert.AreEqual(reach[3], joints.Within[1], 1e-12, "right upper arm's");
            double[] head = F64s(g.extras.gameHead), neck = F64s(g.extras.boundNeck), bound = F64s(g.extras.boundHead);
            Assert.AreEqual(head[1], joints.GameHead.Y, 1e-12);
            Assert.AreEqual(neck[1], joints.BoundNeck.Y, 1e-12);
            Assert.AreEqual(bound[1], joints.BoundHead.Y, 1e-12);
        }

        [TestCaseSource(nameof(Keys))]
        public void SkinIsTheJsBaseBody(string key)
        {
            GBody g = Body(key);
            LoftMesh skin = MeshOf(key);
            Assert.AreEqual(g.vertices, skin.Vertices, key + ": vertices");
            GSex topology = g.sex == "female" ? Load().topology.female : Load().topology.male;
            int[] indices = U16s(topology.indices);
            Assert.AreEqual(indices.Length, skin.Indices.Length, key + ": triangles' corners");
            for (int i = 0; i < indices.Length; i++) if (indices[i] != skin.Indices[i]) Assert.Fail(key + ": corner " + i + " differs");
            int[] bones = U8s(g.skinIndex);
            int wrongBones = 0;
            for (int i = 0; i < bones.Length; i++) if (bones[i] != skin.SkinIndex[i]) wrongBones++;
            double p = MaxDiff(F32s(g.positions), skin.Positions, out int pExact), n = MaxDiff(F32s(g.normals), skin.Normals, out int nExact), w = MaxDiff(F32s(g.skinWeight), skin.SkinWeight, out int wExact);
            TestContext.WriteLine(key + ": " + skin.Vertices + " vertices, " + skin.Triangles + " triangles; max diff positions " + p + " (" + pExact + "/" + skin.Positions.Length + " exact), normals " + n
                + " (" + nExact + "/" + skin.Normals.Length + "), weights " + w + " (" + wExact + "/" + skin.SkinWeight.Length + "); bones differing " + wrongBones + "/" + bones.Length);
            Assert.AreEqual(0, wrongBones, key + ": bones");
            Assert.LessOrEqual(p, Tolerance, key + ": positions");
            Assert.LessOrEqual(n, Tolerance, key + ": normals");
            Assert.LessOrEqual(w, Tolerance, key + ": weights");
        }

        [TestCaseSource(nameof(Keys))]
        public void BindFramesAreTheJsOwn(string key)
        {
            GBody g = Body(key);
            double[] want = F64s(g.bindFrames);
            BoneFrame[] frames = MeshOf(key).BindFrames;
            double most = 0;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                BoneFrame f = frames[bone];
                double[] got = { f.Origin.X, f.Origin.Y, f.Origin.Z, f.X.X, f.X.Y, f.X.Z, f.Y.X, f.Y.Y, f.Y.Z, f.Z.X, f.Z.Y, f.Z.Z, f.End.X, f.End.Y, f.End.Z };
                for (int k = 0; k < 15; k++) most = Math.Max(most, Math.Abs(want[bone * 15 + k] - got[k]));
            }
            TestContext.WriteLine(key + " bind frames: max diff " + most);
            Assert.LessOrEqual(most, 1e-12, key + " bind frames");
        }

        [Test]
        public void ABodyAtItsBindPoseIsItsRestShape()
        {
            Load();
            // skinned by its own bind frames the skin is where it was built: the matrices are the identity, to a float's rounding
            LoftMesh skin = MeshOf("duel/0");
            double[] inverses = Skinning.Inverses(skin.BindFrames);
            var matrices = new float[Rig.BoneCount * Skinning.Floats];
            Skinning.BoneMatrices(skin.BindFrames, inverses, matrices, 0, new double[32]);
            var positions = new float[skin.Vertices * 3];
            var normals = new float[skin.Vertices * 3];
            Skinning.Pose(skin.Positions, skin.Normals, skin.SkinIndex, skin.SkinWeight, skin.Vertices, matrices, 0, positions, normals);
            double most = MaxDiff(skin.Positions, positions, out _);
            TestContext.WriteLine("bind pose: max diff " + most);
            Assert.LessOrEqual(most, 1e-5);
        }

        [Test]
        public void TheReplaysRecordTheGoldenBaseBodies()
        {
            int compared = 0;
            foreach (GBody body in Load().bodies)
            {
                int slash = body.key.IndexOf('/');
                if (slash < 0) continue;
                string fight = body.key.Substring(0, slash);
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", fight + ".bytes"));
                BaseRecord got = replay.Fighter(int.Parse(body.key.Substring(slash + 1))).Body.Base;
                Assert.NotNull(got, body.key + ": a v3 replay records his base body");
                BaseRecord want = Records[body.key].Base;
                Assert.AreEqual(want.Apart, got.Apart, 0, body.key);
                Assert.AreEqual(want.Across, got.Across, 0, body.key);
                Assert.AreEqual(want.WristToFist, got.WristToFist, 0, body.key);
                Assert.AreEqual(want.Starve, got.Starve, 0, body.key);
                Assert.AreEqual(want.Waste, got.Waste, 0, body.key);
                Assert.AreEqual(want.NeckGirth, got.NeckGirth, 0, body.key);
                Assert.AreEqual(want.ShoulderKeep, got.ShoulderKeep, 0, body.key);
                CollectionAssert.AreEqual(want.Family, got.Family, body.key + " family");
                CollectionAssert.AreEqual(want.Relief, got.Relief, body.key + " relief");
                CollectionAssert.AreEqual(want.ArmForms, got.ArmForms, body.key + " armForms");
                CollectionAssert.AreEqual(want.Rings, got.Rings, body.key + " rings");
                compared++;
            }
            Assert.AreEqual(9, compared);
        }

        [Test]
        public void TheNeckRunsUpUnderThePhotoHeadAsInTheJs()
        {
            // (G5a, basebody.js neckUnderHead: the jaw lines are kept by key, so the men are joined from none and in the golden's order.)
            Golden golden = Load();
            HeadJaw.Forget();
            Assert.AreEqual(golden.bodies.Length, golden.neckJoin.Length);
            double worstP = 0, worstN = 0;
            long exact = 0, total = 0;
            foreach (GNeck n in golden.neckJoin)
            {
                GBody g = Body(n.key);
                BodyRecord record = Records[n.key];
                double[] inputs = F64s(n.morph);
                var face = new FaceRecord();
                Array.Copy(inputs, face.Morph, 6);
                record.Face = face;
                LoftMesh joined;
                try { joined = BaseBody.Build(record, RigOf(g)); }
                finally { record.Face = null; }
                LoftMesh plain = MeshOf(n.key);
                float[] plainP = F32s(g.positions), plainN = F32s(g.normals);
                int[] changed = U16s(n.changed);
                float[] wantP = F32s(n.positions), wantN = F32s(n.normals);
                Assert.AreEqual(g.vertices, joined.Vertices, n.key);
                var isChanged = new bool[joined.Vertices];
                for (int k = 0; k < changed.Length; k++)
                {
                    int v = changed[k];
                    isChanged[v] = true;
                    for (int a = 0; a < 3; a++)
                    {
                        worstP = Math.Max(worstP, Math.Abs(wantP[k * 3 + a] - joined.Positions[v * 3 + a]));
                        worstN = Math.Max(worstN, Math.Abs(wantN[k * 3 + a] - joined.Normals[v * 3 + a]));
                        total++;
                        if (wantP[k * 3 + a] == joined.Positions[v * 3 + a]) exact++;
                    }
                }
                // every point the JS leaves alone stays where the plain base body has it
                for (int v = 0; v < joined.Vertices; v++)
                {
                    if (isChanged[v]) continue;
                    for (int a = 0; a < 3; a++)
                    {
                        worstP = Math.Max(worstP, Math.Abs(plainP[v * 3 + a] - joined.Positions[v * 3 + a]));
                        worstN = Math.Max(worstN, Math.Abs(plainN[v * 3 + a] - joined.Normals[v * 3 + a]));
                    }
                }
                TestContext.WriteLine(n.key + ": " + changed.Length + " neck points changed, worst so far " + worstP + " / " + worstN);
                Assert.Greater(changed.Length, 20, n.key + ": the neck is joined");
                Assert.IsNotNull(plain);
            }
            TestContext.WriteLine("neck join: max diff positions " + worstP + ", normals " + worstN + "; changed positions bit for bit " + exact + "/" + total);
            Assert.LessOrEqual(worstP, Tolerance, "positions");
            Assert.LessOrEqual(worstN, Tolerance, "normals");
        }

        [Test]
        public void TheBuildsOfMenDiffer()
        {
            Load();
            // a sumo's belly hangs further than a boxer's, a woman's mesh is her own: the build moves the skin, not only the golden says so
            LoftMesh sumo = MeshOf("sumo"), boxer = MeshOf("boxer"), lady = MeshOf("ladyAshford");
            Assert.AreEqual(sumo.Vertices, boxer.Vertices);
            Assert.AreNotEqual(sumo.Vertices, lady.Vertices);
            float Front(LoftMesh m) { float most = float.MinValue; for (int v = 0; v < m.Vertices; v++) most = Math.Max(most, m.Positions[v * 3]); return most; }
            Assert.Greater(Front(sumo), Front(boxer) - 1f);
            double MeanX(LoftMesh m) { double s = 0; for (int v = 0; v < m.Vertices; v++) s += m.Positions[v * 3]; return s / m.Vertices; }
            Assert.AreNotEqual(MeanX(sumo), MeanX(boxer), "different builds, different skins");
        }

        // ---- the prototype neck (BaseBody.NeckSlim, off by default: unity/Docs~/lead/needs/mac-neck.md)

        [Test]
        public void TheSlimNeckPrototypeIsOffAndThinsTheLightMenMost()
        {
            Assert.IsFalse(BaseBody.NeckSlim, "off by default: the body is the JS's");
            Load();
            double Moved(string key)
            {
                LoftMesh before = BaseBody.Build(Records[key], RigOf(Body(key)));
                LoftMesh after;
                BaseBody.NeckSlim = true;
                try { after = BaseBody.Build(Records[key], RigOf(Body(key))); }
                finally { BaseBody.NeckSlim = false; }
                double most = 0;
                for (int i = 0; i < before.Positions.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(after.Positions[i]), key + " NaN");
                    most = Math.Max(most, Math.Abs(after.Positions[i] - before.Positions[i]));
                }
                TestContext.WriteLine(key + ": the neck moved up to " + most.ToString("F4", CultureInfo.InvariantCulture) + " m");
                return most;
            }
            double starved = Moved("starved"), muayThai = Moved("muayThai"), sumo = Moved("sumo");
            Assert.Greater(starved, 0.003, "the starved man's neck is drawn in");
            Assert.Greater(muayThai, 0.003, "the light woman's neck is drawn in");
            Assert.Less(sumo, 0.03, "the heaviest man's neck is left near his own");
        }
    }
}
