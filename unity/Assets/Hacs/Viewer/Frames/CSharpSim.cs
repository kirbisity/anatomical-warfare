using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hacs.Game.Host;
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

        /// <summary>A file of the game's pack (faces/manifest.json): the player's copy (HACS_Data/Hacs/Pack), else the repository's assets/.</summary>
        public static string PackFile(string path)
        {
            string copied = Path.Combine(Application.dataPath, "Hacs", "Pack", path);
            if (File.Exists(copied)) return File.ReadAllText(copied);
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

        public CSharpSim(bool clockFree = false)
        {
            ClockFree = clockFree;
            Func<double> clock = clockFree ? (Func<double>)(() => 0) : () => _clock.Elapsed.TotalMilliseconds;
            _host = new LiveHost(Data, clock, (kind, payload, length) => _queue.Enqueue(new Packet { Kind = kind, Payload = payload, Length = length }));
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
                if (_in.Apply(p.Kind, p.Payload, p.Length)) statuses++;
            }
            return statuses;
        }

        private void Send(byte kind, byte[] payload, int length)
        {
            if (_disposed) return;
            double at = _clock.Elapsed.TotalMilliseconds;
            try
            {
                _host.Receive(kind, payload, length);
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
