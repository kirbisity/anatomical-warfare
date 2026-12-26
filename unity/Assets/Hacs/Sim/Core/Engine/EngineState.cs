// What the source keeps in module-level variables, per world (unity/ENGINE-DESIGN.md section 1.3), and its identity memos (1.4).
// A fresh World has these as a fresh JS process has them. src/simsnapshot.js does not write them (it writes `world`); a parity
// probe does, beside the world, in the one row table `{ world, engine, memo }` (design 4.4).
//
// Hand-written, not generated: a lifetime is a reading of the source, not something a census can see. The types of the objects
// they hold (CrowdGrid, FloorGrid, Headcount, FearMap ...) are generated from the census (*.g.cs). The probes' dump list,
// unity/Tools~/probe-fields.json, is written from the [Lives] and [Memo] attributes below by Tools~/gen-shape.mjs, and
// EngineFrameTests fails when it is stale.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Engine
{
    /// <summary>How long a module-level value means something. The probes' dump list is derived from it (design 4.4).</summary>
    public enum Lifetime
    {
        /// <summary>Written before it is read within one call: never dumped.</summary>
        Scratch,
        /// <summary>Crosses phases inside one substep: dumped at substep-phase boundaries.</summary>
        Substep,
        /// <summary>Crosses phases inside one step (or one think): dumped at every phase boundary.</summary>
        Step,
        /// <summary>Outlives the step: dumped at every boundary, and with every whole-step snapshot.</summary>
        Carried,
    }

    /// <summary>A module-level value's lifetime (the JS hook of the module whose state it is can see it: one hook per module).</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class LivesAttribute : System.Attribute
    {
        public readonly Lifetime Lifetime;
        /// <summary>Not module state but a local of this source function that its phases share (stepWorld's `h`, `stride`): the probe passes it.</summary>
        public string Local;
        public LivesAttribute(Lifetime lifetime) { Lifetime = lifetime; }
    }

    /// <summary>An identity memo (design 1.4): its objects are held and compared by reference, so a probe dumps it and LoadProbe sets it.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class MemoAttribute : System.Attribute
    {
        /// <summary>The source module whose variable it is, as the probe hooks name it (`polegrip`, `physics` ...).</summary>
        public readonly string Module;
        public MemoAttribute(string module) { Module = module; }
    }

    /// <summary>
    /// Former module state, one member per source module (the key is the hook's module name). A probe's `engine` object has the
    /// same shape: `{ physics: {...}, crowdgrid: {...}, ai: {...} }`, each with the fields whose lifetime the boundary dumps.
    /// </summary>
    public sealed partial class EngineState
    {
        public PhysicsState Physics = new PhysicsState();
        [Js("crowdgrid")] public CrowdGridState CrowdGrid = new CrowdGridState();
        public AiState Ai = new AiState();
        [Js("audiolog")] public AudioLogState AudioLog = new AudioLogState();

        /// <summary>
        /// physics.js:5083 `solvePress(world, dt, balanceFooting)`'s balanceFooting (Roots, C7.3a) bound to this world's tables once, not a
        /// closure per step (I1a). Not the source's state: a get-only property, not a field, so the probe list and the codec never see it.
        /// </summary>
        public Physics.PressFooting PressFooting { get; } = new Physics.PressFooting();

        /// <summary>
        /// physics/walkfield.js:194-221 the open set of a walk field being made (walkHeapKeys, walkHeapNodes, walkHeapSize, walkHeapTop): Scratch,
        /// emptied before every use (spreadWalkField). Get-only, not a field: not module state a probe dumps (C7.5d).
        /// </summary>
        public Physics.WalkHeap WalkHeap { get; } = new Physics.WalkHeap();
    }

    /// <summary>
    /// audio/log.js's memory of what it has logged (design 1.3, Carried), written only under `world.ear` (no corpus fight has an
    /// ear: always empty there, so these types are read from the source, not the census). WeakMap/WeakSet in the source, held
    /// by identity here.
    /// </summary>
    public sealed class AudioLogState
    {
        /// <summary>:222 `fellAt`: the time each man last thudded down (one fall within FALL_AGAIN s is one sound).</summary>
        [Lives(Lifetime.Carried)] public OrderedMap<Fighter, double> FellAt = new OrderedMap<Fighter, double>();
        /// <summary>:247 `swings`: each weapon's stroke as the swing tracker last saw it.</summary>
        [Lives(Lifetime.Carried)] public OrderedMap<Weapon, SwingSeen> Swings = new OrderedMap<Weapon, SwingSeen>();
        /// <summary>:278 `punchesHeard`: the unarmed strikes already heard.</summary>
        [Lives(Lifetime.Carried)] public OrderedSet<Punch> PunchesHeard = new OrderedSet<Punch>();
    }

    /// <summary>audio/log.js:257 `{ stroke, peak, at, sent }`: the stroke (strokeOf: the punch, or its `with`, or null), its fastest tip speed, where, whether logged.</summary>
    public sealed class SwingSeen
    {
        [Js("stroke")] public Punch Stroke;
        [Js("peak")] public double Peak;
        /// <summary>`[...weapon.tip]` at the peak, or null.</summary>
        [Js("at")] public double[] At;
        [Js("sent")] public bool Sent;
    }

    /// <summary>physics.js's module-level variables (and stepWorld's shared locals). Every field carries its lifetime; keys are the source's names.</summary>
    public sealed class PhysicsState
    {
        /// <summary>
        /// :5070 `stepStamp`: +1 at :5079 (in the source, for any world's step); stamps limbCache :6819-6827, which a snapshot
        /// carries (`fighter.limbCache.stamp`). Per world here: a stamp that differs only makes limbShares work the shares out again.
        /// </summary>
        [Lives(Lifetime.Carried)] public int StepStamp;

        // ---- one step's: filled by physicalMen :5262 after chooseDetail, read by every substep (:5136-5177, :8039-8112) ----
        [Lives(Lifetime.Step)] public byte[] StepEvery = new byte[0];                 // :5250 Uint8Array, grown to count * 2 at :5266
        [Lives(Lifetime.Step)] public byte[] Posed = new byte[0];                     // :5251
        /// <summary>:5252-5253. The same Fighter objects as world.Fighters: one row table keeps them shared.</summary>
        [Lives(Lifetime.Step)] public List<Fighter> Bodies = new List<Fighter>();
        [Lives(Lifetime.Step)] public List<int> BodyIndex = new List<int>();
        /// <summary>:8013 `crowdNeighbours`: emptied per man by physicalMen :5296, filled and read by collideCrowd :8073-8112.</summary>
        /// <remarks>A null entry is the array's hole (a body index below one that has its list): the source never puts null there, so it is written undefined.</remarks>
        [Lives(Lifetime.Step)] [Js(Undefined = true)] public List<List<int>> CrowdNeighbours = new List<List<int>>();
        /// <summary>
        /// stepWorld's locals that its phases share (:5120-5121 `h`, `stride`): not module state in the source, passed by the probe.
        /// Null before :5120 declares them (a probe before PhysicalMen has no such key).
        /// </summary>
        [Lives(Lifetime.Step, Local = "stepWorld")] public double? H;
        [Lives(Lifetime.Step, Local = "stepWorld")] public int? Stride;

        // ---- one substep's ----
        [Lives(Lifetime.Substep)] public List<Fighter> Moving = new List<Fighter>();  // :5068, filled :5131-5140, read :5141-5155
        [Lives(Lifetime.Substep)] public List<double> MovingSpan = new List<double>(); // :5254

        // ---- kept between steps by the source, but refilled before every read in physics.js ----
        /// <summary>
        /// :6018 `seenExchanges`: cleared and refilled by markSeenExchanges :6046 (called at :5920), read only by unseenExchange
        /// :6086 (called at :5951 under the same `played`). Membership only (`has`): no order.
        /// </summary>
        [Lives(Lifetime.Scratch)] public OrderedSet<int> SeenExchanges = new OrderedSet<int>();
        /// <summary>:6021-6023: set at :6051-6054, read by watched :6029 and horseWatched :6158 within the same chooseDetail.</summary>
        [Lives(Lifetime.Scratch)] public double WatchX;
        [Lives(Lifetime.Scratch)] public double WatchZ;
        [Lives(Lifetime.Scratch)] public double WatchFar = double.PositiveInfinity;
        [Lives(Lifetime.Scratch)] public List<string> DetailBefore = new List<string>();   // :5902
        [Lives(Lifetime.Scratch)] public OrderedSet<int> TargetedIds = new OrderedSet<int>();    // :5904
        /// <summary>
        /// :5903 `detailGrid = floorGrid()`: refilled by fillGrid at :5914 before chooseDetail reads it (tier 3 and 4 only). Internal, as FoeGrid
        /// (C7.3b).
        /// </summary>
        [Lives(Lifetime.Scratch)] internal FloorGrid DetailGrid = new FloorGrid
        {
            Cell = 1, Count = 0, X = new double[0], Z = new double[0], Cells = new OrderedMap<double, List<double>>(), Found = new List<double>(),
        };
        /// <summary>
        /// :6238 `foeGrid = floorGrid()`: refilled by fillGrid at :6218 before measureNearestFoes reads it (a big fight's only). Internal: a
        /// census type held only as scratch is no part of any record (the walks over a record's public fields do not meet it).
        /// </summary>
        [Lives(Lifetime.Scratch)] internal FloorGrid FoeGrid = new FloorGrid
        {
            Cell = 1, Count = 0, X = new double[0], Z = new double[0], Cells = new OrderedMap<double, List<double>>(), Found = new List<double>(),
        };

        // ---- scratch ----
        /// <summary>Perf lane: the body and physics hot paths' vector temporaries (V3's arithmetic over reused slots), not the source's: no state.</summary>
        [Lives(Lifetime.Scratch)] public V3Pool Vec = new V3Pool();
        /// <summary>stancefit.js STANCE_FIT, read only: held here, made once (a property: no probe or snapshot sees it).</summary>
        internal Physics.StanceFitTable StanceFit { get; } = new Physics.StanceFitTable();
        /// <summary>The strides a man's updateFeet makes, and what planCrossing is handed: used again by the next man, none kept.</summary>
        internal Physics.StrideRoom Strides { get; } = new Physics.StrideRoom();
        internal List<int> CrossingNear { get; } = new List<int>();
        internal Physics.CrossingTools CrossingTools;
        /// <summary>Closest points for a look that reads them at once (a comrade in a missile's lane, a limb at a blade): never two looks at a time.</summary>
        internal Physics.Closest LookClosest { get; } = new Physics.Closest { OnFirst = new double[3], OnSecond = new double[3] };
        /// <summary>The same for two men pushed apart (Contacts.PushApart), read again after the blow between them is weighed.</summary>
        internal Physics.Closest PushClosest { get; } = new Physics.Closest { OnFirst = new double[3], OnSecond = new double[3] };
        /// <summary>StepOver.CrossingsAhead's runs, given out until the next man's.</summary>
        internal List<Crossing> CrossingRuns { get; } = new List<Crossing>();
        /// <summary>Mounted's: where a saddle holds its rider, by particle; and the men near a horse in its three looks (ridden down, trodden, engaged).</summary>
        internal double[][] SeatPoints { get; } = new double[P.Count][];
        internal List<Physics.ICrowdFighter> HorseCrowd { get; } = new List<Physics.ICrowdFighter>();
        internal List<Fighter> RiddenNear { get; } = new List<Fighter>();
        internal List<Fighter> TroddenNear { get; } = new List<Fighter>();
        internal List<Fighter> EngagedNear { get; } = new List<Fighter>();
        /// <summary>The keys of a step's sound (SoundLog.SoundStep), one log for each of the four ways they come, shared by the events.</summary>
        internal JsKeyLog[] StepKeys { get; } = new JsKeyLog[4];
        /// <summary>overHeads' men in the way: refilled a look.</summary>
        internal List<Physics.HeadInWay> HeadsInWay { get; } = new List<Physics.HeadInWay>();
        /// <summary>collideStriker's ends where the striker has none of its own.</summary>
        internal double[] StrikerA { get; } = new double[3];
        internal double[] StrikerB { get; } = new double[3];
        [Lives(Lifetime.Scratch)] public GlovedFistsCache FistsSeen = new GlovedFistsCache();
        /// <summary>Perf lane: strikers()'s list, refilled per attacker (the source's is a fresh array each call).</summary>
        [Lives(Lifetime.Scratch)] public List<Hacs.Sim.Physics.Striker> StrikerList = new List<Hacs.Sim.Physics.Striker>();
        /// <summary>Perf lane: the blades' strikers (with their own arrays), handed out afresh by each strikers() call and good until the next.</summary>
        [Lives(Lifetime.Scratch)] public List<Hacs.Sim.Physics.Striker> StrikerPool = new List<Hacs.Sim.Physics.Striker>();
        [Lives(Lifetime.Scratch)] public int StrikerUsed;
        /// <summary>Perf lane: collideStriker's closest points and contact normal for the capsule it is testing (copied for what keeps them).</summary>
        [Lives(Lifetime.Scratch)] public Hacs.Sim.Physics.Closest ClosestScratch = new Hacs.Sim.Physics.Closest { OnFirst = new double[3], OnSecond = new double[3] };
        [Lives(Lifetime.Scratch)] public double[] NormalScratch = new double[3];
        [Lives(Lifetime.Scratch)] public double[] MotorAim = new double[3];           // :6592
        [Lives(Lifetime.Scratch)] public double[] MotorVelocity = new double[3];      // :6593
        [Lives(Lifetime.Scratch)] public double[] Want = new double[3];               // :6695
        [Lives(Lifetime.Scratch)] public double[] Accelerations = new double[P.Count * 3]; // :6696
        [Lives(Lifetime.Scratch)] public List<string> StrainJoints = new List<string>();   // :6936's for-in keys (C#'s: no enumerator per substep)
        [Lives(Lifetime.Scratch)] public double[] SegmentPair = new double[12];       // :8201
        [Lives(Lifetime.Scratch)] public double[] CrowdHipX = new double[0];          // :8010, refilled each substep :8038-8048
        [Lives(Lifetime.Scratch)] public double[] CrowdHipZ = new double[0];          // :8011
        [Lives(Lifetime.Scratch)] public double[] CrowdBeyond = new double[0];        // :8012
        /// <summary>
        /// :8014 `contactGrid = floorGrid()`: filled by collideCrowd :8052 and read only there, by gridNear into the contact cache's
        /// own lists (C7.4a). Made on first use (floorGrid is C7.3a's): null until a big fight's first contacts.
        /// </summary>
        [Lives(Lifetime.Scratch)] public FloorGrid ContactGrid;
    }

    /// <summary>crowdgrid.js's module-level variables (:25-26).</summary>
    public sealed class CrowdGridState
    {
        /// <summary>:25 `crowdGrids`: one grid for a think, one for a step, filled by withCrowdGrid :84 and kept between (only `world` is let go, :90).</summary>
        [Lives(Lifetime.Step)] public CrowdGrids CrowdGrids;
        /// <summary>:26 `liveCrowdGrid`: the grid live inside a step or a think (set :85, restored in the `finally` :89): one of CrowdGrids'.</summary>
        [Lives(Lifetime.Step)] public CrowdGrid LiveCrowdGrid;
    }

    /// <summary>ai.js's module-level variables of a think (:904-975): live only inside thinkAll (`try/finally` :911-922, :963-972).</summary>
    public sealed class AiState
    {
        [Lives(Lifetime.Step)] public FloorGrid NearGrid;          // :904
        [Lives(Lifetime.Step)] public FloorGrid SightGrid;         // :905
        /// <summary>:906 the world the grids are of, inside a think; null outside.</summary>
        [Lives(Lifetime.Step)] public World FieldSeen;
        [Lives(Lifetime.Step)] public List<string> FieldCorners;   // :908
        [Lives(Lifetime.Step)] public Headcount Headcount;         // :932
        /// <summary>:975 this think's map of the sides (fearmap.js), the world's own `fearMap.map`, or null.</summary>
        [Lives(Lifetime.Step)] public FearMap FieldMap;
        private AiScratch _scratch;
        /// <summary>The think's pooled scratch (perf lane): not state, not dumped, not saved.</summary>
        internal AiScratch Scratch => _scratch ??= new AiScratch();
    }

    /// <summary>
    /// The think's scratch lists and maps (perf lane P-AI): kept on the engine's AiState, cleared and refilled by each user instead of a fresh one a
    /// call. Never read after the call that filled it returns, and never shared by two calls that can be live together; internal and reached by a
    /// property, so no codec or probe sees it (a restored state makes its own, lazily).
    /// </summary>
    internal sealed class AiScratch
    {
        /// <summary>chooseFocus's `crowds`: the others of his side on each man, by id.</summary>
        public readonly CrowdCounts Crowds = new CrowdCounts();
        /// <summary>CommandFns.StrikerAt's: the nearest enemy who strikes at each man, by the man's id, as the step's first asker found them, and when (world.Time).</summary>
        public Fighter[] Strikers;
        public double StrikersAt = double.NaN;
        /// <summary>chooseFocus's `standing`, `worth` and `facing`.</summary>
        public readonly List<Fighter> Standing = new List<Fighter>();
        public readonly List<Fighter> Worth = new List<Fighter>();
        public readonly List<Fighter> Facing = new List<Fighter>();
        /// <summary>FinisherFns.ClaimedNear's men taken, and AiFns.Decide's plan (its own copy of the strategy, written): filled again per call.</summary>
        public readonly List<double> Claimed = new List<double>();
        public readonly StrategySpec Plan = new StrategySpec();
        /// <summary>AiFns.Decide's options to doctrineFocus (their one delegate), and the tables they were made for.</summary>
        public AI.DoctrineFocusOptions FocusOptions;
        public AI.AiData FocusOptionsFor;
        /// <summary>AiFns.StrengthNow as a delegate (standingFearNear's exposureOf), and the tables it was made for.</summary>
        public System.Func<Fighter, double> Strength;
        public AI.AiData StrengthFor;
        /// <summary>RidingFns.ThreatsTo's two lists (the look, and the wider one after it) and its sort's arrays; AiFns.Decide's options for a rider, and the tables they were made for.</summary>
        public readonly List<AI.RidingFns.Threat> Threats = new List<AI.RidingFns.Threat>(), ThreatsWider = new List<AI.RidingFns.Threat>();
        public AI.RidingFns.Threat[] ThreatsFrom, ThreatsTo;
        public AI.DoctrineRideOptions RideOptions;
        public AI.RideOptions PlainRide;
        public AI.AiData RideOptionsFor;
        /// <summary>FinisherFns.NearOrAll's men round a point: the crowd grid's, then as Fighters. Valid until the next NearOrAll.</summary>
        public readonly List<Physics.ICrowdFighter> NearCrowd = new List<Physics.ICrowdFighter>();
        public readonly List<Fighter> NearMen = new List<Fighter>();
        /// <summary>AiFns.Gunfight's foes and those he counts the way to; KeepLeaders' side, its men up and those able; TableDuelFns.GhostNow's and AiFns.TeamSpacingOf's men near.</summary>
        public readonly List<Fighter> GunFoes = new List<Fighter>();
        public readonly List<Fighter> SideMen = new List<Fighter>();
        public readonly List<Fighter> SideAble = new List<Fighter>();
        public readonly List<Physics.ICrowdFighter> GhostNear = new List<Physics.ICrowdFighter>();
        public readonly List<Physics.ICrowdFighter> SpacingNear = new List<Physics.ICrowdFighter>();
        /// <summary>TableDuelFns.KeptInFull's lists, its sort's arrays, and the set it fills when the world holds the other.</summary>
        public readonly List<double> InFullClose = new List<double>();
        public readonly List<Physics.TableDuelFns.Ranked> InFullRest = new List<Physics.TableDuelFns.Ranked>();
        public Physics.TableDuelFns.Ranked[] InFullFrom, InFullTo;
        public OrderedSet<double> InFullA, InFullB;
        /// <summary>AiFns.ShotFouled's men round the mark (the crowd grid's): read at once, never kept.</summary>
        /// <summary>AiFns.GoForWeapon's men to reckon with: refilled per call.</summary>
        public readonly List<Fighter> Enemies = new List<Fighter>();
        public readonly List<Physics.ICrowdFighter> ShotNear = new List<Physics.ICrowdFighter>();
        /// <summary>AiFns.LineBlocked's test, made once (a delegate a call otherwise): set for the look, read by the grid's walk, never kept.</summary>
        public readonly LineWayTest LineWay = new LineWayTest();
        /// <summary>A man's id as the text Js.NumberToString makes of it, made once (the contact and clash keys are built of it every substep).</summary>
        public readonly IdTextMemo IdTexts = new IdTextMemo();
        /// <summary>AiFns.KnotKept's and KeepElbowRoom's men, as kept from the grid's list: read at once, never kept.</summary>
        public double[] KeptFrom;
    }

    /// <summary>Js.NumberToString of a man's id, kept for the whole numbers a man's id is (any other number is made each time, as before).</summary>
    internal sealed class IdTextMemo
    {
        private string[] _texts = new string[64];

        public string Of(double id)
        {
            if (!(id >= 0 && id < 1048576 && System.Math.Floor(id) == id)) return Js.NumberToString(id);
            int at = (int)id;
            if (at >= _texts.Length) System.Array.Resize(ref _texts, (int)Js.Max(at + 1, _texts.Length * 2));
            return _texts[at] ?? (_texts[at] = Js.NumberToString(id));
        }
    }

    /// <summary>
    /// AiFns.LineBlocked's `inWay(man)`: whether a comrade of <see cref="Fighter"/> stands on the line from (AtX, AtZ) along (AheadX, AheadY, AheadZ) within
    /// <see cref="Reach"/> and <see cref="LineOfFire"/>. The look's numbers are set, then <see cref="Test"/> (one delegate for the world) is walked.
    /// </summary>
    internal sealed class LineWayTest
    {
        public Fighter Fighter;
        public double AtX, AtY, AtZ, AheadX, AheadY, AheadZ, LeftX, LeftZ, Reach, LineOfFire;
        public readonly System.Func<Physics.ICrowdFighter, bool> Test;

        public LineWayTest() { Test = InWay; }

        private bool InWay(Physics.ICrowdFighter crowd)
        {
            var mate = (Fighter)crowd;
            if (mate == Fighter || mate.Corner != Fighter.Corner || mate.State == "out") return false;
            double ox = mate.X[P.Pelvis * 3] - AtX, oy = mate.X[P.Pelvis * 3 + 1] - AtY, oz = mate.X[P.Pelvis * 3 + 2] - AtZ;
            double along = ox * AheadX + oy * AheadY + oz * AheadZ;
            return along > 0.1 && along < Reach && System.Math.Abs(ox * LeftX + oy * 0 + oz * LeftZ) < LineOfFire;
        }
    }

    /// <summary>
    /// chooseFocus's `crowds` (a Map from a man's id to a count, only ever read by key and added to, never walked): a number a man's id for the ids
    /// that are small whole numbers (every man's own), the general map for any other key. Clear puts back only the keys touched.
    /// </summary>
    internal sealed class CrowdCounts
    {
        private double[] _by = new double[64];
        private int[] _touched = new int[64];
        private int _touchedCount;
        private OrderedMap<double, double> _other;

        public void Clear()
        {
            for (int i = 0; i < _touchedCount; i++) _by[_touched[i]] = 0;
            _touchedCount = 0;
            if (_other != null) _other.Clear();
        }

        /// <summary>`crowds.get(key) ?? 0`.</summary>
        public double Get(double key)
        {
            if (key >= 0 && key < _by.Length)
            {
                int slot = (int)key;
                if (slot == key) return _by[slot];
            }
            return _other != null && _other.TryGetValue(key, out double on) ? on : 0;
        }

        /// <summary>`crowds.set(key, (crowds.get(key) ?? 0) + 1)`.</summary>
        public void AddOne(double key)
        {
            if (key >= 0 && key < 1048576)
            {
                int slot = (int)key;
                if (slot == key)
                {
                    if (slot >= _by.Length) System.Array.Resize(ref _by, slot + 1 > _by.Length * 2 ? slot + 1 : _by.Length * 2);
                    if (_by[slot] == 0)
                    {
                        if (_touchedCount == _touched.Length) System.Array.Resize(ref _touched, _touched.Length * 2);
                        _touched[_touchedCount++] = slot;
                    }
                    _by[slot] += 1;
                    return;
                }
            }
            if (_other == null) _other = new OrderedMap<double, double>();
            _other[key] = (_other.TryGetValue(key, out double on) ? on : 0) + 1;
        }
    }

    /// <summary>
    /// The source's module-level identity memos (design 1.4), one member per source site, each a [Memo]: a probe dumps it and
    /// LoadProbe sets it. Transparent memos are added by the slices that port them, with their verdict, and are not dumped.
    /// </summary>
    public sealed partial class MemoTables
    {
        /// <summary>physics/polegrip.js:30 `poleSpecs` (a WeakMap, a Map under the probe): grip specs by the base spec, then by end and centimetres.</summary>
        [Memo("polegrip")] public OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>> PoleSpecs = new OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>>();
        /// <summary>physics.js:403 `madeSpecs`: a weapon as a people made it, by `kind/make`.</summary>
        [Memo("physics")] public OrderedMap<string, WeaponSpec> MadeSpecs = new OrderedMap<string, WeaponSpec>();
        /// <summary>outfits.js:3778 `setSpecs`: an outfit as worn in a set, by `kind/key`.</summary>
        [Memo("outfits")] public OrderedMap<string, OutfitSpec> SetSpecs = new OrderedMap<string, OutfitSpec>();
        /// <summary>physics/groundplan.js:73 `groundPlans` (a WeakMap, a Map under the probe): plans by terrain, then by `halfX,halfZ`.</summary>
        [Memo("groundplan")] public OrderedMap<Physics.TerrainData, OrderedMap<string, GroundPlan>> GroundPlans = new OrderedMap<Physics.TerrainData, OrderedMap<string, GroundPlan>>();
        /// <summary>
        /// weapons.js:2754 `bendReaches`, :3045 `LEVEL_CUTS` (transparent: not dumped, design 1.4) and :1746 NO_BUILD's one object (C6b.1, D15).
        /// A get-only property, not a field: the codec, the probe list (probefields.mjs) and EngineFrameTests see public fields only.
        /// </summary>
        public WeaponsMemo Weapons { get; } = new WeaponsMemo();

        /// <summary>
        /// outfits.js's other memos: setsByKind (:3752), armPieces (:3995), helmChoiceList (:3883), armChoiceList (:4114), and NO_PROTECTION,
        /// NO_HELMET, NO_ARMS's one objects (C6b.2, D16). Get-only, as Weapons above. setSpecs (:3778, the identity memo) is SetSpecs above.
        /// </summary>
        public OutfitsMemo Outfits { get; } = new OutfitsMemo();

        /// <summary>physics.js:8147 handStrikerCache, the two hand strikers by fist radius: transparent (C7.4a: strikers are only read). Get-only, as Weapons above.</summary>
        public Physics.ContactsMemo Contacts { get; } = new Physics.ContactsMemo();

        /// <summary>
        /// physics/fieldworks.js:192 `compiledWorks` (a WeakMap): the compiled works by the level's works spec (FieldWorks.WorksOf). An identity
        /// memo (C7.5d): nothing writes into compiled works, but their walls are compared by reference (`fighter.alongWall.wall`,
        /// fieldworks.js:678) and key walkGrids. Weak as the WeakMap (and LEVEL_CUTS, D15). Get-only, not dumped (the JS probe cannot reach
        /// a module's WeakMap): a loaded world's own compiled works, its walk grids' `works`, are put back by WalkFieldFns.SeedLoaded.
        /// </summary>
        public ConditionalWeakTable<Works, GridWorks> CompiledWorks { get; } = new ConditionalWeakTable<Works, GridWorks>();

        /// <summary>
        /// physics/walkfield.js:53 `walkGrids` (a WeakMap): the walk grid by the walls array it was made for, the works' own or one wallsOf built
        /// (null for works with no walls or ditches). An identity memo (C7.5d): a grid's step costs are written as asked (walkfield.js:188, a
        /// Float32Array: a warm grid's cost is the cold one's rounded) and walkFieldOf (:304) remakes a field whose grid is not this one. Weak
        /// as the WeakMap. Get-only, not dumped: a loaded world's grids (`world.walkFields[].grid`) are put back by WalkFieldFns.SeedLoaded.
        /// </summary>
        public ConditionalWeakTable<List<Wall>, Grid> WalkGrids { get; } = new ConditionalWeakTable<List<Wall>, Grid>();
    }
}
