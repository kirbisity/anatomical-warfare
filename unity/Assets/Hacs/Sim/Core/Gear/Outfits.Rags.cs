// src/outfits.js:4587-4663 (slice C6b.2): where a torn shirt is gone (the `rags` kit). RAGS itself is C6a's table (t.Outfits.Rags). See Outfits.cs.
using System;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static partial class Outfits
    {
        /// <summary>ragHash(seed, salt, index = 0) (outfits.js:4588): a seeded share 0..1 of a number.</summary>
        private static double RagHash(double seed, double salt, double index = 0)
        {
            double x = JsMath.Sin(seed * 12.9898 + salt * 78.233 + index * 37.719) * 43758.5453;
            return x - Math.Floor(x);
        }

        /// <summary>ragWave(x, seed, salt, from = 2, to = 7) (outfits.js:4593): a ragged wave round a circle, about −1..1.</summary>
        private static double RagWave(double x, double seed, double salt, double from = 2, double to = 7)
        {
            double sum = 0;
            double norm = 0;
            for (double k = from; k <= to; k += 1)
            {
                sum += JsMath.Sin(k * x + RagHash(seed, salt, k) * Math.PI * 2) / k;
                norm += 1 / k;
            }
            return sum / norm * 1.6;
        }

        /// <summary>
        /// ragTear(outfit) (outfits.js:4604): a man's tear, completed: `{...RAGS.plain, ...outfit?.tear}` (a fresh object of RAGS.plain's kind;
        /// `outfit.tear` is body.js's BodyOutfitTear, the same JS kind under gen-body's name: C6b.2 report).
        /// </summary>
        public static RagsPlain RagTear(Tables t, OutfitChoice outfit)
        {
            BodyOutfitTear tear = outfit?.Tear;
            var changes = new (string Key, object Value)[tear == null ? 0 : tear.Keys.Count];
            for (int i = 0; i < changes.Length; i++) changes[i] = (tear.Keys[i], tear.IsUndefined(tear.Keys[i]) ? JsValue.Undefined : tear.Get(tear.Keys[i]));
            return RagsPlain.JsWith(t.Outfits.Rags.Plain, changes);
        }

        /// <summary>ragTorn(tear, u, angle) (outfits.js:4607): whether the shirt is torn away at (u, angle) on the trunk.</summary>
        public static bool RagTorn(Tables t, RagsPlain tear, double u, double angle)
        {
            RagsTable rags = t.Outfits.Rags;
            double seed = tear.Seed, amount = tear.Amount;
            double a = JsMath.Atan2(JsMath.Sin(angle), JsMath.Cos(angle));
            if (u < rags.Hem + rags.HemJag * RagWave(angle * 3, seed, 1, 2, 9)) return true;
            // The front: open from the hem up over the belly and the cage, its top rounded.
            RagsFront f = rags.Front;
            double middle = f.Wander * RagWave(u * 5, seed, 2, 1, 4);
            double half = amount * (f.Width + f.Widen * Js.Max(0, f.Top - u)) + f.Jag * RagWave(u * 16, seed, 3, 2, 8);
            double off = Math.Abs(a - middle);
            if (off < half && u < f.Top - f.TopFall * JsMath.Pow(off / Js.Max(0.1, half), 2) + 0.03 * RagWave(a * 4, seed, 4)) return true;
            // Under the arms.
            RagsSide s = rags.Side;
            for (int i = 0; i < 2; i++)
            {
                double sign = i == 0 ? 1 : -1;
                double across = (a * sign - s.At) / (s.Half * (0.6 + 0.4 * amount));
                double up = (u - (s.Span[0] + s.Span[1]) / 2) / ((s.Span[1] - s.Span[0]) / 2);
                if (across * across + up * up < 1 + s.Jag * RagWave(JsMath.Atan2(up, across), seed, sign > 0 ? 5 : 6, 2, 7)) return true;
            }
            // Worn through at the back: the more torn the man's shirt, the more holes.
            RagsBack b = rags.Back;
            for (double hole = 0; hole < Js.Round(b.Count * amount); hole += 1)
            {
                double at = Math.PI + (RagHash(seed, 9, hole) - 0.5) * 1.6;
                double high = 0.3 + RagHash(seed, 10, hole) * 0.45;
                double across = JsMath.Atan2(JsMath.Sin(angle - at), JsMath.Cos(angle - at)) / b.Half;
                double up = (u - high) / b.Tall;
                if (across * across + up * up < 1 + 0.4 * RagWave(JsMath.Atan2(up, across), seed, 11 + hole, 2, 6)) return true;
            }
            return false;
        }

        /// <summary>ragSleeveTorn(tear, side, t, angle) (outfits.js:4637): whether a sleeve ('l' or 'r') is torn away at (t, angle) down the upper arm.</summary>
        public static bool RagSleeveTorn(Tables t, RagsPlain tear, string side, double along, double angle)
        {
            RagsSleeve sleeve = t.Outfits.Rags.Sleeve;
            bool gone = tear.Sleeve == side || tear.Sleeve == "both";
            double end = gone ? sleeve.Stub : sleeve.End;
            return along > end + sleeve.Jag * RagWave(angle, tear.Seed, side == "l" ? 7 : 8, 2, 8);
        }

        /// <summary>ragHemTorn(tear, side, t, angle) (outfits.js:4644): whether the breeches are torn away at (t, angle) down the shin.</summary>
        public static bool RagHemTorn(Tables t, RagsPlain tear, string side, double along, double angle)
        {
            RagsTrousers trousers = t.Outfits.Rags.Trousers;
            return along > trousers.Hem + trousers.Jag * RagWave(angle, tear.Seed, side == "l" ? 12 : 13, 2, 8);
        }

        /// <summary>ragStrips(tear) (outfits.js:4652): the strips of the shirt left hanging, each { u, angle, length (share of `strips.longest`) }.</summary>
        public static RagStrip[] RagStrips(Tables t, RagsPlain tear)
        {
            RagsTable rags = t.Outfits.Rags;
            double seed = tear.Seed, amount = tear.Amount;
            RagsFront f = rags.Front;
            double half = amount * (f.Width + f.Widen * (f.Top - rags.Hem));
            var first = new RagStrip(rags.Hem + 0.02, half + 0.05, 0.55 + 0.45 * RagHash(seed, 20));
            var second = new RagStrip(rags.Hem + 0.02, -half - 0.05, 0.45 + 0.5 * RagHash(seed, 21));
            var third = new RagStrip(rags.Hem + 0.01, Math.PI + (RagHash(seed, 22) - 0.5) * 1.2, 0.4 + 0.5 * RagHash(seed, 23));
            if (!(amount > 0.6)) return new[] { first, second, third };
            var fourth = new RagStrip(rags.Hem + 0.01, (RagHash(seed, 24) < 0.5 ? 1 : -1) * (2.3 + RagHash(seed, 25) * 0.5), 0.4 + 0.4 * RagHash(seed, 26));
            return new[] { first, second, third, fourth };
        }
    }
}
