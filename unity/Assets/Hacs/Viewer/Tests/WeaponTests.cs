using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G6 (weapons and shields) against its golden (unity/Tools~/golden/weapons.mjs, Tests/Golden/weapons.json): the data file of the JS page's meshes
    /// is the one the golden tool builds (every kind: counts, box, a sha256 of its bytes), the Unity meshes are those meshes mirrored (the kinds the pilot
    /// fights draw and the hard primitives, whole), and the viewer's matrices put a weapon and a shield where the JS's updateArms put them (from the replay's
    /// quantised arms channels, within the quantum's reach).
    /// </summary>
    public class WeaponTests
    {
        [Serializable] private class Golden { public PilotRow[] pilots; public MeshRow[] meshes; public Placement[] placements; }
        [Serializable] private class PilotRow { public string replay; public string[] weapons, shields; }
        [Serializable]
        private class MeshRow
        {
            public string key, sha256;
            public int kind, vertices, triangles;
            public uint defaultTint;
            public double[] box;
            public double agree;
            public Whole full;
        }
        [Serializable] private class Whole { public string positions, normals, rgba, smooth, metal, indices; }
        [Serializable] private class Placement { public string replay; public int frame, fighter; public double[] main, off, shield; }

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static WeaponMeshFile _file;
        private static Golden Gold => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "weapons.json")));
        private static WeaponMeshFile Meshes => _file ??= WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));

        private static string Hex(byte[] hash)
        {
            var text = new System.Text.StringBuilder();
            foreach (byte b in hash) text.Append(b.ToString("x2"));
            return text.ToString();
        }

        [Test]
        public void TheDataFileHasEveryKindTheGoldenHas_CountsBoxAndBytesTheSame()
        {
            Assert.AreEqual(Gold.meshes.Length, Meshes.Entries.Length, "kinds");
            using SHA256 sha = SHA256.Create();
            for (int m = 0; m < Gold.meshes.Length; m++)
            {
                MeshRow want = Gold.meshes[m];
                WeaponMeshFile.Entry got = Meshes.Entries[m];
                string at = want.key + " (" + (want.kind == 0 ? "weapon" : "shield") + ")";
                Assert.AreEqual(want.key, got.Key, "order " + m);
                Assert.AreEqual(want.kind, got.Kind, at);
                Assert.AreEqual(want.vertices, got.Vertices, at + " vertices");
                Assert.AreEqual(want.triangles, got.Indices.Length / 3, at + " triangles");
                Assert.AreEqual(want.defaultTint, got.DefaultTint, at + " paint");
                float[] box = { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
                for (int i = 0; i < got.Positions.Length; i += 3)
                    for (int k = 0; k < 3; k++) { box[k] = Mathf.Min(box[k], got.Positions[i + k]); box[3 + k] = Mathf.Max(box[3 + k], got.Positions[i + k]); }
                if (got.Vertices == 0) continue;
                for (int k = 0; k < 6; k++) Assert.AreEqual(want.box[k], box[k], 1e-6, at + " box " + k);
                Assert.AreEqual(want.sha256, Hex(sha.ComputeHash(Meshes.Raw, got.BodyAt, got.BodyLength)), at + " bytes");
                for (int t = 0; t < got.Indices.Length; t++) Assert.That(got.Indices[t], Is.InRange(0, got.Vertices - 1), at + " index " + t);
            }
        }

        [Test]
        public void EveryKindThePilotFightsHoldHasAMesh()
        {
            foreach (PilotRow pilot in Gold.pilots)
            {
                foreach (string kind in pilot.weapons) Assert.GreaterOrEqual(Meshes.IndexOf(kind, 0), 0, pilot.replay + " weapon " + kind);
                foreach (string kind in pilot.shields) Assert.GreaterOrEqual(Meshes.IndexOf(kind, 1), 0, pilot.replay + " shield " + kind);
            }
        }

        private static float[] F32(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        private static ushort[] U16(string b64)
        {
            byte[] bytes = Convert.FromBase64String(b64);
            var values = new ushort[bytes.Length / 2];
            Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length);
            return values;
        }

        [Test]
        public void TheUnityMeshesAreTheJsMeshesMirroredInZ_Positions_Normals_Colours_Triangles()
        {
            int whole = 0;
            foreach (MeshRow want in Gold.meshes)
            {
                // JsonUtility gives a class field that is absent from the JSON an empty object, not null
                if (want.full == null || string.IsNullOrEmpty(want.full.positions) || want.vertices == 0) continue;
                whole++;
                string at = want.key;
                WeaponMeshFile.Entry entry = Meshes.Entries[Meshes.IndexOf(want.key, want.kind)];
                Mesh mesh = WeaponMeshes.Make(entry);
                try
                {
                    float[] p = F32(want.full.positions), n = F32(want.full.normals);
                    byte[] rgba = Convert.FromBase64String(want.full.rgba), smooth = Convert.FromBase64String(want.full.smooth), metal = Convert.FromBase64String(want.full.metal);
                    ushort[] indices = U16(want.full.indices);
                    Vector3[] v = mesh.vertices, normals = mesh.normals;
                    Color[] colours = mesh.colors;
                    Vector2[] uv = mesh.uv;
                    int[] triangles = mesh.triangles;
                    Assert.AreEqual(want.vertices, v.Length, at);
                    float worst = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        worst = Mathf.Max(worst, Mathf.Abs(v[i].x - p[i * 3]), Mathf.Abs(v[i].y - p[i * 3 + 1]), Mathf.Abs(v[i].z + p[i * 3 + 2]));
                        worst = Mathf.Max(worst, Mathf.Abs(normals[i].x - n[i * 3]), Mathf.Abs(normals[i].y - n[i * 3 + 1]), Mathf.Abs(normals[i].z + n[i * 3 + 2]));
                        // (D61: the JS's sRGB bytes reach the mesh linear, LookColor; the tint weight as it is)
                        Assert.AreEqual(Mathf.GammaToLinearSpace(rgba[i * 4] / 255f), colours[i].r, 1e-5f, at + " r " + i);
                        Assert.AreEqual(rgba[i * 4 + 3] / 255f, colours[i].a, 1e-5f, at + " tint " + i);
                        Assert.AreEqual(smooth[i] / 255f, uv[i].x, 1e-6f, at + " smooth");
                        Assert.AreEqual(metal[i] / 255f, uv[i].y, 1e-6f, at + " metal");
                    }
                    Assert.Less(worst, 1e-5f, at + ": the largest difference of a position or a normal");
                    Assert.AreEqual(indices.Length, triangles.Length, at);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        // the JS triangle (a, b, c) is Unity's (a, c, b): one mirror turns its face inside out, the swap turns it back
                        Assert.AreEqual(indices[t], triangles[t], at + " a " + t);
                        Assert.AreEqual(indices[t + 1], triangles[t + 2], at + " b " + t);
                        Assert.AreEqual(indices[t + 2], triangles[t + 1], at + " c " + t);
                    }
                    // Unity's front face is the clockwise one: its normal is cross(b - a, c - a) of the triangle as stored. The mirrored winding is right when
                    // that agrees with the vertices' normals, as the golden measured the JS's (counter-clockwise) triangles to
                    int agree = 0, total = 0;
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 a = v[triangles[t]], b = v[triangles[t + 1]], c = v[triangles[t + 2]];
                        Vector3 cross = Vector3.Cross(b - a, c - a);
                        if (cross.sqrMagnitude < 1e-16f) continue;
                        total++;
                        if (Vector3.Dot(cross, normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]]) > 0) agree++;
                    }
                    Assert.GreaterOrEqual(agree / (double)total, want.agree - 1e-3, at + ": faces and normals agree as they do in the JS (" + want.agree + ")");
                    Assert.GreaterOrEqual(agree / (double)total, 0.97, at + ": faces turned the right way");
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
            Assert.GreaterOrEqual(whole, 40, "the golden holds the pilot fights' kinds and the hard primitives whole");
        }

        // ---- where they stand

        private static Vector3 Js(double[] m, Vector3 q) => new Vector3(
            (float)(m[0] * q.x + m[4] * q.y + m[8] * q.z + m[12]), (float)(m[1] * q.x + m[5] * q.y + m[9] * q.z + m[13]), (float)(m[2] * q.x + m[6] * q.y + m[10] * q.z + m[14]));

        private static readonly Vector3[] Probes = { Vector3.zero, new Vector3(0, 1, 0), new Vector3(0.03f, 0.5f, 0.02f), new Vector3(0, -0.3f, 0.05f), new Vector3(0, 1.6f, 0), new Vector3(0.2f, 0.1f, 0.03f) };

        [Test]
        public void AWeaponAndAShieldStandWhereUpdateArmsPutThem_WithinTheQuantum()
        {
            Assert.GreaterOrEqual(Gold.placements.Length, 20, "the golden samples the small fights");
            int weapons = 0, shields = 0;
            foreach (Placement want in Gold.placements)
            {
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", want.replay + ".bytes"));
                Assert.IsTrue(replay.HasArms, want.replay);
                FrameBuffer f = replay.CreateBuffer();
                replay.ReadFrame(want.frame, f);
                int i = want.fighter;
                string at = want.replay + " frame " + want.frame + " fighter " + i;
                Assert.AreEqual(want.main.Length == 16, FrameFlags.HasMain(f.Flags[i]), at + " main held");
                Assert.AreEqual(want.off.Length == 16, FrameFlags.HasOff(f.Flags[i]), at + " off held");
                Assert.AreEqual(want.shield.Length == 16, FrameFlags.HasShield(f.Flags[i]), at + " shield held");
                foreach (var (js, arms) in new[] { (want.main, f.MainArms), (want.off, f.OffArms) })
                {
                    if (js.Length != 16) continue;
                    weapons++;
                    Assert.IsTrue(WeaponPlacement.Weapon(arms, i * 9, out Matrix4x4 m), at);
                    foreach (Vector3 q in Probes)
                    {
                        Vector3 wantAt = Js(js, q);
                        wantAt.z = -wantAt.z;
                        Vector3 got = m.MultiplyPoint3x4(new Vector3(q.x, q.y, -q.z));
                        Assert.Less((got - wantAt).magnitude, 4e-3f, at + " weapon point " + q);
                    }
                }
                if (want.shield.Length == 16)
                {
                    shields++;
                    Assert.Greater(f.ShieldKind[i], 0, at + " shield kind");
                    Assert.Less(f.ShieldKind[i], replay.Shields.Count + 1);
                    var centre = new Vector3(f.ShieldCentre[i * 3], f.ShieldCentre[i * 3 + 1], f.ShieldCentre[i * 3 + 2]);
                    Assert.IsTrue(WeaponPlacement.Shield(f.ShieldFacing, i * 3, centre, out Matrix4x4 m), at);
                    foreach (Vector3 q in Probes)
                    {
                        Vector3 wantAt = Js(want.shield, q * 0.4f);
                        wantAt.z = -wantAt.z;
                        Vector3 got = m.MultiplyPoint3x4(new Vector3(q.x * 0.4f, q.y * 0.4f, -q.z * 0.4f));
                        Assert.Less((got - wantAt).magnitude, 4e-3f, at + " shield point " + q);
                    }
                }
            }
            Assert.Greater(weapons, 20, "weapons placed");
            Assert.Greater(shields, 0, "the mounted fight's kalkan");
        }

        [Test]
        public void TheRendererDrawsTheMeshesAndTheirInstancesWithoutAllocating()
        {
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            var shader = Shader.Find(BattleViewer.PropShader);
            Assert.NotNull(shader, "the shader is in the project");
            var material = new Material(shader) { enableInstancing = true };
            var meshes = new WeaponMeshes(Meshes);
            var renderer = new WeaponRenderer(meshes, material, false);
            FrameBuffer f = replay.CreateBuffer();
            renderer.Bind(replay);
            int drawn = 0;
            // (the first frames make the batches; the allocation is counted after them, over the real path: Begin, Add, End)
            for (int pass = 0; pass < 2; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int frame = 0; frame < 200; frame += 4)
                {
                    replay.ReadFrame(frame, f);
                    renderer.Begin();
                    for (int i = 0; i < f.FighterCount; i++) renderer.Add(f, i);
                    renderer.End();
                    if (pass == 1) drawn += renderer.Instances;
                }
                long grown = GC.GetAllocatedBytesForCurrentThread() - before;
                if (pass == 1) Assert.LessOrEqual(grown, 4096, "bytes allocated by 50 frames of the draw path, ReadFrame included (it allocates none)");
            }
            Assert.Greater(drawn, 50, "instances drawn: the lance, the bow and the kalkan of two riders");
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
