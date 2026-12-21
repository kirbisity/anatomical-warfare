using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// A Poly Haven tree that came as FBX (not glTF: polyhaven-prep.mjs reads glTF) made ready for the wood the same way: Unity imports the FBX in a staging folder,
    /// each mesh is written as the HFM1 bytes ShowcaseForest reads (a near self and a far self, its leaf cards thinned to a share and each kept card widened, its
    /// bark clustered), its textures beside them (the leaves' alpha put into their colour map's, the roughness as the ARM map's green), and a manifest; then the
    /// staging folder is deleted, so the FBX never enters the build's Poly Haven tables. Run from the live bridge:
    /// <c>exec Hacs.Viewer.Showcase.Editor.TreePrep.IslandTree</c> (the report in unity/Live/treeprep.txt).
    /// </summary>
    public static class TreePrep
    {
        private const string Download = "C:/Users/zyn_z/workspace/hacs-downloads/island_tree_01";
        private const string Staging = "Assets/HacsStaging";
        private const string Id = "island_tree_01";
        private static string Out => "Assets/ThirdParty/PolyHaven/" + Id;
        private static readonly StringBuilder Report = new StringBuilder();

        /// <summary>The near self's leaf triangles at most, and the far self's (the pine's near self is some 300 thousand triangles).</summary>
        public static int NearLeaves = 150000, FarLeaves = 45000;

        public static void Inspect() => Run(false);
        public static void IslandTree() => Run(true);

        private static void Run(bool write)
        {
            Report.Clear();
            try
            {
                string fbx = Stage();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh m = f.sharedMesh;
                    var r = f.GetComponent<MeshRenderer>();
                    Report.Append("mesh ").Append(f.name).Append(": ").Append(m.vertexCount).Append(" vertices, ").Append(m.subMeshCount).Append(" parts; at ")
                        .Append(f.transform.localPosition).Append(" scale ").Append(f.transform.lossyScale).Append(" bounds ").Append(m.bounds).Append('\n');
                    for (int s = 0; s < m.subMeshCount; s++)
                        Report.Append("  part ").Append(s).Append(' ').Append(r != null && s < r.sharedMaterials.Length && r.sharedMaterials[s] != null ? r.sharedMaterials[s].name : "-")
                            .Append(": ").Append(m.GetIndexCount(s) / 3).Append(" triangles\n");
                }
                if (write) Write(model);
            }
            catch (Exception e) { Report.Append("FAILED: ").Append(e).Append('\n'); }
            File.WriteAllText(Path.Combine(Application.dataPath, "../Live/treeprep.txt"), Report.ToString());
            Debug.Log("[treeprep]\n" + Report);
        }

        // (the download copied into a staging folder and imported: the meshes readable, no materials made, no animation)
        private static string Stage()
        {
            string dir = Path.Combine(Application.dataPath, "../" + Staging + "/" + Id);
            Directory.CreateDirectory(dir);
            string fbx = Staging + "/" + Id + "/" + Id + "_1k.fbx";
            if (!File.Exists(Path.Combine(dir, Id + "_1k.fbx"))) File.Copy(Download + "/" + Id + "_1k.fbx", Path.Combine(dir, Id + "_1k.fbx"));
            AssetDatabase.ImportAsset(fbx);
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            bool changed = false;
            if (!importer.isReadable) { importer.isReadable = true; changed = true; }
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.meshCompression != ModelImporterMeshCompression.Off) { importer.meshCompression = ModelImporterMeshCompression.Off; changed = true; }
            if (importer.indexFormat != ModelImporterIndexFormat.UInt32) { importer.indexFormat = ModelImporterIndexFormat.UInt32; changed = true; }
            if (changed) importer.SaveAndReimport();
            return fbx;
        }

        // ---- the writing

        private sealed class Part { public string Name; public List<Vector3> P = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<Vector2> U = new List<Vector2>(); public List<int> I = new List<int>(); }

        private static void Write(GameObject model)
        {
            MeshFilter filter = model.GetComponentsInChildren<MeshFilter>(true)[0];
            Mesh mesh = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            // (the mesh in the model's own frame (the FBX's centimetres and its turn to y up baked in), its foot at y 0 and its trunk's middle at x, z 0)
            Matrix4x4 toModel = filter.transform.localToWorldMatrix;   // (the root is the mesh's holder: its own scale and turn are the FBX's units and axes)
            Vector3[] p = mesh.vertices, n = mesh.normals;
            Vector2[] u = mesh.uv;
            for (int i = 0; i < p.Length; i++) { p[i] = toModel.MultiplyPoint3x4(p[i]); n[i] = toModel.MultiplyVector(n[i]).normalized; }
            var parts = new List<Part>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                string mat = renderer.sharedMaterials[s].name;
                var part = new Part { Name = mat == Id ? Id + "_trunk" : mat };
                int[] tri = mesh.GetTriangles(s);
                var map = new Dictionary<int, int>();
                foreach (int v in tri)
                {
                    if (!map.TryGetValue(v, out int at)) { at = part.P.Count; map[v] = at; part.P.Add(p[v]); part.N.Add(n[v]); part.U.Add(u[v]); }
                    part.I.Add(at);
                }
                parts.Add(part);
            }
            Part trunk = parts.Find(x => x.Name.EndsWith("_trunk"));
            float foot = float.MaxValue; Vector3 mid = Vector3.zero; int low = 0;
            foreach (Vector3 v in trunk.P) foot = Mathf.Min(foot, v.y);
            foreach (Vector3 v in trunk.P) if (v.y < foot + 0.3f) { mid += v; low++; }
            mid /= Mathf.Max(1, low); mid.y = foot;
            foreach (Part x in parts) for (int i = 0; i < x.P.Count; i++) x.P[i] -= mid;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (Part x in parts) foreach (Vector3 v in x.P) b.Encapsulate(v);
            Report.Append("the tree: foot moved by ").Append(mid).Append(", bounds ").Append(b).Append('\n');

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + Out));
            WriteSelf(parts, "", NearLeaves, 0f);
            WriteSelf(parts, "_far", FarLeaves, 0.12f);
            Textures();
            var lines = new List<string>();
            foreach (string far in new[] { "", "_far" })
            {
                lines.Clear();
                lines.Add("mat " + Id + "_trunk " + Id + "_trunk_diff_1k.jpg " + Id + "_trunk_nor_gl_1k.png " + Id + "_trunk_arm_1k.png");
                lines.Add("mat " + Id + "_branches " + Id + "_branches_diff_1k.png " + Id + "_branches_nor_gl_1k.png " + Id + "_branches_arm_1k.png");
                lines.Add("mat " + Id + "_leaves " + Id + "_leaves_diff_1k.png " + Id + "_leaves_nor_gl_1k.png " + Id + "_leaves_arm_1k.png cut");
                var names = new List<string>();
                foreach (Part x in parts) names.Add(x.Name);
                lines.Add("mesh " + Id + "_a" + far + ".bytes " + string.Join(",", names));
                File.WriteAllText(Path.Combine(Application.dataPath, "../" + Out + "/" + Id + far + ".txt"), string.Join("\n", lines) + "\n");
            }
            File.WriteAllText(Path.Combine(Application.dataPath, "../" + Out + "/" + Id + ".json"),
                "{\n \"id\": \"" + Id + "\",\n \"source\": \"https://polyhaven.com/a/" + Id + "\",\n \"licence\": \"CC0\",\n \"authors\": \"Rob Tuytel, Rico Cilliers\",\n \"from\": \"the 1k FBX, made ready by Hacs.Viewer.Showcase.Editor.TreePrep\"\n}\n");
            AssetDatabase.DeleteAsset(Staging);
            AssetDatabase.Refresh();
            // (the leaf cards' cut-out kept through the mip levels: without it a far crown's alpha averaged under the cut and its leaves vanished, a bare tree at 100 m)
            if (AssetImporter.GetAtPath(Out + "/" + Id + "_leaves_diff_1k.png") is TextureImporter leaves)
            {
                leaves.alphaSource = TextureImporterAlphaSource.FromInput; leaves.mipMapsPreserveCoverage = true; leaves.alphaTestReferenceValue = 0.4f;
                leaves.SaveAndReimport();
            }
            Report.Append("written to ").Append(Out).Append("; the staging folder deleted\n");
        }

        // (one self: the leaf and twig cards thinned to about `leaves` triangles in all, each kept card grown so the crown keeps its cover; the trunk clustered on `cell` m (0: as it is))
        private static void WriteSelf(List<Part> parts, string suffix, int leaves, float cell)
        {
            long cards = 0;
            foreach (Part x in parts) if (!x.Name.EndsWith("_trunk")) cards += x.I.Count / 3;
            double share = Math.Min(1.0, leaves / (double)cards);
            var outParts = new List<Part>();
            foreach (Part x in parts)
                outParts.Add(x.Name.EndsWith("_trunk") ? (cell > 0f ? Cluster(x, cell) : x) : Thin(x, share));
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write((byte)'H'); w.Write((byte)'F'); w.Write((byte)'M'); w.Write((byte)'1');
            w.Write(outParts.Count);
            long total = 0;
            foreach (Part x in outParts)
            {
                byte[] name = Encoding.UTF8.GetBytes(x.Name);
                w.Write(name.Length); w.Write(name);
                w.Write(x.P.Count); w.Write(x.I.Count);
                for (int i = 0; i < x.P.Count; i++)
                {
                    w.Write(x.P[i].x); w.Write(x.P[i].y); w.Write(x.P[i].z);
                    w.Write((sbyte)Mathf.RoundToInt(x.N[i].x * 127f)); w.Write((sbyte)Mathf.RoundToInt(x.N[i].y * 127f)); w.Write((sbyte)Mathf.RoundToInt(x.N[i].z * 127f)); w.Write((byte)0);
                    w.Write(x.U[i].x); w.Write(x.U[i].y);
                }
                foreach (int i in x.I) w.Write((uint)i);
                total += x.I.Count / 3;
                Report.Append("  ").Append(Id).Append("_a").Append(suffix).Append(' ').Append(x.Name).Append(": ").Append(x.I.Count / 3).Append(" triangles\n");
            }
            w.Flush();
            File.WriteAllBytes(Path.Combine(Application.dataPath, "../" + Out + "/" + Id + "_a" + suffix + ".bytes"), stream.ToArray());
            Report.Append(Id).Append("_a").Append(suffix).Append(": ").Append(total).Append(" triangles (cards kept ").Append(share.ToString("0.000")).Append(")\n");
        }

        // (the connected pieces (a card, a sprig) kept one in 1/share, each grown about its middle by 0.8 / sqrt(share), as ShowcaseForest.ThinParts does)
        private static Part Thin(Part x, double share)
        {
            if (share >= 1.0) return x;
            int n = x.P.Count;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int t = 0; t < x.I.Count; t += 3) { int a = Find(x.I[t]); int b = Find(x.I[t + 1]); if (a != b) parent[b] = a; int c = Find(x.I[t + 2]); a = Find(a); if (c != a) parent[c] = a; }
            var sum = new Vector3[n]; var count = new int[n];
            for (int i = 0; i < n; i++) { int r = Find(i); sum[r] += x.P[i]; count[r]++; }
            float grow = (float)Math.Min(6.0, 0.8 / Math.Sqrt(share));
            var keep = new bool[n];
            for (int r = 0; r < n; r++) if (count[r] > 0) { uint h = (uint)r * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; keep[r] = (h & 0xffffff) / 16777216.0 < share; }
            var o = new Part { Name = x.Name };
            var map = new int[n];
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                map[i] = -1;
                if (!keep[r]) continue;
                Vector3 c = sum[r] / count[r];
                map[i] = o.P.Count; o.P.Add(c + (x.P[i] - c) * grow); o.N.Add(x.N[i]); o.U.Add(x.U[i]);
            }
            for (int t = 0; t < x.I.Count; t += 3) if (map[x.I[t]] >= 0) { o.I.Add(map[x.I[t]]); o.I.Add(map[x.I[t + 1]]); o.I.Add(map[x.I[t + 2]]); }
            return o;
        }

        // (vertex clustering: the vertices of a cell, on one side of a seam of the texture, become one)
        private static Part Cluster(Part x, float cell)
        {
            var cells = new Dictionary<(int, int, int, int, int), int>();
            var o = new Part { Name = x.Name };
            var counts = new List<int>();
            var map = new int[x.P.Count];
            for (int i = 0; i < x.P.Count; i++)
            {
                Vector3 v = x.P[i];
                var key = (Mathf.RoundToInt(v.x / cell), Mathf.RoundToInt(v.y / cell), Mathf.RoundToInt(v.z / cell), Mathf.FloorToInt(x.U[i].x * 2), Mathf.FloorToInt(x.U[i].y * 2));
                if (!cells.TryGetValue(key, out int at)) { at = o.P.Count; cells[key] = at; o.P.Add(Vector3.zero); o.N.Add(Vector3.zero); o.U.Add(Vector2.zero); counts.Add(0); }
                o.P[at] += v; o.N[at] += x.N[i]; o.U[at] += x.U[i]; counts[at]++;
                map[i] = at;
            }
            for (int i = 0; i < o.P.Count; i++) { o.P[i] /= counts[i]; o.N[i] = o.N[i].normalized; o.U[i] /= counts[i]; }
            for (int t = 0; t < x.I.Count; t += 3)
            {
                int a = map[x.I[t]], b = map[x.I[t + 1]], c = map[x.I[t + 2]];
                if (a != b && b != c && a != c) { o.I.Add(a); o.I.Add(b); o.I.Add(c); }
            }
            return o;
        }

        // ---- the textures: colour (the leaves' alpha put in), normal (from EXR for the trunk), and an ARM map (occlusion 1, the roughness, metal 0)

        private static void Textures()
        {
            string tex = Download + "/textures/";
            string stage = Staging + "/" + Id + "/";
            string disk = Path.Combine(Application.dataPath, "../" + stage);
            foreach (string f in Directory.GetFiles(tex)) { string to = Path.Combine(disk, Path.GetFileName(f)); if (!File.Exists(to)) File.Copy(f, to); }
            AssetDatabase.Refresh();
            Texture2D Read(string file, bool linear)
            {
                string path = stage + file;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.isReadable = true; importer.sRGBTexture = !linear; importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.textureType = TextureImporterType.Default; importer.npotScale = TextureImporterNPOTScale.None; importer.mipmapEnabled = false;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            void Save(Texture2D t, string file) => File.WriteAllBytes(Path.Combine(Application.dataPath, "../" + Out + "/" + file), t.EncodeToPNG());
            Texture2D Made(Texture2D like) => new Texture2D(like.width, like.height, TextureFormat.RGBA32, false, true);

            // trunk
            File.Copy(tex + Id + "_diff_1k.jpg", Path.Combine(Application.dataPath, "../" + Out + "/" + Id + "_trunk_diff_1k.jpg"), true);
            Texture2D nor = Read(Id + "_nor_gl_1k.exr", true), rough = Read(Id + "_rough_1k.exr", true);
            Texture2D norOut = Made(nor); Color[] c = nor.GetPixels(); for (int i = 0; i < c.Length; i++) c[i] = new Color(Mathf.Clamp01(c[i].r), Mathf.Clamp01(c[i].g), Mathf.Clamp01(c[i].b), 1f); norOut.SetPixels(c); Save(norOut, Id + "_trunk_nor_gl_1k.png");
            Save(Arm(rough, Made(rough)), Id + "_trunk_arm_1k.png");
            // leaves and branches
            foreach (string part in new[] { "leaves", "branches" })
            {
                Texture2D diff = Read(Id + "_" + part + "_diff_1k.png", false);
                Texture2D cut = part == "leaves" ? Read(Id + "_leaves_alpha_1k.png", true) : null;
                var outDiff = new Texture2D(diff.width, diff.height, TextureFormat.RGBA32, false, false);
                Color32[] d = diff.GetPixels32();
                if (cut != null) { Color[] a = cut.GetPixels(); for (int i = 0; i < d.Length; i++) d[i].a = (byte)Mathf.RoundToInt(Mathf.Clamp01(a[i].r) * 255f); }
                long clear = 0; foreach (Color32 px in d) if (px.a < 128) clear++;
                Report.Append(part).Append(": ").Append(diff.width).Append('x').Append(diff.height).Append(", ").Append((100.0 * clear / d.Length).ToString("0")).Append("% cut away\n");
                outDiff.SetPixels32(d); Save(outDiff, Id + "_" + part + "_diff_1k.png");
                File.Copy(tex + Id + "_" + part + "_nor_gl_1k.png", Path.Combine(Application.dataPath, "../" + Out + "/" + Id + "_" + part + "_nor_gl_1k.png"), true);
                Texture2D r = Read(Id + "_" + part + "_rough_1k.png", true);
                Save(Arm(r, Made(r)), Id + "_" + part + "_arm_1k.png");
            }
        }

        private static Texture2D Arm(Texture2D rough, Texture2D into)
        {
            Color[] c = rough.GetPixels();
            for (int i = 0; i < c.Length; i++) c[i] = new Color(1f, Mathf.Clamp01(c[i].r), 0f, 1f);
            into.SetPixels(c);
            return into;
        }
    }
}
