using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The horses against the JS (Tests/Golden/horses.json, written by unity/Tools~/golden/horses.mjs from src/horsemesh.js, horsebase.js, physics/mounted.js,
    /// pose.js, and horseview.js written out with three.js's arithmetic): every coat, the seed's hash, the model's surfaces, the horse models of the
    /// `mounted` pilot and one of each breed (bind pose: positions, normals, colours, skin, bone inverses), and the horses posed (nine stances with the
    /// source's own poseHorse legs, and the recorded fight's frames read as the reader reads them): bone matrices, skin matrices, the skin posed.
    /// Counts, indices and the coat's numbers exactly; positions, normals and colours within 1e-5; bone frames within 1e-9 (the golden states which
    /// numbers come out the same to the bit); bone inverses within 1e-12.
    /// </summary>
    public class HorseTests
    {
        private const double FrameTolerance = 1e-9, InverseTolerance = 1e-12;
        private const float Tolerance = 1e-5f;

        [Serializable] private class Golden { public string quantum; public GCoat[] coats; public GSeed[] seeds; public GFit fit; public GModel[] models; public GPose[] stances, replayPoses; }
        [Serializable] private class GCoat { public string hex, type, dapple; public int rgb, seed, blaze, stripe, bars; public string[] body, points, mane, belly, muzzle, hoof; public int[] socks; }
        [Serializable] private class GSeed { public int id, seed, caparison, explicitly; public string breed, coat, barding; }
        [Serializable] private class GFit { public string[] trunk, poll, neckPivot, muzzle, tailRoot; public string headLength, headAngle, body, neck, head; }
        [Serializable] private class GRig { public string[] neckPivot, poll, lengths; }
        [Serializable] private class GModel
        {
            public string key, breed, coatText, withers;
            public int id, coatRgb, seed, caparison, vertices, triangles;
            public GRig rig;
            public GCoat coat;
            public string positions, normals, colors, uvs, indices, skinIndex, skinWeight, inverses;
        }
        [Serializable] private class GState { public string[] at; public string yaw, speed, stride, roll, fall, bank, bob, pitch, rock, sunk, time, gallop, withers; public int up, dead, lame, id; }
        [Serializable] private class GPose { public string model, name, replay; public int fighter, frame; public GState state; public string legs, bones, knees, matrices, positions, normals; }

        private static Golden _golden;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load() => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "horses.json")));

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static float[] F32s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        private static int[] U8s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new int[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o; }
        private static double[] Doubles(string[] texts) { var o = new double[texts.Length]; for (int i = 0; i < o.Length; i++) o[i] = F64(texts[i]); return o; }

        private static double MaxDiff(float[] want, float[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++) most = Math.Max(most, Math.Abs((double)want[i] - got[i]));
            return most;
        }

        private static double MaxDiff(double[] want, double[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++) most = Math.Max(most, Math.Abs(want[i] - got[i]));
            return most;
        }

        private static void SameBits(string[] want, double[] got, string what)
        {
            Assert.AreEqual(want.Length, got.Length, what);
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(BitConverter.DoubleToInt64Bits(F64(want[i])), BitConverter.DoubleToInt64Bits(got[i]), what + "[" + i + "] " + want[i] + " against " + got[i].ToString("R", CultureInfo.InvariantCulture));
        }

        private static void SameCoat(GCoat want, HorseCoat got, string what)
        {
            Assert.AreEqual(want.type, got.Type, what + " type");
            SameBits(want.body, got.Body, what + " body");
            SameBits(want.points, got.Points, what + " points");
            SameBits(want.mane, got.Mane, what + " mane");
            SameBits(want.belly, got.Belly, what + " belly");
            SameBits(want.muzzle, got.Muzzle, what + " muzzle");
            SameBits(want.hoof, got.Hoof, what + " hoof");
            Assert.AreEqual(want.blaze, got.Blaze, what + " blaze");
            CollectionAssert.AreEqual(want.socks, got.Socks, what + " socks");
            Assert.AreEqual(BitConverter.DoubleToInt64Bits(F64(want.dapple)), BitConverter.DoubleToInt64Bits(got.Dapple), what + " dapple");
            Assert.AreEqual(want.stripe == 1, got.Stripe, what + " stripe");
            Assert.AreEqual(want.bars == 1, got.Bars, what + " bars");
        }

        private static HorseModel ModelOf(GModel m) => HorseModel.Build(F64(m.withers), m.coatRgb, m.seed);

        // ---- the coats and the seed

        [Test]
        public void EveryCoatIsTheJsCoatToTheBit()
        {
            Golden g = Load();
            Assert.GreaterOrEqual(g.coats.Length, 108);
            var types = new System.Collections.Generic.HashSet<string>();
            foreach (GCoat want in g.coats)
            {
                SameCoat(want, HorseCoats.Coat(want.rgb, want.seed), want.hex + " seed " + want.seed);
                types.Add(want.type);
            }
            // (the golden's coats cover every kind the JS names)
            foreach (string type in new[] { "black", "grey", "dun", "chestnut", "bay" }) Assert.IsTrue(types.Contains(type), type);
        }

        [Test]
        public void TheSeedAndTheCaparisonAreTheViewsRules()
        {
            foreach (GSeed want in Load().seeds)
            {
                int seed = HorseCoats.Seed(want.id, want.breed, want.coat);
                Assert.AreEqual(want.seed, seed, want.breed + " " + want.id);
                int said = want.explicitly == 1 ? 1 : 255;
                Assert.AreEqual(want.caparison == 1, HorseCoats.Caparison(said, want.breed, want.barding ?? "", seed), want.breed + " " + want.id + " " + want.barding + " caparison");
            }
        }

        // ---- the model's surfaces

        [Test]
        public void TheModelsSurfacesAndLandmarksAreTheJs()
        {
            GFit want = Load().fit;
            HorseFit fit = HorseBase.Fit();
            SameBits(want.poll, fit.Poll, "poll");
            SameBits(want.neckPivot, fit.NeckPivot, "neck pivot");
            SameBits(want.tailRoot, fit.TailRoot, "tail root");
            Assert.AreEqual(F64(want.trunk[0]), fit.TrunkFrom - 0.02, 1e-9, "trunk from");
            Assert.AreEqual(F64(want.headLength), fit.HeadLength, 1e-12, "head length");
            Assert.AreEqual(F64(want.headAngle), fit.HeadAngle, 1e-12, "head angle");
            Assert.AreEqual(F64(want.muzzle[0]), fit.Muzzle[0], 1e-12, "muzzle x");
            Assert.AreEqual(F64(want.muzzle[1]), fit.Muzzle[1], 1e-12, "muzzle y");
            var p = new double[3];
            double most = 0;
            int samples = 0;
            foreach (var (name, table, at) in new[] { ("body", want.body, 0), ("neck", want.neck, 1), ("head", want.head, 2) })
            {
                double[] w = F64s(table);
                for (int k = 0; k < w.Length; k += 6)
                {
                    if (at == 0) fit.BodyAt(w[k], w[k + 1], w[k + 2], p);
                    else (at == 1 ? fit.Neck : fit.Head).At(w[k], w[k + 1], w[k + 2], p);
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double d = Math.Abs(p[axis] - w[k + 3 + axis]);
                        most = Math.Max(most, d);
                        Assert.AreEqual(w[k + 3 + axis], p[axis], 1e-6, name + " at " + w[k] + ", " + w[k + 1] + ", " + w[k + 2]);
                    }
                    samples++;
                }
            }
            Debug.Log("[horses] surfaces: " + samples + " places, max diff " + most);
        }

        // ---- the models at bind pose

        [Test]
        public void EveryModelIsTheJsHorseAtBindPose()
        {
            Golden g = Load();
            Assert.GreaterOrEqual(g.models.Length, 13);
            double worstPosition = 0, worstColour = 0, worstInverse = 0;
            foreach (GModel want in g.models)
            {
                HorseModel model = ModelOf(want);
                Assert.AreEqual(want.vertices, model.Vertices, want.key);
                Assert.AreEqual(want.triangles * 3, model.Triangles.Length, want.key);
                CollectionAssert.AreEqual(U16s(want.indices), model.Triangles, want.key + " indices");
                int[] skin = U8s(want.skinIndex);
                for (int v = 0; v < want.vertices; v++) for (int k = 0; k < 4; k++) Assert.AreEqual(skin[v * 4 + k], model.SkinIndex[v * 4 + k], want.key + " skin " + v);
                worstPosition = Math.Max(worstPosition, MaxDiff(F32s(want.skinWeight), model.SkinWeight));
                worstPosition = Math.Max(worstPosition, MaxDiff(F32s(want.positions), model.Positions));
                worstPosition = Math.Max(worstPosition, MaxDiff(F32s(want.normals), model.Normals));
                worstColour = Math.Max(worstColour, MaxDiff(F32s(want.colors), model.Colours));
                MaxDiff(F32s(want.uvs), model.Uvs);
                Assert.AreEqual(0, MaxDiff(F32s(want.uvs), model.Uvs), want.key + " uvs");
                worstInverse = Math.Max(worstInverse, MaxDiff(F64s(want.inverses), model.Inverses));
                SameCoat(want.coat, model.Coat, want.key);
                Assert.AreEqual(want.seed, HorseCoats.Seed(want.id, want.breed, want.coatText), want.key + " seed");
                Assert.AreEqual(F64(want.rig.neckPivot[0]), model.NeckPivot[0], 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.neckPivot[1]), model.NeckPivot[1], 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.poll[0]), model.Poll[0], 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.poll[1]), model.Poll[1], 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.lengths[0]), model.Upper, 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.lengths[1]), model.Cannon, 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.lengths[2]), model.Pastern, 1e-15, want.key);
                Assert.AreEqual(F64(want.rig.lengths[3]), model.Hoof, 1e-15, want.key);
            }
            Debug.Log("[horses] " + g.models.Length + " models: max diff of positions, normals and weights " + worstPosition + ", of colours " + worstColour + ", of inverses " + worstInverse);
            Assert.Less(worstPosition, Tolerance);
            Assert.Less(worstColour, Tolerance);
            Assert.Less(worstInverse, InverseTolerance);
        }

        // ---- the horses posed

        private static GModel ModelNamed(string key)
        {
            foreach (GModel m in Load().models) if (m.key == key) return m;
            throw new ArgumentException(key);
        }

        private static HorseState StateOf(GState s) => new HorseState
        {
            AtX = F64(s.at[0]), AtZ = F64(s.at[1]), Yaw = F64(s.yaw), Speed = F64(s.speed), Stride = F64(s.stride), Up = s.up == 1, Roll = F64(s.roll), Fall = F64(s.fall), Bank = F64(s.bank), Bob = F64(s.bob),
            Pitch = F64(s.pitch), Rock = F64(s.rock), Sunk = F64(s.sunk), Dead = s.dead == 1, Lame = s.lame, Id = s.id, Time = F64(s.time), Gallop = F64(s.gallop), Withers = F64(s.withers),
        };

        private static double CheckPose(HorseModel model, GPose want, HorsePose pose, string what, out double matrixDiff, out double skinDiff)
        {
            double boneDiff = MaxDiff(F64s(want.bones), pose.Bones);
            var matrices = new float[HorseModel.BoneCount * 16];
            pose.Matrices(matrices, 0);
            matrixDiff = MaxDiff(F32s(want.matrices), matrices);
            var positions = new float[model.Vertices * 3];
            var normals = new float[model.Vertices * 3];
            Skinning.Pose(model.Positions, model.Normals, model.SkinIndex, model.SkinWeight, model.Vertices, matrices, 0, positions, normals);
            skinDiff = Math.Max(MaxDiff(F32s(want.positions), positions), MaxDiff(F32s(want.normals), normals));
            Assert.Less(boneDiff, FrameTolerance, what + " bones");
            Assert.Less(matrixDiff, Tolerance, what + " skin matrices");
            Assert.Less(skinDiff, Tolerance, what + " skin");
            return boneDiff;
        }

        [Test]
        public void EveryStanceIsPosedAsTheJsPosesIt()
        {
            Golden g = Load();
            Assert.AreEqual(9, g.stances.Length);
            double bones = 0, matrices = 0, skin = 0;
            var legs = new double[36];
            foreach (GPose want in g.stances)
            {
                HorseModel model = ModelOf(ModelNamed(want.model));
                var pose = new HorsePose(model);
                double[] input = F64s(want.legs);
                pose.Pose(StateOf(want.state), input, 0);
                bones = Math.Max(bones, CheckPose(model, want, pose, want.name, out double m, out double s));
                matrices = Math.Max(matrices, m);
                skin = Math.Max(skin, s);
                Assert.Less(MaxDiff(F64s(want.knees), pose.Knees), FrameTolerance, want.name + " knees");
            }
            Debug.Log("[horses] " + g.stances.Length + " stances: max diff of bones " + bones + ", of skin matrices " + matrices + ", of the skin posed " + skin);
        }

        [Test]
        public void TheRecordedFramesArePosedAsTheJsPosesThem()
        {
            Golden g = Load();
            Assert.GreaterOrEqual(g.replayPoses.Length, 10);
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            Assert.AreEqual(RecordedJsFrames.Version, source.FileVersion, "the pilot is recorded at the format's current version (its horses' pose channels came in v4)");
            FrameBuffer buffer = source.CreateBuffer();
            var legs = new double[36];
            double bones = 0, matrices = 0, skin = 0;
            foreach (GPose want in g.replayPoses)
            {
                source.ReadFrame(want.frame, buffer);
                HorseInfo info = source.Fighter(want.fighter).Horse;
                Assert.IsTrue(HorseRenderer.CanDraw(source.Fighter(want.fighter)));
                // (the model the renderer makes of this horse is the golden's)
                HorseModel model = HorseRenderer.ModelOf(info);
                GModel gm = ModelNamed(want.model);
                Assert.AreEqual(gm.seed, HorseCoats.Seed(info.Id, info.Breed, info.CoatText));
                Assert.AreEqual(gm.coatRgb, HorseRenderer.CoatRgb(info));
                Assert.AreEqual(F64(gm.withers), model.Withers);
                HorseRenderer.StateOf(info, buffer, want.fighter, want.frame / 60.0, out HorseState state, legs);
                var pose = new HorsePose(model);
                pose.Pose(state, legs, 0);
                // (what the reader gives is what the golden's inputs are)
                Assert.Less(MaxDiff(F64s(want.legs), legs), 1e-15, want.model + " " + want.frame + " legs");
                Assert.AreEqual(F64(want.state.yaw), state.Yaw, 1e-12, "yaw");
                bones = Math.Max(bones, CheckPose(model, want, pose, want.model + " frame " + want.frame, out double m, out double s));
                matrices = Math.Max(matrices, m);
                skin = Math.Max(skin, s);
            }
            Debug.Log("[horses] " + g.replayPoses.Length + " recorded frames: max diff of bones " + bones + ", of skin matrices " + matrices + ", of the skin posed " + skin);
        }

        // ---- the recording and the draw path

        [Test]
        public void TheMountedReplayHoldsItsHorses()
        {
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            HorseInfo a = source.Fighter(0).Horse, b = source.Fighter(1).Horse;
            Assert.AreEqual("turkoman", a.Breed);
            Assert.AreEqual("steppe", b.Breed);
            Assert.AreEqual("#c8b89a", a.CoatText);
            Assert.AreEqual("bare", a.Barding);
            Assert.IsTrue(a.HasPose && b.HasPose);
            Assert.AreEqual(255, a.Caparison);
            Assert.AreEqual(1.53f, a.Withers, 1e-6f);
            Assert.AreEqual(16, HorseInfo.PoseFloats);
            Assert.AreEqual(a.Capsules * 6 + a.Legs * 9 + 16, a.FloatCount);
        }

        [Test]
        public void TheDrawPathPosesAHorseWithoutAllocating()
        {
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            FrameBuffer buffer = source.CreateBuffer();
            HorseInfo info = source.Fighter(0).Horse;
            HorseModel model = HorseRenderer.ModelOf(info);
            var pose = new HorsePose(model);
            var legs = new double[36];
            var matrices = new float[HorseModel.BoneCount * 16];
            for (int warm = 0; warm < 5; warm++) { source.ReadFrame(200 + warm, buffer); HorseRenderer.StateOf(info, buffer, 0, 3.0, out HorseState w, legs); pose.Pose(w, legs, 0); pose.Matrices(matrices, 0); }
            source.ReadFrame(300, buffer);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 200; k++)
            {
                HorseRenderer.StateOf(info, buffer, 0, k / 60.0, out HorseState state, legs);
                pose.Pose(state, legs, 0);
                pose.Matrices(matrices, 0);
            }
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "two hundred poses allocate nothing");
        }

        [Test]
        public void TheHorseShaderCompiles()
        {
            Shader shader = Shader.Find(BattleViewer.HorseShader);
            Assert.NotNull(shader, BattleViewer.HorseShader);
            var errors = new System.Text.StringBuilder();
            foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errors.Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append('\n');
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), errors.ToString());
        }

        [Test]
        public void TheUnityMeshFacesOutAfterTheMirror()
        {
            HorseModel model = ModelOf(Load().models[0]);
            Mesh mesh = HorseMeshes.Of(model, "test");
            try
            {
                Vector3[] points = mesh.vertices, normals = mesh.normals;
                int[] triangles = mesh.triangles;
                int outward = 0, total = 0;
                // a closed body: the geometric normal of a triangle (Unity's winding, clockwise from the front) against the vertex normals
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                    // Unity's front face: clockwise seen from outside, its outward normal (b - a) x (c - a); the vertex normals point out
                    Vector3 face = Vector3.Cross(b - a, c - a);
                    Vector3 vertex = normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]];
                    if (face.sqrMagnitude < 1e-14f) continue;
                    total++;
                    if (Vector3.Dot(face, vertex) > 0) outward++;
                }
                Assert.Greater(total, 1500);
                Assert.Greater(outward, total * 0.95, "faces facing along their normals: " + outward + " of " + total);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}
