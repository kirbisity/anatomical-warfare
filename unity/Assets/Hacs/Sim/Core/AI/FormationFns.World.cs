// src/formation.js's world-bound functions that today's engine types carry (slice C8b part 1), line for line, in the source's order: a
// formation's slots, its volleys and its reliefs. Tables: d.Formation (DRILL), world.Tables. Waiting: formUp and placeWings, whose arguments
// are createWorld's level orders (`formation[corner]`: drill, facing, wings, front), a type C7.1 (createWorld) brings; and volleyDue's first
// volley, which starts `rank: null` where the census types Volley.Rank as a number (needs/c8b.md): it throws NotPorted there.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>formation.js slotsMiddle's result: the middle of the men standing, how many ranks it spans out to, and that in metres.</summary>
    public sealed class SlotsMiddleOf
    {
        public double[] At;
        public double Ring;
        public double Radius;
    }

    public static partial class FormationFns
    {
        // ---- formation.js:200 slotAt -----------------------------------------------------------------------------------------------------

        /// <summary>A slot's place on the floor (x, z): `ahead` along the formation's forward, `across` to its left, closed up by `close`.</summary>
        public static double[] SlotAt(Formation formation, double ahead, double across)
        {
            double close = formation.Close ?? 1;
            return new[]
            {
                formation.Anchor[0] + (formation.Forward[0] * ahead + formation.Left[0] * across) * close,
                formation.Anchor[1] + (formation.Forward[1] * ahead + formation.Left[1] * across) * close,
            };
        }

        public static double[] SlotAt(Formation formation, Slot slot) => SlotAt(formation, slot.Ahead, slot.Across);

        // ---- formation.js:290 slotsMiddle, :301 ringOf, :307 walkingGap ---------------------------------------------------------------------

        /// <summary>The middle of the slots of the men standing (formation.middle, kept), and how far out the ranks go from it.</summary>
        public static SlotsMiddleOf SlotsMiddle(Formation formation, List<Fighter> standing)
        {
            var slots = new List<Slot>();
            if (standing.Count > 0) for (int i = 0; i < standing.Count; i++) slots.Add(standing[i].Slot);
            else slots.Add(new Slot { Ahead = 0, Across = 0 });
            double maxAhead = double.NegativeInfinity, minAhead = double.PositiveInfinity, maxAcross = double.NegativeInfinity, minAcross = double.PositiveInfinity;
            for (int i = 0; i < slots.Count; i++) maxAhead = Js.Max(maxAhead, slots[i].Ahead);
            for (int i = 0; i < slots.Count; i++) minAhead = Js.Min(minAhead, slots[i].Ahead);
            double ahead = (maxAhead + minAhead) / 2;
            for (int i = 0; i < slots.Count; i++) maxAcross = Js.Max(maxAcross, slots[i].Across);
            for (int i = 0; i < slots.Count; i++) minAcross = Js.Min(minAcross, slots[i].Across);
            double across = (maxAcross + minAcross) / 2;
            formation.Middle = new Middle { Ahead = ahead, Across = across };
            double[] centre = SlotAt(formation, formation.Middle.Ahead, formation.Middle.Across);
            double ring = double.NegativeInfinity;
            for (int i = 0; i < slots.Count; i++) ring = Js.Max(ring, RingOf(formation, slots[i]));
            return new SlotsMiddleOf { At = centre, Ring = ring, Radius = ring * (formation.Close ?? 1) };
        }

        /// <summary>Which ring out from the formation's middle a slot stands in (the larger of its offsets ahead and across).</summary>
        public static double RingOf(Formation formation, Slot slot)
        {
            double middleAhead = formation.Middle?.Ahead ?? 0;
            double middleAcross = formation.Middle?.Across ?? 0;
            return Js.Max(Math.Abs(slot.Ahead - middleAhead), Math.Abs(slot.Across - middleAcross));
        }

        /// <summary>
        /// The walking distance from the formation's front (`front` m ahead of its anchor) to the nearest enemy on foot in the fight (negative
        /// for one already past it), the ground's works walked round (fieldworks.js walkingDistance).
        /// </summary>
        public static double WalkingGap(World world, string corner, Formation formation, double front)
        {
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == corner || other.Mount != null || !Fighting(other)) continue;
                double[] position = At(other);
                double along = Dot(new[] { position[0] - formation.Anchor[0], position[1] - formation.Anchor[1] }, formation.Forward);
                double toFront = along - front;
                if (toFront > nearest + 4) continue;
                double[] onLine = { position[0] - formation.Forward[0] * toFront, position[1] - formation.Forward[1] * toFront };
                double sign = toFront != 0 && !double.IsNaN(toFront) ? toFront : 1;
                nearest = Js.Min(nearest, FieldWorks.WalkingDistance(world, position, onLine) * Js.Sign(sign));
            }
            return nearest;
        }

        // ---- formation.js:322 shoots, :328 shotRanks, :348 volleyDue, :367 volleyCalled ---------------------------------------------------

        /// <summary>Whether he shoots: a gun or a bow in hand, not a thrown weapon.</summary>
        public static bool Shoots(Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            return weapon != null && weapon.Held && (weapon.Spec.Shot != null || weapon.Spec.Ranged == true) && !(weapon.Spec.Shot?.Thrown == true);
        }

        /// <summary>The ranks of a formation's gunners, foremost first: their slots' `ahead`, one rank per DRILL.rank of depth.</summary>
        public static List<double> ShotRanks(AiData d, World world, Formation formation)
        {
            var aheads = new List<double>();
            for (int i = 0; i < formation.Members.Length; i++)
            {
                Fighter man = world.Fighters[(int)formation.Members[i]];
                if (man.Weapon?.Spec.Shot != null) aheads.Add(man.Slot.Ahead);
            }
            Js.StableSort(aheads, (a, b) => b - a);
            var ranks = new List<double>();
            for (int i = 0; i < aheads.Count; i++)
                if (ranks.Count == 0 || ranks[ranks.Count - 1] - aheads[i] > d.Formation.Drill.Rank) ranks.Add(aheads[i]);
            return ranks;
        }

        /// <summary>rankOf (:336) over the volley's kept ranks.</summary>
        private static int RankOf(double[] ranks, Slot slot)
        {
            int best = 0;
            for (int index = 1; index < ranks.Length; index += 1) if (Math.Abs(ranks[index] - slot.Ahead) < Math.Abs(ranks[best] - slot.Ahead)) best = index;
            return best;
        }

        /// <summary>
        /// Whether his rank fires now (DRILL.volleyWindow): a volley opens when the last has had its reload's share of time per rank, and the rank
        /// nearest his slot is its rank. A man not drilled to volleys fires when ready.
        /// </summary>
        public static bool VolleyDue(AiData d, World world, Formation formation, Fighter fighter)
        {
            WeaponShot shot = fighter.Weapon?.Spec.Shot;
            if (shot == null || formation.Drill.AtWill == true || (formation.Drill.Squad == true && fighter.InFront == true)) return true;
            // (formation.js:349 `formation.volley ??= { opened: -Infinity, rank: null, ranks: null }`: Volley.rank is the census' double? since
            // shape-overrides typed it (needs/c8b.md); B10a swapped the stand-in for the line.)
            if (formation.Volley == null) formation.Volley = new Volley { Opened = double.NegativeInfinity, Rank = null, Ranks = null };
            Volley volley = formation.Volley;
            if (volley.Ranks == null) volley.Ranks = ShotRanks(d, world, formation).ToArray();
            int rank = RankOf(volley.Ranks, fighter.Slot);
            if (world.Time < volley.Opened + d.Formation.Drill.VolleyWindow) return rank == volley.Rank;
            if (world.Time < volley.Opened + shot.ReloadSeconds / Js.Max(1, volley.Ranks.Length)) return false;
            volley.Opened = world.Time;
            volley.Rank = rank;
            return true;
        }

        /// <summary>Whether a volley held for (drill `holdFire`) has been called for his rank, within its window.</summary>
        public static bool VolleyCalled(AiData d, World world, Formation formation, Fighter fighter)
        {
            Volley volley = formation.Volley;
            if (formation.Drill.HoldFire != true || volley?.Ranks == null || world.Time >= volley.Opened + d.Formation.Drill.VolleyWindow) return false;
            return RankOf(volley.Ranks, fighter.Slot) == volley.Rank;
        }

        // ---- formation.js:379 retireShooters, :395 relieveWounded, :406 relieveSpent, :418 behindInFile -----------------------------------

        /// <summary>The gunners in front step back behind the hand-to-hand men as the enemy comes within DRILL.retireAt.</summary>
        public static void RetireShooters(AiData d, List<Fighter> members, Formation formation)
        {
            var drill = d.Formation.Drill;
            if (formation.Gap >= drill.RetireAt) return;
            var standing = new List<Fighter>();
            for (int i = 0; i < members.Count; i++) if (Holding(members[i])) standing.Add(members[i]);
            var fighters = new List<Fighter>();
            for (int i = 0; i < standing.Count; i++) if (!Shoots(standing[i])) fighters.Add(standing[i]);
            if (fighters.Count == 0) return;
            double foremost = double.NegativeInfinity;
            for (int i = 0; i < fighters.Count; i++) foremost = Js.Max(foremost, fighters[i].Slot.Ahead);
            double rearmost = double.PositiveInfinity;
            for (int i = 0; i < fighters.Count; i++) rearmost = Js.Min(rearmost, fighters[i].Slot.Ahead);
            for (int i = 0; i < standing.Count; i++)
            {
                Fighter fighter = standing[i];
                if (Shoots(fighter) && fighter.Slot.Ahead > foremost - drill.FrontDepth) fighter.Slot = new Slot { Ahead = rearmost - drill.RetireBehind, Across = fighter.Slot.Across };
            }
        }

        /// <summary>A wounded man in front (`hurt` past DRILL.woundedAt) changes places with a fresh one behind him in his file.</summary>
        public static void RelieveWounded(AiData d, World world, List<Fighter> members, Func<Fighter, double> hurt)
        {
            var drill = d.Formation.Drill;
            for (int i = 0; i < members.Count; i++)
            {
                Fighter fighter = members[i];
                if (fighter.InFront != true || !Fighting(fighter) || fighter.Panicked == true || hurt(fighter) < drill.WoundedAt) continue;
                Fighter fresh = BehindInFile(d, members, fighter.Slot, (other) => Fighting(other) && other.Panicked != true && other.Weapon != null && other.Weapon.Held && !Shoots(other) && hurt(other) < drill.FreshBelow);
                if (fresh == null) continue;
                SwapSlots(fighter, fresh);
                fighter.RelievedAt = world.Time;
            }
        }

        /// <summary>A spent man in front (DRILL.spentBelow, more in the heat) changes places with a fresh one behind him in his file.</summary>
        public static void RelieveSpent(AiData d, World world, List<Fighter> members, Func<Fighter, double> hurt)
        {
            var drill = d.Formation.Drill;
            Config config = world.Tables.Config;
            for (int i = 0; i < members.Count; i++)
            {
                Fighter fighter = members[i];
                if (fighter.InFront != true || fighter.Player == true || !Fighting(fighter) || fighter.Panicked == true || Shoots(fighter) || fighter.Body.Gear.Machine) continue;
                if (fighter.Stamina >= drill.SpentBelow + drill.SpentHot * HeatFns.HeatStrain(config, fighter)) continue;
                Fighter fresh = BehindInFile(d, members, fighter.Slot, (other) => Fighting(other) && other.Player != true && other.Panicked != true && other.Weapon != null && other.Weapon.Held && !Shoots(other) && other.Stamina >= drill.FreshAbove && hurt(other) < drill.WoundedAt);
                if (fresh == null) continue;
                SwapSlots(fighter, fresh);
                fighter.RelievedAt = world.Time;
            }
        }

        /// <summary>The nearest man behind `slot` in its file (DRILL.file across) still in his place, whom `accept` takes, or null.</summary>
        public static Fighter BehindInFile(AiData d, List<Fighter> members, Slot slot, Func<Fighter, bool> accept = null)
        {
            Fighter best = null;
            for (int i = 0; i < members.Count; i++)
            {
                Fighter fighter = members[i];
                if (!Holding(fighter) || fighter.Slot.Ahead >= slot.Ahead - 1e-6) continue;
                if (Math.Abs(fighter.Slot.Across - slot.Across) > d.Formation.Drill.File || (accept != null && !accept(fighter))) continue;
                if (best == null || fighter.Slot.Ahead > best.Slot.Ahead) best = fighter;
            }
            return best;
        }

        // ---- formation.js:432 fallIn, :439 aheadInFile, :444 swapSlots, :454 closeRanks, :469 relieveShooters ------------------------------

        /// <summary>A gunner with his sword out falls in at the hand-to-hand men's front (formation.handFront).</summary>
        public static void FallIn(World world, Fighter fighter, Formation formation)
        {
            if (formation.HandFront == null || fighter.Slot == null) return;
            fighter.Slot = new Slot { Ahead = formation.HandFront.Value, Across = fighter.Slot.Across };
            fighter.FellIn = JsValue.Of(world.Time);
        }

        /// <summary>Whether a man still in his place stands ahead of `slot` in its file, whom `accept` takes.</summary>
        public static bool AheadInFile(AiData d, List<Fighter> members, Slot slot, Func<Fighter, bool> accept = null)
        {
            for (int i = 0; i < members.Count; i++)
            {
                Fighter fighter = members[i];
                if (Holding(fighter) && fighter.Slot.Ahead > slot.Ahead + 1e-6 && Math.Abs(fighter.Slot.Across - slot.Across) <= d.Formation.Drill.File && (accept == null || accept(fighter))) return true;
            }
            return false;
        }

        /// <summary>Two men change slots.</summary>
        public static void SwapSlots(Fighter a, Fighter b)
        {
            Slot slot = a.Slot;
            a.Slot = b.Slot;
            b.Slot = slot;
        }

        /// <summary>The ranks close up: each fallen man's slot, foremost first, to the man behind him in his file.</summary>
        public static void CloseRanks(AiData d, World world, List<Fighter> members)
        {
            var fallen = new List<Fighter>();
            for (int i = 0; i < members.Count; i++) if (!Holding(members[i])) fallen.Add(members[i]);
            Js.StableSort(fallen, (a, b) => b.Slot.Ahead - a.Slot.Ahead);
            for (int i = 0; i < fallen.Count; i++)
            {
                Fighter gone = fallen[i];
                Fighter next = BehindInFile(d, members, gone.Slot);
                if (next != null) SwapSlots(gone, next);
            }
        }

        /// <summary>A gunner who has fired changes places with a loaded one behind him in his file (DRILL.swapEvery), the enemy not yet close.</summary>
        public static void RelieveShooters(AiData d, World world, List<Fighter> members, Formation formation)
        {
            var drill = d.Formation.Drill;
            double? gap = formation.ReachGap ?? formation.Gap;
            if (formation.Screened == true ? gap <= 0 : gap < drill.Contact + 2) return;
            for (int i = 0; i < members.Count; i++)
            {
                Fighter fighter = members[i];
                Weapon weapon = fighter.Weapon;
                if (!Fighting(fighter) || fighter.Punch != null || weapon == null || !weapon.Held || weapon.Spec.Shot == null || weapon.Loaded) continue;
                if (AheadInFile(d, members, fighter.Slot, Shoots)) continue;
                if (world.Time - (fighter.SwappedAt ?? double.NegativeInfinity) < drill.SwapEvery) continue;
                Fighter loaded = BehindInFile(d, members, fighter.Slot, (other) => Fighting(other) && other.Weapon != null && other.Weapon.Held && other.Weapon.Loaded && other.Punch == null && (formation.Drill.Squad != true || Shoots(other)));
                if (loaded == null) continue;
                SwapSlots(fighter, loaded);
                fighter.SwappedAt = world.Time;
                loaded.SwappedAt = world.Time;
            }
        }

        // ---- formation.js:490 walkToSlot, :514 aheadOfSlot, :521 fromSlot --------------------------------------------------------------------

        /// <summary>He walks to his slot (leaning out of it by `lean` for a lane), facing his man or the formation's way; the distance to it.</summary>
        public static double WalkToSlot(AiData d, Fighter fighter, Formation formation, Fighter opponent)
        {
            var drill = d.Formation.Drill;
            double lean = fighter.Lean ?? 0;
            double[] slot = lean != 0 && !double.IsNaN(lean) ? SlotAt(formation, fighter.Slot.Ahead, fighter.Slot.Across + lean) : SlotAt(formation, fighter.Slot);
            double[] me = At(fighter);
            double[] offset = { slot[0] - me[0], slot[1] - me[1] };
            double distance = JsMath.Hypot(offset[0], offset[1]);
            if (distance < drill.Arrive)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return distance;
            }
            double[] him = opponent != null ? At(opponent) : new[] { me[0] + formation.Forward[0], me[1] + formation.Forward[1] };
            double[] line = { him[0] - me[0], him[1] - me[1] };
            double length = JsMath.Hypot(line[0], line[1]);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double[] forward = { line[0] / length, line[1] / length };
            double[] left = { -forward[1], forward[0] };
            fighter.Move = Js.Max(-1, Js.Min(1, Dot(offset, forward) / drill.Steer));
            fighter.Strafe = Js.Max(-1, Js.Min(1, Dot(offset, left) / drill.Steer));
            fighter.Running = distance > drill.RunFrom;
            return distance;
        }

        /// <summary>How far ahead of his slot he stands, along the formation's forward (m).</summary>
        public static double AheadOfSlot(Fighter fighter, Formation formation)
        {
            double[] slot = SlotAt(formation, fighter.Slot);
            double[] me = At(fighter);
            return Dot(new[] { me[0] - slot[0], me[1] - slot[1] }, formation.Forward);
        }

        /// <summary>How far `other` is from his slot (m).</summary>
        public static double FromSlot(Fighter fighter, Formation formation, Fighter other)
        {
            double[] slot = SlotAt(formation, fighter.Slot);
            double[] position = At(other);
            return JsMath.Hypot(position[0] - slot[0], position[1] - slot[1]);
        }
    }
}
