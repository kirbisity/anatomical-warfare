// src/battlegeneral.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line. Its table is
// BattleGeneralTables (d.BattleGeneral, gen-ai.mjs). The rest read and write the world's men: C8b's (c8a/CENSUS.md).

using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class BattleGeneralFns
    {
        // ---- battlegeneral.js:49 guardCount ----------------------------------------------------------------------------------------------

        /// <summary>
        /// How many guards a side of `sideMen` men gives its general: none under `guardsFrom`, then one, and one more each time the side doubles, to
        /// `guardsMost` (10 men 1, 20 2, 40 3, 80 4, 160 and more 5).
        /// </summary>
        public static double GuardCount(AiData d, double sideMen)
        {
            var spec = d.BattleGeneral.BattleGeneral;
            if (sideMen < spec.GuardsFrom) return 0;
            return Js.Min(spec.GuardsMost, 1 + System.Math.Floor(JsMath.Log2(sideMen / spec.GuardsFrom) + 1e-9));
        }

        // ---- battlegeneral.js:59 guardSlot -----------------------------------------------------------------------------------------------

        /// <summary>
        /// The `index`th guard's place round a general standing at `at` ([x, z]) facing `yaw` (his facing on the floor is [cos yaw, -sin yaw]), on a
        /// ring of `ring` m (BATTLE_GENERAL.ring by default): [x, z].
        /// </summary>
        public static double[] GuardSlot(AiData d, double[] at, double yaw, double index, double? ring = null)
        {
            var spec = d.BattleGeneral.BattleGeneral;
            double r = ring ?? spec.Ring;
            double[] slots = spec.Slots;
            double outward = System.Math.Floor(index / slots.Length);
            double angle = yaw + (slots[(int)(index % slots.Length)] * System.Math.PI) / 180 + (outward * System.Math.PI) / 6;
            double radius = r * (1 + outward);
            return new[] { at[0] + JsMath.Cos(angle) * radius, at[1] - JsMath.Sin(angle) * radius };
        }

        // ---- battlegeneral.js:84 spotOf (census class (b)) ------------------------------------------------------------------------------

        /// <summary>Where a man stands on the floor, [x, z].</summary>
        public static double[] SpotOf(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
    }
}
