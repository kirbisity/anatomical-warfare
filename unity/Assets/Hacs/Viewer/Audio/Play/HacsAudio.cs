using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The live game's sound (slice V1-audio): the page's decisions (<see cref="HacsAudioDirector"/>: which take, when, how loud, through which
    /// voice; golden-checked against the page's own engine) rendered by Unity. What it hears: the sidecar's sound packet each tick (0x8d,
    /// <see cref="Hear"/>: the sound log's new events, the men's state; LiveJsFrames hands it over). What it tells the sidecar: the ear
    /// (<see cref="WithEar"/>, in the tick JSON: what the sound log keeps is what falls within 20 m of it, as the page's world.ear).
    /// <para>
    /// The rendering, by the switch <see cref="HacsAudioSettings.PageMix"/>. Unity's (the default): every voice a 3D AudioSource at its point
    /// (JS axes to Unity's: z as drawn), no roll-off of its own (the page's level at the ear has the distance in it), the page's air low-pass,
    /// Steam Audio's HRTF, occlusion and reflections when the package and its spatializer are in (<see cref="SteamAudioBridge"/>), and the
    /// place's reverb set by acoustics.js's probe (12 rays, Sabine's RT60) cast at Unity's colliders, on one reverb zone at the ear, each source
    /// sending it the page's reverb and open-air shares. The page mix: the page's own placement for A/B (its speakers path: the equal-power
    /// pan by azimuth, its behind-dulling; its open-air tail; no probe of Unity's colliders, so the room is the page's).
    /// </para>
    /// Takes are scheduled on the DSP clock (PlayScheduled at the cue's time plus the DSP buffer's length), their envelopes applied on the audio
    /// thread (<see cref="HacsAudioVoice"/>). The sources are made once (a pool of <see cref="MaxSources"/>); a frame allocates nothing but the
    /// decisions' own (an event's cue). The page's settings (master, the buses, mute: 'gladiator-audio') are kept as the page keeps them.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class HacsAudio : MonoBehaviour
    {
        public const int MaxSources = 64, LoadsPerFrame = 3;
        public const string TakesResource = "HacsAudioTakes";
        public const double EarRadius = 20;
        /// <summary>How far each man's step carries, where the game says (the story sets it while it is played), or null; the log then keeps what falls within <see cref="StepRadius"/> of the ear.</summary>
        public static StepRule Steps;
        public const double StepRadius = 60;
        /// <summary>The air at the ear where the game says (the story sets it while it is played), or null: the place's own beds.</summary>
        public static AirRule Air;
        /// <summary>The player's breath is sounded by the story, which knows when he holds it: the fight's own breath of his is left out.</summary>
        public static bool StoryBreath;

        /// <summary>Whether the game has a recording of that set.</summary>
        public bool HasSet(string set) => Clips != null && Clips.Ready(set) && (Recordings || !Recorded(set));

        /// <summary>The one switch over the stories' recordings (off: -hacsNoStoryRecordings): without them a story sounds with the battle's own takes and the tones the game makes.</summary>
        public static bool Recordings = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoStoryRecordings") < 0;

        /// <summary>Whether a set is one of the stories' own recordings.</summary>
        public static bool Recorded(string set) => set != null && SampleBank.Sets.TryGetValue(set, out string[] files) && SampleBank.StoryFiles.Contains(files[0]);

        /// <summary>A tone the game made itself, to be asked for by its name (<see cref="Own"/>).</summary>
        public void Make(string name, float[] samples, int rate)
        {
            Clips.Put(name, samples, rate);
            Takes.Put(name, (double)samples.Length / rate);
        }

        /// <summary>A sound of the game's own, outside the fight's log: played at the next tick (none while a fight is watched again).</summary>
        public void Own(OwnSound sound)
        {
            if (Director != null && !_replaying) Director.Own.Add(sound);
        }

        /// <summary>The one sound of the scene (made by <see cref="Attach"/>), or null.</summary>
        public static HacsAudio Current { get; private set; }

        public HacsAudioSettings Settings { get; private set; }
        public HacsAudioDirector Director { get; private set; }
        public TakeTable Takes { get; private set; }
        public HacsAudioClips Clips { get; private set; }

        /// <summary>The viewer: its camera is the eye (the listener's facing; its place too while watching), its orbit target the circle while watching.</summary>
        public BattleViewer Viewer;
        /// <summary>The man played's id (−1 watching), asked each frame (the live pad's: a bout may be switched between watched and played).</summary>
        public Func<int> Player;
        /// <summary>What the camera looks at while watching (Unity axes), over the viewer's orbit target (a camera of the scene's own: the showcase's).</summary>
        public Func<Vector3> Focus;
        /// <summary>The layers the probe's rays and the occlusion's line meet (Unity mode).</summary>
        public LayerMask Solids = Physics.DefaultRaycastLayers;
        /// <summary>The engine's own occlusion (engine.js blocked: 12 dB and a 900 Hz low-pass behind a solid) by Unity's colliders; off where Steam Audio occludes.</summary>
        public bool OccludeByColliders;

        /// <summary>
        /// The moment of the fight watched again (s), while it is (LiveWatch.Replay); null: the fight as it goes on. The sound then is the fight's as it was heard, taken from what was kept of it
        /// (<see cref="SoundMemory"/>) as the moment goes by, at the pace it goes by; stood still, wound back or leapt over, nothing but the place's own.
        /// </summary>
        public Func<double> Replay;
        /// <summary>The fights whose sound is kept with their frames (men at most: LiveJsFrames.LooseKeptMen).</summary>
        public int KeptMen = 24;
        private readonly SoundMemory _memory = new SoundMemory();
        private readonly List<SoundEvent> _again = new List<SoundEvent>();
        private readonly List<AudioFighter> _then = new List<AudioFighter>();
        private bool _replaying;
        private double _replayAt, _replaySpeed = 1;
        /// <summary>A leap of the moment longer than this between two of the sound's ticks (s) is not played through; the slowest and the fastest a sound is run.</summary>
        private const double Leap = 0.4, SlowestRun = 0.35, FastestRun = 2;

        /// <summary>What it did (the proof's counts): packets heard, takes and thuds started, cues with no clip, cues that cut a source short, stings.</summary>
        public int Packets, TakesStarted, ThudsStarted, NoClip, Cut, Stings;

        /// <summary>How many of its sources are playing now (the beds' and the sting's with them).</summary>
        public int Playing
        {
            get
            {
                int n = _sting != null && _sting.Source.isPlaying ? 1 : 0;
                foreach (HacsAudioVoice voice in _pool) if (voice.Source.isPlaying) n++;
                foreach (Bed bed in _beds) if (bed != null) n += (bed.Left != null && bed.Left.Source.isPlaying ? 1 : 0) + (bed.Right != null && bed.Right.Source.isPlaying ? 1 : 0);
                return n;
            }
        }

        private readonly List<SoundEvent> _events = new List<SoundEvent>();
        private readonly List<AudioFighter> _fighters = new List<AudioFighter>();
        private readonly Dictionary<int, AudioVoice> _voices = new Dictionary<int, AudioVoice>();
        private readonly List<string> _corners = new List<string>();
        private readonly List<HacsAudioVoice> _pool = new List<HacsAudioVoice>(MaxSources);
        private readonly List<AudioListener> _silenced = new List<AudioListener>();
        private readonly double[] _camera = new double[16];
        private readonly Bed[] _beds = new Bed[AmbiencePlan.Beds.Length];
        private AnimationCurve _flat;
        private GameObject _ear;
        private AudioReverbZone _zone;
        private HacsAudioLimiter _limiter;
        private HacsAudioVoice _sting;
        private float _stingGain, _stingRise, _musicDuck = 1;
        private string _winner;
        private double _lead, _circleX, _circleY = 1.6, _circleZ;
        private bool _pageMix, _mixSet, _spatializer;
        private Acoustics.Cast _cast;
        private Func<double, double, double, bool> _blocked;

        private sealed class Bed
        {
            public HacsAudioVoice Left, Right;
            public double Gain;
            public bool Started;
        }

        // ---- the way in

        /// <summary>
        /// The sound for a bout in this scene (LiveGame.Begin): the viewer whose camera hears, who is played (null or −1: watched), the dice's seed
        /// (the bout's: the same bout and ear decide the same sounds). Made once a scene; a later call starts a new bout on it.
        /// </summary>
        public static HacsAudio Attach(BattleViewer viewer, Func<int> player = null, int seed = 7)
        {
            if (Current == null)
            {
                var go = new GameObject("HACS audio");
                Current = go.AddComponent<HacsAudio>();
            }
            Current.Begin(viewer, player, seed);
            return Current;
        }

        /// <summary>A sound packet (0x8d: feed.mjs soundPacket's JSON), on the main thread (LiveSim.Pump → LiveJsFrames.Apply).</summary>
        /// <param name="moment">The moment of the fight it came with (s, its newest frame's), for the fight watched again; NaN: not kept.</param>
        public static void Hear(byte[] payload, int length, Hacs.Game.Frames.SoundFrame typed = null, double moment = double.NaN)
        {
            HacsAudio audio = Current;
            if (audio == null || audio.Director == null) { typed?.Release(); return; }
            long at = AppliedCost.Now;
            if (typed != null && typed.HasEvents)
            {
                // (all of it is in the frame: nothing to read; heard in its turn, after what is still being read)
                audio._heard.Enqueue(new Heard { Typed = typed, Moment = moment, Done = true });
                if (!ParseAside || ViewerWorkers.AsBefore) audio.HearRead();
                AppliedCost.Hear(at, 0);
                return;
            }
            string text = Encoding.UTF8.GetString(payload, 0, length);
            if (!ParseAside || ViewerWorkers.AsBefore)
            {
                try { audio.HearPacket(AudioJson.Parse(text), typed, moment); }
                catch (Exception e) { Debug.LogWarning("[audio] a sound packet could not be read: " + e.Message); }
                typed?.Release();
                AppliedCost.Hear(at, 1);
                return;
            }
            // (round 26, the live frame's tail: a packet's JSON (500 men's heads and states) read on a viewer worker, not in the sim's Pump on the main
            // thread; heard in arrival order at the next frames' start, once read)
            var heard = new Heard { Text = text, Typed = typed, Moment = moment };
            audio._heard.Enqueue(heard);
            ViewerWorkers.Queue(Parse, heard);
            AppliedCost.Hear(at, 0);
        }

        /// <summary>(round 26) True: a sound packet's JSON is read on a viewer worker and heard at the next frame's start (false: at once, as before).</summary>
        public static bool ParseAside = true;

        private sealed class Heard
        {
            public string Text;
            public AudioJson Packet;
            /// <summary>(slice P-SOUND) The men as typed arrays (the in-process live path), else null: they are in the JSON.</summary>
            public Hacs.Game.Frames.SoundFrame Typed;
            public string Error;
            public double Moment;
            public volatile bool Done;
        }

        private readonly Queue<Heard> _heard = new Queue<Heard>();

        private static void Parse(object state)
        {
            var heard = (Heard)state;
            try { heard.Packet = AudioJson.Parse(heard.Text); }
            catch (Exception e) { heard.Error = e.Message; }
            heard.Text = null;
            heard.Done = true;
        }

        /// <summary>The packets read aside, heard in their order (a packet not yet read holds back those after it).</summary>
        private void HearRead()
        {
            while (_heard.Count > 0 && _heard.Peek().Done)
            {
                Heard heard = _heard.Dequeue();
                if (heard.Error != null) { Debug.LogWarning("[audio] a sound packet could not be read: " + heard.Error); heard.Typed?.Release(); continue; }
                try { HearPacket(heard.Packet, heard.Typed, heard.Moment); }
                catch (Exception e) { Debug.LogWarning("[audio] a sound packet could not be read: " + e.Message); }
                heard.Typed?.Release();
            }
        }

        /// <summary>
        /// The tick JSON with the ear in it (`"ear":{x,y,z,radius}`, JS axes: the circle's centre, main.js audioScene's head, as the page's
        /// simhost.js sends it with every tick); the JSON as it is with no sound attached. The sidecar sets it on the world before the steps.
        /// </summary>
        public static string WithEar(string json)
        {
            HacsAudio audio = Current;
            if (audio == null || audio.Director == null) return json;
            CultureInfo c = CultureInfo.InvariantCulture;
            string ear = "\"ear\":{\"x\":" + audio._circleX.ToString("R", c) + ",\"y\":" + audio._circleY.ToString("R", c) + ",\"z\":" + audio._circleZ.ToString("R", c) + ",\"radius\":" + (Steps != null ? StepRadius : EarRadius).ToString("R", c) + "}";
            return AudioJson.WithField(json, ear);
        }

        /// <summary>The page mix on or off (A/B), kept.</summary>
        public static void SetPageMix(bool on)
        {
            if (Current == null) return;
            Current.Settings.PageMix = on;
            Current.Settings.Save();
        }

        /// <summary>The page's mute (engine.js toggleMute), kept; returns it.</summary>
        public static bool ToggleMute()
        {
            if (Current == null) return false;
            Current.Settings.Muted = !Current.Settings.Muted;
            Current.Settings.Save();
            return Current.Settings.Muted;
        }

        private void Begin(BattleViewer viewer, Func<int> player, int seed)
        {
            Viewer = viewer;
            Player = player;
            _heard.Clear();
            Director = new HacsAudioDirector(new Mulberry32Dice(unchecked((uint)seed)), Takes) { Budget = Ear.Budget };
            Takes.MatchBeds(Director);
            _mixSet = false;
            NewWorld();
            Debug.Log("[audio] the bout's sound: " + (Settings.PageMix ? "the page mix" : "Unity's mix") + ", spatializer " + (_spatializer ? SteamAudioBridge.Spatializer : "none (Unity's panning)") + ", " + Takes.Count + " takes known");
        }

        private void NewWorld()
        {
            Director.Reset();
            _events.Clear();
            _memory.Clear();
            _replaying = false;
            _winner = null;
        }

        private void HearPacket(AudioJson packet, Hacs.Game.Frames.SoundFrame typed, double moment)
        {
            // (no packet: the frame says it all, and it is not a bout's first)
            if (packet?["voices"]?.Items != null) NewWorld();
            int first = _events.Count;
            ReadPacket(packet, typed);
            if (!double.IsNaN(moment) && _fighters.Count <= KeptMen) _memory.Add(moment, packet != null ? packet.Num("time") : typed.Time, _events, first, _fighters);
        }

        private void ReadPacket(AudioJson packet, Hacs.Game.Frames.SoundFrame typed)
        {
            Packets++;
            if (typed != null && typed.HasEvents)
            {
                _winner = typed.Winner;
                for (int i = 0; i < typed.Events.Count; i++) _events.Add(SoundEvent.FromCue(typed.Events[i]));
                HearMen(typed);
                return;
            }
            AudioJson voices = packet["voices"];
            if (voices?.Items != null)
            {
                // A new world's first packet: what never changes of its men, and its place.
                _voices.Clear();
                foreach (AudioJson v in voices.Items) _voices[v.Int("id", 0)] = AudioVoice.FromJson(v);
                _corners.Clear();
                AudioJson corners = packet["corners"];
                if (corners?.Items != null) foreach (AudioJson corner in corners.Items) _corners.Add(corner.Kind == AudioJsonKind.String ? corner.Text : null);
                string place = packet.Str("place");
                if (place != null) Director.Place = place;
            }
            _winner = packet.Str("winner");
            AudioJson events = packet["events"];
            if (events?.Items != null) foreach (AudioJson e in events.Items) _events.Add(SoundEvent.FromJson(e));
            if (typed != null)
            {
                HearMen(typed);
                return;
            }
            AudioJson men = packet["fighters"];
            if (men?.Items == null) return;
            while (_fighters.Count < men.Count) _fighters.Add(new AudioFighter());
            if (_fighters.Count > men.Count) _fighters.RemoveRange(men.Count, _fighters.Count - men.Count);
            for (int i = 0; i < men.Count; i++)
            {
                _fighters[i].Read(men[i]);
                _fighters[i].Voice = _voices.TryGetValue(_fighters[i].Id, out AudioVoice voice) ? voice : null;
            }
        }

        // (slice P-SOUND) the men as numbers, read as the JSON's are
        private void HearMen(Hacs.Game.Frames.SoundFrame typed)
        {
            while (_fighters.Count < typed.Count) _fighters.Add(new AudioFighter());
            if (_fighters.Count > typed.Count) _fighters.RemoveRange(typed.Count, _fighters.Count - typed.Count);
            for (int i = 0; i < typed.Count; i++)
            {
                _fighters[i].Read(typed, i);
                _fighters[i].Voice = _voices.TryGetValue(_fighters[i].Id, out AudioVoice voice) ? voice : null;
            }
        }

        // ---- made once

        private void Awake()
        {
            if (Current != null && Current != this)
            {
                Destroy(this);
                return;
            }
            Current = this;
            Settings = HacsAudioSettings.Load();
            TextAsset table = Resources.Load<TextAsset>(TakesResource);
            Takes = table != null ? TakeTable.Parse(table.text) : TakeTable.Parse("{\"takes\":{}}");
            if (table == null) Debug.LogError("[audio] no take table (Resources/" + TakesResource + "): nothing will play");
            Clips = new HacsAudioClips();
            _flat = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 1));
            _spatializer = SteamAudioBridge.Present;
            AudioSettings.GetDSPBufferSize(out int buffer, out int _);
            _lead = (double)Math.Max(256, buffer) / Math.Max(1, AudioSettings.outputSampleRate);
            _cast = Cast;
            _blocked = BlockedAt;

            // The ear: the one listener (the camera's is silenced while this plays: the page's listener is at his head when he is played), the
            // page's limiter on the whole mix, the reverb zone round it.
            _ear = new GameObject("HACS ear");
            _ear.transform.SetParent(transform, false);
            foreach (AudioListener other in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
            {
                if (!other.enabled) continue;
                other.enabled = false;
                _silenced.Add(other);
            }
            _ear.AddComponent<AudioListener>();
            _limiter = _ear.AddComponent<HacsAudioLimiter>();
            _zone = _ear.AddComponent<AudioReverbZone>();
            _zone.reverbPreset = AudioReverbPreset.User;
            _zone.minDistance = 5000;
            _zone.maxDistance = 10000;
            if (_spatializer) SteamAudioBridge.AddListener(_ear);

            var voices = new GameObject("voices").transform;
            voices.SetParent(transform, false);
            for (int i = 0; i < MaxSources; i++)
            {
                HacsAudioVoice voice = HacsAudioVoice.Make(voices, "voice " + i, _flat);
                if (_spatializer) voice.Steam = SteamAudioBridge.AddSource(voice.gameObject);
                _pool.Add(voice);
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (AudioListener other in _silenced) if (other != null) other.enabled = true;
            _silenced.Clear();
        }

        // ---- the fight watched again

        // Into the replay and out of it: what was sounding stops, and neither goes on into the other.
        private void Watched()
        {
            bool now = Replay != null;
            if (now == _replaying) return;
            _replaying = now;
            Hush();
            if (now) { _replayAt = Replay(); _replaySpeed = 1; }
        }

        private void Hush()
        {
            foreach (HacsAudioVoice voice in _pool)
            {
                if (voice.Chain == null) continue;
                voice.Source.Stop();
                voice.Chain = null;
                voice.Free = 0;
            }
            Director.Active.Clear();
            Director.Reset();
        }

        // The events between the moment last heard and now, and the men as they were: none while it stands still or goes back.
        private void Again(double step)
        {
            _again.Clear();
            _then.Clear();
            double at = Replay(), gone = at - _replayAt;
            if (gone < -1e-4 || gone > Leap) Hush();
            else if (gone > 1e-4)
            {
                _memory.Between(_replayAt, at, _again);
                _memory.MenAt(at, _then);
                _replaySpeed += (Math.Max(SlowestRun, Math.Min(FastestRun, gone / step)) - _replaySpeed) * 0.5;
            }
            _replayAt = at;
        }

        // ---- each frame

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.HacsAudio.Update");

        private void Update()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (Director == null) return;
            FrameBytes.Mark("between the parts");
            if (_heard.Count > 0)
            {
                long at = AppliedCost.Now;
                int before = Packets;
                HearRead();
                AppliedCost.Hear(at, Packets - before);
            }
            double now = AudioSettings.dspTime;
            // (a film's frames are each as long as they say, however long they took to make)
            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            Watched();
            Mix();
            PlaceListener();
            Outcome();
            double step = Director.Clock(dt);
            if (step > 0)
            {
                Director.Steps = _replaying ? null : Steps;
                Director.Air = Air;
                Director.PlayerBreathes = _replaying || !StoryBreath;
                if (_replaying) Again(step);
                Director.Tick(now, step, _replaying ? _again : _events, _replaying ? _then : _fighters);
                if (!_replaying) _events.Clear();
                foreach (AudioCue cue in Director.Cues)
                {
                    if (_replaying && Math.Abs(_replaySpeed - 1) > 0.02) cue.RunAt(_replaySpeed);
                    Render(cue);
                }
                if (Director.Sting != null) PlaySting(Director.Sting);
            }
            FrameBytes.Mark("sound: cues");
            Follow(now);
            Beds(dt);
            Room();
            StingLevel(dt);
            Clips.LoadSome(LoadsPerFrame);
            FrameBytes.Mark("sound: playing");
        }

        /// <summary>The switch read (the page mix or Unity's): the director's speakers path and probe, and every source's way of placing.</summary>
        private void Mix()
        {
            bool page = Settings.PageMix;
            if (_mixSet && page == _pageMix) return;
            _mixSet = true;
            _pageMix = page;
            Director.Speakers = page;
            Director.Probe = page ? null : _cast;
            Director.Blocked = !page && OccludeByColliders ? _blocked : null;
            foreach (HacsAudioVoice voice in _pool) if (voice.Chain != null) Spatial(voice);
        }

        /// <summary>
        /// main.js audioScene and ear.js placeListener: the circle at his head (played) or at what the camera looks at, a man's height at least
        /// (watched); the listener there (played) or at the camera (watched, with the watching makeup); facing as the camera faces.
        /// </summary>
        private void PlaceListener()
        {
            Camera eye = Viewer != null ? Viewer.ViewCamera : Camera.main;
            // (watched again, he hears from where the camera is, whoever he played)
            int player = Player != null && !_replaying ? Player() : -1;
            Director.PlayerId = player;
            AudioFighter me = null;
            if (player >= 0) foreach (AudioFighter f in _fighters) if (f.Id == player && !double.IsNaN(f.Head[0])) me = f;
            if (me != null)
            {
                _circleX = me.Head[0];
                _circleY = me.Head[1];
                _circleZ = me.Head[2];
            }
            else
            {
                Vector3 target = Focus != null ? Focus() : Viewer != null && Viewer.Rig != null ? Viewer.Rig.Target : eye != null ? eye.transform.position + eye.transform.forward * 5 : new Vector3(0, 1.6f, 0);
                _circleX = target.x;
                _circleY = Math.Max(target.y, 1.6);
                _circleZ = SimDrawn.Z(target.z);
            }
            AudioListenerState listener = Director.Listener;
            if (eye == null)
            {
                Ear.PlaceListener(listener, _circleX, _circleY, _circleZ, null, me == null);
                _ear.transform.SetPositionAndRotation(new Vector3((float)listener.X, (float)listener.Y, SimDrawn.Z((float)listener.Z)), Quaternion.identity);
                return;
            }
            Transform t = eye.transform;
            Vector3 right = t.right, up = t.up, forward = t.forward, at = t.position;
            // three.js's matrixWorld of the same camera in JS axes: right, up, back (−forward), eye; each Unity vector's z as drawn.
            _camera[0] = right.x; _camera[1] = right.y; _camera[2] = SimDrawn.Z(right.z);
            _camera[4] = up.x; _camera[5] = up.y; _camera[6] = SimDrawn.Z(up.z);
            _camera[8] = -forward.x; _camera[9] = -forward.y; _camera[10] = -SimDrawn.Z(forward.z);
            _camera[12] = at.x; _camera[13] = at.y; _camera[14] = SimDrawn.Z(at.z);
            _camera[15] = 1;
            Ear.PlaceListener(listener, _circleX, _circleY, _circleZ, _camera, me == null);
            _ear.transform.SetPositionAndRotation(new Vector3((float)listener.X, (float)listener.Y, SimDrawn.Z((float)listener.Z)), t.rotation);
        }

        /// <summary>main.js audioScene's outcome: the man played's victory or defeat once the fight has a winner (watching: no fanfare).</summary>
        private void Outcome()
        {
            int player = Director.PlayerId;
            string corner = null;
            for (int i = 0; i < _fighters.Count; i++) if (_fighters[i].Id == player && i < _corners.Count) corner = _corners[i];
            Director.Outcome = _winner != null && corner != null ? (corner == _winner ? "victory" : "defeat") : null;
        }

        // ---- the voices

        private HacsAudioVoice Rent(double busyUntil)
        {
            double now = AudioSettings.dspTime;
            HacsAudioVoice soonest = null;
            foreach (HacsAudioVoice voice in _pool)
            {
                if (voice.Free <= now)
                {
                    voice.Free = busyUntil + 0.05;
                    return voice;
                }
                if (soonest == null || voice.Free < soonest.Free) soonest = voice;
            }
            // (all playing: the one that ends soonest is cut, as a voice past the page's budget would never have started)
            Cut++;
            soonest.Source.Stop();
            soonest.Free = busyUntil + 0.05;
            return soonest;
        }

        /// <summary>A cue of the director's started on a pooled source: a take, or a step's heel thud (the one synth part the forest duel plays).</summary>
        private void Render(AudioCue cue)
        {
            double start = cue.When + _lead;
            if (cue.Kind == AudioCueKind.Take)
            {
                AudioClip clip = Clips.Sample(cue.Take);
                if (clip == null)
                {
                    NoClip++;
                    return;
                }
                HacsAudioVoice voice = Rent(cue.Stop + _lead);
                AudioSource source = voice.Source;
                source.clip = clip;
                source.loop = false;
                source.pitch = Mathf.Clamp((float)cue.Rate, 0.05f, 3);
                source.timeSamples = Mathf.Clamp((int)(cue.Offset * clip.frequency), 0, Math.Max(0, clip.samples - 1));
                Place(voice, cue.Chain, cue.Lowpass);
                voice.Arm(start, start + cue.FadeIn, cue.FadeAt + _lead, cue.When + cue.Seconds + _lead, cue.Peak);
                source.PlayScheduled(start);
                source.SetScheduledEndTime(cue.Stop + _lead);
                TakesStarted++;
                return;
            }
            if (cue.Family != "step" || cue.Params == null) return;
            // step.js playStep's tone: the step's gain × its ground share × 0.6, risen over 2 ms, dying 60 dB over the step's seconds.
            SoundParams p = cue.Params;
            HacsAudioVoice thud = Rent(cue.Stop + _lead);
            AudioSource tone = thud.Source;
            tone.clip = Clips.Thud;
            tone.loop = false;
            tone.pitch = Mathf.Clamp((float)(p.Thud / HacsAudioClips.ThudHz), 0.05f, 3);
            tone.timeSamples = 0;
            Place(thud, cue.Chain, double.NaN);
            thud.Arm(start, start + 0.002, start + 0.002, start + 0.002 + p.Seconds, cue.Gain * SoundMath.Or(p.GroundGain, 1) * 0.6);
            tone.PlayScheduled(start);
            tone.SetScheduledEndTime(cue.Stop + _lead);
            ThudsStarted++;
        }

        /// <summary>A source put where its chain is, heard as the switch says, at its bus's level, through the air's (and its take's) low-pass.</summary>
        private void Place(HacsAudioVoice voice, AudioChain chain, double lowpass)
        {
            voice.Chain = chain;
            voice.Lowpass = lowpass;
            AudioSource source = voice.Source;
            source.transform.position = new Vector3((float)chain.X, (float)chain.Y, SimDrawn.Z((float)chain.Z));
            source.priority = Mathf.Clamp(128 - (int)((chain.AtEar - 60) * 2), 0, 255);
            Spatial(voice);
            Level(voice);
        }

        private void Spatial(HacsAudioVoice voice)
        {
            AudioSource source = voice.Source;
            bool page = _pageMix;
            source.spatialBlend = page ? 0 : 1;
            source.spatialize = !page && _spatializer;
            if (voice.Steam != null) voice.Steam.enabled = !page;
        }

        /// <summary>What can change while a voice plays (engine.js: the long voices' occlusion and cutoff looked at again; the sliders).</summary>
        private void Level(HacsAudioVoice voice)
        {
            AudioChain chain = voice.Chain;
            AudioSource source = voice.Source;
            source.volume = Settings.Bus(chain.Bus) * Settings.Out * (float)chain.Occlusion;
            source.panStereo = _pageMix ? (float)(Math.Sin(chain.Azimuth) * Math.Cos(chain.Elevation)) : 0;
            source.reverbZoneMix = Mathf.Clamp((float)(chain.Send + chain.Tail), 0, 1.1f);
            double cutoff = chain.Cutoff;
            if (!double.IsNaN(voice.Lowpass) && voice.Lowpass > 0) cutoff = Math.Min(cutoff, voice.Lowpass);
            bool on = cutoff < 19000;
            if (voice.Low.enabled != on) voice.Low.enabled = on;
            if (on) voice.Low.cutoffFrequency = (float)cutoff;
        }

        private void Follow(double now)
        {
            foreach (HacsAudioVoice voice in _pool)
            {
                if (voice.Chain == null) continue;
                if (voice.Free <= now)
                {
                    voice.Chain = null;
                    continue;
                }
                Level(voice);
            }
        }

        // ---- the beds, the room, the stings

        /// <summary>The ambience's recorded loops (ambience.js: each bed's loop, its period read twice half a period apart into the left and the right), eased to the director's gains (τ 0.4 s), muffled by the place's enclosure.</summary>
        private void Beds(float dt)
        {
            double ease = 1 - Math.Exp(-dt / 0.4);
            float cutoff = (float)Director.Ambience.Cutoff;
            float level = Settings.Ambience * Settings.Out;
            for (int bed = 0; bed < _beds.Length; bed++)
            {
                double target = Director.BedGain[bed];
                Bed b = _beds[bed] ??= new Bed();
                if (!b.Started)
                {
                    if (!(target > 0) || !StartBed(bed, b)) continue;
                }
                b.Gain += (target - b.Gain) * ease;
                float volume = (float)b.Gain * level;
                Muffle(b.Left, volume, cutoff);
                Muffle(b.Right, volume, cutoff);
            }
        }

        private static void Muffle(HacsAudioVoice side, float volume, float cutoff)
        {
            side.Source.volume = volume;
            bool on = cutoff < 19000;
            if (side.Low.enabled != on) side.Low.enabled = on;
            if (on) side.Low.cutoffFrequency = cutoff;
        }

        private bool StartBed(int bed, Bed b)
        {
            b.Started = true;
            string file = AmbiencePlan.BedFiles[bed];
            double seconds = 0, lead = 0;
            foreach (var loop in SampleBank.Loops) if (loop.File == file) { seconds = loop.Seconds; lead = loop.Lead; }
            AudioClip period = seconds > 0 ? Clips.Period(file, lead, seconds) : null;
            if (period == null) return false;
            b.Left = Side(AmbiencePlan.Beds[bed] + " L", period, -1, 0);
            b.Right = Side(AmbiencePlan.Beds[bed] + " R", period, 1, period.samples / 2);
            return true;
        }

        private HacsAudioVoice Side(string name, AudioClip clip, float pan, int at)
        {
            HacsAudioVoice side = HacsAudioVoice.Make(transform, "bed " + name, _flat);
            side.Disarm();
            AudioSource source = side.Source;
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0;
            source.panStereo = pan;
            source.bypassReverbZones = true;
            source.priority = 32;
            source.volume = 0;
            source.timeSamples = Mathf.Clamp(at, 0, Math.Max(0, clip.samples - 1));
            source.Play();
            return side;
        }

        /// <summary>
        /// The place's reverb on the zone at the ear: the open air's tail (ear.js OPEN_AIR_SOUND: 2.6 s, dark above 2.6 kHz, risen over 60 ms, and
        /// its echo at 0.35 s, as near as the zone's 0.3 s allows) eased into the probed room's (acoustics.js: Sabine's RT60, its pre-delay, its
        /// damping) by how shut in the circle is. Each source sends it its chain's reverb and open-air shares.
        /// </summary>
        private void Room()
        {
            AudioRoom room = Director.Room;
            float shut = Mathf.Clamp01((float)room.Enclosure);
            _zone.room = 0;
            _zone.roomHF = (int)Mathf.Lerp(-1500, -300, shut);
            _zone.roomLF = 0;
            _zone.decayTime = Mathf.Clamp(Mathf.Lerp((float)Acoustics.TailSeconds, (float)room.Rt60, shut), 0.1f, 20);
            _zone.decayHFRatio = Mathf.Lerp(0.3f, 0.8f, shut);
            _zone.reflections = (int)Mathf.Lerp(-440, -200, shut);
            _zone.reflectionsDelay = Mathf.Clamp(Mathf.Lerp((float)Acoustics.EchoSeconds, (float)room.PreDelay, shut), 0, 0.3f);
            _zone.reverb = (int)Mathf.Lerp(160, 0, shut);
            _zone.reverbDelay = Mathf.Clamp(Mathf.Lerp((float)Acoustics.TailAttack, 0.011f, shut), 0, 0.1f);
            _zone.HFReference = Mathf.Clamp(Mathf.Lerp((float)Acoustics.TailCutoff, (float)room.Damping, shut), 1000, 20000);
            _zone.LFReference = 250;
            _zone.diffusion = 100;
            _zone.density = 100;
            _limiter.On = true;
        }

        /// <summary>music.js's sting (main.js: the man played's victory or defeat): its cue's gain, faded in over half a second, on the music bus.</summary>
        private void PlaySting(string moment)
        {
            AudioClip clip = Clips.Sting(moment, out float gain);
            if (clip == null) return;
            if (_sting == null)
            {
                _sting = HacsAudioVoice.Make(transform, "sting", _flat);
                _sting.Disarm();
                _sting.Source.spatialBlend = 0;
                _sting.Source.bypassReverbZones = true;
                _sting.Source.priority = 0;
            }
            _sting.Source.Stop();
            _sting.Source.clip = clip;
            _sting.Source.loop = false;
            _sting.Source.volume = 0;
            _sting.Source.Play();
            _stingGain = gain;
            _stingRise = 0;
            Stings++;
        }

        private HacsAudioVoice[] _thunder;
        private int _thunderNext, _thunderTake;

        /// <summary>
        /// (12-25, the storm) A thunder, now: the weather's, not the sim's (Showcase's StormCourse says when, by the strike's distance at the speed of sound).
        /// The sample "thunder" (four takes) or, past 2.5 km, "thunder-far" (two), in turn; from its side (<paramref name="pan"/> -1..1), on the effects
        /// bus, as loud as <paramref name="gain"/> 0..1. Two voices, so a second clap does not cut the first's rumble. NOT HEARD YET: dev runs are silent.
        /// </summary>
        public static void Thunder(bool far, float gain, float pan)
        {
            HacsAudio audio = Current;
            if (audio == null || audio.Clips == null || audio.Settings == null || gain <= 0f) return;
            int takes = far ? 2 : 4;
            AudioClip clip = audio.Clips.Sample((far ? "thunder-far-" : "thunder-") + (1 + audio._thunderTake++ % takes));
            if (clip == null) return;
            if (audio._thunder == null)
            {
                audio._thunder = new HacsAudioVoice[2];
                for (int i = 0; i < 2; i++)
                {
                    audio._thunder[i] = HacsAudioVoice.Make(audio.transform, "thunder " + i, audio._flat);
                    audio._thunder[i].Disarm();
                    audio._thunder[i].Source.spatialBlend = 0;
                    audio._thunder[i].Source.priority = 16;
                }
            }
            AudioSource source = audio._thunder[audio._thunderNext++ % 2].Source;
            source.Stop();
            source.clip = clip;
            source.loop = false;
            source.panStereo = Mathf.Clamp(pan, -1f, 1f) * 0.6f;
            source.volume = Mathf.Clamp01(gain) * audio.Settings.Effects * audio.Settings.Out;
            source.Play();
        }

        private void StingLevel(float dt)
        {
            // music.js update: the music's master ducked under a loud fight (1 − 0.55 × duck, τ 0.25 s).
            float duck = Mathf.Clamp01((float)((Director.Loud - 78) / 20));
            _musicDuck += (1 - 0.55f * duck - _musicDuck) * (1 - Mathf.Exp(-dt / 0.25f));
            if (_sting == null || !_sting.Source.isPlaying) return;
            _stingRise = Mathf.Min(1, _stingRise + dt / 0.5f);
            _sting.Source.volume = _stingGain * _stingRise * _musicDuck * Settings.Music * Settings.Out;
        }

        // ---- Unity's geometry (Unity mode)

        /// <summary>acoustics.js's probe cast at Unity's colliders (JS axes in and out).</summary>
        private double Cast(double x, double y, double z, double dx, double dy, double dz, double length)
        {
            var origin = new Vector3((float)x, (float)y, SimDrawn.Z((float)z));
            var direction = new Vector3((float)dx, (float)dy, SimDrawn.Z((float)dz));
            return Physics.Raycast(origin, direction.normalized, out RaycastHit hit, (float)length, Solids, QueryTriggerInteraction.Ignore) ? hit.distance : length;
        }

        /// <summary>engine.js blocked: a collider between the listener and the point (JS axes).</summary>
        private bool BlockedAt(double x, double y, double z)
        {
            AudioListenerState l = Director.Listener;
            var from = new Vector3((float)l.X, (float)l.Y, SimDrawn.Z((float)l.Z));
            var to = new Vector3((float)x, (float)y, SimDrawn.Z((float)z));
            return Physics.Linecast(from, to, Solids, QueryTriggerInteraction.Ignore);
        }
    }
}
