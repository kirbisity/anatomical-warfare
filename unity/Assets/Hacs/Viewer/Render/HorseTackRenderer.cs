using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the horses' tack, bard and hair as the page does (slice G7b; horsemesh.js buildHorseModel's saddle, cloth, girth, collar, crupper, bridle, bit, forelock,
    /// ridge and bard, horseview.js's mane, tail, stirrups and reins): the baked pieces of <see cref="TackFile"/> by the horse's model key, each on the bone it lies on,
    /// skinned by <c>Hacs/Armour</c> from the horse renderer's bone buffer. Seven bones follow a horse's fifteen (<see cref="ExtraBones"/>): the two irons, the two
    /// stirrup leathers, the neck's and the head's own world matrices (the tack's pieces are in those frames), and the world (the reins). The mane, the tail and the
    /// reins are meshes of a horse's own, their points moved each frame by <see cref="HorseHang"/>; the rest is one instanced draw a model and a material.
    /// (mac/looks-w5) The reins are leather straps (<see cref="ReinWidth"/>, two at right angles so they read from the side as from above) in the tail's mesh,
    /// not the page's one-pixel lines in a mesh and a call of their own: they read as straps near the camera, and a mounted horse costs one call fewer.
    /// Where L1 (the official look) hooks in: <see cref="Materials"/> makes the materials; the pieces are a look's own and need no change.
    /// A horse no pilot fight had (every custom battle's) wears its look's roster template (Resources/hacs-horsetack-roster.bytes, Bake~/horsetack-roster.mjs) made
    /// its own; a caparisoned one's trapper is in its template as cloth hanging at rest.
    /// Left out (see PARITY): the trapper's swing (and a pilot's trapper), the bard's swing, the outline, a far horse's settled hair.
    /// </summary>
    public sealed class HorseTackRenderer : IDisposable
    {
        public const int ExtraBones = 7;
        public const int IronBone = HorseModel.BoneCount, LeatherBone = HorseModel.BoneCount + 2, NeckBone = HorseModel.BoneCount + 4, HeadBone = HorseModel.BoneCount + 5, WorldBone = HorseModel.BoneCount + 6;
        public const int BonesPerHorse = HorseModel.BoneCount + ExtraBones;
        private static readonly int BonesId = Shader.PropertyToID("_Bones"), BoneBaseId = Shader.PropertyToID("_BoneBase"), ColourId = Shader.PropertyToID("_Color");

        /// <summary>A baked model drawn: its Unity mesh, a submesh and a material for each of its looks, and who wears it.</summary>
        private sealed class Look
        {
            public TackModel Model;
            public Mesh Mesh;
            public Material[] Materials;
            public string[] Tiles;
            public int[] Kinds;
            public int[] Riders;
            public string Lace;
        }

        /// <summary>One horse's own parts: its hair and reins as meshes, its hang, and the frame it was last stepped at.</summary>
        private sealed class Horse
        {
            public Look Look;
            public HorseHang Hang;
            /// <summary>The tail's mesh carries the reins too: its first <see cref="TailVertices"/> points the tail's, the rest the reins' straps.</summary>
            public Mesh Mane, Tail;
            public Vector3[] ManeV, TailV;
            public int TailVertices;
            public int LastFrame = int.MinValue;
            public Color Steel = Color.white, Cloth = Color.white, Trapper = Color.white;
            public bool HasSteel, HasCloth;
        }

        private readonly TackFile _file, _roster;
        private readonly Dictionary<string, TackModel> _derived = new Dictionary<string, TackModel>();
        private readonly Shader _shader;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Matrix4x4[] _identity = new Matrix4x4[InstanceBatch.MaxPerCall];
        private readonly float[] _bases = new float[InstanceBatch.MaxPerCall];
        private readonly Vector4[] _colours = new Vector4[InstanceBatch.MaxPerCall];
        private readonly double[] _frame = new double[16], _neck = new double[16], _head = new double[16], _local = new double[16], _world = new double[16], _q = new double[4], _rider = new double[45];
        private Look[] _looks = Array.Empty<Look>();
        private Horse[] _horses = Array.Empty<Horse>();
        private Material _soft;
        private float[] _rows;
        private ComputeBuffer _bones;

        public int Instances { get; private set; }
        public int Calls { get; private set; }
        public int Vertices { get; private set; }
        public int LookCount => _looks.Length;

        /// <summary>The baked models of <paramref name="file"/> (the pilot fights' horses), and the roster's templates (Resources/hacs-horsetack-roster.bytes) for any other.</summary>
        public HorseTackRenderer(TackFile file, Shader shader) : this(file, shader, LoadRoster()) { }

        public HorseTackRenderer(TackFile file, Shader shader, TackFile roster)
        {
            long lap = LoadLap.Now;
            _file = file;
            _roster = roster;
            _shader = shader;
            for (int i = 0; i < _identity.Length; i++) _identity[i] = Matrix4x4.identity;
            LoadLap.Add("prepare: horse tack renderer", lap);
        }

        /// <summary>The roster's templates (Bake~/horsetack-roster.mjs), or null where the file is not there.</summary>
        public static TackFile LoadRoster()
        {
            TextAsset bytes = Resources.Load<TextAsset>("hacs-horsetack-roster");
            return bytes != null ? TackFile.FromBytes(bytes.bytes) : null;
        }

        /// <summary>
        /// horseview.js horseModelFor's key for a horse (with HORSE_LOOK.base), and the baked model it names; else (a custom battle's horse, whose seed no pilot
        /// had) the roster's template of its look made its model (<see cref="TackFile.Derive"/>), one a key; else null.
        /// </summary>
        public TackModel ModelOf(HorseInfo horse)
        {
            string coat = horse.CoatText ?? "";
            int seed = HorseCoats.Seed(horse.Id, horse.Breed, coat);
            // (A chanfron over the trapper: the plate bard's own, without its crinet or the rest. The leather peytral has no piece of its own: the trapper is drawn.)
            bool trapped = horse.Barding == "chanfron" || horse.Barding == "peytral";
            string barding = trapped ? "bare" : horse.Barding;
            bool caparison = trapped || HorseCoats.Caparison(horse.Caparison, horse.Breed, barding, seed);
            string style = horse.Barding == "plate" ? (string.IsNullOrEmpty(horse.FinishStyle) ? "plain" : horse.FinishStyle) : null;
            string key = TackFile.KeyOf(horse.Breed, barding, style, coat, seed, caparison, horse.Corner);
            TackModel model = trapped ? null : _file.Find(key);
            if (trapped) key += "|chanfron";
            if (model != null || _roster == null) return model;
            if (_derived.TryGetValue(key, out model)) return model;
            TackModel template = _roster.Find(TackFile.SeedlessKeyOf(horse.Breed, barding, style, caparison));
            model = template == null ? null : TackFile.Derive(template, key, HorseRenderer.CoatRgb(horse), seed, horse.Corner);
            TackModel steel = model != null && trapped ? _roster.Find(TackFile.SeedlessKeyOf(horse.Breed, "plate", "plain", false)) : null;
            if (steel != null) model = TackFile.WithHeadOf(model, TackFile.Derive(steel, key, HorseRenderer.CoatRgb(horse), seed, horse.Corner));
            if (model != null) model = TackFile.WithTrapper(model);
            _derived[key] = model;
            return model;
        }

        /// <summary>Whether fighter i's horse wears baked tack.</summary>
        public bool Has(int i) => i < _horses.Length && _horses[i] != null;

        public void Build(IFrameSource source, bool[] drawn, float[] rows, ComputeBuffer bones)
        {
            Release();
            _rows = rows;
            _bones = bones;
            int n = source.FighterCount;
            _horses = new Horse[n];
            var looks = new List<Look>();
            var riders = new List<List<int>>();
            var byModel = new Dictionary<(TackModel, bool), int>();
            for (int i = 0; i < n; i++)
            {
                if (!drawn[i]) continue;
                HorseInfo info = source.Fighter(i).Horse;
                TackModel model = ModelOf(info);
                if (model == null) continue;
                // (v13, K-ERA: a rider of an age before the stirrup has none; his horse's look is made without the irons and leathers)
                bool stirrups = info.Stirrups;
                if (!byModel.TryGetValue((model, stirrups), out int at))
                {
                    at = looks.Count;
                    byModel.Add((model, stirrups), at);
                    looks.Add(MakeLook(model, stirrups));
                    looks[at].Lace = info.Finish != null ? info.Finish[1] : null;
                    riders.Add(new List<int>());
                }
                riders[at].Add(i);
                var horse = new Horse { Look = looks[at], Hang = new HorseHang(model) };
                Tint(info, horse);
                if (_bones != null)
                {
                    horse.ManeV = new Vector3[horse.Hang.ManePositions.Length / 3];
                    horse.TailVertices = horse.Hang.TailPositions.Length / 3;
                    horse.TailV = new Vector3[horse.TailVertices + ReinVertices];
                    horse.Mane = model.ManeHidden ? null : HairMesh("mane " + i, horse.ManeV, horse.Hang.ManeIndices, horse.Hang.ManeColours, NeckBone);
                    horse.Tail = TailAndReinsMesh("tail and reins " + i, horse.TailV, horse.TailVertices, horse.Hang.TailIndices, horse.Hang.TailColours, horse.Hang.TailNormals);
                }
                _horses[i] = horse;
            }
            _looks = looks.ToArray();
            for (int l = 0; l < _looks.Length; l++) _looks[l].Riders = riders[l].ToArray();
            if (_looks.Length == 0 || _bones == null) return;
            _soft = Materials(null, 0, null);
            _block.Clear();
            _block.SetBuffer(BonesId, _bones);
        }

        // ---- the finish's colours (horseview.js bardMaterial, makeBardMaterial)

        private static bool Parse(string text, out Color colour)
        {
            colour = Color.white;
            if (string.IsNullOrEmpty(text) || text[0] != '#' || text.Length != 7) return false;
            try
            {
                int v = Convert.ToInt32(text.Substring(1), 16);
                colour = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
                return true;
            }
            catch (FormatException) { return false; }
        }

        // horsemesh.js `dyed`: the corner's cloth (blue for a blue corner, else red)
        private static readonly Color DyedRed = new Color(0.6f, 0.12f, 0.13f), DyedBlue = new Color(0.14f, 0.25f, 0.48f);

        private static void Tint(HorseInfo info, Horse horse)
        {
            // The trapper (a template's, at rest): the rider's own cloth where his kit names one (mountOf's finish.cloth, when it is not just his steel's
            // colour standing in: a Templar's white), else the corner's dye, as the page dyes it. One solid cloth (the page's gold hem left out).
            horse.Trapper = info.Corner == "blue" ? DyedBlue : DyedRed;
            if (info.Finish == null) return;
            if (info.Finish[2] != info.Finish[0] && Parse(info.Finish[2], out Color own)) horse.Trapper = own;
            // finish.steel (the steel's tint, lerped a third of the way to white) and finish.cloth (a brigandine's facing)
            if (Parse(info.Finish[0], out Color steel)) { horse.Steel = Color.Lerp(steel, Color.white, 0.35f); horse.HasSteel = true; }
            if (Parse(info.Finish[2], out Color cloth)) { horse.Cloth = cloth; horse.HasCloth = true; }
        }

        /// <summary>
        /// The material of a look's submesh (null tile: the soft toon, kind 1 steel, kind 2 the tile's maps); <paramref name="cord"/> a laced bard's lacing.
        /// The tack's small steel (the bit's rings, the stirrup irons, buckles) is worked iron, not the armour's polished steel: rough and dull (and darker:
        /// <see cref="TintOf"/>), so an iron reads as a thin dark loop and not as a light. (Reference: armoured-cavalry photos, the irons and bits dark and matt.)
        /// </summary>
        public Material Materials(string tile, int kind, string lace)
        {
            var palette = new RolePalette();
            double cord = double.NaN;
            if (Parse(lace ?? "#6a1a14", out Color c)) cord = ((int)Math.Round(c.r * 255) << 16) | ((int)Math.Round(c.g * 255) << 8) | (int)Math.Round(c.b * 255);
            SplitRole role = kind == TackFile.Detail ? SplitRole.Tile : kind == TackFile.Metal ? SplitRole.Steel : SplitRole.Body;
            Material material = SplitMaterials.Make(_shader, role, tile, palette, false, false, cord);
            if (kind == TackFile.Metal)
            {
                material.SetFloat("_Metallic", IronMetalness);
                material.SetFloat("_Roughness", IronRoughness);
                material.SetFloat("_OfficialRoughness", IronRoughness);
            }
            // (the plate bard's breast and crupper: HacsBard.hlsl)
            if (kind == TackFile.Detail && Array.IndexOf(PlateFields, tile) >= 0) material.SetFloat("_Bard", 1f);
            material.enableInstancing = true;
            return material;
        }

        // (Fable review 1, B #2: dark iron, more metal and smoother than it was (0.35, 0.82), so a stirrup reads as a dark loop with a glint, not a pale bucket)
        public const float IronMetalness = 0.8f, IronRoughness = 0.6f;
        /// <summary>The tack iron's colour against the page's steel grey (0.45, 0.46, 0.5): aged, blackened iron.</summary>
        public static readonly Vector4 Iron = new Vector4(0.5f, 0.48f, 0.45f, 1f);

        /// <summary>The tiles a plate bard's field is worked in (horsebard.js BARD_TILES.plate).</summary>
        private static readonly string[] PlateFields = { "plate", "fluted", "etched" };

        private static readonly Color Rein = new Color(0x2a / 255f, 0x1a / 255f, 0x10 / 255f, 1f);

        /// <summary>Whether a tack part is drawn: the stirrup irons and leathers only where the rider has stirrups (HRPL v13 HorseInfo.Stirrups).</summary>
        public static bool DrawsPart(int part, bool stirrups) => stirrups || (part != TackFile.StirrupRing && part != TackFile.StirrupTread && part != TackFile.StirrupLeather);

        private Look MakeLook(TackModel model, bool stirrups)
        {
            // one submesh a (kind, tile): the soft, the steel, each tile
            var keys = new List<string>();
            var kinds = new List<int>();
            var tiles = new List<string>();
            foreach (TackPiece p in model.Pieces)
            {
                if (!DrawsPart(p.Part, stirrups)) continue;
                string key = p.Kind + ":" + p.Tile;
                if (!keys.Contains(key)) { keys.Add(key); kinds.Add(p.Kind); tiles.Add(p.Tile); }
            }
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var uvs = new List<Vector2>();
            var bones = new List<Vector4>();
            var weights = new List<Vector4>();
            var lists = new List<List<int>>();
            for (int s = 0; s < keys.Count; s++) lists.Add(new List<int>());
            foreach (TackPiece piece in model.Pieces)
            {
                if (!DrawsPart(piece.Part, stirrups)) continue;
                // (the eye's catchlight, the bit's rings and the stirrups resized and darkened: TackLooks)
                TackPiece p = TackLooks.Refine(model, piece);
                int submesh = keys.IndexOf(p.Kind + ":" + p.Tile);
                // the stirrups' irons and leathers are one geometry a side
                int copies = p.Part >= TackFile.StirrupRing ? 2 : 1;
                for (int c = 0; c < copies; c++)
                {
                    int bone = BoneOf(p.Part, c);
                    int first = points.Count;
                    for (int v = 0; v < p.Vertices; v++)
                    {
                        points.Add(new Vector3(p.Positions[v * 3], p.Positions[v * 3 + 1], SimDrawn.Z(p.Positions[v * 3 + 2])));
                        normals.Add(new Vector3(p.Normals[v * 3], p.Normals[v * 3 + 1], SimDrawn.Z(p.Normals[v * 3 + 2])));
                        colours.Add(LookColor.ToLinear(new Color(p.Colours[v * 3], p.Colours[v * 3 + 1], p.Colours[v * 3 + 2], 1f)));
                        uvs.Add(p.Uvs != null ? new Vector2(p.Uvs[v * 2], p.Uvs[v * 2 + 1]) : Vector2.zero);
                        bones.Add(p.Bones == null ? new Vector4(bone, 0, 0, 0) : new Vector4(p.Bones[v * 2], p.Bones[v * 2 + 1], 0, 0));
                        weights.Add(p.Bones == null ? new Vector4(1, 0, 0, 0) : new Vector4(p.Weights[v * 2], p.Weights[v * 2 + 1], 0, 0));
                    }
                    foreach (int index in p.Indices) lists[submesh].Add(first + index);
                }
            }
            var mesh = new Mesh { name = "tack " + model.Key + (stirrups ? "" : " no-stirrups"), indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            NoSway(mesh, points.Count);
            var asArrays = new List<int[]>();
            foreach (List<int> list in lists) asArrays.Add(list.ToArray());
            mesh.SetTangents(SplitMeshes.Tangents(points.ToArray(), normals.ToArray(), uvs.ToArray(), asArrays));
            mesh.subMeshCount = keys.Count;
            for (int s = 0; s < keys.Count; s++)
            {
                int[] indices = asArrays[s];
                var triangles = new int[indices.Length];
                for (int t = 0; t < indices.Length; t += 3) { triangles[t] = indices[t]; triangles[t + 1] = indices[t + SimDrawn.B]; triangles[t + 2] = indices[t + SimDrawn.C]; }
                mesh.SetTriangles(triangles, s, false);
            }
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            Vertices += points.Count;
            var look = new Look { Model = model, Mesh = mesh, Kinds = kinds.ToArray(), Tiles = tiles.ToArray() };
            look.Materials = new Material[keys.Count];
            return look;
        }

        /// <summary>
        /// The armour shader's sway channels (uv4 sway and air, uv5 fall offset, uv6 fall way) set to nothing: the tack does not sway. A mesh without them
        /// is fed whatever the GPU's empty streams hold (on Metal not zeros), and the cloth's fall pushed each vertex off along its normal: the tack's small
        /// pieces swelled into goggles round the eyes, a box on the muzzle and buckets for stirrups (Fable review 1, B #2).
        /// </summary>
        public static void NoSway(Mesh mesh, int count)
        {
            var none = new List<Vector4>(count);
            for (int v = 0; v < count; v++) none.Add(Vector4.zero);
            mesh.SetUVs(4, none);
            mesh.SetUVs(5, none);
            mesh.SetUVs(6, none);
        }

        /// <summary>The bone a part rides: the frame (body, ear), the neck's and the head's own, an iron or a leather of side <paramref name="copy"/>.</summary>
        public static int BoneOf(int part, int copy)
        {
            switch (part)
            {
                case TackFile.Neck: return NeckBone;
                case TackFile.Head: return HeadBone;
                case TackFile.StirrupRing:
                case TackFile.StirrupTread: return IronBone + copy;
                case TackFile.StirrupLeather: return LeatherBone + copy;
                default: return 0;
            }
        }

        private static Mesh HairMesh(string name, Vector3[] points, int[] indices, float[] colours, int bone)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.vertices = points;
            var normals = new Vector3[points.Length];
            var colour = new Color[points.Length];
            var bones = new List<Vector4>(points.Length);
            var weights = new List<Vector4>(points.Length);
            for (int v = 0; v < points.Length; v++)
            {
                // (hair strips face sideways: one normal, the material two-sided; horseview.js horseSideNormals, z as drawn)
                normals[v] = new Vector3(0, 0, SimDrawn.Z(1f));
                colour[v] = LookColor.ToLinear(new Color(colours[v * 3], colours[v * 3 + 1], colours[v * 3 + 2], 1f));
                bones.Add(new Vector4(bone, 0, 0, 0));
                weights.Add(new Vector4(1, 0, 0, 0));
            }
            mesh.normals = normals;
            mesh.colors = colour;
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            NoSway(mesh, points.Length);
            var triangles = new int[indices.Length];
            for (int t = 0; t < indices.Length; t += 3) { triangles[t] = indices[t]; triangles[t + 1] = indices[t + SimDrawn.B]; triangles[t + 2] = indices[t + SimDrawn.C]; }
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }

        /// <summary>A rein strap's width (m): leather a little over a finger's width.</summary>
        public const float ReinWidth = 0.022f;
        /// <summary>The straps' points: at each of a rein's points two edges of the level strap and two of the upright one, two reins.</summary>
        public const int ReinVertices = 2 * HorseHang.ReinPoints * 4;

        /// <summary>
        /// The tail's ribbons (horseview.js horseTail, bone 0, the frame) and after them the two reins as straps (world, <see cref="WorldBone"/>), one mesh:
        /// the reins' points are laid each frame by <see cref="LayReins"/>.
        /// </summary>
        public static Mesh TailAndReinsMesh(string name, Vector3[] points, int tail, int[] tailIndices, float[] tailColours, float[] tailNormals = null)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.vertices = points;
            var normals = new Vector3[points.Length];
            var colour = new Color[points.Length];
            var bones = new List<Vector4>(points.Length);
            var weights = new List<Vector4>(points.Length);
            Color rein = LookColor.ToLinear(Rein);
            for (int v = 0; v < points.Length; v++)
            {
                bool strap = v >= tail;
                normals[v] = strap ? Vector3.up : tailNormals != null ? new Vector3(tailNormals[v * 3], tailNormals[v * 3 + 1], SimDrawn.Z(tailNormals[v * 3 + 2])) : new Vector3(0, 0, SimDrawn.Z(1f));
                colour[v] = strap ? rein : LookColor.ToLinear(new Color(tailColours[v * 3], tailColours[v * 3 + 1], tailColours[v * 3 + 2], 1f));
                bones.Add(new Vector4(strap ? WorldBone : 0, 0, 0, 0));
                weights.Add(new Vector4(1, 0, 0, 0));
            }
            mesh.normals = normals;
            mesh.colors = colour;
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            NoSway(mesh, points.Length);
            int segments = HorseHang.ReinPoints - 1;
            var triangles = new int[tailIndices.Length + 2 * segments * 12];
            int at = 0;
            for (int t = 0; t < tailIndices.Length; t += 3) { triangles[at++] = tailIndices[t]; triangles[at++] = tailIndices[t + SimDrawn.B]; triangles[at++] = tailIndices[t + SimDrawn.C]; }
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < segments; k++)
                {
                    // (four points a rein point: the level strap's two edges, then the upright one's; a quad of each between points k and k + 1; the
                    // material is two-sided)
                    int a = tail + (side * HorseHang.ReinPoints + k) * 4;
                    for (int o = 0; o < 4; o += 2)
                    {
                        triangles[at] = a + o; triangles[at + SimDrawn.B] = a + 1 + o; triangles[at + SimDrawn.C] = a + 4 + o;
                        triangles[at + 3] = a + 1 + o; triangles[at + 3 + SimDrawn.B] = a + 5 + o; triangles[at + 3 + SimDrawn.C] = a + 4 + o;
                        at += 6;
                    }
                }
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }

        private static readonly Vector3[] ReinLine = new Vector3[HorseHang.ReinPoints];

        /// <summary>
        /// The reins' straps from <see cref="HorseHang.ReinPositions"/> (each rein's segments, JS axes) into <paramref name="to"/> from <paramref name="first"/>:
        /// at each point the two edges of a level strap (half the width either side across the rein) and of an upright one (above and below), the two at right
        /// angles along the rein from the bit to the hand, so it has a width seen from the side as from above.
        /// </summary>
        public static void LayReins(float[] from, Vector3[] to, int first)
        {
            int segments = HorseHang.ReinPoints - 1;
            float half = ReinWidth * 0.5f;
            for (int side = 0; side < 2; side++)
            {
                for (int j = 0; j < HorseHang.ReinPoints; j++)
                {
                    // (point j is segment j's start, the last the last segment's end)
                    int at = ((side * segments + Math.Min(j, segments - 1)) * 2 + (j == segments ? 1 : 0)) * 3;
                    ReinLine[j] = new Vector3(from[at], from[at + 1], SimDrawn.Z(from[at + 2]));
                }
                for (int j = 0; j < HorseHang.ReinPoints; j++)
                {
                    Vector3 along = ReinLine[Math.Min(j + 1, segments)] - ReinLine[Math.Max(j - 1, 0)];
                    Vector3 across = SimDrawn.Cross(along, Vector3.up);
                    across = across.sqrMagnitude > 1e-10f ? across.normalized * half : new Vector3(half, 0, 0);
                    Vector3 upright = SimDrawn.Cross(across, along);
                    upright = upright.sqrMagnitude > 1e-12f ? upright.normalized * half : new Vector3(0, half, 0);
                    int v = first + (side * HorseHang.ReinPoints + j) * 4;
                    to[v] = ReinLine[j] - across;
                    to[v + 1] = ReinLine[j] + across;
                    to[v + 2] = ReinLine[j] - upright;
                    to[v + 3] = ReinLine[j] + upright;
                }
            }
        }

        // ---- each frame

        private static void PutBone(float[] rows, int horseBase, int bone, double[] m)
        {
            int to = (horseBase + bone) * 12;
            for (int r = 0; r < 3; r++)
            {
                // row r of S M S: element (r, c) times s_r s_c, s = (1, 1, SimSpace.Side, 1)
                float sr = r == 2 ? Hacs.Sim.SimSpace.Side : 1f;
                rows[to++] = (float)(m[r] * sr);
                rows[to++] = (float)(m[4 + r] * sr);
                rows[to++] = (float)(SimDrawn.Z(m[8 + r]) * sr);
                rows[to++] = (float)(m[12 + r] * sr);
            }
        }

        /// <summary>
        /// Step fighter i's horse's hair to <paramref name="frameNumber"/> (the frames are at 60 a second; a seek or a pause steps by nothing) and write the tack's bones
        /// into its rows after <paramref name="pose"/>'s: the frame's, neck's and head's matrices are <see cref="HorsePose.Bones"/> 0, 1 and 2, the rider's
        /// particles those of <paramref name="frame"/> (the buffer holds z as drawn) while he is on the horse.
        /// </summary>
        public void Pose(int i, HorsePose pose, in HorseState state, FrameBuffer frame, int frameNumber)
        {
            Horse horse = i < _horses.Length ? _horses[i] : null;
            if (horse == null) return;
            double[] bones = pose.Bones;
            Array.Copy(bones, 0, _frame, 0, 16);
            Array.Copy(bones, 16, _neck, 0, 16);
            Array.Copy(bones, 32, _head, 0, 16);
            int delta = frameNumber - horse.LastFrame;
            horse.LastFrame = frameNumber;
            double dt = delta > 0 && delta <= 3 ? delta / 60.0 : 0;
            HorseHang hang = horse.Hang;
            if (delta < 0 || delta > 3) hang.Reset();
            double[] rider = null;
            if (FrameFlags.Mounted(frame.Flags[i]))
            {
                for (int k = 0; k < 15; k++)
                {
                    _rider[k * 3] = frame.Particles[i * 45 + k * 3];
                    _rider[k * 3 + 1] = frame.Particles[i * 45 + k * 3 + 1];
                    _rider[k * 3 + 2] = SimDrawn.Z(frame.Particles[i * 45 + k * 3 + 2]);
                }
                rider = _rider;
            }
            HairMotion motion = HorseHang.MotionOf(state);
            if (!hang.Model.ManeHidden) hang.UpdateMane(motion);
            hang.UpdateTail(_frame, motion, dt);
            hang.UpdateStirrups(_frame, rider, dt);
            hang.UpdateReins(_head, _frame, rider);
            if (_rows == null) return;
            int horseBase = i * BonesPerHorse;
            double[] so = hang.StirrupOut;
            for (int s = 0; s < 2; s++)
            {
                int o = s * 13;
                // the iron: the holder at its place in the frame (no turn)
                Three.Translation(_local, so[o], so[o + 1], so[o + 2]);
                Skinning.Multiply(_frame, 0, _local, 0, _world, 0);
                PutBone(_rows, horseBase, IronBone + s, _world);
                // the leather: laid from the bar towards the iron, its length the scale of y
                _q[0] = so[o + 9]; _q[1] = so[o + 10]; _q[2] = so[o + 11]; _q[3] = so[o + 12];
                Three.Compose(_local, 0, so[o + 3], so[o + 4], so[o + 5], _q);
                _local[4] *= so[o + 7]; _local[5] *= so[o + 7]; _local[6] *= so[o + 7];
                Skinning.Multiply(_frame, 0, _local, 0, _world, 0);
                PutBone(_rows, horseBase, LeatherBone + s, _world);
            }
            PutBone(_rows, horseBase, NeckBone, _neck);
            PutBone(_rows, horseBase, HeadBone, _head);
            Three.Identity(_world, 0);
            PutBone(_rows, horseBase, WorldBone, _world);
            if (horse.Mane != null) { Mirror(hang.ManePositions, horse.ManeV); horse.Mane.SetVertices(horse.ManeV); }
            if (horse.Tail == null) return;
            Mirror(hang.TailPositions, horse.TailV);
            LayReins(hang.ReinPositions, horse.TailV, horse.TailVertices);
            horse.Tail.SetVertices(horse.TailV);
        }

        private static void Mirror(float[] from, Vector3[] to)
        {
            for (int v = 0; v < from.Length / 3; v++) to[v] = new Vector3(from[v * 3], from[v * 3 + 1], SimDrawn.Z(from[v * 3 + 2]));
        }

        /// <summary>Draw the tack of the horses <paramref name="active"/> (the bone rows written by <see cref="Pose"/> are in the buffer the caller has uploaded).</summary>
        public void Draw(IFrameSource source, bool[] active)
        {
            Instances = 0;
            Calls = 0;
            if (_looks.Length == 0 || _bones == null) return;
            foreach (Look look in _looks)
            {
                for (int s = 0; s < look.Kinds.Length; s++)
                {
                    int count = 0;
                    Material material = look.Materials[s] ??= Materials(look.Tiles[s].Length == 0 || look.Kinds[s] != TackFile.Detail ? null : look.Tiles[s], look.Kinds[s], look.Lace);
                    foreach (int i in look.Riders)
                    {
                        if (!active[i]) continue;
                        if (count == InstanceBatch.MaxPerCall) { Flush(look, s, material, count); count = 0; }
                        _bases[count] = i * BonesPerHorse;
                        _colours[count] = LookColor.ToLinear(TintOf(_horses[i], look.Kinds[s], look.Tiles[s]));
                        count++;
                    }
                    Flush(look, s, material, count);
                }
            }
            foreach (Look look in _looks)
                foreach (int i in look.Riders)
                {
                    if (!active[i]) continue;
                    Horse horse = _horses[i];
                    Hair(horse.Mane, i);
                    Hair(horse.Tail, i);
                }
        }

        private static Vector4 TintOf(Horse horse, int kind, string tile)
        {
            if (kind == TackFile.Metal) return Iron;
            if (kind == TackFile.Soft && tile == "trapper") return horse.Trapper;
            if (kind != TackFile.Detail) return Vector4.one;
            // horseview.js makeBardMaterial: a brigandine's facing is the rider's cloth; any other tile's steel is the rider's, a third of the way to white
            if (tile == "brigandine" && horse.HasCloth) return horse.Cloth;
            if (tile != "brigandine" && horse.HasSteel) return horse.Steel;
            return Vector4.one;
        }

        private void Flush(Look look, int submesh, Material material, int count)
        {
            if (count == 0) return;
            _block.SetFloatArray(BoneBaseId, _bases);
            _block.SetVectorArray(ColourId, _colours);
            if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Skinned(look.Mesh, submesh, _rows, (int)_bases[k], "horsetack:" + (material != null ? material.name : "") + ":" + look.Mesh.name);
            if (DrawParts.Horses) Graphics.DrawMeshInstanced(look.Mesh, submesh, material, _identity, count, _block, ShadowCastingMode.On, true);
            Instances += count;
            Calls++;
        }

        private readonly MaterialPropertyBlock _single = new MaterialPropertyBlock();

        private void Hair(Mesh mesh, int i)
        {
            if (mesh == null) return;
            _single.Clear();
            _single.SetBuffer(BonesId, _bones);
            _single.SetFloat(BoneBaseId, i * BonesPerHorse);
            _single.SetVector(ColourId, Vector4.one);
            DrawTap.Sink?.Skinned(mesh, 0, _rows, i * BonesPerHorse, "horsehair:" + mesh.name);
            if (DrawParts.Horses) Graphics.DrawMesh(mesh, Matrix4x4.identity, _soft, 0, null, 0, _single, ShadowCastingMode.On, true);
            Instances++;
            Calls++;
        }

        private void Release()
        {
            foreach (Look look in _looks)
            {
                Destroy(look.Mesh);
                foreach (Material m in look.Materials) Destroy(m);
            }
            foreach (Horse horse in _horses)
            {
                if (horse == null) continue;
                Destroy(horse.Mane);
                Destroy(horse.Tail);
            }
            Destroy(_soft);
            _looks = Array.Empty<Look>();
            _horses = Array.Empty<Horse>();
            _soft = null;
            Vertices = 0;
        }

        private static void Destroy(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        public void Dispose() => Release();
    }
}
