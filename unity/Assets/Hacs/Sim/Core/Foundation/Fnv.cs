namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// The FNV-1a hash both source modules use over a string's UTF-16 code units (JS charCodeAt). Both live here because
    /// they are one loop; armythemes.js keeps its own use of the result.
    /// </summary>
    public static class Fnv
    {
        /// <summary>armythemes.js:333 hashOf: the 32-bit FNV-1a of the text.</summary>
        public static uint Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                foreach (char c in text) hash = (hash ^ c) * 16777619u;
                return hash;
            }
        }

        /// <summary>physics/wear.js:15 pieceDraw: the FNV-1a, finished as mulberry32 is, to a uniform draw in (0, 1).</summary>
        public static double PieceDraw(string key)
        {
            unchecked
            {
                uint h = Hash(key);
                h = (h ^ (h >> 15)) * (h | 1u);
                h ^= h + (h ^ (h >> 7)) * (h | 61u);
                return ((h ^ (h >> 14)) + 0.5) / 4294967296.0;
            }
        }
    }
}
