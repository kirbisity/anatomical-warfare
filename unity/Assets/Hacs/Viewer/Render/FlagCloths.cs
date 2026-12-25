using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// The standards' cloths as cloth (<see cref="FlagCloth"/>, <see cref="FlagField"/>): each flag a piece of cloth held where its kind is held (along the
    /// staff; the nobori at staff and top bar; the vexillum from its bar), moved by the place's wind (<see cref="ClothWind"/>'s air now), by its
    /// bearer's going and by the swing of its staff, lying over the ground and over men when it has fallen, and the same cloth with its folds when it
    /// is lifted again. <see cref="WeaponRenderer"/> draws the staff without its cloth and names each flag here every frame; the cloth is drawn as a
    /// mesh of its own in the weapons' material, with the painting the rigid one had (<see cref="StandardCloths.Soft"/>). Drawing only.
    /// </summary>
    public sealed class FlagCloths
    {
        /// <summary>Off: every standard drawn rigid, as before.</summary>
        public static bool On = true;
        /// <summary>How wet the cloths in the open are and how frozen (0..1): the weather's to set.</summary>
        public static float Wet, Frost;
        /// <summary>The height of the drawn ground at a place (the showcase's terrain), where there is one: a fallen flag lies on it. None: the arena's level.</summary>
        public static System.Func<Vector3, float> Ground;
        /// <summary>A weighted, fringed hem (kg a metre; unchecked) and the play of a cloth tied on by loops (a share of its length; unchecked).</summary>
        public const float FringedHem = 0.9f, LoopPlay = 0.07f;

        private static readonly int ColourId = Shader.PropertyToID("_Color"), ImageId = Shader.PropertyToID("_MainTex");

        /// <summary>Off: no flag wears a picture (its painted pieces are drawn).</summary>
        public static bool Pictures = true;
        /// <summary>The shader of a cloth that wears a picture (the showcase look's alone).</summary>
        public const string PictureShader = "Hacs/Showcase/FlagCloth";
        private static Shader _pictureShader;
        private static bool _pictureAsked;
        /// <summary>Whether a flag can wear a picture here: the showcase look, and its shader there and sound.</summary>
        public static bool CanPicture
        {
            get
            {
                if (!Pictures || ShaderLookup.Override == null) return false;
                if (!_pictureAsked)
                {
                    _pictureAsked = true;
                    _pictureShader = Shader.Find(PictureShader);
                    if (_pictureShader != null && !_pictureShader.isSupported) _pictureShader = null;
                    if (_pictureShader == null) Debug.LogWarning("[flags] no shader for a flag's picture (" + PictureShader + "): painted pieces instead");
                }
                return _pictureShader != null;
            }
        }
        private Material _pictureMaterial;

        /// <summary>Where the armies' standards' pictures lie under StreamingAssets/Content, one a flag by its name (tables/armyflags.json; a standard without a flag: its kind's), written by Tools~/flags/make_standards.py.</summary>
        public const string StandardPictures = "flags/standards/";
        private static readonly Dictionary<string, Texture2D> Read = new Dictionary<string, Texture2D>();

        /// <summary>The image at <paramref name="name"/> under StreamingAssets/Content, with mipmaps, read once and kept; null where there is none.</summary>
        public static Texture2D PictureAt(string name)
        {
            if (Read.TryGetValue(name, out Texture2D made) && (made != null || !Application.isPlaying)) return made;
            made = null;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Content", name);
                if (System.IO.File.Exists(path))
                {
                    made = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                    if (!made.LoadImage(System.IO.File.ReadAllBytes(path), true)) { Object.DestroyImmediate(made); made = null; Debug.LogWarning("[flags] not an image: " + name); }
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[flags] a picture could not be read: " + name + ": " + e.Message); made = null; }
            Read[name] = made;
            return made;
        }

        /// <summary>One kind of standard with one painting: its staff's mesh, where its cloth is held on it, and (once a flag of it is seen) what its cloth is.</summary>
        public sealed class Kind
        {
            internal WeaponMeshFile.Entry Entry;
            internal string Flag, Stuff;
            internal StandardCloths.Canvas Canvas;
            /// <summary>In the mesh's own space: the cloth's top corner at the staff, the unit way of its top edge from there.</summary>
            internal Vector3 Top, Out;
            internal FlagKind Pure;
            /// <summary>The picture its cloth wears near the eye, or null: painted pieces at every distance.</summary>
            internal Texture Picture;
            internal Mesh Staff;
            internal InstanceBatch Batch;
        }

        private sealed class Drawn
        {
            public Mesh Mesh;
            public FlagSurface Surface;
            public Vector3[] Places, Normals;
            public Color32 Tint;
            public Texture Picture;
            public int Bearer = -1;
            public string Name;
            public bool Hung;
            /// <summary>Its kind's coarse surface is painted in pieces (an army's standard: the crowd's), not under the picture.</summary>
            public bool CoarsePieces;
        }

        private readonly FlagField _field = new FlagField();
        private readonly Dictionary<int, Kind> _kinds = new Dictionary<int, Kind>();
        private readonly Dictionary<FlagSurface, (Color32[] colours, Vector2[] uv)> _paint = new Dictionary<FlagSurface, (Color32[], Vector2[])>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Material _material;
        private readonly bool _shadows;
        private int _stepped = -1;
        private double _fightAt = double.NaN;
        /// <summary>The frame in which a battle's cloths last found the battle standing still (Time.frameCount).</summary>
        public static int StillAt = -10;
        private float _clock;

        /// <summary>A flag that is cloth now, for whoever wants to look at it (KitCheck): where it is held, its size, its bearer (-1: none, it lies or hangs), what it is.</summary>
        public struct Found
        {
            public Vector3 Top, Down, Out;
            public float Width, Height;
            public int Bearer, Level;
            public bool Hung, Picture;
            public string Name;
        }

        private static readonly List<System.WeakReference<FlagCloths>> Live = new List<System.WeakReference<FlagCloths>>();

        /// <summary>Every flag that was cloth in the last frame drawn, the armies' and the places'.</summary>
        public static List<Found> All()
        {
            var found = new List<Found>();
            for (int k = Live.Count - 1; k >= 0; k--)
            {
                if (!Live[k].TryGetTarget(out FlagCloths cloths)) { Live.RemoveAt(k); continue; }
                foreach (FlagField.Flag flag in cloths._field.Flags)
                    if (flag.Drawn is Drawn d && flag.Kind != null && flag.Unseen <= 0)
                        found.Add(new Found
                        {
                            Top = new Vector3(flag.Pose.X, flag.Pose.Y, flag.Pose.Z), Down = new Vector3(flag.Pose.DownX, flag.Pose.DownY, flag.Pose.DownZ), Out = new Vector3(flag.Pose.OutX, flag.Pose.OutY, flag.Pose.OutZ),
                            Width = flag.Kind.Width, Height = flag.Kind.Height, Bearer = d.Bearer, Level = flag.Level, Hung = d.Hung, Picture = d.Picture != null, Name = d.Name ?? "?",
                        });
            }
            return found;
        }

        public FlagCloths(Material material, bool castShadows)
        {
            Live.Add(new System.WeakReference<FlagCloths>(this));
            _material = material;
            _shadows = castShadows;
            _field.Gone = flag =>
            {
                if (!(flag.Drawn is Drawn gone) || gone.Mesh == null) return;
                if (Application.isPlaying) Object.Destroy(gone.Mesh); else Object.DestroyImmediate(gone.Mesh);
            };
        }

        /// <summary>How many flags are cloth now.</summary>
        public int Count => _field.Flags.Count;

        /// <summary>The kind of the standard whose mesh is at <paramref name="mesh"/> (its entry as drawn but unpainted, the army's flag on it or none), or null for one without a cloth.</summary>
        public Kind KindOf(int mesh, WeaponMeshFile.Entry entry, string flag, string stuff)
        {
            if (_kinds.TryGetValue(mesh, out Kind kind)) return kind;
            kind = null;
            if (entry != null && StandardCloths.ClothOf(entry, out StandardCloths.Canvas canvas, out float x))
            {
                float staff = SimDrawn.Z(canvas.Z1), fly = SimDrawn.Z(canvas.Z0);
                kind = new Kind
                {
                    Entry = entry, Flag = flag, Canvas = canvas,
                    // (silk where no table says: the Japanese, the Chinese and the Ottoman flags; linen the others; unchecked)
                    Stuff = stuff ?? (entry.Key == "nobori" || entry.Key == "lingQi" || entry.Key == "sancak" ? "silk" : "linen"),
                    Top = new Vector3(x, canvas.Y1, staff), Out = new Vector3(0, 0, fly > staff ? 1 : -1),
                };
            }
            _kinds[mesh] = kind;
            return kind;
        }

        /// <summary>The staff of a kind without its cloth.</summary>
        public Mesh Staff(Kind kind) => kind.Staff ??= WeaponMeshes.Make(StandardCloths.Bare(kind.Entry));

        public void Begin() => _field.Begin();

        /// <summary>A kind's picture read now (the battle is loading), so that the first sight of its flag reads no file.</summary>
        public void Warm(Kind kind)
        {
            if (kind != null && CanPicture) PictureAt(StandardPictures + (kind.Flag ?? kind.Entry.Key) + ".png");
        }

        /// <summary>How far a carried staff leans downwind in a storm (degrees at <see cref="StormAt"/> m/s and more; by eye, unchecked), growing with the square of the wind's speed.</summary>
        public const float MostLean = 3.5f, StormAt = 17f;

        /// <summary>The pull of the cloth seen in a carried staff: it leans a little downwind about the hand, the more the harder it blows. Drawn only.</summary>
        public static void Lean(ref Matrix4x4 matrix)
        {
            float speed = (float)ClothWind.AirSpeed;
            if (speed < 3f) return;
            Vector3 axis = Vector3.Cross(Vector3.up, new Vector3((float)ClothWind.AirX, 0, SimDrawn.Z((float)ClothWind.AirZ)));
            if (axis.sqrMagnitude < 1e-6f) return;
            Vector3 hand = matrix.GetColumn(3);
            float angle = MostLean * Mathf.Min(1f, speed * speed / (StormAt * StormAt));
            matrix = Matrix4x4.Translate(hand) * Matrix4x4.Rotate(Quaternion.AngleAxis(angle, axis.normalized)) * Matrix4x4.Translate(-hand) * matrix;
        }

        /// <summary>
        /// A standard of this kind stands at <paramref name="matrix"/> this frame (<paramref name="key"/>: what tells its army's from another's; its bearer, or -1
        /// for one that lies): its cloth is the one that was there. False where it has none (it is drawn rigid then).
        /// </summary>
        public bool Put(Kind kind, int key, in Matrix4x4 matrix, Color32 tint, FrameBuffer frame, int bearer, float ground)
        {
            Vector3 top = matrix.MultiplyPoint3x4(kind.Top), down = matrix.MultiplyVector(Vector3.down), away = matrix.MultiplyVector(kind.Out);
            float wide = away.magnitude, high = down.magnitude;
            if (!(wide >= 1e-4f && high >= 1e-4f)) return false;
            away /= wide; down /= high;
            if (kind.Pure == null)
            {
                // (which face of the cloth the mesh's +x is: the painting reads the right way on each)
                float face = Vector3.Dot(Vector3.Cross(away, down), matrix.MultiplyVector(Vector3.right)) >= 0 ? 1 : -1;
                string k = kind.Entry.Key;
                // (a picture, where there is one of this flag and the look draws it: the cloth's bare ground under it near the eye; far off, and as the fallback, the pieces)
                kind.Picture = CanPicture ? PictureAt(StandardPictures + (kind.Flag ?? k) + ".png") : null;
                string near = kind.Picture != null ? "plain" : kind.Flag;
                kind.Pure = new FlagKind
                {
                    Width = kind.Canvas.W * wide, Height = kind.Canvas.H * high,
                    Hold = k == "nobori" ? FlagHold.StaffAndBar : k == "vexillum" ? FlagHold.Bar : FlagHold.Staff,
                    Stuff = FlagStuff.Named(kind.Stuff),
                    Hem = k == "vexillum" ? FringedHem : 0, Slack = k == "nobori" ? LoopPlay : 0,
                    Fine = StandardCloths.Soft(kind.Entry, near, face, FlagField.AcrossAt[0], FlagField.DownAt[0]),
                    Middle = StandardCloths.Soft(kind.Entry, near, face, FlagField.AcrossAt[2], FlagField.DownAt[2]),
                    Coarse = StandardCloths.Soft(kind.Entry, kind.Flag, face, FlagField.AcrossAt[3], FlagField.DownAt[3]),
                };
            }
            if (kind.Pure.Fine == null || kind.Pure.Middle == null || kind.Pure.Coarse == null || kind.Pure.Fine.Count == 0 || kind.Pure.Middle.Count == 0 || kind.Pure.Coarse.Count == 0) return false;
            // (the ground: the drawn terrain's under the cloth's middle, where there is one; a carried flag's no higher than its bearer's feet)
            if (Ground != null)
            {
                float level = Ground(top + 0.5f * (away * kind.Pure.Width + down * kind.Pure.Height));
                if (frame != null && bearer >= 0 && bearer < frame.FighterCount) level = Mathf.Min(level, Mathf.Min(frame.Particle(bearer, P.LFoot).y, frame.Particle(bearer, P.RFoot).y) - 0.04f);
                ground = level;
            }
            var pose = new FlagPose { X = top.x, Y = top.y, Z = top.z, DownX = down.x, DownY = down.y, DownZ = down.z, OutX = away.x, OutY = away.y, OutZ = away.z };
            FlagField.Flag flag = _field.Put(key, kind.Pure, pose, ground);
            Drawn drawn = flag.Drawn as Drawn;
            if (drawn == null) flag.Drawn = drawn = new Drawn();
            drawn.Tint = tint;
            drawn.Bearer = frame != null ? bearer : -1;
            drawn.Picture = kind.Picture;
            drawn.CoarsePieces = true;
            drawn.Name ??= kind.Entry.Key + " '" + (kind.Flag ?? "the side's") + "' (" + kind.Stuff + ")";
            if (frame != null && bearer >= 0 && bearer < frame.FighterCount) Man(flag, frame, bearer);
            return true;
        }

        /// <summary>A flag of the place itself, hung at <paramref name="pose"/> this frame (an ensign, a banner on a wall): no bearer, no ground near.</summary>
        public void Hang(int key, FlagKind kind, in FlagPose pose, Color32 tint, Texture picture = null, string name = null)
        {
            FlagField.Flag flag = _field.Put(key, kind, pose, pose.Y - 1000f);
            Drawn drawn = flag.Drawn as Drawn;
            if (drawn == null) flag.Drawn = drawn = new Drawn();
            drawn.Tint = tint;
            // (a picture: the kind is a plain white cloth, FlagCloths.Plain without pieces, and no other flag shares its surfaces)
            drawn.Picture = picture != null && CanPicture ? picture : null;
            drawn.Hung = true;
            drawn.Name = name ?? "a place's flag";
        }

        /// <summary>A plain flag's kind: a field of one colour, with a cross of another (a bar across at mid height, one down at three eighths of its length: FortKit.Flag's) or none, and any painting on it as convex pieces (x y pairs in the cloth's fractions: x from the staff to the fly, y from the top down; a later piece over an earlier).</summary>
        public static FlagKind Plain(float width, float height, float taper, bool bar, FlagStuff stuff, Color32 field, Color32? cross, IReadOnlyList<(float[] ring, Color32 colour)> pieces = null, float[] torn = null, IReadOnlyList<int> layers = null)
        {
            var kind = new FlagKind { Width = width, Height = height, Taper = taper, Hold = bar ? FlagHold.StaffAndBar : FlagHold.Staff, Stuff = stuff, Slack = bar ? LoopPlay : 0 };
            var all = new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f };
            var across = new[] { 0f, 0.42f, 1f, 0.42f, 1f, 0.58f, 0f, 0.58f };
            var along = new[] { 0.375f, 0f, 0.5f, 0f, 0.5f, 1f, 0.375f, 1f };
            uint ground = field.r | (uint)field.g << 8 | (uint)field.b << 16, paint = cross.HasValue ? cross.Value.r | (uint)cross.Value.g << 8 | (uint)cross.Value.b << 16 : 0;
            // (a torn fly: the cloth's outline in bands from top to bottom, each ending where the tear runs; every piece is cut to them)
            int bands = torn != null && torn.Length >= 2 ? torn.Length - 1 : 1;
            var cut = new List<float>(32);
            void Lay(FlagSurface surface, float[] ring, uint colour, float lift)
            {
                if (bands == 1 && torn == null) { surface.Add(ring, colour, lift); return; }
                for (int b = 0; b < bands; b++)
                {
                    float y0 = b / (float)bands, y1 = (b + 1) / (float)bands, x0 = 1 - Mathf.Clamp01(torn[b]), x1 = 1 - Mathf.Clamp01(torn[b + 1]);
                    cut.Clear();
                    cut.AddRange(ring);
                    // inside: under the band's top, over its bottom, and on the staff's side of the tear's line from (x0, y0) to (x1, y1)
                    Halve(cut, 0, 1, -y0);
                    Halve(cut, 0, -1, y1);
                    Halve(cut, -(y1 - y0), x1 - x0, x0 * (y1 - y0) - y0 * (x1 - x0));
                    if (cut.Count >= 6) surface.Add(cut, colour, lift);
                }
            }
            FlagSurface Cut(int level)
            {
                var surface = new FlagSurface(FlagField.AcrossAt[level], FlagField.DownAt[level]);
                foreach (float side in new[] { 1f, -1f })
                {
                    Lay(surface, all, ground, side * 0.0005f);
                    if (cross.HasValue)
                    {
                        Lay(surface, across, paint, side * 0.003f);
                        Lay(surface, along, paint, side * 0.003f);
                    }
                    for (int p = 0; pieces != null && p < pieces.Count; p++)
                        Lay(surface, pieces[p].ring, pieces[p].colour.r | (uint)pieces[p].colour.g << 8 | (uint)pieces[p].colour.b << 16, side * (0.003f + (layers != null && p < layers.Count ? 0.0006f * Mathf.Clamp(layers[p], 1, 12) : 0.00002f * (p + 1))));
                }
                surface.Seal();
                return surface;
            }
            kind.Fine = Cut(0); kind.Middle = Cut(2); kind.Coarse = Cut(3);
            return kind;
        }

        /// <summary>The convex ring (x y pairs) kept where a x + b y + c is 0 or more.</summary>
        private static void Halve(List<float> ring, float a, float b, float c)
        {
            int n = ring.Count / 2;
            if (n < 3) { ring.Clear(); return; }
            var kept = new List<float>(ring.Count + 4);
            for (int k = 0; k < n; k++)
            {
                int m = (k + 1) % n;
                float px = ring[k * 2], py = ring[k * 2 + 1], qx = ring[m * 2], qy = ring[m * 2 + 1], p = a * px + b * py + c, q = a * qx + b * qy + c;
                if (p >= 0) { kept.Add(px); kept.Add(py); }
                if (p >= 0 != q >= 0) { float t = p / (p - q); kept.Add(px + (qx - px) * t); kept.Add(py + (qy - py) * t); }
            }
            ring.Clear();
            ring.AddRange(kept);
        }

        /// <summary>Every cloth's mesh freed (the place is gone).</summary>
        public void Free()
        {
            _field.Clear();
            if (_pictureMaterial != null) { if (Application.isPlaying) Object.Destroy(_pictureMaterial); else Object.DestroyImmediate(_pictureMaterial); _pictureMaterial = null; }
        }

        /// <summary>A man as the cloth meets him: his head, his trunk, his thighs.</summary>
        private static void Man(FlagField.Flag flag, FrameBuffer f, int i)
        {
            Vector3 head = f.Particle(i, P.Head), neck = f.Particle(i, P.Neck), pelvis = f.Particle(i, P.Pelvis), left = f.Particle(i, P.LKnee), right = f.Particle(i, P.RKnee);
            flag.Body(neck.x, neck.y, neck.z, pelvis.x, pelvis.y, pelvis.z, 0.17f);
            flag.Body(head.x, head.y, head.z, neck.x, neck.y, neck.z, 0.11f);
            flag.Body(pelvis.x, pelvis.y, pelvis.z, left.x, left.y, left.z, 0.09f);
            flag.Body(pelvis.x, pelvis.y, pelvis.z, right.x, right.y, right.z, 0.09f);
        }

        /// <summary>The frame's end: the other men near the nearer flags named, every cloth stepped (once a frame), and all drawn.</summary>
        public void End(FrameBuffer frame, Vector3 eye)
        {
            var flags = _field.Flags;
            // the men beside a flag near the eye (a fallen one lies over them; a far one meets only its bearer)
            if (frame != null)
                for (int n = 0; n < flags.Count; n++)
                {
                    FlagField.Flag flag = flags[n];
                    if (!flag.Seen || flag.Level < 0 || flag.Level > 1) continue;
                    FlagKind kind = flag.Kind;
                    float reach = 0.5f * (kind.Width + kind.Height) + 0.6f;
                    var middle = new Vector3(flag.Pose.X + 0.5f * (flag.Pose.OutX * kind.Width + flag.Pose.DownX * kind.Height), flag.Pose.Y + 0.5f * (flag.Pose.OutY * kind.Width + flag.Pose.DownY * kind.Height),
                        flag.Pose.Z + 0.5f * (flag.Pose.OutZ * kind.Width + flag.Pose.DownZ * kind.Height));
                    int bearer = flag.Drawn is Drawn d ? d.Bearer : -1;
                    for (int i = 0; i < frame.FighterCount && flag.Bodies.Count + 4 <= FlagField.MostBodies; i++)
                        if (i != bearer && (frame.Particle(i, P.Pelvis) - middle).sqrMagnitude < reach * reach) Man(flag, frame, i);
                }
            // (a battle's cloths go by the fight's own time, as its men's clothes do (ClothWind.Time): still while it is paused, slow in slow motion; the place's
            // flags by the frame's, but still in the frames a battle's cloths stood still)
            float seconds = 0;
            if (Time.frameCount != _stepped)
            {
                _stepped = Time.frameCount;
                if (frame != null)
                {
                    double now = ClothWind.Time;
                    seconds = double.IsNaN(_fightAt) || now < _fightAt ? Time.deltaTime : (float)System.Math.Min(0.1, now - _fightAt);
                    _fightAt = now;
                    if (seconds <= 0) StillAt = Time.frameCount;
                }
                else seconds = Time.frameCount - StillAt <= 1 ? 0 : Time.deltaTime;
            }
            _clock += seconds;
            var air = new FlagAir { X = (float)ClothWind.AirX, Y = 0, Z = SimDrawn.Z((float)ClothWind.AirZ), Wet = Mathf.Clamp01(Wet), Frost = Mathf.Clamp01(Frost), Time = _clock };
            _field.Step(seconds, air, eye.x, eye.y, eye.z);
            if (_material != null) for (int n = 0; n < flags.Count; n++) if (flags[n].Seen) Draw(flags[n]);
            // (whoever ends a frame without beginning the next: no flag is named twice)
            _field.Begin();
        }

        private void Draw(FlagField.Flag flag)
        {
            var drawn = (Drawn)flag.Drawn;
            FlagSurface surface = flag.Surface;
            int count = surface.Count;
            bool anew = drawn.Surface != surface;
            bool pictured = drawn.Picture != null && !(drawn.CoarsePieces && surface == flag.Kind.Coarse);
            if (anew)
            {
                if (drawn.Mesh == null) { drawn.Mesh = new Mesh { name = "flag cloth" }; drawn.Mesh.MarkDynamic(); }
                else drawn.Mesh.Clear();
                drawn.Mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                drawn.Surface = surface;
                drawn.Places = new Vector3[count];
                drawn.Normals = new Vector3[count];
            }
            if (anew || flag.Moved)
            {
                float[] places = flag.Places, normals = flag.Normals;
                Vector3[] to = drawn.Places, way = drawn.Normals;
                for (int p = 0, q = 0; p < count; p++, q += 3)
                {
                    to[p] = new Vector3(places[q], places[q + 1], places[q + 2]);
                    way[p] = new Vector3(normals[q], normals[q + 1], normals[q + 2]);
                }
                drawn.Mesh.vertices = to;
                drawn.Mesh.normals = way;
                if (anew)
                {
                    if (!_paint.TryGetValue(surface, out (Color32[] colours, Vector2[] uv) paint))
                    {
                        paint = (new Color32[count], new Vector2[count]);
                        // (cloth: rough, no metal: what StandardCloths paints its pieces with)
                        var cloth = new Vector2(0.05f, 0f);
                        for (int p = 0; p < count; p++)
                        {
                            uint c = surface.Colour[p];
                            paint.colours[p] = new Color32((byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)(c >> 24));
                            // (under a picture: where on the cloth the point is)
                            paint.uv[p] = pictured ? new Vector2(surface.U[p], surface.V[p]) : cloth;
                        }
                        _paint[surface] = paint;
                    }
                    drawn.Mesh.colors32 = paint.colours;
                    drawn.Mesh.uv = paint.uv;
                    drawn.Mesh.triangles = surface.Triangles;
                }
                FlagKind kind = flag.Kind;
                float size = 2 * (kind.Width + kind.Height) + 0.5f;
                drawn.Mesh.bounds = new Bounds(new Vector3(flag.Pose.X, flag.Pose.Y, flag.Pose.Z), new Vector3(size, size, size));
            }
            Color32 tint = drawn.Tint;
            _block.SetVector(ColourId, LookColor.ToLinear(new Vector4(tint.r / 255f, tint.g / 255f, tint.b / 255f, 1f)));
            Material material = _material;
            if (pictured)
            {
                if (_pictureMaterial == null) _pictureMaterial = new Material(_pictureShader) { name = "flag picture", hideFlags = HideFlags.HideAndDontSave };
                material = _pictureMaterial;
                _block.SetTexture(ImageId, drawn.Picture);
            }
            DrawTap.Sink?.Rigid(drawn.Mesh, 0, Matrix4x4.identity, "kit:" + material.name);
            Graphics.DrawMesh(drawn.Mesh, Matrix4x4.identity, material, 0, null, 0, _block, _shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, true);
            if (pictured) _block.Clear();
        }
    }
}
