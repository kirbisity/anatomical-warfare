// Lane pace: the pace level a large battle's step is taken at (Content/Detail/PaceTables.cs), set by SimStep.ThinkStep from the command each
// step. A get-only property, not a field: the probe list and the codec see public fields only, and the snapshot never holds the engine.
namespace Hacs.Sim.Engine
{
    public sealed partial class EngineState
    {
        /// <summary>The step's pace level and what it makes cheaper (Level 0: nothing).</summary>
        public PaceNow Pace { get; } = new PaceNow();
    }

    /// <summary>
    /// The pace level in force this step and its levers, copied from the level's table row (level 0: the simulation as it is; the readers take
    /// their own paths there and read none of the rest).
    /// </summary>
    public sealed class PaceNow
    {
        public int Level;
        /// <summary>The most the detail share may be (TableDuelFns.FullCircleOf).</summary>
        public double ShareCap = 1;
        /// <summary>The near circle (m) the full circle's `far` and `watch` never shrink below.</summary>
        public double NearFar;
        /// <summary>The fewest men kept in full the full circle's `inFull` never shrinks below.</summary>
        public double InFullFloor;
        /// <summary>The unperceived men's AI beats, times this (AI/Think.cs).</summary>
        public double BeatScale = 1;
        /// <summary>A far pose's beat in steps (IntentFns.ProxyEveryOf).</summary>
        public double PoseEvery;
        /// <summary>A far pose's root moved every this many steps (Roots.Prelude), for the time since.</summary>
        public double RootEvery = 1;
        /// <summary>A far pose's channels written fresh every this many live frames (LiveEncoder.WriteFrame), held between.</summary>
        public double FrameEvery = 1;
        /// <summary>Any man on foot the player does not perceive held between frame beats, not only the far poses (LiveEncoder.WriteFrame).</summary>
        public bool HoldUnperceived;
        /// <summary>Each man's root time owed (s) since his root last moved, by his index (Roots.Prelude); grown as the men are.</summary>
        public double[] RootOwed = new double[0];
    }
}
