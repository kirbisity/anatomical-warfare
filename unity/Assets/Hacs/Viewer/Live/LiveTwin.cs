using System;
using System.Collections.Generic;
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
        private struct Packet { public byte Kind; public byte[] Bytes; }

        private readonly LiveSim _node;
        private readonly CSharpSim _cs;
        private readonly List<Packet> _nodeOut = new List<Packet>(), _csOut = new List<Packet>();
        private const int WaitMs = 15000;

        /// <summary>The first packet that differs: where, which kind, the first byte apart (null while none has).</summary>
        public string FirstDifference { get; private set; }
        /// <summary>Packets compared, statuses among them, and differences found.</summary>
        public int Compared { get; private set; }
        public int StatusesCompared { get; private set; }
        public int Differences { get; private set; }
        public LiveSim Node => _node;
        public CSharpSim CSharp => _cs;

        public LiveTwin(string logPath)
        {
            _node = new LiveSim(logPath, clockFree: true);
            _cs = new CSharpSim(clockFree: true);
            _node.Tap = (kind, payload, length) => _nodeOut.Add(new Packet { Kind = kind, Bytes = LivePackets.Comparable(kind, payload, length) });
            _cs.Tap = (kind, payload, length) => _csOut.Add(new Packet { Kind = kind, Bytes = LivePackets.Comparable(kind, payload, length) });
            _node.WaitHello(WaitMs);
            _cs.WaitHello(WaitMs);
            Compare();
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
            Pump();
        }

        // (one tick in flight on each, answered before the next goes: the two streams stay in step)
        private void Lockstep()
        {
            if (!_node.WaitStatus(WaitMs) && _node.Failure == null) Differ("the sidecar did not answer in " + WaitMs + " ms");
            Pump();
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

        /// <summary>The packets both have sent, in pairs, in order; the rest kept for the next call.</summary>
        private void Compare()
        {
            int n = Math.Min(_nodeOut.Count, _csOut.Count);
            for (int i = 0; i < n; i++)
            {
                Packet a = _nodeOut[i], b = _csOut[i];
                Compared++;
                if (a.Kind == LivePackets.Status) StatusesCompared++;
                if (a.Kind != b.Kind) { Differ("packet " + Compared + ": node sent " + LivePackets.Name(a.Kind) + ", csharp " + LivePackets.Name(b.Kind)); continue; }
                int at = FirstApart(a.Bytes, b.Bytes);
                if (at >= 0) Differ("packet " + Compared + " (" + LivePackets.Name(a.Kind) + ", status " + StatusesCompared + "): " + a.Bytes.Length + " and " + b.Bytes.Length + " bytes, first apart at byte " + at);
            }
            _nodeOut.RemoveRange(0, n);
            _csOut.RemoveRange(0, n);
        }

        private static int FirstApart(byte[] a, byte[] b)
        {
            int n = Math.Min(a.Length, b.Length);
            for (int i = 0; i < n; i++) if (a[i] != b[i]) return i;
            return a.Length == b.Length ? -1 : n;
        }

        private void Differ(string what)
        {
            Differences++;
            if (FirstDifference != null) return;
            FirstDifference = what;
            Debug.LogError("[twin] the producers part: " + what);
        }

        public void Dispose()
        {
            _cs.Dispose();
            _node.Dispose();
        }
    }
}
