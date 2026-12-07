// Slice C8k: what doctrine.js's part of `decide` (DoctrineFns.Move.cs) calls that no lane has ported on this lane's base (fd5b495b). Each is a
// private placeholder with the callee's signature, throwing NotPortedException with `<source line> <name> (<owner>)`, for the join to swap.
// podOf (doctrine.js:136) sits in no lane's range (the lead's to give; it reads inputs.pod and inputs.doctrine, which BodyInputs binds only
// from A6b); gammaPrey and lancerPrey are the riders' pods' choice of man (doctrine.js:361-432, with doctrineRide: B5's riding part).
// Only a side that fights by pods reaches them, past podNow, which throws first on this base.
using Hacs.Sim.Engine;

namespace Hacs.Sim.AI
{
    public static partial class DoctrineFns
    {
        private static class MovePending
        {
            /// <summary>doctrine.js:136 podOf(fighter): his pod (inputs `pod`; else read off his rank under a doctrine), or null.</summary>
            internal static string PodOf(Fighter fighter) => throw new NotPortedException("doctrine.js:136 podOf (no lane)");

            /// <summary>doctrine.js:398 gammaPrey(world, fighter, picture): a gamma's prey, or null.</summary>
            internal static Fighter GammaPrey(AiData d, World world, Fighter fighter, Doctrine picture) => throw new NotPortedException("doctrine.js:398 gammaPrey (B5)");

            /// <summary>doctrine.js:361 lancerPrey(world, fighter): an epsilon lancer's dearest rider (else man on foot), or null.</summary>
            internal static Fighter LancerPrey(AiData d, World world, Fighter fighter) => throw new NotPortedException("doctrine.js:361 lancerPrey (B5)");
        }
    }
}
