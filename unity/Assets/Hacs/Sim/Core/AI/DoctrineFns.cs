// src/doctrine.js (slice C8a): the doctrines (pods alpha to epsilon, the line), AI machinery with a parameter table (ENGINE-ARCHITECTURE.md
// section 8); its two geometry helpers here (census class (a)).
// doctrineOfInputs and podOf read inputs keys the census types have no field for (BodyInputs.doctrine, .pod: c8a needs); the rest read and write
// the world's men: C8b's (c8a/CENSUS.md). DOCTRINE is DoctrineTables (gen-ai.mjs; d.Doctrine).
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class DoctrineFns
    {
        // ---- doctrine.js:127 docApart, :130 docHeading -----------------------------------------------------------------------------------

        public static double DocApart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        public static double DocHeading(double x, double z) => JsMath.Atan2(-z, x);
    }
}
