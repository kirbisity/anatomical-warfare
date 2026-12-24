// src/ai.js's looks at the men round a fighter that C8b part 3 ports (scratchpad c8b2/FREE.md, "Free now" and "through hostile"): line for
// line, in the source's order. The crowd looks (crowdgrid.js crowdNear, crowdEach, crowdAnyAlong) answer from the live crowd grid, or walk
// world.fighters with none, as the source does. physics.js hostile is C7.3b part 2's IntentFns.Hostile (the AI's forwarder no longer needed).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:2208 teamSpacing's result: the strafe away from comrades, whether one blocks the line, whether a kick has room, and whether to lean in.</summary>
    public struct TeamSpacing
    {
        public double Strafe;
        public bool Blocked;
        public bool KickRoom;
        public bool LeanOn;
    }

    public static partial class AiFns
    {
        private static bool Falsy(double x) => x == 0 || double.IsNaN(x);

        private static Fighter At(List<ICrowdFighter> near, World world, int i) => near != null ? (Fighter)near[i] : world.Fighters[i];

        /// <summary>`Math.hypot(...v)` over a table's array (moves.js `from.dir`: three numbers in every move).</summary>
        private static double HypotOf(double[] v)
        {
            switch (v.Length)
            {
                case 2: return JsMath.Hypot(v[0], v[1]);
                case 3: return JsMath.Hypot(v[0], v[1], v[2]);
                case 4: return JsMath.Hypot(v[0], v[1], v[2], v[3]);
                default: throw new NotPortedException("Math.hypot over " + v.Length + " numbers (moves.js from.dir has 3)");
            }
        }

        // ---- ai.js:2035 heldByMyBrush -------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2035 heldByMyBrush: the enemy held in a wolf-brush this man should be on: its bearer's own man; for a man of a squad, the nearest
        /// held by one of his side's brushes within his reach and AI.squad.held m. Null if none.
        /// </summary>
        public static Fighter HeldByMyBrush(AiData d, World world, Fighter fighter)
        {
            if (fighter.Holding.Kind != JsKind.Undefined)
            {
                // (`world.fighters[fighter.holding]`: brush.js:96 writes a man's id, else undefined; any other key reads undefined.)
                if (fighter.Holding.Kind == JsKind.String) throw new NotPortedException("ai.js:2037 world.fighters[fighter.holding] with a string key (brush.js:96 writes a man's id)");
                Fighter man = fighter.Holding.Kind == JsKind.Number ? JsObj.At(world.Fighters, fighter.Holding.Number) : null;
                return man?.Caught != null && man.Caught.By == fighter.Id ? man : null;
            }
            Formation formation = null;
            if (fighter.Slot == null || world.Formations == null || fighter.Formation == null || !world.Formations.TryGetValue(fighter.Formation, out formation)
                || formation.Drill.Squad != true || world.BrushTouches == null || Wounding.ReachOf(fighter) < d.Ai.Ai.Squad.LongFrom)
                return null;
            double within = Wounding.ReachOf(fighter) + d.Ai.Ai.Squad.Held;
            Fighter best = null;
            double nearest = within;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Caught == null || other.State != "up" || world.Fighters[(int)other.Caught.By].Corner != fighter.Corner) continue;
                double distance = JsMath.Hypot(other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
                if (distance < nearest)
                {
                    nearest = distance;
                    best = other;
                }
            }
            return best;
        }

        // ---- ai.js:2110 swingFouled -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2110 swingFouled: whether a blade swing's wind-up (the hand at the move's `from`, the blade out along its `dir` the weapon's length)
        /// passes within WORLD.press `body` of another man on his feet (his man aside). A thrust has no wind-up out of his line.
        /// </summary>
        public static bool SwingFouled(World world, Fighter fighter, MoveSpec spec, Fighter opponent)
        {
            if (spec?.Path != "blade" || spec.Mode != "swing" || spec.From == null) return false;
            Weapon weapon = spec.Limb != null && spec.Limb.Length > 0 && spec.Limb[0] == 'l' && fighter.OffWeapon != null && fighter.OffWeapon.Held ? fighter.OffWeapon : fighter.Weapon;
            if (weapon == null || !weapon.Held) return false;
            double length = weapon.Spec.Length ?? double.NaN;
            double height = fighter.Body.HeightM ?? double.NaN;
            double clear = world.Tables.Config.World.Press.Body;
            double reach = length + (fighter.Body.Reach ?? double.NaN) + clear;
            double hipX = fighter.X[P.Pelvis * 3];
            double hipZ = fighter.X[P.Pelvis * 3 + 2];
            MovePlace pose = spec.From;
            double hx = pose.Hand[0] * height;
            double hz = pose.Hand[2] * height;
            double size = HypotOf(pose.Dir);
            if (Falsy(size)) size = 1;   // (`|| 1`)
            double tx = hx + (pose.Dir[0] / size) * length;
            double tz = hz + (pose.Dir[2] / size) * length;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other == fighter || other == opponent || other.State != "up" || other.Mount != null || other.Dormant == true) continue;
                double ox = other.X[P.Pelvis * 3];
                double oz = other.X[P.Pelvis * 3 + 2];
                if (Math.Abs(ox - hipX) > reach || Math.Abs(oz - hipZ) > reach) continue;
                double[] at = Fighters.ToLocal(fighter, new[] { ox, 0, oz });
                if (LevelGap(at[0], at[2], hx, hz, tx, tz) < clear) return true;
            }
            return false;
        }

        // ---- ai.js:2173 uphillStrafe, :2186 wayRound, :2208 teamSpacing, :2254 lineBlocked --------------------------------------------------

        /// <summary>ai.js:2173 uphillStrafe: circling toward the higher ground (AI.crowd highGround), + to his left; 0 on the flat.</summary>
        public static double UphillStrafe(AiData d, Fighter fighter, Fighter opponent)
        {
            double[] slope = fighter.GroundSlope;
            if (slope == null || (Falsy(slope[0]) && Falsy(slope[1]))) return 0;
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
            double rise = slope[0] * left[0] + slope[1] * left[2];
            return d.Ai.Ai.Crowd.HighGround * (rise / JsMath.Sqrt(1 + rise * rise));
        }

        /// <summary>
        /// ai.js:2186 wayRound: whether there is a place at a comrade's shoulder on either side (two WORLD.press `body` half-breadths from his middle)
        /// on the floor and clear of every other man standing.
        /// </summary>
        public static bool WayRound(World world, Fighter fighter, Fighter mate, double[] left)
        {
            CfgWorld w = world.Tables.Config.World;
            double breadth = 2 * w.Press.Body;
            double mx = mate.X[P.Pelvis * 3];
            double mz = mate.X[P.Pelvis * 3 + 2];
            Arena arena = world.Arena;
            for (int s = 0; s < 2; s++)
            {
                double sign = s == 0 ? 1 : -1;
                double x = mx + sign * left[0] * breadth;
                double z = mz + sign * left[2] * breadth;
                if (arena.Open != true && (Math.Abs(x) > arena.HalfX - w.Footing.EdgeMargin || Math.Abs(z) > arena.HalfZ - w.Footing.EdgeMargin)) continue;
                bool clear = true;
                List<ICrowdFighter> near = CrowdGridFns.CrowdNear(world, new[] { new[] { x, z, breadth } });
                int count = near != null ? near.Count : world.Fighters.Count;
                for (int i = 0; i < count; i++)
                {
                    Fighter other = At(near, world, i);
                    if (other == fighter || other == mate || other.State != "up" || other.Dormant == true) continue;
                    if (JsMath.Hypot(other.X[P.Pelvis * 3] - x, other.X[P.Pelvis * 3 + 2] - z) < breadth)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return true;
            }
            return false;
        }

        /// <summary>
        /// ai.js:2208 teamSpacing: his comrades about him and on his line to his man (AI.mateSpacing, lineOfFire, kickClearance): the strafe off
        /// them, whether one blocks the line, whether a kick has room (no comrade close, no bystander by his man), whether to lean in behind one.
        /// </summary>
        public static TeamSpacing TeamSpacingOf(AiData d, World world, Fighter fighter, Fighter opponent, double? lineOfFireGiven = null)
        {
            AiTable ai = d.Ai.Ai;
            double lineOfFire = lineOfFireGiven ?? ai.LineOfFire;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] at = v.Point(fighter.X, P.Pelvis);
            double[] line = v.Point(opponent.X, P.Pelvis);
            for (int k = 0; k < 3; k++) line[k] = line[k] - at[k];
            double length = V3.Length(line);
            if (Falsy(length)) length = 1e-6;   // (`|| 1e-6`)
            double[] ahead = v.Scale(line, 1 / length);
            double[] left = v.Of(-ahead[2], 0, ahead[0]);
            double strafe = 0;
            bool blocked = false;
            bool leanOn = false;
            bool kickRoom = true;
            double reach = length + ai.PastTarget;
            List<ICrowdFighter> near = world.Engine.Ai.Scratch.SpacingNear;
            if (!CrowdGridFns.CrowdNearInto(world, at[0], at[2], Js.Max(ai.MateSpacing, ai.KickClearance), at[0], at[2], at[0] + ahead[0] * reach, at[2] + ahead[2] * reach, lineOfFire, near)) near = null;
            int count = near != null ? near.Count : world.Fighters.Count;
            for (int i = 0; i < count; i++)
            {
                Fighter mate = At(near, world, i);
                if (mate == fighter || mate.Corner != fighter.Corner || mate.State == "out") continue;
                // (V3.Sub, V3.Dot and the hypot as numbers, term by term.)
                double offsetX = mate.X[P.Pelvis * 3] - at[0], offsetY = mate.X[P.Pelvis * 3 + 1] - at[1], offsetZ = mate.X[P.Pelvis * 3 + 2] - at[2];
                double along = offsetX * ahead[0] + offsetY * ahead[1] + offsetZ * ahead[2];
                double across = offsetX * left[0] + offsetY * left[1] + offsetZ * left[2];
                double apart = JsMath.Hypot(offsetX, offsetZ);
                if (along > 0.1 && along < length + ai.PastTarget && Math.Abs(across) < lineOfFire)
                {
                    blocked = true;
                    strafe += across >= 0 ? -1 : 1;
                    if (along < ai.Crowd.LeanWithin && mate.State == "up" && !WayRound(world, fighter, mate, left)) leanOn = true;
                }
                else if (apart < ai.MateSpacing) strafe += (across >= 0 ? -1 : 1) * (1 - apart / ai.MateSpacing);
                if (apart < ai.KickClearance && along > -0.2) kickRoom = false;
            }
            // A man not his to strike (no foe of his) close by his man: no kick room. (A yes or no: the men may come in any order.)
            void Bystander(Fighter other)
            {
                if (!kickRoom || other == fighter || other == opponent || other.Corner == fighter.Corner || other.State == "out" || IntentFns.Hostile(other, fighter)) return;
                double offsetX = other.X[P.Pelvis * 3] - at[0], offsetY = other.X[P.Pelvis * 3 + 1] - at[1], offsetZ = other.X[P.Pelvis * 3 + 2] - at[2];
                if (JsMath.Hypot(offsetX, offsetZ) < length + ai.KickClearance && offsetX * ahead[0] + offsetY * ahead[1] + offsetZ * ahead[2] > -0.2) kickRoom = false;
            }
            List<ICrowdFighter> men = world.Engine.Ai.Scratch.SpacingNear;
            if (CrowdGridFns.CrowdEachInto(world, at[0], at[2], length + ai.KickClearance, men)) for (int i = 0; i < men.Count; i++) Bystander((Fighter)men[i]);
            else for (int i = 0; i < world.Fighters.Count; i++) Bystander(world.Fighters[i]);
            v.Release(mark);
            return new TeamSpacing { Strafe = Js.Max(-1, Js.Min(1, strafe)), Blocked = blocked, KickRoom = kickRoom, LeanOn = leanOn };
        }

        /// <summary>
        /// ai.js:2254 lineBlocked: whether a comrade stands on the line to his man (teamSpacing's `blocked`): from the crowd grid walked outward
        /// from him (crowdAnyAlong), or teamSpacing's look with no grid live.
        /// </summary>
        public static bool LineBlocked(AiData d, World world, Fighter fighter, Fighter opponent, double lineOfFire)
        {
            AiTable ai = d.Ai.Ai;
            // (V3's Sub, Length, Scale and Dot term by term, in numbers: no array made.)
            double atX = fighter.X[P.Pelvis * 3], atY = fighter.X[P.Pelvis * 3 + 1], atZ = fighter.X[P.Pelvis * 3 + 2];
            double lineX = opponent.X[P.Pelvis * 3] - atX, lineY = opponent.X[P.Pelvis * 3 + 1] - atY, lineZ = opponent.X[P.Pelvis * 3 + 2] - atZ;
            double length = JsMath.Sqrt(lineX * lineX + lineY * lineY + lineZ * lineZ);
            if (Falsy(length)) length = 1e-6;   // (`|| 1e-6`)
            double aheadX = lineX * (1 / length), aheadY = lineY * (1 / length), aheadZ = lineZ * (1 / length);
            double leftX = -aheadZ, leftZ = aheadX;
            double reach = length + ai.PastTarget;
            // (The test of a man in the way is the world's one delegate, its numbers set here: no closure made a call.)
            LineWayTest way = world.Engine.Ai.Scratch.LineWay;
            way.Fighter = fighter;
            way.AtX = atX; way.AtY = atY; way.AtZ = atZ;
            way.AheadX = aheadX; way.AheadY = aheadY; way.AheadZ = aheadZ;
            way.LeftX = leftX; way.LeftZ = leftZ;
            way.Reach = reach; way.LineOfFire = lineOfFire;
            bool? gridded = CrowdGridFns.CrowdAnyAlong(world, atX, atZ, atX + aheadX * reach, atZ + aheadZ * reach, lineOfFire, way.Test);
            way.Fighter = null;
            return gridded ?? TeamSpacingOf(d, world, fighter, opponent, lineOfFire).Blocked;
        }

        // ---- ai.js:2288 waitingTurn ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2288 waitingTurn: whether comrades nearer striking distance of his man already fill the places round him (AI.attackRing), each
        /// ranked by how far he stands short of his own reach of him. None waits at a man held in one of his side's wolf-brushes.
        /// </summary>
        public static bool WaitingTurn(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            if (opponent.Caught != null && world.Fighters[(int)opponent.Caught.By].Corner == fighter.Corner) return false;
            double ox = opponent.X[P.Pelvis * 3];
            double oz = opponent.X[P.Pelvis * 3 + 2];
            double Short(Fighter man) => JsMath.Hypot(man.X[P.Pelvis * 3] - ox, man.X[P.Pelvis * 3 + 2] - oz) - Wounding.ReachOf(man);
            double mine = Short(fighter);
            double places = AttackPlaces(d, fighter, opponent);
            double ahead = 0;
            void Count(Fighter mate)
            {
                if (mate != fighter && mate.Corner == fighter.Corner && mate.State == "up" && mate.Focus == opponent.Id && !ShootsAt(world.Tables, mate) && Short(mate) < mine) ahead += 1;
            }
            List<ICrowdFighter> men = world.Engine.Ai.Scratch.SpacingNear;
            if (CrowdGridFns.CrowdEachInto(world, ox, oz, Js.Max(0, mine + d.Ai.Ai.AttackRing.Longest), men)) for (int i = 0; i < men.Count; i++) Count((Fighter)men[i]);
            else for (int i = 0; i < world.Fighters.Count; i++) Count(world.Fighters[i]);
            return ahead >= places;
        }
    }
}
