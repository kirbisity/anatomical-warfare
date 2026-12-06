// blunt.js's module memo (slice C7.4b, wired at I1a): `referenceMan` (blunt.js:110), the reference man's body (BLUNT.reference), built once.
// Transparent (ENGINE-DESIGN 1.4): it is made from the tables alone and nothing writes to it (bluntPart reads its segments and compares it by
// reference with the body struck, which is never his), so a world that starts it empty (a loaded probe) reckons what one that kept it would.
// Get-only, as MemoTables.Shot: the codec, the probe list and EngineFrameTests see public fields only.
namespace Hacs.Sim.Engine
{
    public sealed partial class MemoTables
    {
        /// <summary>blunt.js:110 `referenceMan` (Physics/Blunt.cs BluntReference).</summary>
        public Physics.BluntMemo Blunt { get; } = new Physics.BluntMemo();
    }
}
