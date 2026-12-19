using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// A live fight's producer (slice B4, the swap): what the live watch, the pad, the HUD and the player's proof use of it. It takes the input packets
    /// of unity/Tools~/live/PROTOCOL.md (a start, a frame's tick, a stop) and answers with its output packets, applied to the bout's
    /// <see cref="LiveJsFrames"/> (the source the viewer opens) by <see cref="LiveReceiver"/>. Three are made:
    /// <list type="bullet">
    /// <item><see cref="LiveSim"/>: the game's own JS simulation in a Node child process (the sidecar, LS1-LS7);</item>
    /// <item><see cref="CSharpSim"/>: the C# simulation in this process (Hacs.Game.Host.LiveHost: livesim.mjs in C#), no Node;</item>
    /// <item><see cref="LiveTwin"/>: both on one input stream, their packets compared (the debug toggle).</item>
    /// </list>
    /// </summary>
    public interface ILiveHost : IDisposable
    {
        /// <summary>Which producer: "node", "csharp" or "twin".</summary>
        string Producer { get; }
        /// <summary>The sidecar's process id (−1: none, the simulation runs in this process).</summary>
        int Pid { get; }
        /// <summary>The hello: the runtime that steps the fight (Node's version, or the C#'s name) and V8's ("" for the C#).</summary>
        string NodeVersion { get; }
        string V8Version { get; }
        /// <summary>The hello's load time (ms): the sidecar's import of the source; 0 for the C# (its tables are read when the host is made).</summary>
        double LoadMs { get; }
        /// <summary>The page's key map for the HUD (the hello's JSON tail: pad.mjs keyMap, HostPad.KeyMapJson).</summary>
        string KeyMapJson { get; }
        bool HelloCame { get; }
        /// <summary>The bout being fought (null before the first start's ready). A new start makes a new one.</summary>
        LiveJsFrames Frames { get; }
        /// <summary>The bout before, once a start has ended it.</summary>
        LiveJsFrames Ended { get; }
        /// <summary>A start or a tick is out, its status not yet applied.</summary>
        bool InFlight { get; }
        /// <summary>Seconds owed: frames' time summed while a tick was in flight, sent with the next one.</summary>
        double Owed { get; }
        /// <summary>The last error, null while all is well.</summary>
        string Failure { get; }
        bool Exited { get; }
        /// <summary>The last round trip (ms): a tick sent to its status applied; and the ticks sent.</summary>
        double RoundTripMs { get; }
        int Ticks { get; }

        /// <summary>Apply every packet that has come, in order (main thread). Returns the statuses among them.</summary>
        int Pump();
        /// <summary>Start a bout (PROTOCOL.md start): `{ fight, seed, command?, orders?, hashEvery? }`.</summary>
        void StartBout(string json);
        /// <summary>A frame's real seconds as a tick (PROTOCOL.md tick) if none is in flight, else owed. True if a tick went out.</summary>
        bool Tick(double dt, double speed, double realNow, int flags = 0, string json = null);
        /// <summary>End the bout: its recording comes back (<see cref="LiveJsFrames.Recording"/>).</summary>
        void StopBout();
        bool WaitStatus(int timeoutMs);
        bool WaitHello(int timeoutMs);
        string WaitRecording(int timeoutMs);
    }

    /// <summary>The producer a live watch makes (<see cref="LiveWatch.Producer"/>).</summary>
    public enum LiveProducer
    {
        /// <summary>The C# simulation in this process: no Node (B4's default).</summary>
        CSharp = 0,
        /// <summary>The JS sidecar (livesim.mjs in Node).</summary>
        Node = 1,
        /// <summary>Both on one input stream, compared packet by packet (clock-free, lockstep): the debug toggle.</summary>
        Twin = 2,
    }

    public static class LiveProducers
    {
        /// <summary>
        /// The producer asked for: <c>-hacsProducer node|csharp|twin</c> on the command line, else the HACS_PRODUCER variable, else the C#.
        /// <c>-hacsClockFree</c> (or HACS_CLOCK_FREE=1) runs the chosen producer clock-free (no tick cut by the budget: a proof's run).
        /// </summary>
        public static LiveProducer Asked(out bool clockFree)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsProducer");
            string named = at >= 0 && at + 1 < args.Length ? args[at + 1] : Environment.GetEnvironmentVariable("HACS_PRODUCER");
            clockFree = Array.IndexOf(args, "-hacsClockFree") >= 0 || Environment.GetEnvironmentVariable("HACS_CLOCK_FREE") == "1";
            switch ((named ?? "").Trim().ToLowerInvariant())
            {
                case "node": return LiveProducer.Node;
                case "twin": return LiveProducer.Twin;
                default: return LiveProducer.CSharp;
            }
        }

        /// <summary>A producer of the kind, its sidecar's log at <paramref name="logPath"/> (Node, twin).</summary>
        public static ILiveHost Make(LiveProducer producer, string logPath, bool clockFree)
        {
            switch (producer)
            {
                case LiveProducer.Node: return new LiveSim(logPath, clockFree);
                case LiveProducer.Twin: return new LiveTwin(logPath);
                default: return new CSharpSim(clockFree);
            }
        }
    }
}
