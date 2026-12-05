using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight recorded from the JS game (unity/Tools~/replay.mjs; the format, HRPL v2 and v1, is documented at the top of that file): the
    /// file inflated once and kept as it is (16-bit deltas, with an absolute keyframe every <see cref="KeyEvery"/> frames made at load), decoded
    /// a frame at a time into the caller's buffer. A buffer that reads frame k, then k+1, then k+2 pays one frame's deltas for each.
    /// <para>Memory: the inflated file itself (frames × fighters × (11 + 2 × channels) bytes, a channel per particle coordinate: 60 a man
    /// on foot) and the keyframes (4 bytes a channel every 32 frames), nothing else: 600 men for 1,200 frames hold about 105 MB.</para>
    /// </summary>
    public sealed class RecordedJsFrames : IFrameSource
    {
        /// <summary>The version written now; <see cref="OldestVersion"/> is read too.</summary>
        public const int Version = 12, OldestVersion = 1;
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
        private const int ParticleChannels = 45;
        /// <summary>The version that added the SHIELDS table and the ARMS channels (slice G6).</summary>
        public const int ArmsVersion = 6;
        /// <summary>The channels a v6 fighter has past his horse: main weapon 9, off-hand weapon 9, shield 4 (replay.mjs ARMS).</summary>
        public const int ArmsChannels = 22;
        private const int MetaBytes = 11;

        private readonly FighterInfo[] _fighters;
        private readonly WeaponInfo[] _weapons;
        private readonly ShieldInfo[] _shields;
        private readonly FightEvent[] _events;
        private readonly float _quantum;
        private readonly int[] _channelStart;
        private readonly int _channelsPerFrame;
        /// <summary>The inflated file; frame k's records start at <see cref="_frameAt"/>[k], fighter f's at <see cref="_fighterAt"/>[f] past that (k ≥ 1).</summary>
        private readonly byte[] _raw;
        private readonly int[] _frameAt;
        private readonly int[] _fighterAt;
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
            int block = frame > 0 ? _frameAt[frame] + _fighters.Length * MetaBytes + 2 * _channelsPerFrame : _exprAt0;
            into.Read(_raw, block + slot * FaceExprFrame.Bytes);
            return true;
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
            var r = new Cursor(raw);
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'R' || raw[2] != 'P' || raw[3] != 'L') throw new InvalidDataException("not an HRPL replay");
            r.At = 4;
            int version = r.U16();
            if (version < OldestVersion || version > Version) throw new InvalidDataException("HRPL version " + version + ", this reader reads " + OldestVersion + " to " + Version);
            FileVersion = version;
            r.U16();
            StepHz = r.F32();
            Stride = r.U16();
            FrameCount = (int)r.U32();
            _quantum = r.F32();
            FrameSeconds = Stride / StepHz;
            Title = r.Str();
            Key = r.Str();

            var arena = new ArenaInfo { HalfX = r.F32(), HalfZ = r.F32(), Ring = r.U8() != 0, GroundY = r.F32(), Ground = r.Argb(), Sky = r.Argb() };
            arena.Features = new ArenaFeature[r.U16()];
            for (int i = 0; i < arena.Features.Length; i++)
            {
                var feature = new ArenaFeature { Kind = (FeatureKind)r.U8() };
                feature.P0 = r.Point();
                feature.P1 = r.Point();
                feature.Radius = r.F32();
                feature.Colour = r.Argb();
                // z is mirrored for the points; the half sizes of a box and the height of a dome are not positions
                if (feature.Kind == FeatureKind.Box || feature.Kind == FeatureKind.Dome) feature.P1.z = -feature.P1.z;
                arena.Features[i] = feature;
            }
            if (version >= 5) arena.Place = r.Str();
            Arena = arena;

            _weapons = new WeaponInfo[r.U8()];
            for (int i = 0; i < _weapons.Length; i++) _weapons[i] = new WeaponInfo { Kind = r.Str(), Radius = r.F32(), Length = r.F32(), Colour = r.Argb() };
            _shields = new ShieldInfo[version >= ArmsVersion ? r.U8() : 0];
            for (int i = 0; i < _shields.Length; i++) _shields[i] = new ShieldInfo { Kind = r.Str(), Paint = r.Argb() };

            _fighters = new FighterInfo[r.U16()];
            _channelStart = new int[_fighters.Length + 1];
            for (int i = 0; i < _fighters.Length; i++)
            {
                var info = new FighterInfo { Name = r.Str(), Style = r.Str(), Corner = r.U8(), Template = i };
                info.CornerColour = r.Argb();
                info.Skin = r.Argb();
                info.Cloth = r.Argb();
                info.Legs = r.Argb();
                info.Armour = r.Argb();
                info.Helm = r.Argb();
                info.Radii = new float[9];
                for (int k = 0; k < 9; k++) info.Radii[k] = r.F32();
                if (r.U8() != 0)
                {
                    var horse = new HorseInfo { Coat = r.Argb(), Withers = r.F32(), Capsules = r.U8(), Legs = r.U8() };
                    horse.CapsuleRadii = new float[horse.Capsules];
                    for (int k = 0; k < horse.Capsules; k++) horse.CapsuleRadii[k] = r.F32();
                    info.Horse = horse;
                }
                if (version >= 2)
                {
                    var body = new BodyRecord { Flags = r.U8() };
                    info.Template = r.U16();
                    body.BreastplateFrom = r.F64();
                    body.BreastplateTo = r.F64();
                    body.HeightM = r.F64();
                    body.NeckIndex = r.F64();
                    for (int k = 0; k < BodyRecord.LengthCount; k++) body.Lengths[k] = r.F64();
                    for (int k = 0; k < BodyRecord.SegmentCount * 4; k++) body.Segments[k] = r.F64();
                    if (version >= 3 && r.U8() != 0)
                    {
                        // BASE (v3): the base body's scalars, then his rings
                        var scalars = new double[BaseRecord.ScalarCount];
                        for (int k = 0; k < scalars.Length; k++) scalars[k] = r.F64();
                        body.Base = new BaseRecord();
                        body.Base.SetScalars(scalars);
                        for (int k = 0; k < body.Base.Rings.Length; k++) body.Base.Rings[k] = r.F64();
                    }
                    info.Body = body;
                }
                if (version >= 4 && info.Horse != null)
                {
                    HorseInfo horse = info.Horse;
                    horse.HasPose = true;
                    horse.Id = r.U16();
                    horse.Breed = r.Str();
                    horse.Barding = r.Str();
                    horse.CoatText = r.Str();
                    horse.Caparison = r.U8();
                    horse.Robot = r.U8() != 0;
                    horse.Gallop = r.F32();
                }
                if (version >= DressVersion) info.Dress = DressInputs.Read(raw, ref r.At);
                if (version >= FaceVersion && info.Body != null)
                {
                    // FACE (v9): his headgear's flags, the morph's inputs, and his cast
                    var face = new FaceRecord { HelmKind = r.Str(), HelmFlags = r.U8() };
                    for (int k = 0; k < 6; k++) face.Morph[k] = r.F64();
                    if (r.U8() != 0)
                    {
                        var cast = new FaceCast { Face = r.U16(), Skin = r.Argb(), Hair = r.Argb(), Paint = r.Argb() };
                        for (int k = 0; k < 3; k++) cast.Jitter[k] = r.F64();
                        for (int k = 0; k < 6; k++) cast.Detail[k] = r.F64();
                        cast.Age = r.F64();
                        cast.HairStyle = r.Str();
                        cast.FacialHair = r.Str();
                        cast.HairLength = r.Str();
                        cast.HairScalp = r.Str();
                        cast.HairStubble = r.F64();
                        face.Cast = cast;
                        // the body, hands and neck are drawn in the cast's skin
                        info.Skin = cast.Skin;
                    }
                    info.Body.Face = face;
                }
                if (version >= TackVersion && info.Horse != null) ReadTack(r, info.Horse);
                info.Colouring = i;
                if (version >= CrowdVersion)
                {
                    // CROWD (v11): his colouring, and the crowd BASE block of the first man of a crowdKey
                    info.Colouring = r.U16();
                    if (r.U8() != 0)
                    {
                        var scalars = new double[BaseRecord.ScalarCount];
                        for (int k = 0; k < scalars.Length; k++) scalars[k] = r.F64();
                        var crowdBase = new BaseRecord();
                        crowdBase.SetScalars(scalars);
                        for (int k = 0; k < crowdBase.Rings.Length; k++) crowdBase.Rings[k] = r.F64();
                        if (info.Body != null) info.Body.CrowdBase = crowdBase;
                    }
                }
                _fighters[i] = info;
                _channelStart[i + 1] = _channelStart[i] + ParticleChannels + 6 + 6 + 3 + (info.Horse?.FloatCount ?? 0) + (version >= ArmsVersion ? ArmsChannels : 0);
            }
            _channelsPerFrame = _channelStart[_fighters.Length];
            _fighterAt = new int[_fighters.Length];
            for (int f = 1; f < _fighters.Length; f++) _fighterAt[f] = _fighterAt[f - 1] + MetaBytes + 2 * (_channelStart[f] - _channelStart[f - 1]);
            _exprSlot = new int[_fighters.Length];
            for (int f = 0; f < _fighters.Length; f++) _exprSlot[f] = version >= ExprVersion && _fighters[f].Body?.Base != null ? _exprCount++ : -1;
            int exprBytes = _exprCount * FaceExprFrame.Bytes;
            int fightersBytes = _fighters.Length * MetaBytes + 2 * _channelsPerFrame;
            int frameBytes = fightersBytes + exprBytes;

            // the frames: where each lies, and the keyframes
            _frame0At = r.At;
            _frameAt = new int[FrameCount];
            var state = new int[_channelsPerFrame];
            for (int f = 0; f < _fighters.Length; f++)
            {
                r.At += MetaBytes;
                for (int c = _channelStart[f]; c < _channelStart[f + 1]; c++) state[c] = r.I32();
            }
            _exprAt0 = r.At;
            r.At += exprBytes;
            _keys.Add((int[])state.Clone());
            if (r.At + (long)(FrameCount - 1) * frameBytes > raw.Length) throw new InvalidDataException("the replay ends early");
            for (int frame = 1; frame < FrameCount; frame++)
            {
                _frameAt[frame] = r.At;
                r.At += frameBytes;
                AddDeltas(frame, state);
                if (frame % KeyEvery == 0) _keys.Add((int[])state.Clone());
            }

            _events = new FightEvent[r.U32()];
            var eventRaw = new (uint frame, int kind, int a, int b, int text, int x, int y, int z)[_events.Length];
            for (int i = 0; i < eventRaw.Length; i++) eventRaw[i] = (r.U32(), r.U8(), r.I16(), r.I16(), r.U16(), r.I32(), r.I32(), r.I32());
            var kinds = new string[r.U8()];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = r.Str();
            var texts = new string[r.U16()];
            for (int i = 0; i < texts.Length; i++) texts[i] = r.Str();
            for (int i = 0; i < eventRaw.Length; i++)
            {
                var e = eventRaw[i];
                _events[i] = new FightEvent { Frame = (int)e.frame, Kind = kinds[e.kind], A = e.a, B = e.b, Text = texts[e.text], Point = new Vector3(e.x * _quantum, e.y * _quantum, -e.z * _quantum) };
            }
            if (version >= ImpactVersion)
            {
                // (v12, IMPACT: u8 flags, f32 impulse, edge, harm, normal[3], slide[3] for each event, in its order; z mirrored as the points are)
                for (int i = 0; i < _events.Length; i++)
                {
                    FightEvent e = _events[i];
                    e.Impact = (byte)(r.U8() | FightEvent.Recorded);
                    e.Impulse = r.F32(); e.Edge = r.F32(); e.Harm = r.F32();
                    float nx = r.F32(), ny = r.F32(), nz = r.F32(), sx = r.F32(), sy = r.F32(), sz = r.F32();
                    e.Normal = new Vector3(nx, ny, -nz);
                    e.Slide = new Vector3(sx, sy, -sz);
                    _events[i] = e;
                }
            }
        }

        /// <summary>Where fighter <paramref name="fighter"/>'s record (its 11 bytes of flags, then its channels) of <paramref name="frame"/> starts.</summary>
        private int MetaAt(int frame, int fighter)
        {
            if (frame > 0) return _frameAt[frame] + _fighterAt[fighter];
            int at = _frame0At;
            for (int f = 0; f < fighter; f++) at += MetaBytes + 4 * (_channelStart[f + 1] - _channelStart[f]);
            return at;
        }

        /// <summary>Add frame <paramref name="frame"/>'s deltas (frame ≥ 1) to <paramref name="state"/>.</summary>
        private void AddDeltas(int frame, int[] state)
        {
            byte[] raw = _raw;
            int at = _frameAt[frame];
            for (int f = 0; f < _fighters.Length; f++)
            {
                at += MetaBytes;
                for (int c = _channelStart[f], end = _channelStart[f + 1]; c < end; c++, at += 2) state[c] += (short)(raw[at] | (raw[at + 1] << 8));
            }
        }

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
            into.Frame = frame;
            var s = decoder.State;
            float q = _quantum;
            for (int f = 0; f < _fighters.Length; f++)
            {
                int m = MetaAt(frame, f);
                into.Flags[f] = _raw[m];
                into.MainKind[f] = _raw[m + 1];
                into.OffKind[f] = _raw[m + 2];
                for (int k = 0; k < 3; k++)
                {
                    into.ShieldNormal[f * 3 + k] = (sbyte)_raw[m + 3 + k] / 127f;
                    into.ShieldUp[f * 3 + k] = (sbyte)_raw[m + 6 + k] / 127f;
                }
                // (z mirrored, for the unit vectors too)
                into.ShieldNormal[f * 3 + 2] = -into.ShieldNormal[f * 3 + 2];
                into.ShieldUp[f * 3 + 2] = -into.ShieldUp[f * 3 + 2];
                into.ShieldHalf[f * 2] = _raw[m + 9] / 100f;
                into.ShieldHalf[f * 2 + 1] = _raw[m + 10] / 100f;
                int c = _channelStart[f];
                CopyPoints(s, c, into.Particles, f * ParticleChannels, ParticleChannels, q);
                CopyPoints(s, c + ParticleChannels, into.Main, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 6, into.Off, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 12, into.ShieldCentre, f * 3, 3, q);
                int horse = into.HorseOffset[f + 1] - into.HorseOffset[f];
                if (horse > 0)
                {
                    HorseInfo info = _fighters[f].Horse;
                    int points = info.HasPose ? info.PoseAt : horse;
                    CopyPoints(s, c + ParticleChannels + 15, into.Horse, into.HorseOffset[f], points, q);
                    // (v3's pose: not points, so not mirrored; the last three are flags as they are)
                    for (int k = 0; k < HorseInfo.PoseFloats && info.HasPose; k++)
                    {
                        int value = s[c + ParticleChannels + 15 + points + k];
                        into.Horse[into.HorseOffset[f] + points + k] = k < 13 ? value * PoseQuantum : value;
                    }
                }
                if (FileVersion >= ArmsVersion)
                {
                    int arms = c + ParticleChannels + 15 + horse;
                    CopyPoints(s, arms, into.MainArms, f * 9, 9, q);
                    CopyPoints(s, arms + 9, into.OffArms, f * 9, 9, q);
                    CopyPoints(s, arms + 18, into.ShieldFacing, f * 3, 3, q);
                    into.ShieldKind[f] = (byte)s[arms + 21];
                }
            }
        }

        /// <summary>Ints (x y z triples, JS axes) to floats (Unity axes: z mirrored).</summary>
        private static void CopyPoints(int[] from, int at, float[] to, int into, int count, float quantum)
        {
            for (int i = 0; i < count; i += 3)
            {
                to[into + i] = from[at + i] * quantum;
                to[into + i + 1] = from[at + i + 1] * quantum;
                to[into + i + 2] = -from[at + i + 2] * quantum;
            }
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

        /// <summary>HRPL v9's TACK block (unity/Tools~/horsetackrecord.mjs): the horse's corner, and its finish if it has one (a number is kept as its #rrggbb text).</summary>
        private static void ReadTack(Cursor r, HorseInfo horse)
        {
            horse.Corner = r.Str();
            horse.Finished = r.U8() != 0;
            if (!horse.Finished) return;
            horse.FinishStyle = r.Str();
            horse.Finish = new string[4];
            for (int k = 0; k < 4; k++)
            {
                int tag = r.U8();
                if (tag == 1) horse.Finish[k] = "#" + ((int)r.F64()).ToString("x6");
                else if (tag == 2) horse.Finish[k] = r.Str();
            }
        }

        /// <summary>A little-endian reader over the inflated file.</summary>
        private sealed class Cursor
        {
            private readonly byte[] _b;
            public int At;
            public Cursor(byte[] b) { _b = b; }
            public int U8() => _b[At++];
            public int U16() { int v = BinaryPrimitives.ReadUInt16LittleEndian(_b.AsSpan(At)); At += 2; return v; }
            public short I16() { short v = BinaryPrimitives.ReadInt16LittleEndian(_b.AsSpan(At)); At += 2; return v; }
            public uint U32() { uint v = BinaryPrimitives.ReadUInt32LittleEndian(_b.AsSpan(At)); At += 4; return v; }
            public int I32() { int v = BinaryPrimitives.ReadInt32LittleEndian(_b.AsSpan(At)); At += 4; return v; }
            public float F32() { float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_b.AsSpan(At))); At += 4; return v; }
            public double F64() { double v = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(_b.AsSpan(At))); At += 8; return v; }
            public string Str() { int n = _b[At++]; string s = Encoding.UTF8.GetString(_b, At, n); At += n; return s; }
            /// <summary>A point of the JS world, in Unity's axes.</summary>
            public Vector3 Point() { float x = F32(), y = F32(), z = F32(); return new Vector3(x, y, -z); }
            public Color32 Argb() { uint v = U32(); return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24)); }
        }
    }
}
