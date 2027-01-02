using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the photo heads (slice G5a): every man whose replay carries a cast (HRPL v8's FACE block) wears his own head, face.js buildHead on the
    /// photo path (<see cref="HeadGeometries"/>), set on his head bone as render.js sets it (the bone's frame, its origin down HEAD_SEAT of his head's
    /// radius, scaled by HEAD_SCALE). A man in full has the face's maps (<c>Hacs/Face</c>, per man: textures and the cast's numbers in a property
    /// block, a call a man); a crowd man wears his template's coarse head painted in vertex colours (<c>_PAINTED</c>), instanced a call a template.
    /// A closed helm (render.js CLOSED_HELMS) shows no head; a man without a cast (a v1 to v7 file, or a made face) keeps G1's ball.
    /// Its points and its matrix are laid as SimDrawn lays what is the simulation's.
    /// </summary>
    public sealed partial class HeadRenderer : IDisposable
    {
        /// <summary>render.js: the head is seated this far down its bone (of his head's radius) and drawn this much larger than the body's head.</summary>
        public const double HeadSeat = 0.18 - 0.13, HeadSize = 1.12, HeadSmaller = 0.045;
        /// <summary>face.js HEAD_LOD: the head is drawn from its coarse triangles when it stands under this many pixels, with this much band.</summary>
        public const double LodPixels = 150, LodBand = 0.08;

        private static readonly int ColourId = Shader.PropertyToID("_Color");

        private sealed class Man
        {
            public bool Draws, Closed, Crowd;
            public HeadMesh Head;
            /// <summary>(round 14) A crowd man's template, whose head is made when he is first drawn.</summary>
            public int Template = -1;
            public double Radius, Ratio = 1;
            public bool Far;
            /// <summary>(crowd faces) A crowd man near enough for his template's photo head.</summary>
            public bool Near;
            public HeadFace Face;
            /// <summary>His head's height on screen when last drawn (pixels; 0 when he was not drawn, endless before he first is): how often his face blends.</summary>
            public double Pixels = double.PositiveInfinity;
        }

        internal sealed class HeadMesh
        {
            public Mesh Mesh;
            public bool Painted, HasFar;
            public MaterialPropertyBlock Block;
            public double Radius;
            public Vector3[] Points;
            public Color BaseSkin;
            public HeadGeometry Geometry;
            /// <summary>(w4l) A crowd template's painted head as built (its coarse lattice): what its men's helmets are fitted to, once a template.</summary>
            public HeadGeometry Lattice;
            /// <summary>(lane hair) His hair cards, or null.</summary>
            internal HairDraw Hair;
            /// <summary>His hair with his headgear on, and as it is without it, once that has come off him (<see cref="Bare"/>).</summary>
            internal HairDraw Covered, Uncovered;
            /// <summary>What each of its points is scaled by to lie under his cap (null: no cap, or none that touches it).</summary>
            internal float[] Tuck;
            /// <summary>What each of its points is moved by to lie under what is round his neck (its own axes; null: none that touches it).</summary>
            internal float[] Neck;
            internal System.Threading.Tasks.Task<HairMesh> UncoveredCards;
            internal FaceRecord Record;
            internal bool Bared;
            /// <summary>(w4s) A painted template's bank and its first vertex there (null: drawn from its own mesh).</summary>
            internal Bank Bank;
            internal int Slot;
        }

        private readonly Material _full, _painted;
        private Man[] _men = Array.Empty<Man>();
        private readonly Dictionary<int, HeadMesh> _templates = new Dictionary<int, HeadMesh>();

        /// <summary>A crowd template's head not made yet: whose it is, and the men who wear it.</summary>
        private sealed class Pending
        {
            public FighterInfo Of;
            public FaceRecord Theirs;
            public readonly List<Man> Men = new List<Man>();
            /// <summary>(w4o) Its shape and hair cards made ahead on a worker (<see cref="StartCrowdAhead"/>); read only once <see cref="Ready"/> is set.</summary>
            public HeadGeometry Geometry;
            public HairMesh Cards;
            public HeadArrays Arrays;
            public volatile bool Ready, Made;
        }

        private readonly Dictionary<int, Pending> _pending = new Dictionary<int, Pending>();
        private readonly List<int> _needed = new List<int>();
        private readonly HashSet<int> _neededSet = new HashSet<int>();

        /// <summary>
        /// (round 14) A crowd template's head (its shape, mesh and hair) is made at the first draw that shows one of its men, not at the open; every man
        /// drawn has his head that same frame, so none is drawn without it, and a head is the same mesh whenever it is made. False: all at the open.
        /// </summary>
        public bool LazyCrowd = true;

        /// <summary>Whether fighter <paramref name="i"/>'s head is made (a test: a crowd man's is made when he is first drawn).</summary>
        public bool HeadMade(int i) => i < _men.Length && _men[i]?.Head != null;

        /// <summary>Fighter <paramref name="i"/>'s head mesh, or null when it is not made (a test).</summary>
        public Mesh HeadMeshOf(int i) => i < _men.Length ? _men[i]?.Head?.Mesh : null;
        /// <summary>(round 16) Whether man i's head, once made, is a painted one (no photo).</summary>
        public bool HeadPainted(int i) => i < _men.Length && _men[i]?.Head != null && _men[i].Head.Painted;

        /// <summary>Whether fighter <paramref name="i"/> wears a crowd template's head.</summary>
        public bool CrowdHead(int i) => i < _men.Length && _men[i] != null && _men[i].Crowd;

        /// <summary>The crowd templates whose heads are not made yet.</summary>
        public int CrowdHeadsPending => _pending.Count;
        private readonly List<HeadMesh> _owned = new List<HeadMesh>();
        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, ResourceRequest> _loads = new Dictionary<string, ResourceRequest>();
        /// <summary>(lane 6) The last fight's face maps: taken back if this fight's faces use them, unloaded at the next build (a phone holds only its battle's faces).</summary>
        private Dictionary<string, Texture2D> _stale = new Dictionary<string, Texture2D>();
        private readonly Matrix4x4[] _matrices = new Matrix4x4[InstanceBatch.MaxPerCall];
        private Dictionary<HeadMesh, List<Matrix4x4>> _crowd = new Dictionary<HeadMesh, List<Matrix4x4>>();
        private FaceData _data;

        public int Instances { get; private set; }
        public int Calls { get; private set; }
        public int Vertices { get; private set; }

        public HeadRenderer(Material full, Material painted)
        {
            long lap = LoadLap.Now;
            _full = full;
            _painted = painted;
            LoadLap.Add("prepare: heads renderer", lap);
        }

        /// <summary>Whether fighter <paramref name="i"/>'s head is drawn here (so G1's ball is not).</summary>
        public bool Draws(int i) => i < _men.Length && _men[i] != null && _men[i].Draws;

        /// <summary>Whether fighter <paramref name="i"/> wears a closed helm (render.js CLOSED_HELMS): his head is left to the helmet, so nothing is drawn here.</summary>
        public bool Closed(int i) => i < _men.Length && _men[i] != null && _men[i].Closed;

        /// <summary>The lattice head of fighter <paramref name="i"/> as built for him (HelmetFit measures it), or null: a crowd man's shared coarse head, a closed helm's, none.</summary>
        public HeadGeometry GeometryOf(int i) => i < _men.Length && _men[i] != null && !_men[i].Crowd ? _men[i].Head?.Geometry : null;

        /// <summary>(w4l) A crowd man's template (-1: not a crowd man), and his template's painted head once it is made (null before, or for a lead).</summary>
        public int TemplateOf(int i) => i < _men.Length && _men[i] != null && _men[i].Crowd ? _men[i].Template : -1;
        public HeadGeometry CrowdLatticeOf(int i) => i < _men.Length && _men[i] != null && _men[i].Crowd ? _men[i].Head?.Lattice : null;

        /// <summary>A crowd man's head radius over his template's (1 for the rest): the scale his helmet takes with his head.</summary>
        public double RatioOf(int i) => i < _men.Length && _men[i] != null ? _men[i].Ratio : 1;

        public void Build(IFrameSource source, BodyRenderer bodies)
        {
            using (LoadLap.Time("heads")) BuildHeads(source, bodies);
        }

        private void BuildHeads(IFrameSource source, BodyRenderer bodies)
        {
            Shader.SetGlobalFloat("_HacsEyesAsBefore", EyesAsBefore ? 1f : 0f);
            Release();
            _data = FaceData.Shared();
            int n = source.FighterCount;
            _men = new Man[n];
            if (_data == null || _full == null) return;
            // (the load split: the crowd's heads, each template's once, are made after this loop, at the first draw that shows them (LazyCrowd))
            var queued = new List<int>();
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                // (a Jurchen bannerman's recorded hair is random: drawn black)
                HairColours.Apply(info);
                BodyRecord body = info.Body;
                FaceRecord face = body?.Face;
                if (face == null || face.Cast == null || !bodies.Lofted(i)) continue;
                FaceTint.Apply(info, face);
                KitShelf.Tell(face, info.Dress, body.Lengths[BodyRecord.HeadRadius]);
                var man = new Man { Draws = true, Closed = face.Closed, Radius = body.Lengths[BodyRecord.HeadRadius] };
                _men[i] = man;
                if (man.Closed) continue;
                bool female = body.Has(BodyRecord.Female);
                if (bodies.CrowdMan(i))
                {
                    int template = info.Template >= 0 && info.Template < n ? info.Template : i;
                    FighterInfo of = source.Fighter(template);
                    HairColours.Apply(of);
                    FaceRecord theirs = of.Body?.Face;
                    if (theirs?.Cast == null) { man.Draws = false; continue; }
                    FaceTint.Apply(of, theirs);
                    KitShelf.Tell(theirs, of.Dress, of.Body.Lengths[BodyRecord.HeadRadius]);
                    if (!_pending.TryGetValue(template, out Pending pending))
                    {
                        _pending.Add(template, pending = new Pending { Of = of, Theirs = theirs });
                        queued.Add(template);
                        _bankWants[of.Body.Has(BodyRecord.Female) ? 1 : 0]++;
                    }
                    man.Crowd = true;
                    man.Template = template;
                    NoteCrowdFace(template, of, theirs);
                    // (his head's radius over the template's, as its made head would give it: the helmets read it before it is made)
                    man.Ratio = man.Radius / of.Body.Lengths[BodyRecord.HeadRadius];
                    pending.Men.Add(man);
                }
                else
                {
                    using var lead = LoadLap.Time("heads: leads");
                    HeadGeometry geometry = HeadGeometries.Build(_data, face, female, man.Radius, painted: false, drawn: true);
                    HeadMesh mine = Make(geometry, face, female, info.Name);
                    mine.Hair = MakeHair(geometry, face, mine, info.Name);
                    mine.Record = face;
                    if (face.KitCap != null || face.KitNeck != null)
                        TuckUnder(mine, face.KitCap?.Tuck(geometry.Positions, geometry.Vertices, geometry.Radius), face.KitNeck?.Shift(geometry.Positions, geometry.Vertices, face.KitHead));
                    if (HairCards.HelmOf(face) != HairCards.Helm.None) UncoverAhead(mine);
                    _owned.Add(mine);
                    man.Head = mine;
                    if (source.HasExprFor(i)) AttachFace(man, mine, geometry, i, face.Hard);
                }
            }
            if (!LazyCrowd) MakeCrowd(queued);
        }

        /// <summary>A man's own head drawn in under his cap (<see cref="HeadCap"/>): its mesh now, and whenever the face moves it (<see cref="Tucked"/>).</summary>
        private static void TuckUnder(HeadMesh head, float[] by, float[] neck)
        {
            if (by == null && neck == null) return;
            head.Tuck = by;
            head.Neck = neck;
            Vector3[] points = head.Mesh.vertices;
            for (int v = 0; v < points.Length; v++) points[v] = Under(head, v, points[v], false);
            head.Mesh.vertices = points;
        }

        /// <summary>A point of a head under his cap, while he has it on, and in under what is round his neck (<see cref="NeckCap"/>; Unity's axes).</summary>
        private static Vector3 Under(HeadMesh head, int v, Vector3 p, bool bared)
        {
            if (head.Tuck != null && !bared && v < head.Tuck.Length) p *= head.Tuck[v];
            if (head.Neck != null && v * 3 + 2 < head.Neck.Length) p += new Vector3(head.Neck[v * 3], head.Neck[v * 3 + 1], SimDrawn.Z(head.Neck[v * 3 + 2]));
            return p;
        }

        /// <summary>The same of a crowd head's points as they are built (the face's own axes), which never loses its cap.</summary>
        private static void TuckIn(FaceRecord face, HeadGeometry g)
        {
            face.KitCap?.TuckIn(g.Positions, g.Vertices, g.Radius);
            float[] neck = face.KitNeck?.Shift(g.Positions, g.Vertices, face.KitHead);
            for (int k = 0; neck != null && k < neck.Length; k++) g.Positions[k] += neck[k];
        }

        private static Vector3[] _tucked = new Vector3[0];

        /// <summary>The head's points as they are drawn: <paramref name="head"/>'s as the face left them, in under his cap while he has it on.</summary>
        private static Vector3[] Tucked(HeadMesh head)
        {
            if ((head.Tuck == null || head.Bared) && head.Neck == null) return head.Points;
            if (_tucked.Length < head.Points.Length) _tucked = new Vector3[head.Points.Length];
            for (int v = 0; v < head.Points.Length; v++) _tucked[v] = Under(head, v, head.Points[v], head.Bared);
            return _tucked;
        }

        /// <summary>
        /// Make the crowd templates' heads: each one's shape and hair cards on worker threads (pure builds, each into its own slot), then its meshes on
        /// this thread in the order given; every man wearing it gets it.
        /// </summary>
        private void MakeCrowd(List<int> templates)
        {
            if (templates.Count == 0) return;
            long t = LoadLap.Now;
            var geometries = new HeadGeometry[templates.Count];
            var cards = new HairMesh[templates.Count];
            var pendings = new Pending[templates.Count];
            for (int k = 0; k < templates.Count; k++) pendings[k] = _pending[templates[k]];
            _ = HairStyles.Keys; // (the styles' table made here, before the workers read it)
            System.Threading.Tasks.Parallel.For(0, templates.Count, k =>
            {
                // (w4o: one made ahead is taken as it is: the same pure build)
                if (pendings[k].Ready) { geometries[k] = pendings[k].Geometry; cards[k] = pendings[k].Cards; return; }
                FighterInfo of = pendings[k].Of;
                geometries[k] = HeadGeometries.Build(_data, pendings[k].Theirs, of.Body.Has(BodyRecord.Female), of.Body.Lengths[BodyRecord.HeadRadius], painted: true, drawn: true);
                TuckIn(pendings[k].Theirs, geometries[k]);
                cards[k] = HairCardsOf(geometries[k], pendings[k].Theirs);
            });
            t = LoadLap.Add("heads: crowd shaped and their hair cards (worker threads)", t);
            for (int k = 0; k < templates.Count; k++)
            {
                MakeCrowdMeshes(templates[k], pendings[k], geometries[k], cards[k], ref t);
                cards[k] = null;
            }
        }

        /// <summary>A crowd template's head and hair meshes from its shape and cards (this thread); every man wearing it gets it.</summary>
        private void MakeCrowdMeshes(int template, Pending pending, HeadGeometry geometry, HairMesh cards, ref long t)
        {
            FighterInfo of = pending.Of;
            HeadMesh shared = Make(geometry, pending.Theirs, of.Body.Has(BodyRecord.Female), "crowd " + of.Name, pending.Ready ? pending.Arrays : null);
            t = LoadLap.Add("heads: crowd meshes", t);
            shared.Hair = MakeHair(cards, geometry, pending.Theirs, shared, "crowd " + of.Name, crowd: true);
            t = LoadLap.Add("heads: crowd hair meshes", t);
            _templates[template] = shared;
            _owned.Add(shared);
            foreach (Man man in pending.Men) man.Head = shared;
            pending.Made = true;
            pending.Geometry = null;
            pending.Cards = null;
            pending.Arrays = null;
            _pending.Remove(template);
        }

        /// <summary>(w4o) A head's mesh arrays in Unity's axes (pure, any thread): a crowd photo head's are made on its worker with its shape.</summary>
        private sealed class HeadArrays
        {
            public Vector3[] Points, Normals;
            public Vector4[] Tangents, Skirt;
            public Vector2[] Uvs;
            public Color[] Colours;
            public int[] Near, Far;
            public Bounds Bounds;
            public bool Painted;
        }

        // (w4r, the photo heads' garbage) the mesh arrays given back once a mesh has copied them, kept by their vertex count (a sex's lattice, coarse or whole)
        private const int ArraysKept = 8;
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, System.Collections.Concurrent.ConcurrentBag<HeadArrays>> ArraysBySize =
            new System.Collections.Concurrent.ConcurrentDictionary<int, System.Collections.Concurrent.ConcurrentBag<HeadArrays>>();

        private static System.Collections.Concurrent.ConcurrentBag<HeadArrays> ArraysOfSize(int n)
        {
            if (!ArraysBySize.TryGetValue(n, out System.Collections.Concurrent.ConcurrentBag<HeadArrays> bag))
                bag = ArraysBySize.GetOrAdd(n, new System.Collections.Concurrent.ConcurrentBag<HeadArrays>());
            return bag;
        }

        private static void GiveBack(HeadArrays a)
        {
            System.Collections.Concurrent.ConcurrentBag<HeadArrays> bag = ArraysOfSize(a.Points.Length);
            if (bag.Count < ArraysKept) bag.Add(a);
        }

        /// <summary>A head's mesh arrays in Unity's axes (any thread), in arrays given back by an earlier mesh where there are some of its size; every element written.</summary>
        private static HeadArrays ArraysOf(HeadGeometry g)
        {
            int n = g.Vertices;
            if (!ArraysOfSize(n).TryTake(out HeadArrays a)) a = new HeadArrays();
            a.Painted = g.Painted;
            Vector3[] points = HeadLattice.Scratch.Take(ref a.Points, n);
            Vector3[] normals = HeadLattice.Scratch.Take(ref a.Normals, n);
            Vector4[] tangents = HeadLattice.Scratch.Take(ref a.Tangents, n);
            Vector2[] uvs = HeadLattice.Scratch.Take(ref a.Uvs, n);
            Color[] colours = HeadLattice.Scratch.Take(ref a.Colours, n);
            Vector3 low = n > 0 ? new Vector3(float.MaxValue, float.MaxValue, float.MaxValue) : Vector3.zero, high = n > 0 ? -low : Vector3.zero;
            for (int v = 0; v < n; v++)
            {
                points[v] = new Vector3(g.Positions[v * 3], g.Positions[v * 3 + 1], SimDrawn.Z(g.Positions[v * 3 + 2]));
                low = Vector3.Min(low, points[v]);
                high = Vector3.Max(high, points[v]);
                normals[v] = new Vector3(g.Normals[v * 3], g.Normals[v * 3 + 1], SimDrawn.Z(g.Normals[v * 3 + 2]));
                // (A mirror turns the bitangent's handedness: the sign turns with it.)
                tangents[v] = new Vector4(g.Tangents[v * 4], g.Tangents[v * 4 + 1], SimDrawn.Z(g.Tangents[v * 4 + 2]), SimDrawn.Hand * g.Tangents[v * 4 + 3]);
                uvs[v] = new Vector2(g.Uvs[v * 2], g.Uvs[v * 2 + 1]);
                // (lane 2: alpha is how thin the skin is there, one less it: the ears' rim lets the light through, HeadGeometries.EarThin)
                float thin = v >= g.SkullVertices && !g.Painted ? HeadGeometries.EarThin((v - g.SkullVertices) % HeadGeometries.SculptedEarVertices) : 0f;
                // (D61: a painted head's vertex colours are its skin, sRGB, and go to the shader linear; a photo head's are shade multiples, left as they are)
                var paint = new Color(g.Colours[v * 3], g.Colours[v * 3 + 1], g.Colours[v * 3 + 2], 1f - thin);
                colours[v] = g.Painted ? LookColor.ToLinear(paint) : paint;
            }
            // (round 16) uv1: on a photo head's skull, 2 + how far down the skirt the vertex is (LatticeHead.SkirtShares) and the neck's normal its
            // column lands on (Unity axes), for the showcase's feather of the head into the neck (HacsUrpForward: _HeadFeather); zeros on the ears,
            // the closing ring and every painted head
            Vector4[] skirt = HeadLattice.Scratch.Take(ref a.Skirt, n);
            Array.Clear(skirt, 0, n);
            LatticeHead lattice = g.Skull;
            if (!g.Painted && lattice?.SkirtShares != null)
                for (int v = 0; v < g.SkullVertices; v++)
                    if (lattice.SkirtNeckNormals[v * 3 + 1] != 0f || lattice.SkirtNeckNormals[v * 3] != 0f || lattice.SkirtNeckNormals[v * 3 + 2] != 0f)
                        skirt[v] = new Vector4(2f + lattice.SkirtShares[v], lattice.SkirtNeckNormals[v * 3], lattice.SkirtNeckNormals[v * 3 + 1], SimDrawn.Z(lattice.SkirtNeckNormals[v * 3 + 2]));
            var bounds = new Bounds();
            bounds.SetMinMax(low, high);
            a.Bounds = bounds;
            // submesh 0: the near triangles and the ears; submesh 1: the coarse triangles and the ears
            a.Near = Wound(g.Near, g.Ears, a.Near);
            a.Far = g.Far != null ? Wound(g.Far, g.Ears, a.Far) : null;
            return a;
        }

        private HeadMesh Make(HeadGeometry g, FaceRecord record, bool female, string name, HeadArrays made = null)
        {
            HeadArrays a = made ?? ArraysOf(g);
            var mesh = new Mesh { name = "head " + name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(a.Points);
            mesh.SetNormals(a.Normals);
            mesh.SetTangents(a.Tangents);
            mesh.SetUVs(0, a.Uvs);
            mesh.SetColors(a.Colours);
            mesh.SetUVs(1, a.Skirt);
            bool far = a.Far != null;
            mesh.subMeshCount = far ? 2 : 1;
            mesh.SetTriangles(a.Near, 0, false);
            if (far) mesh.SetTriangles(a.Far, 1, false);
            mesh.bounds = a.Bounds;
            Vertices += g.Vertices;
            var head = new HeadMesh { Mesh = mesh, Painted = g.Painted, HasFar = far, Radius = g.Radius, Geometry = g.Painted ? null : g, Lattice = g.Painted ? FitOnly(g) : null };
            if (!g.Painted) head.Block = Block(record, female, g.Scalp);
            // (w4s: a painted head's vertices into its lattice's bank too, drawn with the rest of the crowd's in one call)
            else Deposit(head, a, female);
            // (the mesh and the bank have copied them: the arrays serve the next head's)
            GiveBack(a);
            return head;
        }

        /// <summary>
        /// (round 33, the heap) What a painted head is kept for once its mesh is made: its men's helmets fitted to it (HelmetDresser: its points, normals,
        /// uvs and the skull's vertex count). Its lattice, tangents, colours and triangles, three quarters of it, are the mesh's now and left to the collector.
        /// </summary>
        private static HeadGeometry FitOnly(HeadGeometry g) => new HeadGeometry
        {
            Positions = g.Positions, Normals = g.Normals, Uvs = g.Uvs, SkullVertices = g.SkullVertices, Vertices = g.Vertices, Painted = g.Painted, Radius = g.Radius,
        };

        private static int[] Wound(int[] first, int[] second, int[] into = null)
        {
            int[] triangles = into != null && into.Length == first.Length + second.Length ? into : new int[first.Length + second.Length];
            int at = 0;
            foreach (int[] list in new[] { first, second })
                for (int t = 0; t < list.Length; t += 3)
                {
                    triangles[at++] = list[t];
                    triangles[at++] = list[t + SimDrawn.B];
                    triangles[at++] = list[t + SimDrawn.C];
                }
            return triangles;
        }

        private Texture2D Texture(string name)
        {
            if (!_textures.TryGetValue(name, out Texture2D texture))
            {
                if (_stale.Remove(name, out texture)) { }
                else if (_loads.Remove(name, out ResourceRequest loading) && loading.isDone && loading.asset is Texture2D loaded) texture = loaded;
                else texture = Resources.Load<Texture2D>("Faces/" + name);
                _textures[name] = texture;
            }
            return texture;
        }

        /// <summary>The maps a cast's block takes, in its order: albedo, relief, rough, fine, detail, wrinkles, pores.</summary>
        private string[] BlockMaps(FaceRecord record, bool female)
        {
            FaceCast cast = record.Cast;
            string id = cast.FaceId ?? _data.FaceIds[cast.Face];
            HeadShape shape = MadeFaces.ShapeFor(_data, cast, female, MadeFaces.Of(cast));
            return new[] { id + "-albedo", "relief-" + (female ? "female" : "male") + "-" + shape.Relief, "rough", id + "-normal", "detail", "wrinkles", "pores" };
        }

        /// <summary>(w4o) Starts loading the maps of a cast not loaded yet, off this thread (a crowd photo head's, made when they are in); false once all are in.</summary>
        private bool LoadingMaps(string[] maps)
        {
            bool waiting = false;
            foreach (string name in maps)
            {
                if (_textures.ContainsKey(name) || _stale.ContainsKey(name)) continue;
                if (!_loads.TryGetValue(name, out ResourceRequest loading)) _loads[name] = loading = Resources.LoadAsync<Texture2D>("Faces/" + name);
                waiting |= !loading.isDone;
            }
            return waiting;
        }

        /// <summary>photoSkinMaterial's numbers for a cast, in a property block: the maps by the face's id, the tone, the detail, the hair's tint and the scalp.</summary>
        private MaterialPropertyBlock Block(FaceRecord record, bool female, Scalp scalp)
        {
            FaceCast cast = record.Cast;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_HeadFeather", 1f);  // (round 16: the showcase feathers the skirt into the neck; the parity face has no such uniform)
            string[] maps = BlockMaps(record, female);
            block.SetTexture("_MainTex", Texture(maps[0]));
            block.SetTexture("_Relief", Texture(maps[1]));
            block.SetTexture("_Rough", Texture(maps[2]));
            block.SetTexture("_Fine", Texture(maps[3]));
            block.SetTexture("_Detail", Texture(maps[4]));
            block.SetTexture("_Wrinkle", Texture(maps[5]));
            block.SetTexture("_Pores", Texture(maps[6]));
            float neutral = (float)_data.Neutral;
            // (v13: a face colour tints the tone, and the hair's tint is worked against it so black hair stays black)
            Color32 tone = cast.Tone;
            float[] skin = { tone.r / 255f, tone.g / 255f, tone.b / 255f };
            // (a made face: its surface sliders and makeup; its tone takes the skin lighter or darker first, as skin.js updateSkin does, the hair's tint then
            // worked against the toned skin and the makeup's colours fitted to it)
            MadePaint paint = MadeFaces.Of(cast)?.Paint(new Color(skin[0], skin[1], skin[2], 1f), neutral);
            if (paint != null) for (int c = 0; c < 3; c++) skin[c] *= paint.ToneScale;
            Color drawnHair = DrawnHair(cast.Paint);
            float[] hair = { drawnHair.r, drawnHair.g, drawnHair.b };
            block.SetColor(ColourId, new Color(skin[0] / neutral, skin[1] / neutral, skin[2] / neutral, 1f));
            // (round 16: the skin the body's neck is painted in, which the skirt turns to where it meets it; made linear by Unity, as the body's is)
            // (a made face's toned skin: the skirt and neck follow the tone slider as the face does; the photo cast's own tone was a seam at the neck)
            block.SetColor("_HeadSkin", new Color(Mathf.Min(1f, skin[0]), Mathf.Min(1f, skin[1]), Mathf.Min(1f, skin[2]), 1f));
            // (D61: _Color is a SetColor, made linear by Unity; the hair's tints over it and the neutral they are drawn at are made linear here)
            // (the shader paints hair at tint x _Neutral x _Color: each tint made so that comes to the hair's linear value)
            float Lin(float over, float s) => LookColor.Over(over * Mathf.Max(0.05f, s), s / neutral) / LookColor.ToLinear(neutral);
            block.SetVector("_HairTint", new Vector4(Lin(Tint(hair[0], skin[0]), skin[0]), Lin(Tint(hair[1], skin[1]), skin[1]), Lin(Tint(hair[2], skin[2]), skin[2]), 0f));
            block.SetVector("_GreyTint", new Vector4(Lin(Tint(AgeGrey.r, skin[0]), skin[0]), Lin(Tint(AgeGrey.g, skin[1]), skin[1]), Lin(Tint(AgeGrey.b, skin[2]), skin[2]), 0f));
            block.SetFloat("_HairGrey", (float)HairGrey(cast.Age));
            block.SetFloat("_Neutral", LookColor.ToLinear(neutral));
            block.SetFloat("_Seed", (float)cast.Detail[0]);
            // (a beard of a week: a shadow of hairs on the skin, no cards and no cover)
            bool shortBeard = cast.FacialHair == ShortBeard;
            block.SetFloat("_Stubble", shortBeard ? Mathf.Max(0.85f, (float)cast.Detail[1]) : (float)cast.Detail[1]);
            block.SetFloat("_Freckles", (float)cast.Detail[2]);
            block.SetFloat("_Moles", (float)cast.Detail[3]);
            block.SetFloat("_Redness", (float)cast.Detail[4]);
            block.SetFloat("_Wrinkles", (float)cast.Detail[5]);
            block.SetFloat("_Hairline", (float)scalp.Hairline);
            block.SetFloat("_Temple", (float)scalp.Temple);
            block.SetFloat("_Sideburn", (float)scalp.Sideburn);
            block.SetFloat("_HairNape", (float)scalp.Nape);
            block.SetFloat("_HairDensity", (float)scalp.Density);
            block.SetFloat("_Crown", (float)scalp.Crown);
            block.SetFloat("_HairSeed", (float)scalp.Seed);
            bool beard = cast.FacialHair == "beard" || cast.FacialHair == "longBeard";
            bool mustache = beard || cast.FacialHair == "mustache" || cast.FacialHair == "handlebar";
            block.SetFloat("_Age", (float)cast.Age);
            block.SetFloat("_Female", female ? 1f : 0f);
            if (record.Hard != null) block.SetVector("_Hard", new Vector4(record.Hard.Soot, record.Hard.Hollow, record.Hard.Dry, 0f));
            block.SetFloat("_Beard", beard ? 0.85f : shortBeard ? 0.16f : 0f);
            block.SetFloat("_Mustache", mustache ? 0.85f : shortBeard ? 0.16f : 0f);
            // (lane hair) a shaved pate drawn as stubble, not the photo's pale one
            block.SetFloat("_Shaved", HairCardsOn && (cast.HairScalp == "pate" || cast.HairScalp == "front" || cast.HairScalp == "band") ? 1f : 0f);
            if (paint != null) SetPaint(block, paint, cast);
            return block;
        }

        // (lane 2: no ceiling of 1, which held a hair lighter than the skin, channel by channel, to the skin's own colour: grey and white hair came out
        // skin-hued, a pale yellow-blond cap; Fable review 1 #3)
        // (lane 2, owner 2026-12-13: and no floor of 0.12, which held a black hair (the roster's #120d0a) to an eighth of the skin, channel by channel: a skin-hued
        // dark brown on every pale or ruddy face; now black stays black)
        private static float Tint(float hair, float skin) => Mathf.Min(6f, Mathf.Max(0.015f, hair / Mathf.Max(0.05f, skin)));

        /// <summary>
        /// (lane 2, owner 2026-12-13) The hair as painted: a black (luminance under 0.1: the roster's #120d0a) loses most of its warmth and a little of its
        /// light (#120d0a was drawn about #070606; mac-hair, after linear colour: eased to lose a tenth of its light and most of its warmth, about #0d0d0c: at 0.2 of its light, linear colour crushed it to a flat #000 with no sheen), as sunlit black hair is a near-neutral dark with a cool sheen; at the light a daylit face takes (gamma space), the roster's warm 5% came
        /// out a dark brown (about #3a2d25 on the sheet). Hair above 0.1 is the colour given.
        /// </summary>
        public static Color DrawnHair(Color hair)
        {
            float l = hair.r * 0.3f + hair.g * 0.59f + hair.b * 0.11f;
            float k = Mathf.Clamp01((0.1f - l) / 0.06f);
            Color c = Color.Lerp(hair, new Color(l, l, l), k) * (1f - 0.1f * k);
            c.a = 1f;
            return c;
        }

        /// <summary>(lane 2, Fable review 1 #3) The grey white age brings (from 40, most of the way by 75).</summary>
        /// <summary>A facial hair the web has not: short stubble (a look's facialHair).</summary>
        public const string ShortBeard = "shortBeard";
        public static readonly Color AgeGrey = new Color(0.64f, 0.65f, 0.67f);

        /// <summary>
        /// (lane 2) The share of his hairs gone grey (<see cref="AgeGrey"/>) at his age: none at 38, about half at 55, nearly all (0.95) by 72. The look's colour
        /// (HRPL FACE paint) is not greyed by the recorder; the page greyed only the cast's own toward a brownish 0x9a958e, which read as blond. The shader
        /// greys hair by hair (salt and pepper), the brows with it.
        /// </summary>
        public static double HairGrey(double age)
        {
            double t = Math.Min(1, Math.Max(0, (age - 38) / 34));
            return t * t * (3 - 2 * t) * 0.95;
        }

        /// <summary>His painted hair's mean colour at his age (the look's and the grey, by <see cref="HairGrey"/>).</summary>
        public static Color HairAt(Color32 look, double age) => Color.Lerp(look, AgeGrey, (float)HairGrey(age));

        private static readonly Unity.Profiling.ProfilerMarker MarkMakeCrowd = new Unity.Profiling.ProfilerMarker("Heads.MakeCrowd"),
            MarkCrowdHair = new Unity.Profiling.ProfilerMarker("Heads.CrowdHair"), MarkCrowdFaces = new Unity.Profiling.ProfilerMarker("Heads.MakeCrowdFaces"),
            MarkCrowdAhead = new Unity.Profiling.ProfilerMarker("Heads.CrowdAhead"),
            MarkPhotoShape = new Unity.Profiling.ProfilerMarker("Heads.PhotoShape"), MarkPhotoArrays = new Unity.Profiling.ProfilerMarker("Heads.PhotoArrays"),
            MarkAheadShape = new Unity.Profiling.ProfilerMarker("Heads.AheadShape");

        /// <summary>Draw the heads of the men drawn this frame, set on their head bones as <paramref name="bodies"/> last posed them.</summary>
        public void Draw(IFrameSource source, BodyRenderer bodies, Camera camera)
        {
            Instances = 0;
            Calls = 0;
            BankCalls = PaintedCalls = PhotoCalls = 0;
            NearPainted = 0;
            HairCalls = 0;
            HairTriangles = 0;
            foreach (List<Matrix4x4> list in _crowd.Values) list.Clear();
            if (_data == null) return;
            double scale = HeadSize * (1 - HeadSmaller);
            float tan = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            if (_pending.Count > 0)
            {
                // (round 14: the heads of the crowd men drawn this frame and not made yet, made now, before any is drawn)
                _needed.Clear();
                _neededSet.Clear();
                for (int i = 0; i < _men.Length; i++)
                {
                    Man man = _men[i];
                    if (man == null || man.Head != null || man.Template < 0 || bodies.Culled(i) || !bodies.HeadFrame(i, out _)) continue;
                    if (_pending.ContainsKey(man.Template) && _neededSet.Add(man.Template)) _needed.Add(man.Template);
                }
                FrameCost.Part("heads");
                using (MarkMakeCrowd.Auto()) MakeCrowd(_needed);
                FrameCost.Part("heads: drawn men's made");
                using (MarkCrowdAhead.Auto()) CrowdAheadStep();
                FrameCost.Part("heads: made ahead");
            }
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null || man.Head == null) continue;
                if (bodies.Culled(i) || !bodies.HeadFrame(i, out BoneFrame f)) { man.Pixels = 0; continue; }
                double seat = HeadSeat * man.Radius;
                double s = scale * man.Ratio;
                Matrix4x4 matrix = SimDrawn.Turn(f.X, f.Y, f.Z, s);
                Vector3 at = SimDrawn.At(f.Origin.X - f.Y.X * seat, f.Origin.Y - f.Y.Y * seat, f.Origin.Z - f.Y.Z * seat);
                matrix.SetColumn(3, new Vector4(at.x, at.y, at.z, 1));
                if (man.Crowd)
                {
                    man.Pixels = PixelsOf(man.Head.Radius * man.Ratio, matrix, camera);
                    HeadMesh face = CrowdFaceOf(man);
                    if (face != null) DrawCrowdFace(face, matrix);
                    else QueuePainted(man.Head, matrix);
                    QueueCrowdHair(man.Head, matrix, man.Pixels);
                    continue;
                }
                // the coarse triangles when the head stands under HEAD_LOD pixels, with a band so it does not flicker at the edge
                float distance = Mathf.Max(1e-3f, (matrix.GetColumn(3) - (Vector4)camera.transform.position).magnitude);
                double px = (2 * man.Head.Radius * 1.06) / (2 * distance * tan) * camera.pixelHeight;
                man.Pixels = px;
                double edge = LodPixels * (1 + (man.Far ? LodBand : -LodBand));
                man.Far = man.Head.HasFar && px < edge;
                DrawTap.Sink?.Rigid(man.Head.Mesh, 0, matrix, "head");
                if (DrawParts.Heads) Graphics.DrawMesh(man.Head.Mesh, matrix, _full, 0, null, man.Far ? 1 : 0, man.Head.Block, ShadowCastingMode.On, true);
                Instances++;
                Calls++;
                if (HairLevel(px) == 0) SwingHair(man.Head.Hair, matrix, Time.deltaTime);
                DrawHair(man.Head.Hair, matrix, px, null);
            }
            FrameCost.Part("heads: men");
            using (MarkCrowdHair.Auto()) DrawCrowdHair();
            FrameCost.Part("heads: crowd hair");
            StartPhotoShapes();
            using (MarkCrowdFaces.Auto()) MakeCrowdFaces();
            FrameCost.Part("heads: photo faces");
            DrawBanks();
            foreach (KeyValuePair<HeadMesh, List<Matrix4x4>> pair in _crowd)
            {
                List<Matrix4x4> list = pair.Value;
                for (int from = 0; from < list.Count; from += InstanceBatch.MaxPerCall)
                {
                    int count = Math.Min(InstanceBatch.MaxPerCall, list.Count - from);
                    list.CopyTo(from, _matrices, 0, count);
                    if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Rigid(pair.Key.Mesh, 0, _matrices[k], "head:painted");
                    if (DrawParts.Heads) Graphics.DrawMeshInstanced(pair.Key.Mesh, 0, _painted, _matrices, count, null, ShadowCastingMode.On, true);
                    Instances += count;
                    Calls++;
                    PaintedCalls++;
                }
            }
        }

        private void Release()
        {
            foreach (HeadMesh head in _owned) { Destroy(head.Mesh); ReleaseHair(head); }
            _owned.Clear();
            _templates.Clear();
            StopCrowdAhead();
            _pending.Clear();
            ReleaseCrowdFaces();
            ReleaseBanks();
            foreach (Texture2D old in _stale.Values) ResourceBytes.Release(old);
            _stale = new Dictionary<string, Texture2D>(_textures);
            _textures.Clear();
            _loads.Clear();
            _crowd = new Dictionary<HeadMesh, List<Matrix4x4>>();
            _men = Array.Empty<Man>();
            _drivenTo = -1;
            Vertices = 0;
        }

        private static void Destroy(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        public void Dispose()
        {
            Release();
            foreach (Texture2D old in _stale.Values) ResourceBytes.Release(old);
            _stale.Clear();
        }

        /// <summary>The face maps held for this fight (a test).</summary>
        public int FaceMapsHeld => _textures.Count;

        /// <summary>(w4l) The face maps held and their memory (Profiler.GetRuntimeMemorySizeLong, as the build target imports them), and the largest's size and format.</summary>
        public string FaceMapsMemory()
        {
            long bytes = 0, most = 0;
            string largest = "";
            foreach (KeyValuePair<string, Texture2D> pair in _textures)
            {
                if (pair.Value == null) continue;
                long b = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(pair.Value);
                bytes += b;
                if (b > most) { most = b; largest = pair.Key + " " + pair.Value.width + "x" + pair.Value.height + " " + pair.Value.format + " " + (b / 1048576.0).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " MB"; }
            }
            return _textures.Count + " maps, " + (bytes / 1048576.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " MB (largest " + largest + ")";
        }
    }
}
