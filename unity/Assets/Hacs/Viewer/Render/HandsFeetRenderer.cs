using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws the hands and feet of the men drawn in full as the page does (slice G4-W3): the hand form in what it wears (the gauntlet, the tekko, a glove)
    /// in the posture its holding gives it (<see cref="HandView"/>), and the foot in its boot, sabaton or kogake, each a mesh built by
    /// <see cref="HandForm"/> and <see cref="Footwear"/> from the man's dress (<see cref="HandsFeetDress"/>) and fitted to his own loft (the wrist's and the
    /// ankle's ends). A mesh is one piece with a colour and a finish a vertex (the weapons' <c>Hacs/Props</c>), placed on the forearm's or the foot's
    /// bone frame with its origin at the hand or foot point (render.js :2784, :2790), as the page's attachments are, and as SimDrawn lays it as the bodies are.
    /// A man it has no dress for (no outfit in the record, a boxer's gloved fists) keeps G1's ball or foot.
    /// </summary>
    public sealed partial class HandsFeetRenderer : IDisposable
    {
        /// <summary>wardrobe.js HAND_CACHE: the postures (and turns, and blends) kept before the oldest goes, the steps of a blend, the steps of a turn.</summary>
        public const int CacheMost = 240, BlendSteps = 3, TurnSteps = 16;
        private static readonly int ColourId = Shader.PropertyToID("_Color");

        private sealed class Hand
        {
            public char Side;
            public HandForm.WristFitResult Fit;
            public readonly HandView.HandState State = new HandView.HandState();
            public Mesh Mesh;
            public int Version = -1, Step = -1, TurnStep = -1;
            public string Cover;
            /// <summary>Its meshes' name (made once, not with each mesh).</summary>
            public string MeshName;
            /// <summary>Which dress and fit this hand is made in (equal for hands made alike, so they share meshes).</summary>
            public int Dress;
        }

        /// <summary>A hand mesh's cache key as numbers and the posture names (what wardrobe.js's string key holds, with no string made to look one up).</summary>
        private readonly struct MeshKey : IEquatable<MeshKey>
        {
            public readonly int Dress, Step, Turn;
            public readonly string NameA, NameB;
            public readonly long RadA, SlantA, RadB, SlantB;

            public MeshKey(int dress, bool blended, in HandForm.Hold from, in HandForm.Hold to, int step, int turn)
            {
                Dress = dress; Turn = turn;
                NameA = from.Name; RadA = Q(from.Radius, 500); SlantA = Q(from.Slant, 10);
                if (blended) { Step = step; NameB = to.Name; RadB = Q(to.Radius, 500); SlantB = Q(to.Slant, 10); }
                else { Step = -1; NameB = null; RadB = 0; SlantB = 0; }
            }

            private static long Q(double x, double per) => (long)HandForm.Round((double.IsNaN(x) ? 0 : x) * per);
            public bool Equals(MeshKey o) => Dress == o.Dress && Step == o.Step && Turn == o.Turn && RadA == o.RadA && SlantA == o.SlantA && RadB == o.RadB && SlantB == o.SlantB
                && string.Equals(NameA, o.NameA) && string.Equals(NameB, o.NameB);
            public override bool Equals(object o) => o is MeshKey k && Equals(k);
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Dress * 31 + Step;
                    h = h * 31 + Turn;
                    h = h * 31 + (NameA?.GetHashCode() ?? 0);
                    h = h * 31 + (NameB?.GetHashCode() ?? 0);
                    h = h * 31 + (int)(RadA ^ (RadA >> 32)) + 17 * (int)SlantA;
                    return h * 31 + (int)(RadB ^ (RadB >> 32)) + 17 * (int)SlantB;
                }
            }
        }

        /// <summary>A hand mesh being made on a worker thread: the parts of the posture, gathered as the mesh's arrays; the main thread makes the Mesh of them.</summary>
        private sealed class Job
        {
            public HandsFeetRenderer Owner;
            public MeshKey Key;
            public int Generation;
            public HandForm.Pose Pose;
            public char Side;
            public HandForm.WristFitResult Fit;
            public HandsFeetDress Dress;
            public int Turn;
            public string Name;
            public Accumulator Made;
            public Exception Error;
        }

        private sealed class Man
        {
            public HandsFeetDress Dress;
            public bool Hands, Feet;
            public readonly Hand[] Hands2 = new Hand[2];
            public readonly Mesh[] Shoes = new Mesh[2];
            public readonly Footwear.Fit?[] AnkleFits = new Footwear.Fit?[2];
            /// <summary>The skin parts' colour (a per-man block for the Lambert material).</summary>
            public readonly MaterialPropertyBlock SkinBlock = new MaterialPropertyBlock();
            public float HandScale, FootScale;
            /// <summary>(w4l) A crowd man: his feet only, on the unmeasured ankle (ANKLE_FIT), drawn while he is near (his far body keeps G1's foot).</summary>
            public bool Crowd;
            /// <summary>(w4s) A crowd man's shoes drawn by shape (null: his own meshes), his palette's row in the crowd's, and his skin's colour (linear).</summary>
            public readonly ShoeShape[] Shaped = new ShoeShape[2];
            public int PaletteSlot = -1;
            public Vector4 Skin;
        }

        private readonly Material _material, _lambert;
        private readonly bool _shadows;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Dictionary<MeshKey, Mesh> _meshes = new Dictionary<MeshKey, Mesh>();
        private readonly Queue<MeshKey> _order = new Queue<MeshKey>();
        // (those a hand has turned to since they were last at the front of the line: they go to its back once)
        private readonly HashSet<MeshKey> _used = new HashSet<MeshKey>();
        private const double CrowdSlants = 4;
        // the shoes (a few a fight, never let go while the fight is on)
        private readonly Dictionary<string, Mesh> _shoes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, int> _dresses = new Dictionary<string, int>();
        // hand meshes being made on worker threads, and those made, waiting for their Mesh
        private readonly HashSet<MeshKey> _pending = new HashSet<MeshKey>();
        // (the jobs done, kept for the next: taken and given back on the main thread)
        private readonly Stack<Job> _jobs = new Stack<Job>();
        private readonly System.Collections.Concurrent.ConcurrentQueue<Job> _made = new System.Collections.Concurrent.ConcurrentQueue<Job>();
        private int _generation;
        private const int MostPending = 8, MostMade = 2;
        private static readonly Unity.Profiling.ProfilerMarker MarkCollect = new Unity.Profiling.ProfilerMarker("HandsFeet.Collect");
        private readonly Dictionary<string, HandForm.Pose> _poses = new Dictionary<string, HandForm.Pose>();
        private Man[] _men = Array.Empty<Man>();
        private int _ownHands;
        private BodyRenderer _bodies;
        private Color _skinTint = Color.white;

        /// <summary>The men's hands and bare feet tinted over their own skin colour (a showcase place's sun on them, with the bodies' own; white: as the record has them).</summary>
        public Color SkinTint
        {
            get => _skinTint;
            set
            {
                if (_skinTint == value) return;
                _skinTint = value;
                foreach (Man man in _men) if (man != null) { man.Skin = SkinOf(man.Dress.SkinHex); man.SkinBlock.SetVector(ColourId, man.Skin); }
            }
        }

        private Vector4 SkinOf(int hex) => LookColor.ToLinear(new Vector4(((hex >> 16) & 255) / 255f * _skinTint.r, ((hex >> 8) & 255) / 255f * _skinTint.g, (hex & 255) / 255f * _skinTint.b, 1f));
        private bool _draws;

        /// <summary>Meshes drawn in the last frame, and the meshes (postures, turns, blends and shoes) built and kept.</summary>
        public int Instances { get; private set; }
        /// <summary>(w4s) The draw calls of the last frame (two a hand or foot drawn alone: its skin and the rest; two a shoe shape's batch).</summary>
        public int Calls { get; private set; }
        public int Cached => _meshes.Count + _shoes.Count;
        /// <summary>Meshes built since the renderer was made (a hold seen for the first time builds one).</summary>
        public int Built { get; private set; }
        /// <summary>
        /// Make a hand's new posture, turn or blend on a worker thread (a hand mesh takes about 3 ms of HandForm) while the hand keeps the mesh it has for the
        /// frames that takes, rather than on the frame that asks for it. Off (the default, and what the captures and the tests use): each is made at once,
        /// so a frame shows exactly what the page's does. A hand with no mesh yet is always made at once.
        /// </summary>
        public bool Background;
        /// <summary>Hand meshes being made now, and frames a hand asked for a mesh that was not yet made and drew its last.</summary>
        public int Pending => _pending.Count;
        public int Late { get; private set; }

        public HandsFeetRenderer(Material propMaterial, Material lambertMaterial, bool castShadows = true)
        {
            long lap = LoadLap.Now;
            _material = propMaterial;
            _lambert = lambertMaterial;
            _shadows = castShadows;
            _block.SetVector(ColourId, new Vector4(1, 1, 1, 1));
            HandSkin.Of();
            LoadLap.Add("prepare: hands and feet renderer", lap);
        }

        /// <summary>Whether this renderer draws fighter <paramref name="i"/>'s hands (and feet): G1's ball and foot are left out then.</summary>
        public bool DrawsHands(int i) => i < _men.Length && _men[i] != null && (_men[i].Hands || CloseHands(i));
        /// <summary>How much of a crowd man's close hands is drawn (0: his fists alone).</summary>
        public float HandShare(int i) => i < _men.Length && _men[i] != null && CloseHands(i) ? _bodies.CloseShareOf(i) : 0f;
        /// <summary>Whether <paramref name="i"/> wears boxing gloves, and their colour.</summary>
        public bool Gloved(int i, out Color32 colour)
        {
            HandsFeetDress d = i < _men.Length ? _men[i]?.Dress : null;
            colour = d != null && d.GloveHex >= 0 ? Colour(d.GloveHex, 1f) : default;
            return d != null && d.HandKind == "gloved";
        }
        /// <summary>The colour of a crowd man's fist, which is a ball: his gauntlet's steel or his glove, else his skin.</summary>
        public Color32 FistOf(int i, Color32 skin)
        {
            HandsFeetDress d = i < _men.Length ? _men[i]?.Dress : null;
            if (d == null) return skin;
            // (steel in the shade of a hand, not the plate's bright paint)
            if (d.Cover == "steel" || d.Cover == "hourglass" || d.Cover == "gothic" || d.Cover == "mitten" || d.Cover == "mailMitten") return Colour(d.SteelHex, 0.6f);
            return d.Cover == "kid" && d.GloveHex >= 0 ? Colour(d.GloveHex, 1f) : skin;
        }
        private static Color32 Colour(int hex, float share) => new Color32((byte)((hex >> 16 & 255) * share), (byte)((hex >> 8 & 255) * share), (byte)((hex & 255) * share), 255);
        public bool DrawsFeet(int i) => (_bodies != null && _bodies.KitFeet(i)) || i < _men.Length && _men[i] != null && _men[i].Feet && !(_men[i].Crowd && _bodies != null && _bodies.Far(i));
        /// <summary>(w4l) Whether crowd men near the camera wear their footwear (`-hacsCrowdFeet 0`: G1's foot, for measuring its cost).</summary>
        public static bool CrowdFeetOn = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdFeet") is int at && at >= 0 && at + 1 < global::Hacs.Prefs.EditorArgs.Get().Length
            ? global::Hacs.Prefs.EditorArgs.Get()[at + 1] != "0" : true;
        /// <summary>(w4l) The crowd men whose feet are dressed (drawn while near).</summary>
        public int CrowdFeet { get; private set; }
        /// <summary>(w4m) The distinct crowd shoe meshes made at the load.</summary>
        public int CrowdShoes { get; private set; }
        public HandsFeetDress DressOf(int i) => i < _men.Length ? _men[i]?.Dress : null;
        /// <summary>The meshes kept (for tests).</summary>
        public IEnumerable<Mesh> Meshes() { foreach (Mesh m in _meshes.Values) yield return m; foreach (Mesh m in _shoes.Values) yield return m; }
        /// <summary>The hand's shown posture (for tests): fighter <paramref name="i"/>, left (0) or right (1).</summary>
        public HandView.HandState HandStateOf(int i, int side) => _men[i].Hands2[side].State;
        /// <summary>The mesh the hand shows now (for tests).</summary>
        public Mesh HandMeshOf(int i, int side) => _men[i].Hands2[side].Mesh;

        /// <summary>Resolve the dress of the men <paramref name="bodies"/> draws in full and fit their wrists and ankles to their skins (once a fight).</summary>
        public void Build(IFrameSource source, BodyRenderer bodies) => LoadSteps.Drain(BuildSteps(source, bodies));

        /// <summary>The same in steps (LoadSteps): the men, then the crowd's shoes.</summary>
        public System.Collections.IEnumerator BuildSteps(IFrameSource source, BodyRenderer bodies)
        {
            long lap = LoadLap.Now;
            yield return MenSteps(source, bodies);
            LoadLap.Add("hands and feet", lap);
            yield return "hands and feet";
            lap = LoadLap.Now;
            yield return ShoeSteps();
            LoadLap.Add("hands and feet", lap);
        }

        private System.Collections.IEnumerator MenSteps(IFrameSource source, BodyRenderer bodies)
        {
            Release();
            _bodies = bodies;
            _closeWrists.Clear();
            _ownHands = 0;
            CrowdFeet = 0;
            CrowdShoes = 0;
            _men = new Man[source.FighterCount];
            _draws = false;
            HandMaps.Set();
            BaseRig[] rigs = BaseRig.Shared();
            long since = LoadLap.Now;
            for (int i = 0; i < _men.Length; i++)
            {
                if (LoadLap.MsSince(since) > 20) { yield return "hands and feet: some of the men's"; since = LoadLap.Now; }
                FighterInfo info = source.Fighter(i);
                LoftMesh skin = bodies.LoftOf(i);
                // render.js :2774: the hand and the foot meet the body AS BUILT (`built`: the armour's fitted mesh, its regions, its bones and weights), not the bare skin
                FitFinal armour = bodies.ArmourOf(i)?.Paint.Final;
                // (w4l) a crowd man has no skin of his own (his template's is instanced) nor a fighter's base record (his is CrowdBase): his feet are
                // dressed all the same, on the unmeasured ankle
                bool crowdMan = skin == null && bodies.CrowdMan(i) && CrowdFeetOn;
                if (info.Dress == null || info.Body == null || (info.Body.Base == null && !crowdMan) || (skin == null && !crowdMan) || rigs == null) continue;
                HandsFeetDress dress = HandsFeetDress.Resolve(info.Dress, info.Body, HexOf(MachineLook.SkinOf(info)), HexOf(info.CornerColour));
                if (dress == null) continue;
                var man = new Man { Dress = dress, Hands = dress.DrawsHands, Feet = true, HandScale = (float)dress.HandScale, FootScale = (float)dress.FootScale };
                BodyRecord body = info.Body;
                man.Skin = SkinOf(dress.SkinHex);
                man.SkinBlock.SetVector(ColourId, man.Skin);
                // (his hands' and feet's cords and bones, as his forearm shows its own; none said: an ordinary man's)
                if (bodies.ArmourOf(i)?.Paint.Skin is SkinBuild build) man.SkinBlock.SetVector(HandMaps.BuildId, HandMaps.Build(build));
                if (!crowdMan && man.Hands) _ownHands++;
                if (crowdMan)
                {
                    CrowdFeet++;
                    man.Hands = false;
                    man.Crowd = true;
                    _men[i] = man;
                    _draws = true;
                    continue;
                }
                D3[] bind = BaseBody.BindJointsOf(rigs[body.Has(BodyRecord.Female) ? 1 : 0], Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
                string kitHands = man.Hands ? bodies.KitHands(i) : null;
                if (kitHands != null) dress.Cover = kitHands;
                Gauntlets(dress, kitHands, bodies, i);
                for (int s = 0; s < 2; s++)
                {
                    char side = s == 0 ? 'l' : 'r';
                    int armBone = s == 0 ? Rig.LForearm : Rig.RForearm;
                    int footBone = s == 0 ? Rig.LFoot : Rig.RFoot;
                    var hand = new Hand { Side = side, Cover = dress.Cover };
                    if (man.Hands)
                    {
                        BoneFrame armFrame = skin.BindFrames[armBone];
                        D3 handAt = bind[s == 0 ? P.LHand : P.RHand];
                        float[] built = armour != null ? armour.Positions : skin.Positions;
                        int[] skinIndex = armour != null ? armour.SkinIndex : skin.SkinIndex;
                        float[] skinWeight = armour != null ? armour.SkinWeight : skin.SkinWeight;
                        string[] regions = armour?.Regions;
                        Func<int, bool> onArm = v => OnBone(skinIndex, skinWeight, v, armBone);
                        HandForm.WristFitResult wrist = HandForm.WristFit(built, in armFrame, handAt, body.Base.WristToFist, body.HeightM / 1.8, onArm, v => regions == null || regions[v] == "skin");
                        hand.Fit = wrist?.Coarse(dress.Heel);
                        // (a kit's sleeve hides the loft's, and what is left of the forearm to measure is bare)
                        if (kitHands != null) hand.Fit = kitHands == "tekko" ? HandForm.WristFitResult.UnderKote(dress.Heel) : HandForm.WristFitResult.OverVambrace(dress.Heel);
                        else if (hand.Fit != null && bodies.KitSleeves(i)) hand.Fit.Sleeved = true;
                    }
                    hand.Dress = DressId(dress, side, hand);
                    man.Hands2[s] = hand;
                    // the foot meets the shank's end as the loft was built (footwear.js ankleFit), each figure to 2 mm (wardrobe.js :501)
                    BoneFrame footFrame = skin.BindFrames[footBone];
                    Func<string, Footwear.Fit?> measure = which => Footwear.AnkleFit(armour != null ? armour.Positions : skin.Positions, v => armour?.Regions != null && armour.Regions[v] == "boot", in footFrame, side, which, body.HeightM / 1.8);
                    Footwear.Fit? fit = Footwear.FootFit(dress.FeetKind, measure);
                    man.AnkleFits[s] = fit;
                }
                _men[i] = man;
                _draws = true;
            }
        }

        internal static bool OnBone(int[] index, float[] weight, int v, int bone)
        {
            float rides = 0;
            for (int s = v * 4; s < v * 4 + 4; s++) if (index[s] == bone) rides += weight[s];
            return rides >= 0.5;
        }

        /// <summary>What a hand's meshes hang on besides its posture: men of one share them.</summary>
        private int DressId(HandsFeetDress dress, char side, Hand hand)
        {
            string key = dress.Cover + "|" + side + "|" + dress.Heel.ToString("R") + "|" + dress.Face.ToString("R") + "|" + dress.Girth.ToString("R") + "|" + dress.GloveHex + "|" + dress.SteelHex + "|" + dress.EdgeHex + "|" + dress.SkinHex
                        + "|" + (hand.Fit == null ? "nofit" : hand.Fit.FarA + "," + hand.Fit.FarB + "," + hand.Fit.FarX + "," + hand.Fit.FarZ + "," + hand.Fit.NearA + "," + hand.Fit.NearB + "," + hand.Fit.NearX + "," + hand.Fit.NearZ + "," + hand.Fit.Sleeved + "," + hand.Fit.OuterA + "," + hand.Fit.OuterB);
            if (!_dresses.TryGetValue(key, out int id)) _dresses[key] = id = _dresses.Count;
            return id;
        }

        // (each outfit's two wrists, met once: its men's hands are one build, so that they share their meshes)
        private readonly Dictionary<int, HandForm.WristFitResult[]> _closeWrists = new Dictionary<int, HandForm.WristFitResult[]>();

        /// <summary>
        /// The knights' gauntlets of their kits' own bright steel, whatever the outfit's is; but where the harness is in its wearer's finish and that is a dark or a coloured one (blackened, blued,
        /// russet), of that; and with its borders.
        /// </summary>
        private static void Gauntlets(HandsFeetDress dress, string kitHands, BodyRenderer bodies, int i)
        {
            if (kitHands != "gothic" && kitHands != "hourglass") return;
            dress.EdgeHex = bodies.KitEdge(i);
            int own = dress.SteelHex;
            if (dress.EdgeHex < 0 || Mathf.Max(own >> 16 & 255, Mathf.Max(own >> 8 & 255, own & 255)) >= 0x78) dress.SteelHex = 0xb7bcc4;
        }

        /// <summary>A crowd man's hands, made when he is first close (<see cref="CloseMen"/>): a lead's, met to his outfit's close body; none where it has none.</summary>
        private void FitClose(Man man, int i, BodyRenderer bodies)
        {
            if (!bodies.CloseBody(i, out BodyRecord body, out HandForm.WristFitResult[] measured, out int outfit)) return;
            HandsFeetDress dress = man.Dress;
            string kitHands = bodies.KitHandsOf(i);
            if (kitHands != null) dress.Cover = kitHands;
            Gauntlets(dress, kitHands, bodies, i);
            // (the outfit's body at rest: his own bones are stretched from it)
            dress.Girth = 1;
            dress.Heel = HandForm.Round(body.Base.WristToFist / (body.HeightM / HandForm.HandStature) * 500) / 500;
            if (!_closeWrists.TryGetValue(outfit, out HandForm.WristFitResult[] wrists))
            {
                _closeWrists[outfit] = wrists = new HandForm.WristFitResult[2];
                for (int s = 0; s < 2; s++)
                {
                    wrists[s] = kitHands == null ? measured[s]?.Coarse(dress.Heel) : kitHands == "tekko" ? HandForm.WristFitResult.UnderKote(dress.Heel) : HandForm.WristFitResult.OverVambrace(dress.Heel);
                    if (kitHands == null && wrists[s] != null && bodies.KitSleeves(i)) wrists[s].Sleeved = true;
                }
            }
            for (int s = 0; s < 2; s++)
            {
                char side = s == 0 ? 'l' : 'r';
                var hand = new Hand { Side = side, Cover = dress.Cover, Fit = wrists[s] };
                hand.Dress = DressId(dress, side, hand);
                man.Hands2[s] = hand;
            }
        }

        /// <summary>Whether crowd man <paramref name="i"/> has his close hands now: he is close, and both are made.</summary>
        private bool CloseHands(int i) => _men[i].Crowd && _men[i].Hands2[0] != null && _bodies != null && _bodies.CloseMan(i) && _men[i].Hands2[0].Mesh != null && _men[i].Hands2[1].Mesh != null;

        private static int HexOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        // ---- a frame

        /// <summary>Draw fighter <paramref name="i"/>'s hands and feet as last posed (<paramref name="frame"/> is the posed buffer, <paramref name="bodies"/> holds his bone frames).</summary>
        public void Add(IFrameSource source, FrameBuffer frame, BodyRenderer bodies, int i)
        {
            if (!_draws || i >= _men.Length || _men[i] == null) return;
            Man man = _men[i];
            BoneFrame[] frames = bodies.FramesOf(i);
            if (frames == null) return;
            if (man.Crowd && man.Hands2[0] == null && man.Dress.DrawsHands && bodies.CloseMan(i)) FitClose(man, i, bodies);
            bool close = man.Crowd && man.Hands2[0] != null && bodies.CloseMan(i);
            // (made on a worker, and shown once both are there: till then his fists, or his kit's hands)
            if (close) close = ReadyHands(source, frame, man, i, frames);
            if (man.Crowd && man.Hands2[0] != null) bodies.KitHandsOff(i, close && bodies.KitHandsOf(i) != null);
            if (man.Hands || close)
                for (int s = 0; s < 2; s++)
                {
                    Hand hand = man.Hands2[s];
                    char side = hand.Side;
                    int armBone = s == 0 ? Rig.LForearm : Rig.RForearm;
                    HandView.Facts facts = FactsOf(source, frame, i, s, frames);
                    HandView.Now now = HandView.HandHold(in facts, side, in frames[armBone], true);
                    hand.State.Update(in now);
                    Mesh mesh = HandMesh(man, hand);
                    if (mesh != null) Place(mesh, bodies.HandFrameOf(i, s, frames), frame.Particle(i, s == 0 ? P.LHand : P.RHand), man.HandScale, man.SkinBlock, close ? bodies.CloseShareOf(i) : 1f);
                }
            if (man.Feet && !bodies.KitFeet(i) && !(man.Crowd && bodies.Far(i)))
                for (int s = 0; s < 2; s++)
                {
                    int footBone = s == 0 ? Rig.LFoot : Rig.RFoot;
                    if (man.Shaped[s] != null && ShoesByShape)
                    {
                        QueueShoe(man.Shaped[s], man, Matrix(in frames[footBone], frame.Particle(i, s == 0 ? P.LFoot : P.RFoot), man.FootScale));
                        continue;
                    }
                    Mesh mesh = man.Shoes[s];
                    if (mesh == null) mesh = man.Shoes[s] = ShoeMesh(man, s);
                    if (mesh != null) Place(mesh, in frames[footBone], frame.Particle(i, s == 0 ? P.LFoot : P.RFoot), man.FootScale, man.SkinBlock);
                }
        }

        /// <summary>A crowd man's two hand meshes for this frame, asked of the workers where they are not made; false while either has none at all.</summary>
        private bool ReadyHands(IFrameSource source, FrameBuffer frame, Man man, int i, BoneFrame[] frames)
        {
            bool ready = true;
            for (int s = 0; s < 2; s++)
            {
                Hand hand = man.Hands2[s];
                if (hand.Mesh != null) continue;
                HandView.Now now = HandView.HandHold(FactsOf(source, frame, i, s, frames), hand.Side, in frames[s == 0 ? Rig.LForearm : Rig.RForearm], true);
                hand.State.Update(in now);
                ready &= HandMesh(man, hand) != null;
            }
            return ready;
        }

        private static Matrix4x4 Matrix(in BoneFrame frame, Vector3 at, float scale)
        {
            Matrix4x4 m = SimDrawn.Turn(frame.X, frame.Y, frame.Z, scale);
            m.SetColumn(3, new Vector4(at.x, at.y, at.z, 1));
            return m;
        }

        private void Place(Mesh mesh, in BoneFrame frame, Vector3 at, float scale, MaterialPropertyBlock skin, float share = 1f)
        {
            Matrix4x4 m = Matrix(in frame, at, scale);
            if (share < 1f) { PlaceFading(mesh, m, skin, share); return; }
            Instances++;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            ShadowCastingMode shadows = _shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            // (submesh 0 is the skin, lit as the body is (Lambert, the man's colour); submesh 1 the rest, as the props are)
            if (!DrawParts.Bodies) return;
            DrawTap.Sink?.Rigid(mesh, 0, m, "handsfeet");
            if (_lambert != null) { Graphics.DrawMesh(mesh, m, _lambert, 0, null, 0, skin, shadows, true); Calls++; }
            Graphics.DrawMesh(mesh, m, _material, 0, null, 1, _block, shadows, true);
            Calls++;
        }

        private Material _materialFade, _lambertFade;
        private readonly MaterialPropertyBlock _fadeSkin = new MaterialPropertyBlock(), _fadeRest = new MaterialPropertyBlock();

        /// <summary>A close man's hand while he fades in or out: his fist has the pixels it leaves (FigureRenderer).</summary>
        private void PlaceFading(Mesh mesh, in Matrix4x4 m, MaterialPropertyBlock skin, float share)
        {
            Instances++;
            if (!DrawParts.Bodies || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _materialFade = _materialFade != null ? _materialFade : BodyRenderer.FadeOf(_material);
            Vector4 colour = skin.GetVector(ColourId);
            colour.w = share;
            _fadeSkin.SetVector(ColourId, colour);
            _fadeSkin.SetVector(HandMaps.BuildId, skin.GetVector(HandMaps.BuildId));
            _fadeRest.SetVector(ColourId, new Vector4(1, 1, 1, share));
            if (_lambert != null)
            {
                _lambertFade = _lambertFade != null ? _lambertFade : BodyRenderer.FadeOf(_lambert);
                Graphics.DrawMesh(mesh, m, _lambertFade, 0, null, 0, _fadeSkin, ShadowCastingMode.Off, true);
            }
            Graphics.DrawMesh(mesh, m, _materialFade, 0, null, 1, _fadeRest, ShadowCastingMode.Off, true);
            Calls += 2;
        }

        public void Begin()
        {
            Instances = 0;
            Calls = 0;
            if (!_made.IsEmpty) using (MarkCollect.Auto()) Collect();
        }

        // ---- what the hand holds (handview.js heldIn, from what the replay records of the man)

        /// <summary>
        /// The facts handHold reads, from the recorded frame: a weapon is held where the frame has one (its line from the tail to the tip, in the JS's axes),
        /// by the hand nearest its grip; a second hand on its line (within 6 cm of it, over 4 cm along it) holds it too; a shield on the left arm, the
        /// reins in the left of a rider. The clinch, the blow being thrown, a broken arm, a swoon, a bow's string and a hand's own size on the weapon
        /// are not in the replay.
        /// </summary>
        private HandView.Facts FactsOf(IFrameSource source, FrameBuffer f, int i, int side, BoneFrame[] frames)
        {
            byte flags = f.Flags[i];
            int state = FrameFlags.State(flags);
            var facts = new HandView.Facts
            {
                Limp = state == FrameFlags.Out,
                Fighting = state == FrameFlags.Up,
                Armed = FrameFlags.HasMain(flags) || FrameFlags.HasOff(flags),
            };
            Vector3 l = f.Particle(i, P.LHand), r = f.Particle(i, P.RHand);
            var left = new D3(l.x, l.y, SimDrawn.Z(l.z));
            var right = new D3(r.x, r.y, SimDrawn.Z(r.z));
            HandView.Weapon main = WeaponOf(f.Main, i, FrameFlags.HasMain(flags), left, right, KindOf(source, f.MainKind, i));
            HandView.Weapon off = WeaponOf(f.Off, i, FrameFlags.HasOff(flags), left, right, KindOf(source, f.OffKind, i));
            facts.Held = HandView.HeldInOf(side == 0 ? 'l' : 'r', in left, in right, in main, in off, FrameFlags.HasShield(flags), FrameFlags.Mounted(flags));
            return facts;
        }

        /// <summary>The weapons as they are drawn, for how thick each is in the hand; null: every handle is a haft's.</summary>
        public WeaponHold Hold;
        private static string KindOf(IFrameSource source, byte[] kinds, int i) => kinds != null && kinds[i] < source.Weapons.Count ? source.Weapons[kinds[i]].Kind : null;

        /// <summary>
        /// A weapon carried, as heldIn reads it: its line (tail to tip, the JS's axes), carried by the hand nearest its tail; held with two hands where the
        /// other is on its line; the handle as thick as it is drawn where each hand lies on it (<see cref="Hold"/>).
        /// </summary>
        private HandView.Weapon WeaponOf(float[] segment, int i, bool held, in D3 left, in D3 right, string kind)
        {
            var w = new HandView.Weapon { Held = held, TwoHanded = true, Radius = HandView.Handle, Main = 'r' };
            if (!held) return w;
            var tail = new D3(segment[i * 6], segment[i * 6 + 1], SimDrawn.Z(segment[i * 6 + 2]));
            var tip = new D3(segment[i * 6 + 3], segment[i * 6 + 4], SimDrawn.Z(segment[i * 6 + 5]));
            D3 along = D3.Sub(tip, tail);
            if (D3.Dot(along, along) < 1e-8) { w.Held = false; return w; }
            w.Dir = D3.Normalize(along);
            D3 toLeft = D3.Sub(left, tail), toRight = D3.Sub(right, tail);
            w.Main = D3.Dot(toLeft, toLeft) < D3.Dot(toRight, toRight) ? 'l' : 'r';
            if (Hold != null && kind != null)
            {
                w.Radius = Hold.RadiusAt(kind, 0);
                w.OtherRadius = Hold.RadiusAt(kind, D3.Dot(D3.Sub(w.Main == 'l' ? right : left, w.Main == 'l' ? left : right), w.Dir));
            }
            return w;
        }

        // ---- the meshes

        private Mesh HandMesh(Man man, Hand hand)
        {
            HandView.HandState st = hand.State;
            int turnStep = (int)(((long)HandForm.Round(st.Turn / (2 * Math.PI) * TurnSteps) % TurnSteps + TurnSteps) % TurnSteps);
            // (a crowd's close man goes from one hold to the next at once, his hands turned half as finely: every step between was a mesh of its own, 300 of them a second in a battle)
            if (man.Crowd) turnStep = (turnStep + 1) / 2 * 2 % TurnSteps;
            double share = st.Blending && st.HasFrom ? st.Share : 1;
            int step = st.HasFrom && st.Blending && !man.Crowd ? (int)HandForm.Round(Math.Min(1, Math.Max(0, share)) * BlendSteps) : BlendSteps;
            if (hand.Mesh != null && hand.Version == st.Version && hand.Step == step && hand.TurnStep == turnStep) return hand.Mesh;
            HandsFeetDress d = man.Dress;
            bool blended = st.HasFrom && st.Blending && !man.Crowd && step < BlendSteps && step > 0;
            HandForm.Hold shown = st.HasFrom && st.Blending && !man.Crowd && step == 0 ? st.From : st.Spec;
            // (his weapon's slant across the palm in quarters of a radian: a tenth, with the turns, made 5000 postures of thirty outfits' hands, ten times what is
            // kept, and over a hundred meshes a second were made, let go and made again)
            if (man.Crowd && !double.IsNaN(shown.Slant)) shown.Slant = HandForm.Round(shown.Slant * CrowdSlants) / CrowdSlants;
            MeshKey key = blended ? new MeshKey(hand.Dress, true, in st.From, in st.Spec, step, turnStep) : new MeshKey(hand.Dress, false, in shown, in shown, 0, turnStep);
            if (!_meshes.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                if (Background && (hand.Mesh != null || man.Crowd))
                {
                    // the hand keeps the mesh it has while a worker makes this one; asked again each frame until it is here
                    Late++;
                    if (!_pending.Contains(key) && _pending.Count < MostPending)
                    {
                        HandForm.Pose made = blended ? HandForm.HandBlend(PoseOf(d, st.From), PoseOf(d, st.Spec), (double)step / BlendSteps) : PoseOf(d, shown);
                        Job job = _jobs.Count > 0 ? _jobs.Pop() : new Job();
                        job.Owner = this; job.Key = key; job.Generation = _generation; job.Pose = made; job.Side = hand.Side; job.Fit = hand.Fit; job.Dress = d; job.Turn = turnStep;
                        job.Name = hand.MeshName ??= hand.Side + " hand " + d.Cover;
                        _pending.Add(key);
                        // (round 26: on the viewer's own few workers, not the pool: the sim's worker keeps its core)
                        ViewerWorkers.Queue(Run, job);
                    }
                    return hand.Mesh;
                }
                HandForm.Pose pose = blended ? HandForm.HandBlend(PoseOf(d, st.From), PoseOf(d, st.Spec), (double)step / BlendSteps) : PoseOf(d, shown);
                HandForm.Parts parts = HandForm.HandParts(pose, hand.Side, hand.Fit, false, d.Girth, d.Cover, (double)turnStep / TurnSteps * 2 * Math.PI);
                Accumulator gathered = AccumulateHand(parts, d);
                HandForm.Recycle(parts); // (round 25: the parts' arrays copied: back to HandForm's pool)
                mesh = gathered.Make(hand.MeshName ??= hand.Side + " hand " + d.Cover);
                Keep(key, mesh);
            }
            _used.Add(key);
            hand.Mesh = mesh;
            hand.Version = st.Version;
            hand.Step = step;
            hand.TurnStep = turnStep;
            return mesh;
        }

        private HandForm.Pose PoseOf(HandsFeetDress d, in HandForm.Hold spec)
        {
            string key = d.Heel.ToString("R") + "|" + d.Face.ToString("R") + "|" + d.Girth.ToString("R") + "|" + HandView.HoldKey(spec);
            if (!_poses.TryGetValue(key, out HandForm.Pose pose)) _poses[key] = pose = HandForm.HandPose(spec, d.Heel, d.Face, d.Girth);
            return pose;
        }

        private Mesh ShoeMesh(Man man, int s)
        {
            HandsFeetDress d = man.Dress;
            char side = s == 0 ? 'l' : 'r';
            string key = ShoeKey(man, s, out Footwear.Fit? rounded);
            if (_shoes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            Footwear.Parts parts = Footwear.FootwearParts(d.FeetKind, d.Design, d.Heels, side, d.Ground, rounded, false, d.Palette, string.IsNullOrEmpty(d.Stuff) ? null : d.Stuff);
            mesh = MakeFoot(parts, d, d.FeetKind + " " + side);
            Built++;
            _shoes[key] = mesh;
            return mesh;
        }

        /// <summary>A shoe mesh's key (what it is made of: kind, side, ground, design, heels, the fit to 2 mm, colours) and the rounded fit it is made on.</summary>
        private static string ShoeKey(Man man, int s, out Footwear.Fit? rounded)
        {
            HandsFeetDress d = man.Dress;
            char side = s == 0 ? 'l' : 'r';
            Footwear.Fit? fit = man.AnkleFits[s];
            //
            rounded = fit.HasValue
                ? new Footwear.Fit { V = HandForm.Round(fit.Value.V * 500) / 500, Front = HandForm.Round(fit.Value.Front * 500) / 500, Back = HandForm.Round(fit.Value.Back * 500) / 500, Inner = HandForm.Round(fit.Value.Inner * 500) / 500, Outer = HandForm.Round(fit.Value.Outer * 500) / 500 }
                : (Footwear.Fit?)null;
            string key = "foot|" + d.FeetKind + "|" + side + "|" + d.Ground.ToString("R") + "|" + d.Design.Point + "," + d.Design.Lames + "," + d.Design.Rivets + "," + d.Design.Laced + "," + d.Design.Socks
                + "|" + (d.Heels == null ? "-" : d.Heels.Point + "," + d.Heels.Platform + "," + d.Heels.Pitch + "," + d.Heels.Straps + "," + d.Heels.Round + "," + d.Heels.Block)
                + "|" + (rounded.HasValue ? rounded.Value.V + "," + rounded.Value.Front + "," + rounded.Value.Back + "," + rounded.Value.Inner + "," + rounded.Value.Outer : "nofit")
                + "|" + d.Palette.Upper + "," + d.Palette.Accent + "," + d.Palette.Skin + "," + d.Palette.Gold + "," + d.Palette.Trim + "|" + d.Stuff + "|" + d.SteelHex;
            return key;
        }

        /// <summary>
        /// (w4m) The crowd's shoes made at the load, not at the first frame that shows them (that frame took 216 ms on custom250). (w4n) Built once a
        /// shape: a shoe's geometry hangs on its kind, side, ground, design, heels, fit and stuff, its vertex colours on the man's palette (upper,
        /// accent, skin, gold, trim), and footwear.js's colours are affine in each palette colour (a named colour, shaded towards black or white,
        /// varied by a factor). So each shape is built with the palette all black and once with each of its colours white (worker threads), each
        /// vertex's colour read as base + weight x colour, and a man's shoe is that shape in his palette: the same colours as his own build, to float
        /// rounding (`-hacsCrowdShoeCheck` builds every shoe in full beside it and logs the largest difference). The leads' stay made as they are drawn.
        /// </summary>
        private System.Collections.IEnumerator ShoeSteps()
        {
            var keys = new List<string>();
            var first = new List<(Man Man, int Side)>();
            var index = new Dictionary<string, int>();
            var wants = new List<(Man Man, int Side, int Shoe)>();
            var shapeIndex = new Dictionary<string, int>();
            var shapes = new List<(HandsFeetDress Dress, int Side, Footwear.Fit? Rounded)>();
            var shapeOf = new List<int>();
            long since = LoadLap.Now;
            foreach (Man man in _men)
            {
                if (man == null || !man.Crowd || !man.Feet) continue;
                if (LoadLap.MsSince(since) > 20) { yield return "crowd shoes: some counted"; since = LoadLap.Now; }
                for (int s = 0; s < 2; s++)
                {
                    string key = ShoeKey(man, s, out Footwear.Fit? rounded);
                    if (!index.TryGetValue(key, out int at))
                    {
                        if (_shoes.TryGetValue(key, out Mesh made) && made != null) { man.Shoes[s] = made; continue; }
                        index[key] = at = keys.Count;
                        keys.Add(key);
                        first.Add((man, s));
                        HandsFeetDress d = man.Dress;
                        string shape = ShapeKey(d, s, rounded);
                        if (!shapeIndex.TryGetValue(shape, out int sh)) { shapeIndex[shape] = sh = shapes.Count; shapes.Add((d, s, rounded)); }
                        shapeOf.Add(sh);
                    }
                    wants.Add((man, s, at));
                }
            }
            if (keys.Count == 0) yield break;
            yield return "crowd shoes: counted";
            long t = LoadLap.Now;
            // (each shape: probe 0 the palette all black, probe 1 + k colour k white; the accent and trim probed only where the man names them)
            const int Probes = 6;
            var probes = new Footwear.Parts[shapes.Count * Probes];
            yield return System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.For(0, probes.Length, j =>
            {
                int sh = j / Probes, k = j % Probes - 1;
                (HandsFeetDress d, int side, Footwear.Fit? rounded) = shapes[sh];
                Footwear.Palette palette = Probe(d.Palette, k);
                if (k >= 0 && !Probed(d.Palette, k)) return;
                probes[j] = Footwear.FootwearParts(d.FeetKind, d.Design, d.Heels, side == 0 ? 'l' : 'r', d.Ground, rounded, false, palette, string.IsNullOrEmpty(d.Stuff) ? null : d.Stuff);
            }));
            LoadLap.Add("hands and feet: crowd shoe shapes (worker threads)", t);
            yield return "crowd shoes: their shapes (workers)";
            t = LoadLap.Now;
            // (each shape's vertex normals, once: the same for every palette)
            var normals = new float[shapes.Count][][];
            yield return System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.For(0, shapes.Count, sh =>
            {
                Footwear.Parts b = probes[sh * Probes];
                normals[sh] = new float[b.List.Count][];
                for (int q = 0; q < b.List.Count; q++) normals[sh][q] = Footwear.ComputeVertexNormals(b.List[q].Positions, b.List[q].Indices);
            }));
            since = LoadLap.Now;
            var meshes = new Mesh[keys.Count];
            double worst = 0;
            for (int k = 0; k < keys.Count; k++)
            {
                (Man man, int side) = first[k];
                HandsFeetDress d = man.Dress;
                int sh = shapeOf[k];
                Footwear.Parts parts = Painted(probes, sh * Probes, d.Palette);
                if (CrowdShoeCheck)
                {
                    Footwear.Parts own = Footwear.FootwearParts(d.FeetKind, d.Design, d.Heels, side == 0 ? 'l' : 'r', d.Ground, shapes[sh].Rounded, false, d.Palette, string.IsNullOrEmpty(d.Stuff) ? null : d.Stuff);
                    worst = Math.Max(worst, Difference(own, parts));
                }
                meshes[k] = MakeFoot(parts, d, d.FeetKind + " " + (side == 0 ? 'l' : 'r'), normals[sh]);
                Built++;
                _shoes[keys[k]] = meshes[k];
                if (LoadLap.MsSince(since) > 20) { yield return "crowd shoes: some painted"; since = LoadLap.Now; }
            }
            foreach ((Man man, int side, int shoe) in wants) man.Shoes[side] = meshes[shoe];
            t = LoadLap.Add("hands and feet: crowd shoes painted and their meshes", t);
            // (w4s: and each shape's mesh and paint, the crowd's palettes: drawn by shape, instanced)
            var shaped = new List<(Man Man, int Side, int Shape)>(wants.Count);
            foreach ((Man man, int side, int shoe) in wants) shaped.Add((man, side, shapeOf[shoe]));
            MakeShoeShapes(probes, Probes, shapes, normals, shaped);
            LoadLap.Add("hands and feet: crowd shoe shapes' meshes and paint", t);
            CrowdShoes = keys.Count;
            CrowdShoeShapes = shapes.Count;
            if (CrowdShoeCheck) Debug.Log("[handsfeet] crowd shoes: " + keys.Count + " painted from " + shapes.Count + " shapes; the largest colour difference from their own builds " + worst.ToString("G3", System.Globalization.CultureInfo.InvariantCulture) + " (0..1)");
        }

        /// <summary>(w4n) `-hacsCrowdShoeCheck`: build each crowd shoe in full too and log how far its painted colours are from those.</summary>
        public static bool CrowdShoeCheck = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdShoeCheck") >= 0;
        /// <summary>(w4n) The distinct crowd shoe shapes built at the load.</summary>
        public int CrowdShoeShapes { get; private set; }

        /// <summary>A shoe's shape: its key without its colours, with whether the man names his own accent and trim (else they follow the upper, a fixed brown).</summary>
        private static string ShapeKey(HandsFeetDress d, int s, Footwear.Fit? rounded)
            => "shape|" + d.FeetKind + "|" + (s == 0 ? 'l' : 'r') + "|" + d.Ground.ToString("R") + "|" + d.Design.Point + "," + d.Design.Lames + "," + d.Design.Rivets + "," + d.Design.Laced + "," + d.Design.Socks
               + "|" + (d.Heels == null ? "-" : d.Heels.Point + "," + d.Heels.Platform + "," + d.Heels.Pitch + "," + d.Heels.Straps + "," + d.Heels.Round + "," + d.Heels.Block)
               + "|" + (rounded.HasValue ? rounded.Value.V + "," + rounded.Value.Front + "," + rounded.Value.Back + "," + rounded.Value.Inner + "," + rounded.Value.Outer : "nofit")
               + "|" + d.Stuff + "|" + (d.Palette.Accent >= 0) + "|" + (d.Palette.Trim >= 0);

        /// <summary>Probe <paramref name="k"/>'s palette: all black (k = -1), or colour k (upper, accent, skin, gold, trim) white; the accent and trim kept unnamed where the man's are.</summary>
        private static Footwear.Palette Probe(Footwear.Palette own, int k)
        {
            var p = new Footwear.Palette { Upper = 0, Accent = own.Accent >= 0 ? 0 : -1, Skin = 0, Gold = 0, Trim = own.Trim >= 0 ? 0 : -1 };
            switch (k)
            {
                case 0: p.Upper = 0xffffff; break;
                case 1: p.Accent = 0xffffff; break;
                case 2: p.Skin = 0xffffff; break;
                case 3: p.Gold = 0xffffff; break;
                case 4: p.Trim = 0xffffff; break;
            }
            return p;
        }

        private static bool Probed(Footwear.Palette own, int k) => k == 1 ? own.Accent >= 0 : k == 4 ? own.Trim >= 0 : true;

        private static double[] Rgb(int hex) => new[] { ((hex >> 16) & 255) / 255.0, ((hex >> 8) & 255) / 255.0, (hex & 255) / 255.0 };

        /// <summary>A shape's parts in <paramref name="palette"/>: each vertex colour the black probe's plus, for each colour, its weight (white's less black's) times it.</summary>
        private static Footwear.Parts Painted(Footwear.Parts[] probes, int at, Footwear.Palette palette)
        {
            Footwear.Parts b = probes[at];
            var colours = new double[5][];
            int[] hexes = { palette.Upper, palette.Accent, palette.Skin, palette.Gold, palette.Trim };
            for (int k = 0; k < 5; k++) colours[k] = probes[at + 1 + k] != null ? Rgb(hexes[k]) : null;
            var parts = new Footwear.Parts { Triangles = b.Triangles, Rise = b.Rise, Finish = b.Finish, SoleStuff = b.SoleStuff };
            for (int q = 0; q < b.List.Count; q++)
            {
                Footwear.Part bp = b.List[q];
                var c = new float[bp.Colors.Length];
                for (int i = 0; i < c.Length; i++)
                {
                    double v = bp.Colors[i];
                    for (int k = 0; k < 5; k++)
                        if (colours[k] != null) v += (probes[at + 1 + k].List[q].Colors[i] - (double)bp.Colors[i]) * colours[k][i % 3];
                    c[i] = (float)v;
                }
                parts.List.Add(new Footwear.Part { Role = bp.Role, Positions = bp.Positions, Indices = bp.Indices, Colors = c });
            }
            return parts;
        }

        /// <summary>The largest colour difference between two builds of a shoe (infinite where their parts differ in shape).</summary>
        private static double Difference(Footwear.Parts a, Footwear.Parts b)
        {
            if (a.List.Count != b.List.Count) return double.PositiveInfinity;
            double most = 0;
            for (int q = 0; q < a.List.Count; q++)
            {
                if (a.List[q].Colors.Length != b.List[q].Colors.Length || a.List[q].Role != b.List[q].Role) return double.PositiveInfinity;
                for (int i = 0; i < a.List[q].Colors.Length; i++) most = Math.Max(most, Math.Abs(a.List[q].Colors[i] - b.List[q].Colors[i]));
            }
            return most;
        }

        private void Keep(MeshKey key, Mesh mesh)
        {
            Built++;
            _meshes[key] = mesh;
            _order.Enqueue(key);
            // (wardrobe.js HAND_CACHE.most: the oldest goes; a hand still showing it has it made again when it is next drawn)
            // (of a crowd only its close men have hands: 500 men's room for them was 300 MB)
            int most = CacheMost + 16 * (_ownHands + (BodyRenderer.CloseOn ? Math.Min(BodyRenderer.CloseMost, _men.Length) : 0));
            for (int tries = 2 * _order.Count; tries > 0 && _meshes.Count > most; tries--)
            {
                MeshKey oldest = _order.Dequeue();
                if (!_meshes.TryGetValue(oldest, out Mesh old)) continue;
                // (a close man's hand has no other mesh to fall back on but his fist: one in a hand now goes to the back of the line)
                if (_used.Remove(oldest) || Held(old)) { _order.Enqueue(oldest); continue; }
                _meshes.Remove(oldest);
                DestroyMesh(old);
            }
        }

        private bool Held(Mesh mesh)
        {
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null || man.Hands2[0] == null || man.Crowd && !_bodies.CloseMan(i)) continue;
                if (ReferenceEquals(man.Hands2[0].Mesh, mesh) || ReferenceEquals(man.Hands2[1].Mesh, mesh)) return true;
            }
            return false;
        }

        /// <summary>(a proof) The hand meshes kept, and what the GPU holds of them (MB).</summary>
        public string HandSummary()
        {
            long bytes = 0;
            foreach (Mesh mesh in _meshes.Values)
                if (mesh != null) bytes += (long)mesh.vertexCount * mesh.GetVertexBufferStride(0) + ((long)mesh.GetIndexCount(0) + mesh.GetIndexCount(1)) * 2;
            return _meshes.Count + " hand meshes kept, " + (bytes / 1048576.0).ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " MB; " + Built + " made";
        }

        /// <summary>The worker's part: the parts of a posture (HandForm.HandParts) as the mesh's arrays. Reads only what the job carries and HandForm's constant tables.</summary>
        private static void Run(object state)
        {
            var job = (Job)state;
            try
            {
                HandsFeetDress d = job.Dress;
                HandForm.Parts parts = HandForm.HandParts(job.Pose, job.Side, job.Fit, false, d.Girth, d.Cover, (double)job.Turn / TurnSteps * 2 * Math.PI);
                job.Made = AccumulateHand(parts, d);
                HandForm.Recycle(parts); // (round 25: the parts' arrays copied: back to HandForm's pool)
            }
            catch (Exception e) { job.Error = e; }
            job.Owner._made.Enqueue(job);
        }

        /// <summary>The meshes the workers finished become Meshes here, on the main thread (once a frame, as it begins).</summary>
        private void Collect()
        {
            // (no more than these a frame: eight at once was a long frame)
            for (int left = MostMade; left > 0 && _made.TryDequeue(out Job job);)
            {
                if (job.Generation != _generation) { Done(job); continue; }
                // (a failed one stays pending, so it is not tried again)
                if (job.Error != null) { UnityEngine.Debug.LogError("[handsfeet] a hand mesh failed: " + job.Error); Done(job); continue; }
                _pending.Remove(job.Key);
                Keep(job.Key, job.Made.Make(job.Name));
                left--;
                job.Made = null;
                Done(job);
            }
        }

        /// <summary>A job back to the pool (main thread), its references let go; an unmade Accumulator back to its own.</summary>
        private void Done(Job job)
        {
            job.Made?.Release();
            job.Owner = null; job.Pose = null; job.Fit = null; job.Dress = null; job.Name = null; job.Made = null; job.Error = null;
            _jobs.Push(job);
        }

        // ---- roles to colours and finishes (wardrobe.js handMaterials, buildFootwear's materials; the maps are not ported)

        private struct Surface { public Color32 Colour; public float Smooth, Metal; public bool Skin; }

        private static Color32 Hex(int hex, byte alpha = 0) => new Color32((byte)((hex >> 16) & 255), (byte)((hex >> 8) & 255), (byte)(hex & 255), alpha);
        private static int Dim(int hex, double k) => (((int)(((hex >> 16) & 255) * k)) << 16) | (((int)(((hex >> 8) & 255) * k)) << 8) | (int)((hex & 255) * k);

        private static double Finish(KeyValuePair<string, double>[] finish, string role, double fallback)
        {
            if (finish != null) for (int i = 0; i < finish.Length; i++) if (finish[i].Key == role) return finish[i].Value;
            return fallback;
        }

        // wardrobe.js HAND_STUFF, WARDROBE.steel
        private const int Leather = 0x6b4a30, Cloth = 0x1b2233, Tactical = 0x18191d, Guard = 0x242528, Lacquer = 0x1d1512;
        private const float SteelMetal = 0.9f, SteelSmooth = 0.74f;

        private static Surface HandSurface(string role, HandsFeetDress d, KeyValuePair<string, double>[] finish)
        {
            float Gloss(string r, double matt = 0) => (float)(1 - (0.95 - 0.85 * Finish(finish, r, matt)));
            switch (role)
            {
                case "glove": return new Surface { Colour = Hex(d.HandKind == "tactical" ? Tactical : d.GloveHex >= 0 ? d.GloveHex : Leather), Smooth = Gloss("glove") };
                case "guard": return new Surface { Colour = Hex(Guard), Smooth = Gloss("guard") };
                case "leather": return new Surface { Colour = Hex(Leather), Smooth = Gloss("leather") };
                case "cloth": return new Surface { Colour = Hex(Cloth), Smooth = Gloss("cloth") };
                case "foil": return new Surface { Colour = Hex(0xc9ccd1), Smooth = 0.7f, Metal = 0.85f };
                case "metal": return new Surface { Colour = Hex(d.SteelHex), Smooth = SteelSmooth, Metal = SteelMetal };
                case "edge": return new Surface { Colour = Hex(d.EdgeHex >= 0 ? d.EdgeHex : d.SteelHex), Smooth = SteelSmooth, Metal = SteelMetal };
                case "mail": return new Surface { Colour = Hex(Dim(d.SteelHex, 0.8)), Smooth = 0.45f, Metal = SteelMetal };
                case "lacquer": return new Surface { Colour = Hex(Lacquer), Smooth = Gloss("lacquer", 0.85), Metal = 0.35f };
                default: return new Surface { Colour = Hex(d.SkinHex), Smooth = 0.38f, Skin = true };
            }
        }

        private static Surface FootSurface(string role, HandsFeetDress d, KeyValuePair<string, double>[] finish)
        {
            float Gloss(string r, double matt = 0) => (float)(1 - (0.95 - 0.85 * Finish(finish, r, matt)));
            switch (role)
            {
                case "skin": return new Surface { Colour = Hex(d.SkinHex), Smooth = 0.38f, Skin = true };
                case "foil": return new Surface { Colour = Hex(d.Palette.Upper), Smooth = 0.7f, Metal = 0.85f };
                case "metal": return new Surface { Colour = Hex(d.SteelHex), Smooth = SteelSmooth, Metal = SteelMetal };
                case "brass": return new Surface { Colour = Hex(d.Palette.Gold), Smooth = SteelSmooth, Metal = SteelMetal };
                case "lacquer": return new Surface { Colour = Hex(0x121214), Smooth = Gloss("lacquer", 0.9), Metal = 0.35f };
                case "overlay": return new Surface { Colour = Hex(0xffffff), Smooth = Gloss("overlay", 0.5), Metal = 0.25f };
                default: return new Surface { Colour = Hex(0xffffff), Smooth = Gloss(role) };
            }
        }

        private static Accumulator AccumulateHand(HandForm.Parts parts, HandsFeetDress d)
        {
            Accumulator acc = Accumulator.Take();
            foreach (HandForm.Part part in parts.List)
            {
                Surface s = HandSurface(part.Role, d, parts.Worn?.Finish);
                acc.Add(part.Positions, part.Normals, null, part.Indices, s, part.Uvs);
            }
            return acc;
        }

        private Mesh MakeFoot(Footwear.Parts parts, HandsFeetDress d, string name, float[][] normals = null)
        {
            Accumulator acc = Accumulator.Take();
            for (int q = 0; q < parts.List.Count; q++)
            {
                Footwear.Part part = parts.List[q];
                Surface s = FootSurface(part.Role, d, parts.Finish);
                // (a part drawn in its own vertex colours: the upper, the sole, the laces; the others in the role's colour)
                bool vertexColours = s.Colour.r == 255 && s.Colour.g == 255 && s.Colour.b == 255;
                acc.Add(part.Positions, normals != null ? normals[q] : Footwear.ComputeVertexNormals(part.Positions, part.Indices), vertexColours ? part.Colors : null, part.Indices, s, null, name.EndsWith(" l") ? 1 : -1);
            }
            return acc.Make(name);
        }

        /// <summary>Parts as one Unity mesh: the JS's points as SimDrawn lays it (BodyMeshes), a colour and a finish a vertex.</summary>
        private sealed class Accumulator
        {
            // (Accumulators used, their lists kept at the size they grew to: taken on a worker or the main thread, given back once made)
            private static readonly System.Collections.Concurrent.ConcurrentBag<Accumulator> Pool = new System.Collections.Concurrent.ConcurrentBag<Accumulator>();
            // (the colours as linear, for Make: main thread only)
            private static readonly List<Color> Linear = new List<Color>();

            public static Accumulator Take() => Pool.TryTake(out Accumulator acc) ? acc : new Accumulator();

            public void Release()
            {
                _points.Clear(); _normals.Clear(); _colours.Clear(); _finish.Clear(); _sheet.Clear(); _triangles.Clear(); _skinTriangles.Clear();
                Pool.Add(this);
            }

            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<Color32> _colours = new List<Color32>();
            private readonly List<Vector2> _finish = new List<Vector2>();
            // (bare skin's place on HandSkin's sheet: x 1 a hand's, 2 a foot's, 0 none; y, z where; w how much of what is drawn there it shows)
            private readonly List<Vector4> _sheet = new List<Vector4>();
            private readonly List<int> _triangles = new List<int>(), _skinTriangles = new List<int>();

            public void Add(float[] positions, float[] normals, float[] colours, int[] indices, Surface s, float[] sheet = null, int foot = 0)
            {
                int first = _points.Count;
                int n = positions.Length / 3;
                float breadth = s.Skin && foot != 0 ? FootBreadth(positions, foot) : 0f;
                for (int v = 0; v < n; v++)
                {
                    _points.Add(new Vector3(positions[v * 3], positions[v * 3 + 1], SimDrawn.Z(positions[v * 3 + 2])));
                    _normals.Add(new Vector3(normals[v * 3], normals[v * 3 + 1], SimDrawn.Z(normals[v * 3 + 2])));
                    _colours.Add(colours != null
                        ? new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(colours[v * 3] * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(colours[v * 3 + 1] * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(colours[v * 3 + 2] * 255f), 0, 255), 0)
                        : s.Colour);
                    _finish.Add(new Vector2(s.Smooth, s.Metal));
                    if (s.Skin && sheet != null) _sheet.Add(new Vector4(1f, sheet[v * 2], sheet[v * 2 + 1] * 0.5f, 1f));
                    else if (breadth > 0f)
                    {
                        HandSkin.FootAt(positions[v * 3 + 1], positions[v * 3 + 2] * foot / breadth, out float across, out float along);
                        _sheet.Add(new Vector4(2f, across, along, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, normals[v * 3]))));
                    }
                    else _sheet.Add(s.Skin ? new Vector4(2f, 0f, 1f, 0f) : Vector4.zero);
                }
                for (int t = 0; t < indices.Length; t += 3)
                {
                    List<int> into = s.Skin ? _skinTriangles : _triangles;
                    into.Add(first + indices[t]);
                    into.Add(first + indices[t + SimDrawn.B]);
                    into.Add(first + indices[t + SimDrawn.C]);
                }
            }

            /// <summary>A bare foot's breadth over the modelled one's; 0 where the skin is not a whole foot's (an ankle over a shoe).</summary>
            private static float FootBreadth(float[] positions, int side)
            {
                float far = 0f, wide = 0f;
                for (int v = 0; v < positions.Length; v += 3) { far = Mathf.Max(far, positions[v + 1]); wide = Mathf.Max(wide, positions[v + 2] * side); }
                return far > 0.17f ? wide / 0.0515f : 0f;
            }

            public Mesh Make(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = _points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                LookColor.ToLinear(_colours, Linear);
                mesh.SetColors(Linear);
                mesh.SetUVs(0, _finish);
                mesh.SetUVs(1, _sheet);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(_skinTriangles, 0);
                mesh.SetTriangles(_triangles, 1);
                mesh.RecalculateBounds();
                // (nothing reads one back in the game: the copy the CPU keeps let go)
                mesh.UploadMeshData(!Application.isEditor);
                Release();
                return mesh;
            }
        }

        // ---- the end

        private static void DestroyMesh(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        private void Release()
        {
            _generation++;
            ReleaseShoeShapes();
            foreach (Mesh mesh in _meshes.Values) DestroyMesh(mesh);
            foreach (Mesh mesh in _shoes.Values) DestroyMesh(mesh);
            _meshes.Clear();
            _shoes.Clear();
            _pending.Clear();
            _dresses.Clear();
            _order.Clear();
            _used.Clear();
            _poses.Clear();
            _men = Array.Empty<Man>();
        }

        public void Dispose() => Release();
    }
}
