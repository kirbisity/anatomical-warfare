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
        public const int TableWeapon = 0, TableShield = 1, TableKind = 2, TableText = 3;
        public const int TickKeyframe = 1, FrameKeyframe = 1, WoundsStart = 1, StatusCut = 1, StatusVerdict = 2;
        public const int ManPlayer = 1, ManPanicked = 2, ManDazed = 4, ManReeling = 8, ManBleedingFast = 16;
        public const int PlayerDown = 1, PlayerRunning = 2, PlayerMoving = 4, PlayerLocked = 8, PlayerWalking = 16, PlayerCrawling = 32, PlayerGuard = 64, PlayerAimBody = 128;
        public const int MoreArt = 1, MoreSwap = 2, MoreJump = 4, MoreStepOut = 8, MoreDeflects = 16;
        public const int WinnerNone = 0, WinnerRed = 1, WinnerBlue = 2, WinnerDraw = 3;
        /// <summary>The status' measured numbers (tick ms, sim ms, record ms, RSS): bytes [11, 27) of its payload.</summary>
        public const int StatusMeasuredAt = 11, StatusMeasuredBytes = 16;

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
                default: return "0x" + kind.ToString("x2");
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
}
