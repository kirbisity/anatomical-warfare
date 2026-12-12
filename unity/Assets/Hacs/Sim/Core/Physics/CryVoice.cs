// Slice B3-S: how long a man's scream in flight lasts, as the simulation times it (src/audio/cries.js:127 flightScreamSeconds, read by
// levelmode/awareness.js:846 fleeScream, which holds `fighter.screaming` that long), and the voice readers it stands on: cries.js:121
// voiceOfFighter, audio/sfx/voice.js:177 crySex, :180 cryPersonal, :187 cryRate and audio/synth.js:44 sfxClamp. The engine times the scream
// to the take for his sex at his own pitch (cryRate with no jitter), so the two must agree with the cry director's (the viewer's Cries.cs
// ports the same functions for the sound).
//
// The numbers, as the source holds them (FLIGHT_SCREAM cries.js:118, CRY_VOICE voice.js:171): content of the audio, ported as constants as
// Worlds.cs holds MUSTER_OPEN's; CryVoiceTests checks each reader against the JS (Tests/Golden/cry-voice.json).
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>A fighter's voice (cries.js:121 voiceOfFighter): `{ sex, height, mass, age, strength, id, machine }`.</summary>
    public sealed class CryVoiceOf
    {
        /// <summary>'male' or 'female' (crySex of his inputs').</summary>
        public readonly string Sex;

        /// <summary>m: his standing height, else his inputs' heightCm / 100, else 1.78.</summary>
        public readonly double Height;

        /// <summary>kg: his body's own mass, else his mass with his kit, else 80.</summary>
        public readonly double Mass;

        /// <summary>Years: his inputs' age, else 30.</summary>
        public readonly double Age;

        /// <summary>His inputs' exercise, else 0.5.</summary>
        public readonly double Strength;

        public readonly int Id;

        /// <summary>A machine (gear.machine: a robot), which never cries.</summary>
        public readonly bool Machine;

        public CryVoiceOf(string sex, double height, double mass, double age, double strength, int id, bool machine)
        {
            Sex = sex;
            Height = height;
            Mass = mass;
            Age = age;
            Strength = strength;
            Id = id;
            Machine = machine;
        }
    }

    public static class CryVoice
    {
        // FLIGHT_SCREAM.seconds (cries.js:118): each take's length (s), by sex.
        private const double ScreamMale = 5.81, ScreamFemale = 2.44;

        // CRY_VOICE (voice.js:171): the reference voice by sex (m, kg); the exponents on height and mass; the young's rise under youngUnder
        // a year, the old's fall past oldFrom a year to oldFloor; a man's own spread (personal) and an utterance's (utterance); the range.
        private const double RefMaleHeight = 1.78, RefMaleMass = 80, RefFemaleHeight = 1.65, RefFemaleMass = 62;
        private const double HeightPower = 0.9, MassPower = 0.12, YoungUnder = 18, Young = 0.025, OldFrom = 40, Old = 0.004, OldFloor = 0.9;
        private const double Personal = 0.05, Utterance = 0.03, RangeLow = 0.78, RangeHigh = 1.3;

        /// <summary>sfxClamp(value, low, high) (synth.js:44): `Math.max(low, Math.min(high, value))`.</summary>
        public static double SfxClamp(double value, double low, double high) => Js.Max(low, Js.Min(high, value));

        /// <summary>crySex(sex) (voice.js:177): a body's sex as its voice is: 'female' or 'male'.</summary>
        public static string CrySex(string sex) => sex == "female" ? "female" : "male";

        /// <summary>cryPersonal(id) (voice.js:180): a stable share 0..1 from an id (a man's own voice: the same each fight).</summary>
        public static double CryPersonal(int id)
        {
            // (Math.imul's 32-bit product, `>>> 0` and `^`: the same bits as unsigned arithmetic modulo 2^32.)
            uint h = unchecked((uint)(id + 1) * 2654435761u) ^ 0x9e3779b9u;
            h = unchecked((h ^ (h >> 15)) * 2246822507u);
            return (h ^ (h >> 13)) / 4294967296.0;
        }

        /// <summary>
        /// cryRate({ sex, height, mass, age, id }, jitter) (voice.js:187): the rate of a voice (its pitch), by height and mass against the
        /// reference for its sex, younger and older, his own; <paramref name="jitter"/> -1..1 the utterance's own (0: his voice itself).
        /// </summary>
        public static double CryRate(CryVoiceOf voice, double jitter = 0)
        {
            bool female = CrySex(voice.Sex) == "female";
            double refHeight = female ? RefFemaleHeight : RefMaleHeight;
            double refMass = female ? RefFemaleMass : RefMaleMass;
            double years = voice.Age;
            double youth = 1 + Young * Js.Max(0, YoungUnder - years);
            double elder = Js.Max(OldFloor, 1 - Old * Js.Max(0, years - OldFrom));
            double own = 1 + Personal * (CryPersonal(voice.Id) * 2 - 1);
            double rate = JsMath.Pow(refHeight / SfxClamp(voice.Height, 0.9, 2.4), HeightPower) * JsMath.Pow(refMass / SfxClamp(voice.Mass, 25, 220), MassPower)
                * youth * elder * own * (1 + Utterance * jitter);
            return SfxClamp(rate, RangeLow, RangeHigh);
        }

        /// <summary>voiceOfFighter(fighter) (cries.js:121): a fighter's voice, from his body and his inputs.</summary>
        public static CryVoiceOf VoiceOfFighter(Fighter fighter)
        {
            BodyModel body = fighter.Body;
            BodyInputs inputs = body?.Inputs;
            // (`inputs.heightCm ?? 178`: an absent heightCm is the port's NaN.)
            double heightCm = inputs == null || double.IsNaN(inputs.HeightCm) ? 178 : inputs.HeightCm;
            double height = body?.HeightM ?? heightCm / 100;
            double mass = body?.BodyMassKg ?? body?.MassKg ?? 80;
            return new CryVoiceOf(CrySex(inputs?.Sex), height, mass, inputs?.Age ?? 30, inputs?.Exercise ?? 0.5, fighter.Id, body?.Gear != null && body.Gear.Machine);
        }

        /// <summary>flightScreamSeconds(fighter) (cries.js:127): how long his scream in flight lasts (s): the take for his sex, at his voice's pitch.</summary>
        public static double FlightScreamSeconds(Fighter fighter)
        {
            CryVoiceOf voice = VoiceOfFighter(fighter);
            double seconds = CrySex(voice.Sex) == "female" ? ScreamFemale : ScreamMale;
            return seconds / CryRate(voice, 0);
        }
    }
}
