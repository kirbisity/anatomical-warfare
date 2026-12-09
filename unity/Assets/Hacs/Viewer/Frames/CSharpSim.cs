using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A live fight stepped by the C# simulation in this process (slice B4, the swap): the sidecar's place taken with no Node. It owns a
    /// <see cref="LiveHost"/> (Core/Game/Host: livesim.mjs in C#, over SimHost, HostPad and the C# frame records), hands it the input packets the
    /// sidecar would get (a start's JSON; a tick's dt, speed, the player's clock, its flags and the keys form's JSON; a stop) and applies what it
    /// answers to the bout's <see cref="LiveJsFrames"/> through <see cref="LiveReceiver"/>, as <see cref="LiveSim"/> applies the sidecar's. A tick is
    /// stepped where it is sent, on the main thread, so it is answered before <see cref="Tick"/> returns; <see cref="Pump"/> applies the answer.
    /// <para>The clock: SimHost reads it only for SIM_WORKER.budgetMs (a tick's stepping past 45 ms drops the time left). Here it is a
    /// <see cref="Stopwatch"/> in ms, performance.now's twin (monotonic, read inside the tick after each step); clock-free (a proof's run, the twin)
    /// it reads 0, so no tick is ever cut and the steps hang on the input alone.</para>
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
                    return _data ??= new LiveHostData(name => File.ReadAllText(Path.Combine(DataDir, name)), PackFile);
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

        private struct Packet { public byte Kind; public byte[] Payload; public int Length; }

        private readonly LiveReceiver _in = new LiveReceiver { Name = "csharp" };
        private readonly Queue<Packet> _queue = new Queue<Packet>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly byte[] _out = new byte[1 << 12];
        private LiveHost _host;
        private bool _disposed;

        /// <summary>Each packet as it is applied, its kind, payload and length (main thread; the twin's); null: none.</summary>
        public Action<byte, byte[], int> Tap;
        public bool ClockFree { get; }

        // ---- what a tick costs on this thread (the sim steps on the frame's thread now) ----

        /// <summary>Each tick's time (ms) in <see cref="LiveHost.Receive"/>, the managed heap's growth over it (bytes; a tick in which it shrank, a
        /// collection inside, is left out and counted in <see cref="Collected"/>), and the ticks the budget cut (their status' flag).</summary>
        public readonly List<float> TickMs = new List<float>();
        public readonly List<long> TickBytes = new List<long>();
        public int Collected { get; private set; }
        public int Cuts { get; private set; }

        // ---- the input as sent and what each status said, for the JS to fight again (Tools~/live/replay-ticks.mjs) ----

        private struct SentTick { public double Dt, Speed, RealNow; public int Flags; public string Json; public int Steps; public bool Cut; public string Hash; }
        private string _startJson;
        private readonly List<SentTick> _sent = new List<SentTick>();
        private int _statuses;

        public CSharpSim(bool clockFree = false)
        {
            ClockFree = clockFree;
            Func<double> clock = clockFree ? (Func<double>)(() => 0) : () => _clock.Elapsed.TotalMilliseconds;
            _host = new LiveHost(Data, clock, (kind, payload, length) => _queue.Enqueue(new Packet { Kind = kind, Payload = payload, Length = length }));
            // (the status' memory: the managed heap, the C# producer having no process of its own)
            _host.MemoryMb = () => GC.GetTotalMemory(false) / 1048576.0;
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
        public bool Exited => _disposed;
        public double RoundTripMs { get; private set; }
        public int Ticks { get; private set; }

        public int Pump()
        {
            int statuses = 0;
            while (_queue.Count > 0)
            {
                Packet p = _queue.Dequeue();
                Tap?.Invoke(p.Kind, p.Payload, p.Length);
                if (!_in.Apply(p.Kind, p.Payload, p.Length)) continue;
                statuses++;
                LiveStatus status = Frames?.Status;
                bool cut = status != null && (status.Flags & LiveStatus.FlagCut) != 0;
                if (cut) Cuts++;
                // (status 0 answers the start, status k the tick k-1)
                if (_statuses > 0 && _statuses - 1 < _sent.Count && status != null)
                {
                    SentTick t = _sent[_statuses - 1];
                    t.Steps = status.Steps;
                    t.Cut = cut;
                    t.Hash = status.HashText;
                    _sent[_statuses - 1] = t;
                }
                _statuses++;
            }
            return statuses;
        }

        private void Send(byte kind, byte[] payload, int length)
        {
            if (_disposed) return;
            double at = _clock.Elapsed.TotalMilliseconds;
            long heap = kind == LivePackets.Tick ? GC.GetTotalMemory(false) : 0;
            try
            {
                _host.Receive(kind, payload, length);
                if (kind == LivePackets.Tick)
                {
                    TickMs.Add((float)(_clock.Elapsed.TotalMilliseconds - at));
                    long grew = GC.GetTotalMemory(false) - heap;
                    if (grew >= 0) TickBytes.Add(grew);
                    else Collected++;
                }
            }
            catch (Exception e)
            {
                // (the host answers the source's errors itself; what reaches here is the port's own stop, a NotPortedException among them)
                _in.Fail("csharp: " + LivePackets.Name(kind) + ": " + e);
                _in.Outstanding = 0;
            }
            RoundTripMs = _clock.Elapsed.TotalMilliseconds - at;
        }

        public void StartBout(string json)
        {
            Owed = 0;
            _startJson = json;
            _sent.Clear();
            _statuses = 0;
            byte[] text = Encoding.UTF8.GetBytes(json);
            _in.Sent();
            Send(LivePackets.Start, text, text.Length);
        }

        public bool Tick(double dt, double speed, double realNow, int flags = 0, string json = null)
        {
            Owed += dt;
            if (InFlight || Exited || Frames == null) return false;
            byte[] text = json != null ? Encoding.UTF8.GetBytes(json) : null;
            int length = 8 + 8 + 8 + 1 + (text?.Length ?? 0);
            byte[] payload = length <= _out.Length ? _out : new byte[length];
            int at = 0;
            WriteF64(payload, ref at, Owed);
            WriteF64(payload, ref at, speed);
            WriteF64(payload, ref at, realNow);
            payload[at++] = (byte)flags;
            if (text != null) { Array.Copy(text, 0, payload, at, text.Length); at += text.Length; }
            _sent.Add(new SentTick { Dt = Owed, Speed = speed, RealNow = realNow, Flags = flags, Json = json });
            Owed = 0;
            _in.Sent();
            Ticks++;
            Send(LivePackets.Tick, payload, at);
            return true;
        }

        public void StopBout() => Send(LivePackets.Stop, Array.Empty<byte>(), 0);

        public bool WaitStatus(int timeoutMs)
        {
            Pump();
            return !InFlight;
        }

        public bool WaitHello(int timeoutMs)
        {
            Pump();
            return HelloCame;
        }

        /// <summary>
        /// The bout's input as sent, in the sessions' form (Tools~/live/sessions: `start`, `ticks`), each tick with what it sent (dt, speed, the
        /// player's clock, flags, the keys form's JSON) and what its status said (steps, cut, worldHash): Tools~/live/replay-ticks.mjs gives the
        /// same ticks to the sidecar and compares every status. Null before a start.
        /// </summary>
        public string SessionJson()
        {
            if (_startJson == null) return null;
            var text = new StringBuilder("{\"start\":").Append(_startJson).Append(",\"ticks\":[");
            for (int i = 0; i < _sent.Count; i++)
            {
                SentTick t = _sent[i];
                if (i > 0) text.Append(',');
                text.Append("{\"dt\":").Append(JsJson.NumberText(t.Dt)).Append(",\"speed\":").Append(JsJson.NumberText(t.Speed)).Append(",\"realNow\":").Append(JsJson.NumberText(t.RealNow))
                    .Append(",\"flags\":").Append(t.Flags).Append(",\"json\":").Append(t.Json ?? "null")
                    .Append(",\"steps\":").Append(t.Steps).Append(",\"cut\":").Append(t.Cut ? "true" : "false").Append(",\"hash\":").Append(t.Hash == null ? "null" : "\"" + t.Hash + "\"").Append('}');
            }
            return text.Append("]}").ToString();
        }

        public string WaitRecording(int timeoutMs)
        {
            Pump();
            return Frames?.Recording;
        }

        private static void WriteF64(byte[] into, ref int at, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            for (int k = 0; k < 8; k++) into[at++] = (byte)(bits >> (8 * k));
        }

        public void Dispose()
        {
            _disposed = true;
            _host = null;
            _queue.Clear();
        }
    }
}
