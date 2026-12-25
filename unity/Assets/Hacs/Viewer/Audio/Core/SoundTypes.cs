using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// One sound the simulation logged (src/audio/log.js: a step, a swing, a blow on armour, a voice...), in the JS's axes and fields, as the
    /// sidecar sends it (sound packet 0x8d). A number the event does not carry is NaN, a string null, a flag false: what JS reads as undefined.
    /// The cry director (<see cref="CryDirector"/>) makes voice events of its own, each with its <see cref="Cry"/>.
    /// </summary>
    public sealed class SoundEvent
    {
        public const int NoOne = int.MinValue;

        public string Type;
        public double T = double.NaN, X = double.NaN, Y = double.NaN, Z = double.NaN;
        public int Who = NoOne;
        public double Speed = double.NaN, Mass = double.NaN, Kit = double.NaN, Depth = double.NaN, Energy = double.NaN, Strength = double.NaN;
        public double Size = double.NaN, Severity = double.NaN, Length = double.NaN, Reach = double.NaN;
        public string Surface, Armour, Shoe, Striker, Covering, Part, Kind, Sex, Head, A, B;
        public bool Heels, Braced, Slide, Deflect, ByPlayer, Big, Chained;
        public CryInfo Cry;

        /// <summary>The event of a typed frame: what <see cref="FromJson"/> takes from the JSON of the same one (none: an event that says nothing).</summary>
        public static SoundEvent FromCue(Hacs.Game.Frames.CueEvent e)
        {
            var into = new SoundEvent();
            if (e == null) return into;
            for (int i = 0; i < e.Keys.Count; i++)
                switch (e.Keys[i])
                {
                    case "type": into.Type = e.TextAt(i); break;
                    case "t": into.T = e.NumberAt(i); break;
                    case "x": into.X = e.NumberAt(i); break;
                    case "y": into.Y = e.NumberAt(i); break;
                    case "z": into.Z = e.NumberAt(i); break;
                    case "who": { double who = e.NumberAt(i); into.Who = double.IsNaN(who) ? NoOne : (int)who; break; }
                    case "speed": into.Speed = e.NumberAt(i); break;
                    case "mass": into.Mass = e.NumberAt(i); break;
                    case "kit": into.Kit = e.NumberAt(i); break;
                    case "depth": into.Depth = e.NumberAt(i); break;
                    case "energy": into.Energy = e.NumberAt(i); break;
                    case "strength": into.Strength = e.NumberAt(i); break;
                    case "size": into.Size = e.NumberAt(i); break;
                    case "severity": into.Severity = e.NumberAt(i); break;
                    case "length": into.Length = e.NumberAt(i); break;
                    case "reach": into.Reach = e.NumberAt(i); break;
                    case "surface": into.Surface = e.TextAt(i); break;
                    case "armour": into.Armour = e.TextAt(i); break;
                    case "shoe": into.Shoe = e.TextAt(i); break;
                    case "striker": into.Striker = e.TextAt(i); break;
                    case "covering": into.Covering = e.TextAt(i); break;
                    case "part": into.Part = e.TextAt(i); break;
                    case "kind": into.Kind = e.TextAt(i); break;
                    case "sex": into.Sex = e.TextAt(i); break;
                    case "head": into.Head = e.TextAt(i); break;
                    case "a": into.A = e.TextAt(i); break;
                    case "b": into.B = e.TextAt(i); break;
                    case "heels": into.Heels = e.TruthyAt(i); break;
                    case "braced": into.Braced = e.TruthyAt(i); break;
                    case "slide": into.Slide = e.TruthyAt(i); break;
                    case "deflect": into.Deflect = e.TruthyAt(i); break;
                    case "byPlayer": into.ByPlayer = e.TruthyAt(i); break;
                    case "big": into.Big = e.TruthyAt(i); break;
                    case "chained": into.Chained = e.TruthyAt(i); break;
                }
            return into;
        }

        public static SoundEvent FromJson(AudioJson e)
        {
            return new SoundEvent
            {
                Type = e.Str("type"), T = e.Num("t"), X = e.Num("x"), Y = e.Num("y"), Z = e.Num("z"), Who = e.Int("who", NoOne),
                Speed = e.Num("speed"), Mass = e.Num("mass"), Kit = e.Num("kit"), Depth = e.Num("depth"), Energy = e.Num("energy"), Strength = e.Num("strength"),
                Size = e.Num("size"), Severity = e.Num("severity"), Length = e.Num("length"), Reach = e.Num("reach"),
                Surface = e.Str("surface"), Armour = e.Str("armour"), Shoe = e.Str("shoe"), Striker = e.Str("striker"), Covering = e.Str("covering"),
                Part = e.Str("part"), Kind = e.Str("kind"), Sex = e.Str("sex"), Head = e.Str("head"), A = e.Str("a"), B = e.Str("b"),
                Heels = e.Truthy("heels"), Braced = e.Truthy("braced"), Slide = e.Truthy("slide"), Deflect = e.Truthy("deflect"), ByPlayer = e.Truthy("byPlayer"),
                Big = e.Truthy("big"), Chained = e.Truthy("chained"),
            };
        }
    }

    /// <summary>A cry let through by the director (cries.js: its kind, his sex, how hard, his pitch, its delay after the blow, his body's dB and hold).</summary>
    public sealed class CryInfo
    {
        public string Kind, Sex;
        public double Intensity, Rate, Delay, Db, Hold = 1, Seconds = double.NaN;
        public bool Held;
    }

    /// <summary>A man's voice and build (feed.mjs audioVoice: what cries.js voiceOfFighter and engine.js read of his body), sent once a bout.</summary>
    public sealed class AudioVoice
    {
        public int Id;
        public string Sex;
        public double HeightM = double.NaN, HeightCm = double.NaN, BodyMassKg = double.NaN, MassKg = double.NaN, Age = double.NaN, Exercise = double.NaN;
        public bool Machine;

        public static AudioVoice FromJson(AudioJson v) => new AudioVoice
        {
            Id = v.Int("id", 0), Sex = v.Str("sex"), HeightM = v.Num("heightM"), HeightCm = v.Num("heightCm"), BodyMassKg = v.Num("bodyMassKg"), MassKg = v.Num("massKg"),
            Age = v.Num("age"), Exercise = v.Num("exercise"), Machine = v.Truthy("machine"),
        };

        /// <summary>cries.js voiceOfFighter's height (m): his body's, else his inputs' cm.</summary>
        public double VoiceHeight => !double.IsNaN(HeightM) ? HeightM : Or(HeightCm, 178) / 100;
        /// <summary>cries.js voiceOfFighter's mass (kg): his body's mass without the kit, else with it, else 80.</summary>
        public double VoiceMass => !double.IsNaN(BodyMassKg) ? BodyMassKg : Or(MassKg, 80);
        /// <summary>engine.js fighterHeight (m): his inputs' cm only.</summary>
        public double InputHeight => Or(HeightCm, 178) / 100;

        private static double Or(double value, double absent) => double.IsNaN(value) ? absent : value;
    }

    /// <summary>A man as the sound reads him each tick (feed.mjs audioFighter): his state, his fear and adrenaline, his exertion, his head and pelvis.</summary>
    public sealed class AudioFighter
    {
        public int Id;
        public string State;
        public bool Dormant, Crawling, Panicked;
        public double Fear = double.NaN, Adrenaline = double.NaN, Exertion;
        public readonly double[] Head = new double[3], Pelvis = new double[3];
        public AudioVoice Voice;

        public bool Machine => Voice != null && Voice.Machine;

        /// <summary>The man as he is now, to keep.</summary>
        public AudioFighter Copy()
        {
            var kept = new AudioFighter { Id = Id, State = State, Dormant = Dormant, Crawling = Crawling, Panicked = Panicked, Fear = Fear, Adrenaline = Adrenaline, Exertion = Exertion, Voice = Voice };
            for (int k = 0; k < 3; k++) { kept.Head[k] = Head[k]; kept.Pelvis[k] = Pelvis[k]; }
            return kept;
        }

        /// <summary>(slice P-SOUND) Man `i` of a typed frame: what <see cref="Read(AudioJson)"/> takes from the JSON of the same man.</summary>
        public void Read(Hacs.Game.Frames.SoundFrame f, int i)
        {
            Id = f.Id[i];
            State = f.State[i];
            Dormant = (f.Flags[i] & Hacs.Game.Frames.SoundFrame.DormantBit) != 0;
            Crawling = (f.Flags[i] & Hacs.Game.Frames.SoundFrame.CrawlingBit) != 0;
            Panicked = (f.Flags[i] & Hacs.Game.Frames.SoundFrame.PanickedBit) != 0;
            Fear = f.Fear[i];
            Adrenaline = f.Adrenaline[i];
            Exertion = f.Exertion[i];
            for (int k = 0; k < 3; k++)
            {
                Head[k] = f.Head[i * 3 + k];
                Pelvis[k] = f.Pelvis[i * 3 + k];
            }
        }

        public void Read(AudioJson f)
        {
            Id = f.Int("id", 0);
            State = f.Str("state");
            Dormant = f.Truthy("dormant");
            Crawling = f.Truthy("crawling");
            Panicked = f.Truthy("panicked");
            Fear = f.Num("fear");
            Adrenaline = f.Num("adrenaline");
            Exertion = f.Num("exertion", 0);
            AudioJson head = f["head"], pelvis = f["pelvis"];
            for (int k = 0; k < 3; k++)
            {
                // (a man with no points has none: feed.mjs sends null; NaN, as JS reads undefined[k] past its guard)
                Head[k] = head?.Items != null && k < head.Items.Count ? head.Items[k].Number : double.NaN;
                Pelvis[k] = pelvis?.Items != null && k < pelvis.Items.Count ? pelvis.Items[k].Number : double.NaN;
            }
        }
    }

    /// <summary>
    /// The ear (ear.js createListener): where distance is measured from, how the camera faces (unit vectors in the world, JS axes), the circle's
    /// centre (what the simulation keeps sounds round: the man played's head, or the focus watched) and the watching makeup.
    /// </summary>
    public sealed class AudioListenerState
    {
        public double X, Y = 1.6, Z;
        public readonly double[] Right = { 1, 0, 0 }, Up = { 0, 1, 0 }, Forward = { 0, 0, -1 };
        public double CircleX, CircleY = 1.6, CircleZ;
        public double Makeup = 1;
    }

    /// <summary>synth.js's level and gain, and the small helpers the families share.</summary>
    /// <summary>A sound the game asks for by itself, outside the fight's log (a story's bell, a door): a recorded set or one take by its name, where (JS axes), and how loud a metre off.</summary>
    public struct OwnSound
    {
        public string Set, Take;
        public double X, Y, Z, Level, After, Rate, Lowpass;
        public bool MapWide;
    }

    /// <summary>The air at the ear as the game has it, in place of the place's own beds (AmbiencePlan): fills the levels, less `down` (dB, a loud fight's); false: the place's own after all.</summary>
    public delegate bool AirRule(AmbienceTargets into, double down);

    public static class SoundMath
    {
        public const double ReferenceSpl = 100, Squeeze = 0.7, Ceiling = 1;

        public static double Clamp(double value, double low, double high) => System.Math.Max(low, System.Math.Min(high, value));
        public static double Lerp(double a, double b, double share) => a + (b - a) * share;
        public static double Or(double value, double absent) => double.IsNaN(value) ? absent : value;

        /// <summary>synth.js levelFromEnergy: dB SPL at 1 m of `energy` J of which `efficiency` is sound, over `seconds`.</summary>
        public static double LevelFromEnergy(double energy, double efficiency, double seconds)
        {
            double power = (System.Math.Max(1e-9, energy) * efficiency) / System.Math.Max(0.005, seconds);
            return 10 * JsMath.Log10(power / (4 * System.Math.PI) / 1e-12);
        }

        /// <summary>synth.js gainOfLevel: a level (dB SPL) as a gain, squeezed, never over 1.</summary>
        public static double GainOfLevel(double spl) => System.Math.Min(Ceiling, JsMath.Pow(10, ((spl - ReferenceSpl) * Squeeze) / 20));

        /// <summary>A stable sort (Array.prototype.sort is stable; List.Sort is not): insertion, for the few items a tick has.</summary>
        public static void StableSort<T>(List<T> list, System.Comparison<T> compare)
        {
            for (int i = 1; i < list.Count; i++)
            {
                T item = list[i];
                int j = i - 1;
                while (j >= 0 && compare(list[j], item) > 0)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = item;
            }
        }
    }
}
