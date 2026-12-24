using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A live producer's output packets applied on the main thread (PROTOCOL.md; factored out of <see cref="LiveSim"/>'s pump in slice B4, so the
    /// sidecar's packets and the C#'s go through one copy of it): the hello's facts, each bout's <see cref="LiveJsFrames"/> (a ready makes a new one,
    /// the one before kept as <see cref="Ended"/>), its recording, the errors, and the count of starts and ticks not yet answered.
    /// </summary>
    public sealed class LiveReceiver
    {
        public string NodeVersion { get; private set; }
        public string V8Version { get; private set; }
        public int Protocol { get; private set; }
        public int HrplVersion { get; private set; }
        public double LoadMs { get; private set; }
        public bool HelloCame { get; private set; }
        public string KeyMapJson { get; private set; }
        public LiveJsFrames Frames { get; private set; }
        public LiveJsFrames Ended { get; private set; }
        public string Failure { get; private set; }
        /// <summary>Starts and ticks sent whose status has not come.</summary>
        public int Outstanding;
        /// <summary>Who answers, for the log ("[live]" lines).</summary>
        public string Name = "live";

        /// <summary>A packet sent: one more answer owed.</summary>
        public void Sent() => Outstanding++;

        /// <summary>One packet (its kind, payload and length). Returns true for a status (a start's or a tick's answer is complete).</summary>
        public bool Apply(byte kind, byte[] payload, int length, Hacs.Game.Frames.SoundFrame sound = null, Hacs.Game.Frames.LooseFrame loose = null)
        {
            try
            {
                switch (kind)
                {
                    case LiveJsFrames.Hello:
                    {
                        var c = new HrplCursor(payload);
                        Protocol = c.U16();
                        HrplVersion = c.U16();
                        LoadMs = c.F64();
                        NodeVersion = c.Str();
                        V8Version = c.Str();
                        KeyMapJson = c.At < length ? Encoding.UTF8.GetString(payload, c.At, length - c.At) : null;
                        HelloCame = true;
                        if (Protocol != LiveSim.ProtocolVersion || (HrplVersion != RecordedJsFrames.Version && HrplVersion != RecordedJsFrames.EraVersion && HrplVersion != RecordedJsFrames.RebuiltVersion && HrplVersion != RecordedJsFrames.SculptVersion)) Fail(Name + ": the producer speaks protocol " + Protocol + " and HRPL " + HrplVersion + ", this side " + LiveSim.ProtocolVersion + " and " + RecordedJsFrames.Version + ", " + RecordedJsFrames.EraVersion + ", " + RecordedJsFrames.RebuiltVersion + " or " + RecordedJsFrames.SculptVersion);
                        return false;
                    }
                    case LiveJsFrames.Ready:
                        if (Frames != null) Ended = Frames;
                        Frames = new LiveJsFrames();
                        Frames.Apply(kind, payload, length);
                        return false;
                    case LiveJsFrames.RecordingKind:
                        (Frames ?? Ended).Recording = Encoding.UTF8.GetString(payload, 0, length);
                        return false;
                    case LiveJsFrames.Error:
                    {
                        string text = Encoding.UTF8.GetString(payload, 0, length);
                        if (Frames != null) Frames.Failure = text;
                        // (a start's or a tick's error ends that bout: its status will not come. An action's does not: its tick goes on, as simworker.js's)
                        if (!text.StartsWith("livesim: action ", StringComparison.Ordinal)) Outstanding = Math.Max(0, Outstanding - 1);
                        Fail(text);
                        return false;
                    }
                    default:
                        if (Frames == null) throw new InvalidDataException(Name + ": packet 0x" + kind.ToString("x2") + " before a bout's ready");
                        if (!Frames.Apply(kind, payload, length, sound, loose)) return false;
                        Outstanding = Math.Max(0, Outstanding - 1);
                        return true;
                }
            }
            catch (Exception e)
            {
                Fail(Name + ": packet 0x" + kind.ToString("x2") + ": " + e);
                return false;
            }
        }

        public void Fail(string text)
        {
            Failure = text;
            Debug.LogError("[" + Name + "] " + text);
        }
    }
}
