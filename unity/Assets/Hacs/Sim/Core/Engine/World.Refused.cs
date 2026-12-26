namespace Hacs.Sim.Engine
{
    /// <summary>An order that was given and is not done (Unity's own): which, by whom, when, and why: "noRoom" (nowhere to fall back to), "lastCharge" (they are past hearing another), "horse" (the horse are
    /// not marched), "noPlaces" (no formation of his own is set), "nobody" (no man of that arm can hear him). Told to the screen (Game/Host/BattleReading.cs); nothing in the fight reads it.</summary>
    public sealed class OrderRefusal
    {
        public string Kind, Why;
        public double By, At, Serial;
        public int Number;
    }

    public sealed partial class World
    {
        /// <summary>The last order that was not done, or null.</summary>
        public OrderRefusal Refused { get; internal set; }
    }
}
