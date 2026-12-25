namespace Hacs.Sim.Engine
{
    public sealed partial class Drop
    {
        /// <summary>Whether the edge is on the other side of the floor, at -z (TurnedGround); as a place's plan has it, at +z.</summary>
        internal bool Turned;
        /// <summary>The way out over the edge: 1, +z; -1, -z.</summary>
        internal int Side => Turned ? -1 : 1;
    }
}
