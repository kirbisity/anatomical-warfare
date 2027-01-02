using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A story's living rock as one weathered mass: the surface baked from the place's own boxes (Tools~/story/make_dunnottar_crag.py: Resources/hacs-crag-&lt;story&gt;.bytes), in the place's
    /// plan, and which of those boxes need not be drawn any more. Nothing of it is walked; the simulation keeps its boxes.
    /// </summary>
    public sealed class ScotsCrag : IDisposable
    {
        /// <summary>One piece of the rock: its points and ways out in the plan (east, up, north), how open each is to the sky and how near under the brink (0..1), its triangles.</summary>
        public sealed class Piece
        {
            public Vector3[] Points, Normals;
            public Color32[] Shade;
            public int[] Triangles;
        }

        /// <summary>The baked rock, read: its pieces; each file's number of solids when it was baked; the solids not drawn, as (file, index).</summary>
        public sealed class Baked
        {
            public readonly List<Piece> Pieces = new List<Piece>();
            public int[] Solids;
            public readonly List<(int File, int Index)> Gone = new List<(int, int)>();

            /// <summary>The solids of a file the mass has taken the place of; none where the file has changed since it was baked (then its boxes are all drawn, and the log says so).</summary>
            public HashSet<int> GoneOf(int file, int solids)
            {
                var gone = new HashSet<int>();
                if (Solids == null || file >= Solids.Length) return gone;
                if (Solids[file] != solids) { Debug.LogWarning("[places] the rock was baked of other ground (file " + file + ": " + Solids[file] + " solids, now " + solids + "): run make_dunnottar_crag.py"); return gone; }
                foreach ((int f, int index) in Gone) if (f == file) gone.Add(index);
                return gone;
            }
        }

        public static Baked Read(byte[] bytes)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (r.ReadByte() != 'C' || r.ReadByte() != 'R' || r.ReadByte() != 'A' || r.ReadByte() != 'G' || r.ReadInt32() != 1) throw new FormatException("not a baked rock of this version");
            var low = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var high = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Vector3 size = (high - low) / 65535f;
            var baked = new Baked { Solids = new int[r.ReadInt32()] };
            for (int i = 0; i < baked.Solids.Length; i++) baked.Solids[i] = r.ReadInt32();
            int gone = r.ReadInt32();
            for (int i = 0; i < gone; i++) { int file = r.ReadInt32(); baked.Gone.Add((file, r.ReadInt32())); }
            int pieces = r.ReadInt32();
            for (int p = 0; p < pieces; p++)
            {
                int points = r.ReadInt32(), corners = r.ReadInt32();
                var piece = new Piece { Points = new Vector3[points], Normals = new Vector3[points], Shade = new Color32[points], Triangles = new int[corners] };
                for (int i = 0; i < points; i++) { float x = r.ReadUInt16(), y = r.ReadUInt16(), z = r.ReadUInt16(); piece.Points[i] = low + new Vector3(x * size.x, y * size.y, z * size.z); }
                for (int i = 0; i < points; i++) { float x = r.ReadSByte(), y = r.ReadSByte(), z = r.ReadSByte(); piece.Normals[i] = new Vector3(x, y, z).normalized; }
                for (int i = 0; i < points; i++) { byte open = r.ReadByte(); piece.Shade[i] = new Color32(open, r.ReadByte(), 0, 255); }
                for (int i = 0; i < corners; i++) piece.Triangles[i] = r.ReadUInt16();
                baked.Pieces.Add(piece);
            }
            return baked;
        }

        /// <summary>The baked rock of a story, or null for none.</summary>
        public static Baked Of(string story)
        {
            TextAsset file = Resources.Load<TextAsset>("hacs-crag-" + story);
            if (file == null) return null;
            Baked baked = Read(file.bytes);
            Resources.UnloadAsset(file);
            return baked;
        }

        // ---- standing ---------------------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>The rock's two colours, the turf's, the sea's line (x high water, y the splash over it, z low water, w how dark wet rock is), the scans' sizes: knobs, TO TUNE LIVE.</summary>
        public static Color Rock = new Color(0.62f, 0.55f, 0.51f), Red = new Color(0.66f, 0.47f, 0.38f), Turf = new Color(0.44f, 0.43f, 0.26f), TurfDead = new Color(0.58f, 0.49f, 0.33f);
        public static Vector4 Tide = new Vector4(3.5f, 5f, 0f, 0.42f), Scale = new Vector4(4.2f, 15f, 2.6f, 1.5f);
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        public Material Material { get; private set; }
        public int Triangles { get; private set; }

        /// <summary>The rock's material alone (the boxes still drawn of the same rock wear it too: PlaceKit.Use), with the knobs on it; null where its shader is missing.</summary>
        public static ScotsCrag Make()
        {
            Shader shader = Shader.Find("Hacs/Showcase/Crag");
            if (shader == null || !shader.isSupported) return null;
            var crag = new ScotsCrag();
            var m = new Material(shader) { name = "Story crag", hideFlags = HideFlags.DontSave };
            void Map(string property, string path) { if (ShowcaseForest.Load != null && ShowcaseForest.Load(path, typeof(Texture)) is Texture t) m.SetTexture(property, t); else Debug.LogWarning("[places] no map " + path + " for the rock"); }
            const string scans = "Assets/ThirdParty/AmbientCG/";
            Map("_BaseMap", scans + "Rock030/Rock030_2K-JPG_Color.jpg");
            Map("_NormalMap", scans + "Rock030/Rock030_2K-JPG_NormalGL.jpg");
            Map("_TurfMap", scans + "Grass004/Grass004_2K-JPG_Color.jpg");
            crag.Material = m;
            crag._owned.Add(m);
            crag.Retune();
            return crag;
        }

        /// <summary>Stand the rock under <paramref name="parent"/>; <paramref name="north"/>: the plan's north in Unity's z.</summary>
        public void Stand(Baked baked, Func<double, double> north, Transform parent)
        {
            bool turned = north(1) < 0;
            foreach (Piece piece in baked.Pieces)
            {
                var points = piece.Points;
                var ways = piece.Normals;
                var triangles = piece.Triangles;
                if (turned)
                {
                    points = new Vector3[points.Length]; ways = new Vector3[points.Length]; triangles = (int[])triangles.Clone();
                    for (int i = 0; i < points.Length; i++) { points[i] = new Vector3(piece.Points[i].x, piece.Points[i].y, -piece.Points[i].z); ways[i] = new Vector3(piece.Normals[i].x, piece.Normals[i].y, -piece.Normals[i].z); }
                    for (int i = 0; i < triangles.Length; i += 3) (triangles[i], triangles[i + 1]) = (triangles[i + 1], triangles[i]);
                }
                var mesh = new Mesh { name = "Story crag", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(points); mesh.SetNormals(ways); mesh.SetColors(piece.Shade); mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var go = new GameObject("Story crag") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                _owned.Add(mesh);
                _owned.Add(go);
                Triangles += triangles.Length / 3;
            }
        }

        /// <summary>Where the rock stands out of the water at a level (m): a point of it every <paramref name="apart"/> m, in Unity's world.</summary>
        public static List<Vector3> Waterline(Baked baked, Func<double, double> north, float level, float apart = 7f)
        {
            var line = new List<Vector3>();
            var taken = new HashSet<(int, int)>();
            foreach (Piece piece in baked.Pieces)
                for (int i = 0; i < piece.Points.Length; i++)
                {
                    Vector3 p = piece.Points[i];
                    if (Mathf.Abs(p.y - level) > 0.5f || piece.Normals[i].y > 0.6f || !taken.Add((Mathf.FloorToInt(p.x / apart), Mathf.FloorToInt(p.z / apart)))) continue;
                    line.Add(new Vector3(p.x, level, (float)north(p.z)));
                }
            return line;
        }

        /// <summary>The knobs put on the rock again.</summary>
        public void Retune()
        {
            if (Material == null) return;
            Material.SetColor("_Rock", Rock); Material.SetColor("_RockRed", Red); Material.SetColor("_Turf", Turf); Material.SetColor("_TurfDead", TurfDead);
            Material.SetVector("_Tide", Tide); Material.SetVector("_Scale", Scale);
        }

        public void Dispose()
        {
            foreach (UnityEngine.Object one in _owned) if (one != null) UnityEngine.Object.DestroyImmediate(one);
            _owned.Clear();
            Material = null;
        }
    }
}
