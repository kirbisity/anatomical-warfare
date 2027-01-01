using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Puts each man's baked helmet, props and scabbards (<see cref="HelmetRenderer"/>) where the page does, for the frame shown (slice G4-W2): the head and hips matrices from the
    /// bones <see cref="BodyRenderer"/> last posed him with (<see cref="HelmetPlacement"/>), and the dress events of the replay (HRPL v7: <see cref="DressEvents"/>) taking the plume,
    /// the crest or the helmet off him from the frame they happened. A scabbard's hilt is left out while that weapon is in his main hand (render.js:4767). The baked pieces are keyed
    /// by the replay's key and the man's index ("duel/0": helmetbake.mjs); a man with none wears his look's (GV-UNITS N1: <see cref="HelmetLooks"/>, baked by look for the custom battle's
    /// men, scaled to his head and painted in his colours), and a man with neither is left to G1's ellipsoid. (Slice G4-W2b: a crowd man wears his template's pieces, on his own head bone, scaled by his head over his template's, and a man drawn in full has them fitted to his head (HelmetFit: its seat, its size, its cloth laid; the war mask drawn out clear of the face), as render.js does.)
    /// </summary>
    public sealed partial class HelmetDresser
    {
        private readonly HelmetRenderer _renderer;
        private readonly double[] _m = new double[16], _headJs = new double[16];
        private IFrameSource _source;
        private string[] _keys = System.Array.Empty<string>();
        private List<DressEvent> _events = new List<DressEvent>();
        private ManFit[] _fits = System.Array.Empty<ManFit>();
        private bool[] _fitted = System.Array.Empty<bool>();
        private bool[] _crowd = System.Array.Empty<bool>();
        // ---- GV-UNITS N1: the looks' pieces, for a man the replays have none for
        private readonly HelmetRenderer _lookRenderer;
        private readonly HelmetLooks _looks;
        private int[][] _lookPieces = System.Array.Empty<int[]>();
        // (each man's laid meshes' name, "look#i", made once)
        private string[] _lookNames = System.Array.Empty<string>();
        private readonly double[] _visorAt = new double[16];
        private int[][] _colours = System.Array.Empty<int[]>();
        private string[] _paintKeys = System.Array.Empty<string>();
        private double[] _lookRadius = System.Array.Empty<double>();
        private ManFit[] _lookFits = System.Array.Empty<ManFit>();
        private bool[] _lookFitted = System.Array.Empty<bool>();
        /// <summary>
        /// (w4l) Whether crowd men's helmets are fitted to their template's head (`-hacsCrowdHelmetFit 1`). Off by default: the page's fit only lays
        /// cloth out where the head stands through it, so a coif's or aventail's fall looks the same fitted or not (proof crowd-helmet-fit), and the
        /// fits, made on the main thread as the templates' heads come, cost custom500 0.43x to 0.32x of real time on the Mac.
        /// </summary>
        public static bool CrowdFit = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdHelmetFit") is int at && at >= 0 && at + 1 < global::Hacs.Prefs.EditorArgs.Get().Length
            && global::Hacs.Prefs.EditorArgs.Get()[at + 1] != "0";
        /// <summary>(w4l) The crowd's helmet fits, one a template's head and pieces, and each crowd man's laid-mesh name for his.</summary>
        private readonly System.Collections.Generic.Dictionary<string, ManFit> _crowdFits = new System.Collections.Generic.Dictionary<string, ManFit>();
        private string[] _crowdLaidIds = System.Array.Empty<string>();
        /// <summary>Whether a man's look has a hat tied on under his chin (ChinCord.Tied): a crowd man's cords are laid on his template's head even with the crowd's fits off.</summary>
        private bool[] _tied = System.Array.Empty<bool>();
        /// <summary>A crowd man's key for his template's look fit (CrowdLookFitOf), built once.</summary>
        private string[] _crowdKeys = System.Array.Empty<string>();
        /// <summary>(lane hair 3) Each man's headgear open on top for his topknot (<see cref="OpenTop"/>), asked once a battle.</summary>
        private bool[] _openTop = System.Array.Empty<bool>();
        // ---- a look's clear visor (HelmetLookDress.Visor), drawn see-through over its helmet
        private InstanceBatch[] _visor = System.Array.Empty<InstanceBatch>();
        private readonly Dictionary<string, InstanceBatch> _visors = new Dictionary<string, InstanceBatch>();
        private Material _glass;
        private readonly List<InstanceBatch> _visorsUsed = new List<InstanceBatch>();

        /// <param name="looks">The looks' meshes and paint (null: loaded from Resources, hacs-helmlooks and hacs-helmlooks-paint, where they are there).</param>
        public HelmetDresser(HelmetMeshes meshes, HelmetLooks looks = null)
        {
            long lap = LoadLap.Now, t = lap;
            _renderer = new HelmetRenderer(meshes);
            t = LoadLap.Add("prepare: helmet dresser: the replays' helmets' renderer", t);
            _looks = looks ?? LooksFromResources();
            t = LoadLap.Add("prepare: helmet dresser: the looks read (their keys; the pieces on first use)", t);
            // (the Unity look's finish on the looks: HelmetLookDress, once a looks file; round 23: on lazy looks, each piece as it is first read)
            HelmetLookDress.Apply(_looks);
            t = LoadLap.Add("prepare: helmet dresser: the looks' finish set (HelmetLookDress)", t);
            if (_looks != null)
            {
                // (the looks wear the replays' sheets and their own: hacs-helmlooks-sheets, those the replays' file has not)
                byte[] own = ResourceBytes.Take("hacs-helmlooks-sheets");
                HelmetSheetFile sheets = own == null ? null : HelmetSheetFile.FromBytes(own, lazy: true);
                t = LoadLap.Add("prepare: helmet dresser: the looks' sheets read", t);
                _lookRenderer = new HelmetRenderer(new HelmetMeshes(_looks.File, sheets ?? meshes.Sheets, meshes.Shader) { MoreSheets = sheets == null ? null : meshes.Sheets });
                LoadLap.Add("prepare: helmet dresser: the looks' renderer", t);
            }
            LoadLap.Add("prepare: helmet dresser", lap);
        }

        /// <summary>The looks baked into Resources (Viewer/Editor/Bake~/helmlooks.mjs), or null where the files are not there.</summary>
        public static HelmetLooks LooksFromResources()
        {
            byte[] meshes = ResourceBytes.Take("hacs-helmlooks");
            byte[] paint = meshes == null ? null : ResourceBytes.Take("hacs-helmlooks-paint");
            // (round 23: read lazily, each piece read and finished on its first use, so a battle holds only its men's; round 14 kept every look read and
            // finished across battles (2 to 6 s to finish them all), which lazy reading makes unneeded: a next battle reads its keys and its own pieces)
            return meshes == null || paint == null ? null : HelmetLooks.Lazily(meshes, paint, () => ResourceBytes.Take("hacs-helmlooks"));
        }

        public HelmetLooks Looks => _looks;

        /// <summary>The battle is over: its helmets' sheets let go (<see cref="HelmetMeshes.ReleaseSheets"/>).</summary>
        public void Dispose()
        {
            _renderer.Meshes.ReleaseSheets();
            _lookRenderer?.Meshes.ReleaseSheets();
            // (and the laid meshes: the leads' cloth and cords, the crowd templates' cords)
            _renderer.ForgetLaid();
            _lookRenderer?.ForgetLaid();
            ForgetKitCords();
            _source = null;
        }
        public HelmetRenderer LookRenderer => _lookRenderer;

        public HelmetRenderer Renderer => _renderer;
        public int Instances => _renderer.Instances + (_lookRenderer?.Instances ?? 0);
        public int Calls => _renderer.Calls + (_lookRenderer?.Calls ?? 0);

        /// <summary>
        /// (round 23) A battle opened: its men's looks bound and the pieces they wear read and finished now, on worker threads (HelmetLooks.Warm), not in
        /// its first frames; then the inflated files let go.
        /// </summary>
        public void Open(IFrameSource source) => LoadSteps.Drain(OpenSteps(source));

        /// <summary>The same in steps (LoadSteps).</summary>
        public System.Collections.IEnumerator OpenSteps(IFrameSource source)
        {
            if (source == null) yield break;
            long t = LoadLap.Now;
            Bind(source);
            LoadLap.Add("open: helmet dresser: the men's looks bound", t);
            yield return "helmets: the looks bound";
            t = LoadLap.Now;
            if (_looks == null || !_looks.Lazy) yield break;
            var used = new HashSet<int>();
            foreach (int[] pieces in _lookPieces) if (pieces != null) used.UnionWith(pieces);
            yield return _looks.WarmAhead(used);
            _looks.Settle();
            LoadLap.Add("open: helmet dresser: the looks' pieces the men wear read and finished (" + used.Count + " of " + _looks.File.Pieces.Length + ")", t);
            yield return "helmets: their pieces";
        }

        /// <summary>What the first draw would make of the men's looks (the leads' fits, the pieces' painted meshes), some a step (LoadSteps), their heads there.</summary>
        public System.Collections.IEnumerator ReadySteps(IFrameSource source, BodyRenderer bodies, HeadRenderer heads)
        {
            if (source == null || _lookRenderer == null || Hidden) yield break;
            Bind(source);
            long since = LoadLap.Now;
            for (int i = 0; i < _keys.Length; i++)
            {
                if (_lookPieces[i] == null || bodies.KitHead(i) || _renderer.Has(KeyOf(source, i, bodies))) continue;
                bool crowdMan = bodies.CrowdMan(i);
                double ratio = _lookRadius[i] > 0 ? source.Fighter(i).Body.Lengths[BodyRecord.HeadRadius] / _lookRadius[i] : 1;
                ManFit fit = crowdMan ? CrowdLookFitOf(source, i, heads) : LookFitOf(source, i, heads, ratio);
                string laidId = crowdMan && fit != null ? _crowdLaidIds[i] : _lookNames[i] ??= "look#" + i;
                _lookRenderer.Ready(_lookPieces[i], laidId, fit, _looks, _colours[i], _paintKeys[i], OpenTop(source, i));
                if (LoadLap.MsSince(since) > 20) { yield return "helmets: some fitted and painted"; since = LoadLap.Now; }
            }
            yield return "helmets: fitted and painted";
        }

        /// <summary>(v14 REBUILT) Forget the bound source: the men's helmets and looks are bound again from their latest records at the next draw.</summary>
        public void Forget() => _source = null;

        private void Bind(IFrameSource source)
        {
            if (ReferenceEquals(_source, source)) return;
            _source = source;
            _keys = new string[source.FighterCount];
            _fits = new ManFit[_keys.Length];
            _fitted = new bool[_keys.Length];
            _crowd = new bool[_keys.Length];
            _renderer.ForgetLaid();
            ForgetKitCords();
            for (int i = 0; i < _keys.Length; i++) _keys[i] = source.Key + "/" + i;
            _openTop = new bool[_keys.Length];
            for (int i = 0; i < _keys.Length; i++) _openTop[i] = OpenTop(source, i);
            _events = DressEvents.Of(source.Events);
            BindLooks(source);
        }

        /// <summary>Each man's look pieces (his helm's, his head props'), colours and baked head, where the replays have no pieces for him (nor for his crowd template).</summary>
        private void BindLooks(IFrameSource source)
        {
            int n = _keys.Length;
            _lookPieces = new int[n][];
            _lookNames = new string[n];
            _colours = new int[n][];
            _paintKeys = new string[n];
            _lookRadius = new double[n];
            _lookFits = new ManFit[n];
            _lookFitted = new bool[n];
            _crowdLaidIds = new string[n];
            _tied = new bool[n];
            _crowdKeys = new string[n];
            _crowdFits.Clear();
            _crowdAsked.Clear();
            _crowdMade = new System.Collections.Concurrent.ConcurrentDictionary<string, ManFit>();
            _visor = new InstanceBatch[n];
            _lookRenderer?.ForgetLaid();
            if (_looks == null || !DressTables.Get(out Hacs.Sim.Engine.Tables t, out Hacs.Sim.Engine.MemoTables memo)) return;
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                if (info.Dress == null || _renderer.Has(_keys[i])) continue;
                int template = info.Template;
                if (template >= 0 && template < n && template != i && _renderer.Has(_keys[template])) continue;
                List<string> keys;
                try { keys = HelmetLooks.KeysOf(info.Dress, t, memo); }
                catch (System.Exception e) { Debug.LogWarning("[helmets] the look of fighter " + i + " could not be made: " + e.Message); continue; }
                var pieces = new List<int>();
                double radius = 0;
                foreach (string key in keys)
                {
                    if (!_lookRenderer.Has(key)) continue;
                    pieces.AddRange(_lookRenderer.PiecesOf(key));
                    radius = _looks.RadiusOf(key);
                }
                if (pieces.Count == 0) continue;
                foreach (string key in keys) if (_visor[i] == null) _visor[i] = VisorBatch(key);
                _lookPieces[i] = pieces.ToArray();
                _lookRadius[i] = radius;
                foreach (int p in pieces) _tied[i] |= _looks.File.Pieces[p].Anchor == HelmetMeshFile.AnchorHead && ChinCord.Tied.Contains(_looks.File.Pieces[p].FitKind);
                _colours[i] = _looks.ColoursOf(info.Dress, t, memo, ((info.CornerColour.r << 16) | (info.CornerColour.g << 8) | info.CornerColour.b));
                _paintKeys[i] = HelmetLooks.PaintKey(_colours[i]);
            }
        }

        /// <summary>The see-through batch of a look's visor (null: it has none), made once a look.</summary>
        private InstanceBatch VisorBatch(string key)
        {
            if (_visors.TryGetValue(key, out InstanceBatch made)) return made;
            ShellDecal.Mesh visor = HelmetLookDress.VisorOf(_looks, key);
            InstanceBatch batch = null;
            if (visor != null)
            {
                Shader shader = ShaderLookup.Find(WeaponRenderer.GlassShader);
                if (shader != null)
                {
                    _glass ??= new Material(shader) { name = "helmet visor", enableInstancing = true };
                    batch = new InstanceBatch(VisorMesh(visor, key), _glass, false);
                }
            }
            _visors[key] = batch;
            return batch;
        }

        /// <summary>Decal geometry in the bake's axes as a Unity mesh: as SimDrawn lays it as <see cref="HelmetMeshes.Make"/> mirrors the pieces.</summary>
        public static Mesh VisorMesh(ShellDecal.Mesh visor, string name)
        {
            var points = new Vector3[visor.Count];
            var normals = new Vector3[visor.Count];
            var colours = new Color32[visor.Count];
            for (int v = 0; v < visor.Count; v++)
            {
                points[v] = new Vector3(visor.Points[v].x, visor.Points[v].y, SimDrawn.Z(visor.Points[v].z));
                normals[v] = new Vector3(visor.Normals[v].x, visor.Normals[v].y, SimDrawn.Z(visor.Normals[v].z));
                colours[v] = visor.Colours[v];
            }
            var triangles = new int[visor.Triangles.Count];
            for (int t = 0; t < triangles.Length; t += 3) { triangles[t] = visor.Triangles[t]; triangles[t + 1] = visor.Triangles[t + SimDrawn.B]; triangles[t + 2] = visor.Triangles[t + SimDrawn.C]; }
            var mesh = new Mesh { name = "visor " + name, vertices = points, normals = normals, colors = LookColor.ToLinear(colours), triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The pieces of the looks file man <paramref name="i"/> wears (null: none; he wears the replay's, or nothing).</summary>
        public int[] LookPiecesOf(IFrameSource source, int i)
        {
            Bind(source);
            return i < _lookPieces.Length ? _lookPieces[i] : null;
        }

        /// <summary>His role colours (<see cref="HelmetLooks.ColoursOf"/>), null where he wears no look.</summary>
        public int[] ColoursOf(IFrameSource source, int i)
        {
            Bind(source);
            return i < _colours.Length ? _colours[i] : null;
        }

        /// <summary>Whether a helmet is baked for fighter <paramref name="i"/> of the source (so G1's ellipsoid is left out).</summary>
        public bool Draws(IFrameSource source, int i, BodyRenderer bodies = null)
        {
            if (bodies != null && bodies.KitHead(i)) return true;
            Bind(source);
            return i < _keys.Length && (_renderer.Has(KeyOf(source, i, bodies)) || _lookPieces[i] != null);
        }

        /// <summary>The key of the pieces man <paramref name="i"/> wears: his own, or his template's when he is a crowd man drawn on his template's body.</summary>
        private string KeyOf(IFrameSource source, int i, BodyRenderer bodies)
        {
            if (bodies != null && bodies.CrowdMan(i))
            {
                int template = source.Fighter(i).Template;
                if (template >= 0 && template < _keys.Length && template != i && _renderer.Has(_keys[template])) return _keys[template];
            }
            return _keys[i];
        }

        /// <summary>Draw the men of <paramref name="source"/> that have pieces baked, as they stand at <paramref name="frame"/> (the buffer <paramref name="posed"/> holds).</summary>
        /// <summary>(lane hair, tools only) True: no helmet is drawn (the hair sheets' bare-headed battle shots).</summary>
        public bool Hidden;

        /// <summary>(lane hair 3) Whether man <paramref name="i"/>'s headgear is a cloth open on top (HairCards.BackHairHats), so his topknot comes through it.</summary>
        private static bool OpenTop(IFrameSource source, int i)
        {
            // (and only for a man whose hair is a knot on the crown, HairCards.HelmOf: any other man's cloth stays whole)
            return HairCards.HelmOf(source.Fighter(i)?.Body?.Face) == HairCards.Helm.OpenHat;
        }

        public void Draw(IFrameSource source, BodyRenderer bodies, int frame, HeadRenderer heads = null)
        {
            // (round 22: the replays' helmets file's inflated form let go once no man has needed a piece of it for a while)
            _renderer.Meshes.File.SettleIfIdle();
            _renderer.Meshes.Sheets?.SettleIfIdle();
            _lookRenderer?.Meshes.Sheets?.SettleIfIdle();
            _looks?.SettleIfIdle();
            if (Hidden) return;
            Bind(source);
            if (source.Live) _events = DressEvents.Of(source.Events);
            FrameBuffer posed = bodies.Posed;
            _renderer.Begin();
            _lookRenderer?.Begin();
            for (int i = 0; i < _keys.Length && posed != null; i++)
            {
                heads?.Bare(i, AllOff || DressEvents.Bareheaded(AccessoriesOf(i), frame));
                if (bodies.KitHead(i))
                {
                    bool off = HelmetOff(i, frame);
                    bodies.KitHelmetOff(i, off);
                    if (!off) DrawKitCord(source, bodies, heads, i);
                    continue;
                }
                string key = KeyOf(source, i, bodies);
                if (!_renderer.Has(key) && _lookPieces[i] != null && !bodies.Culled(i)) { DrawLook(source, bodies, posed, frame, heads, i); continue; }
                if (!_renderer.Has(key) || bodies.Culled(i)) continue;
                BoneFrame[] frames = bodies.FramesOf(i);
                if (frames == null) continue;
                BodyRecord body = source.Fighter(i).Body;
                // a crowd man on his template's pieces: his own head bone, his head over his template's as the scale
                bool crowd = !ReferenceEquals(key, _keys[i]);
                double ratio = crowd ? body.Lengths[BodyRecord.HeadRadius] / source.Fighter(source.Fighter(i).Template).Body.Lengths[BodyRecord.HeadRadius] : 1;
                HelmetPlacement.Head(frames[Rig.Head], body.Lengths[BodyRecord.HeadRadius], _m, 0, ratio);
                Matrix4x4 head = HelmetMeshes.ToUnity(_m);
                System.Array.Copy(_m, _headJs, 16);
                Vector3 pelvis = posed.Particle(i, Hacs.Sim.P.Pelvis);
                HelmetPlacement.Hips(frames[Rig.Pelvis], new D3(pelvis.x, pelvis.y, SimDrawn.Z(pelvis.z)), _m);
                Matrix4x4 hips = HelmetMeshes.ToUnity(_m);
                ManFit fit = crowd ? CrowdFitOf(source, i, heads, key) : FitOf(source, i, heads);
                _renderer.Add(key, head, hips, HiddenOf(source, posed, i, frame, key), fit, _headJs, crowd, _openTop[i]);
            }
            _renderer.End();
            _lookRenderer?.End();
            for (int k = 0; k < _visorsUsed.Count; k++) { _visorsUsed[k].Flush(); _visorsUsed[k].ResetStats(); }
            FlushKitCords();
        }

        /// <summary>
        /// Man <paramref name="i"/> in his look's pieces: on his own head bone, scaled by his head over the head they were baked on, painted in his colours; a man drawn
        /// in full has them fitted to his head (HelmetFit, on his head scaled to the bake's, so the fit's matrices ride the scaled head group).
        /// </summary>
        private void DrawLook(IFrameSource source, BodyRenderer bodies, FrameBuffer posed, int frame, HeadRenderer heads, int i)
        {
            BoneFrame[] frames = bodies.FramesOf(i);
            if (frames == null) return;
            BodyRecord body = source.Fighter(i).Body;
            double radius = body.Lengths[BodyRecord.HeadRadius];
            double ratio = _lookRadius[i] > 0 ? radius / _lookRadius[i] : 1;
            HelmetPlacement.Head(frames[Rig.Head], radius, _m, 0, ratio);
            Matrix4x4 head = HelmetMeshes.ToUnity(_m);
            System.Array.Copy(_m, _headJs, 16);
            Vector3 pelvis = posed.Particle(i, Hacs.Sim.P.Pelvis);
            HelmetPlacement.Hips(frames[Rig.Pelvis], new D3(pelvis.x, pelvis.y, SimDrawn.Z(pelvis.z)), _m);
            Matrix4x4 hips = HelmetMeshes.ToUnity(_m);
            bool crowdMan = bodies.CrowdMan(i);
            ManFit fit = crowdMan ? CrowdLookFitOf(source, i, heads) : LookFitOf(source, i, heads, ratio);
            ulong hidden = HiddenOf(source, posed, i, frame, _lookRenderer.Meshes, _lookPieces[i]);
            if (_visor[i] != null && (hidden & (1UL << _lookRenderer.Meshes.GroupOf(_lookPieces[i][0]))) == 0)
            {
                // (the visor rides the helmet: its first piece's matrix, as the fit set it)
                Matrix4x4 at = fit?.Adjust != null && fit.Adjust.Length > 0 && fit.Adjust[0] != null ? HelmetMeshes.ToUnity(HelmetFit.Multiply(_headJs, fit.Adjust[0], _visorAt)) : head;
                _visor[i].Add(at, new Color32(255, 255, 255, 255));
                if (!_visorsUsed.Contains(_visor[i])) _visorsUsed.Add(_visor[i]);
            }
            // (a crowd man's laid cloth is his template's fit in his colours: shared by every man of both, so it is one batch)
            string laidId = crowdMan && fit != null ? _crowdLaidIds[i] : _lookNames[i] ??= "look#" + i;
            // (a chin cord, 6 mm across, is under a pixel about as far off as a crowd man is drawn on his far body (CrowdLod.LodDistance, 12 m and on): not drawn there)
            bool cords = !crowdMan || !bodies.Far(i);
            _lookRenderer.AddPieces(_lookPieces[i], laidId, head, hips, hidden, fit, _headJs, true, _looks, _colours[i], _paintKeys[i], _openTop[i], cords);
        }

        /// <summary>
        /// (w4l) A crowd man's helmet fit: his template's painted head (its coarse lattice, HeadRenderer.CrowdLatticeOf) fitted with his pieces once a
        /// template, pieces and bake, and shared by every man of them, as his head and helmet are his template's scaled by his head. A coif or an
        /// aventail is laid over it as a lead's is over his head, not left hanging as baked. Null until the template's head is made.
        /// With the crowd's fits off, a tied hat's chin cords alone are laid on the template's head (<see cref="HelmetFit.Cords"/>), his hat worn as baked.
        /// </summary>
        private ManFit CrowdLookFitOf(IFrameSource source, int i, HeadRenderer heads)
        {
            if (_lookFitted[i] || !CrowdFit && !_tied[i]) return _lookFits[i];
            HeadGeometry g = heads?.CrowdLatticeOf(i);
            int template = heads?.TemplateOf(i) ?? -1;
            if (g == null || template < 0 || _lookRadius[i] <= 0) return null;
            // (built once a man: asked every frame while his template's fit is on its way)
            string key = _crowdKeys[i] ??= (CrowdFit ? "crowd#" : "cords#") + template + "#" + _lookRadius[i].ToString("R") + "#" + string.Join(",", _lookPieces[i]);
            if (!CrowdMade(key))
            {
                if (_crowdAsked.Contains(key)) return null;
                double radius = source.Fighter(template).Body.Lengths[BodyRecord.HeadRadius];
                double ratio = radius / _lookRadius[i];
                var points = new float[g.Positions.Length];
                for (int k = 0; k < points.Length; k++) points[k] = (float)(g.Positions[k] / ratio);
                var fitHead = new FitHead(points, g.Normals, g.Uvs, g.SkullVertices, true, radius / ratio);
                HelmetMeshFile file = _looks.File;
                int[] pieces = _lookPieces[i];
                if (!MakeCrowd(key, CrowdFit ? (System.Func<ManFit>)(() => Eased(HelmetFit.Of(file, pieces, fitHead))) : () => HelmetFit.Cords(file, pieces, fitHead))) return null;
            }
            _lookFitted[i] = true;
            // (the cords alone are not painted: one mesh for the template's men whatever their colours)
            _crowdLaidIds[i] = CrowdFit ? key + "#" + _paintKeys[i] : key;
            return _lookFits[i] = _crowdFits[key];
        }

        /// <summary>How a man's hat sits, for a proof's log: whether it is fitted, and its fit's lift and scale.</summary>
        public string Sits(int i)
        {
            if (_lookPieces == null || i >= _lookPieces.Length || _lookPieces[i] == null) return "no look";
            ManFit fit = _lookFits[i];
            return "baked on a head of " + _lookRadius[i].ToString("F4") + (fit == null ? ", not fitted" : ", lifts " + string.Join(" ", System.Linq.Enumerable.Select(fit.Adjust, m => m == null ? "-" : m[13].ToString("F4") + "/" + m[0].ToString("F3"))));
        }

        // (a crowd's fits on their way: each some 40 ms of one thread's, a long frame where a template first came near)
        private readonly System.Collections.Generic.HashSet<string> _crowdAsked = new System.Collections.Generic.HashSet<string>();
        private System.Collections.Concurrent.ConcurrentDictionary<string, ManFit> _crowdMade = new System.Collections.Concurrent.ConcurrentDictionary<string, ManFit>();

        /// <summary>Whether a crowd's fit is there, taken over from the worker that made it.</summary>
        private bool CrowdMade(string key)
        {
            if (_crowdFits.ContainsKey(key)) return true;
            if (!_crowdMade.TryRemove(key, out ManFit fit)) return false;
            _crowdFits[key] = fit;
            return true;
        }

        /// <summary>A crowd's fit made (<paramref name="make"/>): in a player on a worker, his hat worn as baked till it is there (false); in the editor's captures and tests at once.</summary>
        private bool MakeCrowd(string key, System.Func<ManFit> make)
        {
            if (UnityEngine.Application.isEditor) { _crowdFits[key] = Safely(key, make); return true; }
            if (!_crowdAsked.Add(key)) return false;
            System.Collections.Concurrent.ConcurrentDictionary<string, ManFit> made = _crowdMade;
            ViewerWorkers.Queue(_ => made[key] = Safely(key, make), null);
            return false;
        }

        /// <summary>A crowd's fit, or null where it failed (logged): his hat then worn as baked, no cord, and not asked again.</summary>
        private static ManFit Safely(string key, System.Func<ManFit> make)
        {
            try { return make(); }
            catch (System.Exception e) { Debug.LogWarning("[helmets] the crowd's fit " + key + " failed: " + e.Message); return null; }
        }

        /// <summary>
        /// A crowd's hard hats let out by a twentieth: fitted to a coarse head, which the painted one and its hair stand a few millimetres out of at the brow, and showed in scraps through a kettle hat.
        /// </summary>
        private static ManFit Eased(ManFit fit)
        {
            const double by = 1.045;
            for (int k = 0; fit?.Adjust != null && k < fit.Adjust.Length; k++)
            {
                if (fit.Laid != null && k < fit.Laid.Length && fit.Laid[k] != null) continue;
                double[] m = fit.Adjust[k];
                if (m == null) continue;
                m[0] *= by; m[12] *= by; m[10] *= by; m[14] *= by;
            }
            return fit;
        }

        /// <summary>(w4l) A crowd man on his template's replay pieces (<paramref name="key"/>): fitted to the template's head (his photo head where he is a lead, else his painted one) once.</summary>
        private ManFit CrowdFitOf(IFrameSource source, int i, HeadRenderer heads, string key)
        {
            if (!CrowdFit || _fitted[i]) return _fits[i];
            int template = source.Fighter(i).Template;
            HeadGeometry g = heads?.GeometryOf(template) ?? heads?.CrowdLatticeOf(i);
            if (g == null || template < 0) return null;
            if (!CrowdMade(key))
            {
                if (_crowdAsked.Contains(key)) return null;
                double radius = source.Fighter(template).Body.Lengths[BodyRecord.HeadRadius];
                HelmetMeshFile file = _renderer.Meshes.File;
                int[] pieces = _renderer.PiecesOf(key);
                var fitHead = new FitHead(g.Positions, g.Normals, g.Uvs, g.SkullVertices, true, radius);
                if (!MakeCrowd(key, () => Eased(HelmetFit.Of(file, pieces, fitHead)))) return null;
            }
            _fitted[i] = true;
            return _fits[i] = _crowdFits[key];
        }

        /// <summary>The fit of man <paramref name="i"/>'s look pieces to his head, made once: his head scaled by 1 / <paramref name="ratio"/> to the bake's (null: his head is not drawn here).</summary>
        private ManFit LookFitOf(IFrameSource source, int i, HeadRenderer heads, double ratio)
        {
            if (_lookFitted[i]) return _lookFits[i];
            HeadGeometry g = heads?.GeometryOf(i);
            if (g == null) return null;
            _lookFitted[i] = true;
            double radius = source.Fighter(i).Body.Lengths[BodyRecord.HeadRadius];
            var points = new float[g.Positions.Length];
            for (int k = 0; k < points.Length; k++) points[k] = (float)(g.Positions[k] / ratio);
            _lookFits[i] = HelmetFit.Of(_looks.File, _lookPieces[i], new FitHead(points, g.Normals, g.Uvs, g.SkullVertices, true, radius / ratio));
            return _lookFits[i];
        }

        /// <summary>The fit of man <paramref name="i"/>'s pieces to his head, made once (null: his head is not drawn here, or his helmet is closed: the page leaves it as it is).</summary>
        private ManFit FitOf(IFrameSource source, int i, HeadRenderer heads)
        {
            if (_fitted[i]) return _fits[i];
            HeadGeometry g = heads?.GeometryOf(i);
            if (g == null) return null;
            _fitted[i] = true;
            double radius = source.Fighter(i).Body.Lengths[BodyRecord.HeadRadius];
            _fits[i] = HelmetFit.Of(_renderer.Meshes.File, _renderer.PiecesOf(_keys[i]), new FitHead(g.Positions, g.Normals, g.Uvs, g.SkullVertices, true, radius));
            return _fits[i];
        }

        /// <summary>The groups of man <paramref name="i"/> not drawn at <paramref name="frame"/>: what has come off him, and the hilt of a weapon he holds.</summary>
        public ulong HiddenOf(IFrameSource source, FrameBuffer posed, int i, int frame, string key = null)
            => HiddenOf(source, posed, i, frame, _renderer.Meshes, _renderer.PiecesOf(key ?? _keys[i]));

        // (round 11: each man's accessory events, gathered once a list of events: the pieces read only their man's, not every event of the fight, 500 men
        // by 700 events by their pieces a frame)
        private List<DressEvent>[] _accessories = System.Array.Empty<List<DressEvent>>();
        private List<DressEvent> _indexed;
        private int _indexedCount = -1;

        private List<DressEvent> AccessoriesOf(int i)
        {
            if (!ReferenceEquals(_indexed, _events) || _indexedCount != _events.Count)
            {
                _indexed = _events;
                _indexedCount = _events.Count;
                foreach (List<DressEvent> list in _accessories) list?.Clear();
                for (int e = 0; e < _events.Count; e++)
                {
                    DressEvent d = _events[e];
                    if (d.Kind != DressEventKind.Accessory || d.Fighter < 0) continue;
                    if (d.Fighter >= _accessories.Length) System.Array.Resize(ref _accessories, d.Fighter + 1);
                    (_accessories[d.Fighter] ??= new List<DressEvent>()).Add(d);
                }
            }
            return i < _accessories.Length ? _accessories[i] : null;
        }

        /// <summary>Every man bareheaded (the live tuner's knob: what is under his headgear).</summary>
        public static bool AllOff;

        /// <summary>Whether his helmet has been knocked off by <paramref name="frame"/>.</summary>
        private bool HelmetOff(int i, int frame)
        {
            if (AllOff) return true;
            List<DressEvent> his = AccessoriesOf(i);
            for (int e = 0; his != null && e < his.Count; e++) if (his[e].Helmet && his[e].Frame <= frame) return true;
            return false;
        }

        private ulong HiddenOf(IFrameSource source, FrameBuffer posed, int i, int frame, HelmetMeshes meshes, int[] pieces)
        {
            ulong mask = 0;
            for (int k = 0; k < pieces.Length; k++)
            {
                string group = meshes.File.Pieces[pieces[k]].Group;
                bool hide = AllOff && (group == "headgear" || group == "prop:kasa");
                if (group.StartsWith("hilt:", System.StringComparison.Ordinal))
                {
                    byte flags = posed.Flags[i];
                    if (FrameFlags.HasMain(flags) && posed.MainKind[i] < source.Weapons.Count)
                        hide = string.CompareOrdinal(source.Weapons[posed.MainKind[i]].Kind, 0, group, 5, group.Length - 5) == 0 && source.Weapons[posed.MainKind[i]].Kind.Length == group.Length - 5;
                }
                else
                {
                    List<DressEvent> his = AccessoriesOf(i);
                    for (int e = 0; his != null && e < his.Count && !hide; e++)
                    {
                        DressEvent d = his[e];
                        if (d.Frame > frame) continue;
                        if (d.Helmet) hide = group == "headgear";
                        else hide = group.Length == 5 + d.Item.Length && group.StartsWith("prop:", System.StringComparison.Ordinal) && string.CompareOrdinal(group, 5, d.Item, 0, d.Item.Length) == 0;
                    }
                }
                if (hide) mask |= 1UL << meshes.GroupOf(pieces[k]);
            }
            return mask;
        }
    }
}
