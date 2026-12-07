// src/finalcharge.js:58 finalChargeNerve (slice C8j, the think join): the one function of finalcharge.js the think calls (ai.js:3976
// feelFear, on every call past knowsNoFear). It sits in no think lane's range (findings/c8c.md); the rest of the module (sidePeople,
// finalChargeTradition, finalChargeMade, and command.js giveFinalCharge, which writes world.finalCharge) is the army's AI (B5).
// `world.finalCharge` is a key the census lacks (D19; unity/Docs~/lead/needs/c8c.md): read as absent through FinalChargeAbsent, so no side
// has made its last charge and every man feels his whole fear. AiStandInTests' tripwire fails the day World binds the key; then port
// lines 61-64 here (FINAL_CHARGE.immune, .recover: d.FinalCharge).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class FinalChargeFns
    {
        /// <summary>`world.finalCharge?.[corner]` read as absent (the census has no world.finalCharge): no charge.</summary>
        private static bool FinalChargeAbsent(World world, string corner) => true;

        /// <summary>
        /// finalcharge.js:58 finalChargeNerve(world, corner): the share of his fear a man of `corner` feels: 1 as ever; 0 for `immune` s from
        /// his side's last charge, then back to 1 over `recover` s, eased in and out.
        /// </summary>
        public static double FinalChargeNerve(World world, string corner)
        {
            if (FinalChargeAbsent(world, corner)) return 1;
            throw new NotPortedException("finalcharge.js:61 finalChargeNerve past `if (!charge) return 1` (B5: world.finalCharge, a key the census lacks)");
        }
    }
}
