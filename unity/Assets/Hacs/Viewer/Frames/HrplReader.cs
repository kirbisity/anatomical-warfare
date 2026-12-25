using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// An HRPL header read (slice LS2): what <see cref="RecordedJsFrames"/> (a replay file) and <see cref="LiveJsFrames"/> (the live sidecar's header
    /// packet, the same bytes with no frames and empty tables) both know of a fight before its frames: the header's fields, the arena, the weapon and
    /// shield tables (a live header's are empty: their entries come as table packets), the fighters, and where each fighter's record lies in a frame.
    /// The format is documented at the top of unity/Tools~/replay.mjs; <see cref="HrplReader"/> decodes the frames.
    /// </summary>
    public sealed class HrplHeader
    {
        public int Version;
        public float StepHz;
        public int Stride;
        /// <summary>The header's frame count (a live header's is 0: its frames come one by one).</summary>
        public int FrameCount;
        public float Quantum;
        public float FrameSeconds;
        public string Title, Key;
        public ArenaInfo Arena;
        public WeaponInfo[] Weapons;
        public ShieldInfo[] Shields;
        public FighterInfo[] Fighters;
        /// <summary>Fighter f's channels start at ChannelStart[f] of a frame's state; ChannelStart[fighters] is the frame's count.</summary>
        public int[] ChannelStart;
        public int ChannelsPerFrame;
        /// <summary>Where fighter f's record (its 11 bytes of flags, then his channels) starts in a frame of 16-bit deltas, and in one of 32-bit absolute channels (frame 0, a live keyframe).</summary>
        public int[] FighterAt, FighterAtAbsolute;
        /// <summary>Fighter f's place in a frame's EXPR block (v8, G5c), -1 for a man with none; the block's men.</summary>
        public int[] ExprSlot;
        public int ExprCount;
        /// <summary>The bytes of a frame's fighter records, deltas and absolute; of its EXPR block.</summary>
        public int DeltaBytes, AbsoluteBytes, ExprBytes;
        /// <summary>The bytes of one man's EXPR record: <see cref="FaceExprFrame.Bytes"/>, and in v13 the two more (head side, out: <see cref="EraExpr"/>).</summary>
        public int ExprStride;
        /// <summary>The offset past the FIGHTERS block: where frame 0 starts in a file.</summary>
        public int End;

        public int FighterCount => Fighters.Length;

        /// <summary>The header of <paramref name="raw"/> (inflated) from its start. Throws <see cref="InvalidDataException"/> for a file that is not HRPL or of a version not read.</summary>
        public static HrplHeader Read(byte[] raw)
        {
            try { return ReadHeader(raw); }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentOutOfRangeException)
            {
                // (a header cut short is a bad file, not a bug: named by its version, as a version refused is)
                throw new InvalidDataException("HRPL version " + (raw.Length >= 6 ? raw[4] | (raw[5] << 8) : 0) + ": the header is cut short", e);
            }
        }

        private static HrplHeader ReadHeader(byte[] raw)
        {
            var h = new HrplHeader();
            var r = new HrplCursor(raw);
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'R' || raw[2] != 'P' || raw[3] != 'L') throw new InvalidDataException("not an HRPL replay");
            r.At = 4;
            int version = r.U16();
            if (version < RecordedJsFrames.OldestVersion || version > RecordedJsFrames.NewestVersion) throw new InvalidDataException("HRPL version " + version + ", this reader reads " + RecordedJsFrames.OldestVersion + " to " + RecordedJsFrames.NewestVersion);
            h.Version = version;
            r.U16();
            h.StepHz = r.F32();
            h.Stride = r.U16();
            h.FrameCount = (int)r.U32();
            h.Quantum = r.F32();
            h.FrameSeconds = h.Stride / h.StepHz;
            h.Title = r.Str();
            h.Key = r.Str();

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
            h.Arena = arena;

            h.Weapons = new WeaponInfo[r.U8()];
            for (int i = 0; i < h.Weapons.Length; i++) h.Weapons[i] = HrplReader.Weapon(r);
            h.Shields = new ShieldInfo[version >= RecordedJsFrames.ArmsVersion ? r.U8() : 0];
            for (int i = 0; i < h.Shields.Length; i++) h.Shields[i] = HrplReader.Shield(r);

            var fighters = h.Fighters = new FighterInfo[r.U16()];
            h.ChannelStart = new int[fighters.Length + 1];
            for (int i = 0; i < fighters.Length; i++)
            {
                FighterInfo info = ReadFighter(r, raw, version, i);
                fighters[i] = info;
                h.ChannelStart[i + 1] = h.ChannelStart[i] + HrplReader.ParticleChannels + 6 + 6 + 3 + (info.Horse?.FloatCount ?? 0) + (version >= RecordedJsFrames.ArmsVersion ? RecordedJsFrames.ArmsChannels : 0);
            }
            h.ChannelsPerFrame = h.ChannelStart[fighters.Length];
            h.FighterAt = new int[fighters.Length];
            h.FighterAtAbsolute = new int[fighters.Length];
            for (int f = 1; f < fighters.Length; f++)
            {
                int channels = h.ChannelStart[f] - h.ChannelStart[f - 1];
                h.FighterAt[f] = h.FighterAt[f - 1] + HrplReader.MetaBytes + 2 * channels;
                h.FighterAtAbsolute[f] = h.FighterAtAbsolute[f - 1] + HrplReader.MetaBytes + 4 * channels;
            }
            h.ExprSlot = new int[fighters.Length];
            for (int f = 0; f < fighters.Length; f++) h.ExprSlot[f] = version >= RecordedJsFrames.ExprVersion && fighters[f].Body?.Base != null ? h.ExprCount++ : -1;
            h.ExprStride = FaceExprFrame.Bytes + (version >= RecordedJsFrames.EraVersion ? EraExpr.Extra : 0);
            h.ExprBytes = h.ExprCount * h.ExprStride;
            h.DeltaBytes = fighters.Length * HrplReader.MetaBytes + 2 * h.ChannelsPerFrame;
            h.AbsoluteBytes = fighters.Length * HrplReader.MetaBytes + 4 * h.ChannelsPerFrame;
            h.End = r.At;
            return h;
        }

        /// <summary>
        /// One fighter's record as the header writes it (FIGHTER, BODY, BASE, HORSE, OUTFIT, FACE, TACK, CROWD, and v13's ERA), read from <paramref name="r"/>
        /// over <paramref name="raw"/>. The same bytes a header holds for fighter <paramref name="i"/> and the REBUILT packet of v14 carries (<see cref="LiveJsFrames"/>).
        /// </summary>
        internal static FighterInfo ReadFighter(HrplCursor r, byte[] raw, int version, int i)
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
            if (version >= RecordedJsFrames.DressVersion) info.Dress = DressInputs.Read(raw, ref r.At);
            if (version >= RecordedJsFrames.FaceVersion && info.Body != null)
            {
                // FACE (v9): his headgear's flags, the morph's inputs, and his cast
                var face = new FaceRecord { HelmKind = r.Str(), HelmFlags = r.U8() };
                // (a straw hat carried as an accessory is a hat all the same: his topknot stood up through its crown)
                if (string.IsNullOrEmpty(face.HelmKind) && info.Dress != null && info.Dress.HasAccessory("kasa")) face.HelmKind = "kasa";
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
            if (version >= RecordedJsFrames.TackVersion && info.Horse != null) ReadTack(r, info.Horse);
            info.Colouring = i;
            if (version >= RecordedJsFrames.CrowdVersion)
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
            if (version >= RecordedJsFrames.EraVersion)
            {
                // ERA (v13, K-ERA): his own face colour (ARGB, 0 none), and for a rider whether the stirrups are drawn
                info.FaceColor = r.U32();
                if (info.Horse != null) info.Horse.Stirrups = r.U8() != 0;
            }
            if (version >= RecordedJsFrames.SculptVersion)
            {
                // SCULPT (v15): a made face's sculpt (the customiser's sliders and makeup), drawn by the head (MadeFaces)
                string sculpt = r.LongStr();
                if (sculpt.Length > 0 && info.Body?.Face?.Cast != null) info.Body.Face.Cast.Sculpt = sculpt;
            }
            return info;
        }

        /// <summary>HRPL v9's TACK block (unity/Tools~/horsetackrecord.mjs): the horse's corner, and its finish if it has one (a number is kept as its #rrggbb text).</summary>
        private static void ReadTack(HrplCursor r, HorseInfo horse)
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
    }

    /// <summary>
    /// The decode of an HRPL frame (slice LS2: shared by <see cref="RecordedJsFrames"/> and <see cref="LiveJsFrames"/>): a frame's channels into a
    /// fighter state (16-bit deltas added, or 32-bit absolute channels set), and a state with the frame's flags into the caller's <see cref="FrameBuffer"/>
    /// (the simulation's axes to the drawn world's: SimSpace). Allocation free.
    /// </summary>
    public static class HrplReader
    {
        public const int MetaBytes = 11;
        public const int ParticleChannels = 45;
        /// <summary>An event record's bytes (u32 frame, u8 kind, i16 a, i16 b, u16 text, i32 point[3]) and its v12 IMPACT record's.</summary>
        public const int EventBytes = 23, ImpactBytes = 37;

        /// <summary>Add a frame's 16-bit deltas (the frame's records start at <paramref name="at"/>) to <paramref name="state"/>.</summary>
        public static void AddDeltas(HrplHeader h, byte[] raw, int at, int[] state)
        {
            int[] start = h.ChannelStart;
            for (int f = 0; f < h.Fighters.Length; f++)
            {
                at += MetaBytes;
                for (int c = start[f], end = start[f + 1]; c < end; c++, at += 2) state[c] += (short)(raw[at] | (raw[at + 1] << 8));
            }
        }

        /// <summary>Set <paramref name="state"/> to a frame's 32-bit absolute channels (frame 0, or a live keyframe; its records start at <paramref name="at"/>).</summary>
        public static void SetAbsolute(HrplHeader h, byte[] raw, int at, int[] state)
        {
            int[] start = h.ChannelStart;
            for (int f = 0; f < h.Fighters.Length; f++)
            {
                at += MetaBytes;
                for (int c = start[f], end = start[f + 1]; c < end; c++, at += 4) state[c] = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at, 4));
            }
        }

        /// <summary>Where a frame's EXPR block starts: past its fighter records.</summary>
        public static int ExprAt(HrplHeader h, int frameAt, bool absolute) => frameAt + (absolute ? h.AbsoluteBytes : h.DeltaBytes);

        /// <summary>Where fighter <paramref name="fighter"/>'s record starts in a frame that starts at <paramref name="frameAt"/>.</summary>
        public static int MetaAt(HrplHeader h, int frameAt, bool absolute, int fighter) => frameAt + (absolute ? h.FighterAtAbsolute[fighter] : h.FighterAt[fighter]);

        /// <summary>
        /// Fill <paramref name="into"/> with a frame: its flags, kinds and shield bytes from the frame's records (it starts at <paramref name="frameAt"/>,
        /// <paramref name="absolute"/>: of 32-bit channels), its points from <paramref name="state"/> (the frame's absolute channels), JS axes to Unity's.
        /// </summary>
        public static void Fill(HrplHeader h, byte[] raw, int frameAt, bool absolute, int[] state, int frame, FrameBuffer into)
        {
            into.Frame = frame;
            var s = state;
            float q = h.Quantum;
            FighterInfo[] fighters = h.Fighters;
            int[] start = h.ChannelStart;
            for (int f = 0; f < fighters.Length; f++)
            {
                int m = MetaAt(h, frameAt, absolute, f);
                into.Flags[f] = raw[m];
                into.MainKind[f] = raw[m + 1];
                into.OffKind[f] = raw[m + 2];
                for (int k = 0; k < 3; k++)
                {
                    into.ShieldNormal[f * 3 + k] = (sbyte)raw[m + 3 + k] / 127f;
                    into.ShieldUp[f * 3 + k] = (sbyte)raw[m + 6 + k] / 127f;
                }
                // (z mirrored, for the unit vectors too)
                into.ShieldNormal[f * 3 + 2] = Hacs.Sim.SimSpace.Z(into.ShieldNormal[f * 3 + 2]);
                into.ShieldUp[f * 3 + 2] = Hacs.Sim.SimSpace.Z(into.ShieldUp[f * 3 + 2]);
                into.ShieldHalf[f * 2] = raw[m + 9] / 100f;
                into.ShieldHalf[f * 2 + 1] = raw[m + 10] / 100f;
                int c = start[f];
                CopyPoints(s, c, into.Particles, f * ParticleChannels, ParticleChannels, q);
                CopyPoints(s, c + ParticleChannels, into.Main, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 6, into.Off, f * 6, 6, q);
                CopyPoints(s, c + ParticleChannels + 12, into.ShieldCentre, f * 3, 3, q);
                int horse = into.HorseOffset[f + 1] - into.HorseOffset[f];
                if (horse > 0)
                {
                    HorseInfo info = fighters[f].Horse;
                    int points = info.HasPose ? info.PoseAt : horse;
                    CopyPoints(s, c + ParticleChannels + 15, into.Horse, into.HorseOffset[f], points, q);
                    // (v3's pose: not points, so not mirrored; the last three are flags as they are)
                    for (int k = 0; k < HorseInfo.PoseFloats && info.HasPose; k++)
                    {
                        int value = s[c + ParticleChannels + 15 + points + k];
                        into.Horse[into.HorseOffset[f] + points + k] = k < 13 ? value * RecordedJsFrames.PoseQuantum : value;
                    }
                }
                if (h.Version >= RecordedJsFrames.ArmsVersion)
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
                to[into + i + 2] = Hacs.Sim.SimSpace.Z(from[at + i + 2]) * quantum;
            }
        }

        /// <summary>A WEAPONS entry: str kind, f32 radius, f32 length, u32 ARGB colour.</summary>
        internal static WeaponInfo Weapon(HrplCursor r) => new WeaponInfo { Kind = r.Str(), Radius = r.F32(), Length = r.F32(), Colour = r.Argb() };

        /// <summary>A SHIELDS entry (v6): str kind, u32 paint ARGB.</summary>
        internal static ShieldInfo Shield(HrplCursor r) => new ShieldInfo { Kind = r.Str(), Paint = r.Argb() };

        /// <summary>An EVENTS record (23 bytes) with its kind and text named from the tables (JS axes to Unity's for the point).</summary>
        internal static FightEvent Event(HrplCursor r, string[] kinds, string[] texts, float quantum)
        {
            uint frame = r.U32();
            int kind = r.U8(), a = r.I16(), b = r.I16(), text = r.U16(), x = r.I32(), y = r.I32(), z = r.I32();
            return new FightEvent { Frame = (int)frame, Kind = kinds[kind], A = a, B = b, Text = texts[text], Point = new Vector3(x * quantum, y * quantum, Hacs.Sim.SimSpace.Z(z) * quantum) };
        }

        /// <summary>The v12 IMPACT record of an event laid into it (u8 flags, f32 impulse, edge, harm, normal[3], slide[3]; z mirrored as the points are).</summary>
        internal static void Impact(HrplCursor r, ref FightEvent e)
        {
            e.Impact = (byte)(r.U8() | FightEvent.Recorded);
            e.Impulse = r.F32(); e.Edge = r.F32(); e.Harm = r.F32();
            float nx = r.F32(), ny = r.F32(), nz = r.F32(), sx = r.F32(), sy = r.F32(), sz = r.F32();
            e.Normal = new Vector3(nx, ny, Hacs.Sim.SimSpace.Z(nz));
            e.Slide = new Vector3(sx, sy, Hacs.Sim.SimSpace.Z(sz));
        }
    }

    /// <summary>A little-endian reader over HRPL bytes (and the live packets').</summary>
    public sealed class HrplCursor
    {
        private readonly byte[] _b;
        public int At;
        public HrplCursor(byte[] b, int at = 0) { _b = b; At = at; }
        public int U8() => _b[At++];
        public sbyte I8() => (sbyte)_b[At++];
        public int U16() { int v = BinaryPrimitives.ReadUInt16LittleEndian(_b.AsSpan(At)); At += 2; return v; }
        public short I16() { short v = BinaryPrimitives.ReadInt16LittleEndian(_b.AsSpan(At)); At += 2; return v; }
        public uint U32() { uint v = BinaryPrimitives.ReadUInt32LittleEndian(_b.AsSpan(At)); At += 4; return v; }
        public int I32() { int v = BinaryPrimitives.ReadInt32LittleEndian(_b.AsSpan(At)); At += 4; return v; }
        public float F32() { float v = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_b.AsSpan(At))); At += 4; return v; }
        public double F64() { double v = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(_b.AsSpan(At))); At += 8; return v; }
        public string Str() { int n = _b[At++]; string s = Encoding.UTF8.GetString(_b, At, n); At += n; return s; }
        /// <summary>(v15) A u32 length and that many bytes of UTF-8.</summary>
        public string LongStr() { int n = (int)U32(); string s = n > 0 ? Encoding.UTF8.GetString(_b, At, n) : ""; At += n; return s; }
        /// <summary>A point of a place's plan, as it is drawn (z turned over: SimSpace).</summary>
        public Vector3 Point() { float x = F32(), y = F32(), z = F32(); return new Vector3(x, y, -z); }
        public Color32 Argb() { uint v = U32(); return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24)); }
    }
}
