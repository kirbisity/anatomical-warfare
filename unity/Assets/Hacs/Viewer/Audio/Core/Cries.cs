using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The voices (src/audio/sfx/voice.js: the cries' kinds, a man's pitch and body) and the cry director (src/audio/cries.js), ported line for
    /// line: which of the logged voices are heard, rationed (pain not force, adrenaline masking it, a budget, a spacing, each man's cooldown),
    /// each a reaction's time after the blow and at his own pitch. Its dice are the director's (<see cref="IAudioDice"/>, site Cries).
    /// </summary>
    public static class Cries
    {
        public struct CryKind
        {
            public double Level, Low, Seconds, Weight, Cooldown;
            public CryKind(double level, double low, double seconds, double weight, double cooldown) { Level = level; Low = low; Seconds = seconds; Weight = weight; Cooldown = cooldown; }
        }

        /// <summary>CRY_KINDS (sfx/voice.js) with each kind's cooldown (cries.js CRIES.cooldown).</summary>
        public static bool KindOf(string kind, out CryKind spec)
        {
            switch (kind)
            {
                case "hurt": spec = new CryKind(84, 8, 0.45, 1, 2.5); return true;
                case "scream": spec = new CryKind(92, 6, 1.1, 2, 4); return true;
                case "moan": spec = new CryKind(72, 4, 1.4, 0.5, 5); return true;
                case "fear": spec = new CryKind(86, 6, 0.9, 1, 3.5); return true;
                case "dying": spec = new CryKind(88, 4, 1.6, 3, 0); return true;
                case "gag": spec = new CryKind(76, 6, 0.5, 1.5, 1.5); return true;
                case "flee": spec = new CryKind(92, 6, 2.4, 2.5, 0); return true;
                default: spec = default; return false;
            }
        }

        public static string CrySex(string sex) => sex == "female" ? "female" : "male";

        private static void Reference(string sex, out double height, out double mass)
        {
            if (CrySex(sex) == "female") { height = 1.65; mass = 62; }
            else { height = 1.78; mass = 80; }
        }

        /// <summary>sfx/voice.js cryPersonal: a man's own pitch offset (0..1) from his id.</summary>
        public static double CryPersonal(int id)
        {
            uint h = unchecked((uint)(id + 1) * 2654435761u) ^ 0x9e3779b9u;
            h = unchecked((h ^ (h >> 15)) * 2246822507u);
            return (h ^ (h >> 13)) / 4294967296.0;
        }

        /// <summary>sfx/voice.js cryRate: his voice's pitch (by height, mass, age, his own), `jitter` -1..1 a cry's drift.</summary>
        public static double CryRate(AudioVoice voice, double jitter = 0)
        {
            Reference(voice.Sex, out double refHeight, out double refMass);
            double years = SoundMath.Or(voice.Age, 30);
            double youth = 1 + 0.025 * Math.Max(0, 18 - years);
            double elder = Math.Max(0.9, 1 - 0.004 * Math.Max(0, years - 40));
            double own = 1 + 0.05 * (CryPersonal(voice.Id) * 2 - 1);
            double rate = JsMath.Pow(refHeight / SoundMath.Clamp(voice.VoiceHeight, 0.9, 2.4), 0.9) * JsMath.Pow(refMass / SoundMath.Clamp(voice.VoiceMass, 25, 220), 0.12) * youth * elder * own * (1 + 0.03 * jitter);
            return SoundMath.Clamp(rate, 0.78, 1.3);
        }

        /// <summary>sfx/voice.js cryBody: { db (a bigger, fitter man louder), hold (and longer) }.</summary>
        public static void CryBody(AudioVoice voice, out double db, out double hold)
        {
            Reference(voice.Sex, out double refHeight, out double refMass);
            double size = (SoundMath.Clamp(voice.VoiceHeight, 0.9, 2.4) / refHeight) * JsMath.Sqrt(SoundMath.Clamp(voice.VoiceMass, 25, 220) / refMass);
            double raw = 9 * JsMath.Log2(size) + 3 * (SoundMath.Or(voice.Exercise, 0.5) - 0.5) - 0.06 * Math.Max(0, SoundMath.Or(voice.Age, 30) - 50);
            db = SoundMath.Clamp(raw, -4, 4);
            hold = SoundMath.Clamp(JsMath.Pow(size, 1.5), 0.75, 1.4);
        }

        public static double CryLevel(CryInfo cry)
        {
            KindOf(cry.Kind, out CryKind spec);
            return spec.Level - spec.Low * (1 - SoundMath.Clamp(cry.Intensity, 0, 1)) + cry.Db;
        }

        // ---- cries.js CRY_PAIN, CRY_CHANCE

        private static double Through(string covering)
        {
            switch (covering ?? "flesh")
            {
                case "flesh": return 1;
                case "padded": return 0.55;
                case "leather": return 0.5;
                case "lamellar": return 0.35;
                case "scale": return 0.35;
                case "mail": return 0.3;
                case "plate": return 0.15;
                case "wood": return 0;
                case "shieldmetal": return 0;
                default: return 0.4;
            }
        }

        public static double CryToughness(AudioVoice voice)
        {
            double exercise = SoundMath.Or(voice.Exercise, 0.5);
            double age = Math.Max(0.7, 1 - 0.01 * Math.Max(0, SoundMath.Or(voice.Age, 30) - 40));
            return 60 * JsMath.Pow(voice.VoiceMass / 75, 0.8) * (0.7 + 0.6 * exercise) * age;
        }

        public static double CryPain(AudioVoice voice, double energy, string covering)
        {
            double felt = SoundMath.Or(energy, 0) * Through(covering);
            double ratio = felt / CryToughness(voice);
            if (ratio <= 0.15) return 0;
            return Math.Min(1, JsMath.Log(ratio / 0.15) / JsMath.Log(3 / 0.15));
        }

        public static double HurtChance(double pain, double adrenaline)
        {
            if (pain < 0.2) return 0;
            return 0.85 * JsMath.Pow((pain - 0.2) / (1 - 0.2), 1.3) * (1 - 0.85 * Math.Min(1, adrenaline));
        }

        public static double WoundChance(double severity, double adrenaline) => Math.Min(1, 0.4 + 0.6 * severity) * (1 - 0.5 * Math.Min(1, adrenaline));
    }

    /// <summary>cries.js createCryDirector: its memory of each man, the cries still sounding, the last start and the last ambient cry.</summary>
    public sealed class CryDirector
    {
        private sealed class Seen
        {
            public double QuietUntil = double.NegativeInfinity, NextMoan, NextFear, PainUntil = double.NegativeInfinity;
            public string State;
            public bool Panicked, Died;
        }

        private struct Sounding { public int Who; public double Ends; }

        private sealed class Wanted
        {
            public AudioFighter Fighter;
            public string Kind;
            public double Intensity, X, Y, Z, Distance, Pitch;
            public bool Always, Delayed, Pain, Grief, Far, Held;
        }

        // CRIES
        private const double Near = 16, NearBattle = 9, CrowdWithin = 20, DelayFrom = 0.07, DelayTo = 0.16;
        private const int CrowdFrom = 10, BudgetFew = 3, BudgetBattle = 2;
        private const double SpacingFew = 0.25, SpacingBattle = 1.5, AmbientGapFew = 2, AmbientGapBattle = 5;

        private readonly IAudioDice _dice;
        private readonly Dictionary<int, Seen> _men = new Dictionary<int, Seen>();
        private readonly List<Sounding> _sounding = new List<Sounding>();
        private readonly List<Wanted> _wanted = new List<Wanted>();
        private double _lastStart = double.NegativeInfinity, _lastAmbient = double.NegativeInfinity;

        public CryDirector(IAudioDice dice) { _dice = dice; }

        public void Reset()
        {
            _men.Clear();
            _sounding.Clear();
            _lastStart = double.NegativeInfinity;
            _lastAmbient = double.NegativeInfinity;
        }

        private double Random() => _dice.Next(AudioDiceSite.Cries);

        private Seen Memory(AudioFighter fighter, double now)
        {
            if (_men.TryGetValue(fighter.Id, out Seen seen)) return seen;
            seen = new Seen { State = fighter.State, Panicked = fighter.Panicked };
            seen.NextMoan = now + SoundMath.Lerp(7, 14, _dice.Next(AudioDiceSite.CriesMemory));
            seen.NextFear = now + SoundMath.Lerp(4, 9, _dice.Next(AudioDiceSite.CriesMemory));
            _men[fighter.Id] = seen;
            return seen;
        }

        private static AudioFighter FighterOf(List<AudioFighter> fighters, int who)
        {
            if (who >= 0 && who < fighters.Count && fighters[who].Id == who) return fighters[who];
            foreach (AudioFighter f in fighters) if (f.Id == who) return f;
            return null;
        }

        private static double Score(Wanted cry, double near)
        {
            Cries.KindOf(cry.Kind, out Cries.CryKind spec);
            return spec.Weight + cry.Intensity - cry.Distance / near;
        }

        /// <summary>
        /// One tick: the events (<paramref name="events"/>), their voices replaced by the cries let through, into <paramref name="voiced"/> (the others
        /// first, in order, then the cries). `cx, cy, cz`: the circle's centre (what is near is the circle's question).
        /// </summary>
        public void Tick(List<SoundEvent> events, List<AudioFighter> fighters, double cx, double cy, double cz, double now, List<SoundEvent> voiced)
        {
            voiced.Clear();
            _wanted.Clear();
            int crowd = 0;
            double r2 = CrowdWithin * CrowdWithin;
            foreach (AudioFighter f in fighters)
            {
                if (f.Dormant || f.State == "out") continue;
                double dx = f.Pelvis[0] - cx, dz = f.Pelvis[2] - cz;
                if (dx * dx + dz * dz < r2) crowd += 1;
            }
            bool battle = crowd >= CrowdFrom;
            double near = battle ? NearBattle : Near;

            foreach (SoundEvent e in events)
            {
                if (e.Type != "voice")
                {
                    voiced.Add(e);
                    continue;
                }
                AudioFighter fighter = FighterOf(fighters, e.Who);
                if (fighter == null || fighter.Machine) continue;
                Seen seen = Memory(fighter, now);
                double adrenaline = Math.Max(0, SoundMath.Or(fighter.Adrenaline, 0));
                AudioVoice voice = fighter.Voice;
                if (e.Kind == "death")
                {
                    if (seen.Died) continue;
                    seen.Died = true;
                    Want(fighter, "dying", 1, e.X, e.Y, e.Z, cx, cy, cz, near, always: true);
                }
                else if (e.Kind == "wound")
                {
                    double strength = SoundMath.Or(e.Strength, 0.5);
                    if (Random() < Cries.WoundChance(strength, adrenaline)) Want(fighter, "scream", strength * (1 - 0.35 * adrenaline * 0.5), e.X, e.Y, e.Z, cx, cy, cz, near, delayed: true);
                }
                else if (e.Kind == "struck" && (e.Striker == "lash" || e.Striker == "burn"))
                {
                    bool lash = e.Striker == "lash";
                    double chance = lash ? 0.96 : 0.9, mask = lash ? 0.15 : 0.1, scream = lash ? 0.28 : 0.4, floor = 0.6, gap = lash ? 0.65 : 1.2;
                    double when = SoundMath.Or(e.T, now);
                    if (when < seen.PainUntil || Random() >= chance * (1 - mask * Math.Min(1, adrenaline))) continue;
                    seen.PainUntil = when + gap;
                    double strength = SoundMath.Or(e.Strength, 0.5);
                    Want(fighter, strength >= scream ? "scream" : "hurt", Math.Max(floor, strength), e.X, e.Y, e.Z, cx, cy, cz, near, delayed: true, pain: true);
                }
                else if (e.Kind == "grief")
                {
                    double strength = SoundMath.Or(e.Strength, 0.5);
                    Want(fighter, strength >= 0.7 ? "fear" : "moan", strength, e.X, e.Y, e.Z, cx, cy, cz, near, grief: true);
                }
                else if (e.Kind == "roar")
                {
                    double strength = SoundMath.Or(e.Strength, 1);
                    Want(fighter, strength >= 0.7 ? "scream" : "moan", strength, e.X, e.Y, e.Z, cx, cy, cz, near, always: true, pitch: 0.82);
                }
                else if (e.Kind == "flee")
                {
                    Want(fighter, "flee", SoundMath.Or(e.Strength, 1), e.X, e.Y, e.Z, cx, cy, cz, near, always: true, far: true, held: true);
                }
                else if (e.Kind == "gag")
                {
                    Want(fighter, "gag", SoundMath.Or(e.Strength, 0.5), e.X, e.Y, e.Z, cx, cy, cz, near, always: true);
                }
                else if (e.Kind == "struck")
                {
                    double pain = !double.IsNaN(e.Energy) ? Cries.CryPain(voice, e.Energy, e.Covering) : SoundMath.Or(e.Strength, 0);
                    if (Random() < Cries.HurtChance(pain, adrenaline)) Want(fighter, pain >= 0.85 ? "scream" : "hurt", pain * (1 - 0.35 * adrenaline), e.X, e.Y, e.Z, cx, cy, cz, near, delayed: true);
                }
            }

            foreach (AudioFighter f in fighters)
            {
                if (f.Dormant || f.Machine) continue;
                if (!_men.TryGetValue(f.Id, out Seen seen))
                {
                    if (f.State != "out") Memory(f, now);
                    continue;
                }
                if (f.State == "out")
                {
                    seen.State = "out";
                    continue;
                }
                double adrenaline = Math.Max(0, SoundMath.Or(f.Adrenaline, 0));
                double hx = f.Head[0], hy = f.Head[1], hz = f.Head[2];
                if (f.State == "down" && seen.State != "down" && Random() < 0.5 * (1 - 0.85 * adrenaline)) Want(f, "hurt", 0.6, hx, hy, hz, cx, cy, cz, near);
                seen.State = f.State;
                bool broke = f.Panicked && !seen.Panicked;
                seen.Panicked = f.Panicked;
                double fear = Math.Min(1, Math.Max(0, !double.IsNaN(f.Fear) ? f.Fear : f.Panicked ? 1 : 0));
                if (broke)
                {
                    if (Random() < 0.8 * Math.Max(0.5, fear)) Want(f, "fear", fear, hx, hy, hz, cx, cy, cz, near);
                    seen.NextFear = now + SoundMath.Lerp(4, 9, Random());
                }
                else if (f.Panicked && now >= seen.NextFear)
                {
                    seen.NextFear = now + SoundMath.Lerp(4, 9, Random());
                    if (Random() < 0.6 * fear) Want(f, "fear", fear, hx, hy, hz, cx, cy, cz, near);
                }
                if ((f.Crawling || f.State == "down") && now >= seen.NextMoan)
                {
                    seen.NextMoan = now + SoundMath.Lerp(7, 14, Random());
                    if (Random() < 0.45) Want(f, "moan", 0.5, hx, hy, hz, cx, cy, cz, near);
                }
            }

            // The budget: the most deserving first; a man still crying or lately cried is silent (a death excepted); the rest dropped.
            _sounding.RemoveAll(s => !(s.Ends > now));
            int budget = battle ? BudgetBattle : BudgetFew;
            double spacing = battle ? SpacingBattle : SpacingFew;
            SoundMath.StableSort(_wanted, (a, b) => Score(b, near).CompareTo(Score(a, near)));
            foreach (Wanted cry in _wanted)
            {
                Seen seen = Memory(cry.Fighter, now);
                bool free = cry.Always || cry.Pain;
                if (!free && now < seen.QuietUntil) continue;
                if (!free && SoundingWho(cry.Fighter.Id)) continue;
                if (_sounding.Count >= budget && !free) continue;
                if (now < _lastStart + spacing && !free) continue;
                bool ambient = !cry.Pain && (cry.Kind == "moan" || cry.Kind == "fear") && !cry.Always;
                if (ambient && now < _lastAmbient + (battle ? AmbientGapBattle : AmbientGapFew)) continue;
                if (ambient) _lastAmbient = now;
                AudioVoice voice = cry.Fighter.Voice;
                double rate = cry.Held ? Cries.CryRate(voice, 0) : cry.Pitch > 0 ? Math.Max(0.78, Cries.CryRate(voice, Random() * 2 - 1) * cry.Pitch) : Cries.CryRate(voice, Random() * 2 - 1);
                Cries.KindOf(cry.Kind, out Cries.CryKind spec);
                string sex = Cries.CrySex(voice.Sex);
                double seconds = (cry.Held ? (sex == "female" ? 2.44 : 5.81) : spec.Seconds) / rate;
                double intensity = Math.Max(0, Math.Min(1, cry.Intensity));
                double delay = cry.Delayed ? SoundMath.Lerp(DelayFrom, DelayTo, Random()) : 0;
                seen.QuietUntil = now + delay + spec.Cooldown;
                _lastStart = now + delay;
                _sounding.Add(new Sounding { Who = cry.Fighter.Id, Ends = now + delay + seconds });
                Cries.CryBody(voice, out double db, out double hold);
                voiced.Add(new SoundEvent
                {
                    Type = "voice", T = now, X = cry.X, Y = cry.Y, Z = cry.Z, Kind = cry.Kind, Who = cry.Fighter.Id,
                    Cry = new CryInfo { Kind = cry.Kind, Sex = sex, Intensity = intensity, Rate = rate, Delay = delay, Db = db, Hold = hold, Held = cry.Held, Seconds = cry.Held ? seconds : double.NaN },
                });
            }
        }

        private bool SoundingWho(int who)
        {
            foreach (Sounding s in _sounding) if (s.Who == who) return true;
            return false;
        }

        private void Want(AudioFighter fighter, string kind, double intensity, double x, double y, double z, double cx, double cy, double cz, double near,
            bool always = false, bool delayed = false, bool pain = false, bool grief = false, bool far = false, bool held = false, double pitch = 0)
        {
            double distance = JsMath.Hypot(x - cx, y - cy, z - cz);
            if (distance > near && !far) return;
            _wanted.Add(new Wanted { Fighter = fighter, Kind = kind, Intensity = intensity, X = x, Y = y, Z = z, Distance = distance, Always = always, Delayed = delayed, Pain = pain, Grief = grief, Far = far, Held = held, Pitch = pitch });
        }
    }
}
