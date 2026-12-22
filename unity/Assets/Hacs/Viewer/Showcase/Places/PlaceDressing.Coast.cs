using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The coastal forts and their variants (12-22), drawn from CoastPlace's plans; the card says which where two are fought on one key (Rhodes, Malta), the hour how many windows are lit.</summary>
    public sealed partial class PlaceDressing
    {
        private void Coast()
        {
            CoastPlace coast = CoastPlace.For(Key, PlaceLookApplier.Level);
            double lit = PlaceHours.Lit(PlaceLookApplier.Resolve(Key)?.Data);
            foreach (TownPlan.Block block in coast.Build(CoastPlace.Own(lit))) Kit.Lay(block.Name, block.Mesh, block.Low, block.Cast);
            if (lit > 0.2) foreach (double[] at in coast.Lamps()) Lamp((float)at[0], (float)at[2], new Color(1f, 0.64f, 0.34f), 15f, (float)at[1], share: 1.5f);
        }
    }
}
