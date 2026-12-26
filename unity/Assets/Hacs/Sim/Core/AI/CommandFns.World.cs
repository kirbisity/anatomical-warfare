// src/command.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line, in the source's order. Tables:
// d.Command (COMMAND). Waiting: shapedPlace, frontOf and inTheWay read an order (world.commands' entries: `kind`, `places`, `heading`, `at`,
// `dir`, `final`), which no census type holds yet (needs/c8b.md).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class CommandFns
    {
        // ---- command.js:241 commandAt ----------------------------------------------------------------------------------------------------

        /// <summary>His hips on the floor (x, z).</summary>
        public static double[] CommandAt(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        // ---- command.js:571 recordStartPlaces, :596 startPlaces ------------------------------------------------------------------------------

        /// <summary>
        /// Each side's men's places as drawn up (world.startPlaces[corner][id]: ahead toward the enemy's middle, and across to its left), so a
        /// rally can stand them so again.
        /// </summary>
        public static void RecordStartPlaces(World world)
        {
            world.StartPlaces = new OrderedMap<string, OrderedMap<string, double[]>>(jsObjectKeys: true);
            string[] corners = { "red", "blue" };
            for (int c = 0; c < corners.Length; c++)
            {
                string corner = corners[c];
                var men = new List<Fighter>();
                var foes = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) men.Add(world.Fighters[i]);
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner != corner) foes.Add(world.Fighters[i]);
                if (men.Count == 0) continue;
                double[] here = Middle(men);
                double[] toward = foes.Count > 0 ? Middle(foes) : new[] { here[0] + 1, here[1] };
                double length = JsMath.Hypot(toward[0] - here[0], toward[1] - here[1]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                double[] ahead = { (toward[0] - here[0]) / length, (toward[1] - here[1]) / length };
                double[] left = { -ahead[1], ahead[0] };
                // (Object.fromEntries keyed by id: the ids are the men's indices, so the object's own order, ascending, is theirs.)
                var places = new OrderedMap<string, double[]>(jsObjectKeys: true);
                for (int i = 0; i < men.Count; i++)
                {
                    double[] at = CommandAt(men[i]);
                    double[] offset = { at[0] - here[0], at[1] - here[1] };
                    places[Js.NumberToString(men[i].Id)] = new[] { offset[0] * ahead[0] + offset[1] * ahead[1], offset[0] * left[0] + offset[1] * left[1] };
                }
                world.StartPlaces[corner] = places;
            }
        }

        /// <summary>`middle(list)`: the mean of the men's hips, x and z each summed in order and divided.</summary>
        private static double[] Middle(List<Fighter> list)
        {
            double x = 0;
            for (int i = 0; i < list.Count; i++) x = x + CommandAt(list[i])[0];
            double z = 0;
            for (int i = 0; i < list.Count; i++) z = z + CommandAt(list[i])[1];
            return new[] { x / list.Count, z / list.Count };
        }

        /// <summary>
        /// The men's start places (recordStartPlaces) laid about `by` facing `way`: id -> (x, z), only for men with a start place.
        /// </summary>
        public static OrderedMap<string, double[]> StartPlaces(World world, Fighter by, double[] way, List<Fighter> men, double[] about = null)
        {
            OrderedMap<string, double[]> layout = null;
            if (world.StartPlaces != null) world.StartPlaces.TryGetValue(by.Corner, out layout);
            double[] own = layout != null && layout.TryGetValue(Js.NumberToString(by.Id), out double[] mine) ? mine : new double[] { 0, 0 };
            double[] at = about ?? CommandAt(by);
            double[] left = { -way[1], way[0] };
            var places = new OrderedMap<string, double[]>(jsObjectKeys: true);
            for (int i = 0; i < men.Count; i++)
            {
                Fighter fighter = men[i];
                if (layout == null || !layout.TryGetValue(Js.NumberToString(fighter.Id), out double[] start) || start == null) continue;
                places[Js.NumberToString(fighter.Id)] = new[]
                {
                    at[0] + way[0] * (start[0] - own[0]) + left[0] * (start[1] - own[1]),
                    at[1] + way[1] * (start[0] - own[0]) + left[1] * (start[1] - own[1]),
                };
            }
            return places;
        }

        // ---- command.js:800 enemyLine, :807 wayToEnemy, :930 shutBehind, :967 inStateToHear --------------------------------------------------

        /// <summary>The enemy standing and in the fight (not grey, not crawling, not fled): its men on foot if it has any.</summary>
        public static List<Fighter> EnemyLine(World world, string corner)
        {
            var foes = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner != corner && other.Corner != "grey" && other.State == "up" && other.Crawling != true && other.Fled != true) foes.Add(other);
            }
            var foot = new List<Fighter>();
            for (int i = 0; i < foes.Count; i++) if (foes[i].Mount == null) foot.Add(foes[i]);
            return foot.Count > 0 ? foot : foes;
        }

        /// <summary>The way (unit x, z) from `from` to the middle of the enemy's line, or null with none or none apart.</summary>
        public static double[] WayToEnemy(World world, string corner, double[] from)
        {
            List<Fighter> line = EnemyLine(world, corner);
            var points = new List<double[]>();
            for (int i = 0; i < line.Count; i++) points.Add(CommandAt(line[i]));
            double[] middle = MeanOf(points);
            if (middle == null) return null;
            double length = CommandApart(middle, from);
            return length > 1e-6 ? new[] { (middle[0] - from[0]) / length, (middle[1] - from[1]) / length } : null;
        }

        /// <summary>Whether a march back from `place` along `heading` is shut (COMMAND.march.look): the floor's edge, closed ground, or works in the way.</summary>
        public static bool ShutBehind(AiData d, World world, double[] place, double[] heading)
        {
            var spec = d.Command.Command.March;
            double[] to = { place[0] - heading[0] * spec.Look, place[1] - heading[1] * spec.Look };
            Arena arena = world.Arena;
            if (arena != null && (Math.Abs(to[0]) > arena.HalfX - spec.Edge || Math.Abs(to[1]) > arena.HalfZ - spec.Edge)) return true;
            GroundPlan plan = GroundPlanFns.GroundPlanOf(world);
            if (plan != null && !GroundPlanFns.GroundOpen(plan, to[0], to[1])) return true;
            return arena?.Works != null && FieldWorks.WalkingDistance(world, place, to) > spec.Look + spec.Slack;
        }

        /// <summary>Whether he can hear and obey an order: standing, unbroken, not crawling, not fled, not mounted.</summary>
        public static bool InStateToHear(Fighter fighter) => fighter.State == "up" && fighter.Panicked != true && fighter.Crawling != true && fighter.Fled != true && fighter.Mount == null;

        // ---- command.js:1014 withinReach, :1130 goToPlace ---------------------------------------------------------------------------------

        /// <summary>Whether `other`, standing, is within both their reaches and `engage` (COMMAND.engage) of him.</summary>
        public static bool WithinReach(AiData d, Fighter fighter, Fighter other, double? engage = null) =>
            other.State == "up" && CommandApart(CommandAt(fighter), CommandAt(other)) < Wounding.ReachOf(fighter) + Wounding.ReachOf(other) + (engage ?? d.Command.Command.Engage);

        /// <summary>He goes to `place` (x, z): walking or running to it from afar (goTo), stepping into it facing his man near it, still in it.</summary>
        public static void GoToPlace(AiData d, Fighter fighter, double[] place, Fighter opponent)
        {
            var spec = d.Command.Command;
            double[] me = CommandAt(fighter);
            double[] offset = { place[0] - me[0], place[1] - me[1] };
            double distance = JsMath.Hypot(offset[0], offset[1]);
            fighter.Running = false;
            fighter.JsSet("running");
            if (distance < spec.Arrive)
            {
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 0;
                fighter.JsSet("move");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return;
            }
            if (distance > spec.TurnFrom || opponent == null)
            {
                fighter.GoTo = new[] { place[0], 0, place[1] };
                fighter.JsSet("goTo");
                fighter.Move = 1;
                fighter.JsSet("move");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                fighter.Running = distance > spec.RunFrom;
                fighter.JsSet("running");
                return;
            }
            StepTo(d, fighter, place, opponent);
        }

        /// <summary>goToPlace's last steps: he steps to `place` with his face to his man.</summary>
        private static void StepTo(AiData d, Fighter fighter, double[] place, Fighter opponent)
        {
            var spec = d.Command.Command;
            double[] me = CommandAt(fighter);
            double[] offset = { place[0] - me[0], place[1] - me[1] };
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            double[] him = CommandAt(opponent);
            double[] line = { him[0] - me[0], him[1] - me[1] };
            double length = JsMath.Hypot(line[0], line[1]);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double[] forward = { line[0] / length, line[1] / length };
            double[] left = { -forward[1], forward[0] };
            fighter.Move = Js.Max(-1, Js.Min(1, (offset[0] * forward[0] + offset[1] * forward[1]) / spec.Steer));
            fighter.JsSet("move");
            fighter.Strafe = Js.Max(-1, Js.Min(1, (offset[0] * left[0] + offset[1] * left[1]) / spec.Steer));
            fighter.JsSet("strafe");
        }
    }
}
