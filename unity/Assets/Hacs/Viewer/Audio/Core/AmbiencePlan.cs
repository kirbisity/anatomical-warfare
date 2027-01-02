using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>The ambience's levels for a moment (ambience.js ambienceTargets): each bed's dB SPL (-Infinity: silent), the birds a minute, the muffle and its low-pass.</summary>
    public sealed class AmbienceTargets
    {
        public double Wind, Rain, Roof, Surf, Crowd, Hum, Flow, Sewer, Market, Birds, Muffle, Cutoff;

        /// <summary>A bed's level by its index in <see cref="AmbiencePlan.Beds"/> (ambience.js AMBIENCE_BEDS' names).</summary>
        public double Level(int bed)
        {
            switch (bed)
            {
                case 0: return Wind;
                case 1: return Rain;
                case 2: return Roof;
                case 3: return Surf;
                case 4: return Crowd;
                case 5: return Hum;
                case 6: return Flow;
                case 7: return Sewer;
                default: return Market;
            }
        }
    }

    /// <summary>The air at the ear as the game has it, in place of the place's own beds (AmbiencePlan): fills the levels, less `down` (dB, a loud fight's); false: the place's own after all.</summary>
    public delegate bool AirRule(AmbienceTargets into, double down);

    /// <summary>
    /// The places' ambience (src/audio/ambience.js PLACE_AMBIENCE and ambienceTargets): the wind, the rain, the surf, a crowd, a market, the birds
    /// of each place, muffled by how shut in the ear is, ducked under a loud fight. Sekigahara's wood (sengoku): wind 50 dB, birds 2 a minute.
    /// </summary>
    public static class AmbiencePlan
    {
        /// <summary>AMBIENCE_BEDS, in the page's order; each is played from its recorded loop (RECORDED: every bed has one).</summary>
        public static readonly string[] Beds = { "wind", "rain", "roof", "surf", "crowd", "hum", "flow", "sewer", "market" };

        /// <summary>Each bed's recorded loop file (samples.js AMBIENCE_LOOPS).</summary>
        public static readonly string[] BedFiles = { "loop-wind", "loop-rain", "loop-roof", "loop-surf", "loop-crowd", "loop-hum", "loop-stream", "loop-sewer", "loop-market" };

        /// <summary>
        /// The synth bed each recorded loop is matched to in level (ambience.js RECORDED `match`): its RMS over the whole synth buffer (both
        /// channels), as the page makes it (seeded: sfxRandom), measured by unity/Tools~/audio/cues.mjs --beds. A loop's gain is its bed's level's
        /// gain × (this ÷ the loop's own RMS over its period).
        /// </summary>
        public static readonly double[] SynthBedRms = { 0.137998437629, 0.227756713124, 0.0988414918216, 0.111824110043, 0.0732404386626, 0.245011702373, 0.147027943462, 0.147027943462, 0.0732404386626 };

        private struct Place
        {
            public double Wind, Crowd, Hum, Birds, Surf, Market, Flow, Rain;
            public bool Indoor;
        }

        private static Place PlaceOf(string place)
        {
            Place P(double wind, double birds = 0, double crowd = 0, double surf = 0, double market = 0, double flow = 0, double hum = 0, double rain = 0, bool indoor = false) =>
                new Place { Wind = wind, Birds = birds, Crowd = crowd, Surf = surf, Market = market, Flow = flow, Hum = hum, Rain = rain, Indoor = indoor };
            switch (place)
            {
                case "ring": return P(0, crowd: 72, indoor: true);
                case "colosseum": return P(38, crowd: 84);
                case "subway": return P(0, hum: 52, indoor: true);
                case "stadium": return P(0, crowd: 86, indoor: true);
                case "meadow": return P(44, birds: 6);
                case "town": return P(40, birds: 3, market: 54);
                case "port": return P(48, surf: 58, rain: 0.6);
                case "sengoku": return P(50, birds: 2);
                case "plain": return P(50, birds: 3);
                case "field": return P(46, birds: 5);
                case "coastFort": return P(52, surf: 68, birds: 2);
                case "coastVillage": return P(50, surf: 66, birds: 3);
                case "hospitallerFort": return P(42, surf: 40, birds: 3);
                case "canaltown": return P(38, birds: 5, flow: 48, market: 50);
                case "cajamarca": return P(44, birds: 3);
                case "edoMansion": return P(30, birds: 0);
                case "mobei": return P(54, birds: 1);
                case "catalaunian": return P(46, birds: 5);
                case "carrhae": return P(48, birds: 1);
                case "sarhu": return P(52, birds: 2);
                case "agincourt": return P(52, birds: 1);
                case "cerignola": return P(42, birds: 4);
                case "pearlRiver": return P(36, birds: 5);
                case "stage": return P(36);
                case "dunnottar": return P(58, surf: 76);
                default: return P(40);
            }
        }

        private static double Outside(double level, double muffle) => level <= 0 || double.IsNaN(level) ? double.NegativeInfinity : level - 25 * muffle;

        /// <summary>ambience.js ambienceTargets for `place` with `rain` (0..1), at night or not, in `room`, the fight's excitement and `duck` (0..1: a loud fight).</summary>
        public static void Targets(string place, double rain, bool night, AudioRoom room, double excitement, double duck, AmbienceTargets into)
        {
            Place spec = PlaceOf(place);
            double enclosure = spec.Indoor ? 1 : room != null ? room.Enclosure : 0;
            bool roofed = spec.Indoor || (room != null && room.Roofed);
            double muffle = Math.Min(1, Math.Max(0, (enclosure - 0.5) / 0.5));
            double wet = Math.Max(0, Math.Min(1, Math.Max(rain, spec.Rain)));
            double down = 6 * Math.Max(0, Math.Min(1, duck));
            double surf = spec.Surf;
            into.Wind = Outside(spec.Wind + (wet > 0 ? 6 * wet : 0), muffle) - down;
            into.Rain = (wet > 0 ? Outside(roofed ? double.NegativeInfinity : 66 + 10 * JsMath.Log10(wet), muffle) : double.NegativeInfinity) - down;
            into.Roof = (wet > 0 && roofed && !spec.Indoor ? 60 + 10 * JsMath.Log10(wet) - 10 * muffle : double.NegativeInfinity) - down;
            into.Surf = Outside(surf, muffle) - down;
            into.Crowd = spec.Crowd != 0 ? spec.Crowd + 8 * excitement : double.NegativeInfinity;
            into.Hum = (spec.Hum != 0 ? spec.Hum : double.NegativeInfinity) - down;
            into.Flow = (spec.Flow != 0 ? spec.Flow : double.NegativeInfinity) - down;
            into.Sewer = double.NegativeInfinity;
            into.Market = spec.Market != 0 && !night ? Outside(spec.Market - 12 * wet, muffle) - down : double.NegativeInfinity;
            into.Birds = spec.Birds != 0 && !night && wet == 0 ? spec.Birds * (1 - muffle) : 0;
            into.Muffle = muffle;
            into.Cutoff = 20000 * JsMath.Pow(500.0 / 20000, muffle);
        }
    }
}
