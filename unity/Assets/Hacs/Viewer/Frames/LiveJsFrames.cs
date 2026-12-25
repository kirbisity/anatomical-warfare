using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Hacs.Viewer.Showcase.Blood;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fight stepped live by the game's own JS simulation in the sidecar (slice LS2, route B: unity/Tools~/live/livesim.mjs, its packets in
    /// unity/Tools~/live/PROTOCOL.md), read as a replay is read: the bout's header packet is an HRPL v12 header (<see cref="HrplHeader"/>), each frame
    /// packet an HRPL frame (16-bit deltas, or 32-bit channels for frame 0 and a keyframe), decoded by the same code as <see cref="RecordedJsFrames"/>
    /// (<see cref="HrplReader"/>). It grows as the packets come (<see cref="Apply"/>, on the main thread: <see cref="LiveSim"/> queues them from its
    /// reader thread): the frames, the weapon, shield, kind and text tables, the events with their IMPACT records (FX-A's sparks and hit feel), the
    /// wounds (<see cref="Wounds"/>, FX-B's blood: the same records as a wounds file) and the tick's status (<see cref="Status"/>: the clock, the hash,
    /// the verdict, the HUD's numbers). One bout per source: a new start makes a new one.
    /// <para>Where to draw: <see cref="DrawAt"/>, the page's one frame of latency (simhost.js): newest − 1 + since, from the last status.</para>
    /// <para>Memory: the frames as they came (about 400 bytes a frame for the duel) and a keyframe of absolute channels every <see cref="KeyEvery"/> frames.</para>
    /// </summary>
    public sealed class LiveJsFrames : IFrameSource
    {
        public const int KeyEvery = 32;
        /// <summary>The packet kinds the sidecar sends (PROTOCOL.md).</summary>
        public const byte Hello = 0x81, Ready = 0x82, Header = 0x83, Table = 0x84, Frame = 0x85, EventsKind = 0x86, WoundsKind = 0x87, StatusKind = 0x88, RecordingKind = 0x89, PlayerKind = 0x8a, BannerKind = 0x8b, FeelKind = 0x8c, LookKind = 0x8e, LooseKind = 0x91, HudKind = 0x92, SoundKind = 0x8d, Error = 0x8f;
        /// <summary>HRPL v14 (PROTOCOL.md 0x90): a man's header record again, from a frame (his kit was changed mid-fight). The C# host sends it when it speaks 14.</summary>
        public const byte RebuiltKind = 0x90;

        private HrplHeader _h;
        /// <summary>The default chunk size of the frame store (bytes): no array of the store nears 2 GB, and appending a frame copies only that frame.</summary>
        public const int DefaultChunkBytes = 8 << 20;
        // The frames' bytes in fixed chunks, a frame never split across two (a frame larger than a chunk gets a chunk of its own size); a frame is
        // at _frameAt[frame] (its offset in the chunk) of _chunks[_frameChunk[frame]]. The last chunk holds _chunkUsed bytes.
        private readonly List<byte[]> _chunks = new List<byte[]>();
        private int _chunkUsed;
        private readonly int _chunkBytes;
        // (A long battle's old frames are let go: 510 men are some 85 KB a frame, 5 MB a second. A chunk whose frames are all older than KeepFrames is filled
        // again, once more than MostChunks are held, so a duel keeps its every frame as before. What reads a live bout reads near its newest frame:
        // the drawn pair, the blood and the dust from their own cursors, a blade's trail; a duel held whole (Whole) is wound back by photo mode.)
        /// <summary>The newest frames always held (10 s), and the chunks held before any is let go (64 MB).</summary>
        public const int KeepFrames = 600, MostChunks = 8;
        private readonly List<int> _chunkLast = new List<int>();
        private int _chunkFirst;
        /// <summary>The oldest frame still held: an older one asked for is this one.</summary>
        public int OldestFrame { get; private set; }
        private readonly List<int> _frameChunk = new List<int>();
        private readonly List<int> _frameAt = new List<int>();
        private readonly List<bool> _absolute = new List<bool>();
        private readonly List<int[]> _keys = new List<int[]>();
        private int[] _head;
        private int[] _rebuiltSerial, _rebuiltFrame;
        private readonly List<WeaponInfo> _weapons = new List<WeaponInfo>();
        private readonly List<LooseWeapon> _loose = new List<LooseWeapon>();
        private readonly List<LooseWeapon> _loosePool = new List<LooseWeapon>();
        private readonly List<LiveArrow> _arrows = new List<LiveArrow>(), _arrowPool = new List<LiveArrow>();
        private readonly List<LiveBow> _bows = new List<LiveBow>(), _bowPool = new List<LiveBow>();
        private readonly List<ShieldInfo> _shields = new List<ShieldInfo>();
        private readonly List<string> _kinds = new List<string>();
        private readonly List<string> _texts = new List<string> { "" };
        private readonly List<FightEvent> _events = new List<FightEvent>();
        private readonly ConditionalWeakTable<FrameBuffer, Decoder> _decoders = new ConditionalWeakTable<FrameBuffer, Decoder>();

        public LiveJsFrames() : this(DefaultChunkBytes) { }

        /// <summary>A source whose frame store uses chunks of <paramref name="chunkBytes"/> (tests make them small to cross many boundaries).</summary>
        public LiveJsFrames(int chunkBytes)
        {
            if (chunkBytes < 1) throw new ArgumentOutOfRangeException(nameof(chunkBytes));
            _chunkBytes = chunkBytes;
        }

        /// <summary>The chunks of the frame store held (for tests).</summary>
        public int ChunkCount => _chunks.Count - _chunkFirst;

        private sealed class Decoder
        {
            public int[] State;
            public int Frame = -1;
        }

        /// <summary>The bout's number in its sidecar, and the world's hash as made (ready).</summary>
        public int Bout { get; private set; }
        public uint MadeHash { get; private set; }
        /// <summary>The status of the last tick (or of the start), null before the first.</summary>
        public LiveStatus Status { get; private set; }
        /// <summary>The statuses that have come (each tick's one).</summary>
        public int Statuses { get; private set; }
        /// <summary>Raised on the main thread when a status has been applied (the tick's frames are all in).</summary>
        public event Action<LiveJsFrames> StatusArrived;
        /// <summary>The fight's soft ground and fires (slice U-PLACEFX; <see cref="IFrameSource.PlaceFx"/>): set by whoever knows the place (CSharpSim, from the sim's world), None until then.</summary>
        public Hacs.Sim.Engine.PlaceFxView PlaceFx { get; set; } = Hacs.Sim.Engine.PlaceFxView.None;
        public Func<double, double, double, double> Floor => PlaceFx?.Floor;
        /// <summary>(U-WEATHER) The weather a custom battle was chosen to be fought in (a preset key of the place), null for any other bout or producer; set with <see cref="PlaceFx"/>, read by LiveWatch before the place's look is applied.</summary>
        public string WeatherKey { get; set; }
        /// <summary>(U-WEATHER) The bout's real place key, in-process only (the header blanks all but four places). Set, it fills <see cref="Arena"/>'s Place in memory where the header left it empty; the recorded bytes and the arena's features stay as they came.</summary>
        public string PlaceKey
        {
            get => _placeKey;
            set
            {
                _placeKey = value;
                ArenaInfo arena = Arena;
                if (arena != null && string.IsNullOrEmpty(arena.Place) && !string.IsNullOrEmpty(value)) arena.Place = value;
            }
        }
        private string _placeKey;
        /// <summary>The wounds as they came: a wounds file's records, growing (FX-B's blood reads it as it reads a file).</summary>
        public WoundRecord Wounds { get; private set; } = WoundRecord.Live("");
        /// <summary>The bout's own recording (sim.js createRecorder, JSON: replayRecording fights it again), once it has ended.</summary>
        public string Recording { get; set; }
        /// <summary>The bout's error (the sidecar's text), if it threw.</summary>
        public string Failure { get; set; }
        /// <summary>The man played as the last tick left him (PROTOCOL.md 0x8a; null while nobody is played).</summary>
        public LivePlayer Player { get; private set; }
        /// <summary>The fight's end as the page's banner says it (PROTOCOL.md 0x8b), once it has come.</summary>
        public LiveBanner Banner { get; private set; }
        /// <summary>The events the page's pace and feel read (PROTOCOL.md 0x8c), in order, each once: <see cref="LiveFeel"/> hears them (drained by the watch).</summary>
        public readonly System.Collections.Generic.Queue<FeelEvent> Feel = new System.Collections.Generic.Queue<FeelEvent>();
        /// <summary>Slice V2 (live/look.mjs, the look packet): the blows not yet shown by the small views (the sweat off the struck place, the blood on the blade), and what the views of the man played read of him and the men about him (null: nobody played, or nothing said yet).</summary>
        public readonly System.Collections.Generic.Queue<LookBlow> Blows = new System.Collections.Generic.Queue<LookBlow>();
        public LookMe Me { get; private set; }
        /// <summary>(hud-rest, the HUD packet 0x92, C# producer only) The fight HUD's extras: nausea, chill, the generals, a defeat awaiting Conclude. Empty from the Node sidecar.</summary>
        public readonly LiveHudExtras Hud = new LiveHudExtras();

        /// <summary>The header has come: the fighters and the arena are known.</summary>
        public bool HasHeader => _h != null;
        /// <summary>The start's answer is in (the header, frame 0 and its status): the viewer may open it.</summary>
        public bool Opened => _h != null && Status != null && _frameAt.Count > 0;

        public string Title => _h?.Title ?? "";
        public string Key => _h?.Key ?? "live";
        public int FrameCount => _frameAt.Count;
        public bool Live => true;
        public int FighterCount => _h?.Fighters.Length ?? 0;
        public float FrameSeconds => _h?.FrameSeconds ?? 1f / 60f;
        public ArenaInfo Arena => _h?.Arena;
        public FighterInfo Fighter(int index) => _h.Fighters[index];
        public int RebuiltSerial(int index) => _rebuiltSerial != null && index >= 0 && index < _rebuiltSerial.Length ? _rebuiltSerial[index] : 0;
        public int RebuiltFrame(int index) => _rebuiltFrame != null && index >= 0 && index < _rebuiltFrame.Length ? _rebuiltFrame[index] : 0;
        /// <summary>Raised on the main thread when a REBUILT packet has been applied: the man's index. <see cref="Fighter"/> is already his new record, and <see cref="RebuiltSerial"/> his count.</summary>
        public event Action<int> FighterRebuilt;
        public IReadOnlyList<WeaponInfo> Weapons => _weapons;
        // (as they were at the frame drawn, not at the newest answer: Told)
        public IReadOnlyList<LooseWeapon> Loose => ToldAt()?.Shown ?? _loose;
        public IReadOnlyList<LiveArrow> Arrows => ToldAt()?.Arrows ?? _arrows;
        public IReadOnlyList<LiveBow> Bows => ToldAt()?.Bows ?? _bows;
        public IReadOnlyList<ShieldInfo> Shields => _shields;
        public IReadOnlyList<FightEvent> Events => _events;
        public bool HasArms => _h != null && _h.Version >= RecordedJsFrames.ArmsVersion;
        public int FileVersion => _h?.Version ?? 0;
        public HrplHeader HeaderRead => _h;

        /// <summary>The frame to draw now (fractional): newest − 1 + since of the last status, within the frames there are; −1 before any.</summary>
        public double DrawAt
        {
            get
            {
                if (Status == null || Status.Frames < 1) return -1;
                int newest = Math.Min(Status.Frames, FrameCount) - 1;
                return Math.Clamp(newest - 1 + (double)Status.Since, 0, newest);
            }
        }

        /// <summary>(lane smooth-near) The frame the viewer drew last (fractional; −1 none), set by it: the shots are drawn back along their flight to it.</summary>
        public double DrawnFrame { get; set; } = -1;
        /// <summary>(lane smooth-near) The newest frame when the arrows (<see cref="Arrows"/>) were last told: where they are is where they were then.</summary>
        public int ShotsFrame { get; private set; }

        /// <summary>
        /// (lane smooth-near) Seconds from the frame the arrows were told at to the frame drawn (a frame at most past it), within
        /// <paramref name="most"/>: an arrow in flight is drawn that far along its flight, so it moves with the men drawn rather than by the answers.
        /// </summary>
        public float ShotsAge(float most)
        {
            if (DrawnFrame < 0) return 0f;
            // (told at the frame drawn or the one before it: a part of a frame on, or back)
            Told then = ToldAt();
            double age = (DrawnFrame - (then != null ? then.Frame : ShotsFrame)) * FrameSeconds;
            return age > 0 ? then != null ? (float)Math.Min(age, FrameSeconds) : 0f : age < -most ? -most : (float)age;
        }

        public bool HasExprFor(int fighter) => _h != null && _h.ExprSlot[fighter] >= 0;

        public bool ReadExpr(int frame, int fighter, FaceExprFrame into)
        {
            int slot = _h.ExprSlot[fighter];
            if (slot < 0 || FrameCount == 0) return false;
            frame = Math.Clamp(frame, OldestFrame, FrameCount - 1);
            into.Read(_chunks[_frameChunk[frame]], HrplReader.ExprAt(_h, _frameAt[frame], _absolute[frame]) + slot * _h.ExprStride);
            return true;
        }

        /// <summary>HRPL v13: the man's head side and out kind at <paramref name="frame"/> (default, both 0, for a man with no EXPR record and in a v12 stream).</summary>
        public EraExpr ReadEraExpr(int frame, int fighter)
        {
            int slot = _h == null ? -1 : _h.ExprSlot[fighter];
            if (slot < 0 || FrameCount == 0 || _h.Version < RecordedJsFrames.EraVersion) return default;
            frame = Math.Clamp(frame, OldestFrame, FrameCount - 1);
            return EraExpr.At(_chunks[_frameChunk[frame]], HrplReader.ExprAt(_h, _frameAt[frame], _absolute[frame]) + slot * _h.ExprStride);
        }

        public FrameBuffer CreateBuffer()
        {
            var horse = new int[FighterCount];
            for (int i = 0; i < horse.Length; i++) horse[i] = _h.Fighters[i].Horse?.FloatCount ?? 0;
            var buffer = new FrameBuffer(horse.Length, horse);
            DecoderOf(buffer);
            return buffer;
        }

        private Decoder DecoderOf(FrameBuffer buffer)
        {
            if (_decoders.TryGetValue(buffer, out Decoder decoder)) return decoder;
            decoder = new Decoder { State = new int[_h.ChannelsPerFrame] };
            _decoders.Add(buffer, decoder);
            return decoder;
        }

        public void ReadFrame(int frame, FrameBuffer into)
        {
            if (FrameCount == 0) return;
            frame = Math.Clamp(frame, OldestFrame, FrameCount - 1);
            Decoder decoder = DecoderOf(into);
            Advance(decoder, frame);
            HrplReader.Fill(_h, _chunks[_frameChunk[frame]], _frameAt[frame], _absolute[frame], decoder.State, frame, into);
        }

        /// <summary>Quantised absolute channels of a frame (as <see cref="RecordedJsFrames.AbsoluteChannels"/>: for tests).</summary>
        public int[] AbsoluteChannels(int frame)
        {
            var buffer = CreateBuffer();
            Decoder decoder = DecoderOf(buffer);
            Advance(decoder, Math.Clamp(frame, OldestFrame, FrameCount - 1));
            return (int[])decoder.State.Clone();
        }

        private void Advance(Decoder decoder, int frame)
        {
            if (decoder.Frame == frame) return;
            int start;
            if (decoder.Frame >= OldestFrame && decoder.Frame < frame && frame - decoder.Frame <= KeyEvery) start = decoder.Frame;
            else
            {
                start = frame / KeyEvery * KeyEvery;
                Array.Copy(_keys[start / KeyEvery], decoder.State, _h.ChannelsPerFrame);
            }
            for (int k = start + 1; k <= frame; k++) Step(k, decoder.State);
            decoder.Frame = frame;
        }

        private void Step(int frame, int[] state)
        {
            if (_absolute[frame]) HrplReader.SetAbsolute(_h, _chunks[_frameChunk[frame]], _frameAt[frame], state);
            else HrplReader.AddDeltas(_h, _chunks[_frameChunk[frame]], _frameAt[frame], state);
        }

        // ---- the packets

        /// <summary>
        /// One of the bout's packets (its kind and payload, PROTOCOL.md): ready, header, table, frame, events, wounds, status. Returns true for a status
        /// (the tick's answer is complete). Main thread only. Throws <see cref="InvalidDataException"/> for a packet out of order.
        /// </summary>
        public bool Apply(byte kind, byte[] payload, int length, Hacs.Game.Frames.SoundFrame sound = null, Hacs.Game.Frames.LooseFrame loose = null)
        {
            var c = new HrplCursor(payload);
            switch (kind)
            {
                case Ready:
                    _loose.Clear();
                    _tolds = 0;
                    _toldAt = null;
                    _toldFor = double.NaN;
                    _arrows.Clear();
                    ShotsFrame = FrameCount - 1;
                    _bows.Clear();
                    Bout = (int)c.U32();
                    MadeHash = c.U32();
                    return false;
                case Header:
                {
                    c.U32(); // tablesAt: where a file splices the tables in (not needed to read it)
                    var bytes = new byte[length - 4];
                    Array.Copy(payload, 4, bytes, 0, bytes.Length);
                    _h = HrplHeader.Read(bytes);
                    _weapons.AddRange(_h.Weapons);
                    _shields.AddRange(_h.Shields);
                    _head = new int[_h.ChannelsPerFrame];
                    _rebuiltSerial = new int[_h.Fighters.Length];
                    _rebuiltFrame = new int[_h.Fighters.Length];
                    Wounds = WoundRecord.Live(_h.Key);
                    return false;
                }
                case RebuiltKind:
                    ApplyRebuilt(payload, length);
                    return false;
                case Table:
                {
                    int table = c.U8(), index = c.U16();
                    c.U32();
                    switch (table)
                    {
                        case 0: Expect(index, _weapons.Count, "weapon"); _weapons.Add(HrplReader.Weapon(c)); break;
                        case 1: Expect(index, _shields.Count, "shield"); _shields.Add(HrplReader.Shield(c)); break;
                        case 2: Expect(index, _kinds.Count, "kind"); _kinds.Add(c.Str()); break;
                        case 3: Expect(index, _texts.Count, "text"); _texts.Add(c.Str()); break;
                        default: throw new InvalidDataException("live: no table " + table);
                    }
                    return false;
                }
                case Frame:
                    AddFrame(payload, length);
                    return false;
                case EventsKind:
                {
                    int count = c.U16();
                    int first = _events.Count;
                    float q = _h.Quantum;
                    for (int i = 0; i < count; i++)
                    {
                        uint frame = c.U32();
                        int k = c.U8(), a = c.I16(), b = c.I16(), text = c.U16(), x = c.I32(), y = c.I32(), z = c.I32();
                        _events.Add(new FightEvent { Frame = (int)frame, Kind = _kinds[k], A = a, B = b, Text = _texts[text], Point = new Vector3(x * q, y * q, Hacs.Sim.SimSpace.Z(z) * q) });
                    }
                    for (int i = 0; i < count; i++)
                    {
                        FightEvent e = _events[first + i];
                        HrplReader.Impact(c, ref e);
                        _events[first + i] = e;
                    }
                    if (c.At != length) throw new InvalidDataException("live: an events packet's length");
                    return false;
                }
                case WoundsKind:
                    Wounds.ApplyPacket(payload, 0, length);
                    return false;
                case PlayerKind:
                    Player ??= new LivePlayer();
                    Player.Read(c, length);
                    return false;
                case FeelKind:
                    foreach (FeelEvent fe in UnityEngine.JsonUtility.FromJson<FeelPacket>(System.Text.Encoding.UTF8.GetString(payload, 0, length)).events) Feel.Enqueue(fe);
                    return false;
                case HudKind:
                    Hud.Read(UnityEngine.JsonUtility.FromJson<LiveHudExtras.Wire>(System.Text.Encoding.UTF8.GetString(payload, 0, length)));
                    return false;
                case LooseKind when loose != null:
                    ReadLoose(loose);
                    KeepLoose();
                    return false;
                case LooseKind:
                {
                    LoosePacket packet = UnityEngine.JsonUtility.FromJson<LoosePacket>(System.Text.Encoding.UTF8.GetString(payload, 0, length));
                    LooseRow[] rows = packet.w;
                    _loose.Clear();
                    // (the shots: the JS vectors into Unity's axes, z negated; pooled as the loose weapons are)
                    _arrows.Clear();
                    for (int i = 0; i < packet.a.Length; i++)
                    {
                        ArrowRow row = packet.a[i];
                        if (row.o == null || row.v == null || row.o.Length < 3 || row.v.Length < 3) continue;
                        if (_arrows.Count >= _arrowPool.Count) _arrowPool.Add(new LiveArrow());
                        LiveArrow arrow = _arrowPool[_arrows.Count];
                        arrow.At = new UnityEngine.Vector3(row.o[0], row.o[1], Hacs.Sim.SimSpace.Z(row.o[2]));
                        arrow.Flight = new UnityEngine.Vector3(row.v[0], row.v[1], Hacs.Sim.SimSpace.Z(row.v[2]));
                        arrow.Landed = row.l != 0;
                        arrow.Length = row.n;
                        _arrows.Add(arrow);
                    }
                    _bows.Clear();
                    for (int i = 0; i < packet.b.Length; i++)
                    {
                        BowRow row = packet.b[i];
                        if (row.h == null || row.h.Length < 3) continue;
                        if (_bows.Count >= _bowPool.Count) _bowPool.Add(new LiveBow());
                        LiveBow bow = _bowPool[_bows.Count];
                        bow.Fighter = row.f;
                        bow.Draw = row.d;
                        bow.Handle = row.hd;
                        bow.Length = row.ln;
                        bow.Hand = new UnityEngine.Vector3(row.h[0], row.h[1], Hacs.Sim.SimSpace.Z(row.h[2]));
                        _bows.Add(bow);
                    }
                    for (int i = 0; i < rows.Length; i++)
                    {
                        // (the buffer's arms hold the JS vectors with z negated: HrplReader.CopyPoints)
                        // (pooled: no new object per row per packet)
                        if (i >= _loosePool.Count) _loosePool.Add(new LooseWeapon());
                        LooseWeapon one = _loosePool[i];
                        one.Kind = rows[i].k; one.Dropped = rows[i].d != 0; one.Shield = 0;
                        for (int a = 0; a < 3; a++)
                        {
                            one.Arms[a] = rows[i].o[a]; one.Arms[3 + a] = rows[i].y[a]; one.Arms[6 + a] = rows[i].z[a];
                        }
                        one.Arms[2] = Hacs.Sim.SimSpace.Z(one.Arms[2]); one.Arms[5] = Hacs.Sim.SimSpace.Z(one.Arms[5]); one.Arms[8] = Hacs.Sim.SimSpace.Z(one.Arms[8]);
                        _loose.Add(one);
                    }
                    for (int i = 0; i < packet.s.Length; i++) AddShield(packet.s[i].k, packet.s[i].f, packet.s[i].o[0], packet.s[i].o[1], packet.s[i].o[2], packet.s[i].y[0], packet.s[i].y[1], packet.s[i].y[2], packet.s[i].z[0], packet.s[i].z[1], packet.s[i].z[2]);
                    KeepLoose();
                    return false;
                }
                case LookKind:
                {
                    LookPacket look = UnityEngine.JsonUtility.FromJson<LookPacket>(System.Text.Encoding.UTF8.GetString(payload, 0, length));
                    foreach (LookBlow blow in look.blows) Blows.Enqueue(blow);
                    if (look.has) Me = look.me.none ? null : look.me;
                    return false;
                }
                case SoundKind:
                    Hacs.Viewer.Audio.HacsAudio.Hear(payload, length, sound, _h != null && FrameCount > 0 ? (FrameCount - 1) * (double)FrameSeconds : double.NaN);
                    return false;
                case BannerKind:
                    Banner = UnityEngine.JsonUtility.FromJson<LiveBanner>(System.Text.Encoding.UTF8.GetString(payload, 0, length));
                    return false;
                case StatusKind:
                    Status ??= new LiveStatus();
                    Status.Read(c, length);
                    Statuses++;
                    StatusArrived?.Invoke(this);
                    return true;
                default:
                    return false;
            }
        }

        // Every change of what lies loose, stands in a wound or flies, by the newest frame it came with: a duel watched again shows them as they were then.
        private sealed class LooseThen { public int Frame; public LooseWeapon[] Arms; public LiveArrow[] Arrows; public LiveBow[] Bows; }
        private readonly List<LooseThen> _looseThen = new List<LooseThen>();
        /// <summary>The fights whose loose things are kept (men at most).</summary>
        public const int LooseKeptMen = 24;

        /// <summary>
        /// What lay loose, flew or was drawn at one frame. The men are drawn a frame or two behind the newest answer; these are too, by the same frame and the same blend (<see cref="FrameBuffer.Blend"/>:
        /// what a man holds is the earlier frame's to halfway), so a weapon let go passes from his hands to the wound or the ground in one drawn frame. Drawn as the newest answer had
        /// them, a blade held in a wound was drawn twice for those frames, two shafts out of one hand, and for as long as the fight stood paused on them.
        /// </summary>
        private sealed class Told
        {
            public int Frame;
            public readonly List<LooseWeapon> Arms = new List<LooseWeapon>(), ArmPool = new List<LooseWeapon>(), Shown = new List<LooseWeapon>(), ShownPool = new List<LooseWeapon>();
            public readonly List<LiveArrow> Arrows = new List<LiveArrow>(), ArrowPool = new List<LiveArrow>();
            public readonly List<LiveBow> Bows = new List<LiveBow>(), BowPool = new List<LiveBow>();
        }

        private const int ToldKept = 8;
        private readonly Told[] _told = new Told[ToldKept];
        private int _tolds;
        private double _toldFor = double.NaN;
        private int _toldBy = -1;
        private Told _toldAt;
        private static readonly Told Nothing = new Told();

        private static T Pooled<T>(List<T> pool, int i) where T : new()
        {
            while (i >= pool.Count) pool.Add(new T());
            return pool[i];
        }

        /// <summary>The newest answer's loose things kept with the frame they are of, over the oldest kept.</summary>
        private void Tell()
        {
            Told told = _told[_tolds % ToldKept] ??= new Told();
            _tolds++;
            told.Frame = Math.Max(0, FrameCount - 1);
            told.Arms.Clear(); told.Arrows.Clear(); told.Bows.Clear();
            for (int i = 0; i < _loose.Count; i++)
            {
                LooseWeapon one = Pooled(told.ArmPool, i);
                one.Kind = _loose[i].Kind;
                one.Dropped = _loose[i].Dropped;
                one.Shield = _loose[i].Shield;
                Array.Copy(_loose[i].Arms, one.Arms, one.Arms.Length);
                told.Arms.Add(one);
            }
            for (int i = 0; i < _arrows.Count; i++)
            {
                LiveArrow one = Pooled(told.ArrowPool, i);
                one.At = _arrows[i].At; one.Flight = _arrows[i].Flight; one.Landed = _arrows[i].Landed; one.Length = _arrows[i].Length;
                told.Arrows.Add(one);
            }
            for (int i = 0; i < _bows.Count; i++)
            {
                LiveBow one = Pooled(told.BowPool, i);
                one.Fighter = _bows[i].Fighter; one.Draw = _bows[i].Draw; one.Handle = _bows[i].Handle; one.Length = _bows[i].Length; one.Hand = _bows[i].Hand;
                told.Bows.Add(one);
            }
        }

        /// <summary>The loose things of the frame drawn, the weapons between two of them blended as the men are; null: none kept so old (<see cref="LooseAt"/>'s, or the newest).</summary>
        private Told ToldAt()
        {
            if (DrawnFrame < 0 || _tolds == 0) return null;
            if (_toldFor == DrawnFrame && _toldBy == _tolds) return _toldAt;
            _toldFor = DrawnFrame;
            _toldBy = _tolds;
            int whole = (int)Math.Floor(DrawnFrame + 0.5), at = _tolds - 1, oldest = Math.Max(0, _tolds - ToldKept);
            while (at >= oldest && _told[at % ToldKept].Frame > whole) at--;
            // (before the first answer that had any there was nothing; older than those kept, what LooseAt has put back)
            if (at < oldest) return _toldAt = oldest == 0 ? Nothing : null;
            Told told = _told[at % ToldKept];
            // (a run of answers with nothing changed sends none: only the answer of the next frame or two is a move from this one)
            Told next = at + 1 < _tolds ? _told[(at + 1) % ToldKept] : null, before = at > oldest ? _told[(at - 1) % ToldKept] : null;
            Told other = DrawnFrame >= told.Frame ? next : before;
            float share = other == null || other.Frame == told.Frame || Math.Abs(other.Frame - told.Frame) > 3 ? 0f : Mathf.Clamp01((float)((DrawnFrame - told.Frame) / (other.Frame - told.Frame)));
            told.Shown.Clear();
            for (int i = 0; i < told.Arms.Count; i++)
            {
                LooseWeapon arm = told.Arms[i], shown = Pooled(told.ShownPool, i), to = share > 0f && i < other.Arms.Count && other.Arms[i].Kind == arm.Kind && other.Arms[i].Shield == arm.Shield ? other.Arms[i] : arm;
                if (Mathf.Abs(to.Arms[0] - arm.Arms[0]) + Mathf.Abs(to.Arms[1] - arm.Arms[1]) + Mathf.Abs(to.Arms[2] - arm.Arms[2]) > 0.8f) to = arm;
                shown.Kind = arm.Kind;
                shown.Dropped = arm.Dropped;
                shown.Shield = arm.Shield;
                for (int k = 0; k < shown.Arms.Length; k++) shown.Arms[k] = arm.Arms[k] + (to.Arms[k] - arm.Arms[k]) * share;
                told.Shown.Add(shown);
            }
            return _toldAt = told;
        }

        private void KeepLoose()
        {
            Tell();
            if (_h == null || _h.Fighters.Length > LooseKeptMen) return;
            var then = new LooseThen { Frame = Math.Max(0, FrameCount - 1), Arms = new LooseWeapon[_loose.Count], Arrows = new LiveArrow[_arrows.Count], Bows = new LiveBow[_bows.Count] };
            for (int i = 0; i < then.Arms.Length; i++)
            {
                then.Arms[i] = new LooseWeapon { Kind = _loose[i].Kind, Dropped = _loose[i].Dropped, Shield = _loose[i].Shield };
                Array.Copy(_loose[i].Arms, then.Arms[i].Arms, _loose[i].Arms.Length);
            }
            for (int i = 0; i < then.Arrows.Length; i++) then.Arrows[i] = new LiveArrow { At = _arrows[i].At, Flight = _arrows[i].Flight, Landed = _arrows[i].Landed, Length = _arrows[i].Length };
            for (int i = 0; i < then.Bows.Length; i++) then.Bows[i] = new LiveBow { Fighter = _bows[i].Fighter, Draw = _bows[i].Draw, Handle = _bows[i].Handle, Length = _bows[i].Length, Hand = _bows[i].Hand };
            _looseThen.Add(then);
        }

        /// <summary>Whether the fight can be watched again from its start: its every frame held, and what lay loose in it.</summary>
        public bool Whole => _h != null && OldestFrame == 0 && FrameCount > 1 && _h.Fighters.Length <= LooseKeptMen;

        /// <summary>The loose things as they were at <paramref name="frame"/> (the fight held meanwhile: the next packet, or the newest frame asked, brings back the present).</summary>
        public void LooseAt(int frame)
        {
            if (!Whole) return;
            _loose.Clear(); _arrows.Clear(); _bows.Clear();
            int at = _looseThen.Count - 1;
            while (at >= 0 && _looseThen[at].Frame > frame) at--;
            if (at < 0) return;
            _loose.AddRange(_looseThen[at].Arms); _arrows.AddRange(_looseThen[at].Arrows); _bows.AddRange(_looseThen[at].Bows);
        }

        /// <summary>The loose packet's things from its typed rows (the in-process path): what the JSON below gives, into the same pooled objects, the JS z negated.</summary>
        private void ReadLoose(Hacs.Game.Frames.LooseFrame rows)
        {
            _loose.Clear();
            _arrows.Clear();
            _bows.Clear();
            for (int i = 0; i < rows.Shots.Count; i++)
            {
                Hacs.Game.Frames.LooseFrame.ShotRow row = rows.Shots[i];
                if (i >= _arrowPool.Count) _arrowPool.Add(new LiveArrow());
                LiveArrow arrow = _arrowPool[i];
                arrow.At = new Vector3((float)row.Ox, (float)row.Oy, Hacs.Sim.SimSpace.Z((float)row.Oz));
                arrow.Flight = new Vector3((float)row.Vx, (float)row.Vy, Hacs.Sim.SimSpace.Z((float)row.Vz));
                arrow.Landed = row.Landed;
                arrow.Length = (float)row.Length;
                _arrows.Add(arrow);
            }
            for (int i = 0; i < rows.Bows.Count; i++)
            {
                Hacs.Game.Frames.LooseFrame.BowRow row = rows.Bows[i];
                if (i >= _bowPool.Count) _bowPool.Add(new LiveBow());
                LiveBow bow = _bowPool[i];
                bow.Fighter = row.Fighter;
                bow.Draw = (float)row.Draw;
                bow.Handle = (float)row.Handle;
                bow.Length = (float)row.Length;
                bow.Hand = new Vector3((float)row.Hx, (float)row.Hy, Hacs.Sim.SimSpace.Z((float)row.Hz));
                _bows.Add(bow);
            }
            for (int i = 0; i < rows.LooseArms.Count; i++)
            {
                Hacs.Game.Frames.LooseFrame.ArmRow row = rows.LooseArms[i];
                if (i >= _loosePool.Count) _loosePool.Add(new LooseWeapon());
                LooseWeapon one = _loosePool[i];
                one.Kind = row.Kind;
                one.Dropped = row.Dropped;
                one.Shield = 0;
                float[] arms = one.Arms;
                arms[0] = (float)row.Ox; arms[1] = (float)row.Oy; arms[2] = Hacs.Sim.SimSpace.Z((float)row.Oz);
                arms[3] = (float)row.Yx; arms[4] = (float)row.Yy; arms[5] = Hacs.Sim.SimSpace.Z((float)row.Yz);
                arms[6] = (float)row.Zx; arms[7] = (float)row.Zy; arms[8] = Hacs.Sim.SimSpace.Z((float)row.Zz);
                _loose.Add(one);
            }
            for (int i = 0; i < rows.Shields.Count; i++)
            {
                Hacs.Game.Frames.LooseFrame.ShieldRow row = rows.Shields[i];
                AddShield(row.Kind, row.Bearer, (float)row.Ox, (float)row.Oy, (float)row.Oz, (float)row.Yx, (float)row.Yy, (float)row.Yz, (float)row.Zx, (float)row.Zy, (float)row.Zz);
            }
        }

        // (a lost shield among the loose things, the JS vectors with z negated)
        private void AddShield(string kind, int bearer, float ox, float oy, float oz, float yx, float yy, float yz, float zx, float zy, float zz)
        {
            if (_loose.Count >= _loosePool.Count) _loosePool.Add(new LooseWeapon());
            LooseWeapon one = _loosePool[_loose.Count];
            one.Kind = kind;
            one.Dropped = true;
            one.Shield = bearer + 1;
            float[] arms = one.Arms;
            arms[0] = ox; arms[1] = oy; arms[2] = Hacs.Sim.SimSpace.Z(oz);
            arms[3] = yx; arms[4] = yy; arms[5] = Hacs.Sim.SimSpace.Z(yz);
            arms[6] = zx; arms[7] = zy; arms[8] = Hacs.Sim.SimSpace.Z(zz);
            _loose.Add(one);
        }

        // u32 frame, u16 who, then the man's header block (HrplHeader.ReadFighter): replaces his record; the frames' layout must be what it was
        private void ApplyRebuilt(byte[] payload, int length)
        {
            if (_h == null) throw new InvalidDataException("live: a rebuilt packet before the header");
            var c = new HrplCursor(payload);
            int frame = (int)c.U32(), who = c.U16();
            if (who >= _h.Fighters.Length) throw new InvalidDataException("live: rebuilt fighter " + who + " of " + _h.Fighters.Length);
            FighterInfo old = _h.Fighters[who], made = HrplHeader.ReadFighter(c, payload, _h.Version, who);
            if (c.At != length) throw new InvalidDataException("live: a rebuilt packet's length");
            if ((made.Horse?.FloatCount ?? 0) != (old.Horse?.FloatCount ?? 0)) throw new InvalidDataException("live: fighter " + who + " rebuilt with another horse; the frames' layout is fixed");
            if (_h.Version >= RecordedJsFrames.ExprVersion && (made.Body?.Base != null) != (_h.ExprSlot[who] >= 0)) throw new InvalidDataException("live: fighter " + who + " rebuilt in or out of the EXPR block's men; the frames' layout is fixed");
            _h.Fighters[who] = made;
            _rebuiltSerial[who]++;
            _rebuiltFrame[who] = frame;
            FighterRebuilt?.Invoke(who);
        }

        private static void Expect(int index, int count, string table)
        {
            if (index != count) throw new InvalidDataException("live: " + table + " table entry " + index + " out of order (" + count + " held)");
        }

        private readonly Stack<int[]> _spareKeys = new Stack<int[]>();

        /// <summary>The oldest chunk, to be filled again from <paramref name="frame"/> on, its frames let go; null while they are to be kept.</summary>
        private byte[] Spared(int frame, int bytes)
        {
            if (ChunkCount < MostChunks || _chunkLast[_chunkFirst] >= frame - KeepFrames || _chunks[_chunkFirst].Length < bytes) return null;
            byte[] spared = _chunks[_chunkFirst];
            _chunks[_chunkFirst] = null;
            // (A frame is read from the keyframe before it: the oldest held is the first keyframe after the frames gone.)
            int oldest = (_chunkLast[_chunkFirst] + KeyEvery) / KeyEvery * KeyEvery;
            _chunkFirst++;
            for (int k = OldestFrame / KeyEvery; k < oldest / KeyEvery && k < _keys.Count; k++)
            {
                if (_keys[k] != null) _spareKeys.Push(_keys[k]);
                _keys[k] = null;
            }
            OldestFrame = oldest;
            return spared;
        }

        // u32 frame, u8 flags (1: keyframe, absolute channels), then the HRPL frame's bytes
        private void AddFrame(byte[] payload, int length)
        {
            var c = new HrplCursor(payload);
            int frame = (int)c.U32();
            bool absolute = (c.U8() & 1) != 0 || frame == 0;
            if (_h == null) throw new InvalidDataException("live: a frame before the header");
            if (frame != _frameAt.Count) throw new InvalidDataException("live: frame " + frame + " after " + (_frameAt.Count - 1));
            int bytes = length - 5;
            int want = (absolute ? _h.AbsoluteBytes : _h.DeltaBytes) + _h.ExprBytes;
            if (bytes != want) throw new InvalidDataException("live: frame " + frame + " has " + bytes + " bytes, its layout " + want);
            if (_chunks.Count == 0 || _chunkUsed + bytes > _chunks[_chunks.Count - 1].Length)
            {
                _chunks.Add(Spared(frame, bytes) ?? new byte[Math.Max(_chunkBytes, bytes)]);
                _chunkLast.Add(frame);
                _chunkUsed = 0;
            }
            _chunkLast[_chunks.Count - 1] = frame;
            Array.Copy(payload, 5, _chunks[_chunks.Count - 1], _chunkUsed, bytes);
            _frameChunk.Add(_chunks.Count - 1);
            _frameAt.Add(_chunkUsed);
            _absolute.Add(absolute);
            _chunkUsed += bytes;
            Step(frame, _head);
            if (frame % KeyEvery == 0)
            {
                int[] key = _spareKeys.Count > 0 ? _spareKeys.Pop() : new int[_head.Length];
                Array.Copy(_head, key, _head.Length);
                _keys.Add(key);
            }
            Wounds.BeginFrame(frame);
        }
    }

    /// <summary>A tick's status (PROTOCOL.md 0x88): the clock, the hash, the verdict, and the page's HUD numbers for every man.</summary>
    public sealed class LiveStatus
    {
        public const int FlagCut = 1, FlagVerdict = 2;
        /// <summary>Frames sent in the bout (the newest is Frames − 1); this tick's steps; flags (1 the budget cut it, 2 the fight has its verdict).</summary>
        public int Frames, Steps, Flags;
        /// <summary>The share of a step the clock is past the newest frame.</summary>
        public float Since;
        /// <summary>The tick's time in the sidecar, of which stepping and writing the frames (ms); its resident memory (MB).</summary>
        public float Ms, SimMs, RecMs, Rss;
        /// <summary>world.time (s).</summary>
        public double Time;
        /// <summary>sim.js worldHash now.</summary>
        public uint Hash;
        /// <summary>0 none yet, 1 red, 2 blue, 3 a draw; how ('last', 'collapsed', 'time'); when the defeat was first called (s).</summary>
        public int Winner;
        public string How = "";
        public double VerdictSince;
        /// <summary>orders.lock (−1 none).</summary>
        public int Lock;
        public LiveMan[] Men = Array.Empty<LiveMan>();

        public string HashText => Hash.ToString("x8");

        internal void Read(HrplCursor c, int length)
        {
            Frames = (int)c.U32();
            Steps = c.U16();
            Flags = c.U8();
            Since = c.F32();
            Ms = c.F32(); SimMs = c.F32(); RecMs = c.F32(); Rss = c.F32();
            Time = c.F64();
            Hash = c.U32();
            Winner = c.U8();
            // (the verdict's word: made a string only when it changes)
            int n = c.U8();
            if (n == 0) How = "";
            else { c.At--; string how = c.Str(); if (how != How) How = how; }
            VerdictSince = c.F64();
            Lock = c.I16();
            int men = c.U16();
            if (Men.Length != men) Men = new LiveMan[men];
            for (int i = 0; i < men; i++)
            {
                Men[i] = new LiveMan
                {
                    State = c.U8(), Flags = c.U8(), Knockdowns = c.U8(),
                    Health = c.F32(), HealthDue = c.F32(), Stamina = c.F32(), Brain = c.F32(), Blood = c.F32(), Fear = c.F32(), Adrenaline = c.F32(), Confidence = c.F32(), HandSpeed = c.F32(),
                };
            }
            if (c.At != length) throw new InvalidDataException("live: a status packet's length");
        }
    }

    /// <summary>
    /// The man played (PROTOCOL.md 0x8a, pad.mjs state): what the follow camera (main.js followCamera) and the HUD (touch.js's buttons) read of
    /// him. In JS axes, the JS's own doubles; NaN for none.
    /// </summary>
    public sealed class LivePlayer
    {
        public const int Down = 1, Running = 2, Moving = 4, Locked = 8, Walking = 16, Crawling = 32, Guard = 64, AimBody = 128;
        public const int Art = 1, Swap = 2, Jump = 4, StepOut = 8, Deflects = 16;
        public int Fighter, Flags, More;
        /// <summary>His pelvis (a jump's from height in its gather and flight), his yaw, his walk's velocity on the floor (x, z).</summary>
        public double MeX, MeY, MeZ, Facing, VelocityX, VelocityZ;
        /// <summary>The way the stick or the keys ask him to go (x, z), NaN for none; the pelvis of the man locked on, NaN for none.</summary>
        public double IntentX, IntentZ, FoeX, FoeY, FoeZ;
        /// <summary>The special action F would do now (control.js contextAction), "" none.</summary>
        public string Action = "";

        public bool Is(int flag) => (Flags & flag) != 0;
        public bool Can(int more) => (More & more) != 0;
        public bool HasFoe => !double.IsNaN(FoeX);
        public bool HasIntent => !double.IsNaN(IntentX);

        internal void Read(HrplCursor c, int length)
        {
            Fighter = c.U16();
            Flags = c.U8();
            More = c.U8();
            MeX = c.F64(); MeY = c.F64(); MeZ = c.F64();
            Facing = c.F64();
            VelocityX = c.F64(); VelocityZ = c.F64();
            IntentX = c.F64(); IntentZ = c.F64();
            FoeX = c.F64(); FoeY = c.F64(); FoeZ = c.F64();
            int n = c.U8();
            if (n == 0) Action = "";
            else { c.At--; string action = c.Str(); if (action != Action) Action = action; }
            if (c.At != length) throw new InvalidDataException("live: a player packet's length");
        }
    }

    /// <summary>The fight's end as the page's banner says it (PROTOCOL.md 0x8b; main.js 1499-1516).</summary>
    [Serializable]
    public sealed class LiveBanner
    {
        public string winner, kind, name, text;
        public bool battle;
    }

    /// <summary>
    /// The HUD packet's reading (<see cref="LiveJsFrames.HudKind"/>): who is sick or cold, who commands, and whether a defeat awaits Conclude. Pure data,
    /// no Unity API beyond the wire class JsonUtility fills.
    /// </summary>
    public sealed class LiveHudExtras
    {
        [System.Serializable] public sealed class Wire { public float[] s = new float[0]; public int[] g = new int[0]; public int p; public float[] r = new float[0]; }

        private Wire _wire = new Wire();
        /// <summary>A defeat stands called, not yet the verdict (the Conclude button shows).</summary>
        public bool VerdictPending => _wire.p != 0;

        internal void Read(Wire wire)
        {
            _wire = wire ?? new Wire();
            for (int i = 0; i < _wire.g.Length; i++) if (!_named.Contains(_wire.g[i])) _named.Add(_wire.g[i]);
        }

        private readonly System.Collections.Generic.List<int> _named = new System.Collections.Generic.List<int>();

        /// <summary>
        /// Every man the packets have named as commanding his side this bout, in the order first named: the sides' generals as the bout was set up first, then each
        /// successor (the packet names only the men still up, and the sim runs ahead of the picture: a general killed in the first second is gone from
        /// <see cref="IsGeneral"/> before the picture has shown him).
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<int> Named => _named;

        /// <summary>The man's nausea and chill, 0..1 (0 where the packet names him not).</summary>
        public void Afflictions(int man, out float nausea, out float chill)
        {
            nausea = 0f; chill = 0f;
            for (int i = 0; i + 2 < _wire.s.Length; i += 3)
                if ((int)_wire.s[i] == man) { nausea = _wire.s[i + 1]; chill = _wire.s[i + 2]; return; }
        }

        /// <summary>The sandbox's reading: the packet carries fighting ratings (main.js renderHud shows them there only).</summary>
        public bool Sandbox => _wire.r.Length > 0;

        /// <summary>The man's fighting rating (roster.js ratingOf), false for none: not the sandbox, or a man not rated.</summary>
        public bool Rating(int man, out float rating)
        {
            rating = 0;
            for (int i = 0; i + 1 < _wire.r.Length; i += 2)
                if ((int)_wire.r[i] == man) { rating = _wire.r[i + 1]; return true; }
            return false;
        }

        /// <summary>The man commands his side in a Battle Mode fight.</summary>
        public bool IsGeneral(int man)
        {
            for (int i = 0; i < _wire.g.Length; i++) if (_wire.g[i] == man) return true;
            return false;
        }
    }

    /// <summary>A man's HUD numbers in a status (main.js updateHud, healthbar.js).</summary>
    public struct LiveMan
    {
        public const int Player = 1, Panicked = 2, Dazed = 4, Reeling = 8, BleedingFast = 16;
        /// <summary>0 up (or rising), 1 down, 2 out.</summary>
        public int State, Flags, Knockdowns;
        public float Health, HealthDue, Stamina, Brain, Blood, Fear, Adrenaline, Confidence, HandSpeed;
    }
}
