using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight recorded from the JS game (unity/Tools~/replay.mjs; the format, HRPL v2 and v1, is documented at the top of that file): the
    /// file inflated once and kept as it is (16-bit deltas, with an absolute keyframe every <see cref="KeyEvery"/> frames made at load), decoded
    /// a frame at a time into the caller's buffer. A buffer that reads frame k, then k+1, then k+2 pays one frame's deltas for each.
    /// The header and a frame's decode are <see cref="HrplHeader"/> and <see cref="HrplReader"/>, which the live source (<see cref="LiveJsFrames"/>) shares.
    /// <para>Memory: the inflated file itself (frames × fighters × (11 + 2 × channels) bytes, a channel per particle coordinate: 60 a man
    /// on foot) and the keyframes (4 bytes a channel every 32 frames), nothing else: 600 men for 1,200 frames hold about 105 MB.</para>
    /// </summary>
    public sealed class RecordedJsFrames : IFrameSource
    {
        /// <summary>The version written now; <see cref="OldestVersion"/> is read too.</summary>
        public const int Version = 12, OldestVersion = 1;
        /// <summary>The version that adds K-ERA's extras (HrplEra): per fighter after CROWD a u32 face colour and (a rider) a u8 stirrups; per EXPR record two bytes (head side, out). The newest this reader reads: 12, 13, 14 and 15 all are.</summary>
        public const int EraVersion = 13, NewestVersion = 15;
        /// <summary>The version that adds each fighter's SCULPT block after ERA (Hacs.Game.Frames.HrplSculpt): a made face's sculpt, u32 length and its UTF-8 text (0: none). v15 has v14's REBUILT packet too.</summary>
        public const int SculptVersion = 15;
        /// <summary>The version that adds the live REBUILT packet (a man's header record again, from a frame: <see cref="LiveJsFrames.RebuiltKind"/>). A file never holds one; the live stream of the C# host speaks it when asked to.</summary>
        public const int RebuiltVersion = 14;
        /// <summary>The version that added each fighter's OUTFIT block and the 'accessory' and 'severed' events (slice G4-W0).</summary>
        public const int DressVersion = 7;
        /// <summary>The version that added the EXPR block (slice G5c): each frame ends with <see cref="FaceExprFrame.Bytes"/> for each man drawn in full. v8 has OUTFIT as v7 does.</summary>
        public const int ExprVersion = 8;
        /// <summary>The version that added the FACE block, after the OUTFIT block (slice G5a). v9 has the EXPR block as v8 does.</summary>
        public const int FaceVersion = 9;
        /// <summary>The version that added the TACK block of a fighter who rides (slice G7b), after FACE: horse.corner and horse.finish (unity/Tools~/horsetackrecord.mjs).</summary>
        public const int TackVersion = 10;
        /// <summary>The version that added each fighter's CROWD block, after TACK (slice G9a): his crowd colouring, and the crowd BASE record of the first man of a crowdKey (unity/Tools~/bodyrecord.mjs writeCrowd).</summary>
        public const int CrowdVersion = 11;
        /// <summary>The version that added the IMPACT block after the string table (slice FX-A): for each event, what the page reads of it for its sparks and hit feel (impulse, edge energy, harm, normal, slide, flags; unity/Tools~/impactrecord.mjs).</summary>
        public const int ImpactVersion = 12;
        /// <summary>HRPL v4's pose channels, in metres, radians or cycles (unity/Tools~/horserecord.mjs POSE_QUANTUM): a float32 constant, as the reader multiplies.</summary>
        public const float PoseQuantum = 0.001f;
        public const int KeyEvery = 32;
        /// <summary>The version that added the SHIELDS table and the ARMS channels (slice G6).</summary>
        public const int ArmsVersion = 6;
        /// <summary>The channels a v6 fighter has past his horse: main weapon 9, off-hand weapon 9, shield 4 (replay.mjs ARMS).</summary>
        public const int ArmsChannels = 22;

        private readonly HrplHeader _header;
        private readonly FighterInfo[] _fighters;
        private readonly WeaponInfo[] _weapons;
        private readonly ShieldInfo[] _shields;
        private readonly FightEvent[] _events;
        private readonly float _quantum;
        private readonly int[] _channelStart;
        private readonly int _channelsPerFrame;
        /// <summary>The inflated file; frame k's records start at <see cref="_frameAt"/>[k] (k ≥ 1; frame 0's, of 32-bit channels, at <see cref="_frame0At"/>).</summary>
        private readonly byte[] _raw;
        private readonly int[] _frameAt;
        private readonly int _frame0At;
        // (v8, G5c: the EXPR block. _exprSlot[f] is fighter f's place in a frame's EXPR block, -1 for a man with none; _exprAt0 where frame 0's block starts.)
        private readonly int[] _exprSlot;
        private readonly int _exprCount, _exprAt0;
        private readonly List<int[]> _keys = new List<int[]>();
        // each buffer's working state (its absolute channels and the frame they are of), the source's own: a buffer is the caller's
        private readonly ConditionalWeakTable<FrameBuffer, Decoder> _decoders = new ConditionalWeakTable<FrameBuffer, Decoder>();

        private sealed class Decoder
        {
            public int[] State;
            public int Frame = -1;
        }

        public string Title { get; }
        public string Key { get; }
        /// <summary>A replay file does not carry the place's soft ground and fires (HRPL has no such record): None, unless the caller who knows the place sets it (slice U-PLACEFX).</summary>
        public Hacs.Sim.Engine.PlaceFxView PlaceFx { get; set; } = Hacs.Sim.Engine.PlaceFxView.None;
        public System.Func<double, double, double, double> Floor => PlaceFx?.Floor;
        public int FrameCount { get; }
        public bool Live => false;
        public int FighterCount => _fighters.Length;
        public float FrameSeconds { get; }
        public ArenaInfo Arena { get; }
        public IReadOnlyList<WeaponInfo> Weapons => _weapons;
        public bool HasArms => FileVersion >= ArmsVersion;
        public IReadOnlyList<ShieldInfo> Shields => _shields;
        public IReadOnlyList<FightEvent> Events => _events;
        public FighterInfo Fighter(int index) => _fighters[index];
        /// <summary>The file's version (1: no bodies, <see cref="FighterInfo.Body"/> null).</summary>
        public int FileVersion { get; }
        /// <summary>Source steps per recorded frame, and their rate (Hz).</summary>
        public int Stride { get; }
        public float StepHz { get; }

        /// <summary>Quantised absolute channels of a frame: fighter f's channels start at <see cref="ChannelStart"/>(f). For tests: the recorder's golden file lists the same numbers.</summary>
        public int[] AbsoluteChannels(int frame)
        {
            var buffer = CreateBuffer();
            Decoder decoder = DecoderOf(buffer);
            Advance(decoder, Math.Clamp(frame, 0, FrameCount - 1));
            return (int[])decoder.State.Clone();
        }

        public int ChannelStart(int fighter) => _channelStart[fighter];

        /// <summary>Whether a frame has the faces' expression and rig targets (slice G5c, HRPL v8's EXPR block): only for the men drawn in full.</summary>
        public bool HasExpr => _exprCount > 0;

        /// <summary>Whether <paramref name="fighter"/> has an EXPR record (a man drawn in full, in a v8 file).</summary>
        public bool HasExprFor(int fighter) => _exprSlot[fighter] >= 0;

        /// <summary>The man's face at <paramref name="frame"/> (clamped to the frames there are) into <paramref name="into"/>; false (and nothing written) for a man with none. Allocation free.</summary>
        public bool ReadExpr(int frame, int fighter, FaceExprFrame into)
        {
            int slot = _exprSlot[fighter];
            if (slot < 0) return false;
            frame = Math.Clamp(frame, 0, FrameCount - 1);
            int block = frame > 0 ? HrplReader.ExprAt(_header, _frameAt[frame], false) : _exprAt0;
            into.Read(_raw, block + slot * _header.ExprStride);
            return true;
        }

        /// <summary>HRPL v13: the man's head side and out kind at <paramref name="frame"/> (default, both 0, for a man with no EXPR record and in a v12 file).</summary>
        public EraExpr ReadEraExpr(int frame, int fighter)
        {
            int slot = _exprSlot[fighter];
            if (slot < 0 || FileVersion < EraVersion) return default;
            frame = Math.Clamp(frame, 0, FrameCount - 1);
            int block = frame > 0 ? HrplReader.ExprAt(_header, _frameAt[frame], false) : _exprAt0;
            return EraExpr.At(_raw, block + slot * _header.ExprStride);
        }

        public byte FlagsAt(int frame, int fighter) => _raw[MetaAt(frame, fighter)];

        public static RecordedJsFrames FromBytes(byte[] file)
        {
            byte[] raw;
            if (file.Length > 18 && file[0] == 0x1f && file[1] == 0x8b)
            {
                // the inflated size is the gzip trailer's last four bytes (a file under 2 GB): one array, filled once. (Deflate packs
                // at most 1032 to 1: a size past that is not a trailer, the file cut short.)
                int size = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(file.Length - 4));
                if (size < 0 || size > file.Length * 1032L) throw new InvalidDataException("the replay ends early (no gzip trailer)");
                raw = new byte[size];
                using var input = new MemoryStream(file);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                int at = 0;
                while (at < size)
                {
                    int read = gzip.Read(raw, at, size - at);
                    if (read <= 0) throw new InvalidDataException("the replay ends early");
                    at += read;
                }
                if (gzip.ReadByte() >= 0) throw new InvalidDataException("the replay inflates past its gzip trailer's size");
            }
            else raw = file;
            try
            {
                return new RecordedJsFrames(raw);
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentOutOfRangeException)
            {
                throw new InvalidDataException("the replay ends early", e);
            }
        }

        public static RecordedJsFrames FromFile(string path) => FromBytes(File.ReadAllBytes(path));

        private RecordedJsFrames(byte[] raw)
        {
            _raw = raw;
            // the header (the live source reads the same: HrplHeader)
            HrplHeader h = _header = HrplHeader.Read(raw);
            FileVersion = h.Version;
            StepHz = h.StepHz;
            Stride = h.Stride;
            FrameCount = h.FrameCount;
            _quantum = h.Quantum;
            FrameSeconds = h.FrameSeconds;
            Title = h.Title;
            Key = h.Key;
            Arena = h.Arena;
            _weapons = h.Weapons;
            _shields = h.Shields;
            _fighters = h.Fighters;
            _channelStart = h.ChannelStart;
            _channelsPerFrame = h.ChannelsPerFrame;
            _exprSlot = h.ExprSlot;
            _exprCount = h.ExprCount;
            int frameBytes = h.DeltaBytes + h.ExprBytes;
            var r = new HrplCursor(raw, h.End);

            // the frames: where each lies, and the keyframes
            _frame0At = r.At;
            _frameAt = new int[FrameCount];
            var state = new int[_channelsPerFrame];
            HrplReader.SetAbsolute(h, raw, r.At, state);
            r.At += h.AbsoluteBytes;
            _exprAt0 = r.At;
            r.At += h.ExprBytes;
            _keys.Add((int[])state.Clone());
            if (r.At + (long)(FrameCount - 1) * frameBytes > raw.Length) throw new InvalidDataException("the replay ends early");
            for (int frame = 1; frame < FrameCount; frame++)
            {
                _frameAt[frame] = r.At;
                r.At += frameBytes;
                AddDeltas(frame, state);
                if (frame % KeyEvery == 0) _keys.Add((int[])state.Clone());
            }

            // the events: their records, then the tables of kinds and texts they name, then (v12) their IMPACT records in the same order
            _events = new FightEvent[r.U32()];
            int eventsAt = r.At;
            r.At += _events.Length * HrplReader.EventBytes;
            var kinds = new string[r.U8()];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = r.Str();
            var texts = new string[r.U16()];
            for (int i = 0; i < texts.Length; i++) texts[i] = r.Str();
            int impactAt = r.At;
            r.At = eventsAt;
            for (int i = 0; i < _events.Length; i++) _events[i] = HrplReader.Event(r, kinds, texts, _quantum);
            r.At = impactAt;
            if (FileVersion >= ImpactVersion)
                for (int i = 0; i < _events.Length; i++) HrplReader.Impact(r, ref _events[i]);
        }

        /// <summary>Where fighter <paramref name="fighter"/>'s record (its 11 bytes of flags, then its channels) of <paramref name="frame"/> starts.</summary>
        private int MetaAt(int frame, int fighter) => frame > 0 ? HrplReader.MetaAt(_header, _frameAt[frame], false, fighter) : HrplReader.MetaAt(_header, _frame0At, true, fighter);

        /// <summary>Add frame <paramref name="frame"/>'s deltas (frame ≥ 1) to <paramref name="state"/>.</summary>
        private void AddDeltas(int frame, int[] state) => HrplReader.AddDeltas(_header, _raw, _frameAt[frame], state);

        public FrameBuffer CreateBuffer()
        {
            var horse = new int[_fighters.Length];
            for (int i = 0; i < horse.Length; i++) horse[i] = _fighters[i].Horse?.FloatCount ?? 0;
            var buffer = new FrameBuffer(_fighters.Length, horse);
            DecoderOf(buffer);
            return buffer;
        }

        private Decoder DecoderOf(FrameBuffer buffer)
        {
            if (_decoders.TryGetValue(buffer, out Decoder decoder)) return decoder;
            decoder = new Decoder { State = new int[_channelsPerFrame] };
            _decoders.Add(buffer, decoder);
            return decoder;
        }

        public void ReadFrame(int frame, FrameBuffer into)
        {
            frame = Math.Clamp(frame, 0, FrameCount - 1);
            Decoder decoder = DecoderOf(into);
            Advance(decoder, frame);
            if (frame > 0) HrplReader.Fill(_header, _raw, _frameAt[frame], false, decoder.State, frame, into);
            else HrplReader.Fill(_header, _raw, _frame0At, true, decoder.State, 0, into);
        }

        /// <summary>Bring a buffer's absolute state to <paramref name="frame"/>: forward from where it is if that is near, else from the keyframe before.</summary>
        private void Advance(Decoder decoder, int frame)
        {
            if (decoder.Frame == frame) return;
            int start;
            if (decoder.Frame >= 0 && decoder.Frame < frame && frame - decoder.Frame <= KeyEvery) start = decoder.Frame;
            else
            {
                start = frame / KeyEvery * KeyEvery;
                Array.Copy(_keys[start / KeyEvery], decoder.State, _channelsPerFrame);
            }
            for (int k = start + 1; k <= frame; k++) AddDeltas(k, decoder.State);
            decoder.Frame = frame;
        }
    }
}
