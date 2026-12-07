// src/sim.js:338-372 worldHash (slice A11a, BF part a): the number the live sidecar sends every step (Tools~/live/PROTOCOL.md "u32 hash"),
// every bench's checksum and the whole fight's last check. FNV-1a over 32-bit words of: every man's points and last points as float64 bits
// (a Float64Array's two Uint32 words, low first: the JS's view on a little-endian machine), his state's characters, his `health`; then the
// events' count, the step count and the generator's state. What it visits, in that order, and how each number becomes bits, line for line.
// (Proof: Tests/VerdictGoldenTests.cs against Tools~/golden/verdict.mjs, on committed records rebuilt live, and on ORC's corpus.)
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public static class WorldHash
    {
        /// <summary>sim.js:347 worldHash(world): `value.toString(16).padStart(8, '0')`, eight lowercase hex digits.</summary>
        public static string Of(World world) => Hex(Value(world));

        /// <summary>sim.js:347-371: the hash as the uint32 `value` before it is written in hex.</summary>
        public static uint Value(World world)
        {
            uint value = 2166136261u;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                // :361-362 `for (const coordinate of fighter.x) float(coordinate)`, the same for `fighter.prev` (each Float64Array whole).
                double[] x = fighter.X;
                for (int k = 0; k < x.Length; k++) value = Float(value, x[k]);
                double[] prev = fighter.Prev;
                for (int k = 0; k < prev.Length; k++) value = Float(value, prev[k]);
                // :363 `for (const char of String(fighter.state)) word(char.charCodeAt(0))`.
                value = StateWords(value, fighter.State);
                // :364 `float(fighter.health ?? 0)`. No man has the key `health` (his life is `fighter.life`; the census never saw `health`
                // on a fighter), so it is undefined and 0 is hashed for every man (findings/a11a.md).
                value = Float(value, 0);
            }
            // :366-368 `word(world.events.length)`, `word(world.steps ?? 0)`, `word(world.rng?.state ?? 0)`, each `>>> 0` in word.
            value = Word(value, unchecked((uint)world.Events.Count));
            value = Word(value, world.Steps == null ? 0u : unchecked((uint)world.Steps.Value));
            value = Word(value, world.Rng == null ? 0u : world.Rng.State);
            return value;
        }

        /// <summary>
        /// :349-352 word: `value ^= number &gt;&gt;&gt; 0; value = Math.imul(value, 16777619) &gt;&gt;&gt; 0` (the xor's int32 and imul's
        /// low 32 bits are the uint32 operations' bits).
        /// </summary>
        private static uint Word(uint value, uint number)
        {
            unchecked { return (value ^ number) * 16777619u; }
        }

        /// <summary>
        /// :353-357 float: `hashBits[0] = number` (a Float64Array: the double's own bits, NaN's included), then its Uint32Array view's words 0
        /// and 1: the low half, then the high (little-endian).
        /// </summary>
        private static uint Float(uint value, double number)
        {
            long bits = System.BitConverter.DoubleToInt64Bits(number);
            value = Word(value, unchecked((uint)bits));
            return Word(value, unchecked((uint)(bits >> 32)));
        }

        /// <summary>
        /// :363 `String(fighter.state)` walked by `for...of`, which goes by code point: a surrogate pair is one step, and its `charCodeAt(0)`
        /// is the high surrogate. A null state is the key absent or undefined (the codec's null for a string field), `String(undefined)`.
        /// </summary>
        private static uint StateWords(uint value, string state)
        {
            string text = state ?? "undefined";
            for (int i = 0; i < text.Length; i++)
            {
                char unit = text[i];
                value = Word(value, unit);
                if (unit >= 0xD800 && unit <= 0xDBFF && i + 1 < text.Length && text[i + 1] >= 0xDC00 && text[i + 1] <= 0xDFFF) i++;
            }
            return value;
        }

        private const string Digits = "0123456789abcdef";

        /// <summary>`value.toString(16).padStart(8, '0')` of a uint32: eight lowercase hex digits, the highest first.</summary>
        public static string Hex(uint value)
        {
            var text = new char[8];
            for (int i = 7; i >= 0; i--)
            {
                text[i] = Digits[(int)(value & 0xF)];
                value >>= 4;
            }
            return new string(text);
        }
    }
}
