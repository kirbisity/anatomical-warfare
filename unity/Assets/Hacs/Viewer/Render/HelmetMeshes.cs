using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Unity meshes, textures and materials of <see cref="HelmetMeshFile"/>'s pieces, made once. The JS world is right handed and Unity's is not: each mesh is
    /// laid in the simulation's axes as they are drawn (SimDrawn), as the lofted bodies and the weapons are (RENDER-PORT.md, Axes).
    /// A vertex carries the albedo in its colour (alpha 255: a back face), its sheet coordinates in uv0, its roughness (x) and metalness (y) in uv1, and whether it is a hat's lacquer (z). The sheets' images
    /// become textures of the same mirroring: the page's first row is the image's top, Unity's is the bottom, so the rows are turned over.
    /// </summary>
    public sealed class HelmetMeshes
    {
        public const string ShaderName = "Hacs/Helm";
        private static readonly int AlbedoId = Shader.PropertyToID("_Albedo"), NormalId = Shader.PropertyToID("_Normal"), OrmId = Shader.PropertyToID("_Orm"),
            ModeId = Shader.PropertyToID("_Mode"), CutId = Shader.PropertyToID("_Cut"), ReliefId = Shader.PropertyToID("_Relief"), MaskTintId = Shader.PropertyToID("_MaskTint");

        private readonly HelmetMeshFile _file;
        private readonly HelmetSheetFile _sheets;
        private readonly Shader _shader;
        private readonly Mesh[] _meshes;
        private readonly Material[] _materials;
        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<HelmetSheetFile.Image, Texture2D> SheetTextures = new Dictionary<HelmetSheetFile.Image, Texture2D>();
        private readonly Dictionary<string, Material> _byClass = new Dictionary<string, Material>();
        private readonly List<string> _groups = new List<string>();
        private readonly int[] _groupOf;
        private Texture2D _white, _flat;

        public HelmetMeshes(HelmetMeshFile file, HelmetSheetFile sheets, Shader shader)
        {
            _file = file;
            _sheets = sheets;
            _shader = shader;
            _meshes = new Mesh[file.Pieces.Length];
            _materials = new Material[file.Pieces.Length];
            _groupOf = new int[file.Pieces.Length];
            for (int i = 0; i < _groupOf.Length; i++)
            {
                string group = file.Pieces[i].Group;
                int at = _groups.IndexOf(group);
                if (at < 0) { at = _groups.Count; _groups.Add(group); }
                _groupOf[i] = at;
            }
        }

        /// <summary>The meshes and sheets baked into Resources (hacs-helmets, hacs-helmsheets), or null if the files or the shader are not there.</summary>
        public static HelmetMeshes FromResources()
        {
            using (LoadLap.Time("prepare: helmet meshes read")) return Read();
        }

        private static HelmetMeshes Read()
        {
            Shader shader = ShaderLookup.Find(ShaderName);
            if (shader == null) return null;
            // (lane 6: each file read once and its TextAsset let go: ResourceBytes)
            byte[] meshes = ResourceBytes.Take("hacs-helmets");
            if (meshes == null) return null;
            byte[] sheets = ResourceBytes.Take("hacs-helmsheets");
            return new HelmetMeshes(HelmetMeshFile.FromBytes(meshes, keepRaw: false, lazy: true), sheets == null ? null : HelmetSheetFile.FromBytes(sheets, lazy: true), shader);
        }

        public HelmetMeshFile File => _file;
        /// <summary>The helmets' sheets and the shader (another file's pieces drawn in the same sheets: HelmetLooks).</summary>
        public HelmetSheetFile Sheets => _sheets;
        /// <summary>A second file of sheets, looked in where <see cref="Sheets"/> has none of that name (the looks' own sheets over the replays': HelmetDresser).</summary>
        public HelmetSheetFile MoreSheets { get; set; }
        public Shader Shader => _shader;
        public int Count => _meshes.Length;
        /// <summary>The distinct group names ("headgear", "prop:plume", "prop:crest", "sheath", "hilt:dagger" ...) in the order the file first has them; a piece's index into it is <see cref="GroupOf"/>.</summary>
        public IReadOnlyList<string> Groups => _groups;
        public int GroupOf(int piece) => _groupOf[piece];

        /// <summary>The mesh of piece <paramref name="index"/>, made on first use.</summary>
        public Mesh Get(int index) => _meshes[index] ??= Make(_file.Pieces[index]);

        /// <summary>The piece's material, made on first use (one a sheet, mode and lacquer; pieces that share them share it).</summary>
        public Material MaterialOf(int index) => _materials[index] ??= MakeMaterial(_file.Pieces[index]);

        /// <summary>The mesh of a baked piece as Unity has it: as SimDrawn lays it, with tangents for the sheet's normal map. <paramref name="laid"/> and <paramref name="laidNormals"/>: where the fit laid its cloth over a head (HelmetFit), in place of the baked points.</summary>
        public static Mesh Make(HelmetPiece p, float[] laid = null, float[] laidNormals = null)
        {
            float[] at = laid ?? p.Positions, to = laidNormals ?? p.Normals;
            int n = p.Vertices;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var colours = new Color32[n];
            var uv = new Vector2[n];
            var pbr = new List<Vector3>(n);
            float hat = Hat(p) ? 1f : 0f;
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(at[i * 3], at[i * 3 + 1], SimDrawn.Z(at[i * 3 + 2]));
                normals[i] = new Vector3(to[i * 3], to[i * 3 + 1], SimDrawn.Z(to[i * 3 + 2]));
                colours[i] = new Color32(p.Rgba[i * 4], p.Rgba[i * 4 + 1], p.Rgba[i * 4 + 2], p.Rgba[i * 4 + 3]);
                uv[i] = new Vector2(p.Uv[i * 2], p.Uv[i * 2 + 1]);
                pbr.Add(new Vector3(p.Rough[i] / 100f, p.Metal[i] / 255f, hat));
            }
            var triangles = new int[p.Indices.Length];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                triangles[t] = p.Indices[t];
                triangles[t + 1] = p.Indices[t + SimDrawn.B];
                triangles[t + 2] = p.Indices[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = "helmet " + p.Key };
            if (n > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = LookColor.ToLinear(colours);
            mesh.uv = uv;
            mesh.SetUVs(1, pbr);
            mesh.triangles = triangles;
            if (p.Mode != HelmetMeshFile.ModePlain) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Whether a piece is a hat of lacquer or blackened iron, never a harness's polished steel: an ashigaru's jingasa, a kasa, the Ming regular's iron douli.</summary>
        public static bool Hat(HelmetPiece p) =>
            p.Group == "headgear" && (p.FitKind == "jingasa" || p.FitKind == "kasa" || p.FitKind == "mingHat" && HelmetLookDress.Douli(HelmetLookDress.LookOf(p.Key, p.Group)));

        /// <summary>The material of a piece not in the file as it is (a look's piece painted in a man's colours: its war mask's lacquer may be his), shared by every piece of its class.</summary>
        public Material MaterialFor(HelmetPiece p) => MakeMaterial(p);

        private Material MakeMaterial(HelmetPiece p)
        {
            string id = p.Sheet + "|" + p.Mode + "|" + p.MaskTint + "|" + p.Relief + "|" + p.Cut;
            if (_byClass.TryGetValue(id, out Material made)) return made;
            var material = new Material(_shader) { name = "helmet " + id, enableInstancing = true };
            material.SetTexture(AlbedoId, Texture(p.Sheet, HelmetSheetFile.Albedo));
            material.SetTexture(NormalId, Texture(p.Sheet, HelmetSheetFile.Normal));
            material.SetTexture(OrmId, Texture(p.Sheet, HelmetSheetFile.Orm));
            material.SetFloat(ModeId, p.Mode);
            material.SetFloat(CutId, p.Cut ? 1f : 0f);
            material.SetFloat(ReliefId, p.Relief / 100f);
            material.SetColor(MaskTintId, new Color32((byte)(p.MaskTint >> 16), (byte)(p.MaskTint >> 8), (byte)p.MaskTint, 255));
            _byClass[id] = material;
            return material;
        }

        /// <summary>The texture of a sheet's map (or a 1x1 stand-in: white, flat, white), made once.</summary>
        private Texture2D Texture(string sheet, int kind)
        {
            string key = sheet + "/" + kind;
            if (_textures.TryGetValue(key, out Texture2D texture)) return texture;
            // (the Ming head wrap's cotton, HeadWrap: its weave a normal map made in code; its albedo and orm the plain stand-ins)
            if (sheet == HeadWrap.Sheet && kind == HelmetSheetFile.Normal) return _textures[key] = HeadWrap.WeaveNormal();
            HelmetSheetFile.Image image = sheet.Length == 0 ? null : _sheets?.Find(sheet, kind) ?? MoreSheets?.Find(sheet, kind);
            // (round 22) a sheet's texture made once for every renderer that reads its file (the looks' renderer reads the replays' sheets too), and its
            // decoded pixels let go once on the GPU: 38 MB of the Mono heap that every collection scanned
            if (image != null && SheetTextures.TryGetValue(image, out texture) && texture != null) { _textures[key] = texture; return texture; }
            if (image == null)
            {
                if (kind == HelmetSheetFile.Normal) return _flat ??= Solid(new Color32(128, 128, 255, 255), true);
                return _white ??= Solid(new Color32(255, 255, 255, 255), kind != HelmetSheetFile.Albedo);
            }
            texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, true, kind != HelmetSheetFile.Albedo) { name = "helmet sheet " + key, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var rows = new byte[image.Rgba.Length];
            int stride = image.Width * 4;
            for (int y = 0; y < image.Height; y++) System.Buffer.BlockCopy(image.Rgba, y * stride, rows, (image.Height - 1 - y) * stride, stride);
            texture.SetPixelData(rows, 0);
            texture.Apply(true, true);
            _textures[key] = texture;
            SheetTextures[image] = texture;
            image.Release();
            return texture;
        }

        /// <summary>
        /// This battle's sheets gone with its viewer: their textures, and the static map's hold on the file. (Each battle reads the file anew, so its images are new keys: the map kept every battle's
        /// textures, its packed files, 9.6 MB, and up to 38 MB unpacked.)
        /// </summary>
        public void ReleaseSheets()
        {
            foreach (HelmetSheetFile file in new[] { _sheets, MoreSheets })
            {
                if (file == null) continue;
                foreach (HelmetSheetFile.Image image in file.Images)
                    if (SheetTextures.TryGetValue(image, out Texture2D texture)) { SheetTextures.Remove(image); Leftovers.Lose(texture); }
            }
            _textures.Clear();
        }

        private static Texture2D Solid(Color32 colour, bool linear)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, linear);
            texture.SetPixel(0, 0, colour);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// A JS column-major matrix (three.js order: <paramref name="m"/> at <paramref name="at"/>) as the matrix of the same placement for a mesh mirrored in z: with S = diag(1, 1, -1, 1),
        /// the mirrored vertex v' = S v is drawn at S M S v', so an element is negated when exactly one of its row and column is z.
        /// </summary>
        public static Matrix4x4 ToUnity(double[] m, int at = 0)
        {
            var result = Matrix4x4.identity;
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 4; r++)
                {
                    double value = m[at + c * 4 + r];
                    if ((r == 2) != (c == 2)) value = SimDrawn.Z(value);
                    result[r, c] = (float)value;
                }
            return result;
        }
    }
}
