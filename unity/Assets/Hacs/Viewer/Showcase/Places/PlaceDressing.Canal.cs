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
            // (the court lit from its four sides: 9 m of reach from the four lanterns nearest one another left it black)
            if (lit > 0.2) foreach (double[] at in town.Lamps()) Lamp((float)at[0], (float)at[2], new Color(1f, 0.66f, 0.36f), 17f, (float)at[1], share: 1.6f);
            // (a hand past the quays' faces, so no gap shows at them)
            Kit.Begin("canal water", low: true, cast: false);
            Kit.Flat("canal", new Vector3(0f, (float)CanalTown.Water, -(float)(CanalTown.Bank + CanalTown.FarBank) / 2f), 2f * (float)CanalTown.Reach, (float)(CanalTown.FarBank - CanalTown.Bank) + 0.1f, 0f);
            // (the side canals', a finger lower where they cross it)
            foreach (double x in CanalTown.SideCanals) Kit.Flat("canal", new Vector3((float)x, (float)CanalTown.Water - 0.02f, 0f), 2f * (float)CanalTown.SideHalf, 2f * (float)CanalTown.Reach, 0f);
        }
    }
}
