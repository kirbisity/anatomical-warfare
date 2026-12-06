using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer
{
    /// <summary>
    /// The live sidecar's process (slice LS2, route B): the game's own JS simulation (unity/Tools~/live/livesim.mjs) in a Node 22 child process, its
    /// packets on stdio (PROTOCOL.md). This side owns the process's whole life:
    /// <list type="bullet">
    /// <item>spawned with binary stdin and stdout, stderr to a log file; on Windows put in a job object that kills it when this process ends, however
    /// it ends (the sidecar also exits by itself when its stdin reaches EOF);</item>
    /// <item>a reader thread frames the stdout bytes into packets and queues them; <see cref="Pump"/> applies them on the main thread (to the bout's
    /// <see cref="LiveJsFrames"/>);</item>
    /// <item>one tick in flight (simhost.js): <see cref="Tick"/> sends a tick when the last one's status has come back, the seconds between summed into it;</item>
    /// <item>killed by <see cref="Dispose"/>, and by the hooks: leaving Play, a domain reload, quitting (<see cref="KillAll"/>); the process ids are kept
    /// in the editor's session so that one left by a reload that skipped the hooks is killed when scripts load again. No node.exe is left behind.</item>
    /// </list>
    /// Errors (the sidecar's error packets, its exit, a bad packet) are surfaced in <see cref="Failure"/> and logged.
    /// </summary>
    public sealed class LiveSim : IDisposable
    {
        public const byte Start = 0x01, TickKind = 0x02, Stop = 0x03;
        public const int ProtocolVersion = 1;

        /// <summary>Where a player build carries the sidecar (slice LS7): StreamingAssets/sidecar holds node.exe and the sidecar's scripts with what they import (src/, Tools/). The editor has none, so it keeps the project's own.</summary>
        public static string BundleDir => Path.Combine(Application.streamingAssetsPath, "sidecar");

        /// <summary>The Node to run: HACS_NODE if set, else the player's own (StreamingAssets/sidecar/node.exe), else the pinned install, else node on the PATH.</summary>
        public static string NodePath
        {
            get
            {
                string given = Environment.GetEnvironmentVariable("HACS_NODE");
                if (!string.IsNullOrEmpty(given)) return given;
                string bundled = Path.Combine(BundleDir, "node.exe");
                if (File.Exists(bundled)) return bundled;
                const string pinned = "C:/Program Files/nodejs/node.exe";
                return File.Exists(pinned) ? pinned : "node";
            }
        }

        /// <summary>The sidecar's script: the player's copy (StreamingAssets/sidecar/unity/Tools/live; the build drops the ~ a folder of Assets cannot carry), else the project's Tools~/live/livesim.mjs.</summary>
        public static string ScriptPath
        {
            get
            {
                string bundled = Path.Combine(BundleDir, "unity", "Tools", "live", "livesim.mjs");
                if (File.Exists(bundled)) return Path.GetFullPath(bundled);
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools~", "live", "livesim.mjs"));
            }
        }

        private readonly Process _process;
        private readonly Stream _stdin;
        private readonly Thread _reader;
        private readonly ConcurrentQueue<Packet> _queue = new ConcurrentQueue<Packet>();
        private readonly AutoResetEvent _arrived = new AutoResetEvent(false);
        private readonly StreamWriter _log;
        private readonly object _logLock = new object();
        private readonly byte[] _out = new byte[1 << 12];
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private volatile bool _ended;
        private bool _disposed;
        private double _sentAt;

        private struct Packet { public byte Kind; public byte[] Payload; public int Length; }

        /// <summary>The process's id (for the orphan checks).</summary>
        public int Pid { get; }
        /// <summary>The hello: protocol and HRPL versions, the source's load time, Node's and V8's versions (null until it has come).</summary>
        public string NodeVersion { get; private set; }
        public string V8Version { get; private set; }
        public int Protocol { get; private set; }
        public int HrplVersion { get; private set; }
        public double LoadMs { get; private set; }
        public bool HelloCame { get; private set; }
        /// <summary>The page's key map for the HUD (LS4: the hello's JSON tail, pad.mjs keyMap): { attacks: [{ key, move, label, kind }], others: [{ key, label, what }], guardTap }.</summary>
        public string KeyMapJson { get; private set; }
        /// <summary>The bout being fought (null before the first start's ready). A new start makes a new one.</summary>
        public LiveJsFrames Frames { get; private set; }
        /// <summary>The bout before, once a start has ended it (its recording comes before the new bout's ready).</summary>
        public LiveJsFrames Ended { get; private set; }
        /// <summary>A start or a tick is out, its status not yet back.</summary>
        public bool InFlight => _outstanding > 0;
        /// <summary>
        /// The tick flag 2 (PROTOCOL.md): the sidecar's budget does not cut the tick. The budget (simworker.js, 45 ms of the wall clock a tick) keeps a
        /// played fight's frames coming; off the frame loop, where each tick is waited for (EditMode: a scripted session), it only made the step count
        /// hang on the machine's load (V3c: the key session's first tick takes 32 ms alone and was cut under other work, 751 steps for 752).
        /// So: on outside play mode, off in it.
        /// </summary>
        public bool WholeTicks { get; set; } = !Application.isPlaying;
        public const int WholeFlag = 2;
        private int _outstanding;
        private readonly byte[] _head = new byte[5];
        /// <summary>Seconds owed: frames' time summed while a tick was in flight, sent with the next one.</summary>
        public double Owed { get; private set; }
        /// <summary>The last error: the sidecar's (an error packet), its exit, or this side's; null while all is well.</summary>
        public string Failure { get; private set; }
        public bool Exited
        {
            get
            {
                if (_ended || _disposed) return true;
                try { return _process.HasExited; } catch (Exception) { return true; }
            }
        }
        /// <summary>The last round trip (ms): a tick sent to its status applied by <see cref="Pump"/>; and the ticks sent.</summary>
        public double RoundTripMs { get; private set; }
        public int Ticks { get; private set; }
        /// <summary>The log of the sidecar's stderr.</summary>
        public string LogPath { get; }

        public LiveSim(string logPath = null)
        {
            string script = ScriptPath;
            if (!File.Exists(script)) throw new FileNotFoundException("the live sidecar's script is not there", script);
            LogPath = logPath ?? Path.Combine(Path.GetTempPath(), "hacs-livesim.log");
            _log = new StreamWriter(new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
            var start = new ProcessStartInfo(NodePath, "\"" + script + "\"")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(script),
            };
            _process = new Process { StartInfo = start, EnableRaisingEvents = true };
            _process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (_logLock) { try { _log.WriteLine(e.Data); } catch (ObjectDisposedException) { } } };
            _process.Exited += (_, __) => { _ended = true; _arrived.Set(); };
            if (!_process.Start()) throw new InvalidOperationException("the live sidecar did not start: " + NodePath);
            Pid = _process.Id;
            Register(this);
            KillWithThisProcess(_process);
            _process.BeginErrorReadLine();
            _stdin = _process.StandardInput.BaseStream;
            Stream stdout = _process.StandardOutput.BaseStream;
            _reader = new Thread(() => Read(stdout)) { IsBackground = true, Name = "HACS live sidecar reader" };
            _reader.Start();
        }

        // ---- the reader thread: stdout's bytes into packets

        private void Read(Stream stdout)
        {
            var head = new byte[5];
            try
            {
                for (;;)
                {
                    if (!Fill(stdout, head, 5)) break;
                    int length = (int)(head[0] | (head[1] << 8) | (head[2] << 16) | ((uint)head[3] << 24)) - 1;
                    if (length < 0 || length > 1 << 28) throw new InvalidDataException("live: a packet of length " + (length + 1));
                    var payload = new byte[length];
                    if (!Fill(stdout, payload, length)) break;
                    _queue.Enqueue(new Packet { Kind = head[4], Payload = payload, Length = length });
                    _arrived.Set();
                }
            }
            catch (Exception e) when (!(e is ThreadAbortException))
            {
                if (!_disposed) _queue.Enqueue(new Packet { Kind = LiveJsFrames.Error, Payload = Encoding.UTF8.GetBytes("live: the reader: " + e.Message), Length = -1 });
            }
            _ended = true;
            _arrived.Set();
        }

        private static bool Fill(Stream stream, byte[] into, int count)
        {
            int at = 0;
            while (at < count)
            {
                int read = stream.Read(into, at, count - at);
                if (read <= 0) return false;
                at += read;
            }
            return true;
        }

        // ---- the main thread

        /// <summary>Apply every packet that has come, in order. Returns the statuses among them.</summary>
        public int Pump()
        {
            int statuses = 0;
            while (_queue.TryDequeue(out Packet p))
            {
                int length = p.Length < 0 ? p.Payload.Length : p.Length;
                try
                {
                    switch (p.Kind)
                    {
                        case LiveJsFrames.Hello:
                        {
                            var c = new HrplCursor(p.Payload);
                            Protocol = c.U16();
                            HrplVersion = c.U16();
                            LoadMs = c.F64();
                            NodeVersion = c.Str();
                            V8Version = c.Str();
                            KeyMapJson = c.At < length ? Encoding.UTF8.GetString(p.Payload, c.At, length - c.At) : null;
                            HelloCame = true;
                            if (Protocol != ProtocolVersion || HrplVersion != RecordedJsFrames.Version) Fail("live: the sidecar speaks protocol " + Protocol + " and HRPL " + HrplVersion + ", this side " + ProtocolVersion + " and " + RecordedJsFrames.Version);
                            break;
                        }
                        case LiveJsFrames.Ready:
                            if (Frames != null) Ended = Frames;
                            Frames = new LiveJsFrames();
                            Frames.Apply(p.Kind, p.Payload, length);
                            break;
                        case LiveJsFrames.RecordingKind:
                            (Frames ?? Ended).Recording = Encoding.UTF8.GetString(p.Payload, 0, length);
                            break;
                        case LiveJsFrames.Error:
                        {
                            string text = Encoding.UTF8.GetString(p.Payload, 0, length);
                            if (Frames != null) Frames.Failure = text;
                            // (a start's or a tick's error ends that bout: its status will not come. An action's does not: its tick goes on, as simworker.js's)
                            if (!text.StartsWith("livesim: action ", StringComparison.Ordinal)) _outstanding = Math.Max(0, _outstanding - 1);
                            Fail(text);
                            break;
                        }
                        default:
                            if (Frames == null) throw new InvalidDataException("live: packet 0x" + p.Kind.ToString("x2") + " before a bout's ready");
                            if (Frames.Apply(p.Kind, p.Payload, length))
                            {
                                statuses++;
                                _outstanding = Math.Max(0, _outstanding - 1);
                                RoundTripMs = _clock.Elapsed.TotalMilliseconds - _sentAt;
                            }
                            break;
                    }
                }
                catch (Exception e)
                {
                    Fail("live: packet 0x" + p.Kind.ToString("x2") + ": " + e);
                }
            }
            if (Exited && Failure == null && !_disposed) Fail("live: the sidecar exited (code " + SafeExitCode() + "); its log: " + LogPath);
            return statuses;
        }

        private string SafeExitCode()
        {
            try { return _process.HasExited ? _process.ExitCode.ToString() : "still running"; } catch (Exception) { return "?"; }
        }

        private void Fail(string text)
        {
            Failure = text;
            Debug.LogError("[live] " + text);
        }

        /// <summary>Start a bout (PROTOCOL.md start): <paramref name="json"/> as `{ fight: 'duel-sengoku', seed }`. The answer (ready, header, frame 0, status) comes to <see cref="Frames"/>.</summary>
        public void StartBout(string json)
        {
            Owed = 0;
            byte[] text = Encoding.UTF8.GetBytes(json);
            Send(Start, text, 0, text.Length);
            _outstanding++;
        }

        /// <summary>A named fight, e.g. "duel-sengoku", at <paramref name="seed"/> (null: the fight's own).</summary>
        public void StartBout(string fight, int? seed) => StartBout("{\"fight\":\"" + fight + "\"" + (seed.HasValue ? ",\"seed\":" + seed.Value : "") + "}");

        /// <summary>
        /// A frame's real seconds: sent as a tick (PROTOCOL.md tick: dt, speed, realNow, flags, the JSON if any) if none is in flight, else owed and sent
        /// with the next. Returns true if a tick went out.
        /// </summary>
        public bool Tick(double dt, double speed, double realNow, int flags = 0, string json = null)
        {
            Owed += dt;
            if (InFlight || Exited || Frames == null) return false;
            if (WholeTicks) flags |= WholeFlag;
            int at = 0;
            byte[] o = _out;
            byte[] text = json != null ? Encoding.UTF8.GetBytes(json) : null;
            int length = 8 + 8 + 8 + 1 + (text?.Length ?? 0);
            byte[] payload = length <= o.Length ? o : new byte[length];
            WriteF64(payload, ref at, Owed);
            WriteF64(payload, ref at, speed);
            WriteF64(payload, ref at, realNow);
            payload[at++] = (byte)flags;
            if (text != null) { Array.Copy(text, 0, payload, at, text.Length); at += text.Length; }
            Send(TickKind, payload, 0, at);
            Owed = 0;
            _outstanding++;
            Ticks++;
            return true;
        }

        /// <summary>End the bout (PROTOCOL.md stop): its recording comes back (<see cref="LiveJsFrames.Recording"/>).</summary>
        public void StopBout() => Send(Stop, Array.Empty<byte>(), 0, 0);

        /// <summary>Wait (up to <paramref name="timeoutMs"/>) for the tick or start in flight to be answered, applying what comes. False on a timeout or an exit.</summary>
        public bool WaitStatus(int timeoutMs)
        {
            var wait = Stopwatch.StartNew();
            for (;;)
            {
                Pump();
                if (!InFlight) return true;
                if (Exited) { Pump(); return !InFlight; }
                long left = timeoutMs - wait.ElapsedMilliseconds;
                if (left <= 0) return false;
                _arrived.WaitOne((int)Math.Min(left, 50));
            }
        }

        /// <summary>Wait for the hello (the source loaded, about 0.6 s).</summary>
        public bool WaitHello(int timeoutMs)
        {
            var wait = Stopwatch.StartNew();
            while (!HelloCame)
            {
                Pump();
                if (HelloCame) break;
                if (Exited || wait.ElapsedMilliseconds > timeoutMs) return false;
                _arrived.WaitOne(50);
            }
            return true;
        }

        /// <summary>Wait for the bout before's recording after a <see cref="StopBout"/>.</summary>
        public string WaitRecording(int timeoutMs)
        {
            var wait = Stopwatch.StartNew();
            for (;;)
            {
                Pump();
                if (Frames?.Recording != null) return Frames.Recording;
                if (Exited || wait.ElapsedMilliseconds > timeoutMs) return null;
                _arrived.WaitOne(50);
            }
        }

        private void Send(byte kind, byte[] payload, int offset, int length)
        {
            if (_disposed || Exited) return;
            byte[] head = _head;
            uint size = (uint)length + 1;
            head[0] = (byte)size; head[1] = (byte)(size >> 8); head[2] = (byte)(size >> 16); head[3] = (byte)(size >> 24); head[4] = kind;
            try
            {
                _stdin.Write(head, 0, 5);
                if (length > 0) _stdin.Write(payload, offset, length);
                _stdin.Flush();
                _sentAt = _clock.Elapsed.TotalMilliseconds;
            }
            catch (IOException e) { Fail("live: writing to the sidecar: " + e.Message); }
            catch (ObjectDisposedException e) { Fail("live: writing to the sidecar: " + e.Message); }
        }

        private static void WriteF64(byte[] into, ref int at, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            for (int k = 0; k < 8; k++) into[at++] = (byte)(bits >> (8 * k));
        }

        /// <summary>
        /// Close the sidecar: its stdin closed (it exits by itself), waited for a moment, then killed if it still runs. Idempotent; the process is never
        /// left running.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Unregister(this);
            try { _stdin.Close(); } catch (Exception) { }
            try
            {
                if (!_process.WaitForExit(1500)) { _process.Kill(); _process.WaitForExit(2000); }
            }
            catch (Exception e) { Debug.LogWarning("[live] closing the sidecar " + Pid + ": " + e.Message); }
            try { _process.Dispose(); } catch (Exception) { }
            lock (_logLock) { try { _log.Dispose(); } catch (Exception) { } }
            _arrived.Set();
        }

        // ---- every sidecar this process started, for the hooks

        private static readonly List<LiveSim> Alive = new List<LiveSim>();

        /// <summary>The sidecars running now.</summary>
        public static int Running { get { lock (Alive) return Alive.Count; } }

        private static void Register(LiveSim sim)
        {
            lock (Alive) Alive.Add(sim);
            RememberPids();
        }

        private static void Unregister(LiveSim sim)
        {
            lock (Alive) Alive.Remove(sim);
            RememberPids();
        }

        /// <summary>Close every sidecar (leaving Play, a domain reload, quitting).</summary>
        public static void KillAll()
        {
            LiveSim[] all;
            lock (Alive) all = Alive.ToArray();
            foreach (LiveSim sim in all) sim.Dispose();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookQuit()
        {
            Application.quitting -= KillAll;
            Application.quitting += KillAll;
        }

#if UNITY_EDITOR
        private const string PidsKey = "hacs.live.pids";

        private static void RememberPids()
        {
            var text = new StringBuilder();
            lock (Alive) foreach (LiveSim sim in Alive) text.Append(sim.Pid).Append(' ').Append(StartTicks(sim._process)).Append(';');
            UnityEditor.SessionState.SetString(PidsKey, text.ToString());
        }

        private static long StartTicks(Process p)
        {
            try { return p.StartTime.ToUniversalTime().Ticks; } catch (Exception) { return 0; }
        }

        [UnityEditor.InitializeOnLoadMethod]
        private static void HookEditor()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += KillAll;
            UnityEditor.EditorApplication.quitting += KillAll;
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode || state == UnityEditor.PlayModeStateChange.ExitingEditMode) KillAll();
            };
            // (a sidecar a reload left behind, its hooks skipped: the ids this session kept, still running as the same process)
            string kept = UnityEditor.SessionState.GetString(PidsKey, "");
            if (kept.Length == 0) return;
            foreach (string entry in kept.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = entry.Split(' ');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int pid) || !long.TryParse(parts[1], out long ticks)) continue;
                try
                {
                    using Process p = Process.GetProcessById(pid);
                    if (!p.HasExited && StartTicks(p) == ticks && p.ProcessName.StartsWith("node", StringComparison.OrdinalIgnoreCase))
                    {
                        p.Kill();
                        Debug.LogWarning("[live] killed a sidecar left by a reload (pid " + pid + ")");
                    }
                }
                catch (ArgumentException) { }
                catch (Exception e) { Debug.LogWarning("[live] the sidecar " + pid + " left by a reload: " + e.Message); }
            }
            UnityEditor.SessionState.SetString(PidsKey, "");
        }
#else
        private static void RememberPids() { }
#endif

        // ---- Windows: a job object that kills its processes when the last handle to it closes (this process ending, however it ends)

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private static IntPtr _job;

        private static void KillWithThisProcess(Process process)
        {
            try
            {
                if (_job == IntPtr.Zero)
                {
                    IntPtr job = CreateJobObject(IntPtr.Zero, null);
                    if (job == IntPtr.Zero) return;
                    var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                    info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                    IntPtr block = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.StructureToPtr(info, block, false);
                        if (!SetInformationJobObject(job, 9 /* JobObjectExtendedLimitInformation */, block, (uint)size)) { CloseHandle(job); return; }
                    }
                    finally { Marshal.FreeHGlobal(block); }
                    _job = job;
                }
                if (!AssignProcessToJobObject(_job, process.Handle)) Debug.LogWarning("[live] the sidecar is not in a job object (error " + Marshal.GetLastWin32Error() + "): it still exits when its stdin ends");
            }
            catch (Exception e) { Debug.LogWarning("[live] job object: " + e.Message); }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
#else
        private static void KillWithThisProcess(Process process) { }
#endif
    }
}
