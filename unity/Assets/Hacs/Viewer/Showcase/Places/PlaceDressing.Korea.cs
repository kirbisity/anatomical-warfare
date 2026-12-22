using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// Pyongyang, 1593 (12-22): the walled town drawn from the sim's own solids (KoreaTown), on both of its stages: the town fight's and the walls'. The town, its ground and its
    /// dressing are one; the day's snow and the hour's lit windows are read from the place's resolved look (<see cref="KoreaSettings"/>), never another plan.
    /// </summary>
    public sealed partial class PlaceDressing
    {
        /// <summary>The town's snow over the ground's (PlaceData.Snow, the web's 0.62 on a snow day): thin and broken, tile rows and joints showing through. A live knob.</summary>
        public static float KoreaSnow = 0.73f;

        /// <summary>The town's settings under the look <paramref name="key"/> now has: a bare day lays no snow.</summary>
        public static KoreaTown.Settings KoreaSettings(string key)
        {
            PlaceData day = PlaceLookApplier.Resolve(key)?.Data;
            return new KoreaTown.Settings { Snow = Mathf.Clamp01((float)(day?.Snow ?? 0.62) * KoreaSnow), Lit = PlaceHours.Lit(day) };
        }

        private void Korea()
        {
            KoreaTown town = KoreaTown.For(Key);
            KoreaTown.Settings set = KoreaSettings(Key);
            foreach (KoreaTown.Block block in town.Build(set)) Kit.Lay(block.Name, block.Mesh, block.Low, block.Cast);
            // (by night, and as it comes and goes, the lanterns nearest the fight throw real light; their strength is the weather's finish's: PlaceWeatherLook.Lamps)
            if (set.Lit > 0.2) foreach (double[] at in town.Lamps(4)) Lamp((float)at[0], (float)at[1], new Color(1f, 0.66f, 0.34f), 9f, 2.9f);
            // (the frozen Taedong south of the town: a sheet a hand over the ice's level, its shore where the bank comes up through it)
            Kit.Begin("river ice", low: true, cast: false);
            Kit.Flat("river-ice", new Vector3(0f, (float)KoreaGround.IceLevel + 0.08f, -360f), 3000f, 400f, 0f);
        }
    }
}
