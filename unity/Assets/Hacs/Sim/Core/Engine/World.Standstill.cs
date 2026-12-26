namespace Hacs.Sim.Engine
{
    public sealed partial class World
    {
        /// <summary>
        /// A battle's standstill (Unity's own; Game/BattleEnd.cs Standstill): since when nobody has been at anybody, shot or come nearer (s; null: not so now), how far apart
        /// the two sides' nearest men stood when it began (m), and when it was last looked at.
        /// </summary>
        public double? StandSince, StandLook;
        public double StandGap;
        /// <summary>How many of the world's events the standstill has read for a shot.</summary>
        public int StandEvents;

        /// <summary>No verdict by standstill, and the clock's verdict by momentum as before: for measuring one against the other (Tests/Bench/GeneralBench.cs).</summary>
        public bool NoStandstill;
        /// <summary>For measuring only, off: a side does not collapse (BattleEnd.SideCollapsed) while it has at least as many men still fighting as the other.</summary>
        public bool NoCollapseWithAsManyMen;

        /// <summary>The side that had ground to hold in this battle and came to hold it ("red", "blue"; Game/GroundToHold.cs, by the level); null: neither.</summary>
        public string HeldGround;
        /// <summary>Switched off: when the standstill would have ended the battle (s; null: never yet).</summary>
        public double? StandWouldAt;
    }
}
