// Lane pace (owner 2026-12-14: AI level of detail in watched battles, even though results change). Hand-owned data, as DetailLoadTables:
// the levels a large battle's far men may be made cheaper by, and the clock's thresholds that pick one (Game/Host/PaceController.cs).
// Level 0 is the simulation as it is, and the only level a clock-free run, a duel or a small fight ever has.
namespace Hacs.Content
{
    /// <summary>One pace level: how much cheaper the far men are made. Level 0 changes nothing.</summary>
    public sealed class PaceLevel
    {
        /// <summary>The most the detail share may be (TableDuelFns.FullCircleOf's share: the full circle's `far` and `watch` by it, `inFull` by its square).</summary>
        public readonly double ShareCap;
        /// <summary>The AI beats of men the player does not perceive (a ghost's, a far man's, an idle unperceived man's, an unseen exchange's), times this.</summary>
        public readonly double BeatScale;
        /// <summary>The steps between a far pose's beats (a ghost's or a pose the player does not perceive: WORLD.tiers.ghostEvery, 6 at level 0).</summary>
        public readonly double PoseEvery;
        /// <summary>The steps between a far pose's root moves (Roots.Prelude's moveRoot, for the time since): 1, every step.</summary>
        public readonly double RootEvery;
        /// <summary>
        /// The live frames between a far pose's fresh channels (LiveEncoder.WriteFrame): between them his last channels are written again, so the
        /// viewer holds him; 1, every frame. Only the encoding: the world is untouched.
        /// </summary>
        public readonly double FrameEvery;
        /// <summary>
        /// Every man on foot the player does not perceive (a far exchange stepped coarse, too, not only the far poses) held between his frame beats;
        /// false: the far poses only. Never a man in full detail, one he perceives, one down or mounted.
        /// </summary>
        public readonly bool HoldUnperceived;

        public PaceLevel(double shareCap, double beatScale, double poseEvery, double rootEvery, double frameEvery, bool holdUnperceived = false)
        {
            HoldUnperceived = holdUnperceived;
            FrameEvery = frameEvery;
            ShareCap = shareCap;
            BeatScale = beatScale;
            PoseEvery = poseEvery;
            RootEvery = rootEvery;
        }
    }

    /// <summary>The pace levels and the controller's thresholds.</summary>
    public sealed class PaceTables
    {
        /// <summary>Level 0 (as the simulation is) and the cheaper ones, in order. Level 0's values are never read: the sim takes its own paths there.</summary>
        public readonly PaceLevel[] Levels =
        {
            new PaceLevel(1.0, 1.0, 6, 1, 1),
            new PaceLevel(0.45, 1.5, 8, 2, 2),
            new PaceLevel(0.35, 2.0, 10, 3, 2),
            new PaceLevel(0.25, 3.0, 12, 4, 3),
            new PaceLevel(0.2, 4.0, 18, 6, 3, true),
            new PaceLevel(0.15, 6.0, 24, 8, 4, true),
        };

        // ---- what is never made cheaper at any level: the near circle ----

        /// <summary>
        /// Metres from the man played (or what the camera looks at) and from the camera within which a level makes nobody a ghost, a table duel
        /// or unwatched: the full circle's `far` and `watch` never shrunk below it (nor ever grown past level 0's).
        /// </summary>
        public readonly double NearFar = 6;
        /// <summary>The fewest men the player perceives kept in full (the full circle's `inFull` never shrunk below it, nor grown past level 0's).</summary>
        public readonly double InFullFloor = 12;

        // ---- the controller (PaceController) ----

        /// <summary>The share of real time the sim must keep: below it (smoothed) for <see cref="ShedSeconds"/>, a level cheaper.</summary>
        public readonly double KeepShare = 0.95;
        /// <summary>Wall seconds the share kept must stay low before a level is shed.</summary>
        public readonly double ShedSeconds = 1.0;
        /// <summary>
        /// The sim's load (its ms of work per ms of game time it stepped) under which there is headroom: a level richer is taken back when the load
        /// there, as last measured (or, never measured, the load now over the cost the level saved), would stay under this. Below 1 because a tick
        /// waits for the next display frame, and a tick that steps past the budget (SimHost's 45 ms) drops time.
        /// </summary>
        public readonly double RichLoad = 0.75;
        /// <summary>A level richer never measured (or its measure forgotten) is expected to load the sim this many times what the level now does.</summary>
        public readonly double RicherCost = 1.5;
        /// <summary>Wall seconds of headroom before a level richer is taken back.</summary>
        public readonly double RichSeconds = 3.0;
        /// <summary>Wall seconds after which a level's measured load is forgotten (the battle changes: men fall, the camera moves).</summary>
        public readonly double ForgetSeconds = 20.0;
        /// <summary>Each tick's weight in the smoothed share kept and load (an exponential mean over ticks).</summary>
        public readonly double Smoothing = 0.15;
        /// <summary>Game seconds a tick must ask for to count (a paused or nearly paused tick says nothing of the pace).</summary>
        public readonly double LeastAsked = 0.004;

        /// <summary>The deepest level.</summary>
        public int Deepest => Levels.Length - 1;

        /// <summary>The level <paramref name="level"/>, held to the table's (none below 0, none past the deepest).</summary>
        public PaceLevel At(int level) => Levels[level < 0 ? 0 : level > Levels.Length - 1 ? Levels.Length - 1 : level];
    }
}
