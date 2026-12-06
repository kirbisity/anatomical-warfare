using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G4-W2 (helmets and rigid worn pieces) against its golden (unity/Tools~/golden/helmets.mjs, Tests/Golden/helmets.json): the data file of the page's meshes is the
    /// one the golden tool builds (every piece of the duel's two men: counts, box, a sha256 of its bytes, and the whole mesh), the baked vertices are the pure sources' grids
    /// (the sallet's knightGrid, the kabuto's formGrid, the menpo's maskPoints) rounded as the page rounds them, the head's and the hips' matrices are the JS's (within 1e-9),
    /// the sheets' pixels are the ones the golden decoded, and the Unity meshes are those meshes mirrored.
    /// </summary>
    public class HelmetTests
    {
        [Serializable] private class Golden { public SheetRow[] sheets; public Grids grids; public ManRow[] men; }
        [Serializable] private class SheetRow { public string name, sha256; public int kind, width, height; }
        [Serializable] private class Grids { public string headScale, headSeat; public PartGrid[] sallet; public BowlGrid kabutoBowl; public MaskGrid menpo; }
        [Serializable] private class PartGrid { public string name, look, positions; public int copies, count; }
        [Serializable] private class BowlGrid { public int count; public string[] span; public string positions; }
        [Serializable] private class MaskGrid { public int count; public string positions; }
        [Serializable]
        private class ManRow
        {
            public string key, headRadius, heightM, headKind, design;
            public bool full;
            public GRecord record;
            public PieceRow[] pieces;
            public PlacementRow[] placements;
        }
        [Serializable] private class GRecord { public int flags; public string[] breastplate; public string heightM, neckIndex; public string[] lengths, segments; }
        [Serializable]
        private class PieceRow
        {
            public string key, group, sheet, sha256, positions, normals, uv, rgba, rough, metal, indices;
            public int anchor, mode, relief, vertices, triangles, flags;
            public string fitKind;
            public bool cut;
            public uint tint;
            public double[] box;
            public double agree;
        }
        [Serializable] private class PlacementRow { public string name, particles, head, hips; }

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static HelmetMeshFile _file;
        private static HelmetSheetFile _sheets;
        private static Golden Gold => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "helmets.json")));
        private static HelmetMeshFile Meshes => _file ??= HelmetMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmets.bytes")));
        private static HelmetSheetFile Sheets => _sheets ??= HelmetSheetFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmsheets.bytes")));

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] Indices(string b64, int vertices)
        {
            byte[] b = Bytes(b64);
            bool wide = vertices > 65535;
            var o = new int[b.Length / (wide ? 4 : 2)];
            for (int i = 0; i < o.Length; i++) o[i] = wide ? BitConverter.ToInt32(b, i * 4) : b[i * 2] | (b[i * 2 + 1] << 8);
            return o;
        }

        private static string Hex(byte[] hash)
        {
            var text = new System.Text.StringBuilder();
            foreach (byte b in hash) text.Append(b.ToString("x2"));
            return text.ToString();
        }

        private static BodyRecord RecordOf(GRecord r)
        {
            var record = new BodyRecord { Flags = r.flags, HeightM = F64(r.heightM), NeckIndex = F64(r.neckIndex), BreastplateFrom = F64(r.breastplate[0]), BreastplateTo = F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = F64(r.segments[i]);
            return record;
        }

        private static PieceRow[] AllPieces()
        {
            var all = new System.Collections.Generic.List<PieceRow>();
            foreach (ManRow man in Gold.men) all.AddRange(man.pieces);
            return all.ToArray();
        }

        [Test]
        public void TheDataFileHasEveryPieceTheGoldenHas_CountsBoxBytesAndTheWholeMesh()
        {
            PieceRow[] want = AllPieces();
            Assert.AreEqual(want.Length, Meshes.Pieces.Length, "pieces");
            // (F2: the golden bakes every replay the recorder keeps: the pilots' 70 men as before, and the flagships' four, duel-field's and duel-sengoku's; D28 retired)
            // (the Colosseum flagship's replay, duel-colosseum, joined REPLAYS later: its two men are flagships too)
            bool Flagship(ManRow man) => man.key.StartsWith("duel-field/") || man.key.StartsWith("duel-sengoku/") || man.key.StartsWith("duel-colosseum/");
            Assert.AreEqual(70, Array.FindAll(Gold.men, man => !Flagship(man)).Length, "every pilot man whose crowd template is himself");
            Assert.AreEqual(6, Array.FindAll(Gold.men, Flagship).Length, "the flagships' two men each");
            Assert.AreEqual(12, Array.FindAll(want, w => w.key.StartsWith("duel/")).Length, "the duel's two men: the sallet man's five pieces, the samurai's seven");
            using SHA256 sha = SHA256.Create();
            for (int m = 0; m < want.Length; m++)
            {
                PieceRow w = want[m];
                HelmetPiece got = Meshes.Pieces[m];
                string at = w.key;
                Assert.AreEqual(w.key, got.Key, "order " + m);
                Assert.AreEqual(w.group, got.Group, at + " group");
                Assert.AreEqual(w.sheet, got.Sheet, at + " sheet");
                Assert.AreEqual(w.anchor, got.Anchor, at + " anchor");
                Assert.AreEqual(w.mode, got.Mode, at + " mode");
                Assert.AreEqual(w.relief, got.Relief, at + " relief");
                Assert.AreEqual(w.cut, got.Cut, at + " cut");
                Assert.AreEqual(w.tint, got.MaskTint, at + " lacquer");
                Assert.AreEqual(w.vertices, got.Vertices, at + " vertices");
                Assert.AreEqual(w.triangles, got.Indices.Length / 3, at + " triangles");
                Assert.AreEqual(w.sha256, Hex(sha.ComputeHash(Meshes.Raw, got.BodyAt, got.BodyLength)), at + " bytes");
                float[] box = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
                for (int i = 0; i < got.Positions.Length; i += 3)
                    for (int k = 0; k < 3; k++) { box[k] = Mathf.Min(box[k], got.Positions[i + k]); box[3 + k] = Mathf.Max(box[3 + k], got.Positions[i + k]); }
                for (int k = 0; k < 6; k++) Assert.AreEqual(w.box[k], box[k], 1e-6, at + " box " + k);
                Assert.GreaterOrEqual(w.agree, 0.99, at + ": the winding agrees with the normals");
                Assert.AreEqual(w.flags, got.Flags, at + " flags: war mask, mask piece, hangs, fitted, instanced");
                Assert.AreEqual(w.fitKind, got.FitKind, at + " fit kind");
                // (only the duel's two men are written whole: the others are held to their counts, box and the bytes' sha256)
                if (w.positions.Length == 0) continue;
                Assert.AreEqual(F32s(w.positions), got.Positions, at + " positions");
                Assert.AreEqual(F32s(w.normals), got.Normals, at + " normals");
                Assert.AreEqual(F32s(w.uv), got.Uv, at + " uv");
                Assert.AreEqual(Bytes(w.rgba), got.Rgba, at + " albedo");
                Assert.AreEqual(Bytes(w.rough), got.Rough, at + " roughness");
                Assert.AreEqual(Bytes(w.metal), got.Metal, at + " metalness");
                Assert.AreEqual(Indices(w.indices, w.vertices), got.Indices, at + " indices");
                for (int t = 0; t < got.Indices.Length; t++) Assert.That(got.Indices[t], Is.InRange(0, got.Vertices - 1), at + " index " + t);
            }
        }

        [Test]
        public void EachManHasHisHeadgearHisPropAndHisScabbard()
        {
            foreach (ManRow man in Gold.men)
            {
                if (!man.full) continue;
                var groups = new System.Collections.Generic.HashSet<string>();
                foreach (HelmetPiece p in Meshes.Pieces) if (p.Man == man.key) groups.Add(p.Group);
                Assert.IsTrue(groups.Contains("headgear"), man.key + " headgear");
                Assert.IsTrue(groups.Contains("sheath"), man.key + " scabbard");
            }
            Assert.GreaterOrEqual(Meshes.IndexOf("duel/0:prop:plume:0"), 0, "the knight's plume");
            Assert.GreaterOrEqual(Meshes.IndexOf("duel/1:prop:crest:0"), 0, "the samurai's crest");
            Assert.GreaterOrEqual(Meshes.IndexOf("duel/0:hilt:dagger:0"), 0, "the dagger's hilt, apart");
            Assert.GreaterOrEqual(Meshes.IndexOf("duel/1:hilt:wakizashi:0"), 0, "the wakizashi's hilt, apart");
            Assert.AreEqual("knightSallet", Meshes.Pieces[Meshes.IndexOf("duel/0:headgear:0")].Sheet, "the sallet wears its sheet: the page's helmet, not the fallback");
            Assert.AreEqual(HelmetMeshFile.ModeLacquer, Meshes.Pieces[Meshes.IndexOf("duel/1:headgear:1")].Mode, "the menpo is lacquer on its sheet");
            HelmetPiece[] samurai = Array.FindAll(Meshes.Pieces, p => p.Key.StartsWith("duel/1:headgear:"));
            Assert.IsTrue(samurai[1].WarMask && !samurai[0].WarMask, "the menpo is the war mask, which the fit draws out clear of the face");
            Assert.IsTrue(samurai[2].MaskPiece && samurai[3].MaskPiece, "the two hooks are set on the mask and move with it");
            Assert.IsTrue(samurai[0].Fitted && samurai[0].FitKind == "kabuto", "the bowl is the fitted helmet");
        }

        [Test]
        public void TheSalletsVerticesAreKnightGridRoundedAsThePageRoundsThem()
        {
            // knightMesh: Float32BufferAttribute(positions) (f32), scale r (double), the group's world matrix, then f32 again. buildHeadgear ends with doubleSided(group):
            // every part's vertices come twice, the back set after the front.
            ManRow man = Gold.men[0];
            double r = F64(man.headRadius);
            HelmetPiece piece = Meshes.Pieces[Meshes.IndexOf("duel/0:headgear:0")];
            int at = 0;
            int parts = 0;
            foreach (PartGrid part in Gold.grids.sallet)
            {
                if (part.look == "liner") continue;
                double[] grid = F64s(part.positions);
                Assert.AreEqual(part.count * 3, grid.Length, part.name);
                for (int copy = 0; copy < part.copies; copy++)
                {
                    for (int k = 0; k < grid.Length; k++)
                        Assert.AreEqual((float)((double)(float)grid[k] * r), piece.Positions[at * 3 + k], part.name + " copy " + copy + " value " + k);
                    at += part.count;
                }
                parts++;
            }
            Assert.AreEqual(3, parts, "shell, bevor and comb wear the sheet");
            Assert.AreEqual(piece.Vertices, at, "and nothing else is in the piece");
        }

        [Test]
        public void TheKabutoBowlAndTheMenpoAreFormGridAndMaskPointsRoundedAsThePageRoundsThem()
        {
            ManRow man = Gold.men[1];
            double r = F64(man.headRadius);
            BowlGrid bowl = Gold.grids.kabutoBowl;
            double[] span = { F64(bowl.span[0]), F64(bowl.span[1]), F64(bowl.span[2]) };
            double[] grid = F64s(bowl.positions);
            HelmetPiece head = Meshes.Pieces[Meshes.IndexOf("duel/1:headgear:0")];
            // buildKabuto: Float32BufferAttribute(positions * r), then the group's scale HELM_SPAN.kabuto (render.js:2801), then f32
            for (int k = 0; k < bowl.count; k++)
                for (int a = 0; a < 3; a++)
                    Assert.AreEqual((float)(span[a] * (double)(float)(grid[k * 3 + a] * r)), head.Positions[k * 3 + a], "bowl vertex " + k + " axis " + a);
            // buildWarMask: maskGeometry(grid, r, MASK_FITS.menpo): Float32BufferAttribute(maskPoints), in the same group
            MaskGrid mask = Gold.grids.menpo;
            double[] points = F64s(mask.positions);
            HelmetPiece lacquer = Meshes.Pieces[Meshes.IndexOf("duel/1:headgear:1")];
            Assert.AreEqual(mask.count * 2, lacquer.Vertices, "the mask is drawn from both sides");
            for (int k = 0; k < mask.count; k++)
                for (int a = 0; a < 3; a++)
                    Assert.AreEqual((float)(span[a] * (double)(float)points[k * 3 + a]), lacquer.Positions[k * 3 + a], "mask vertex " + k + " axis " + a);
        }

        [Test]
        public void TheHeadAndHipsMatricesAreTheJs()
        {
            Assert.AreEqual(F64(Gold.grids.headScale), HelmetPlacement.HeadScale, "HEAD_SCALE");
            Assert.AreEqual(F64(Gold.grids.headSeat), HelmetPlacement.HeadSeat, "HEAD_SEAT");
            double most = 0;
            foreach (ManRow man in Gold.men)
            {
                if (man.placements == null || man.placements.Length == 0) continue;
                BodyRecord body = RecordOf(man.record);
                var rig = new Rig(body);
                var frames = new BoneFrame[Rig.BoneCount];
                var m = new double[16];
                foreach (PlacementRow pose in man.placements)
                {
                    double[] values = F64s(pose.particles);
                    var points = new D3[values.Length / 3];
                    for (int i = 0; i < points.Length; i++) points[i] = new D3(values[i * 3], values[i * 3 + 1], values[i * 3 + 2]);
                    rig.BoneFrames(points, frames);
                    HelmetPlacement.Head(frames[Rig.Head], body.Lengths[BodyRecord.HeadRadius], m);
                    double[] head = F64s(pose.head);
                    for (int k = 0; k < 16; k++) { most = Math.Max(most, Math.Abs(head[k] - m[k])); Assert.AreEqual(head[k], m[k], 1e-9, man.key + " " + pose.name + " head matrix " + k); }
                    HelmetPlacement.Hips(frames[Rig.Pelvis], points[P.Pelvis], m);
                    double[] hips = F64s(pose.hips);
                    for (int k = 0; k < 16; k++) { most = Math.Max(most, Math.Abs(hips[k] - m[k])); Assert.AreEqual(hips[k], m[k], 1e-9, man.key + " " + pose.name + " hips matrix " + k); }
                }
            }
            Debug.Log("[helmets] the largest difference of a head or hips matrix element from the JS's: " + most);
        }

        [Test]
        public void TheSheetsAreTheOnesTheGoldenDecoded()
        {
            using SHA256 sha = SHA256.Create();
            Assert.AreEqual(Gold.sheets.Length, Sheets.Images.Length, "images");
            for (int i = 0; i < Gold.sheets.Length; i++)
            {
                SheetRow w = Gold.sheets[i];
                HelmetSheetFile.Image got = Sheets.Images[i];
                Assert.AreEqual(w.name, got.Name, "name " + i);
                Assert.AreEqual(w.kind, got.Kind, w.name + " kind");
                Assert.AreEqual(w.width, got.Width, w.name + " " + w.kind + " width");
                Assert.AreEqual(w.height, got.Height, w.name + " " + w.kind + " height");
                Assert.AreEqual(w.sha256, Hex(sha.ComputeHash(got.Rgba)), w.name + " " + w.kind + " pixels");
            }
            // the page's own sheet means (helmmaps-data.js `mean`): the decode is the right picture, to a few parts in a thousand
            HelmetSheetFile.Image albedo = Sheets.Find("knightSallet", HelmetSheetFile.Albedo);
            double red = 0;
            for (int p = 0; p < albedo.Width * albedo.Height; p++) red += albedo.Rgba[p * 4];
            Assert.AreEqual(0.8169, red / (albedo.Width * albedo.Height) / 255, 0.005, "the sallet sheet's mean red");
            HelmetSheetFile.Image relief = Sheets.Find("knightSallet", HelmetSheetFile.Normal);
            int cut = 0;
            for (int p = 0; p < relief.Width * relief.Height; p++) if (relief.Rgba[p * 4 + 3] < 128) cut++;
            Assert.Greater(cut, 1000, "the sallet's sights and breaths are cut in the normal map's alpha");
        }

        [Test]
        public void TheUnityMeshesAreTheDataMirroredInZAndFaceOut()
        {
            foreach (HelmetPiece piece in Meshes.Pieces)
            {
                Mesh mesh = HelmetMeshes.Make(piece);
                Assert.AreEqual(piece.Vertices, mesh.vertexCount, piece.Key);
                Assert.AreEqual(piece.Indices.Length, mesh.triangles.Length, piece.Key);
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int[] triangles = mesh.triangles;
                for (int i = 0; i < piece.Vertices; i++)
                {
                    Assert.AreEqual(piece.Positions[i * 3 + 2], -vertices[i].z, piece.Key + " z " + i);
                    Assert.AreEqual(piece.Normals[i * 3 + 2], -normals[i].z, piece.Key + " nz " + i);
                }
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Assert.AreEqual(piece.Indices[t], triangles[t], piece.Key);
                    Assert.AreEqual(piece.Indices[t + 1], triangles[t + 2], piece.Key + " winding");
                    Assert.AreEqual(piece.Indices[t + 2], triangles[t + 1], piece.Key + " winding");
                }
                // a triangle's face, in Unity's axes, points the way its vertices' normals do (the share the golden measured in the JS's)
                int agree = 0, total = 0;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    Vector3 face = Vector3.Cross(b - a, c - a);
                    if (face.sqrMagnitude < 1e-16f) continue;
                    total++;
                    if (Vector3.Dot(face, normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]]) > 0) agree++;
                }
                Assert.GreaterOrEqual(agree / (double)Math.Max(1, total), 0.99, piece.Key + ": the mirrored triangles face their normals");
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void AJsMatrixBecomesTheMatrixOfTheMirroredMesh()
        {
            // a head matrix of the golden: the point v of the JS mesh goes to M v; the Unity mesh holds S v, and must be carried to S (M v)
            ManRow man = Gold.men[0];
            double[] m = F64s(man.placements[1].head);
            Matrix4x4 unity = HelmetMeshes.ToUnity(m);
            var probe = new[] { new Vector3(0.03f, -0.07f, 0.11f), new Vector3(-0.2f, 0.4f, -0.3f), Vector3.zero };
            foreach (Vector3 v in probe)
            {
                double x = m[0] * v.x + m[4] * v.y + m[8] * v.z + m[12];
                double y = m[1] * v.x + m[5] * v.y + m[9] * v.z + m[13];
                double z = m[2] * v.x + m[6] * v.y + m[10] * v.z + m[14];
                Vector3 got = unity.MultiplyPoint3x4(new Vector3(v.x, v.y, -v.z));
                Assert.AreEqual(x, got.x, 1e-5);
                Assert.AreEqual(y, got.y, 1e-5);
                Assert.AreEqual(-z, got.z, 1e-5);
            }
        }

        [Test]
        public void TheHelmShaderCompiles()
        {
            Shader shader = Shader.Find(HelmetMeshes.ShaderName);
            Assert.NotNull(shader, HelmetMeshes.ShaderName);
            var errors = new System.Text.StringBuilder();
            foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errors.Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append('\n');
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), errors.ToString());
        }

        [Test]
        public void ThePlumeAndTheCrestGoWhenTheDressEventsSayAndTheDuelsMenAreDressed()
        {
            RecordedJsFrames duel = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "duel.bytes"));
            Assert.IsNotNull(duel.Fighter(0).Dress, "HRPL v7 records the dress");
            var dresser = new HelmetDresser(new HelmetMeshes(Meshes, Sheets, Shader.Find(HelmetMeshes.ShaderName)));
            Assert.IsTrue(dresser.Draws(duel, 0) && dresser.Draws(duel, 1));
            FrameBuffer frame = duel.CreateBuffer();
            duel.ReadFrame(0, frame);
            HelmetMeshes meshes = dresser.Renderer.Meshes;
            ulong plume = 1UL << meshes.GroupOf(Meshes.IndexOf("duel/0:prop:plume:0"));
            ulong crest = 1UL << meshes.GroupOf(Meshes.IndexOf("duel/1:prop:crest:0"));
            Assert.AreEqual(0UL, dresser.HiddenOf(duel, frame, 0, 95), "the plume is on before frame 96");
            Assert.AreEqual(plume, dresser.HiddenOf(duel, frame, 0, 96), "the knight's plume is knocked off at frame 96");
            Assert.AreEqual(plume, dresser.HiddenOf(duel, frame, 0, 800));
            Assert.AreEqual(0UL, dresser.HiddenOf(duel, frame, 1, 569), "the crest is on before frame 570");
            Assert.AreEqual(crest, dresser.HiddenOf(duel, frame, 1, 570), "the samurai's crest is cut away at frame 570");
            Assert.AreEqual(0UL, dresser.HiddenOf(duel, frame, 1, 96), "his plume is not the knight's");
        }

        [Test]
        public void TheRendererDrawsAMansPiecesAndLeavesOutAHiddenGroup()
        {
            Shader shader = Shader.Find(HelmetMeshes.ShaderName);
            var meshes = new HelmetMeshes(Meshes, Sheets, shader);
            var renderer = new HelmetRenderer(meshes, castShadows: false);
            Assert.IsTrue(renderer.Has("duel/0"));
            Assert.IsFalse(renderer.Has("duel/7"));
            Assert.AreEqual(5, renderer.PiecesOf("duel/0").Length);
            Assert.AreEqual(7, renderer.PiecesOf("duel/1").Length, "the samurai: bowl, menpo, two hooks, crest, scabbard, hilt");
            Matrix4x4 head = Matrix4x4.identity, hips = Matrix4x4.identity;
            renderer.Begin();
            renderer.Add("duel/0", head, hips);
            renderer.Add("duel/1", head, hips);
            renderer.Add("duel/9", head, hips);
            renderer.End();
            Assert.AreEqual(12, renderer.Instances, "every piece of both men once");
            ulong plume = 1UL << meshes.GroupOf(Meshes.IndexOf("duel/0:prop:plume:0"));
            renderer.Begin();
            renderer.Add("duel/0", head, hips, plume);
            renderer.End();
            Assert.AreEqual(4, renderer.Instances, "the knight without his plume");
            // a sheet piece wears the sheet's three textures, a plain piece the stand-ins
            Material sheet = meshes.MaterialOf(Meshes.IndexOf("duel/0:headgear:0"));
            Assert.AreEqual(512, sheet.GetTexture("_Albedo").width);
            Assert.AreEqual(1, sheet.GetFloat("_Cut"), "the sallet's sights are cut");
            Assert.AreEqual(1, meshes.MaterialOf(Meshes.IndexOf("duel/0:prop:plume:0")).GetTexture("_Albedo").width);
        }
    }
}
