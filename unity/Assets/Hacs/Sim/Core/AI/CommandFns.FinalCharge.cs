// src/command.js's giveFinalCharge (:638), line for line (B10b: the judge's last charge, battleend.js lastChargeDue; it stopped shiroyama,
// sekigahara and nagashino judged as the page judges). It writes world.orderCount, commands, groupCommands, holdFire and finalCharge, in
// that order as the JS makes them, and every man of the side's holdFire and wing. Given by a man (`by`: the button) it first rallies him
// (command.js:293 rally), which a side's own last charge (`by` null) never does: that part is not reached by the judge and is not ported.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        /// <summary>
        /// command.js:638 giveFinalCharge(world, corner, { by, auto }): every man of `corner` at the nearest enemy, the horse let go, the shot let
        /// loose. Once a battle: null if made already or the side fights by doctrine. Returns the record (`world.finalCharge[corner]`).
        /// </summary>
        public static FinalCharge GiveFinalCharge(AiData d, World world, string corner, Fighter by = null, bool auto = false)
        {
            // (finalChargeMade: `Boolean(world?.finalCharge?.[corner])`.)
            if (world.FinalCharge != null && world.FinalCharge.TryGetValue(corner, out FinalCharge made) && made != null) return null;
            // (A side that fights by doctrine makes no last charge, given or of itself: doctrine.js.)
            if (!string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, corner))) return null;
            if (by != null && (by.Corner != corner || !BattleGeneralFns.IsCommander(world, by))) return null;
            if (by != null) throw new NotPortedException("command.js:293 rally(world, by): a final charge given by a man (the button) is the player's, not reached by the judge");
            world.OrderCount = (world.OrderCount ?? 0) + 1;
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner && world.Fighters[i].State != "out") men.Add(world.Fighters[i]);
            var places = new List<double[]>();
            for (int i = 0; i < men.Count; i++) places.Add(CommandAt(men[i]));
            double[] at = MeanOf(places) ?? new double[] { 0, 0 };
            double[] dir = WayToEnemy(world, corner, at) ?? new double[] { 1, 0 };
            if (world.Commands == null) world.Commands = new OrderedMap<string, Command>(true);
            if (world.GroupCommands == null) world.GroupCommands = new OrderedMap<string, GroupCommand>(true);
            world.Commands[corner] = new Command
            {
                Kind = "charge", Final = true, By = null, Giver = by != null ? JsValue.Of(by.Id) : JsValue.Null, At = at, Dir = dir,
                Since = world.Time, Serial = world.OrderCount.Value, Group = "all",
            };
            world.GroupCommands[corner] = new GroupCommand();
            if (world.HoldFire == null) world.HoldFire = new OrderedMap<string, bool>(true);
            world.HoldFire[corner] = false;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != corner) continue;
                fighter.HoldFire = false;
                if (fighter.Mount != null && fighter.Wing != null)
                {
                    fighter.Wing.Held = false;
                    fighter.Wing.ByOrder = false;
                }
            }
            if (world.FinalCharge == null) world.FinalCharge = new OrderedMap<string, FinalCharge>(true);
            var record = new FinalCharge { At = world.Time, By = by != null ? JsValue.Of(by.Id) : JsValue.Null, Auto = auto, Serial = world.OrderCount.Value };
            world.FinalCharge[corner] = record;
            if (world.Events != null)
            {
                // (`fighter: by?.id ?? null`: the key is there with null for the side's own, set in this order: time, kind, corner, fighter, effects.)
                var simEvent = new SimEvent { Time = world.Time, Kind = "finalCharge", Corner = corner, Fighter = by?.Id };
                simEvent.Effects = new List<string> { auto ? "the last charge: every man at the enemy" : "orders the last charge" };
                simEvent.JsKeysFrom("time", "kind", "corner", "fighter", "effects");
                world.Events.Add(simEvent);
            }
            return record;
        }
    }
}
