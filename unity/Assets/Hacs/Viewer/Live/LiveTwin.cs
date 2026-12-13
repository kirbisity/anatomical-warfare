using System;
using Hacs.Game.Host;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The debug toggle of slice B4: both producers on one input stream. Every start, tick and stop goes to the JS sidecar (<see cref="LiveSim"/>,
    /// <c>--clock-free</c>) and to the C# (<see cref="CSharpSim"/>, clock-free) alike, the sidecar waited for after each (lockstep), and the two packet
    /// streams compared as they come by <see cref="LivePackets.Comparable"/> (byte for byte, but for what that rule names as the machine's or the
    /// encoding's). The viewer is shown the C#'s bout. The first difference is kept (<see cref="FirstDifference"/>) and logged; the run goes on.
    /// Clock-free because a budget cut is each machine's load, not the port's: it would part the two by it.
    /// </summary>
    public sealed class LiveTwin : ILiveHost
    {
        private readonly LiveSim _node;
        private readonly CSharpSim _cs;
        // (the pairing and its rule live in Core, LivePackets.cs LivePacketPairs, proven in dotnet: LivePacketPairsTests)
        private readonly LivePacketPairs _pairs = new LivePacketPairs("node", "csharp");
        private const int WaitMs = 15000;
        private int _answers;

        /// <summary>The first packet that differs: where, which kind, the first byte apart, or a packet one sent more (null while none has).</summary>
        public string FirstDifference => _pairs.FirstDifference;
        /// <summary>Packets compared, statuses among them, and differences found (a packet one producer sent more is one).</summary>
        public int Compared => _pairs.Compared;
        public int StatusesCompared => _pairs.StatusesCompared;
        public int Differences => _pairs.Differences;
        /// <summary>Pairs of a packet kind compared.</summary>
        public int ComparedOf(byte kind) => _pairs.ComparedOf(kind);
        /// <summary>The first difference is not logged as an error (a test that parts the two on purpose; the count and the name are kept).</summary>
        public bool Quiet;
        public LiveSim Node => _node;
        public CSharpSim CSharp => _cs;

        public LiveTwin(string logPath)
        {
            _node = new LiveSim(logPath, clockFree: true);
            _cs = new CSharpSim(clockFree: true, wireVersion: RecordedJsFrames.Version);
            _pairs.OnDifference = what => { if (_pairs.Differences == 1 && !Quiet) Debug.LogError("[twin] the producers part: " + what); };
            _node.Tap = _pairs.Left;
            _cs.Tap = _pairs.Right;
            _node.WaitHello(WaitMs);
            _cs.WaitHello(WaitMs);
            _node.Pump();
            _cs.Pump();
            _pairs.Settle("the hello");
        }

        public string Producer => "twin";
        public int Pid => _node.Pid;
        public string NodeVersion => _node.NodeVersion;
        public string V8Version => _node.V8Version;
        public double LoadMs => _node.LoadMs;
        public string KeyMapJson => _cs.KeyMapJson;
        public bool HelloCame => _cs.HelloCame && _node.HelloCame;
        public LiveJsFrames Frames => _cs.Frames;
        public LiveJsFrames Ended => _cs.Ended;
        public bool InFlight => _cs.InFlight || _node.InFlight;
        public double Owed => _cs.Owed;
        public string Failure => _cs.Failure ?? _node.Failure;
        public bool Exited => _cs.Exited || _node.Exited;
        public double RoundTripMs => Math.Max(_cs.RoundTripMs, _node.RoundTripMs);
        public int Ticks => _cs.Ticks;

        public int Pump()
        {
            _node.Pump();
            int statuses = _cs.Pump();
            Compare();
            return statuses;
        }

        public void StartBout(string json)
        {
            _node.StartBout(json);
            _cs.StartBout(json);
            Lockstep();
        }

        public bool Tick(double dt, double speed, double realNow, int flags = 0, string json = null)
        {
            // (slice B4b: the C# answers on its worker, so a tick given to one producer alone, out of the twin, is answered before the next goes to both)
            _cs.WaitStatus(WaitMs);
            bool node = _node.Tick(dt, speed, realNow, flags, json);
            bool cs = _cs.Tick(dt, speed, realNow, flags, json);
            if (node != cs) Differ("a tick went to one producer and not the other (node " + node + ", csharp " + cs + ")");
            Lockstep();
            return cs;
        }

        public void StopBout()
        {
            _node.StopBout();
            _cs.StopBout();
            _node.WaitRecording(WaitMs);
            _cs.WaitRecording(WaitMs);
            _node.Pump();
            _cs.Pump();
            _pairs.Settle("the stop");
        }

        // (one tick in flight on each, answered before the next goes: the two streams stay in step. Both are waited for: the sidecar in its
        // process, the C# on its worker, slice B4b)
        private void Lockstep()
        {
            if (!_node.WaitStatus(WaitMs) && _node.Failure == null) Differ("the sidecar did not answer in " + WaitMs + " ms");
            if (!_cs.WaitStatus(WaitMs) && _cs.Failure == null) Differ("the C# did not answer in " + WaitMs + " ms");
            _node.Pump();
            _cs.Pump();
            // (both answers are whole now: a packet left on one side is one sent more)
            _pairs.Settle("answer " + _answers++);
        }

        public bool WaitStatus(int timeoutMs)
        {
            bool done = _node.WaitStatus(timeoutMs) & _cs.WaitStatus(timeoutMs);
            Compare();
            return done;
        }

        public bool WaitHello(int timeoutMs) => _node.WaitHello(timeoutMs) & _cs.WaitHello(timeoutMs);

        public string WaitRecording(int timeoutMs)
        {
            _node.WaitRecording(timeoutMs);
            string recording = _cs.WaitRecording(timeoutMs);
            Compare();
            return recording;
        }

        private void Compare() => _pairs.Compare();

        private void Differ(string what) => _pairs.Differ(what);

        public void Dispose()
        {
            _cs.Dispose();
            _node.Dispose();
        }
    }
}
