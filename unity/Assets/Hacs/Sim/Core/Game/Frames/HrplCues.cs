// Slice CUES: the live sidecar's sound packet (packet 0x8d) in C#: unity/Tools~/audio/livesound.mjs createLiveSound (:35-51) and what it calls of
// feed.mjs: setEar (:18-25), audioVoice (:28-42), audioFighter (:51-64), soundReader (:71-85) and soundPacket (:92-100); with engine.js exertionOf
// (:115-118), the one reader of the page's sound engine the packet carries. What the Unity sound module (Assets/Hacs/Viewer/Audio: HacsAudio) hears
// of the simulation: the sound log's new events (src/audio/log.js: the ring the simulation writes once world.ear is set), every man's state, the
// winner, and with a bout's first packet the men's voices, corners and the place.
//
// The producer reads the bout through the engine contract (Engine/BoutViews.cs: the clock, the men, their rig and its inputs, their mood, the
// place) and what the contract does not hold through ICueFeed below (the ear, the sound log, the verdict, and three facts of a man), RACE's side
// of which is Game/CueFeed.cs. The packet is the JSON text JSON.stringify writes (Foundation's JsJson). Proof: Sim/Tests/CuePacketTests against
// Tools~/golden/cuepackets.mjs (the sidecar's own producer over the played-session corpus, a packet a step), byte for byte.
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>
    /// A tick's `ear` (the tick JSON's, HacsAudio.WithEar: the listener's circle in JS axes, as main.js audioScene sets it on the world: the man played's
    /// head, or what the camera looks at). A member the tick leaves out is null.
    /// </summary>
    public sealed class CueEar
    {
        public double? X;
        public double? Y;
        public double? Z;
        public double? Radius;
    }

    /// <summary>
    /// One event of the sound log as the packet writes it (log.js:42 `{ type, t, ...data, x, y, z }`, `at` deleted): its keys in the object's order,
    /// each with its value. A value JSON.stringify leaves out (undefined, a function) leaves its key out.
    /// </summary>
    public sealed class CueEvent
    {
        public readonly List<string> Keys = new List<string>();
        public readonly List<JsValue> Values = new List<JsValue>();

        internal CueEvent Emptied()
        {
            Keys.Clear();
            Values.Clear();
            return this;
        }

        /// <summary>The value at <paramref name="i"/> as the packet's reader takes it from the JSON: a number (NaN where it is none, or not finite), a string (else null), JS's truth.</summary>
        public double NumberAt(int i) => Values[i].Kind == JsKind.Number && !double.IsInfinity(Values[i].Number) ? Values[i].Number + 0.0 : double.NaN;
        public string TextAt(int i) => Values[i].Kind == JsKind.String ? Values[i].Text : null;
        public bool TruthyAt(int i)
        {
            JsValue value = Values[i];
            return value.Kind == JsKind.Bool ? value.Bool : value.Kind == JsKind.Number ? !double.IsNaN(NumberAt(i)) && value.Number != 0 : value.Kind == JsKind.String && value.Text.Length > 0;
        }

        public CueEvent Add(string key, JsValue value)
        {
            Keys.Add(key);
            Values.Add(value);
            return this;
        }
    }

    /// <summary>
    /// What the cue packet reads of a bout beyond the engine contract (Engine/BoutViews.cs): the listener (world.ear, which the sidecar sets: feed.mjs
    /// setEar), the sound log (log.js readSounds), the verdict's winner (battleend.js world.verdict), and of a man: dormant (fighter.dormant), his mass
    /// with his kit (body.massKg) and whether he is a machine (body.gear.machine). RACE's: Game/CueFeed.cs.
    /// </summary>
    public interface ICueFeed
    {
        /// <summary>The bout (the contract's view of the world the feed reads).</summary>
        IBoutView Bout { get; }
        /// <summary>world.ear is set.</summary>
        bool HasEar { get; }
        /// <summary>feed.mjs setEar: `world.ear ??= { x: 0, y: 0, z: 0, radius: 20 }`, then its x, y, z and radius set.</summary>
        void SetEar(double x, double y, double z, double radius);
        /// <summary>log.js:54 readSounds(world, cursor): the events logged since `cursor`, oldest first (null: a slot of the ring with none), and the cursor to read from next. The list and its events are the feed's, good until it is asked again.</summary>
        List<CueEvent> ReadSounds(double cursor, out double next);
        /// <summary>world.verdict?.winner: the winning corner, or null (none yet, or a draw).</summary>
        string Winner { get; }
        /// <summary>fighter.dormant, as a boolean.</summary>
        bool Dormant(IFighterView man);
        /// <summary>body.massKg (with his kit), or null.</summary>
        double? MassKg(IFighterView man);
        /// <summary>body.gear?.machine, as a boolean.</summary>
        bool Machine(IFighterView man);
    }

    /// <summary>livesound.mjs createLiveSound: one sidecar's sound. <see cref="Ear"/> before a tick's steps, <see cref="Packet"/> after them.</summary>
    public sealed class HrplCues
    {
        /// <summary>feed.mjs:15 SOUND_PACKET: the packet kind the sidecar sends the sound in (after a tick's frames, before its status).</summary>
        public const byte Kind = 0x8d;

        // feed.mjs soundReader's world and cursor (:72-73), and livesound.mjs:37 `voiced`: the bout the voices went out with.
        private IBoutView _readBout;
        private double _cursor;
        private readonly JsJson _json = new JsJson();
        private IBoutView _voiced;

        /// <summary>
        /// livesound.mjs:40 ear(world, ear): the tick's ear (finite x and z) set on the world, its height 1.6 and its radius 20 where the tick leaves
        /// them out; with none, the default ear (the men's midpoint) on a world that has none yet; else nothing.
        /// </summary>
        public void Ear(ICueFeed feed, CueEar ear)
        {
            if (ear != null && Finite(ear.X) && Finite(ear.Z)) feed.SetEar(ear.X.Value, ear.Y ?? 1.6, ear.Z.Value, ear.Radius ?? 20);
            else if (!feed.HasEar)
            {
                double[] at = DefaultEar(feed.Bout);
                feed.SetEar(at[0], at[1], at[2], at[3]);
            }
        }

        /// <summary>livesound.mjs:44 packet(world): the events logged since the last packet, and the JSON text of soundPacket (with the voices the first time for this bout).</summary>
        public string Packet(ICueFeed feed)
        {
            List<CueEvent> events = Take(feed);
            bool first = _voiced != feed.Bout;
            _voiced = feed.Bout;
            return SoundPacket(feed, events, first);
        }

        /// <summary>
        /// (slice P-SOUND) The live in-process packet: the men go into `frame` as typed numbers (<see cref="Fill"/>) and the JSON is the packet without its
        /// "fighters" (time, events, winner and the first packet's voices, corners and place), which are few.
        /// </summary>
        public string Packet(ICueFeed feed, SoundFrame frame) => Written(feed, frame)?.Text ?? "";

        /// <summary>
        /// The same, in a writer of this one's own: good until the next is asked for. Null where the frame says it all: its events and winner were put in it
        /// too, as it asked (<see cref="SoundFrame.TakesEvents"/>), and this is not the bout's first packet, which has the voices.
        /// </summary>
        public JsJson Written(ICueFeed feed, SoundFrame frame)
        {
            List<CueEvent> events = Take(feed);
            bool first = _voiced != feed.Bout;
            _voiced = feed.Bout;
            Fill(frame, feed);
            frame.HasEvents = frame.TakesEvents && !first;
            if (frame.HasEvents)
            {
                frame.Hold(events, feed.Winner);
                frame.Time = feed.Bout.Time;
                return null;
            }
            return SoundPacket(_json.Clear(), feed, events, first, false);
        }

        /// <summary>
        /// (slice P-SOUND) AudioFighter of each man as numbers, as the viewer's reader takes them from the JSON AudioFighter writes: a value that is not
        /// finite is null there, which reads as absent for fear and adrenaline (NaN), 0 for exertion, and 0 for a point's coordinate.
        /// </summary>
        public static void Fill(SoundFrame frame, ICueFeed feed)
        {
            IReadOnlyList<IFighterView> men = feed.Bout.Men;
            frame.Begin(men.Count);
            for (int i = 0; i < men.Count; i++)
            {
                IFighterView man = men[i];
                IMoodView mood = feed.Bout.MoodOf(man);
                frame.Id[i] = man.Id;
                frame.State[i] = man.Condition;
                frame.Flags[i] = (byte)((feed.Dormant(man) ? SoundFrame.DormantBit : 0) | (mood.Crawling ? SoundFrame.CrawlingBit : 0) | (mood.Panicked ? SoundFrame.PanickedBit : 0));
                frame.Fear[i] = Read(mood.Fear, double.NaN);
                frame.Adrenaline[i] = Read(mood.Adrenaline, double.NaN);
                frame.Exertion[i] = Read(ExertionOf(man.Stamina, mood.OverdraftDepth ?? 0), 0);
                IReadOnlyList<double> x = man.Joints;
                for (int k = 0; k < 3; k++)
                {
                    frame.Head[i * 3 + k] = x == null ? double.NaN : Read(x[P.Head * 3 + k], 0);
                    frame.Pelvis[i * 3 + k] = x == null ? double.NaN : Read(x[P.Pelvis * 3 + k], 0);
                }
            }
        }

        // A number as the JSON round trip gives it: itself, or `absent` where it is NaN or infinite (written null).
        private static double Read(double? value, double absent) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? value.Value : absent;

        // Number.isFinite of a number that may be absent (undefined: false).
        private static bool Finite(double? x) => x.HasValue && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value);

        /// <summary>
        /// livesound.mjs:27 defaultEar(world): the men's midpoint (the mean of their first points, by a sum from 0 in their order), at a man's height at
        /// least (1.6 m), 20 m round; with no man with points, the origin at 1.6 m. As { x, y, z, radius }.
        /// </summary>
        public static double[] DefaultEar(IBoutView bout)
        {
            var men = new List<IFighterView>();
            foreach (IFighterView man in bout.Men) if (man.Joints != null) men.Add(man); // js-for-of
            if (men.Count == 0) return new[] { 0, 1.6, 0, 20 };
            double Mean(int k)
            {
                double sum = 0;
                foreach (IFighterView man in men) sum += man.Joints[k]; // js-for-of
                return sum / men.Count;
            }
            return new[] { Mean(0), Js.Max(Mean(1), 1.6), Mean(2), 20 };
        }

        /// <summary>
        /// feed.mjs:75 the reader's take(now): the events logged since the last take, oldest first (log.js readSounds); a bout it has not read starts at
        /// what that bout has logged already (engine.js frame: what was logged before the ear came to it is not played).
        /// </summary>
        private List<CueEvent> Take(ICueFeed feed)
        {
            if (feed.Bout != _readBout)
            {
                _readBout = feed.Bout;
                feed.ReadSounds(0, out _cursor);
            }
            return feed.ReadSounds(_cursor, out _cursor);
        }

        /// <summary>
        /// feed.mjs:92 soundPacket(world, events, withVoices) as JSON.stringify writes it: `{ time, events, fighters, winner }` (world.time, the events,
        /// audioFighter of each man, world.verdict's winner or null), and with the voices: `voices` (audioVoice of each), `corners` (each man's, or null)
        /// and `place` (the world's, or null).
        /// </summary>
        public static string SoundPacket(ICueFeed feed, List<CueEvent> events, bool withVoices) => SoundPacket(new JsJson(), feed, events, withVoices, true).Text;

        // (slice P-SOUND) `withFighters` false: the men's array left out (they go as a SoundFrame).
        private static JsJson SoundPacket(JsJson json, ICueFeed feed, List<CueEvent> events, bool withVoices, bool withFighters)
        {
            IBoutView bout = feed.Bout;
            json.Open();
            // (`world.time ?? 0`: every world's time is a number)
            json.Value("time", bout.Time);
            json.Key("events").OpenArray();
            foreach (CueEvent e in events) WriteEvent(json, e); // js-for-of
            json.CloseArray();
            if (withFighters)
            {
                json.Key("fighters").OpenArray();
                foreach (IFighterView man in bout.Men) AudioFighter(json, feed, man); // js-for-of
                json.CloseArray();
            }
            json.Key("winner").String(feed.Winner);
            if (withVoices)
            {
                json.Key("voices").OpenArray();
                foreach (IFighterView man in bout.Men) AudioVoice(json, feed, man); // js-for-of
                json.CloseArray();
                json.Key("corners").OpenArray();
                foreach (IFighterView man in bout.Men) json.String(man.Side); // js-for-of
                json.CloseArray();
                json.Key("place").String(bout.Arena.Place);
            }
            return json.Close();
        }

        /// <summary>
        /// feed.mjs:28 audioVoice(fighter): what never changes of a man, for his voice: `{ id, sex, heightM, heightCm, bodyMassKg, massKg, age, exercise,
        /// machine }`, each absent one null (a body or inputs with none: all of them). The inputs are read by their keys (the rig's record); a number the
        /// source holds undefined is NaN here (the rig's heightM and bodyMassKg, the inputs' heightCm), which JSON.stringify writes null as it writes the
        /// source's `?? null`.
        /// </summary>
        public static void AudioVoice(JsJson json, ICueFeed feed, IFighterView man)
        {
            IRigView rig = man.Rig;
            TableRecord inputs = rig?.Inputs;
            json.Open().Value("id", man.Id);
            json.Key("sex").String(inputs?.Get("sex") as string);
            NumberOrNull(json.Key("heightM"), rig != null ? rig.HeightM : (double?)null);
            NumberOrNull(json.Key("heightCm"), inputs?.Get("heightCm") as double?);
            NumberOrNull(json.Key("bodyMassKg"), rig != null ? rig.BodyMassKg : (double?)null);
            NumberOrNull(json.Key("massKg"), feed.MassKg(man));
            NumberOrNull(json.Key("age"), inputs?.Get("age") as double?);
            NumberOrNull(json.Key("exercise"), inputs?.Get("exercise") as double?);
            json.Value("machine", feed.Machine(man));
            json.Close();
        }

        /// <summary>
        /// feed.mjs:51 audioFighter(fighter): what the engine reads of a man at a tick: `{ id, state, dormant, crawling, panicked, fear, adrenaline,
        /// exertion, head, pelvis }` (cries.js tick and engine.js breathe's): the flags as booleans, fear and adrenaline null where he has none, his
        /// exertion (engine.js exertionOf), his head and pelvis [x, y, z], or null with no points.
        /// </summary>
        public static void AudioFighter(JsJson json, ICueFeed feed, IFighterView man)
        {
            IMoodView mood = feed.Bout.MoodOf(man);
            json.Open().Value("id", man.Id);
            json.Key("state").String(man.Condition);
            json.Value("dormant", feed.Dormant(man)).Value("crawling", mood.Crawling).Value("panicked", mood.Panicked);
            NumberOrNull(json.Key("fear"), mood.Fear);
            NumberOrNull(json.Key("adrenaline"), mood.Adrenaline);
            json.Value("exertion", ExertionOf(man.Stamina, mood.OverdraftDepth ?? 0));
            Point(json.Key("head"), man, P.Head);
            Point(json.Key("pelvis"), man, P.Pelvis);
            json.Close();
        }

        /// <summary>
        /// engine.js:115 exertionOf(fighter): how hard a man is working, for his breath: 0 rested .. 1 spent, past 1 in the overdraft (`depth`: physics/
        /// overdraft.js overdraftDepth(stamina), the mood's). `fighter.stamina ?? 1`: every man's stamina is a number.
        /// </summary>
        public static double ExertionOf(double stamina, double depth) => stamina < 0 ? 1 + depth * 0.5 : 1 - Js.Max(0, Js.Min(1, stamina));

        // feed.mjs:44 point(fighter, index): [x, y, z] of a particle; `fighter.x ? ... : null`.
        private static void Point(JsJson json, IFighterView man, int index)
        {
            IReadOnlyList<double> x = man.Joints;
            if (x == null)
            {
                json.Null();
                return;
            }
            json.OpenArray().Number(x[index * 3]).Number(x[index * 3 + 1]).Number(x[index * 3 + 2]).CloseArray();
        }

        // `value ?? null` written: a number, or null.
        private static void NumberOrNull(JsJson json, double? value)
        {
            if (value.HasValue) json.Number(value.Value);
            else json.Null();
        }

        /// <summary>
        /// A sound event as JSON.stringify writes it: its keys in its order, a key whose value is undefined or a function left out; a slot of the ring
        /// with no event (undefined in the source's array) `null`.
        /// </summary>
        public static void WriteEvent(JsJson json, CueEvent e)
        {
            if (e == null)
            {
                json.Null();
                return;
            }
            json.Open();
            for (int i = 0; i < e.Keys.Count; i++)
            {
                string key = e.Keys[i];
                JsValue value = e.Values[i];
                switch (value.Kind)
                {
                    case JsKind.Undefined:
                    case JsKind.Function:
                        break;
                    case JsKind.Null: json.Null(key); break;
                    case JsKind.Bool: json.Value(key, value.Bool); break;
                    case JsKind.Number: json.Value(key, value.Number); break;
                    case JsKind.String: json.Value(key, value.Text); break;
                    default: throw new NotPortedException("HrplCues: a sound event's " + key + " holding an object (no writer of the sound log logs one)");
                }
            }
            json.Close();
        }
    }
}
