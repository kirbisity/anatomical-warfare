using System;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The counters the counting build calls (unity/bench/count rewrites a copy of Hacs.Sim.dll so that its code calls these; Hacs.Sim's
    /// sources are not touched, and an ordinary build of the bench never calls them). Two kinds of site, each counted per bucket (the phase
    /// running, which the bench's probe sets in <see cref="Bucket"/>):
    /// - allocation sites: every newobj, newarr and box, and every call to a method of another assembly (List.Add's growth, string.Concat,
    ///   an interface's GetEnumerator ...), is bracketed by <see cref="Mark"/> and <see cref="Hit"/>; Hit adds the bytes the thread allocated
    ///   in between (GC.GetAllocatedBytesForCurrentThread, exact on CoreCLR), less what the sites nested inside it took (a constructor's own
    ///   sites, a delegate's body), so a site's bytes are its own;
    /// - store sites: every stfld on a public instance field of a key-logged class (IJsKeyLogged: the generated fields) calls
    ///   <see cref="Store"/> before it, every ldflda on one <see cref="Address"/>.
    /// Single-threaded, as the sim is. The arrays are sized by <see cref="Size"/> from the counting build's own tables.
    /// </summary>
    public static class Sites
    {
        /// <summary>The bucket counts go to (the bench sets it at each phase's edge; 0: not counted).</summary>
        public static int Bucket;
        public static int Buckets = 1;
        public static long[] Bytes = new long[0];
        public static long[] Count = new long[0];
        public static long[] Stores = new long[0];
        private static readonly long[] Start = new long[4096];
        private static readonly long[] Child = new long[4096];
        private static int _depth;

        public static void Size(int allocationSites, int storeSites, int buckets)
        {
            Buckets = buckets;
            Bytes = new long[allocationSites * buckets];
            Count = new long[allocationSites * buckets];
            Stores = new long[storeSites * buckets];
        }

        /// <summary>Forgets the brackets left open (an exception thrown between a Mark and its Hit); called at each phase's edge.</summary>
        public static void Unwind() => _depth = 0;

        public static void Mark()
        {
            long now = GC.GetAllocatedBytesForCurrentThread();
            if (_depth >= Start.Length) return;
            Start[_depth] = now;
            Child[_depth] = 0;
            _depth++;
        }

        public static void Hit(int site)
        {
            long now = GC.GetAllocatedBytesForCurrentThread();
            if (_depth == 0) return;
            _depth--;
            long total = now - Start[_depth];
            if (_depth > 0) Child[_depth - 1] += total;
            if (Bucket == 0 || site * Buckets >= Bytes.Length) return;
            int at = site * Buckets + Bucket;
            Bytes[at] += total - Child[_depth];
            Count[at] += 1;
        }

        /// <summary>A stfld (or, for <see cref="Address"/>, an ldflda) on a key-logged class's public field, at store site <paramref name="site"/>.</summary>
        public static void Store(int site)
        {
            if (Bucket == 0 || site * Buckets >= Stores.Length) return;
            Stores[site * Buckets + Bucket] += 1;
        }

        public static void Address(int site) => Store(site);
    }
}
