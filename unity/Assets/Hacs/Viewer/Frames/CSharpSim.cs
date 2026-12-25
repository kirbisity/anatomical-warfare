using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer
{
    /// <summary>
    /// A live fight stepped by the C# simulation in this process (slice B4, the swap), on a thread of its own (slice B4b): the sidecar's place taken
    /// with no Node. A worker thread owns a <see cref="LiveHost"/> (Core/Game/Host: livesim.mjs in C#, over SimHost, HostPad and the C# frame
    /// records) as the sidecar's process owns livesim.mjs. The frame thread hands it the input packets the sidecar would get (a start's JSON; a tick's
    /// dt, speed, the player's clock, its flags and the keys form's JSON; a stop) and takes back its answers in order (<see cref="Pump"/>), applied to
    /// the bout's <see cref="LiveJsFrames"/> through <see cref="LiveReceiver"/> as <see cref="LiveSim"/> applies the sidecar's. One tick in flight,
    /// the frames' seconds owed meanwhile and sent with the next (simhost.js), as with the sidecar.
    /// <para>The two threads share two queues and nothing else. The frame thread writes each input into an array of its own and never touches it
    /// again. From its making, the worker alone reads the LiveHost, its bout's world and the host's data. An answer is every packet the host sent for
    /// one input, each payload a fresh array (HrplWriter.Done, Encoding.GetBytes) that nothing writes again. It is handed over whole once the host has
    /// returned, so the frame thread applies finished answers only and never sees a tick half answered.</para>
    /// <para>The clock: SimHost reads it only for SIM_WORKER.budgetMs (a tick's stepping past 45 ms drops the time left), on the worker, after each
    /// step. It is the worker's own <see cref="Stopwatch"/> in ms, performance.now's twin. Clock-free (a proof's run, the twin) it reads 0, so no
    /// tick is ever cut and the steps hang on the input alone.</para>
    /// <para>The warm-up (B4b): at the first start, before it, the worker fights a throwaway bout of that start (<see cref="LiveHost.WarmUp"/>), so
    /// the runtime's first compile of the sim (Mono's JIT in the player: 97-118 ms inside the first tick that stepped, which the budget cut) is paid
    /// at load and not in the fight. Its packets go nowhere and its world is its own.</para>
    /// </summary>
    public sealed class CSharpSim : ILiveHost
    {
        private static LiveHostData _data;
        private static readonly object DataLock = new object();

        /// <summary>The sim's data and the pack's files, read once (the editor's project files; a player's copies under its data folder: PlayerBuild PutData).</summary>
        public static LiveHostData Data
        {
            get
            {
                lock (DataLock)
                {
                    if (_data != null) return _data;
                    // (the folder read here, on the thread that makes the data: Application.dataPath is the main thread's, and the worker reads files
                    // of it at each start, FlagshipDuels.Create)
                    string dir = DataDir;
                    return _data = new LiveHostData(name => File.ReadAllText(Path.Combine(dir, name)), PackFile);
                }
            }
        }

        /// <summary>The sim's data folder: Assets/Hacs/Sim/Data in the editor, HACS_Data/Hacs/Sim/Data in a player.</summary>
        public static string DataDir => Path.Combine(Application.dataPath, "Hacs", "Sim", "Data");

        /// <summary>A file of the game's pack (faces/manifest.json): the player's copy (HACS_Data/Hacs/Pack), else, in the editor only, the repository's assets/.</summary>
        public static string PackFile(string path)
        {
            string copied = Path.Combine(Application.dataPath, "Hacs", "Pack", path);
            if (File.Exists(copied)) return File.ReadAllText(copied);
            // (a player missing its copy fails by its name: the repository beside a build is no place to read from)
            if (!Application.isEditor) throw new FileNotFoundException("the player's pack has no " + path + " (PlayerBuild PutData copies it)", copied);
            return File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets", path)));
        }

        /// <summary>The warm-up's most wall time (ms): past it its ticks stop (a tick begun is finished), so a slow machine's load waits no longer.</summary>
        public const double WarmUpMostMs = 300;

        /// <summary>The warm-up's steps asked: <c>-hacsWarmUp N</c> on the command line (0: none), else <see cref="LiveHost.WarmUpSteps"/>.</summary>
        public static int WarmUpAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsWarmUp");
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int steps) && steps >= 0
                ? steps : LiveHost.WarmUpSteps;
        }

        /// <summary>
        /// The worker's priority: <c>-hacsSimPriority normal|above|highest</c> on the command line, else normal, the frame thread's. B4b's player runs
        /// on sengoku measured no gain above it: 2 and 6 ticks cut by the budget above normal, 5, 8 and 9 at normal, all in the bout's first second,
        /// where the scene's load allocates; in the runs that counted them, every cut tick had 1-3 collections inside it (Boehm's: they stop every thread).
        /// </summary>
        public static System.Threading.ThreadPriority PriorityAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsSimPriority");
            switch (at >= 0 && at + 1 < args.Length ? args[at + 1].ToLowerInvariant() : "")
            {
                case "above": return System.Threading.ThreadPriority.AboveNormal;
                case "highest": return System.Threading.ThreadPriority.Highest;
                default: return System.Threading.ThreadPriority.Normal;
            }
        }

        /// <summary>(slice P-SOUND) True: the sound packet's men pass as typed arrays (<see cref="Hacs.Game.Frames.SoundFrame"/>) beside a packet without them; false, or while <see cref="Tap"/> is set: whole JSON.</summary>
        public volatile bool TypedSound = true;

        private readonly ConcurrentBag<Hacs.Game.Frames.SoundFrame> _soundPool = new ConcurrentBag<Hacs.Game.Frames.SoundFrame>();

        private Hacs.Game.Frames.SoundFrame RentSound()
        {
            if (!_soundPool.TryTake(out Hacs.Game.Frames.SoundFrame frame)) frame = new Hacs.Game.Frames.SoundFrame { Home = _soundPool, TakesEvents = true };
            return frame;
        }

        // (the loose things' frames and the frame and status payloads, lent to the worker's host and given back here once the packet is applied; while Tap is
        // set, whoever holds it may keep a payload, and nothing is lent)
        private readonly ConcurrentBag<Hacs.Game.Frames.LooseFrame> _loosePool = new ConcurrentBag<Hacs.Game.Frames.LooseFrame>();
        private readonly ConcurrentBag<byte[]> _payloads = new ConcurrentBag<byte[]>();

        private Hacs.Game.Frames.LooseFrame RentLoose()
        {
            if (!_loosePool.TryTake(out Hacs.Game.Frames.LooseFrame frame)) frame = new Hacs.Game.Frames.LooseFrame { Home = _loosePool };
            return frame;
        }

        private byte[] RentPayload(int bytes)
        {
            // (all of them as long as the longest asked for, a frame's: a frame, a status and a sound take turns with the same ones. One too short is let
            // go: the bout grew.)
            while (_payloads.TryTake(out byte[] payload)) if (payload.Length >= bytes) return payload;
            if (_payloadBytes < bytes) _payloadBytes = bytes + bytes / 8;
            return new byte[_payloadBytes];
        }

        private int _payloadBytes; // (the worker's alone)

        private struct Packet { public byte Kind; public byte[] Payload; public int Length; public Hacs.Game.Frames.SoundFrame Sound; public Hacs.Game.Frames.LooseFrame Loose; public bool Lent; }

        /// <summary>An input packet, numbered from 1 in the order given; its payload is the worker's from the hand-off.</summary>
        private struct Input { public int Seq; public byte Kind; public byte[] Payload; }

        /// <summary>What the host sent for one input (or its hello), whole; for a tick, what the tick cost the worker; the warm-up, with the first start's.</summary>
        private sealed class Answer
        {
            /// <summary>The input answered (its <see cref="Input.Seq"/>; 0: the hello).</summary>
            public int Seq;
            public readonly List<Packet> Packets = new List<Packet>();
            public bool Tick;
            public double Ms;
            /// <summary>The tick's managed bytes; −1: the heap shrank over it (a collection inside), left out.</summary>
            public long Bytes = -1;
            public bool BytesOwn;
            /// <summary>Collections (generation 0, any thread's) during the tick.</summary>
            public int Collections;
            public string PortFailure;
            public LiveWarmUp WarmUp;
            /// <summary>A start's answer: the bout's soft ground and fires (the worker read them from its world).</summary>
            public Hacs.Sim.Engine.PlaceFxView PlaceFx;
            public string WeatherKey, PlaceKey;
            public double WarmUpMs;
        }

        private readonly LiveReceiver _in = new LiveReceiver { Name = "csharp" };
        private readonly Stopwatch _frameClock = Stopwatch.StartNew();
        // (the hand-offs: the inputs to the worker, under their own lock; the answers back)
        private readonly Queue<Input> _inbox = new Queue<Input>();
        private readonly ConcurrentQueue<Answer> _answers = new ConcurrentQueue<Answer>();
        private readonly AutoResetEvent _answered = new AutoResetEvent(false);
        private readonly Thread _worker;
        private readonly int _warmUpSteps;
        private volatile bool _stopping, _workerEnded;
        private bool _disposed;
        private double _sentAt;

        /// <summary>Each packet as it is applied, its kind, payload and length (frame thread; the twin's); null: none.</summary>
        public Action<byte, byte[], int> Tap;
        public bool ClockFree { get; }
        /// <summary>The worker's managed thread id (the frame thread's is never it).</summary>
        public int WorkerThreadId => _worker.ManagedThreadId;
        /// <summary>The warm-up, once the first start's answer is applied (null before, or with none asked) and its wall time (ms).</summary>
        public LiveWarmUp WarmedUp { get; private set; }
        public double WarmUpMs { get; private set; }

        // ---- what a tick costs the worker (B4: on the frame's thread; B4b: on its own) ----

        /// <summary>Each tick's time (ms) in <see cref="LiveHost.Receive"/> on the worker and its managed bytes (<see cref="BytesMeasure"/>: the worker's
        /// own allocations where the runtime counts them per thread, else the heap's growth over the tick, a tick in which it shrank, a collection inside,
        /// left out and counted in <see cref="Collected"/>), and the ticks the budget cut (their status' flag).</summary>
        public readonly List<float> TickMs = new List<float>();
        public readonly List<long> TickBytes = new List<long>();
        public int Collected { get; private set; }
        public int Cuts { get; private set; }
        public string BytesMeasure { get; private set; } = "none yet";

        /// <summary>
        /// (slice U-PERF) What the worker's world looked like every 100th tick of the run: the camera's view as the sim holds it (null: none), the men by
        /// detail tier, those the view takes in, and the step's phase split is the bench's. Read by the proof (battle.txt) once the run is over.
        /// </summary>
        public readonly List<string> Census = new List<string>();

        // ---- the input as sent and what each status said, for the JS to fight again (Tools~/live/replay-ticks.mjs) ----

        private struct SentTick { public double Dt, Speed, RealNow; public int Flags; public string Json; public int Steps; public bool Cut; public string Hash; public double Ms; public int Gc; }
        private string _startJson;
        private readonly List<SentTick> _sent = new List<SentTick>();
        /// <summary>
        /// Whether every tick of the bout is kept with its JSON for <see cref="SessionJson"/>: on for a proof, a clock-free run and the editor, which write or
        /// compare it; off in play, where only the first ten seconds' ticks are kept (<see cref="FirstSteppingTick"/>) and the rest would only grow the heap.
        /// </summary>
        public bool KeepSession;
        private const int MostSentInPlay = 600;
        private int _statuses;
        // (the inputs given, and the bout's start among them: an answer to an input before it, the bout before's tick still in flight at the start
        // (the HUD's Again, the R key), is applied as the sidecar's is, but its status is not the new bout's)
        private int _given, _boutSeq;
        private readonly int _wireVersion;

        /// <param name="clockFree">No tick cut by the budget (a proof's run, the twin).</param>
        /// <param name="warmUpSteps">The throwaway bout's steps before the first start (0: none); null: <see cref="WarmUpAsked"/>.</param>
        /// <param name="wireVersion">The HRPL version spoken: the newest by default; the twin asks for the page's (12), as the node sidecar speaks it.</param>
        public CSharpSim(bool clockFree = false, int? warmUpSteps = null, int wireVersion = RecordedJsFrames.SculptVersion)
        {
            ClockFree = clockFree;
            KeepSession = clockFree || Application.isEditor || Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsProof") >= 0;
            _wireVersion = wireVersion;
            _warmUpSteps = warmUpSteps ?? WarmUpAsked();
            // (the data read here, once a process: a missing file fails the making, as before the worker)
            LiveHostData data = Data;
            _worker = new Thread(() => Work(data)) { IsBackground = true, Name = "HACS C# sim", Priority = PriorityAsked() };
            Register(this);
            _worker.Start();
        }

        public string Producer => "csharp";
        public int Pid => -1;
        public string NodeVersion => _in.NodeVersion;
        public string V8Version => _in.V8Version;
        public double LoadMs => _in.LoadMs;
        public string KeyMapJson => _in.KeyMapJson;
        public bool HelloCame => _in.HelloCame;
        public LiveJsFrames Frames => _in.Frames;
        public LiveJsFrames Ended => _in.Ended;
        public bool InFlight => _in.Outstanding > 0;
        public double Owed { get; private set; }
        public string Failure => _in.Failure;
        public bool Exited => _disposed || _workerEnded;
        /// <summary>The last round trip (ms): a start or tick handed to the worker to its status applied here.</summary>
        public double RoundTripMs { get; private set; }
        public int Ticks { get; private set; }

        // ---- the worker -----------------------------------------------------------------------------------------------------------------

        private void Work(LiveHostData data)
        {
            var clock = Stopwatch.StartNew();
            Func<double> budget = ClockFree ? (Func<double>)(() => 0) : () => clock.Elapsed.TotalMilliseconds;
            var making = new Answer();
            LiveHost host;
            try
            {
                // (slice P-SOUND) the sound packet's men go beside it as a Hacs.Game.Frames.SoundFrame, unless a Tap reads the packets whole (the twin, the tests)
                Hacs.Game.Frames.SoundFrame pending = null;
                Hacs.Game.Frames.LooseFrame loose = null;
                byte[] lent = null;
                host = new LiveHost(data, budget, (kind, payload, length) =>
                {
                    making.Packets.Add(new Packet { Kind = kind, Payload = payload, Length = length, Sound = kind == Hacs.Game.Frames.HrplCues.Kind ? pending : null, Loose = kind == LivePackets.Loose ? loose : null, Lent = lent != null && ReferenceEquals(payload, lent) });
                    if (kind == Hacs.Game.Frames.HrplCues.Kind) pending = null;
                    if (kind == LivePackets.Loose) loose = null;
                    lent = null;
                }, _wireVersion);
                // (lane pace: a large battle keeps real time by the pace levels, picked from this clock; never clock-free)
                host.Adapt = !ClockFree;
                host.SoundRent = () => TypedSound && Tap == null ? RentSound() : null;
                host.SoundSend = frame => pending = frame;
                host.LooseRent = () => TypedSound && Tap == null ? RentLoose() : null;
                host.LooseSend = frame => loose = frame;
                host.PayloadRent = bytes => Tap == null ? lent = RentPayload(bytes) : null;
                // (the status' memory: the managed heap, the C# producer having no process of its own)
                host.MemoryMb = () => GC.GetTotalMemory(false) / 1048576.0;
            }
            catch (Exception e)
            {
                making.PortFailure = "csharp: making the host: " + e;
                Hand(making);
                _workerEnded = true;
                _answered.Set();
                return;
            }
            Hand(making);
            bool warmed = _warmUpSteps <= 0;
            try
            {
                for (;;)
                {
                    Input input;
                    lock (_inbox)
                    {
                        while (_inbox.Count == 0 && !_stopping) Monitor.Wait(_inbox);
                        if (_stopping) break;
                        input = _inbox.Dequeue();
                    }
                    making = new Answer { Seq = input.Seq, Tick = input.Kind == LivePackets.Tick };
                    if (input.Kind == LivePackets.Start && !warmed)
                    {
                        warmed = true;
                        double began = clock.Elapsed.TotalMilliseconds;
                        try
                        {
                            making.WarmUp = LiveHost.WarmUp(data, input.Payload, input.Payload.Length, _warmUpSteps, () => !_stopping && clock.Elapsed.TotalMilliseconds - began < WarmUpMostMs);
                        }
                        catch (Exception e) when (!(e is ThreadAbortException))
                        {
                            // (the real start answers for itself: a start the port cannot make fails there, by its name)
                            making.WarmUp = new LiveWarmUp { Error = e.GetType().Name + ": " + e.Message };
                        }
                        making.WarmUpMs = clock.Elapsed.TotalMilliseconds - began;
                    }
                    double at = clock.Elapsed.TotalMilliseconds;
                    long heap = making.Tick ? GC.GetTotalMemory(false) : 0, own = making.Tick ? ThreadBytes() : 0;
                    int collections = GC.CollectionCount(0);
                    FrameBytes.Enter();
                    try
                    {
                        int boutBefore = host.BoutNumber;
                        host.Receive(input.Kind, input.Payload, input.Payload.Length);
                        // (a bout made anew inside a tick, the tutorial's part begun again where the trainee died, has its place told as a start's is:
                        // the header blanks the colosseum, and the yard came back as a bare field, the walk of 12-20)
                        if (input.Kind == LivePackets.Start || host.BoutNumber != boutBefore) { making.PlaceFx = host.PlaceFx; making.WeatherKey = host.WeatherKey; making.PlaceKey = host.PlaceKey; }
                        if (making.Tick || input.Kind == LivePackets.Start) PublishTouchReads(host);
                        if (making.Tick)
                        {
                            making.Ms = clock.Elapsed.TotalMilliseconds - at;
                            long mine = ThreadBytes() - own, grew = GC.GetTotalMemory(false) - heap;
                            making.BytesOwn = mine > 0;
                            making.Bytes = mine > 0 ? mine : grew >= 0 ? grew : -1;
                            making.Collections = GC.CollectionCount(0) - collections;
                            if (++_censusTicks % 100 == 0) TakeCensus(host);
                            NotePace(host, clock.Elapsed.TotalMilliseconds);
                        }
                    }
                    catch (Exception e) when (!(e is ThreadAbortException))
                    {
                        // (the host answers the source's errors itself; what reaches here is the port's own stop, a NotPortedException among them)
                        making.PortFailure = "csharp: " + LivePackets.Name(input.Kind) + ": " + e;
                    }
                    finally { FrameBytes.Leave(); }
                    Hand(making);
                }
            }
            catch (Exception e) when (!(e is ThreadAbortException))
            {
                // (the worker's own fault, outside any input's answer: said, and the producer ends)
                Hand(new Answer { PortFailure = "csharp: the sim's worker: " + e });
            }
            finally
            {
                _workerEnded = true;
                _answered.Set();
            }
        }

        private int _censusTicks;

        // ---- the touch controls' reads (slice U-TOUCHDATA): in-process, in no packet ----------------------------------------------------------
        // The worker writes them after each tick it has stepped (one array reused, a string reference at a time: each read is whole); the viewer reads
        // them from its own thread at the frame it shows. A man's strike is his move's name while it is under way (JS: fighter.punch.type when
        // punch.spec.kind === 'strike'), else null.
        private string[] _strikes = new string[0];
        private volatile HostAsk _lastAsk;
        private volatile List<FightUiMove> _playerMoves;

        /// <summary>The played man's style's moves as the controls list them (the Buttons fan's: logic.js fightUiMoves), null before a man is played. A list is never changed once given: a new style, a new list.</summary>
        public List<FightUiMove> PlayerMoves => _playerMoves;

        /// <summary>The move name of the strike man <paramref name="fighterId"/> has under way now (as of the last tick the sim took), or null.</summary>
        public string StrikeOf(int fighterId)
        {
            string[] strikes = _strikes;
            return fighterId >= 0 && fighterId < strikes.Length ? strikes[fighterId] : null;
        }

        /// <summary>The last attack the player's pad asked for (a tap or click key): move, zone, screen side, group, world time; null if none yet this bout.</summary>
        public HostAsk LastAsk => _lastAsk;

        private void PublishTouchReads(LiveHost host)
        {
            Hacs.Sim.Engine.World world = host.World;
            if (world == null) { _lastAsk = null; _playerMoves = null; return; }
            _lastAsk = host.Host?.Pad.LastAsk;
            List<FightUiMove> moves = host.Host?.Pad.StyleMoves();
            _playerMoves = moves != null && moves.Count > 0 ? moves : null;
            var men = world.Fighters;
            string[] strikes = _strikes;
            if (strikes.Length != men.Count) _strikes = strikes = new string[men.Count];
            for (int i = 0; i < men.Count; i++)
            {
                Hacs.Sim.Engine.Fighter f = men[i];
                int id = f.Id;
                if (id < 0 || id >= strikes.Length) continue;
                strikes[id] = HostPad.StrikeOf(f);
            }
        }

        /// <summary>
        /// (lane pace) The pace level over the run: one entry each time it changed (and the bout's first), "wall s: level L (kept K, load D) at
        /// world s", read by the proof (battle.txt's "pace:" line) once the run is over.
        /// </summary>
        public readonly List<string> PaceLog = new List<string>();
        private int _paceLogged = -1;
        private SimHost _paceHost;

        private void NotePace(LiveHost host, double wallMs)
        {
            SimHost sim = host.Host;
            PaceController pace = sim?.Pacing;
            if (pace == null) return;
            if (sim != _paceHost) { _paceHost = sim; _paceLogged = -1; }
            if (pace.Level == _paceLogged || PaceLog.Count >= 200) return;
            _paceLogged = pace.Level;
            string entry = string.Format(CultureInfo.InvariantCulture, "{0:F1} s: level {1} (kept {2:F2}, load {3:F2}) at world {4:F1} s",
                wallMs / 1000, pace.Level, pace.Kept, pace.Load, sim.World.Time);
            lock (PaceLog) PaceLog.Add(entry);
        }

        private void TakeCensus(LiveHost host)
        {
            Hacs.Sim.Engine.World world = host.World;
            if (world == null) return;
            var by = new SortedDictionary<string, int>();
            int up = 0, inView = 0;
            Hacs.Sim.Engine.View v = world.View;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Hacs.Sim.Engine.Fighter f = world.Fighters[i];
                string d = f.Detail ?? "none";
                by[d] = (by.TryGetValue(d, out int c) ? c : 0) + 1;
                if (f.State == Hacs.Sim.Engine.FighterStates.Up) up++;
                if (v != null && v.At != null && v.Eye != null)
                {
                    double dx = f.X[Hacs.Sim.P.Pelvis * 3] - v.Eye[0], dz = f.X[Hacs.Sim.P.Pelvis * 3 + 2] - v.Eye[1];
                    if (dx * v.Ahead[0] + dz * v.Ahead[1] >= Math.Cos(Math.Min(Math.PI, v.Half + 0.3)) * Math.Sqrt(dx * dx + dz * dz)) inView++;
                }
            }
            var o = new StringBuilder("step ").Append(host.Host.Steps).Append(": men ").Append(world.Fighters.Count).Append(", up ").Append(up).Append(", detail");
            foreach (KeyValuePair<string, int> kv in by) o.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
            o.Append(", in view cone ").Append(inView).Append(", large ").Append(world.LargeBattle);
            // (lane pace: the level in force, the share kept and the load as the controller has them)
            PaceController pace = host.Host?.Pacing;
            if (pace != null) o.Append(", pace ").Append(pace.Level).Append(" (kept ").Append(pace.Kept.ToString("F2", CultureInfo.InvariantCulture)).Append(", load ").Append(pace.Load.ToString("F2", CultureInfo.InvariantCulture)).Append(')');
            o.Append(", view ");
            if (v == null) o.Append("none");
            else o.Append("eye ").Append(v.Eye[0].ToString("F1", CultureInfo.InvariantCulture)).Append(',').Append(v.Eye[1].ToString("F1", CultureInfo.InvariantCulture))
                .Append(" at ").Append(v.At != null ? v.At[0].ToString("F1", CultureInfo.InvariantCulture) + "," + v.At[1].ToString("F1", CultureInfo.InvariantCulture) : "?")
                .Append(" half ").Append(v.Half.ToString("F2", CultureInfo.InvariantCulture));
            lock (Census) Census.Add(o.ToString());
        }

        private void Hand(Answer answer)
        {
            _answers.Enqueue(answer);
            _answered.Set();
        }

        // (GC.GetAllocatedBytesForCurrentThread: the worker's own allocations, where the runtime counts them; 0 where it does not, Boehm's Mono)
        private static bool _noThreadBytes;

        private static long ThreadBytes()
        {
            if (_noThreadBytes) return 0;
            try { return GC.GetAllocatedBytesForCurrentThread(); }
            catch (Exception) { _noThreadBytes = true; return 0; }
        }

        // ---- the frame thread -----------------------------------------------------------------------------------------------------------

        /// <summary>Hand an input to the worker; its number (0: none handed, the producer disposed).</summary>
        private int Give(byte kind, byte[] payload)
        {
            if (_disposed) return 0;
            int seq = ++_given;
            lock (_inbox)
            {
                _inbox.Enqueue(new Input { Seq = seq, Kind = kind, Payload = payload });
                Monitor.Pulse(_inbox);
            }
            _sentAt = _frameClock.Elapsed.TotalMilliseconds;
            return seq;
        }

        public int Pump()
        {
            int statuses = 0;
            while (_answers.TryDequeue(out Answer answer))
            {
                if (answer.WarmUp != null)
                {
                    WarmedUp = answer.WarmUp;
                    WarmUpMs = answer.WarmUpMs;
                    Debug.Log("[csharp] warm-up before the first bout: " + WarmUpLine());
                }
                int sentIndex = -1;
                foreach (Packet p in answer.Packets)
                {
                    Tap?.Invoke(p.Kind, p.Payload, p.Length);
                    bool answered = _in.Apply(p.Kind, p.Payload, p.Length, p.Sound, p.Loose);
                    // (read whole by Apply: LiveJsFrames copies a frame into its own store and a status into its fields, HacsAudio a sound into text)
                    p.Loose?.Release();
                    if (p.Lent && Tap == null) _payloads.Add(p.Payload);
                    if (!answered) continue;
                    statuses++;
                    RoundTripMs = _frameClock.Elapsed.TotalMilliseconds - _sentAt;
                    LiveStatus status = Frames?.Status;
                    bool cut = status != null && (status.Flags & LiveStatus.FlagCut) != 0;
                    if (cut) Cuts++;
                    // (the bout before's, answering an input given before this bout's start: none of this bout's session)
                    if (answer.Seq < _boutSeq) continue;
                    // (status 0 answers the start, status k the tick k-1)
                    if (_statuses > 0 && _statuses - 1 < _sent.Count && status != null)
                    {
                        SentTick t = _sent[_statuses - 1];
                        t.Steps = status.Steps;
                        t.Cut = cut;
                        t.Hash = status.HashText;
                        _sent[_statuses - 1] = t;
                        sentIndex = _statuses - 1;
                    }
                    _statuses++;
                }
                // (the bout's own answer to its start: the place's soft ground and fires, on the frames that start made)
                if (answer.PlaceFx != null && answer.Seq >= _boutSeq && Frames != null) { Frames.PlaceFx = answer.PlaceFx; Frames.WeatherKey = answer.WeatherKey; Frames.PlaceKey = answer.PlaceKey; }
                if (answer.PortFailure != null)
                {
                    _in.Fail(answer.PortFailure);
                    _in.Outstanding = 0;
                }
                else if (answer.Tick)
                {
                    TickMs.Add((float)answer.Ms);
                    if (sentIndex >= 0)
                    {
                        SentTick t = _sent[sentIndex];
                        t.Ms = answer.Ms;
                        t.Gc = answer.Collections;
                        _sent[sentIndex] = t;
                    }
                    if (answer.Bytes >= 0) TickBytes.Add(answer.Bytes);
                    else Collected++;
                    BytesMeasure = answer.BytesOwn ? "the worker's own allocations" : "the heap's growth over the tick (any thread's)";
                }
            }
            if (_workerEnded && !_disposed && Failure == null) _in.Fail("csharp: the sim's worker ended");
            return statuses;
        }

        public void StartBout(string json)
        {
            Owed = 0;
            _startJson = json;
            _sent.Clear();
            _statuses = 0;
            _in.Sent();
            _boutSeq = Give(LivePackets.Start, Encoding.UTF8.GetBytes(json));
        }

        public bool Tick(double dt, double speed, double realNow, int flags = 0, string json = null)
        {
            Owed += dt;
            if (InFlight || Exited || Frames == null) return false;
            byte[] text = json != null ? Encoding.UTF8.GetBytes(json) : null;
            // (an array of its own: the worker's once given, never written here again)
            var payload = new byte[8 + 8 + 8 + 1 + (text?.Length ?? 0)];
            int at = 0;
            WriteF64(payload, ref at, Owed);
            WriteF64(payload, ref at, speed);
            WriteF64(payload, ref at, realNow);
            payload[at++] = (byte)flags;
            if (text != null) Array.Copy(text, 0, payload, at, text.Length);
            if (KeepSession || _sent.Count < MostSentInPlay) _sent.Add(new SentTick { Dt = Owed, Speed = speed, RealNow = realNow, Flags = flags, Json = json });
            Owed = 0;
            _in.Sent();
            Ticks++;
            Give(LivePackets.Tick, payload);
            return true;
        }

        public void StopBout() => Give(LivePackets.Stop, Array.Empty<byte>());

        /// <summary>Wait (up to <paramref name="timeoutMs"/>) for the start or tick in flight to be answered, applying what comes. False on a timeout.</summary>
        public bool WaitStatus(int timeoutMs) => Wait(timeoutMs, () => !InFlight);

        public bool WaitHello(int timeoutMs) => Wait(timeoutMs, () => HelloCame);

        public string WaitRecording(int timeoutMs)
        {
            Wait(timeoutMs, () => Frames?.Recording != null);
            return Frames?.Recording;
        }

        private bool Wait(int timeoutMs, Func<bool> done)
        {
            var wait = Stopwatch.StartNew();
            for (;;)
            {
                Pump();
                if (done()) return true;
                if (Exited) { Pump(); return done(); }
                long left = timeoutMs - wait.ElapsedMilliseconds;
                if (left <= 0) return false;
                _answered.WaitOne((int)Math.Min(left, 50));
            }
        }

        /// <summary>
        /// The bout's input as sent, in the sessions' form (Tools~/live/sessions: `start`, `ticks`), each tick with what it sent (dt, speed, the
        /// player's clock, flags, the keys form's JSON) and what its status said (steps, cut, worldHash): Tools~/live/replay-ticks.mjs gives the
        /// same ticks to the sidecar and compares every status. Each tick also says what it cost the worker (`ms`) and the collections during it
        /// (`gc`), the machine's, which replay-ticks.mjs does not read. Null before a start.
        /// </summary>
        public string SessionJson()
        {
            if (_startJson == null || !KeepSession && _sent.Count >= MostSentInPlay) return null;
            var text = new StringBuilder("{\"start\":").Append(_startJson).Append(",\"ticks\":[");
            for (int i = 0; i < _sent.Count; i++)
            {
                SentTick t = _sent[i];
                if (i > 0) text.Append(',');
                text.Append("{\"dt\":").Append(JsJson.NumberText(t.Dt)).Append(",\"speed\":").Append(JsJson.NumberText(t.Speed)).Append(",\"realNow\":").Append(JsJson.NumberText(t.RealNow))
                    .Append(",\"flags\":").Append(t.Flags).Append(",\"json\":").Append(t.Json ?? "null")
                    .Append(",\"steps\":").Append(t.Steps).Append(",\"cut\":").Append(t.Cut ? "true" : "false").Append(",\"hash\":").Append(t.Hash == null ? "null" : "\"" + t.Hash + "\"")
                    .Append(",\"ms\":").Append(JsJson.NumberText(Math.Round(t.Ms, 3))).Append(",\"gc\":").Append(t.Gc).Append('}');
            }
            return text.Append("]}").ToString();
        }

        /// <summary>The warm-up in words: its steps, ticks and wall time, the packets it dropped, whether its time stopped it, its error ("none" with none).</summary>
        public string WarmUpLine()
        {
            LiveWarmUp w = WarmedUp;
            if (w == null) return "none";
            return w.Steps + " steps in " + w.Ticks + " ticks, " + WarmUpMs.ToString("F1", CultureInfo.InvariantCulture) + " ms, " + w.Packets + " packets dropped"
                + (w.Stopped ? ", stopped at its time" : "") + (w.Error != null ? "; its error: " + w.Error.Split('\n')[0] : "");
        }

        /// <summary>The bout's first tick that stepped: its index, its time on the worker, its steps, and whether the budget cut it (null before one).</summary>
        public string FirstSteppingTick()
        {
            for (int i = 0; i < _sent.Count; i++)
                if (_sent[i].Steps > 0)
                    return "tick " + i + ": " + _sent[i].Ms.ToString("F2", CultureInfo.InvariantCulture) + " ms, " + _sent[i].Steps + " steps, " + (_sent[i].Cut ? "cut by the budget" : "not cut");
            return null;
        }

        private static void WriteF64(byte[] into, ref int at, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            for (int k = 0; k < 8; k++) into[at++] = (byte)(bits >> (8 * k));
        }

        /// <summary>The worker stopped: told to end, its tick in hand finished (waited for up to <see cref="StopWaitMs"/>), the answers not applied dropped. Idempotent.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Unregister(this);
            lock (_inbox)
            {
                _stopping = true;
                _inbox.Clear();
                Monitor.PulseAll(_inbox);
            }
            if (Thread.CurrentThread != _worker && _worker.IsAlive && !_worker.Join(StopWaitMs))
                Debug.LogWarning("[csharp] the sim's worker did not stop in " + StopWaitMs + " ms (a tick still stepping); it is a background thread and ends with the process");
            while (_answers.TryDequeue(out _)) { }
        }

        /// <summary>How long <see cref="Dispose"/> waits for the worker's tick in hand (ms).</summary>
        public const int StopWaitMs = 5000;

        // ---- every worker this process started, stopped by the hooks (leaving Play, a domain reload, quitting), as LiveSim's sidecars ----

        private static readonly List<CSharpSim> Alive = new List<CSharpSim>();

        /// <summary>The C# producers whose worker runs now.</summary>
        public static int Running { get { lock (Alive) return Alive.Count; } }

        private static void Register(CSharpSim sim) { lock (Alive) Alive.Add(sim); }

        private static void Unregister(CSharpSim sim) { lock (Alive) Alive.Remove(sim); }

        /// <summary>Stop every worker.</summary>
        public static void StopAll()
        {
            CSharpSim[] all;
            lock (Alive) all = Alive.ToArray();
            foreach (CSharpSim sim in all) sim.Dispose();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookQuit()
        {
            Application.quitting -= StopAll;
            Application.quitting += StopAll;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void HookEditor()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += StopAll;
            UnityEditor.EditorApplication.quitting += StopAll;
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) StopAll();
            };
        }
#endif
    }
}
