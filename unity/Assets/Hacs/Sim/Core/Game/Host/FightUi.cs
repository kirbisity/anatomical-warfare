// The fight's attack controls' picking (slice P-INPUT): src/fightui/logic.js (FIGHT_UI, fightUiMoves, fightUiRanked, fightUiTarget, fightUiZone) and
// src/fightui/target.js (FIGHT_UI_TAP, fightUiPlaceOnHim), over the moves of a style as the page shows them. A tap on a place on the man (a zone of him
// and a side of the screen) picks the move of the player's style that answers it best, and an armed man's attack keys ask for a place the same way: so
// the move thrown is the weapon's. No DOM, no Unity, no randomness: the page's one random choice (its variety, FIGHT_UI.variety: now and then the next
// best) is left out, so a pick is the same every time; the quick second tap's next move (`again`) is kept.
using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>One move of a style as the new controls show it (logic.js fightUiMoves): its name, the side it comes from, its place on the pad, its zones, its kind.</summary>
    public sealed class FightUiMove
    {
        public string Move;
        /// <summary>The side of him it comes from (his frame: +1 his +z, -1 his -z, 0 down the middle).</summary>
        public double Side;
        public double PlaceX;
        public double PlaceY;
        public string[] Zones;
        /// <summary>straight, side, down, rising, low or push (FIGHT_UI.groups).</summary>
        public string Group;
    }

    /// <summary>One button of the fan (logic.js fightUiButtons): a kind of blow, and the style's moves of that kind, which the button throws in turn.</summary>
    public sealed class FightUiGroup
    {
        public string Group;
        public List<FightUiMove> Moves;
    }

    /// <summary>What a tap or a key asks for picks: the move and the zone it goes at.</summary>
    public sealed class FightUiPick
    {
        public string Move;
        public string Zone;
    }

    /// <summary>Where on his figure a tap lands (target.js fightUiPlaceOnHim): the zone and the side of the screen (-1 left, 1 right, 0 the middle).</summary>
    public sealed class FightUiPlace
    {
        public string Zone;
        public int Side;
    }

    public static class FightUi
    {
        // logic.js FIGHT_UI
        private const double Steep = 0.5, ZoneSide = 0.55, WrongSide = 3, OffMiddle = 0.6, MiddleForSide = 1.6, NoReach = 5;
        /// <summary>A second ask for the same place within this (s) takes the next move that reaches it (FIGHT_UI.againWithin).</summary>
        public const double AgainWithin = 0.7;

        // target.js FIGHT_UI_TAP
        private const double Above = 0.14, Below = 0.06, Aside = 0.4, Crown = 0.015, LeastTall = 70;
        private const double MiddleHead = 0.035, MiddleBody = 0.05, MiddleLegs = 0.04;

        private static double[] Unit(double x, double y)
        {
            double length = Js.Or(JsMath.Hypot(x, y), 1);
            return new[] { x / length, y / length };
        }

        private static bool Has(string[] zones, string zone)
        {
            if (zones == null) return false;
            for (int i = 0; i < zones.Length; i++) if (zones[i] == zone) return true;
            return false;
        }

        /// <summary>logic.js fightUiTravel: the way a move travels across the screen ([x, y], unit), or null for one that goes straight in.</summary>
        private static double[] Travel(Tables t, MoveSpec spec, double placeX, double placeY)
        {
            string path = spec.Path;
            if (spec.Kind == "rush" || path == "straight" || path == "aim" || path == "teep" || path == "pushBoth") return null;
            if (path == "blade")
            {
                if (spec.Angled != null && spec.Angled.Value != 0) return Unit(-spec.Angled.Value, -0.15);
                if (spec.Mode == "thrust" || spec.From == null || spec.To == null) return null;
                return Unit(spec.To.Hand[2] - spec.From.Hand[2], spec.To.Hand[1] - spec.From.Hand[1]);
            }
            double blow = t.Moves.BlowSide(spec);
            double side = blow != 0 ? blow : placeX < 0 ? -1 : 1;
            bool legsOnly = spec.Zones != null && spec.Zones.Length == 1 && spec.Zones[0] == "legs";
            switch (path)
            {
                case "hook": return Unit(-side, 0);
                case "swipe": return Unit(-side, -0.15);
                case "upper": return Unit(-0.3 * side, 1);
                case "elbow": return Unit(-side, -0.3);
                case "upElbow": return Unit(0, 1);
                case "knee": return Unit(0, 1);
                case "roundhouse": return legsOnly ? Unit(-side, 0.1) : Unit(-side, 0.55);
                case "club": return Unit(-0.3 * side, -1);
                default: return Unit(-placeX, -placeY);
            }
        }

        /// <summary>logic.js fightUiGroup: the group of the action buttons a move belongs to.</summary>
        private static string GroupOf(MoveSpec spec, double[] travel)
        {
            if (spec.Kind == "rush" || spec.Push == true || spec.Bash == true) return "push";
            if (spec.Zones != null && spec.Zones.Length == 1 && spec.Zones[0] == "legs") return "low";
            if (spec.Mode == "thrust") return "straight";
            if (spec.Path == "roundhouse" || spec.Path == "knee") return "low";
            if (travel == null) return "straight";
            if (travel[1] > Steep) return "rising";
            if (travel[1] < -Steep) return "down";
            return "side";
        }

        /// <summary>logic.js fightUiMoves: the moves of a style as the new controls show them (the pad's attacks, each with its side, place, zones and group).</summary>
        public static List<FightUiMove> Moves(ControlTables c, Tables t, string style)
        {
            var moves = new List<FightUiMove>();
            List<PadPlace> pad = ControlFns.AttackLayout(c, t, style);
            for (int i = 0; i < pad.Count; i++)
            {
                if (!t.Moves.All.TryGetValue(pad[i].Move, out MoveSpec spec)) continue;
                double[] travel = Travel(t, spec, pad[i].X, pad[i].Y);
                moves.Add(new FightUiMove
                {
                    Move = pad[i].Move,
                    Side = t.Moves.BlowSide(spec),
                    PlaceX = pad[i].X,
                    PlaceY = pad[i].Y,
                    Zones = spec.Zones ?? new string[0],
                    Group = GroupOf(spec, travel),
                });
            }
            return moves;
        }

        /// <summary>logic.js fightUiZoneOf: the zone a move goes at by its own height on the pad (as a tap there would).</summary>
        public static string ZoneOf(FightUiMove entry) => ZoneFor(entry.Zones, entry.PlaceY > 0.25 ? "head" : entry.PlaceY < -0.55 ? "legs" : "body");

        /// <summary>logic.js fightUiButtons: the kinds of blow a style has, in FIGHT_UI.groups' order (straight, side, down, rising, low, push), empty ones left out, each with its moves.</summary>
        public static List<FightUiGroup> Buttons(List<FightUiMove> moves)
        {
            string[] order = { "straight", "side", "down", "rising", "low", "push" };
            var groups = new List<FightUiGroup>();
            for (int g = 0; g < order.Length; g++)
            {
                var group = new FightUiGroup { Group = order[g], Moves = new List<FightUiMove>() };
                for (int i = 0; i < moves.Count; i++) if (moves[i].Group == order[g]) group.Moves.Add(moves[i]);
                if (group.Moves.Count > 0) groups.Add(group);
            }
            return groups;
        }

        // logic.js FIGHT_UI.want: how badly each kind of blow answers a tap on a part of him (0 the kind asked), for the middle and for a side.
        private static double Want(string zone, bool side, string group)
        {
            switch (zone)
            {
                case "head":
                    if (!side) return group == "down" ? 0 : group == "straight" ? 0.7 : group == "side" ? 1 : group == "rising" ? 1.4 : group == "push" ? 2 : group == "low" ? 2.5 : 2;
                    return group == "down" ? 0 : group == "side" ? 0.15 : group == "rising" ? 0.9 : group == "straight" ? 1.4 : group == "push" ? 2.5 : group == "low" ? 2.5 : 2;
                case "legs":
                    if (!side) return group == "low" ? 0 : group == "straight" ? 0.6 : group == "side" ? 0.8 : group == "rising" ? 1 : group == "down" ? 1.5 : group == "push" ? 1.5 : 2;
                    return group == "low" ? 0 : group == "side" ? 0.3 : group == "rising" ? 1 : group == "straight" ? 1.4 : group == "down" ? 1.5 : group == "push" ? 1.5 : 2;
                default:
                    if (!side) return group == "straight" ? 0 : group == "push" ? 0.9 : group == "rising" ? 1.1 : group == "side" ? 1.2 : group == "down" ? 1.2 : group == "low" ? 2 : 2;
                    return group == "side" ? 0 : group == "down" ? 0.35 : group == "rising" ? 0.6 : group == "low" ? 1.4 : group == "straight" ? 1.8 : group == "push" ? 2.5 : 2;
            }
        }

        private static double ZoneHeight(string zone) => zone == "head" ? 0.55 : zone == "legs" ? -0.75 : 0;

        /// <summary>logic.js fightUiZone: the zone a move goes at: the one wanted if it can, else the body, else its first.</summary>
        private static string ZoneFor(string[] zones, string wanted)
        {
            if (Has(zones, wanted)) return wanted;
            return Has(zones, "body") ? "body" : zones != null && zones.Length > 0 ? zones[0] : null;
        }

        /// <summary>
        /// logic.js fightUiTarget: the move a tap on <paramref name="zone"/> of him, on a <paramref name="side"/> of him (his frame: +1 his +z, -1 his -z,
        /// 0 the middle; the page multiplies the screen's side by the view's sign, HostPad does the same), throws. <paramref name="strikes"/> are the
        /// style's strikes (Moves, kind strike only). A quick second ask (<paramref name="again"/> > 0) takes the next. Null if there is none.
        /// </summary>
        public static FightUiPick Target(List<FightUiMove> strikes, string zone, double side, int again)
        {
            int n = strikes.Count;
            if (n == 0) return null;
            var fit = new double[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                FightUiMove e = strikes[i];
                double from = e.Side;
                double sideCost = side != 0 ? (from == side ? 0 : from == 0 ? MiddleForSide : WrongSide) : (from == 0 ? 0 : OffMiddle);
                double near = JsMath.Hypot(e.PlaceX - side * ZoneSide, e.PlaceY - ZoneHeight(zone)) * 0.05;
                fit[i] = (Has(e.Zones, zone) ? 0 : NoReach) + sideCost + Want(zone, side != 0, e.Group) + near;
                order[i] = i;
            }
            // (a stable sort by fit, as Array.prototype.sort is)
            for (int i = 1; i < n; i++)
            {
                int held = order[i];
                int j = i - 1;
                while (j >= 0 && fit[order[j]] > fit[held])
                {
                    order[j + 1] = order[j];
                    j -= 1;
                }
                order[j + 1] = held;
            }
            // (the pool: the best's fellows, of its side and nearly as good, if more than one; else all)
            double bestFit = fit[order[0]];
            double bestSide = strikes[order[0]].Side;
            var pool = new List<int>();
            for (int i = 0; i < n; i++) if (strikes[order[i]].Side == bestSide && fit[order[i]] - bestFit <= 0.7) pool.Add(order[i]);
            if (pool.Count <= 1)
            {
                pool.Clear();
                for (int i = 0; i < n; i++) pool.Add(order[i]);
            }
            int pick = again;
            int within = pool.Count < 3 ? pool.Count : 3;
            FightUiMove chosen = strikes[pool[pick % within]];
            return new FightUiPick { Move = chosen.Move, Zone = ZoneFor(chosen.Zones, zone) };
        }

        /// <summary>
        /// target.js fightUiPlaceOnHim: where on his figure a tap at <paramref name="at"/> (px, y down) lands, from his head, neck, hips and two feet on the
        /// screen (each [x, y] px): the zone and the side of the screen (-1 left, 1 right, 0 the middle), or null if the tap is off him.
        /// </summary>
        public static FightUiPlace PlaceOnHim(double[] at, double[] head, double[] neck, double[] hips, double[] footLeft, double[] footRight)
        {
            double foot = Js.Max(footLeft[1], footRight[1]);
            double tall = Js.Max(LeastTall, foot - head[1]);
            double x = at[0], y = at[1];
            if (y < head[1] - tall * Above || y > foot + tall * Below || Math.Abs(x - hips[0]) > tall * Aside) return null;
            string zone = y < neck[1] + tall * 0.02 ? "head" : y < hips[1] + tall * 0.04 ? "body" : "legs";
            double across = x - (zone == "head" ? head[0] : hips[0]);
            double reach = zone == "head" ? MiddleHead : zone == "body" ? MiddleBody : MiddleLegs;
            bool middle = Math.Abs(across) < tall * reach || (zone == "head" && y < head[1] - tall * Crown);
            return new FightUiPlace { Zone = zone, Side = middle ? 0 : across < 0 ? -1 : 1 };
        }
    }
}
