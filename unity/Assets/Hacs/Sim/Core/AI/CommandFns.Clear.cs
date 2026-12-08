// src/command.js:684 clearOrders (slice B1b, the lead's ruling on B1b's finding: Watch and Play switched mid-bout, pad.mjs's mode switch, takes
// the orders given while playing back), line for line. The rest of command.js's player-facing orders (giveOrder, giveFireOrder, giveFinalCharge,
// chooseGroup: sim.js SIM_ACTIONS order, fire, finalCharge, group) are B5's and stay NotPorted at SimStep.ApplyAction.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>command.js:684 clearOrders(world): every order taken back (leaving play: the side goes its own way).</summary>
        public static void ClearOrders(World world)
        {
            if (world == null) return;
            // (A standing order nobody gave, standingHold, is the setup's, not anyone's to take back.)
            var kept = new OrderedMap<string, Command>(true);
            if (world.Commands != null)
                foreach (var entry in world.Commands) // js-for-of
                    if (entry.Value.By == null) kept[entry.Key] = entry.Value;
            world.Commands = kept;
            world.JsSet("commands");
            world.GroupCommands = new OrderedMap<string, GroupCommand>(true);
            world.JsSet("groupCommands");
            world.OrderGroups = new OrderedMap<string, string>(true);
            world.JsSet("orderGroups");
            world.HoldFire = new OrderedMap<string, bool>(true);
            world.JsSet("holdFire");
            foreach (Fighter fighter in world.Fighters) // js-for-of
            {
                fighter.HoldFire = false;
                fighter.JsSet("holdFire");
            }
        }
    }
}
