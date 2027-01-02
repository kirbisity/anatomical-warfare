// src/audio/log.js, its writers (slice AUD-b): soundEvent (:30) and the ring it writes (world.sounds, world.soundsCount), readSounds (:54),
// soundHit (:192), soundWound (:204), cutSeverity (:211), soundVoice (:214), soundDown (:225), soundStep (:235), trackSwing (:253) and
// trackPunchSwing (:286), in the source's order, whole. Nothing here changes the simulation: a call reads values the physics has worked out
// and writes only world.sounds, world.soundsCount and the module's memory (world.Engine.AudioLog: fellAt, swings, punchesHeard), and with no
// ear (`world.ear` unset: every world the census fought but heard:fists) each returns at once.
//
// An event is the census' Sound (Engine/World.Fields.g.cs). The source builds it as `{ type, t, ...data, x, y, z }` and deletes `at`, so its
// keys are its data literal's, in the literal's order: the event carries them in its key log (Engine/JsKeyLog.cs, E4b's), and a key the
// literal holds as undefined (a hit's `mass` for a fist) is logged so. A data literal is a Sound whose log lists its keys (Data); the
// writers here make theirs, and the physics' own sound sites theirs (a clash's `a`, a horse's `gait`, a hit's `chained`: the census'
// since CENSUS-3's heard fights).
//
// The ring: `world.sounds ??= new Array(SOUND_RING)` is 4096 holes, made on the first event. A C#-made ring's holes are nulls, which the
// census' World.Sounds writes undefined, as the JS does (shape-overrides UNDEFINED 'world.sounds', CENSUS-3).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>readSounds' `{ events, cursor }` (log.js:54): the events since the cursor, oldest first (null where the source reads undefined), and the cursor to read from next.</summary>
    public sealed class SoundsRead
    {
        public readonly List<Sound> Events;
        public readonly double Cursor;

        public SoundsRead(List<Sound> events, double cursor)
        {
            Events = events;
            Cursor = cursor;
        }
    }

    public static partial class SoundLog
    {
        // ---- the log (log.js:23-59) ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A data literal for soundEvent: <paramref name="data"/> (its fields set) with the literal's keys, in its order (`key` or `key:u` for a key
        /// the literal holds as undefined: its field null). Returns <paramref name="data"/>.
        /// </summary>
        public static Sound Data(Sound data, params string[] keys)
        {
            var log = JsKeyLog.Of();
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                bool undefinedValue = key.EndsWith(":u", System.StringComparison.Ordinal);
                log.Set(undefinedValue ? key.Substring(0, key.Length - 2) : key, undefinedValue);
            }
            ((IJsKeyLogged)data).KeyLog = log;
            return data;
        }

        /// <summary>
        /// soundEvent(world, type, data) (log.js:30): record a sound event at `at` (data.at: a point; every caller gives one, so the port takes it
        /// apart from the data), unless the ear is too far off to hear it. <paramref name="data"/> is the literal's other keys (Data), which becomes
        /// the event: `{ type, t, ...data, x, y, z }`, its `at` deleted. A point that is no point (a NaN or infinite x or z) is nowhere to be heard;
        /// thunder, a gun's or a grenade's report and a flight scream carry over the whole map.
        /// </summary>
        public static void SoundEvent(World world, string type, double[] at, Sound data)
        {
            Ear ear = world.Ear;
            if (ear == null) return;
            // (`at ? at[0] : data.x`: no caller leaves `at` out; with none, the point is undefined, so nowhere.)
            double x = at != null ? at[0] : double.NaN;
            double y = at != null ? at[1] : double.NaN;
            double z = at != null ? at[2] : double.NaN;
            if (!Finite(x) || !Finite(z)) return;
            bool mapWide = type == "thunder" || type == "shot" && IsMapWideShot(data.Kind) || type == "voice" && data.Kind == "flee";
            if (!mapWide && JsMath.Hypot(x - ear.X, z - ear.Z) > ear.Radius) return;
            JsKeyLog keys = ((IJsKeyLogged)data).KeyLog;
            JsKeyLog log = JsKeyLog.Cleared(null, (keys != null ? keys.Count : 0) + 5);
            log.Set("type");
            log.Set("t");
            if (keys != null)
                for (int i = 0; i < keys.Count; i++)
                    if (keys.KeyAt(i) != "at") log.Set(keys.KeyAt(i), keys.UndefinedAt(i));
            log.Set("x");
            log.Set("y");
            log.Set("z");
            Heard(world, type, x, y, z, data, log);
        }

        // soundEvent's end: the event, its keys `log`, on the world's ring.
        private static void Heard(World world, string type, double x, double y, double z, Sound data, JsKeyLog log)
        {
            data.TypeValue = type;
            data.T = world.Time;
            data.X = x;
            data.Y = y;
            data.Z = z;
            ((IJsKeyLogged)data).KeyLog = log;
            if (world.Sounds == null)
            {
                world.Sounds = new List<Sound>(SoundRing);
                for (int i = 0; i < SoundRing; i++) world.Sounds.Add(null);
                world.JsSet("sounds");
            }
            double count = world.SoundsCount ?? 0;
            world.Sounds[(int)(count % SoundRing)] = data;
            world.SoundsCount = count + 1;
        }

        /// <summary>
        /// readSounds(world, cursor = 0) (log.js:54): the events recorded since `cursor` (a count of events, from the last read), oldest first, and
        /// the cursor to read from next. A reader that fell more than a ring behind gets the last ring of them. An index the ring has no slot for (a
        /// cursor below 0 or between two counts) reads undefined, as the source's array does: null here.
        /// </summary>
        public static SoundsRead ReadSounds(World world, double cursor = 0)
        {
            var events = new List<Sound>();
            return new SoundsRead(events, ReadSoundsInto(world, cursor, events));
        }

        /// <summary>ReadSounds, the events put in <paramref name="events"/> (emptied first); the cursor.</summary>
        internal static double ReadSoundsInto(World world, double cursor, List<Sound> events)
        {
            events.Clear();
            double count = world.SoundsCount ?? 0;
            for (double index = Js.Max(cursor, count - SoundRing); index < count; index += 1) events.Add(SlotOf(world.Sounds, index % SoundRing));
            return count;
        }

        // Number.isFinite.
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // `array[index]` on the ring: undefined (null) off its slots.
        private static Sound SlotOf(List<Sound> ring, double index) =>
            index >= 0 && index < ring.Count && index == System.Math.Floor(index) ? ring[(int)index] : null;

        // ---- the events the hooks write (log.js:175-297) -------------------------------------------------------------------------------------------

        /// <summary>
        /// soundHit(world, struck, by, part, at, { energy, impulse, striker, covering = null, braced = false, deltaV = 0 }) (log.js:192): a blow landed
        /// on `struck`'s `part` at `at`, by `by` (or null), with the energy it spent (J) and its impulse (N s); `covering` what it met if not what he
        /// wears there (a shield's face). `deltaV` (m/s) above nothing, and he not out, he grunts with it. A weapon's blow carries the weapon's mass.
        /// A prisoner chained where he kneels (`kneel.chained`) adds `chained: true`.
        /// </summary>
        public static void SoundHit(World world, Fighter struck, Fighter by, string part, double[] at, double energy, double impulse, string striker,
            string covering = null, bool braced = false, double deltaV = 0)
        {
            if (world.Ear == null) return;
            // `mass`: the weapon's (kg) for a weapon's blow: a heavier one is heard lower.
            double? mass = IsWeaponStriker(striker) ? by?.Weapon?.Spec?.Mass : null;
            string met = covering ?? CoveringAt(world.Tables, world.Memo, struck, part);
            // (`chained`: a prisoner chained up where he kneels: his shackles rattle under the blow.)
            bool chained = struck.Kneel?.Chained == true;
            var keys = new List<string> { "at", "energy", "impulse", "striker", "covering", "part", "braced", "who", "by", mass.HasValue ? "mass" : "mass:u" };
            if (chained) keys.Add("chained");
            SoundEvent(world, "hit", at, Data(new Sound
            {
                Energy = energy, Impulse = impulse, Striker = striker, Covering = met, Part = part, Braced = braced, Who = struck.Id, By = by != null ? by.Id : -1, Mass = mass,
                Chained = chained ? true : (bool?)null,
            }, keys.ToArray()));
            // (The blow's energy and what it met go with his voice: the pain of it to him is the cry director's, audio/cries.js.)
            if (deltaV > 0 && struck.State != "out")
                SoundVoice(world, struck, "struck", Js.Min(1, deltaV / StruckFull), Data(new Sound { Energy = energy, Covering = met }, "energy", "covering"));
        }

        /// <summary>soundWound(world, fighter, kind, severity, at) (log.js:204): a wound opened or a bone broken at `at`: cut | stab | bone | crush, `severity` 0..1; a bad one (CRY_FROM or worse) and he cries out, unless he is out.</summary>
        public static void SoundWound(World world, Fighter fighter, string kind, double severity, double[] at)
        {
            if (world.Ear == null) return;
            SoundEvent(world, "wound", at, Data(new Sound { Kind = kind, Severity = severity, Who = fighter.Id }, "at", "kind", "severity", "who"));
            if (severity >= CryFrom && fighter.State != "out") SoundVoice(world, fighter, "wound", severity);
        }

        /// <summary>cutSeverity(joules) (log.js:211): a cut's severity, from the energy (J) it spent opening the flesh: Math.min(1, joules / CUT_FULL).</summary>
        public static double CutSeverity(double joules) => Js.Min(1, joules / CutFull);

        /// <summary>
        /// soundVoice(world, fighter, kind, strength, more = null) (log.js:214): his voice from his head: effort | struck | wound | death (and the
        /// level's roar, flee, grief; a gag), `strength` 0..1, then voiceOf's keys and `more`'s (a Data literal: a struck's energy and covering, or
        /// a burn's or a lash's striker). A voiceOf key that is null is the source's undefined.
        /// </summary>
        public static void SoundVoice(World world, Fighter fighter, string kind, double strength, Sound more = null)
        {
            if (world.Ear == null) return;
            // (A grunt under a blow or behind one wants an open throat; a cry wants breath besides. Of a man just killed it is the last of it.)
            if (kind == "struck" || kind == "effort" || kind == "death" ? !NeckHold.Voiced(fighter) : !NeckHold.CanCry(fighter)) return;
            Voice voice = VoiceOf(fighter);
            var data = new Sound { Kind = kind, Strength = strength, Size = voice.Size, Mass = voice.Mass, Who = voice.Who, Sex = voice.Sex, Age = voice.Age };
            var keys = new List<string> { "at", "kind", "strength", Maybe("size", voice.Size), Maybe("mass", voice.Mass), "who", voice.Sex != null ? "sex" : "sex:u", Maybe("age", voice.Age) };
            JsKeyLog extra = more != null ? ((IJsKeyLogged)more).KeyLog : null;
            if (extra != null)
            {
                // (`...more`: its keys after voiceOf's, each with its value.)
                for (int i = 0; i < extra.Count; i++)
                {
                    string key = extra.KeyAt(i);
                    if (key == "energy") data.Energy = more.Energy;
                    else if (key == "covering") data.Covering = more.Covering;
                    else if (key == "striker") data.Striker = more.Striker;
                    else throw new NotPortedException("audio/log.js:216 soundVoice: `more` with the key " + key + " (no caller gives one)");
                    keys.Add(extra.UndefinedAt(i) ? key + ":u" : key);
                }
            }
            SoundEvent(world, "voice", ParticleAt(fighter, P.Head), Data(data, keys.ToArray()));
        }

        private static string Maybe(string key, double? value) => value.HasValue ? key : key + ":u";

        /// <summary>
        /// soundDown(world, fighter, type, at, speed) (log.js:225): a body come down on the floor (`fall`) or a jump landed (`land`), at `at`, going
        /// `speed` m/s into it. A fall slower than FALL_FROM makes no thud, and his hips bouncing on the floor within FALL_AGAIN s of the last thud
        /// are the same fall (fellAt, world.Engine.AudioLog). The ground and his armour are looked up whether or not the ear hears it.
        /// </summary>
        public static void SoundDown(World world, Fighter fighter, string type, double[] at, double speed)
        {
            if (world.Ear == null) return;
            OrderedMap<Fighter, double> fellAt = world.Engine.AudioLog.FellAt;
            if (type == "fall")
            {
                if (speed < FallFrom || world.Time - (fellAt.TryGetValue(fighter, out double last) ? last : double.NegativeInfinity) < FallAgain) return;
                fellAt[fighter] = world.Time;
            }
            double? mass = fighter.Body.MassKg;
            string surface = Surface.SurfaceAt(world, at[0], at[1], at[2]);
            string armour = fighter.ArmourSound(world.Tables, world.Memo);
            SoundEvent(world, type, at, Data(new Sound { Mass = mass, Speed = speed, Surface = surface, Armour = armour, Who = fighter.Id },
                "at", Maybe("mass", mass), "speed", "surface", armour != null ? "armour" : "armour:u", "who"));
        }

        /// <summary>
        /// soundStep(world, fighter, side, at, speed) (log.js:235): a foot come down (`side` l or r) at `at`, the man going `speed` m/s: on what and
        /// how deep in water (audio/surface.js surfaceUnder), his mass and his kit's, his armour, heels (a heeled boot clicks), and his shoe.
        /// </summary>
        public static void SoundStep(World world, Fighter fighter, string side, double[] at, double speed)
        {
            Ear ear = world.Ear;
            if (ear == null) return;
            // (A step the ear is too far off to hear, or nowhere, is dropped by soundEvent; so before its data is made, which is most of them.)
            if (!Finite(at[0]) || !Finite(at[2]) || JsMath.Hypot(at[0] - ear.X, at[2] - ear.Z) > ear.Radius) return;
            SurfaceSpot ground = Surface.SurfaceUnder(world, at[0], at[1], at[2]);
            double? mass = fighter.Body.MassKg;
            double kit = fighter.Body.GearKg ?? 0;
            string armour = fighter.ArmourSound(world.Tables, world.Memo);
            GearTraits gear = fighter.Body.Gear;
            bool heels = (gear != null ? gear.HeelLift : 0) > 0;
            string shoe = gear?.Cover?.Feet ?? "bare";
            // (soundEvent's, the ear asked already: a step's keys are the same of every step, but for a mass or an armour that is undefined, and nothing sets one on an
            // event once it is on the ring, so all those of a kind share one log of them.)
            JsKeyLog[] logs = world.Engine.Physics.StepKeys;
            int kind = (mass.HasValue ? 0 : 1) + (armour != null ? 0 : 2);
            JsKeyLog log = logs[kind] ??= StepKeysOf(!mass.HasValue, armour == null);
            // (Most sounds of a battle are steps: the one this one takes the place of on the ring, SOUND_RING sounds old and read long ago, if it was such a
            // step too, is written over whole: nothing but these fields is ever set on it.)
            Sound gone = world.Sounds != null ? world.Sounds[(int)((world.SoundsCount ?? 0) % SoundRing)] : null;
            Sound step = gone != null && ReferenceEquals(((IJsKeyLogged)gone).KeyLog, log) ? gone : new Sound();
            step.Speed = speed;
            step.Mass = mass;
            step.Kit = kit;
            step.Surface = ground.Surface;
            step.Depth = ground.Depth;
            step.Armour = armour;
            step.Heels = heels;
            step.Shoe = shoe;
            step.Who = fighter.Id;
            step.Foot = side;
            Heard(world, "step", at[0], at[1], at[2], step, log);
        }

        // `{ type, t, speed, mass, kit, surface, depth, armour, heels, shoe, who, foot, x, y, z }`.
        private static JsKeyLog StepKeysOf(bool noMass, bool noArmour)
        {
            JsKeyLog log = JsKeyLog.Of("type", "t", "speed");
            log.Set("mass", noMass);
            log.Set("kit");
            log.Set("surface");
            log.Set("depth");
            log.Set("armour", noArmour);
            log.Set("heels");
            log.Set("shoe");
            log.Set("who");
            log.Set("foot");
            log.Set("x");
            log.Set("y");
            log.Set("z");
            return log;
        }

        /// <summary>
        /// trackSwing(world, fighter, weapon, stroke) (log.js:253): follow a held weapon's tip through its stroke (`stroke`: its strike in flight,
        /// Arms.StrokeOf, or null), once a step: when the tip, having gone faster than SWING_FROM, starts to slow, that was the fastest of the stroke
        /// and the swing is logged there, once (swings, world.Engine.AudioLog: `{ stroke, peak, at, sent }` by weapon).
        /// </summary>
        public static void TrackSwing(World world, Fighter fighter, Weapon weapon, Punch stroke)
        {
            if (world.Ear == null) return;
            OrderedMap<Weapon, SwingSeen> swings = world.Engine.AudioLog.Swings;
            if (!swings.TryGetValue(weapon, out SwingSeen seen) || seen == null || seen.Stroke != stroke)
            {
                seen = new SwingSeen { Stroke = stroke, Peak = 0, At = null, Sent = false };
                swings[weapon] = seen;
            }
            if (stroke == null || seen.Sent || weapon.TipVelocity == null) return;
            double[] v = weapon.TipVelocity;
            double speed = JsMath.Hypot(v[0], v[1], v[2]);
            if (speed >= seen.Peak)
            {
                seen.Peak = speed;
                seen.At = weapon.Tip != null ? (double[])weapon.Tip.Clone() : null;
                return;
            }
            if (seen.Peak < SwingFrom || seen.At == null) return;
            seen.Sent = true;
            WeaponSpec spec = weapon.Spec;
            // `head`: what leads the stroke through the air (a weight, a mace's: the recorded whoosh; or an edge).
            SoundEvent(world, "swing", seen.At, Data(new Sound
            {
                Speed = seen.Peak, Length = spec.Length, Mass = spec.Mass, Head = (spec.Harm?.Swing?.Cut ?? 0) > 0 ? "blade" : "blunt", Who = fighter.Id,
            }, "at", "speed", Maybe("length", spec.Length), Maybe("mass", spec.Mass), "head", "who"));
        }

        /// <summary>
        /// trackPunchSwing(world, fighter) (log.js:286): an unarmed strike's whoosh (anything not a blade's path, landed or not yet past its windup
        /// is passed over), once a strike (punchesHeard, world.Engine.AudioLog), logged as its drive starts: `speed` the faster of the limb's now, his
        /// last strike's peak and PUNCH_SWING_LEAST; `reach` the drive's time left (at least 0.12 s); `head` foot for a foot or a knee, else fist.
        /// </summary>
        public static void TrackPunchSwing(World world, Fighter fighter)
        {
            if (world.Ear == null) return;
            Punch punch = fighter.Punch;
            OrderedSet<Punch> heard = world.Engine.AudioLog.PunchesHeard;
            // (`punch.limb === undefined`: Punch.Limb is null for a second stroke (a With: no limb), and NaN for a grapple's P[undefined].)
            if (punch == null || punch.Spec.Path == "blade" || punch.Landed || !punch.Limb.HasValue || double.IsNaN(punch.Limb.Value) || heard.Contains(punch)) return;
            if (punch.T < (punch.Spec.Windup ?? 0)) return;
            int i = (int)punch.Limb.Value * 3;
            double speed = JsMath.Hypot(fighter.V[i], fighter.V[i + 1], fighter.V[i + 2]);
            heard.Add(punch);
            string limb = punch.Spec.Limb ?? "";
            bool foot = limb.EndsWith("Foot", System.StringComparison.Ordinal) || limb.EndsWith("Knee", System.StringComparison.Ordinal);
            SoundEvent(world, "swing", ParticleAt(fighter, (int)punch.Limb.Value), Data(new Sound
            {
                Speed = Js.Max(Js.Max(speed, fighter.Stats?.LastHandSpeed ?? 0), PunchSwingLeast), Length = foot ? 0.9 : 0.7, Mass = foot ? 8 : 2, Head = foot ? "foot" : "fist",
                Reach = Js.Max(0.12, (punch.Spec.ExtendUntil ?? 0.25) - punch.T), Who = fighter.Id,
            }, "at", "speed", "length", "mass", "head", "reach", "who"));
        }
    }
}
