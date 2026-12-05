using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The crowd's base body (slice G9a) against the JS (Tests/Golden/crowdbase.json, written by unity/Tools~/golden/crowdbase.mjs from src/loftbody.js on
    /// the sarhu60 men who wear each of the six kits of the crowd): the skin a crowd template is built on, <c>buildLoftBody(body, { lowDetail: true, base: true })</c>'s
    /// before the clothes are fitted over it. Points, normals and weights bit for bit, bones and triangles exactly; and HRPL v11's CROWD blocks in the pilots.
    /// </summary>
    public class CrowdBaseTests
    {
        [Serializable] private class Golden { public int version; public GTopology topology; public GBody[] bodies; public GNeck[] neckJoin; }
        [Serializable] private class GNeck { public string key; public bool female; public string morph, changed, positions, normals, skinIndex, skinWeight; }
        [Serializable] private class GTopology { public GSex male, female; }
        [Serializable] private class GSex { public string indices; }
        [Serializable] private class GBody
        {
            public string key, kit, source, sex;
            public GRecord record;
            public GBase @base;
            public string positions, normals, skinIndex, skinWeight;
            public int vertices;
        }
        [Serializable] private class GRecord { public int flags, template, colouring; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
        [Serializable] private class GBase { public string scalars, rings; }

        private static Golden _golden;
        private static BaseRig[] _rigs, _crowd;
        private static readonly Dictionary<string, BodyRecord> Records = new Dictionary<string, BodyRecord>();
        private static readonly Dictionary<string, LoftMesh> Meshes = new Dictionary<string, LoftMesh>();

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load()
        {
            if (_golden != null) return _golden;
            byte[] file = File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-basebody.bytes"));
            _rigs = BaseRig.Load(file);
            _crowd = BaseRig.LoadCrowd(file);
            _golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "crowdbase.json")));
            foreach (GBody body in _golden.bodies) Records[body.key] = RecordOf(body);
            return _golden;
        }

        private static GBody Body(string key)
        {
            foreach (GBody body in Load().bodies) if (body.key == key) return body;
            throw new ArgumentException(key);
        }

        private static BaseRig RigOf(GBody body) => _crowd[body.sex == "female" ? 1 : 0];
        private static LoftMesh MeshOf(string key) => Meshes.TryGetValue(key, out LoftMesh m) ? m : Meshes[key] = BaseBody.BuildCrowd(Records[key], RigOf(Body(key)));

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
            record.CrowdBase = b;
            return record;
        }

        private static IEnumerable<string> Keys()
        {
            foreach (GBody body in Load().bodies) yield return body.key;
        }

        /// <summary>The number of values that differ at all (a float compared as its bits: a -0 is not a 0).</summary>
        private static int Differing(float[] want, float[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            int wrong = 0;
            for (int i = 0; i < want.Length; i++) if (BitConverter.SingleToInt32Bits(want[i]) != BitConverter.SingleToInt32Bits(got[i])) wrong++;
            return wrong;
        }

        // ---- the baked data

        [Test]
        public void TheBakedFileHoldsTheCrowdsTwoMeshesBesideTheFighters()
        {
            Load();
            Assert.AreEqual(2, _rigs.Length);
            Assert.AreEqual(2, _crowd.Length);
            Assert.AreEqual(5119, _rigs[0].Render, "the fighter's mesh is as it was");
            Assert.AreEqual(1420, _crowd[0].Sources, "the crowd man's points to place");
            Assert.AreEqual(1846, _crowd[0].Render, "the crowd man's drawn points");
            Assert.AreEqual(1389, _crowd[1].Sources, "the crowd woman's");
            Assert.AreEqual(1790, _crowd[1].Render);
            foreach (BaseRig rig in _crowd)
            {
                Assert.IsTrue(rig.Crowd);
                Assert.AreEqual(0, rig.BuildCoords.Length, "no family of builds");
                Assert.AreEqual(rig.Sources, rig.HeatStart.Length - 1);
                Assert.AreEqual(0, rig.HeatBone.Length, "no bone-heat weights");
                Assert.AreEqual(rig.Render, rig.Ranges[19], "the last part ends at the last drawn point");
                Assert.AreEqual(1.78, rig.Spacing, 0.01, "its points lie about 1.8 times as far apart");
            }
            Assert.IsFalse(_rigs[0].Crowd);
            Assert.AreEqual(_rigs[0].Height, _crowd[0].Height, 0, "one reference body");
        }

        // ---- the skin

        [TestCaseSource(nameof(Keys))]
        public void SkinIsTheJsCrowdBase(string key)
        {
            GBody g = Body(key);
            LoftMesh skin = MeshOf(key);
            Assert.AreEqual(g.vertices, skin.Vertices, key + ": vertices");
            int[] indices = U16s((g.sex == "female" ? Load().topology.female : Load().topology.male).indices);
            Assert.AreEqual(indices.Length, skin.Indices.Length, key + ": triangles' corners");
            for (int i = 0; i < indices.Length; i++) if (indices[i] != skin.Indices[i]) Assert.Fail(key + ": corner " + i + " differs");
            int[] bones = U8s(g.skinIndex);
            int wrongBones = 0;
            for (int i = 0; i < bones.Length; i++) if (bones[i] != skin.SkinIndex[i]) wrongBones++;
            int p = Differing(F32s(g.positions), skin.Positions), n = Differing(F32s(g.normals), skin.Normals), w = Differing(F32s(g.skinWeight), skin.SkinWeight);
            float[] wantPositions = F32s(g.positions);
            double most = 0;
            int first = -1;
            for (int i = 0; i < wantPositions.Length; i++)
            {
                double d = Math.Abs((double)wantPositions[i] - skin.Positions[i]);
                if (d > most) most = d;
                if (first < 0 && d > 0) first = i / 3;
            }
            TestContext.WriteLine(key + ": positions max diff " + most + ", first differing vertex " + first);
            TestContext.WriteLine(key + " (" + g.kit + "): " + skin.Vertices + " vertices, " + skin.Triangles + " triangles; differing: positions " + p + "/" + skin.Positions.Length + ", normals " + n
                + ", weights " + w + ", bones " + wrongBones + "/" + bones.Length);
            Assert.AreEqual(0, wrongBones, key + ": bones");
            Assert.AreEqual(0, p, key + ": positions");
            Assert.AreEqual(0, n, key + ": normals");
            Assert.AreEqual(0, w, key + ": weights");
        }

        [Test]
        public void TheSixKitsAreThere()
        {
            var kits = new List<string>();
            foreach (GBody body in Load().bodies) kits.Add(body.kit);
            CollectionAssert.AreEqual(new[] { "mingBrigandine", "bannerCoat", "bayaraCoat", "mingVest", "mingElite", "mingScale" }, kits);
        }

        [Test]
        public void TheNeckRunsUpUnderThePhotoHeadAsInTheJs()
        {
            // (basebody.js neckUnderHead: the jaw lines are kept by key, so the men are joined from none and in the golden's order.) The weights are by the points
            // where the skin lies, the neck's top among them: those of the joined skin are the golden's too.
            Golden golden = Load();
            HeadJaw.Forget();
            Assert.AreEqual(golden.bodies.Length, golden.neckJoin.Length);
            int wrong = 0;
            foreach (GNeck n in golden.neckJoin)
            {
                GBody g = Body(n.key);
                BodyRecord record = Records[n.key];
                var face = new FaceRecord();
                Array.Copy(F64s(n.morph), face.Morph, 6);
                record.Face = face;
                LoftMesh joined;
                try { joined = BaseBody.BuildCrowd(record, RigOf(g)); }
                finally { record.Face = null; }
                float[] plainP = F32s(g.positions), plainN = F32s(g.normals), plainW = F32s(g.skinWeight);
                int[] plainI = U8s(g.skinIndex);
                int[] changed = U16s(n.changed);
                float[] wantP = F32s(n.positions), wantN = F32s(n.normals), wantW = F32s(n.skinWeight);
                int[] wantI = U8s(n.skinIndex);
                Assert.AreEqual(g.vertices, joined.Vertices, n.key);
                var isChanged = new bool[joined.Vertices];
                int mine = 0;
                for (int k = 0; k < changed.Length; k++)
                {
                    int v = changed[k];
                    isChanged[v] = true;
                    for (int a = 0; a < 3; a++)
                    {
                        if (BitConverter.SingleToInt32Bits(wantP[k * 3 + a]) != BitConverter.SingleToInt32Bits(joined.Positions[v * 3 + a])) mine++;
                        if (BitConverter.SingleToInt32Bits(wantN[k * 3 + a]) != BitConverter.SingleToInt32Bits(joined.Normals[v * 3 + a])) mine++;
                    }
                    for (int a = 0; a < 4; a++)
                    {
                        if (wantI[k * 4 + a] != joined.SkinIndex[v * 4 + a]) mine++;
                        if (BitConverter.SingleToInt32Bits(wantW[k * 4 + a]) != BitConverter.SingleToInt32Bits(joined.SkinWeight[v * 4 + a])) mine++;
                    }
                }
                // every point the JS leaves alone stays where the plain crowd base has it
                for (int v = 0; v < joined.Vertices; v++)
                {
                    if (isChanged[v]) continue;
                    for (int a = 0; a < 3; a++)
                    {
                        if (BitConverter.SingleToInt32Bits(plainP[v * 3 + a]) != BitConverter.SingleToInt32Bits(joined.Positions[v * 3 + a])) mine++;
                        if (BitConverter.SingleToInt32Bits(plainN[v * 3 + a]) != BitConverter.SingleToInt32Bits(joined.Normals[v * 3 + a])) mine++;
                    }
                    for (int a = 0; a < 4; a++)
                    {
                        if (plainI[v * 4 + a] != joined.SkinIndex[v * 4 + a]) mine++;
                        if (BitConverter.SingleToInt32Bits(plainW[v * 4 + a]) != BitConverter.SingleToInt32Bits(joined.SkinWeight[v * 4 + a])) mine++;
                    }
                }
                TestContext.WriteLine(n.key + ": " + changed.Length + " neck points changed, " + mine + " values differing");
                Assert.Greater(changed.Length, 10, n.key + ": the neck is joined");
                wrong += mine;
            }
            Assert.AreEqual(0, wrong, "values differing from the JS");
        }

        [Test]
        public void TheCrowdsBaseIsNotTheFightersBase()
        {
            // the same man on the two meshes: the crowd's is the coarser, and a crowd record is not a fighter's (no family, no neck girth, no arm forms)
            GBody g = Load().bodies[0];
            LoftMesh crowd = MeshOf(g.key);
            Assert.Less(crowd.Vertices, _rigs[0].Render / 2);
            BaseRecord rec = Records[g.key].CrowdBase;
            Assert.AreEqual(1, rec.Apart, 0);
            Assert.AreEqual(1, rec.Across, 0);
            Assert.AreEqual(0, rec.NeckGirth, 0);
            Assert.AreEqual(0, rec.ShoulderKeep, 0);
            foreach (double v in rec.Family) Assert.AreEqual(0, v);
            foreach (double v in rec.ArmForms) Assert.AreEqual(0, v);
            Assert.Throws<ArgumentException>(() => BaseBody.BuildCrowd(Records[g.key], _rigs[0]), "the fighter's mesh is no crowd's");
        }

        // ---- the replays' CROWD blocks (HRPL v11)

        [Test]
        public void TheSarhuPilotRecordsTheCrowdBlocks()
        {
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            Assert.AreEqual(RecordedJsFrames.CrowdVersion, replay.FileVersion);
            int blocks = 0, leads = 0;
            for (int i = 0; i < replay.FighterCount; i++)
            {
                FighterInfo f = replay.Fighter(i);
                if (f.Body.Base != null)
                {
                    leads++;
                    Assert.IsNull(f.Body.CrowdBase, "a man drawn in full has no crowd record: " + i);
                    Assert.AreEqual(i, f.Colouring, "a lead is his own colouring: " + i);
                    continue;
                }
                Assert.LessOrEqual(f.Colouring, i, "the colouring is the first of the key: " + i);
                if (f.Colouring == i)
                {
                    Assert.NotNull(f.Body.CrowdBase, "the first of his key carries the crowd record: " + i);
                    blocks++;
                }
                else Assert.IsNull(f.Body.CrowdBase, "a later man of a key does not: " + i);
                Assert.AreEqual(replay.Fighter(f.Colouring).Colouring, f.Colouring, "the colouring is a man of his own: " + i);
                Assert.LessOrEqual(f.Template, f.Colouring, "the shape's first is no later than the key's");
            }
            Assert.AreEqual(2, leads);
            Assert.AreEqual(58, blocks, "sarhu60's crowd men are 58, each of his own key");
        }

        [Test]
        public void TheGoldenMenAreTheReplaysRecords()
        {
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            foreach (GBody body in Load().bodies)
            {
                FighterInfo f = replay.Fighter(int.Parse(body.key.Substring(body.key.IndexOf('/') + 1)));
                Assert.AreEqual(body.record.template, f.Template, body.key + " template");
                Assert.AreEqual(body.record.colouring, f.Colouring, body.key + " colouring");
                BaseRecord got = f.Body.CrowdBase, want = Records[body.key].CrowdBase;
                Assert.NotNull(got, body.key);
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
                // and the replay's own record builds the same skin
                LoftMesh mine = BaseBody.BuildCrowd(f.Body, RigOf(body), null, false);
                LoftMesh golden = BaseBody.BuildCrowd(Records[body.key], RigOf(body), null, false);
                Assert.AreEqual(0, Differing(golden.Positions, mine.Positions), body.key);
            }
        }

        [Test]
        public void ASmallFightHasNoCrowdBlocksAndEachManIsHisOwnColouring()
        {
            foreach (string name in new[] { "duel", "staff", "2v2", "mounted" })
            {
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", name + ".bytes"));
                Assert.AreEqual(RecordedJsFrames.CrowdVersion, replay.FileVersion, name);
                for (int i = 0; i < replay.FighterCount; i++)
                {
                    Assert.AreEqual(i, replay.Fighter(i).Colouring, name + " " + i);
                    Assert.IsNull(replay.Fighter(i).Body.CrowdBase, name + " " + i);
                    Assert.NotNull(replay.Fighter(i).Body.Base, name + " " + i + " is drawn in full");
                }
            }
        }

        [Test]
        public void AnOlderReplayHasNoCrowdBlock()
        {
            // (version 8's stream: the reader gives each man his own colouring and no crowd record)
            RecordedJsFrames old = RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(8));
            Assert.AreEqual(8, old.FileVersion);
            for (int i = 0; i < old.FighterCount; i++)
            {
                Assert.AreEqual(i, old.Fighter(i).Colouring);
                Assert.IsNull(old.Fighter(i).Body.CrowdBase);
            }
        }
    }
}
