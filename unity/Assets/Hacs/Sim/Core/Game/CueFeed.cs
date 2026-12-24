// Slice CUES: RACE's side of the cue packet's feed (Game/Frames/HrplCues.cs ICueFeed): what the sidecar's sound packet reads of the world that the
// engine contract (Engine/BoutViews.cs) does not hold. The listener (feed.mjs setEar: world.ear), the sound log (src/audio/log.js readSounds over
// the ring Physics/SoundLog writes: world.sounds, world.soundsCount), the verdict's winner (battleend.js world.verdict), and of a man: dormant, his
// mass with his kit and whether he is a machine. Each is a candidate for the contract (K1's to take in); until then this is the one place the
// producer's sound reaches the world.
//
// An event is the census' Sound; its keys are its key log's (Engine/JsKeyLog: the writer's data literal's keys in the literal's order, log.js:42
// `{ type, t, ...data, x, y, z }`, `at` deleted), a key that holds undefined left out, each with its field's value. Every event soundEvent logs
// carries its key log (SoundLog.SoundEvent).
using System.Collections.Generic;
using Hacs.Game.Frames;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>A world's cue feed: <see cref="ICueFeed"/> over the world's own fields.</summary>
    public sealed class CueFeed : ICueFeed
    {
        private readonly World _world;
        // (what the last read gave, filled again by the next: the packet is written of it at once)
        private readonly List<Sound> _sounds = new List<Sound>();
        private readonly List<CueEvent> _events = new List<CueEvent>(), _made = new List<CueEvent>();

        public CueFeed(World world) { _world = world; }

        public IBoutView Bout => _world;

        public bool HasEar => _world.Ear != null;

        /// <summary>feed.mjs:18 setEar: `world.ear ??= { x: 0, y: 0, z: 0, radius: 20 }` (a new key of the world, last), then its four set.</summary>
        public void SetEar(double x, double y, double z, double radius)
        {
            if (_world.Ear == null)
            {
                _world.Ear = new Ear { X = 0, Y = 0, Z = 0, Radius = 20 };
            }
            _world.Ear.X = x;
            _world.Ear.Y = y;
            _world.Ear.Z = z;
            _world.Ear.Radius = radius;
        }

        /// <summary>log.js:54 readSounds(world, cursor) (SoundLog.ReadSounds), each event as the packet writes it.</summary>
        public List<CueEvent> ReadSounds(double cursor, out double next)
        {
            next = SoundLog.ReadSoundsInto(_world, cursor, _sounds);
            _events.Clear();
            for (int i = 0; i < _sounds.Count; i++)
            {
                if (i == _made.Count) _made.Add(new CueEvent());
                _events.Add(_sounds[i] == null ? null : EventOf(_sounds[i], _made[i].Emptied()));
            }
            _sounds.Clear();
            return _events;
        }

        public string Winner => _world.Verdict?.Winner;

        public bool Dormant(IFighterView man) => ((Fighter)man).Dormant == true;

        public double? MassKg(IFighterView man) => ((Fighter)man).Body?.MassKg;

        public bool Machine(IFighterView man) => ((Fighter)man).Body?.Gear?.Machine == true;

        /// <summary>A sound event's keys in its key log's order, each key that holds undefined left out, with its value.</summary>
        public static CueEvent EventOf(Sound e) => EventOf(e, new CueEvent());

        private static CueEvent EventOf(Sound e, CueEvent cue)
        {
            JsKeyLog log = ((IJsKeyLogged)e).KeyLog ?? throw new System.InvalidOperationException("CueFeed: a sound event (" + e.TypeValue + ") with no key log: not one soundEvent made");
            for (int i = 0; i < log.Count; i++)
                if (!log.UndefinedAt(i)) cue.Add(log.KeyAt(i), ValueOf(e, log.KeyAt(i)));
            return cue;
        }

        private static JsValue Number(double? value) => value.HasValue ? JsValue.Of(value.Value) : JsValue.Null;

        private static JsValue Flag(bool? value) => value.HasValue ? JsValue.Of(value.Value) : JsValue.Null;

        /// <summary>The value of one key of a sound event (the census' Sound: 48 keys). A key the census' Sound has no field for stops here, named.</summary>
        private static JsValue ValueOf(Sound e, string key)
        {
            switch (key)
            {
                case "type": return JsValue.Of(e.TypeValue);
                case "t": return JsValue.Of(e.T);
                case "x": return JsValue.Of(e.X);
                case "y": return JsValue.Of(e.Y);
                case "z": return JsValue.Of(e.Z);
                case "kind": return JsValue.Of(e.Kind);
                case "sex": return JsValue.Of(e.Sex);
                case "surface": return JsValue.Of(e.Surface);
                case "armour": return JsValue.Of(e.Armour);
                case "shoe": return JsValue.Of(e.Shoe);
                case "foot": return JsValue.Of(e.Foot);
                case "head": return JsValue.Of(e.Head);
                case "striker": return JsValue.Of(e.Striker);
                case "covering": return JsValue.Of(e.Covering);
                case "part": return JsValue.Of(e.Part);
                case "a": return JsValue.Of(e.A);
                case "b": return JsValue.Of(e.B);
                case "gait": return JsValue.Of(e.Gait);
                case "leg": return JsValue.Of(e.Leg);
                case "bard": return JsValue.Of(e.Bard);
                case "rider": return JsValue.Of(e.Rider);
                case "weapon": return JsValue.Of(e.Weapon);
                case "state": return JsValue.Of(e.State);
                case "id": return JsValue.Of(e.Id);
                case "strength": return Number(e.Strength);
                case "size": return Number(e.Size);
                case "mass": return Number(e.Mass);
                case "who": return Number(e.Who);
                case "age": return Number(e.Age);
                case "speed": return Number(e.Speed);
                case "kit": return Number(e.Kit);
                case "depth": return Number(e.Depth);
                case "length": return Number(e.Length);
                case "reach": return Number(e.Reach);
                case "energy": return Number(e.Energy);
                case "impulse": return Number(e.Impulse);
                case "by": return Number(e.By);
                case "severity": return Number(e.Severity);
                case "horse": return Number(e.Horse);
                case "seconds": return Number(e.Seconds);
                case "closest": return Number(e.Closest);
                case "heels": return Flag(e.Heels);
                case "braced": return Flag(e.Braced);
                case "slide": return Flag(e.Slide);
                case "deflect": return Flag(e.Deflect);
                case "chained": return Flag(e.Chained);
                case "byPlayer": return e.ByPlayer;
                case "big": return e.Big;
                default: throw new System.InvalidOperationException("CueFeed: a sound event's key " + key + " (" + e.TypeValue + ") that the census' Sound has no field for");
            }
        }
    }
}
