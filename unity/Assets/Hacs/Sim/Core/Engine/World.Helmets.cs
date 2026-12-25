using System;
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    public sealed partial class World
    {
        /// <summary>WorldOptions.HelmetHigh, for the men who go under something low (Physics/Intent.LowOver.cs).</summary>
        internal Func<BodyInputs, double[]> HelmetHigh;
        /// <summary>WorldOptions.HeadPieceRoom.</summary>
        internal bool HeadPieceRoom;

        /// <summary>His body given the room of what he wears on his head (Body/HeadPiece.cs), as the content measures it; none bare-headed or with his helmet off.</summary>
        internal void WearHeadPiece(Fighter fighter)
        {
            BodyVolume volume = BodyVolume.Of(fighter.Body);
            if (volume == null) return;
            volume.Piece = HeadPieceRoom && fighter.HelmetOff == null && HelmetHigh != null ? HeadPiece.Of(HelmetHigh(fighter.Body.Inputs), fighter.Body.HeightM ?? 0) : null;
        }
    }
}
