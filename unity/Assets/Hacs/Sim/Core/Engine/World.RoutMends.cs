namespace Hacs.Sim.Engine
{
    public sealed partial class World
    {
        /// <summary>
        /// Three mends of how a side breaks (Unity's own; found with Tests/Bench/RoutBench.cs), each behind its switch and all off until the battles are measured with them:
        /// a frightened man crawling off unhurt is no loss to his side while he is on the field (AiFns.Sides.cs); a man goes after the share of his neighbours who run, not their
        /// bare number (AiFns.Readers.cs RunningShare); and he is outmatched by an enemy only as near as that enemy is, as a weapon's dread already fades (AiFns.Mind.Rout.cs).
        /// </summary>
        public bool RoutNoLossWhileOnField, RoutByShare, RoutNerveByNearness;
    }
}
