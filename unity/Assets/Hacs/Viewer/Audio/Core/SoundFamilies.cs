using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>An event type's family (families.js SOUND_FAMILIES): its bus, its boost (dB over its level) and whether it is heard only from its recordings.</summary>
    public sealed class SoundFamily
    {
        public readonly string Type, Bus;
        public readonly double Boost;
        public readonly bool SampledOnly;

        private SoundFamily(string type, string bus, double boost, bool sampledOnly)
        {
            Type = type;
            Bus = bus;
            Boost = boost;
            SampledOnly = sampledOnly;
        }

        public static readonly SoundFamily Hit = new SoundFamily("hit", "effects", 6, false), Wound = new SoundFamily("wound", "effects", 4, false),
            Clash = new SoundFamily("clash", "effects", 6, false), Swing = new SoundFamily("swing", "effects", 0, false), Step = new SoundFamily("step", "effects", 0, false),
            Fall = new SoundFamily("fall", "effects", 0, false), Land = new SoundFamily("land", "effects", 0, false), Clatter = new SoundFamily("clatter", "effects", 0, false),
            Voice = new SoundFamily("voice", "voices", 0, true), ArrowHit = new SoundFamily("arrowhit", "effects", 4, false), Mortal = new SoundFamily("mortal", "effects", 0, true);

        /// <summary>The family of a type, or null for a type this port does not hear (families.js has more: a horse, a shot, a near miss, a mechanism, thunder, a robot's spark, a bow drawn).</summary>
        public static SoundFamily Of(string type)
        {
            switch (type)
            {
                case "hit": return Hit;
                case "wound": return Wound;
                case "clash": return Clash;
                case "swing": return Swing;
                case "step": return Step;
                case "fall": return Fall;
                case "land": return Land;
                case "clatter": return Clatter;
                case "voice": return Voice;
                case "arrowhit": return ArrowHit;
                case "mortal": return Mortal;
                default: return null;
            }
        }
    }

    /// <summary>A family's parameters for one event (sfx/*.js `...Params`): the union of the fields the decisions read.</summary>
    public sealed class SoundParams
    {
        public double Level;
        // hit, arrowhit (impact.js impactParams)
        public string Covering, Striker;
        public double Energy;
        // clash (clash.js clashParams): `modes` only as far as samplePlan reads it (empty, or its first mode's base under 500 Hz)
        public double Speed, Scrape;
        public bool NoModes, FirstModeLow;
        public bool HasWood, WoodShaft, WoodBoth;
        public double WoodBase, WoodDecay;
        // wound (wound.js woundParams)
        public string Kind;
        public double Severity;
        // swing (swing.js swingParams)
        public double Seconds;
        // step (step.js stepParams), and fall's ground layer
        public string Surface, Armour;
        public double GroundLevel, ArmourLevel, GroundGain = double.NaN, ArmourGain = double.NaN, Thud, Splash, Pace;
        // fall, land (fall.js fallParams), clatter (clatterParams)
        public double Mass, Base;
        public SoundParams Layer;

        public SoundParams Copy() => (SoundParams)MemberwiseClone();
    }

    /// <summary>One of a tick's sounds as a candidate for a voice (families.js soundCandidates).</summary>
    public sealed class SoundCandidate
    {
        public SoundEvent Event;
        public SoundFamily Family;
        public SoundParams Params;
        public double Distance, Reach, Azimuth, Elevation, AtEar;
        public bool MapWide, Played;
        /// <summary>A step heard by a rule of its own (<see cref="StepRule"/>), and its ground's name there.</summary>
        public bool Ruled;
        public string Ground;
        public int Merged;
    }

    /// <summary>
    /// How a man's step is heard where the game itself says how far it carries (the story: pace, harness, ground, rain, walls): `reach` (m; 0: not heard), the
    /// surface it sounds as (null: what is under his foot), and its ground's name, to count by.
    /// </summary>
    public delegate double StepRule(int who, out string surface, out string ground);

    /// <summary>The families' parameters (src/audio/sfx: impact, clash, wound, swing, step, fall, voice) and families.js's gathering of a tick's events.</summary>
    public static class SoundFamilies
    {
        // ---- step.js

        private struct Surface
        {
            public double Efficiency, Seconds, Tap, Thud, Knock;
            public bool Squelch, Splash, Grain;
            public Surface(double efficiency, double seconds, double tap, double thud, double knock = 0, bool grain = false, bool squelch = false, bool splash = false)
            {
                Efficiency = efficiency; Seconds = seconds; Tap = tap; Thud = thud; Knock = knock; Grain = grain; Squelch = squelch; Splash = splash;
            }
        }

        private static bool SurfaceOf(string name, out Surface spec)
        {
            switch (name)
            {
                case "stone": spec = new Surface(4e-6, 0.06, 3200, 180); return true;
                case "tile": spec = new Surface(5e-6, 0.05, 4200, 220); return true;
                case "wood": spec = new Surface(1.2e-5, 0.1, 1800, 160, 230); return true;
                case "earth": spec = new Surface(1.2e-6, 0.08, 0, 110); return true;
                case "grass": spec = new Surface(1e-6, 0.12, 0, 100, 0, grain: true); return true;
                case "sand": spec = new Surface(1e-6, 0.14, 0, 90, 0, grain: true); return true;
                case "snow": spec = new Surface(1.2e-6, 0.16, 0, 120, 0, grain: true); return true;
                case "mud": spec = new Surface(2.5e-6, 0.22, 0, 90, 0, squelch: true); return true;
                case "water": spec = new Surface(8e-6, 0.2, 0, 80, 0, splash: true); return true;
                default: spec = default; return false;
            }
        }

        /// <summary>A step's surface's synth parts (playStep): its tap, its knock, its grain (the C# render keeps only the thud; the stops are the page's).</summary>
        public static void SurfaceParts(string surface, out double tap, out double knock, out bool grain, out bool squelch, out bool splash)
        {
            SurfaceOf(surface, out Surface spec);
            tap = spec.Tap; knock = spec.Knock; grain = spec.Grain; squelch = spec.Squelch; splash = spec.Splash;
        }

        private const double LegShare = 0.15;
        private static double FootSpeed(double pace) => 0.35 + 0.25 * Math.Max(0, pace);

        private static double ArmourMoveDb(string armour)
        {
            switch (armour)
            {
                case "plate": case "mail": case "lamellar": return 0;
                case "leather": return -8;
                default: return double.NaN;
            }
        }

        /// <summary>step.js armourMoveLevel: the armour's own shake when the man moves (dB at 1 m), -Infinity for none.</summary>
        public static double ArmourMoveLevel(string armour, double energy, double mass, double kit)
        {
            double db = ArmourMoveDb(armour);
            if (double.IsNaN(db)) return double.NegativeInfinity;
            SurfaceOf("stone", out Surface spec);
            double kitDb = SoundMath.Clamp(3 * JsMath.Log2(Math.Max(0.5, SoundMath.Or(kit, 20)) / 20), -6, 3);
            return SoundMath.LevelFromEnergy(energy, spec.Efficiency, spec.Seconds * (1 + (mass - 80) / 400)) + db + kitDb;
        }

        public static SoundParams StepParams(SoundEvent e) => StepParams(e.Surface, e.Mass, e.Speed, e.Depth, e.Armour, e.Kit);

        public static SoundParams StepParams(string surfaceName, double eventMass, double speed, double eventDepth, string armourName, double kit)
        {
            string surface = SurfaceOf(surfaceName, out Surface spec) ? surfaceName : "earth";
            if (surface == "earth") SurfaceOf("earth", out spec);
            double mass = Math.Max(20, SoundMath.Or(eventMass, 80));
            double pace = Math.Max(0, SoundMath.Or(speed, 1.4));
            double v = FootSpeed(pace);
            double energy = 0.5 * LegShare * mass * v * v;
            double depth = SoundMath.Clamp(SoundMath.Or(eventDepth, 0), 0, 1.2);
            double splash = surface == "water" ? SoundMath.Clamp(depth * 2 * (0.4 + pace / 4), 0.05, 1.5) : spec.Squelch && depth > 0 ? SoundMath.Clamp(depth * 2 * (0.4 + pace / 4), 0.05, 1.5) : 0;
            double seconds = spec.Seconds * (1 + (mass - 80) / 400) * (surface == "water" ? 0.7 + splash : 1);
            double groundLevel = SoundMath.LevelFromEnergy(energy * (1 + splash * 3), spec.Efficiency, seconds);
            string armour = armourName ?? "none";
            double armourLevel = ArmourMoveLevel(armour, energy, mass, kit);
            double thud = spec.Thud * JsMath.Pow(80 / mass, 0.5);
            var p = new SoundParams { Surface = surface, GroundLevel = groundLevel, ArmourLevel = armourLevel, Thud = thud, Seconds = seconds, Splash = splash, Armour = armour, Energy = energy, Pace = pace };
            // levelOfParts
            if (double.IsNegativeInfinity(armourLevel))
            {
                p.Level = groundLevel;
                p.GroundGain = 1;
                p.ArmourGain = 0;
            }
            else
            {
                double level = 10 * JsMath.Log10(JsMath.Pow(10, groundLevel / 10) + JsMath.Pow(10, armourLevel / 10));
                p.Level = level;
                p.GroundGain = JsMath.Pow(10, ((groundLevel - level) * SoundMath.Squeeze) / 20);
                p.ArmourGain = JsMath.Pow(10, ((armourLevel - level) * SoundMath.Squeeze) / 20);
            }
            return p;
        }

        // ---- impact.js

        private static bool CoveringOf(string name, out double efficiency, out double seconds, out double hardness)
        {
            switch (name)
            {
                case "flesh": efficiency = 1.2e-5; seconds = 0.09; hardness = 0.12; return true;
                case "padded": efficiency = 4e-6; seconds = 0.08; hardness = 0.05; return true;
                case "leather": efficiency = 2.5e-5; seconds = 0.07; hardness = 0.3; return true;
                case "mail": efficiency = 1.5e-4; seconds = 0.3; hardness = 0.6; return true;
                case "lamellar": efficiency = 1.2e-4; seconds = 0.18; hardness = 0.55; return true;
                case "scale": efficiency = 1e-4; seconds = 0.16; hardness = 0.5; return true;
                case "plate": efficiency = 1e-3; seconds = 0.7; hardness = 0.95; return true;
                case "wood": efficiency = 3e-4; seconds = 0.12; hardness = 0.45; return true;
                case "shieldmetal": efficiency = 8e-4; seconds = 0.5; hardness = 0.9; return true;
                default: efficiency = seconds = hardness = 0; return false;
            }
        }

        public static SoundParams ImpactParams(string coveringName, double eventEnergy, string striker)
        {
            string covering = CoveringOf(coveringName, out double efficiency, out double seconds, out _) ? coveringName : "flesh";
            if (covering == "flesh") CoveringOf("flesh", out efficiency, out seconds, out _);
            double energy = Math.Max(0.05, SoundMath.Or(eventEnergy, 20));
            return new SoundParams { Covering = covering, Level = SoundMath.LevelFromEnergy(energy, efficiency, seconds), Energy = energy, Striker = striker ?? "fist" };
        }

        // ---- clash.js

        private struct ClashKind
        {
            public string Name;
            public double Efficiency, Seconds, Hardness, Base, Decay;
            public bool Metal => Name == "blade" || Name == "blunt" || Name == "shieldmetal";
        }

        private static ClashKind ClashKindOf(string name)
        {
            switch (name)
            {
                case "blunt": return new ClashKind { Name = "blunt", Efficiency = 3e-3, Seconds = 0.5, Hardness = 0.9, Base = 380, Decay = 0.55 };
                case "haft": return new ClashKind { Name = "haft", Efficiency = 4e-4, Seconds = 0.12, Hardness = 0.45, Base = 420, Decay = 0.1 };
                case "shield": return new ClashKind { Name = "shield", Efficiency = 5e-4, Seconds = 0.14, Hardness = 0.45, Base = 300, Decay = 0.12 };
                case "shieldmetal": return new ClashKind { Name = "shieldmetal", Efficiency = 2e-3, Seconds = 0.5, Hardness = 0.9, Base = 760, Decay = 0.5 };
                default: return new ClashKind { Name = "blade", Efficiency = 6e-3, Seconds = 0.9, Hardness = 1, Base = 640, Decay = 1.1 };
            }
        }

        /// <summary>
        /// clash.js clashParams. Its modes ring at each metal's base frequency, jittered ±3% by the synth's own dice (render only): what samplePlan
        /// reads of them (`!modes.length || modes[0].f < 500`) is decided by the base alone, as no base lies within 3% of 500 Hz.
        /// </summary>
        public static SoundParams ClashParams(SoundEvent e)
        {
            ClashKind a = ClashKindOf(e.A), b = ClashKindOf(e.B);
            double speed = Math.Max(0.3, SoundMath.Or(e.Speed, 6));
            double energy = 0.5 * 1.2 * speed * speed;
            ClashKind ring = a.Efficiency >= b.Efficiency ? a : b;
            var p = new SoundParams { Level = SoundMath.LevelFromEnergy(energy, ring.Efficiency, ring.Seconds), Energy = energy, Speed = speed };
            p.NoModes = !a.Metal && !b.Metal;
            p.FirstModeLow = !p.NoModes && (a.Metal ? a.Base : b.Base) < 500;
            if (!a.Metal || !b.Metal)
            {
                ClashKind wood = a.Metal ? b : a;
                p.HasWood = true;
                p.WoodBase = wood.Base;
                p.WoodDecay = wood.Decay;
                p.WoodShaft = e.A == "haft" || e.B == "haft";
                p.WoodBoth = !a.Metal && !b.Metal;
            }
            p.Scrape = e.Slide ? SoundMath.Clamp(0.12 + speed * 0.03, 0.12, 0.5) : 0;
            return p;
        }

        // ---- wound.js, swing.js, fall.js

        public static SoundParams WoundParams(SoundEvent e)
        {
            string kind = e.Kind;
            double level, seconds;
            switch (kind)
            {
                case "stab": level = 76; seconds = 0.3; break;
                case "bone": level = 92; seconds = 0.25; break;
                case "crush": level = 86; seconds = 0.4; break;
                case "cut": level = 80; seconds = 0.45; break;
                default: kind = "cut"; level = 80; seconds = 0.45; break;
            }
            double severity = SoundMath.Clamp(SoundMath.Or(e.Severity, 0.5), 0, 1);
            return new SoundParams { Kind = kind, Severity = severity, Level = level + 10 * JsMath.Log10(0.1 + 0.9 * severity), Seconds = seconds * (0.4 + 0.6 * severity) };
        }

        public static SoundParams SwingParams(SoundEvent e)
        {
            double speed = Math.Max(1, SoundMath.Or(e.Speed, 12));
            double length = SoundMath.Clamp(SoundMath.Or(e.Length, 0.9), 0.2, 3);
            double level = 68 + 60 * JsMath.Log10(speed / 20) + 10 * JsMath.Log10(length / 1);
            double seconds = SoundMath.Clamp(((length + 0.7) * 1.6) / speed, 0.08, 0.6);
            return new SoundParams { Level = level, Seconds = seconds, Speed = speed };
        }

        public static SoundParams FallParams(SoundEvent e, string kind)
        {
            double mass = Math.Max(20, SoundMath.Or(e.Mass, 80));
            double speed = Math.Max(0.3, SoundMath.Or(e.Speed, 3));
            string surface = SurfaceOf(e.Surface, out Surface spec) ? e.Surface : "earth";
            if (surface == "earth") SurfaceOf("earth", out spec);
            double energy = 0.5 * mass * speed * speed;
            double efficiency = spec.Efficiency * (kind == "land" ? 0.25 : 0.4);
            double seconds = 0.2 + 0.001 * mass;
            double depth = !double.IsNaN(e.Depth) ? e.Depth : surface == "water" ? 0.4 : 0;
            return new SoundParams
            {
                Level = SoundMath.LevelFromEnergy(energy, efficiency, seconds), Thud = SoundMath.Clamp(95 * JsMath.Pow(80 / mass, 0.5), 40, 160), Seconds = seconds, Surface = surface,
                Armour = e.Armour ?? "none", Layer = StepParams(surface, mass, speed * 1.5, depth, "none", double.NaN), Energy = energy, Speed = speed, Kind = kind,
            };
        }

        public static SoundParams ClatterParams(SoundEvent e)
        {
            double mass = SoundMath.Clamp(SoundMath.Or(e.Mass, 1.2), 0.2, 6);
            double speed = Math.Max(0.5, SoundMath.Or(e.Speed, 3));
            double energy = 0.5 * mass * speed * speed;
            return new SoundParams { Level = SoundMath.LevelFromEnergy(energy, 2e-3, 0.4), Energy = energy, Mass = mass, Speed = speed, Base = SoundMath.Clamp(900 * JsMath.Pow(1.2 / mass, 0.3), 400, 1600) };
        }

        /// <summary>families.js voiceFamilyParams: at its cry's level (sfx/voice.js cryLevel), or silent (-Infinity: an effort, no recording).</summary>
        public static SoundParams VoiceParams(SoundEvent e) => new SoundParams { Level = e.Cry != null ? Cries.CryLevel(e.Cry) : double.NegativeInfinity };

        public static SoundParams ParamsOf(SoundEvent e)
        {
            switch (e.Type)
            {
                case "hit": return ImpactParams(e.Covering, e.Energy, e.Striker);
                case "arrowhit": return ImpactParams(e.Covering, 0.5 * 0.07 * JsMath.Pow(SoundMath.Or(e.Speed, 50), 2), "arrow");
                case "wound": return WoundParams(e);
                case "clash": return ClashParams(e);
                case "swing": return SwingParams(e);
                case "step": return StepParams(e);
                case "fall": return FallParams(e, "fall");
                case "land": return FallParams(e, "land");
                case "clatter": return ClatterParams(e);
                case "voice": return VoiceParams(e);
                case "mortal": return new SoundParams { Level = 86 };
                default: return null;
            }
        }

        /// <summary>
        /// families.js soundCandidates: a tick's events (the voices already the cry director's) as candidates, those the circle and the 10-20 m rule
        /// keep, limited per kind (into <paramref name="kept"/>, in ear.js limitPerTick's order).
        /// </summary>
        public static void Candidates(List<SoundEvent> events, AudioListenerState listener, List<SoundCandidate> scratch, List<SoundCandidate> kept, StepRule steps = null)
        {
            scratch.Clear();
            List<SoundEvent> merged = MergeVoices(events);
            foreach (SoundEvent e in merged)
            {
                SoundFamily family = SoundFamily.Of(e.Type);
                if (family == null) continue;
                bool mapWide = Ear.IsMapWide(e);
                double x = SoundMath.Or(e.X, listener.CircleX), y = SoundMath.Or(e.Y, listener.CircleY), z = SoundMath.Or(e.Z, listener.CircleZ);
                Ear.Direction(listener, x, y, z, out double seen, out double azimuth, out double elevation);
                double distance = Math.Max(seen, 0);
                double reach = Math.Max(Ear.CircleDistance(listener, x, y, z), 0);
                if (steps != null && e.Type == "step")
                {
                    // (its level at the ear by how far it carries, its take by the ground; near or far, none thinned out: the rule has said that it is heard)
                    double carries = steps(e.Who, out string surface, out string ground);
                    if (surface != null) e.Surface = surface;
                    SoundParams step = carries > 0 ? ParamsOf(e) : null;
                    scratch.Add(new SoundCandidate { Event = e, Family = family, Params = step, Distance = distance, Reach = reach, Azimuth = azimuth, Elevation = elevation, AtEar = step != null ? Ear.StepAtEar(carries, distance) : double.NegativeInfinity, Ruled = true, Ground = ground });
                    continue;
                }
                SoundParams p = ParamsOf(e);
                if (p == null || double.IsNegativeInfinity(p.Level)) continue;
                double level = p.Level + family.Boost;
                if (!Ear.ThinningKeeps(Ear.LevelAtEar(level, reach, mapWide), reach, mapWide)) continue;
                double atEar = Ear.LevelHeard(listener, level, distance, reach, mapWide);
                scratch.Add(new SoundCandidate { Event = e, Family = family, Params = p, Distance = distance, Reach = reach, Azimuth = azimuth, Elevation = elevation, AtEar = atEar, MapWide = mapWide });
            }
            Ear.LimitPerTick(scratch, kept);
        }

        /// <summary>families.js mergeVoices: two voices of one man at one instant are one sound, the stronger.</summary>
        public static List<SoundEvent> MergeVoices(List<SoundEvent> events)
        {
            Dictionary<string, SoundEvent> strongest = null;
            foreach (SoundEvent e in events)
            {
                if (e.Type != "voice" || e.Who < 0) continue;
                strongest ??= new Dictionary<string, SoundEvent>();
                string key = e.Who + ":" + Key(e.T);
                if (!strongest.TryGetValue(key, out SoundEvent kept) || SoundMath.Or(e.Strength, 0) > SoundMath.Or(kept.Strength, 0)) strongest[key] = e;
            }
            if (strongest == null) return events;
            var outList = new List<SoundEvent>(events.Count);
            foreach (SoundEvent e in events) if (e.Type != "voice" || e.Who < 0 || strongest[e.Who + ":" + Key(e.T)] == e) outList.Add(e);
            return outList;
        }

        private static string Key(double t) => double.IsNaN(t) ? "undefined" : t.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }
}
