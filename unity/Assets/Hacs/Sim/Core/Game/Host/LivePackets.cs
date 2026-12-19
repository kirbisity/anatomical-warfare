// The live protocol's packets (slice B4: unity/Tools~/live/protocol.mjs and PROTOCOL.md), for the producer made in C# (LiveHost.cs) and for the
// comparison of two producers' packets (the viewer's twin, Viewer/Live/LiveTwin.cs; Tests/LiveHostTests.cs against Tools~/live/packets.mjs).
//
// What two producers given one input stream must send alike, and what is not compared, by name (the same rule in packets.mjs):
// - hello: the runtime that steps the fight (Node's and V8's versions, or the C#'s name) and the time it took to load are the machine's: only
//   the protocol and HRPL versions and the key map's JSON (the hello's tail) are compared;
// - status: the tick's measured times and the producer's memory (tick ms, sim ms, record ms, RSS: four f32 at bytes 11-26) are the machine's
//   and are zeroed; the rest (frames, steps, the cut, since, world.time, worldHash, the verdict, the lock, every man's HUD numbers) is compared;
// - recording: the C#'s encoding is its own (PARITY D41, the owner's D40): its worldHashes (`{"h"}` entries, in order) are compared;
// - error: an error's text is its runtime's (a JS stack, a C# message): the kind alone is compared, at its place in the stream;
// - every other packet (ready, header, table, frame, events, wounds, feel, look, sound, banner, player): byte for byte.
using System;
using System.Collections.Generic;
using System.Text;

namespace Hacs.Game.Host
{
    /// <summary>protocol.mjs IN, OUT, TABLE, the flags.</summary>
    public static class LivePackets
    {
        public const int ProtocolVersion = 1;
        public const byte Start = 0x01, Tick = 0x02, Stop = 0x03;
        public const byte Hello = 0x81, Ready = 0x82, Header = 0x83, Table = 0x84, Frame = 0x85, Events = 0x86, Wounds = 0x87, Status = 0x88,
            Recording = 0x89, Player = 0x8a, Banner = 0x8b, Feel = 0x8c, Sound = 0x8d, Look = 0x8e, Error = 0x8f;
        /// <summary>HRPL v14 only (HrplRebuilt): a man's header record made again, to apply from a frame. Never sent below v14.</summary>
        public const byte Rebuilt = 0x90;
        /// <summary>C# only (no JS twin): the weapons left in wounds (lodge.js carryStuck), each where it stands now; JSON, sent when they moved.</summary>
        public const byte Loose = 0x91;
        /// <summary>C# only (no JS twin): the fight HUD's extras (nausea and chill, the generals, a defeat awaiting Conclude); JSON, sent when they change.</summary>
        public const byte Hud = 0x92;
        public const int TableWeapon = 0, TableShield = 1, TableKind = 2, TableText = 3;
        public const int TickKeyframe = 1, FrameKeyframe = 1, WoundsStart = 1, StatusCut = 1, StatusVerdict = 2;
        public const int ManPlayer = 1, ManPanicked = 2, ManDazed = 4, ManReeling = 8, ManBleedingFast = 16;
        public const int PlayerDown = 1, PlayerRunning = 2, PlayerMoving = 4, PlayerLocked = 8, PlayerWalking = 16, PlayerCrawling = 32, PlayerGuard = 64, PlayerAimBody = 128;
        public const int MoreArt = 1, MoreSwap = 2, MoreJump = 4, MoreStepOut = 8, MoreDeflects = 16;
        public const int WinnerNone = 0, WinnerRed = 1, WinnerBlue = 2, WinnerDraw = 3;
        /// <summary>The status' measured numbers (tick ms, sim ms, record ms, RSS): bytes [11, 27) of its payload.</summary>
        public const int StatusMeasuredAt = 11, StatusMeasuredBytes = 16;

        private const string Hex = "0123456789abcdef";


        /// <summary>A packet's kind as protocol.mjs names it (for messages).</summary>
        public static string Name(byte kind)
        {
            switch (kind)
            {
                case Hello: return "hello";
                case Ready: return "ready";
                case Header: return "header";
                case Table: return "table";
                case Frame: return "frame";
                case Events: return "events";
                case Wounds: return "wounds";
                case Status: return "status";
                case Recording: return "recording";
                case Player: return "player";
                case Banner: return "banner";
                case Feel: return "feel";
                case Sound: return "sound";
                case Look: return "look";
                case Error: return "error";
                case Rebuilt: return "rebuilt";
                case Loose: return "loose";
                case Hud: return "hud";
                default: return "0x" + Hex[kind >> 4] + Hex[kind & 15];
            }
        }

        /// <summary>
        /// The part of a packet two producers must send alike (the rule above): the payload itself, or for hello its versions and tail, for
        /// status the payload with its measured bytes zeroed, for a recording its worldHashes joined, for an error nothing.
        /// </summary>
        public static byte[] Comparable(byte kind, byte[] payload, int length)
        {
            switch (kind)
            {
                case Hello:
                {
                    // u16 protocol, u16 HRPL, f64 load ms, str runtime, str V8, then the key map's JSON
                    int at = 1 + payload[12] + 12;
                    at += 1 + payload[at];
                    var kept = new byte[4 + (length - at)];
                    Buffer.BlockCopy(payload, 0, kept, 0, 4);
                    Buffer.BlockCopy(payload, at, kept, 4, length - at);
                    return kept;
                }
                case Status:
                {
                    var kept = new byte[length];
                    Buffer.BlockCopy(payload, 0, kept, 0, length);
                    for (int i = StatusMeasuredAt; i < StatusMeasuredAt + StatusMeasuredBytes && i < length; i++) kept[i] = 0;
                    return kept;
                }
                case Recording:
                    return Encoding.UTF8.GetBytes(string.Join(",", RecordingHashes(Encoding.UTF8.GetString(payload, 0, length))));
                case Error:
                    return new byte[0];
                default:
                {
                    var kept = new byte[length];
                    Buffer.BlockCopy(payload, 0, kept, 0, length);
                    return kept;
                }
            }
        }

        /// <summary>A recording's worldHashes in stream order (each `{"h":"xxxxxxxx"}` entry), read from its text.</summary>
        public static List<string> RecordingHashes(string text)
        {
            var hashes = new List<string>();
            const string mark = "{\"h\":\"";
            for (int at = text.IndexOf(mark, StringComparison.Ordinal); at >= 0; at = text.IndexOf(mark, at + 1, StringComparison.Ordinal))
                hashes.Add(text.Substring(at + mark.Length, 8));
            return hashes;
        }
    }

    /// <summary>
    /// Two producers' packets paired in order and compared by <see cref="LivePackets.Comparable"/> (the twin's comparison, slice B4: here so a dotnet
    /// test proves it). Each side's packets are added as they come (<see cref="Left"/>, <see cref="Right"/>); <see cref="Compare"/> pairs what both
    /// have sent and keeps the rest; <see cref="Settle"/>, once both have answered the same input in full (a lockstep's end, the stop), pairs them
    /// and counts a packet left on either side as a difference (one producer sent a packet more). Every difference is counted and named; the first
    /// is kept.
    /// </summary>
    public sealed class LivePacketPairs
    {
        private readonly struct Packet
        {
            public readonly byte Kind;
            public readonly byte[] Bytes;
            public Packet(byte kind, byte[] bytes) { Kind = kind; Bytes = bytes; }
        }

        private readonly List<Packet> _left = new List<Packet>(), _right = new List<Packet>();
        private readonly string _leftName, _rightName;
        // (pairs compared, by the packet's kind)
        private readonly int[] _kinds = new int[256];

        /// <summary>Pairs compared, statuses among them, differences found; the first difference (null while none).</summary>
        public int Compared { get; private set; }
        public int StatusesCompared { get; private set; }
        public int Differences { get; private set; }
        public string FirstDifference { get; private set; }
        /// <summary>Each difference as it is found (the twin logs the first).</summary>
        public Action<string> OnDifference;

        public LivePacketPairs(string leftName = "node", string rightName = "csharp")
        {
            _leftName = leftName;
            _rightName = rightName;
        }

        /// <summary>Pairs of the kind compared (equal or not).</summary>
        public int ComparedOf(byte kind) => _kinds[kind];

        public void Left(byte kind, byte[] payload, int length) => _left.Add(new Packet(kind, LivePackets.Comparable(kind, payload, length)));

        public void Right(byte kind, byte[] payload, int length) => _right.Add(new Packet(kind, LivePackets.Comparable(kind, payload, length)));

        /// <summary>The packets both sides have sent, in pairs, in order; the rest kept for the next call. <paramref name="what"/>: the answer, in the names.</summary>
        public void Compare(string what = null)
        {
            string named = what != null ? what + ": " : "";
            int n = _left.Count < _right.Count ? _left.Count : _right.Count;
            for (int i = 0; i < n; i++)
            {
                Packet a = _left[i], b = _right[i];
                Compared++;
                _kinds[a.Kind]++;
                if (a.Kind == LivePackets.Status) StatusesCompared++;
                if (a.Kind != b.Kind)
                {
                    Differ(named + "packet " + Compared + ": " + _leftName + " sent " + LivePackets.Name(a.Kind) + ", " + _rightName + " " + LivePackets.Name(b.Kind));
                    continue;
                }
                int at = FirstApart(a.Bytes, b.Bytes);
                if (at >= 0) Differ(named + "packet " + Compared + " (" + LivePackets.Name(a.Kind) + ", after status " + StatusesCompared + "): " + a.Bytes.Length + " and " + b.Bytes.Length + " bytes, first apart at byte " + at);
            }
            _left.RemoveRange(0, n);
            _right.RemoveRange(0, n);
        }

        /// <summary>Both sides have answered <paramref name="what"/> in full: pair what came, and a packet left on either side is a difference.</summary>
        public void Settle(string what)
        {
            Compare(what);
            foreach (Packet extra in _left) Differ(what + ": " + _leftName + " sent a packet more (" + LivePackets.Name(extra.Kind) + ", " + extra.Bytes.Length + " bytes)"); // js-for-of
            foreach (Packet extra in _right) Differ(what + ": " + _rightName + " sent a packet more (" + LivePackets.Name(extra.Kind) + ", " + extra.Bytes.Length + " bytes)"); // js-for-of
            _left.Clear();
            _right.Clear();
        }

        private static int FirstApart(byte[] a, byte[] b)
        {
            int n = a.Length < b.Length ? a.Length : b.Length;
            for (int i = 0; i < n; i++) if (a[i] != b[i]) return i;
            return a.Length == b.Length ? -1 : n;
        }

        /// <summary>A difference found outside the packets (a tick taken by one producer only, an answer that did not come): counted and named.</summary>
        public void Differ(string what)
        {
            Differences++;
            if (FirstDifference == null) FirstDifference = what;
            OnDifference?.Invoke(what);
        }
    }
}
