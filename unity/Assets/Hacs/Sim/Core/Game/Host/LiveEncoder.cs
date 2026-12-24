// hrpl.mjs createEncoder as the live sidecar uses it (`live: true`), and woundLog with `keep: false` (slice B4): the C# frame records of B2-3, B2b
// and CUES (Game/Frames), each proven alone byte for byte by the frames harness (Tests/Frames/FrameRecordTests.cs), put together in the order
// hrpl.mjs writes them. The header (writeHeader: ARENA, the tables as they stand, COUNT, each man's FIGHTER, BODY, BASE, HORSE, OUTFIT, FACE,
// TACK, CROWD), a frame (writeFrame: each man's head and channels, absolute on frame 0 and on a keyframe, i16 deltas else, a delta that does not
// fit making the frame a keyframe live; then the EXPR block), the new kept events (collect) and the wounds a frame added (woundLog's frame).
// Nothing is kept for a file: the live packets are all that is written.
using System;
using System.Collections.Generic;
using Hacs.Game.Frames;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>One bout's encoder (hrpl.mjs createEncoder over the world as made, `live: true`).</summary>
    public sealed class LiveEncoder
    {
        private readonly Tables _t;
        private readonly World _world;
        private readonly HrplSpec _spec;
        private readonly HrplArena _arena;
        private readonly int[] _templates;
        private readonly HrplFaceRecord[] _faces;
        private readonly HrplFaceManifest _faceManifest;
        private readonly HrplCrowdKeys _crowdKeys;
        private readonly int[] _exprMen;
        private readonly HrplFaceState[] _expr;
        private readonly int _version;
        private readonly RiderEra _era;
        // (v13, K-ERA: each man's last blow to the head, the way it came from (a landed event's normal), and how far the world's events are read for it)
        private readonly double[][] _headBlow;
        private int _blowsSeen;
        // (WriteFrame's per-man heads and channel buffers, made the first frame)
        private HrplHead[] _heads;
        private double[][] _channels;

        /// <summary>The weapon and shield tables, each man's channels as last written, the mounts as made, the arms' drawing state.</summary>
        public readonly HrplFrameState State;
        /// <summary>The events' kind and text tables and how far the world's events are collected.</summary>
        public readonly HrplEventState Events = new HrplEventState();

        /// <summary>(U-WEATHER) The bout's real place key (the header's own expression, before it blanks a place the page does not draw); in-process only, never in the recorded bytes.</summary>
        public readonly string PlaceKey;

        public LiveEncoder(Tables t, World world, HrplSpec spec, HrplFaceManifest faces, int version = HrplHeaderRecords.Version, RiderEra era = null)
        {
            _era = era ?? RiderEra.None();
            if (version != HrplHeaderRecords.Version && version != HrplEra.Version && version != HrplRebuilt.Version && version != HrplSculpt.Version) throw new ArgumentOutOfRangeException(nameof(version), "the wire speaks HRPL " + HrplHeaderRecords.Version + " (the page's), " + HrplEra.Version + " (K-ERA's), " + HrplRebuilt.Version + " (K-ERA's with the REBUILT packet) or " + HrplSculpt.Version + " (and the made faces' sculpts)");
            _version = version;
            _headBlow = new double[world.Fighters.Count][];
            _t = t;
            _world = world;
            _spec = spec;
            IBoutView bout = world;
            _arena = HrplHeaderRecords.Arena(bout, spec);
            PlaceKey = HrplHeaderRecords.PlaceKeyOf(spec.Place, bout.Arena.Place, bout.Arena.Ring);
            int[] mounts = HrplFrames.MountsAtStart(bout);
            State = new HrplFrameState { MountOf = mounts, Previous = new int[bout.Men.Count][] };
            for (int i = 0; i < bout.Men.Count; i++)
            {
                int channels = 0;
                foreach (int count in HrplFrames.Layout(bout, State, i)) channels += count; // js-for-of
                State.Previous[i] = new int[channels];
            }
            _crowdKeys = new HrplCrowdKeys(t);
            _templates = HrplBody.Firsts(bout, _crowdKeys, true);
            _faceManifest = faces;
            _faces = HrplFaceRecords.Records(t, bout, faces, _crowdKeys);
            // (v8, G5c: each man drawn in full has his face's state, created from his id, which is his index)
            bool[] full = HrplBody.DrawnInFull(bout);
            var men = new List<int>();
            for (int i = 0; i < full.Length; i++) if (full[i]) men.Add(i);
            _exprMen = men.ToArray();
            _expr = new HrplFaceState[_exprMen.Length];
            for (int m = 0; m < _exprMen.Length; m++)
            {
                if (bout.Men[_exprMen[m]].Id != _exprMen[m]) throw new InvalidOperationException("replay: fighter " + _exprMen[m] + " has id " + bout.Men[_exprMen[m]].Id + "; the EXPR block's seeds are the indices");
                _expr[m] = HrplFace.Create(_exprMen[m]);
            }
        }

        /// <summary>hrpl.mjs writeHeader(out, frames): "HRPL" to the last man's CROWD, the tables as they stand. Returns where WEAPONS' count is.</summary>
        public int WriteHeader(HrplWriter out_, double frames)
        {
            IBoutView bout = _world;
            HrplHeaderRecords.WriteArena(out_, _spec, frames, _arena, _version);
            int tablesAt = out_.At;
            HrplHeaderRecords.WriteWeapons(out_, State);
            HrplHeaderRecords.WriteShields(out_, State);
            HrplHeader.WriteCount(out_, bout);
            // (the drawn-in-full flags and the crowd's colourings are the bout's, the same for every man: made once here, not once a man)
            bool[] full = HrplBody.DrawnInFull(bout);
            int[] colourings = HrplBody.Firsts(bout, _crowdKeys, false);
            for (int who = 0; who < bout.Men.Count; who++) WriteMan(out_, who, full, colourings);
            return tablesAt;
        }

        /// <summary>One man's block of the header, in the header's order: FIGHTER, BODY, BASE, HORSE, OUTFIT, FACE, TACK, CROWD, v13's ERA and v15's SCULPT.</summary>
        private void WriteMan(HrplWriter out_, int who, bool[] full, int[] colourings)
        {
            IBoutView bout = _world;
            IFighterView man = bout.Men[who];
            IMountView horse = State.MountOf[who] >= 0 ? bout.Mounts[State.MountOf[who]] : null;
            HrplHeaderRecords.WriteFighter(out_, bout, man, horse);
            HrplBody.Write(out_, HrplBody.Record(bout, man), _templates[who]);
            HrplBody.WriteBase(out_, bout, who, full);
            if (horse != null) { if (_version >= HrplEra.Version) HrplHeader.WriteHorse(out_, horse, HrplEra.Caparison(_t, _era, man)); else HrplHeader.WriteHorse(out_, horse); }
            HrplDress.Write(out_, bout, man);
            HrplFaceRecords.Write(out_, _faces[who]);
            if (horse != null) HrplHeader.WriteTack(out_, horse);
            HrplBody.WriteCrowd(out_, bout, who, colourings, full);
            if (_version >= HrplEra.Version) HrplEra.WriteFighter(out_, _t, _era, man, _faces[who], horse);
            if (_version >= HrplSculpt.Version) HrplSculpt.WriteFighter(out_, _faces[who]);
        }

        // ---- v14: a man rebuilt ------------------------------------------------------------------------------------------------------

        private readonly List<int> _rebuilt = new List<int>();

        /// <summary>Whether a man has been noted rebuilt (<see cref="MarkRebuilt"/>) and not yet taken (<see cref="TakeRebuilt"/>).</summary>
        public bool HasRebuilt => _rebuilt.Count > 0;

        /// <summary>
        /// The man of fighter id <paramref name="id"/> was made over (a remake or revive). Noted for the next frame to be written, where the packet
        /// goes out (<see cref="WriteRebuilt"/>); a stream below v14 notes nothing, and an id that is no man's is ignored.
        /// </summary>
        public void MarkRebuilt(int id)
        {
            if (_version < HrplRebuilt.Version) return;
            for (int i = 0; i < _world.Fighters.Count; i++)
            {
                if (_world.Fighters[i].Id != id) continue;
                if (!_rebuilt.Contains(i)) _rebuilt.Add(i);
                return;
            }
        }

        /// <summary>The men noted rebuilt (by index, each once, in the order first noted), and the note cleared.</summary>
        public int[] TakeRebuilt()
        {
            int[] taken = _rebuilt.ToArray();
            _rebuilt.Clear();
            return taken;
        }

        /// <summary>
        /// The REBUILT packet's payload for man <paramref name="who"/>, to apply from <paramref name="frame"/>: u32 frame, u16 who, then his header block
        /// made again from the man as he now is (his face and crowd shape too). Throws if the frames' layout for him would change.
        /// </summary>
        public void WriteRebuilt(HrplWriter out_, int who, int frame)
        {
            IBoutView bout = _world;
            int channels = 0;
            foreach (int count in HrplFrames.Layout(bout, State, who)) channels += count; // js-for-of
            if (channels != State.Previous[who].Length) throw new InvalidOperationException("replay: fighter " + who + " was rebuilt with " + channels + " channels, the frames hold " + State.Previous[who].Length);
            bool full = HrplBody.DrawnInFull(bout)[who];
            if (full != (Array.IndexOf(_exprMen, who) >= 0)) throw new InvalidOperationException("replay: fighter " + who + " was rebuilt " + (full ? "into" : "out of") + " the EXPR block's men; the frames' layout is fixed");
            _faces[who] = HrplFaceRecords.Records(_t, bout, _faceManifest, _crowdKeys)[who];
            _templates[who] = HrplBody.Firsts(bout, _crowdKeys, true)[who];
            out_.U32(frame);
            out_.U16(who);
            WriteMan(out_, who, HrplBody.DrawnInFull(bout), HrplBody.Firsts(bout, _crowdKeys, false));
        }

        /// <summary>hrpl.mjs collect(frame): the world's new kept events given to `frame` (the tables grown); with each its event.</summary>
        public List<HrplEvent> Collect(int frame, List<SimEvent> kept)
        {
            // (v14: the shots fired and where they came down are carried too; below it the records are the page's, byte for byte)
            return HrplEvents.Collect(_world, Events, frame, kept, _version >= HrplRebuilt.Version);
        }

        /// <summary>v13: the world's new events read for each man's last blow to the head (a landed or crash event on his head: its normal points from him toward the blow).</summary>
        private void ReadHeadBlows()
        {
            List<SimEvent> events = _world.Events;
            for (; _blowsSeen < events.Count; _blowsSeen++)
            {
                SimEvent e = events[_blowsSeen];
                if (e.Kind != "landed" && e.Kind != "crash") continue;
                if (!e.Defender.HasValue || e.Normal == null || e.Normal.Length < 3) continue;
                if (e.Target.Kind != JsKind.String || e.Target.Text != "head") continue;
                int id = (int)e.Defender.Value;
                if (id >= 0 && id < _headBlow.Length) _headBlow[id] = new[] { e.Normal[0], e.Normal[1], e.Normal[2] };
            }
        }

        /// <summary>hrpl.mjs writeFrame(frame, out, { key }) with `live`: returns whether the frame is absolute (frame 0, a keyframe asked for, or a delta that does not fit).</summary>
        /// <summary>
        /// (lane pace) Whether a man's channels are held this frame: a pose on foot the player does not perceive (a ghost, a far pose), up, off his
        /// own frame beat (spread by his id); at the deeper levels any coarse or posed man on foot he does not perceive. The man played, anyone in
        /// full detail, falling or mounted is written fresh every frame.
        /// </summary>
        /// <summary>(lane pace) Far poses' channels held off their frame beat at a pace level (PaceLevel.FrameEvery); false: every man fresh every frame.</summary>
        public bool HoldFar = true;

        private static bool HeldFar(Fighter fighter, int frame, PaceNow pace)
        {
            if (fighter.Mount != null || fighter.State != FighterStates.Up || fighter.Player == true || (frame + fighter.Id) % pace.FrameEvery == 0) return false;
            if (fighter.Detail == FighterDetails.Proxy && (fighter.Ghost == true || fighter.PoseFar == true)) return true;
            // (the deeper levels: a coarse or posed man the player does not perceive, too; never one in full detail)
            return pace.HoldUnperceived && fighter.Unperceived == true && (fighter.Detail == FighterDetails.Coarse || fighter.Detail == FighterDetails.Proxy);
        }

        public bool WriteFrame(int frame, HrplWriter out_, bool key)
        {
            IBoutView bout = _world;
            int men = bout.Men.Count;
            // (each man's channels are made in a buffer of his own kept from frame to frame: every place is written each frame)
            var heads = _heads ?? (_heads = new HrplHead[men]);
            var channels = _channels ?? (_channels = new double[men][]);
            PaceNow pace = _world.Engine.Pace;
            bool holding = HoldFar && pace.Level > 0 && pace.FrameEvery > 1 && frame > 0 && !key;
            for (int index = 0; index < men; index++)
            {
                // (in the source's order: the head's weapons enter the table as the held channels are made, then the arms' shield)
                heads[index] = HrplFrames.Head(bout, State, index);
                // (lane pace: a far pose off his frame beat keeps the channels he was last written with: the viewer holds him)
                if (holding && channels[index] != null && HeldFar(_world.Fighters[index], frame, pace)) continue;
                double[] all = channels[index] ?? (channels[index] = new double[State.Previous[index].Length]);
                int count = 0;
                try
                {
                    for (int s = 0; s < 5; s++) count += HrplFrames.ChannelsInto(bout, State, index, (HrplSection)s, all, count);
                }
                catch (IndexOutOfRangeException)
                {
                    // (more channels than the layout holds: the count's error, as it was)
                    throw new InvalidOperationException("replay: fighter " + index + " has more than the " + all.Length + " channels expected");
                }
                if (count != State.Previous[index].Length) throw new InvalidOperationException("replay: fighter " + index + " has " + count + " channels, expected " + State.Previous[index].Length);
            }
            bool absolute = frame == 0 || key;
            for (int index = 0; index < men && !absolute; index++)
            {
                double[] channel = channels[index];
                int[] last = State.Previous[index];
                for (int i = 0; i < channel.Length; i++)
                {
                    double delta = channel[i] - last[i];
                    if (delta <= 32767 && delta >= -32768) continue;
                    absolute = true;
                    break;
                }
            }
            for (int index = 0; index < men; index++)
            {
                HrplFrames.WriteHead(out_, heads[index]);
                HrplFrames.WriteChannels(out_, channels[index], State.Previous[index], 0, absolute);
            }
            // (v8: the EXPR block, after the last man; frame 0 the state as created, each later frame stepped by the frame's own time)
            if (_version >= HrplEra.Version) ReadHeadBlows();
            for (int m = 0; m < _exprMen.Length; m++)
            {
                HrplFace.WriteFrame(out_, _t, bout, _expr[m], _exprMen[m], frame == 0 ? 0 : _spec.Stride / HrplHeaderRecords.StepHz);
                if (_version >= HrplEra.Version) HrplEra.WriteExpr(out_, bout.Men[_exprMen[m]], _headBlow[_exprMen[m]]);
            }
            return absolute;
        }
    }

    /// <summary>A severed piece the wounds log has met (hrpl.mjs woundLog's pieces).</summary>
    public sealed class LivePiece
    {
        public double Id, Owner, Radius;
        public string Joint, Side;
        public double[] Cut;
    }

    /// <summary>hrpl.mjs woundLog(world, bloodMl, { keep: false }): what each frame added, for the live wounds packet.</summary>
    public sealed class LiveWounds
    {
        private readonly World _world;
        private readonly OrderedMap<double, LivePiece> _pieces = new OrderedMap<double, LivePiece>();
        private int _seen;
        /// <summary>Each man's blood (ml) as the fight was made.</summary>
        public readonly double[] Ml;

        public LiveWounds(Tables t, World world)
        {
            _world = world;
            Ml = new double[world.Fighters.Count];
            for (int i = 0; i < Ml.Length; i++) Ml[i] = Maiming.BloodMl(t, world.Fighters[i]);
        }

        /// <summary>The wound events (WOUND_EVENTS) logged since the last frame.</summary>
        public List<SimEvent> Fresh = new List<SimEvent>();
        /// <summary>Each man's blood lost now (`bloodLost ?? 0`).</summary>
        public double[] Lost;
        /// <summary>The pieces now, each with its row (x then q) and whether it is first met this frame.</summary>
        public List<(LivePiece Piece, double[] Row, bool Fresh)> Pieces = new List<(LivePiece, double[], bool)>();

        /// <summary>woundLog's frame(frame): after each frame's steps.</summary>
        public void Frame()
        {
            Fresh.Clear();
            for (; _seen < _world.Events.Count; _seen++)
            {
                SimEvent e = _world.Events[_seen];
                if (HrplEvents.IsWoundEvent(e.Kind)) Fresh.Add(e);
            }
            if (Lost == null || Lost.Length != _world.Fighters.Count) Lost = new double[_world.Fighters.Count];
            for (int i = 0; i < Lost.Length; i++) Lost[i] = _world.Fighters[i].BloodLost ?? 0;
            Pieces.Clear();
            if (_world.Debris == null) return;
            foreach (Debris debris in _world.Debris) // js-for-of
            {
                if (debris.Kind != "piece") continue;
                bool isNew = !_pieces.TryGetValue(debris.Id, out LivePiece piece);
                if (isNew)
                {
                    piece = new LivePiece { Id = debris.Id, Owner = debris.Owner ?? 0, Joint = debris.Joint ?? "", Side = debris.Side ?? "", Radius = debris.Radius, Cut = (double[])debris.Cut.Clone() };
                    _pieces[debris.Id] = piece;
                }
                var row = new double[debris.X.Length + debris.Q.Length];
                Array.Copy(debris.X, row, debris.X.Length);
                Array.Copy(debris.Q, 0, row, debris.X.Length, debris.Q.Length);
                Pieces.Add((piece, row, isNew));
            }
        }

        /// <summary>hrpl.mjs writePieceStatic.</summary>
        public static void WritePiece(HrplWriter out_, LivePiece piece)
        {
            out_.U16(piece.Id);
            out_.U16(piece.Owner);
            out_.Str(piece.Joint);
            out_.Str(piece.Side);
            out_.F64(piece.Radius);
            foreach (double value in piece.Cut) out_.F64(value); // js-for-of
        }
    }
}
