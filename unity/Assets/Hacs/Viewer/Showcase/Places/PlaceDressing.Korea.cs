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
            // (12-25: the town burnt, a story's (GiwaNight): its rewritten yards left to the story, no window lit, no lantern burning. Off, the line below alone, as ever)
            if (GiwaNight.Is) return new KoreaTown.Settings { Snow = Mathf.Clamp01((float)(day?.Snow ?? 0.62) * KoreaSnow), Lit = 0, Lanterns = false, Leave = GiwaNight.Leave };
            return new KoreaTown.Settings { Snow = Mathf.Clamp01((float)(day?.Snow ?? 0.62) * KoreaSnow), Lit = PlaceHours.Lit(day) };
        }

        /// <summary>A fire of the place's own (the director stands it: FireFx.AddPlace): where, the blaze's size in torches (0: none), its smoke column's (0: none) and colour.</summary>
        public struct Burning { public Vector3 At; public float Fire, Column, Glow; public Color Smoke;
            /// <summary>(desert 4) The column one body of smoke, not puffs: this many times over as many puffs, kept close about its leaning line (0: the loose column of a burning house).</summary>
            public float Thick; }

        /// <summary>The place's own fires and smoke.</summary>
        public readonly System.Collections.Generic.List<Burning> Fires = new System.Collections.Generic.List<Burning>();

        private void Korea()
        {
            KoreaTown town = KoreaTown.For(Key);
            KoreaTown.Settings set = KoreaSettings(Key);
            foreach (KoreaTown.Block block in town.Build(set)) Kit.Lay(block.Name, block.Mesh, block.Low, block.Cast);
            // (by night, and as it comes and goes, the lanterns nearest the fight throw real light; their strength is the weather's finish's: PlaceWeatherLook.Lamps)
            if (set.Lit > 0.2 && !GiwaNight.Is) foreach (double[] at in town.Lamps(4)) Lamp((float)at[0], (float)at[1], new Color(1f, 0.66f, 0.34f), 9f, 2.9f);
            // (final: the siege. Smoke standing over the burning quarters and the besiegers' camps, fires at its foot where one is near, braziers on the wall by the gate.
            // By night the smoke is dark against the sky and the fires are what is seen)
            bool night = set.Lit > 0.5;
            if (GiwaNight.Is)
            {
                // (the night after: the quarters that blazed in the siege stand smoking. No flame; their columns thin and dark against the sky)
                foreach (double[] f in KoreaTown.Siege)
                {
                    float x = (float)(f[0] - town.Shift), z = (float)-f[1];
                    if (f[3] > 0) Fires.Add(new Burning { At = new Vector3(x, _ground(x, z) + (float)f[4], z), Fire = 0f, Column = (float)f[3] * 0.6f, Smoke = new Color(GiwaNight.Smoke.r, GiwaNight.Smoke.g, GiwaNight.Smoke.b, 0.5f) });
                }
                Kit.Begin("river ice", low: true, cast: false);
                Kit.Flat("river-ice", new Vector3(0f, (float)KoreaGround.IceLevel + 0.08f, -360f), 3000f, 400f, 0f);
                return;
            }
            var smoke = night ? new Color(0.075f, 0.068f, 0.062f, 0.55f) : new Color(0.52f, 0.5f, 0.49f, 0.42f);
            foreach (double[] f in KoreaTown.Siege)
            {
                float x = (float)(f[0] - town.Shift), z = (float)-f[1];
                Fires.Add(new Burning { At = new Vector3(x, _ground(x, z) + (float)f[4], z), Fire = (float)f[2], Column = (float)f[3], Smoke = smoke, Glow = night ? 1f : 0.3f });
            }
            // (the frozen Taedong south of the town: a sheet a hand over the ice's level, its shore where the bank comes up through it)
            Kit.Begin("river ice", low: true, cast: false);
            Kit.Flat("river-ice", new Vector3(0f, (float)KoreaGround.IceLevel + 0.08f, -360f), 3000f, 400f, 0f);
        }
    }
}
