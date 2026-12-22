using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The Jiangnan canal town (12-22), drawn from its plan's solids (CanalTown); its lit windows are the hour's (PlaceHours).</summary>
    public sealed partial class PlaceDressing
    {
        private void Canal()
        {
            CanalTown town = CanalTown.For(Key);
            double lit = PlaceHours.Lit(PlaceLookApplier.Resolve(Key)?.Data);
            foreach (TownPlan.Block block in town.Build(CanalTown.Own(lit))) Kit.Lay(block.Name, block.Mesh, block.Low, block.Cast);
            if (lit > 0.2) foreach (double[] at in town.Lamps(4)) Lamp((float)at[0], (float)at[1], new Color(1f, 0.62f, 0.32f), 9f, 2.4f);
            // (a hand past the quays' faces, so no gap shows at them)
            Kit.Begin("canal water", low: true, cast: false);
            Kit.Flat("canal", new Vector3(0f, (float)CanalTown.Water, -(float)(CanalTown.Bank + CanalTown.FarBank) / 2f), 2f * (float)CanalTown.Reach, (float)(CanalTown.FarBank - CanalTown.Bank) + 0.1f, 0f);
        }
    }
}
