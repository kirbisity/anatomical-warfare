using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight recorded from the JS game (unity/Tools~/replay.mjs; the format, HRPL v1, is documented at the top of that file): read whole,
    /// kept as the file keeps it (16-bit deltas, with an absolute keyframe every <see cref="KeyEvery"/> frames), decoded a frame at a time
    /// into the caller's buffer. A buffer that reads frame k, then k+1, then k+2 pays one frame's deltas for each.
    /// </summary>
    public sealed class RecordedJsFrames : IFrameSource
    {
        public const int Version = 1;
        public const int KeyEvery = 32;
        private const int ParticleChannels = 45;
        private const int MetaBytes = 11;

        private readonly FighterInfo[] _fighters;
        private readonly WeaponInfo[] _weapons;
        private readonly FightEvent[] _events;
        private readonly float _quantum;
        private readonly int[] _channelStart;
        private readonly int _channelsPerFrame;
        private readonly byte[] _meta;
        private readonly short[] _deltas;
        private readonly List<int[]> _keys = new List<int[]>();

        public string Title { get; }
        public string Key { get; }
        public int FrameCount { get; }
        public bool Live => false;
        public int FighterCount => _fighters.Length;
        public float FrameSeconds { get; }
        public ArenaInfo Arena { get; }
        public IReadOnlyList<WeaponInfo> Weapons => _weapons;
        public IReadOnlyList<FightEvent> Events => _events;
        public FighterInfo Fighter(int index) => _fighters[index];
        /// <summary>Source steps per recorded frame, and their rate (Hz).</summary>
        public int Stride { get; }
        public float StepHz { get; }

        /// <summary>Quantised absolute channels of a frame: fighter f's channels start at <see cref="ChannelStart"/>(f). For tests: the recorder's golden file lists the same numbers.</summary>
        public int[] AbsoluteChannels(int frame)
        {
            var buffer = CreateBuffer();
            Advance(buffer, Math.Clamp(frame, 0, FrameCount - 1));
            return (int[])buffer.State.Clone();
        }

        public int ChannelStart(int fighter) => _channelStart[fighter];

        public byte FlagsAt(int frame, int fighter) => _meta[(frame * FighterCount + fighter) * MetaBytes];

        public static RecordedJsFrames FromBytes(byte[] file)
        {
            byte[] raw;
            if (file.Length > 2 && file[0] == 0x1f && file[1] == 0x8b)
            {
                using var input = new MemoryStream(file);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream(file.Length * 6);
                gzip.CopyTo(output);
                raw = output.ToArray();
            }
            else raw = file;
            return new RecordedJsFrames(raw);
        }

        public static RecordedJsFrames FromFile(string path) => FromBytes(File.ReadAllBytes(path));

        private RecordedJsFrames(byte[] raw)
        {
            var r = new Cursor(raw);
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'R' || raw[2] != 'P' || raw[3] != 'L') throw new InvalidDataException("not an HRPL replay");
            r.At = 4;
            int version = r.U16();
            if (version != Version) throw new InvalidDataException("HRPL version " + version + ", this reader reads " + Version);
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
            Arena = arena;

            _weapons = new WeaponInfo[r.U8()];
            for (int i = 0; i < _weapons.Length; i++) _weapons[i] = new WeaponInfo { Kind = r.Str(), Radius = r.F32(), Length = r.F32(), Colour = r.Argb() };

            _fighters = new FighterInfo[r.U16()];
            _channelStart = new int[_fighters.Length + 1];
            for (int i = 0; i < _fighters.Length; i++)
            {
                var info = new FighterInfo { Name = r.Str(), Style = r.Str(), Corner = r.U8() };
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
                _fighters[i] = info;
                _channelStart[i + 1] = _channelStart[i] + ParticleChannels + 6 + 6 + 3 + (info.Horse?.FloatCount ?? 0);
            }
            _channelsPerFrame = _channelStart[_fighters.Length];

            // the frames
            _meta = new byte[(long)FrameCount * _fighters.Length * MetaBytes];
            _deltas = new short[(long)FrameCount * _channelsPerFrame];
            var state = new int[_channelsPerFrame];
            for (int frame = 0; frame < FrameCount; frame++)
            {
                for (int f = 0; f < _fighters.Length; f++)
                {
                    Buffer.BlockCopy(raw, r.At, _meta, (frame * _fighters.Length + f) * MetaBytes, MetaBytes);
                    r.At += MetaBytes;
                    int from = _channelStart[f], to = _channelStart[f + 1];
                    if (frame == 0) for (int c = from; c < to; c++) state[c] = r.I32();
                    else
                    {
                        long row = (long)frame * _channelsPerFrame;
                        for (int c = from; c < to; c++)
                        {
                            short delta = r.I16();
                            _deltas[row + c] = delta;
                            state[c] += delta;
                        }
                    }
                }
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
        }

        public FrameBuffer CreateBuffer()
        {
            var horse = new int[_fighters.Length];
            for (int i = 0; i < horse.Length; i++) horse[i] = _fighters[i].Horse?.FloatCount ?? 0;
            return new FrameBuffer(_fighters.Length, horse) { State = new int[_channelsPerFrame] };
        }

        public void ReadFrame(int frame, FrameBuffer into)
        {
            frame = Math.Clamp(frame, 0, FrameCount - 1);
            Advance(into, frame);
            into.Frame = frame;
            var s = into.State;
            float q = _quantum;
            for (int f = 0; f < _fighters.Length; f++)
            {
                int m = (frame * _fighters.Length + f) * MetaBytes;
                into.Flags[f] = _meta[m];
                into.MainKind[f] = _meta[m + 1];
                into.OffKind[f] = _meta[m + 2];
                for (int k = 0; k < 3; k++)
                {
                    into.ShieldNormal[f * 3 + k] = (sbyte)_meta[m + 3 + k] / 127f;
                    into.ShieldUp[f * 3 + k] = (sbyte)_meta[m + 6 + k] / 127f;
                }
                // (z mirrored, for the unit vectors too)
                into.ShieldNormal[f * 3 + 2] = -into.ShieldNormal[f * 3 + 2];
                into.ShieldUp[f * 3 + 2] = -into.ShieldUp[f * 3 + 2];
                into.ShieldHalf[f * 2] = _meta[m + 9] / 100f;
                into.ShieldHalf[f * 2 + 1] = _meta[m + 10] / 100f;
                int c = _channelStart[f];
                CopyPoints(s, c, into.Particles, f * ParticleChannels, ParticleChannels, q);
                CopyPoints(s, c + ParticleChannels, into.Main, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 6, into.Off, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 12, into.ShieldCentre, f * 3, 3, q);
                int horse = into.HorseOffset[f + 1] - into.HorseOffset[f];
                if (horse > 0) CopyPoints(s, c + ParticleChannels + 15, into.Horse, into.HorseOffset[f], horse, q);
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

        /// <summary>Bring the buffer's absolute state to <paramref name="frame"/>: forward from where it is if that is near, else from the keyframe before.</summary>
        private void Advance(FrameBuffer buffer, int frame)
        {
            if (buffer.StateFrame == frame) return;
            int start;
            if (buffer.StateFrame >= 0 && buffer.StateFrame < frame && frame - buffer.StateFrame <= KeyEvery) start = buffer.StateFrame;
            else
            {
                start = frame / KeyEvery * KeyEvery;
                Array.Copy(_keys[start / KeyEvery], buffer.State, _channelsPerFrame);
            }
            var state = buffer.State;
            for (int k = start + 1; k <= frame; k++)
            {
                long row = (long)k * _channelsPerFrame;
                for (int c = 0; c < _channelsPerFrame; c++) state[c] += _deltas[row + c];
            }
            buffer.StateFrame = frame;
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
            public string Str() { int n = _b[At++]; string s = Encoding.UTF8.GetString(_b, At, n); At += n; return s; }
            /// <summary>A point of the JS world, in Unity's axes.</summary>
            public Vector3 Point() { float x = F32(), y = F32(), z = F32(); return new Vector3(x, y, -z); }
            public Color32 Argb() { uint v = U32(); return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24)); }
        }
    }
}
