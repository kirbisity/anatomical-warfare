// The general of a side nobody plays (Unity's own: the page's sides without a player were given no order at all, and ran at the enemy each man for himself). He is the side's commander
// (battlegeneral.js: world.commanders), a man on the field: every few seconds he looks at it, judges by rules any commander knew, and gives the orders the player has, through the
// player's own call (CommandFns.GiveOrder), so they are heard, kept, refused and shown as the player's are. He knows nothing the men's places do not show, and gets nothing the player
// has not. A side the player leads hears the player alone; a side whose commander has fallen has no more orders, as the player's has none.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static class FieldGeneralFns
    {
        /// <summary>A side of fewer men at the start has no general's orders: a band that small is led from its front, not commanded.</summary>
        public const int LeastMen = 12;
        /// <summary>How often he looks the field over (s), the first look this long after the start; and the least time between two orders of his (s): a man on a horse, seeing, deciding and
        /// sending his word, gives no more.</summary>
        public const double LookEvery = 2, OrderEvery = 6;
        /// <summary>His foot are at the enemy while any of them has one this near (m): no order to march then.</summary>
        public const double AtIt = 9;
        /// <summary>His foot stood with no enemy before them this many looks running: he leads them on again.</summary>
        public const int UnopposedLooks = 3;

        private static readonly string[] Corners = { "red", "blue" };

        /// <summary>Once a step, before the orders are kept: each unplayed side's general looks when his look is due, and gives what he judges.</summary>
        public static void KeepFieldGenerals(AiData d, World world, OrderedSet<double> playerIds)
        {
            if (world.BattleMode != true || world.Commanders == null || world.NoFieldGenerals) return;
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                if (!world.Commanders.TryGetValue(corner, out double? id) || id == null) continue;
                Fighter general = JsObj.At(world.Fighters, id.Value);
                if (general == null) continue;
                if (world.FieldGenerals == null) world.FieldGenerals = new Dictionary<string, FieldGeneral>();
                if (!world.FieldGenerals.TryGetValue(corner, out FieldGeneral mind))
                {
                    mind = new FieldGeneral { LooksAt = world.Time + LookEvery };
                    for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) mind.Men++;
                    world.FieldGenerals[corner] = mind;
                }
                if (mind.Men < LeastMen || world.Time < mind.LooksAt) continue;
                mind.LooksAt = world.Time + LookEvery;
                if (Played(world, corner, playerIds) || AiFns.FallenFromCommand(general) || !CommandFns.CanCommand(d, world, general) || FinalChargeFns.FinalChargeMade(world, corner)) continue;
                Look(d, world, corner, general, mind);
            }
        }

        /// <summary>Whether a player leads this side: any man of it played. It hears him alone, also while he gives no order.</summary>
        private static bool Played(World world, string corner, OrderedSet<double> playerIds)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == corner && (fighter.Player == true || (playerIds != null && playerIds.Contains(fighter.Id)))) return true;
            }
            return false;
        }

        /// <summary>One look at the field and, if he judges so, one order.</summary>
        private static void Look(AiData d, World world, string corner, Fighter general, FieldGeneral mind)
        {
            // A side drawn up in the ranks its level gave it keeps that plan (its drill: stand and volley, advance in testudo, the square): he adds nothing to it.
            if (world.Formations != null && world.Formations.TryGetValue(corner, out Formation ranks) && ranks != null) return;
            // The foot who hear him and can obey, and how near the enemy stands to the nearest of them.
            int foot = 0;
            double nearest = double.PositiveInfinity;
            List<Fighter> line = CommandFns.EnemyLine(world, corner);
            if (line.Count == 0) return;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != corner || ReferenceEquals(man, general) || !CommandFns.InStateToHear(man) || CommandFns.GroupOf(man) != "foot") continue;
                foot++;
                double[] at = CommandFns.CommandAt(man);
                for (int j = 0; j < line.Count; j++) nearest = Js.Min(nearest, CommandFns.CommandApart(at, CommandFns.CommandAt(line[j])));
            }
            if (foot == 0) return;
            mind.Unopposed = nearest > AtIt ? mind.Unopposed + 1 : 0;
            if (world.Time - mind.OrderedAt < OrderEvery) return;
            string standing = CommandFns.StandingOrder(world, corner, "foot");
            // The attack goes in as one line: his foot advance in the order they stand in, at the march's pace, dressing on the slowest, and charge together from a charge's run
            // (the march's own: COMMAND.march.chargeAt). Given at the start, and again when a charge has run out of men before it and the enemy stands elsewhere.
            bool begin = standing == "free" && nearest > AtIt;
            bool again = standing == "charge" && mind.Unopposed >= UnopposedLooks;
            if (!begin && !again) return;
            if (CommandFns.GiveOrder(d, world, general, "advance", null, "foot") == null) return;
            mind.OrderedAt = world.Time;
            mind.Unopposed = 0;
        }
    }
}
