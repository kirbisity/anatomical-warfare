// src/command.js's canCommand (:247), sideTakesOrders (:262) and hasShot (:679), line for line (B1b-2 round 2): keepOrders' opening hold
// asks them of a man played (command.js:976, CommandFns.Keep.cs). byDoctrine (doctrine.js:167) is DoctrineFns.SideDoctrine's truth,
// isCommander BattleGeneralFns.IsCommander, hearsOrders and groupOf CommandFns.Orders.cs'. COMMAND.minSide is WORLD.standard.minSide.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        // ---- command.js:247 canCommand ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether this man can command his side: in a fight his side has enough men for it, and not out of it himself; in Battle Mode, only
        /// while he is its commander (battlegeneral.js isCommander).
        /// </summary>
        public static bool CanCommand(AiData d, World world, Fighter fighter) => SideTakesOrders(d, world, fighter) && BattleGeneralFns.IsCommander(world, fighter);

        // ---- command.js:262 sideTakesOrders ----------------------------------------------------------------------------------------------

        /// <summary>Whether this man's side is one orders could be given to: enough men for it, and he not out of the fight.</summary>
        private static bool SideTakesOrders(AiData d, World world, Fighter fighter)
        {
            if (world == null || fighter == null || fighter.State == "out") return false;
            // A side that fights by doctrine (doctrine.js byDoctrine: `Boolean(fighter) && Boolean(sideDoctrine(world, fighter.corner))`) takes no orders at all.
            if (!string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, fighter.Corner))) return false;
            // (A squad with places of its own takes orders however small: two men are enough to be told back to them.)
            double least = world.FormPlaces != null && fighter.Corner != null && world.FormPlaces.TryGetValue(fighter.Corner, out OrderedMap<string, double[]> places) && places != null
                ? 2 : world.Tables.Config.World.Standard.MinSide;
            if (world.CommandMen != null && fighter.Corner != null && world.CommandMen.TryGetValue(fighter.Corner, out List<JsValue> heard) && heard != null)
            {
                // heard.some((id) => id !== fighter.id && world.fighters[id]?.state !== 'out'): a man not out, or an id naming nobody.
                int n = heard.Count;
                for (int i = 0; i < n; i++)
                {
                    JsValue id = heard[i];
                    bool his = id.Kind == JsKind.Number && id.Number == fighter.Id;
                    if (his) continue;
                    Fighter other = id.Kind == JsKind.Number && id.Number >= 0 && id.Number < world.Fighters.Count && id.Number == System.Math.Floor(id.Number) ? world.Fighters[(int)id.Number] : null;
                    if (other == null || other.State != "out") return true;
                }
                return false;
            }
            int count = 0;
            int men = world.Fighters.Count;
            for (int i = 0; i < men; i++) if (world.Fighters[i].Corner == fighter.Corner) count++;
            return count >= least;
        }

        // ---- command.js:679 hasShot ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Whether any man of his side who hears him is of the shot (went out with a bow, a crossbow or a gun, groupOf: a sidearm drawn since he
        /// still is): the fire order's button shows only then. groupOf sets each man it is asked of his commandArm (`??=`), as the source's does.
        /// </summary>
        public static bool HasShot(World world, Fighter by)
        {
            if (world == null || by == null) return false;
            int men = world.Fighters.Count;
            for (int i = 0; i < men; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == by.Corner && !ReferenceEquals(fighter, by) && fighter.State != "out" && HearsOrders(world, fighter) && GroupOf(fighter) == "shot") return true;
            }
            return false;
        }
    }
}
