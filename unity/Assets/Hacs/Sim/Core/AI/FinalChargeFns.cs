// src/finalcharge.js:58 finalChargeNerve (slice C8j, the think join): the one function of finalcharge.js the think calls (ai.js:3976
// feelFear, on every call past knowsNoFear). It sits in no think lane's range (findings/c8c.md); the rest of the module is the army's AI (B5):
// finalChargeMade (:52) here (B5s: the orders' and the judge's one reader), sidePeople and finalChargeTradition in Game/BattleEnd.cs, and
// command.js giveFinalCharge, which writes world.finalCharge, in CommandFns.FinalCharge.cs.
// `world.finalCharge` is the census' since CENSUS-3's charge:final (FinalCharge), so the whole function is ported (FINAL_CHARGE.immune,
// .recover: d.FinalCharge).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class FinalChargeFns
    {
        /// <summary>finalcharge.js:52 finalChargeMade: `Boolean(world?.finalCharge?.[corner])`, whether a side has made its last charge (B5's: the orders, the judge).</summary>
        public static bool FinalChargeMade(World world, string corner) =>
            world?.FinalCharge != null && corner != null && world.FinalCharge.TryGetValue(corner, out FinalCharge made) && made != null;

        /// <summary>
        /// finalcharge.js:58 finalChargeNerve(world, corner): the share of his fear a man of `corner` feels: 1 as ever; 0 for `immune` s from
        /// his side's last charge, then back to 1 over `recover` s, eased in and out.
        /// </summary>
        public static double FinalChargeNerve(AiData d, World world, string corner)
        {
            FinalCharge charge = world.FinalCharge != null && corner != null && world.FinalCharge.TryGetValue(corner, out FinalCharge made) ? made : null;
            if (charge == null) return 1;
            double since = world.Time - charge.At - d.FinalCharge.FinalCharge.Immune;
            if (since <= 0) return 0;
            double k = Js.Min(1, since / d.FinalCharge.FinalCharge.Recover);
            return k * k * (3 - 2 * k);
        }
    }
}
