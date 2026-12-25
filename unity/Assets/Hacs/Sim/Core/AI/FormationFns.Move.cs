// src/formation.js's two moves of the think's preamble (slice C8b6, A10): moveFormations (formation.js:212), each formation once a step, and
// moveWings (:577), the held wings of horse released; line for line in the source's order, over FormationFns.World.cs's helpers. A wing's
// `byOrder` (fighter.wing.byOrder, set by command.js orderHorse) and the horse's order (world.groupCommands[corner].horse) are the census'
// since CENSUS-3 (charge:final, orders:arms).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class FormationFns
    {
        // ---- formation.js:212 moveFormations -------------------------------------------------------------------------------------------

        /// <summary>
        /// formation.js:212 moveFormations: each formation, once a step: the gap to the enemy (the nearest man on foot along its way forward,
        /// else his nearest rider; a square's from its outer ring), the anchor up toward him (or held), the front rank marked, the testudo
        /// closed or opened, and every DRILL `reviewEvery` s its places reviewed (closeRanks and the reliefs). `hurt`: ai.js hurtShare.
        /// </summary>
        public static void MoveFormations(AiData d, World world, double dt, Func<Fighter, double> hurt = null)
        {
            if (hurt == null) hurt = fighter => 0;
            DrillTable spec = d.Formation.Drill;
            if (world.Formations == null) return;   // (`Object.entries(world.formations ?? {})`)
            var corners = new List<string>();
            world.Formations.KeysInto(corners);
            for (int c = 0; c < corners.Count; c++)
            {
                string corner = corners[c];
                Formation formation = world.Formations[corner];
                var members = new List<Fighter>();
                for (int i = 0; i < formation.Members.Length; i++) members.Add(world.Fighters[(int)formation.Members[i]]);
                var standing = new List<Fighter>();
                for (int i = 0; i < members.Count; i++) if (Holding(members[i])) standing.Add(members[i]);
                if (standing.Count == 0) continue;
                double front = double.NegativeInfinity;
                for (int i = 0; i < standing.Count; i++) front = Js.Max(front, standing[i].Slot.Ahead);
                // Their nearest man on foot, along our way forward from the anchor (their horse is not the line we are closing on);
                // an army all of horse, their nearest rider: that is the enemy the ranks face.
                double theirs = double.PositiveInfinity;
                double nearest = double.PositiveInfinity;
                SlotsMiddleOf middle = formation.Drill.Square == true ? SlotsMiddle(formation, standing) : null;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool mounted = pass == 1;
                    for (int i = 0; i < world.Fighters.Count; i++)
                    {
                        Fighter other = world.Fighters[i];
                        if (other.Corner == corner || (other.Mount != null) != mounted || !Fighting(other)) continue;
                        double[] position = At(other);
                        theirs = Js.Min(theirs, Dot(new[] { position[0] - formation.Anchor[0], position[1] - formation.Anchor[1] }, formation.Forward));
                        if (middle != null) nearest = Js.Min(nearest, JsMath.Hypot(position[0] - middle.At[0], position[1] - middle.At[1]) - middle.Radius);
                    }
                    if (theirs < double.PositiveInfinity) break;
                }
                if (theirs == double.PositiveInfinity) continue;
                // A square has no front: the gap is from its outer ring to the nearest of them, whichever way.
                double gap = middle != null ? nearest : theirs - front;
                // How near the enemy could come to our front on his feet: across open ground the gap; behind the arena's works, the way round.
                formation.ReachGap = world.Arena?.Works != null ? WalkingGap(world, corner, formation, front) : gap;
                // Its shooters behind a rank of its own hand-to-hand men: screened, while the men before them hold the enemy off.
                double shotFront = double.NegativeInfinity;
                for (int i = 0; i < standing.Count; i++) if (Shoots(standing[i])) shotFront = Js.Max(shotFront, standing[i].Slot.Ahead);
                formation.Screened = shotFront > double.NegativeInfinity && shotFront < front - spec.FrontDepth;
                // A squad's guns are given the word to fire (DRILL.volley) once the enemy is that near on his feet; it stands.
                if (formation.Drill.Squad == true && formation.VolleyAt == null && formation.ReachGap <= spec.Volley.At) formation.VolleyAt = world.Time;
                double lag = 0;
                for (int i = 0; i < standing.Count; i++)
                {
                    Fighter fighter = standing[i];
                    double[] slot = SlotAt(formation, fighter.Slot);
                    double[] position = At(fighter);
                    lag += JsMath.Hypot(position[0] - slot[0], position[1] - slot[1]) / standing.Count;
                }
                formation.Lag = lag;
                // (`formation.drill.charge && gap < formation.drill.charge`: only its truth is used.)
                double charge = formation.Drill.Charge ?? double.NaN;
                bool charging = charge != 0 && !double.IsNaN(charge) && gap < charge;
                // The testudo while they come on under the missiles, opened for the charge (or at contact).
                formation.Testudo = formation.Drill.Testudo == true && !charging && gap > spec.Contact;
                double closeTo = formation.Testudo == true ? spec.Testudo.Close : 1;
                formation.Close = (formation.Close ?? 1) + (closeTo - (formation.Close ?? 1)) * Js.Min(1, spec.Testudo.Ease * dt);
                if (formation.Drill.Advance && gap > spec.Contact && (charging || lag < spec.Dressed))
                {
                    double pace = charging ? spec.ChargePace : formation.Testudo == true ? spec.Testudo.Pace : spec.Pace;
                    double step = Js.Min(pace * dt, gap - spec.Contact);
                    formation.Anchor = new[] { formation.Anchor[0] + formation.Forward[0] * step, formation.Anchor[1] + formation.Forward[1] * step };
                }
                formation.Gap = gap;
                for (int i = 0; i < members.Count; i++)
                {
                    Fighter fighter = members[i];
                    // A square's front rank is its outer ring, facing out every way.
                    fighter.InFront = Holding(fighter) && (middle != null ? RingOf(formation, fighter.Slot) >= middle.Ring - spec.FrontDepth : fighter.Slot.Ahead >= front - spec.FrontDepth);
                    // In the testudo: the front rank's shields a wall, the rest a roof. (Else his own: held up at a wall's ladder.)
                    fighter.ShieldPose = formation.Testudo == true && fighter.Shield != null ? (fighter.InFront == true ? "wall" : "roof") : fighter.LadderQueue?.Cover ?? null;
                    fighter.JsSet("shieldPose");
                }
                formation.Review -= dt;
                if (formation.Review > 0) continue;
                formation.Review = spec.ReviewEvery;
                CloseRanks(d, world, members);
                // A squad's drill has its guns fall back through it and its wounded relieved.
                if (formation.Drill.Squad == true) RetireShooters(d, members, formation);
                RelieveShooters(d, world, members, formation);
                if (formation.Drill.Squad == true) RelieveWounded(d, world, members, hurt);
                RelieveSpent(d, world, members, hurt);
            }
        }

        // ---- formation.js:577 moveWings --------------------------------------------------------------------------------------------------

        /// <summary>`fighter.wing.byOrder` (command.js orderHorse): truthy.</summary>
        internal static bool WingByOrderOf(Wing wing) => wing.ByOrder == true;

        /// <summary>
        /// formation.js:577 moveWings: every WINGS `reviewEvery` s, the held riders released when the foot lines have closed (to WINGS release
        /// m) or time is up, and any one of them at once if an enemy horseman is near him or he is struck; none left held, no wings.
        /// </summary>
        public static void MoveWings(AiData d, World world, double dt)
        {
            Wings wings = world.Wings;
            if (wings == null) return;
            wings.Review -= dt;
            if (wings.Review > 0) return;
            wings.Review = d.Formation.Wings.ReviewEvery;
            var held = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Wing != null && fighter.Wing.Held && fighter.Mount != null && fighter.State == "up") held.Add(fighter);
            }
            if (held.Count == 0)
            {
                world.Wings = null;
                world.JsSet("wings");
                return;
            }
            // The foot lines' fronts, along x (red stands at -x): how far apart their first men are.
            double red = double.NegativeInfinity;
            double blue = double.PositiveInfinity;
            // (A side with no men on foot has no line for its wing to wait for: it stood there till its time was up, 25 s, the whole of a small fight. A man of it knocked down is still of the line.)
            bool redFoot = false, blueFoot = false;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Mount != null || fighter.State == "out") continue;
                redFoot |= fighter.Corner == "red";
                blueFoot |= fighter.Corner == "blue";
                if (!Fighting(fighter)) continue;
                double x = At(fighter)[0];
                if (fighter.Corner == "red") red = Js.Max(red, x);
                else if (fighter.Corner == "blue") blue = Js.Min(blue, x);
            }
            bool closed = blue - red <= wings.Release;
            bool late = world.Time >= wings.By;
            for (int h = 0; h < held.Count; h++)
            {
                Fighter fighter = held[h];
                Horse horse = fighter.Mount;
                bool near = false;
                for (int i = 0; i < world.Fighters.Count && !near; i++)
                {
                    Fighter other = world.Fighters[i];
                    near = other.Mount != null && other.Corner != fighter.Corner && other.State == "up" && JsMath.Hypot(other.Mount.At[0] - horse.At[0], other.Mount.At[1] - horse.At[1]) < d.Formation.Wings.Alarm;
                }
                bool struck = false;
                for (int i = 0; i < fighter.HitAt.Length && !struck; i++) struck = fighter.HitAt[i] > world.Time - 1;
                // Reined in by his general's Hold (command.js horseHeld): only an enemy upon him lets him go.
                GroupCommand arms = null;
                if (WingByOrderOf(fighter.Wing) && world.GroupCommands != null && fighter.Corner != null) world.GroupCommands.TryGetValue(fighter.Corner, out arms);
                Command side = null;
                if (WingByOrderOf(fighter.Wing) && world.Commands != null && fighter.Corner != null) world.Commands.TryGetValue(fighter.Corner, out side);
                if (WingByOrderOf(fighter.Wing) && (arms?.Horse ?? side)?.Kind == "hold")
                {
                    if (near || struck) fighter.Wing.Held = false;
                    continue;
                }
                // (Unity's own: held by an order alone (the side has no wing waiting on a time of its own) and the order stands no more, its giver fallen: he is let go. He sat
                // his horse on the spot till the battle's end, waiting for lines to close that the wing's own rule never measures for him.)
                if (WingByOrderOf(fighter.Wing) && wings.Ordered == true) { fighter.Wing.Held = false; continue; }
                if (closed || late || near || struck || !(fighter.Corner == "red" ? redFoot : blueFoot)) fighter.Wing.Held = false;
            }
        }
    }
}
