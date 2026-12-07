// src/doctrine.js (slice C8a): the doctrines (pods alpha to epsilon, the line), AI machinery with a parameter table (ENGINE-ARCHITECTURE.md
// section 8); its two geometry helpers here (census class (a)).
// doctrineOfInputs and podOf read inputs keys: BodyInputs.doctrine the census types have no field for (c8a needs), .pod BodyInputs' (A6b,
// DoctrineFns.InputsPodOf; podOf itself is not ported); the rest read and write
// the world's men: C8b's (c8a/CENSUS.md). DOCTRINE is DoctrineTables (gen-ai.mjs; d.Doctrine).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class DoctrineFns
    {
        // ---- doctrine.js:126 docAt, :129 docUp (census class (b): a man's census fields) ------------------------------------------------

        public static double[] DocAt(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        public static bool DocUp(Fighter fighter) => fighter.State == "up" && fighter.Fled != true && fighter.Panicked != true && fighter.Crawling != true;

        // ---- doctrine.js:127 docApart, :130 docHeading -----------------------------------------------------------------------------------

        public static double DocApart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        public static double DocHeading(double x, double z) => JsMath.Atan2(-z, x);
    }
}
