// livesim.mjs's packets in C# (slice B4): the hello, and the bout's start (:130), tick (:195), frames (:252 emitFrame), the page's banner (:327),
// feel (:341), look (:351), player (:366) and status (:388) packets, and the stop's recording (:422). Each written as livesim.mjs writes it, from
// the C# world (B4a's SimHost and HostPad step it as simworker.js and pad.mjs do).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Game.Control;
using Hacs.Game.Frames;
using Hacs.Game.Tutorial;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    public sealed partial class LiveHost
    {
        /// <summary>A bout and what the sidecar keeps of it (livesim.mjs:140 `bout`).</summary>
        private sealed class Bout
        {
            public int Number;
            public string Fight;
            public double? Seed;
            /// <summary>A start's own setup as the recording writes it (JSON), or null (a NAMED duel's: `{ fight, seed }`).</summary>
            public string SetupJson;
            public World World;
            /// <summary>A stage's own game's bout (Host/StageGame.cs); null in every battle.</summary>
            public StageBout Stage;
            public SimHost Host;
            public LiveEncoder Encoder;
            public LiveWounds Wounds;
            public int Frames;
            public int FeelSeen, LookSeen;
            public string LookMe;
            /// <summary>The loose packet last sent and whether it held any weapon (LoosePacket).</summary>
            public string LooseText;
            public bool LooseSent;
            /// <summary>The rows last sent in-process (LooseFrame), to tell a change.</summary>
            public LooseFrame LooseLast;
            /// <summary>(lane pace) Each still weapon's and arrow's text in the loose packet, kept from tick to tick (LooseCache).</summary>
            public readonly LooseCache Loose = new LooseCache();
            /// <summary>The HUD packet last sent (HudPacket).</summary>
            public string HudText;
            public bool Key, Bannered;
            /// <summary>(slice S5) The battle HUD's reader of this bout's world (BattleReading.cs).</summary>
            public readonly BattleTally Tally = new BattleTally();
            public int SentWeapons, SentShields, SentKinds, SentTexts = 1;
            public double[] Lost;
            /// <summary>(lane B4c) The game's entry the bout was made from, or null (a named duel, a start's own setup).</summary>
            public GameEntry Entry;
            public string WeatherKey;
            /// <summary>(slice S10) The tutorial's guide, for a tutorial entry's bout; else null.</summary>
            public TutorialGuide Guide;
            /// <summary>(slice u-tut2) The start that made this bout, to make it again when a tutorial's trainee dies.</summary>
            public DataNode Request;
            /// <summary>(slice U-PLACEFX) The soft ground and fires of the bout's place, read once, the first time asked.</summary>
            public PlaceFxView PlaceFx;
        }

        /// <summary>(slice u-tut2) The step a tutorial begun again resumes at, taken by the next start's guide (null: the first step).</summary>
        private string _resumeAt;

        private readonly HrplWriter _out = new HrplWriter(1 << 16);
        private readonly HrplWriter _frameBytes = new HrplWriter(1 << 16);
        // (lane smooth-near: main.js smoothProxies for each frame written; the world put back after)
        private readonly LiveProxyBlend _proxies = new LiveProxyBlend();

        /// <summary>
        /// (lane smooth-near) Each frame draws a big battle's poses between their beats, as the page draws them (main.js smoothProxies), so a man posed
        /// every few steps moves in every frame; only the frame changes, never the world. Off: the poses as stepped (a bench compares the two).
        /// </summary>
        public bool SmoothProxies = true;
        /// <summary>(lane smooth-near) The poses the last frame written drew between their beats.</summary>
        public int ProxiesBlended { get; private set; }
        // (one sound for the sidecar, livesim.mjs:41 createLiveSound: its voices go out once a bout)
        private readonly HrplCues _sound = new HrplCues();

        /// <summary>
        /// (slice P-SOUND) In-process only: a frame to put the tick's men in (null: none, the packet carries them as JSON), and the taking of that frame,
        /// called just before the sound packet is sent so the sender can pass it on beside the packet.
        /// </summary>
        public Func<SoundFrame> SoundRent;
        public Action<SoundFrame> SoundSend;
        /// <summary>In-process only, as <see cref="SoundRent"/>: a frame to put the tick's loose weapons, arrows and bows in (null: none, the packet carries them as JSON), and its taking, just before the packet it goes with.</summary>
        public Func<LooseFrame> LooseRent;
        public Action<LooseFrame> LooseSend;
        /// <summary>
        /// In-process only: an array of at least so many bytes for a frame's or a status' payload, which the taker gives back to whoever lent it once the
        /// packet is read (null: a fresh array each time). Its length is the packet's, not the array's.
        /// </summary>
        public Func<int, byte[]> PayloadRent;
        private Bout _bout;
        private int _bouts;

        /// <summary>The producer's memory (MB) for the status (livesim: process RSS); null: 0. The machine's, never compared.</summary>
        public Func<double> MemoryMb;
        /// <summary>The bout's world and host (null with none): for tests.</summary>
        public World World => _bout?.World;
        public SimHost Host => _bout?.Host;
        /// <summary>(slice U-PLACEFX) The bout's soft ground (mud, a ford) and fire points, static for the fight: <see cref="PlaceFxView.None"/> with no bout.</summary>
        public PlaceFxView PlaceFx => _bout == null ? PlaceFxView.None : _bout.PlaceFx ?? (_bout.PlaceFx = PlaceFxReader.Of(_bout.World, _data.SoftGround));
        /// <summary>(lane B4c) The bout's game entry (null: none, or no bout).</summary>
        public GameEntry Entry => _bout?.Entry;
        /// <summary>(U-WEATHER) The weather the bout's custom battle was set in (a key of the place's weather presets); null: any other bout, none chosen, or no bout. In-process only: no packet or recording carries it.</summary>
        public string WeatherKey => _bout?.WeatherKey;
        /// <summary>(U-WEATHER) The bout's real place key ("agincourt", "legion", ...; the recorded header blanks all but ring, field, sarhu, sengoku); null with no bout. In-process only.</summary>
        public string PlaceKey => _bout?.Encoder.PlaceKey;
        /// <summary>The bout's number (1 the first; 0 none): a tick that ends it and makes it anew (a tutorial part begun again) changes it.</summary>
        public int BoutNumber => _bout?.Number ?? 0;

        /// <summary>(lane B4c) Whether the bout is over and how: its mode's own end (E-MODES' rules) or the verdict; null while it goes on or with no bout.</summary>
        public string Ended => _bout == null ? null : GameEntries.EndOf(_bout.World, _bout.Entry != null ? _data.Modes.Of(_bout.Entry.Mode) : null);

        /// <summary>A packet begun in the packet writer, ended by <see cref="End"/>.</summary>
        private HrplWriter Begin() => _out.Reset();

        private void End(byte kind)
        {
            byte[] payload = _out.Done();
            _send(kind, payload, payload.Length);
        }

        /// <summary>End, for the packets sent every step: into an array lent for it, where there is a lender.</summary>
        private void EndRented(byte kind)
        {
            byte[] payload = PayloadRent?.Invoke(_out.At);
            if (payload == null) { End(kind); return; }
            _out.DoneInto(payload);
            _send(kind, payload, _out.At);
        }

        private World _heardOf;
        private CueFeed _hears;
        private char[] _chars;

        /// <summary>TextPacket of a text still in its writer, into an array lent for it, where there is a lender.</summary>
        private void TextRented(byte kind, JsJson json)
        {
            int count = json.CopyTo(ref _chars);
            byte[] payload = PayloadRent?.Invoke(Encoding.UTF8.GetMaxByteCount(count));
            if (payload == null) payload = new byte[Encoding.UTF8.GetByteCount(_chars, 0, count)];
            _send(kind, payload, Encoding.UTF8.GetBytes(_chars, 0, count, payload, 0));
        }

        private void TextPacket(byte kind, string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text);
            _send(kind, payload, payload.Length);
        }

        /// <summary>livesim.mjs:452-462 the hello: the protocol and HRPL versions, the load time, the runtime's names, the key map's JSON.</summary>
        private void SendHello()
        {
            HrplWriter o = Begin();
            o.U16(LivePackets.ProtocolVersion);
            o.U16(_wireVersion);
            o.F64(0);
            o.Str(Runtime);
            o.Str("");
            o.Bytes(Encoding.UTF8.GetBytes(HostPad.KeyMapJson(_data.Play.C, _data.T)));
            End(LivePackets.Hello);
        }

        /// <summary>
        /// livesim.mjs:434 onPacket: a start, a tick or a stop. An error is answered with an error packet and ends the bout (its recording sent as far
        /// as it got), as the sidecar's; a NotPortedException is the port's stop, never the source's error, and is thrown.
        /// </summary>
        public void Receive(byte kind, byte[] payload, int length)
        {
            try
            {
                if (kind == LivePackets.Start) Start(Data.ParseJson(Encoding.UTF8.GetString(payload, 0, length), "start"));
                else if (kind == LivePackets.Tick) Tick(payload, length);
                else if (kind == LivePackets.Stop) { if (_bout != null) Finish(); }
                else throw new FormatException("livesim: no packet kind " + LivePackets.Name(kind));
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                // (String(error.stack): its type, message and where; the text is the runtime's and is not compared)
                TextPacket(LivePackets.Error, error.GetType().Name + ": " + error.Message + "\n" + error.StackTrace);
                if (_bout != null && kind != LivePackets.Stop)
                {
                    try { Finish(); }
                    catch (Exception) { _bout = null; }
                }
            }
        }

        // ---- the start --------------------------------------------------------------------------------------------------------------

        /// <summary>replay.mjs fights' titles (:200, :210) and livesim.mjs NAMED's places: the two duels a start may name.</summary>
        private static string TitleOf(string fight) =>
            fight == "duel-sengoku" ? "Duel in Sekigahara's wood in mist: plate knight against a Tosei samurai (the same duel, seed 7, in the sengoku clearing)"
            : fight == "duel-colosseum" ? "Duel in the Colosseum: a murmillo against a retiarius (seed 152, on the sand)"
            : null;

        private static string PlaceOf(string fight) => fight == "duel-sengoku" ? "sengoku" : fight == "duel-colosseum" ? "colosseum" : null;

        private static string TextOr(DataNode request, string key, string or) => request.Has(key) && !request[key].IsNull ? request[key].Text() : or;

        private static DataNode NodeOr(DataNode request, string key) => request.Has(key) && !request[key].IsNull ? request[key] : null;

        /// <summary>
        /// livesim.mjs:130 start(request): the bout made (:116 boutOf: a NAMED duel, `fight`, or the start's own `setup`), its ready, its header,
        /// frame 0 and the first status.
        /// </summary>
        private void Start(DataNode request)
        {
            // (a restart the player asks for in a tutorial bout: the same part begun again at the step it is on, its steps kept)
            TutorialGuide before = _bout?.Guide;
            string keep = before?.RestartFor;
            string keepPart = before?.Part;
            if (_bout != null) Finish();
            string fight = TextOr(request, "fight", null);
            double? seed = request.Has("seed") && !request["seed"].IsNull ? request["seed"].Number() : (double?)null;
            World world;
            string title, key, place, mode, setupJson = null;
            DataNode command = NodeOr(request, "command");
            GameEntry entry = null;
            string weatherKey = null;
            Hacs.Content.LevelPlain sides = null;
            StageBout stage = null;
            if (NodeOr(request, "stage") != null)
            {
                // (the story module's: a stage's own game makes the world, Host/StageGame.cs; the man it names is played, walking)
                IStageGame game = _data.Stage ?? throw new ArgumentException("livesim: a start names a stage and the host was handed no stage game");
                stage = game.Start(request["stage"], seed ?? 1);
                world = stage.World;
                title = TextOr(request, "title", stage.Title);
                key = TextOr(request, "key", stage.Key);
                place = stage.Place;
                mode = null;
                if (command == null) command = Data.ParseJson("{\"player\":" + stage.Player + "}", "command");
            }
            else if (NodeOr(request, "entry") != null)
            {
                // (lane B4c) a game's entry: one of the menu's modes, made by the one path (GameEntries), its man played the side `playAs` asks for
                // (0 red, 1 blue; a battle's general), unless the start's own command names him
                entry = GameEntry.Read(request["entry"]);
                int playAs = request.Has("playAs") && request["playAs"].IsNumber ? request["playAs"].Int() : -1;
                GameBout made = GameEntries.Create(entry, seed ?? 1, _data.Game, _data.Modes.Of(entry.Mode), playAs);
                world = made.World;
                weatherKey = made.WeatherKey;
                sides = (made.Level as SimSetup.ScenarioBoutLevel)?.Level.Data ?? (made.Level as SimSetup.CustomBoutLevel)?.Level.Data;
                title = TextOr(request, "title", made.Title);
                key = TextOr(request, "key", entry.Mode + (entry.Key != null ? "-" + entry.Key : ""));
                place = made.Place;
                mode = made.Setup.Mode;
                int player = made.PlayerOf(playAs);
                // (the sandbox's still side is the step's standStill, as the page's selector sets it; a start's own command wins)
                string still = made.StandStill;
                if (command == null && (player >= 0 || still.Length > 0))
                    command = Data.ParseJson("{" + (player >= 0 ? "\"player\":" + player : "") + (player >= 0 && still.Length > 0 ? "," : "")
                        + (still.Length > 0 ? "\"standStill\":\"" + still + "\"" : "") + "}", "command");
                setupJson = "{\"entry\":" + entry.Json() + ",\"seed\":" + new JsJson().Number(seed ?? 1).Text + "}";
            }
            else if (!string.IsNullOrEmpty(fight))
            {
                if (TitleOf(fight) == null) throw new ArgumentException("livesim: no fight '" + fight + "' (duel-sengoku, duel-colosseum)");
                world = FlagshipDuels.Create(_data.T, _data.ReadData, fight, seed);
                title = TextOr(request, "title", TitleOf(fight));
                key = TextOr(request, "key", fight);
                place = PlaceOf(fight);
                mode = "sandbox";
            }
            else
            {
                // :125-128 the start's own setup (slice B5s): a copy of it, its seed the start's where the start has the key (a null one too).
                DataNode given = NodeOr(request, "setup");
                if (given == null) throw new ArgumentException("livesim: a start needs `fight` or `setup`");
                DataNode seedGiven = request.Has("seed") ? request["seed"] : null;
                BoutSetup setup = LiveSetup.Read(given, seedGiven);
                // (:133 sim.createSim(setup): a level's setup reads the content's levels, made the first time one is named)
                world = LiveSetup.CreateSim(setup, _data.T, _data.Ai, _data.ReadData, string.IsNullOrEmpty(setup.Scenario) ? null : _data.Levels);
                title = TextOr(request, "title", "Live: " + (setup.Scenario ?? setup.Place ?? setup.Mode ?? "a bout"));
                key = TextOr(request, "key", "live");
                place = TextOr(request, "place", setup.Place);
                // (:135 the command's `mode: setup.mode ?? null`)
                mode = setup.Mode;
                // (:424 the recording's setup: JSON.stringify of the copy createSim was handed, which it does not write into)
                setupJson = LiveSetup.Json(given, seedGiven);
            }
            int hashEvery = request.Has("hashEvery") && !request["hashEvery"].IsNull ? request["hashEvery"].Int() : 60;
            var host = new SimHost(_data.Play.Fresh(), world, _clock, mode, command, NodeOr(request, "orders"), hashEvery);
            // (P-INPUT: a game's start has the armed man's weapon on his hand keys; a named fight keeps the page's keys, the recorded sessions' own)
            host.Pad.WeaponKeys = entry != null;
            if (entry != null && entry.Mode == GameModes.Versus) host.FaceOff = entry.FaceOff;
            // (lane pace: a played or watched game keeps real time by the pace levels, a fresh controller each bout; off with Adapt unset)
            if (Adapt) host.Pacing = new PaceController(_data.Play.Detail.Pace);
            _bouts += 1;
            var bout = new Bout
            {
                Number = _bouts, Fight = fight, Seed = seed, SetupJson = setupJson, World = world, Host = host, Entry = entry, WeatherKey = weatherKey,
                Encoder = new LiveEncoder(_data.T, world, new HrplSpec { Title = title, Key = key, Place = place, Stride = 1, HalfX = stage?.HalfX, HalfZ = stage?.HalfZ }, _data.Faces, _wireVersion, _wireVersion >= HrplEra.Version ? _data.Era : null),
                Wounds = new LiveWounds(_data.T, world),
                Lost = new double[world.Fighters.Count],
            };
            for (int i = 0; i < bout.Lost.Length; i++) bout.Lost[i] = double.NaN;
            bout.Encoder.HoldFar = HoldFarFrames;
            _bout = bout;
            bout.Request = request;
            // (the battle HUD's names for the sides)
            if (sides != null) bout.Tally.NameSides(sides, _data.Levels);
            // (and each side's emblem, over its general)
            if (entry != null) bout.Tally.Factions(world, sides, _data.Game.Factions);
            if (entry != null && entry.Mode == GameModes.Tutorial)
            {
                // (the tutorial's card: the battle's part reads the played general, the yard's the trainee and his orders; a part begun again resumes at its step)
                string resume = _resumeAt ?? (keepPart == entry.Key ? keep : null);
                bool fell = _resumeAt != null;
                _resumeAt = null;
                bout.Guide = entry.Key == "battle"
                    ? new TutorialGuide(_data.Ai, world, command != null && command.Has("player") && command["player"].IsNumber ? command["player"].Int() : -1, resume)
                    : new TutorialGuide(_data.T, world, host.Orders.Orders, resume, entry.Key);
                if (fell) bout.Guide.SayFell();
                _data.Tutorial.Publish(bout.Guide.View);
                // (the yard's partner and his swings are the steps' hooks; what the controls ask goes to the guide: the look, the blows, the shove)
                TutorialGuide guide = bout.Guide;
                host.Hooks = guide.Hooks();
                host.OnLook = guide.Looked;
                host.OnAsk = guide.Asked;
                host.OnHold = guide.Held;
                // (no verdict: the tutorial ends its own way, main.js tick)
                host.Judged = false;
                // (a man made over where he stands: the stream says so from the next frame, in HRPL 14)
                guide.Rebuilt = bout.Encoder.MarkRebuilt;
            }
            if (stage != null)
            {
                bout.Stage = stage;
                host.Hooks = new SimHooks { Stage = stage.Think };
                host.Judged = false;
            }
            host.OnStepped = EmitFrame;
            host.OnError = text => TextPacket(LivePackets.Error, text);
            // ready: the bout's number, the world's hash as made, its men, the step
            HrplWriter o = Begin();
            o.U32(bout.Number);
            o.U32(HashWord(WorldHash.Of(world)));
            o.U16(world.Fighters.Count);
            o.F64(SimStep.Step);
            End(LivePackets.Ready);
            // header: the HRPL header to the end of FIGHTERS, its frame count 0, its tables empty; `tablesAt` where WEAPONS' count is
            _frameBytes.Reset();
            int tablesAt = bout.Encoder.WriteHeader(_frameBytes, 0);
            o = Begin();
            o.U32(tablesAt);
            o.Bytes(_frameBytes);
            End(LivePackets.Header);
            // frame 0: the world as made
            double started = _clock();
            EmitFrame();
            Status(0, false, started, 0, _clock() - started);
        }

        private static double HashWord(string hex) => uint.Parse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

        // ---- the tick ---------------------------------------------------------------------------------------------------------------

        /// <summary>livesim.mjs:195 tick(payload): dt, speed, the player's clock, flags, then the JSON (the keys form) if any.</summary>
        private void Tick(byte[] payload, int length)
        {
            if (_bout == null) throw new InvalidOperationException("livesim: a tick with no bout (start one first)");
            double dt = BitConverter.ToDouble(payload, 0), speed = BitConverter.ToDouble(payload, 8), realNow = BitConverter.ToDouble(payload, 16);
            int flags = payload[24];
            DataNode json = length > 25 ? Data.ParseJson(Encoding.UTF8.GetString(payload, 25, length - 25), "tick") : null;
            double started = _clock();
            World world = _bout.World;
            if (_heardOf != world) { _heardOf = world; _hears = new CueFeed(world); }
            _sound.Ear(_hears, EarOf(json));
            if ((flags & LivePackets.TickKeyframe) != 0) _bout.Key = true;
            HostTickResult result = _bout.Host.Tick(HostTick.FromJson(dt, speed, realNow, json));
            if (_bout.Guide != null) TutorialTick(_data.Tutorial, _bout.Guide, dt * speed);
            FeelPacket(world);
            LookPacket(world);
            LoosePacket(world);
            HudPacket(world);
            SoundFrame typed = SoundRent?.Invoke();
            if (typed != null)
            {
                // (slice P-SOUND) the men as typed numbers beside the packet, which then leaves them out
                JsJson cues = _sound.Written(_hears, typed);
                SoundSend(typed);
                if (cues != null) TextRented(HrplCues.Kind, cues); else _send(HrplCues.Kind, Array.Empty<byte>(), 0);
            }
            else TextPacket(HrplCues.Kind, _sound.Packet(_hears));
            if (world.Verdict != null && !_bout.Bannered) BannerPacket(world);
            Status(result.Steps, result.Cut, started, 0, 0);
            // (slice u-tut2) The trainee died (or the general's side was beaten): the part begun again at its restart step, the bout made anew.
            string again = _bout.Guide?.RestartKey;
            if (again != null)
            {
                _resumeAt = again;
                Start(_bout.Request);
            }
            // (a stage's own game: its tick, and the bout begun again when it asks: a rest, a death)
            else if (_bout.Stage?.Tick != null && _bout.Stage.Tick(dt * speed)) Start(_bout.Request);
        }

        /// <summary>(slice S10) The tutorial's card moved on by the tick: the player's presses taken, the run read, the card published.</summary>
        private static void TutorialTick(TutorialLink link, TutorialGuide guide, double seconds)
        {
            link.Take(out int skips, out int dismisses);
            for (int i = link.TakeRetries(); i > 0; i--) guide.Retry();
            for (int i = 0; i < dismisses; i++) guide.Dismiss();
            for (int i = 0; i < skips; i++) guide.Skip();
            guide.Update(seconds < 0.25 ? seconds : 0.25);
            link.Publish(guide.View);
        }

        /// <summary>The tick's `ear` (livesound.mjs ear: its numbers, each left out null).</summary>
        private static CueEar EarOf(DataNode json)
        {
            if (json == null || !json.Has("ear") || !json["ear"].IsObject) return null;
            DataNode ear = json["ear"];
            double? Of(string key) => ear.Has(key) && ear[key].IsNumber ? ear[key].Number() : (double?)null;
            return new CueEar { X = Of("x"), Y = Of("y"), Z = Of("z"), Radius = Of("radius") };
        }

        // (emitFrame's own lists, filled again each frame)
        private readonly List<SimEvent> _keptEvents = new List<SimEvent>();
        private readonly List<int> _changed = new List<int>();

        /// <summary>livesim.mjs:252 emitFrame: the world now as the bout's next frame (its new table entries, its events, the frame, its wounds).</summary>
        private void EmitFrame()
        {
            Bout bout = _bout;
            LiveEncoder encoder = bout.Encoder;
            int frame = bout.Frames;
            List<SimEvent> kept = _keptEvents;
            kept.Clear();
            List<HrplEvent> events = encoder.Collect(frame, kept);
            // v14: the men rebuilt since the last frame, each his record again, before the frame that is drawn with it
            if (encoder.HasRebuilt)
            {
                foreach (int who in encoder.TakeRebuilt()) // js-for-of
                {
                    _frameBytes.Reset();
                    encoder.WriteRebuilt(_frameBytes, who, frame);
                    byte[] rebuilt = _frameBytes.Done();
                    _send(LivePackets.Rebuilt, rebuilt, rebuilt.Length);
                }
            }
            _frameBytes.Reset();
            ProxiesBlended = SmoothProxies ? _proxies.Apply(bout.World, 0) : 0;
            bool keyframe;
            try { keyframe = encoder.WriteFrame(frame, _frameBytes, bout.Key); }
            finally { _proxies.Restore(); }
            bout.Key = false;
            LiveWounds w = bout.Wounds;
            w.Frame();
            // table entries first seen in this frame, before what uses them
            for (; bout.SentKinds < encoder.Events.Kinds.Count; bout.SentKinds++) TableEntry(LivePackets.TableKind, bout.SentKinds, frame).Str(encoder.Events.Kinds[bout.SentKinds]);
            for (; bout.SentTexts < encoder.Events.Texts.Count; bout.SentTexts++) TableEntry(LivePackets.TableText, bout.SentTexts, frame).Str(encoder.Events.Texts[bout.SentTexts]);
            for (; bout.SentWeapons < encoder.State.WeaponEntries.Count; bout.SentWeapons++) HrplHeaderRecords.WriteWeaponEntry(TableEntry(LivePackets.TableWeapon, bout.SentWeapons, frame), encoder.State.WeaponEntries[bout.SentWeapons]);
            for (; bout.SentShields < encoder.State.ShieldEntries.Count; bout.SentShields++) HrplHeaderRecords.WriteShieldEntry(TableEntry(LivePackets.TableShield, bout.SentShields, frame), encoder.State.ShieldEntries[bout.SentShields]);
            EndTable();
            HrplWriter o;
            if (events.Count > 0)
            {
                o = Begin();
                o.U16(events.Count);
                foreach (HrplEvent e in events) HrplEvents.WriteEvent(o, e); // js-for-of
                foreach (SimEvent e in kept) HrplEvents.WriteImpact(o, e); // js-for-of
                End(LivePackets.Events);
            }
            o = Begin();
            o.U32(frame);
            o.U8(keyframe ? LivePackets.FrameKeyframe : 0);
            o.Bytes(_frameBytes);
            EndRented(LivePackets.Frame);
            // wounds: what this frame changed (frame 0: everything, and each man's blood)
            List<int> changed = _changed;
            changed.Clear();
            for (int index = 0; index < w.Lost.Length; index++) if (frame == 0 || !SameValue(w.Lost[index], bout.Lost[index])) changed.Add(index);
            if (frame == 0 || changed.Count > 0 || w.Fresh.Count > 0 || w.Pieces.Count > 0)
            {
                o = Begin();
                o.U32(frame);
                o.U8(frame == 0 ? LivePackets.WoundsStart : 0);
                if (frame == 0)
                {
                    o.U16(w.Ml.Length);
                    foreach (double ml in w.Ml) o.F64(ml); // js-for-of
                }
                o.U16(changed.Count);
                foreach (int index in changed) // js-for-of
                {
                    o.U16(index);
                    o.F64(w.Lost[index]);
                    bout.Lost[index] = w.Lost[index];
                }
                o.U16(w.Fresh.Count);
                foreach (SimEvent e in w.Fresh) // js-for-of
                {
                    // (On the arm as it is drawn: Physics/HandsDrawn.cs.)
                    bool onAMan = e.Kind != "severed" && e.Defender >= 0 && e.Defender < World?.Fighters.Count && e.Target.Kind == JsKind.String;
                    HrplEvents.WriteWound(o, e, frame, onAMan ? HandsDrawn.Place(World.Fighters[(int)e.Defender.Value], e.Target.Text, e.Point) : null);
                }
                o.U16(w.Pieces.Count);
                foreach ((LivePiece piece, double[] row, bool fresh) in w.Pieces) // js-for-of
                {
                    o.U8(fresh ? 1 : 0);
                    if (fresh) LiveWounds.WritePiece(o, piece);
                    else o.U16(piece.Id);
                    foreach (double value in row) o.F64(value); // js-for-of
                }
                End(LivePackets.Wounds);
            }
            bout.Frames += 1;
        }

        // (each table entry is a packet of its own; the writer is the packet writer, so the one begun is ended as the next begins, and the last by EndTable)
        private bool _tableOpen;

        /// <summary>A table packet begun (the one before ended): its table, its index, the frame that first uses it; the entry is written after.</summary>
        private HrplWriter TableEntry(int table, int index, int frame)
        {
            EndTable();
            HrplWriter o = Begin();
            o.U8(table);
            o.U16(index);
            o.U32(frame);
            _tableOpen = true;
            return o;
        }

        private void EndTable()
        {
            if (!_tableOpen) return;
            _tableOpen = false;
            End(LivePackets.Table);
        }

        /// <summary>Object.is on two doubles (NaN is NaN, -0 is not 0).</summary>
        private static bool SameValue(double a, double b) =>
            double.IsNaN(a) ? double.IsNaN(b) : BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
    }
}
