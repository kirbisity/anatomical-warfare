// Slice C8d (the feet, A10): src/ai.js's ranks, cohesion and getting away, line for line in the source's order: holdRank (ai.js:1519),
// keepWithLeader (:1648), keepWithHisMen (:1678), goForWeapon (:2381), holdDown (:2951), couchedCharge (:3022), keepAway (:4066), runFromFire
// (:4095), escapePoint (:4418). The draws are the world's generator (world.Rng; world.random). What another lane owns, or no lane has merged,
// is called through AiFns.FeetPending.cs. Style, move and weapon names the source names (the fallback styles, a defence, a pin) are named
// here as there.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        private static Leader LeaderOf(World world, string corner)
        {
            Leader side = null;
            if (world.Leaders != null && corner != null) world.Leaders.TryGetValue(corner, out side);
            return side;
        }

        private static StyleSpec StyleNamed(Tables t, string key) => key != null && t.Moves.Styles.TryGetValue(key, out StyleSpec style) ? style : null;

        // ---- ai.js:1519 holdRank -----------------------------------------------------------------------------------------------------------

        /// <summary>In the ranks: unless the enemy is on his slot, he stands in his place facing them (a shooter shoots from it). Whether he does.</summary>
        public static bool HoldRank(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double dt)
        {
            var ai = d.Ai.Ai;
            var drill = d.Formation.Drill;
            Formation formation = fighter.Slot != null ? FormationOf(world, fighter) : null;
            if (formation == null) return false;
            double distance = JsMath.Hypot(HipX(opponent) - HipX(fighter), HipZ(opponent) - HipZ(fighter));
            Weapon weapon = fighter.Weapon;
            StyleRanged gun = style.Ranged != null && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true ? style.Ranged : null;
            if (gun != null)
            {
                if (distance <= N(gun.Close)) return false;
                if (DrawAfterVolley(d, world, fighter, formation, distance)) return true;
                double away = FormationFns.WalkToSlot(d, fighter, formation, opponent);
                if (weapon.Spec.Shot != null && !weapon.Loaded)
                {
                    fighter.Lean = 0;
                    fighter.Reloading = true;
                    return true;
                }
                if (fighter.Punch != null || fighter.Cooldown > 0 || away > drill.Leash) return true;
                if (HoldsFire(d, fighter, formation, distance)) return true;
                if (weapon.Spec.Bow == true)
                {
                    string fouled = ShotFouled(d, world, fighter, opponent, true);
                    if (!string.IsNullOrEmpty(fouled))
                    {
                        Fighter other = ClearMark(d, world, fighter, true);
                        LaneComrade inWay = other == null && fouled == "line" ? Ranged.BowArcFouled(world, fighter, Arms.AimPoint(world.Tables, world.Memo, opponent, "body")) : null;
                        if (other != null) fighter.Focus = other.Id;
                        else HeldTooLong(d, world, fighter, fouled);
                        if (inWay != null) LeanForLane(d, fighter, inWay.Side, dt);
                        return true;
                    }
                    HeldTooLong(d, world, fighter, null);
                }
                else
                {
                    double within = formation.Drill.HoldFire == true ? EffectiveRange(d, world.Tables, weapon) : ai.MarkWithin;
                    if (distance > within && !FormationFns.VolleyCalled(d, world, formation, fighter)) return true;
                    LaneComrade blocked = LaneFouled(d, world, fighter, opponent);
                    if (blocked != null)
                    {
                        Fighter other = ClearLane(d, world, fighter, within);
                        if (other != null) fighter.Focus = other.Id;
                        else LeanForLane(d, fighter, blocked.Side, dt);
                        return true;
                    }
                }
                if (!FormationFns.VolleyDue(d, world, formation, fighter)) return true;
                string zone = world.Rng.Next() < N(gun.HeadShare) ? "head" : "body";
                if (IntentFns.ThrowPunch(world, fighter, gun.Move ?? "shoot", zone))
                {
                    fighter.Punch.Quick = true;
                    fighter.Cooldown = gun.Between[0] + world.Rng.Next() * gun.Between[1];
                }
                return true;
            }
            if (world.Time - (fighter.RelievedAt ?? double.NegativeInfinity) < drill.Relief)
            {
                FormationFns.WalkToSlot(d, fighter, formation, opponent);
                if (fighter.Defence == null && opponent.Punch != null && opponent.Punch.Target == fighter.Id) IntentFns.Perform(world, fighter, "guard");
                return true;
            }
            double reach = Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent);
            bool onHim = opponent.State == "up" && distance < reach + 0.3;
            bool onSlot = opponent.State == "up" && FormationFns.FromSlot(fighter, formation, opponent) < reach + drill.Engage;
            bool squad = formation.Drill.Squad == true && opponent.State == "up" && FormationFns.FromSlot(fighter, formation, opponent) < reach + drill.SquadEngage;
            if (onHim || squad || (fighter.InFront == true && onSlot) || HeldByMyBrush(d, world, fighter) == opponent) return false;
            // (Unity's own: a shooter with nothing left to shoot joins the fight beside him.)
            if (JoinsTheFight(d, world, fighter, formation)) return false;
            if (TakesHisBowAgain(d, world, fighter))
            {
                fighter.Move = 0;
                return true;
            }
            FormationFns.WalkToSlot(d, fighter, formation, opponent);
            return true;
        }

        // ---- ai.js:1648 keepWithLeader, :1678 keepWithHisMen ------------------------------------------------------------------------------

        /// <summary>Cohesion (AI.cohesion): far from his side's standard, after his own decision he leans toward it and eases an advance ahead of it.</summary>
        public static void KeepWithLeader(AiData d, World world, Fighter fighter)
        {
            Leader side = LeaderOf(world, fighter.Corner);
            if (side == null || (side.General ?? side.LeaderValue) == fighter || side.Taker == fighter || fighter.State != "up") return;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Punch != null || fighter.Pickup != null || fighter.GoTo != null || fighter.Panicked == true) return;
            Fighter foe = fighter.Focus == null ? null : FighterAt(world, fighter.Focus.Value);
            if (foe == null) return;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            if (!WaitsForLeader(world, fighter, side, foe)) LeanToLeader(d, v, fighter, side, foe);
            v.Release(mark);
        }

        /// <summary>
        /// (Unity's own.) With no order, no foe within <see cref="CommandFns.EaseFrom"/> m and his leader standing where he is, he stands on his line and waits; he goes when his leader goes, when he
        /// is ordered to, or when he is under fire. (Each went for his man on his own, held back to a tenth of his pace by how far he was before his leader: a whole army crept forward with its guard
        /// up while its general stood.) A shooter comes within his range as he would.
        /// </summary>
        private static bool WaitsForLeader(World world, Fighter fighter, Leader side, Fighter foe)
        {
            Fighter leader = side.General ?? side.LeaderValue;
            if (leader == null || leader.State != "up" || fighter.Mount != null || fighter.Running == true || ShootsAt(world.Tables, fighter)) return false;
            // (Only for a man who gives the orders himself. A general nobody plays goes no nearer the enemy than his men are (KeepWithHisMen): each waiting for the other, a side sent to attack stood
            // on its line till the clock ran out.)
            if (leader.Player != true) return false;
            if (JsMath.Hypot(HipX(foe) - HipX(fighter), HipZ(foe) - HipZ(fighter)) <= CommandFns.EaseFrom) return false;
            if (fighter.UnderFireAt != null && world.Time - fighter.UnderFireAt < UnderFireFor) return false;
            if (JsMath.Hypot(leader.V[P.Pelvis * 3], leader.V[P.Pelvis * 3 + 2]) > LeaderGoes || leader.Move > 0) return false;
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            return true;
        }

        /// <summary>A leader going faster than this (m/s) has set off; a man shot at this lately (s) does not stand and wait for more.</summary>
        private const double LeaderGoes = 0.4, UnderFireFor = 6;

        // keepWithLeader's lean itself, its vectors the pool's.
        private static void LeanToLeader(AiData d, V3Pool v, Fighter fighter, Leader side, Fighter foe)
        {
            var spec = d.Ai.Ai.Cohesion;
            double[] at = v.Point(fighter.X, P.Pelvis);
            double[] line = v.Of(HipX(foe) - at[0], 0, HipZ(foe) - at[2]);
            double apart = Js.Or(JsMath.Hypot(line[0], line[2]), 1e-6);
            if (foe.State == "up" && apart < Wounding.ReachOf(fighter) + Wounding.ReachOf(foe) + spec.Engaged) return;
            double[] offset = v.Of(side.At[0] - at[0], 0, side.At[1] - at[2]);
            double distance = JsMath.Hypot(offset[0], offset[2]);
            double pull = Js.Min(1, Js.Max(0, (distance - spec.Radius - spec.RadiusPerSqrt * JsMath.Sqrt(side.Standing)) / spec.Ramp));
            if (pull <= 0) return;
            double[] forward = v.Of(line[0] / apart, 0, line[2] / apart);
            double[] left = v.Of(-forward[2], 0, forward[0]);
            double across = V3.Dot(offset, left);
            fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? 0) + Js.Sign(across) * spec.Strafe * pull * Js.Min(1, Math.Abs(across) / distance + 0.2)));
            // (Unity's own: on the way there. With the enemy near he goes in and leans to his leader only sideways: a leader out of breath, stuck or hanging back held the men of a whole front a few
            // metres from the enemy, at a tenth of their pace, while others fought.)
            if (apart <= CommandFns.EaseFrom) return;
            if (V3.Dot(offset, forward) < 0 && fighter.Move > 0) fighter.Move *= 1 - spec.HoldBack * pull;
        }

        /// <summary>`world.fighters[index]`: undefined (null) past the list, below it or between its places, as a JS array's read.</summary>
        private static Fighter FighterAt(World world, double index) =>
            index >= 0 && index < world.Fighters.Count && index == Math.Floor(index) ? world.Fighters[(int)index] : null;

        /// <summary>A side's leader keeps with the body of his men (AI.general): nearer the enemy than they are, and none on him, he goes no nearer.</summary>
        public static void KeepWithHisMen(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.General;
            Leader side = LeaderOf(world, fighter.Corner);
            // (Unity: the general, where another man bears the flag beside him. Told by the flag alone, he was led by nothing: he went at the enemy before his men, or off by himself, and they are held to where he is.)
            if (side == null || (side.General ?? side.LeaderValue) != fighter || fighter.State != "up" || fighter.Panicked == true || fighter.Wing?.Held == true) return;
            double ofSide = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == fighter.Corner) ofSide += 1;
            if (ofSide < spec.MinSide) return;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Pickup != null) return;
            var foes = new List<Fighter>();
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (IntentFns.Hostile(other, fighter) && other.State == "up" && IntentFns.InFight(other) && other.Hidden != true) foes.Add(other);
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other != fighter && other.Corner == fighter.Corner && other.State == "up" && IntentFns.InFight(other) && other.Panicked != true && other.Hidden != true) men.Add(other);
            }
            if (foes.Count == 0 || men.Count < spec.MinMen) return;
            var theirs = new List<double>();
            for (int i = 0; i < men.Count; i++) theirs.Add(NearestFoeOf(foes, men[i], out Fighter _));
            Js.StableSort(theirs, (a, b) => a - b);
            double line = theirs[(int)Js.Round(spec.Body * (theirs.Count - 1))];
            double mineDistance = NearestFoeOf(foes, fighter, out Fighter mineFoe);
            double[] at = WhereOf(fighter);
            double[] there = WhereOf(mineFoe);
            double[] toward = { (there[0] - at[0]) / mineDistance, (there[1] - at[1]) / mineDistance };
            double[] velocity = fighter.Mount?.Velocity;
            double going = velocity != null ? Js.Max(0, velocity[0] * toward[0] + velocity[2] * toward[1]) : 0;
            if (mineDistance - going * spec.Foresee >= line - spec.Slack) return;
            if (mineDistance < Wounding.ReachOf(fighter) + Wounding.ReachOf(mineFoe) + spec.Engaged) return;
            if (fighter.Mount != null)
            {
                ReinFrom(world, fighter, toward);
                return;
            }
            if (fighter.Move > 0) fighter.Move = 0;
            fighter.Running = false;
        }

        /// <summary>keepWithHisMen's `where`: a rider's horse's place, else his hips (x, z).</summary>
        private static double[] WhereOf(Fighter man) => man.Mount != null ? man.Mount.At : new[] { HipX(man), HipZ(man) };

        /// <summary>keepWithHisMen's `nearestFoe`: the nearest of `foes` to `man` (the first of equals) and how far.</summary>
        private static double NearestFoeOf(List<Fighter> foes, Fighter man, out Fighter foe)
        {
            // (WhereOf's two numbers of each, read in place: a man and a foe each in turn, no array made.)
            double atX = man.Mount != null ? man.Mount.At[0] : HipX(man);
            double atZ = man.Mount != null ? man.Mount.At[1] : HipZ(man);
            foe = null;
            double best = double.PositiveInfinity;
            for (int i = 0; i < foes.Count; i++)
            {
                Fighter other = foes[i];
                double thereX = other.Mount != null ? other.Mount.At[0] : HipX(other);
                double thereZ = other.Mount != null ? other.Mount.At[1] : HipZ(other);
                // (One clearly past the nearest yet cannot be nearer: skipped by the square of its offset, a margin far above Hypot's rounding; a NaN goes on.)
                double offX = thereX - atX, offZ = thereZ - atZ, past = best * (1 + 1e-9);
                if (offX * offX + offZ * offZ > past * past) continue;
                double distance = JsMath.Hypot(offX, offZ);
                if (distance < best)
                {
                    foe = foes[i];
                    best = distance;
                }
            }
            return best;
        }

        // ---- ai.js:2381 goForWeapon --------------------------------------------------------------------------------------------------------

        /// <summary>A weapon (or his shield) lying loose and nothing in his hands: he goes and gets it (AI.pickup). Whether he is on it.</summary>
        public static bool GoForWeapon(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            Tables t = world.Tables;
            var spec = d.Ai.Ai.Pickup;
            if (fighter.Pickup != null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return true;
            }
            bool wantsShield = !string.IsNullOrEmpty(StyleNamed(t, fighter.Style)?.Shield) && fighter.Shield == null && !Arms.ArmGone(t, fighter, "l");
            // (Unity's own: at grips with him, or about to be (AI.grips `within`). His man a dozen paces off, he stood there bare-handed with his weapon at his feet.)
            bool wrestling = fighter.Style == "ringen" && opponent?.State == "up"
                && JsMath.Hypot(HipX(opponent) - HipX(fighter), HipZ(opponent) - HipZ(fighter)) <= Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent) + d.Ai.Ai.Grips.Within;
            bool wantsWeapon = !Held(fighter) && !wrestling && !fighter.Body.Gear.Unarmed && !(Arms.ArmGone(t, fighter, "l") && Arms.ArmGone(t, fighter, "r"));
            bool loose = false;
            for (int i = 0; world.Debris != null && i < world.Debris.Count && !loose; i++)
            {
                Debris debris = world.Debris[i];
                loose = debris.Taken != true && debris.Resting && ((debris.Kind == "weapon" && wantsWeapon) || (debris.Kind == "shield" && wantsShield));
            }
            if (!loose || fighter.Clinch != null || fighter.Pin != null || fighter.Punch != null || !spec.Enabled)
            {
                fighter.AiPickupFor = null;
                fighter.JsSet("aiPickupFor");
                return false;
            }
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            // (The world's scratch list: refilled here, read below, never kept.)
            List<Fighter> enemies = world.Engine.Ai.Scratch.Enemies;
            enemies.Clear();
            for (int i = 0; i < world.Fighters.Count; i++) if (FoeOf(d, world, fighter, world.Fighters[i]) && world.Fighters[i].State == "up") enemies.Add(world.Fighters[i]);
            bool attackingMe = false;
            for (int i = 0; i < enemies.Count && !attackingMe; i++) attackingMe = enemies[i].Punch != null && enemies[i].Punch.Target == fighter.Id;
            double? Worth(Debris debris)
            {
                if (debris == null || debris.Taken == true || !debris.Resting) return null;
                WeaponSpec named = WeaponNamed(t, debris.Weapon);
                if (debris.Kind == "shield" ? !wantsShield : debris.Kind != "weapon" || !wantsWeapon || !string.IsNullOrEmpty(named?.Flag)) return null;
                if (debris.Kind == "weapon" && !HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(named)).CanHold) return null;
                if (debris.Kind == "weapon" && Arms.ArmGone(t, fighter, t.Weapons.Weapons[debris.Weapon].Hand == "l" ? "l" : "r")) return null;
                if (debris.Kind == "weapon" && named?.Ranged == true && Ranged.AmmoLeft(fighter, new Weapon { Spec = named }) <= 0) return null;
                double mine = Flat(debris.X, at);
                double theirs = double.PositiveInfinity;
                for (int i = 0; i < enemies.Count; i++) theirs = Js.Min(theirs, JsMath.Hypot(debris.X[0] - enemies[i].X[P.Pelvis * 3], debris.X[2] - enemies[i].X[P.Pelvis * 3 + 2]));
                if (mine > spec.MaxDistance || (mine > spec.AtFeet && mine > theirs - spec.Margin)) return null;
                double nearest = double.PositiveInfinity;
                for (int i = 0; i < enemies.Count; i++) nearest = Js.Min(nearest, JsMath.Hypot(at[0] - enemies[i].X[P.Pelvis * 3], at[2] - enemies[i].X[P.Pelvis * 3 + 2]));
                if (named?.Ranged == true && nearest < (t.Moves.Styles["handgun"].Ranged.Flee ?? 2.4)) return null;
                if (debris.Kind == "shield" && (nearest < spec.ShieldClear || attackingMe || wantsWeapon)) return null;
                return mine;
            }
            Debris target = world.Debris != null && fighter.AiPickupFor != null ? DebrisAt(world, fighter.AiPickupFor.Value) : null;
            double? mineNow = Worth(target);
            if (mineNow == null)
            {
                fighter.AiPickupFor = null;
                fighter.JsSet("aiPickupFor");
                target = null;
                if (attackingMe || world.Rng.Next() > spec.Eagerness * dt) return false;
                for (int i = 0; world.Debris != null && i < world.Debris.Count; i++)
                {
                    double? distance = Worth(world.Debris[i]);
                    if (distance != null && (mineNow == null || distance.Value < mineNow.Value))
                    {
                        mineNow = distance;
                        target = world.Debris[i];
                    }
                }
                if (target == null) return false;
                fighter.AiPickupFor = target.Id;
            }
            fighter.GoTo = target.X;
            fighter.Strafe = 0;
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            double below = Js.Min(fighter.X[P.LFoot * 3 + 1], fighter.X[P.RFoot * 3 + 1]) - target.X[1];
            if (mineNow.Value > spec.StoopAt || below > spec.ReachDown)
            {
                fighter.Move = Js.Min(1.4, 0.6 + mineNow.Value);
                return true;
            }
            fighter.Move = 0;
            Hands.StartPickup(world, fighter, target);
            return true;
        }

        /// <summary>goForWeapon's `flat`: apart on the floor (x, z) of two points (x, y, z).</summary>
        private static double Flat(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[2] - b[2]);

        /// <summary>`WEAPONS[key]`: the weapon of that name, or undefined (null) for none or no such.</summary>
        private static WeaponSpec WeaponNamed(Tables t, string key) => key != null && t.Weapons.Weapons.TryGetValue(key, out WeaponSpec spec) ? spec : null;

        /// <summary>`world.debris[index]`: undefined (null) past the list, below it or between its places.</summary>
        private static Debris DebrisAt(World world, double index) =>
            index >= 0 && index < world.Debris.Count && index == Math.Floor(index) ? world.Debris[(int)index] : null;

        // ---- ai.js:2951 holdDown -----------------------------------------------------------------------------------------------------------

        /// <summary>The last man of his side down: he goes to his chest and holds him there (AI.pin). Whether he is on it.</summary>
        public static bool HoldDown(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Pin;
            if (fighter.Pin != null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return true;
            }
            if (world.Rules?.NoPins == true) return false;
            if (opponent.Burning != null && opponent.Burning.Heat > 0.05) return false;
            if (StyleNamed(world.Tables, fighter.Style)?.Ranged?.CoverDown == true && Held(fighter) && fighter.Weapon.Spent != true) return false;
            double ofSide = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == opponent.Corner && IntentFns.InFight(world.Fighters[i])) ofSide += 1;
            bool lastOfSide = ofSide == 1;
            if (!lastOfSide || (opponent.State != "down" && opponent.State != "rising")) return false;
            double holding = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Pin != null && world.Fighters[i].Pin.Target == opponent.Id) holding += 1;
            if (holding >= spec.Pinners) return false;
            double[] chest = V3.Lerp(Fighters.Point(opponent.X, P.Pelvis), Fighters.Point(opponent.X, P.Neck), 0.6);
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            double apart = JsMath.Hypot(chest[0] - at[0], chest[2] - at[2]);
            fighter.Strafe = 0;
            if (apart > spec.Reach)
            {
                fighter.Move = Js.Min(1, (apart - spec.Reach) * 2 + 0.3);
                return true;
            }
            fighter.Move = 0;
            IntentFns.Perform(world, fighter, "pin");
            return true;
        }

        // ---- ai.js:3022 couchedCharge ------------------------------------------------------------------------------------------------------

        /// <summary>The couched charge (style.couchedCharge): true while it has him, running in or the blow under way.</summary>
        public static bool CouchedCharge(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, double distance)
        {
            StyleCouchedCharge charge = style.CouchedCharge;
            if (charge.SaddleOnly == true && fighter.Mount == null) return false;
            if (fighter.Couched == JsValue.Of("done") || !Held(fighter) || fighter.Weapon.Kind != style.Weapon) return false;
            Punch punch = fighter.Punch;
            if (fighter.Couched == JsValue.Of("striking"))
            {
                if (punch?.TypeValue == charge.Move)
                {
                    fighter.Move = 1;
                    fighter.Running = true;
                    return true;
                }
                fighter.Couched = JsValue.Of("done");
                return false;
            }
            if (punch != null || fighter.Clinch != null || fighter.Slot != null) return false;
            double reach = Moves.MoveRange(world.Tables.Moves.All[charge.Move], fighter.Body, new MoveWeaponOf(fighter.Weapon.Spec)) + opponent.Body.Lengths.HeadRadius;
            // (`couched` holds the strings 'striking' and 'done', or this, his while to back off in: the census' Couching since B-CEN.)
            if (fighter.Couched.IsNullish) fighter.Couched = JsValue.OfObject(new Couching { BackUntil = world.Time + N(charge.BackFor) });
            // Inside the point (he came on, `pointBand` m inside the lance's reach): back off for room, a while at most, then couch it anyway.
            // (`fighter.couched.backUntil` of anything but the object is undefined, and the comparison false.)
            if (distance < reach - N(charge.PointBand) && world.Time < ((fighter.Couched.Object as Couching)?.BackUntil ?? double.NaN))
            {
                fighter.Move = -1;
                fighter.Strafe = 0;
                return true;
            }
            fighter.Move = 1;
            fighter.Running = true;
            fighter.Strafe = 0;
            // Within `couchFrom` m beyond the reach the lance is couched on the line to his middle and carried in at the run;
            // the move drives it home when the point is near him (MOVES couched).
            if (distance <= reach + N(charge.CouchFrom) && IntentFns.ThrowPunch(world, fighter, charge.Move, "body")) fighter.Couched = JsValue.Of("striking");
            return true;
        }

        // ---- ai.js:4066 keepAway, :4095 runFromFire, :4418 escapePoint ----------------------------------------------------------------------

        /// <summary>Passive: away from whoever is nearest (escapePoint, kept a while), hands up when one swings.</summary>
        public static void KeepAway(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            var ai = d.Ai.Ai;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            var enemies = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (FoeOf(d, world, fighter, world.Fighters[i]) && world.Fighters[i].State == "up") enemies.Add(world.Fighters[i]);
            Fighter nearest = opponent;
            double nearestDistance = double.PositiveInfinity;
            for (int i = 0; i < enemies.Count; i++)
            {
                double distance = JsMath.Hypot(HipX(enemies[i]) - at[0], HipZ(enemies[i]) - at[2]);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = enemies[i];
                }
            }
            if (nearestDistance < ai.Passive.SafeDistance)
            {
                fighter.AiEscapeAge = (fighter.AiEscapeAge ?? double.PositiveInfinity) + dt;
                if (fighter.AiEscape == null || fighter.AiEscapeAge > ai.GunKite.Rethink)
                {
                    fighter.AiEscape = EscapePoint(d, world, fighter, nearest);
                    fighter.AiEscapeAge = 0;
                }
                fighter.GoTo = fighter.AiEscape;
                fighter.Move = fighter.Panicked == true && BattleField(d, world, fighter) ? ai.Rout.Pace : 1;
                fighter.Running = fighter.Stamina > ai.Passive.RunWhile;
            }
            else fighter.Move = 0;
            if (fighter.Panicked == true && BattleField(d, world, fighter)) return;
            if (fighter.Defence != null) return;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].Punch != null && enemies[i].Punch.Target == fighter.Id)
                {
                    IntentFns.Perform(world, fighter, "guard");
                    return;
                }
            }
        }

        /// <summary>A man on fire runs for open ground away from his man (escapePoint), flat out while his wind lasts.</summary>
        public static void RunFromFire(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            var ai = d.Ai.Ai;
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.AiEscapeAge = (fighter.AiEscapeAge ?? double.PositiveInfinity) + dt;
            if (fighter.AiEscape == null || fighter.AiEscapeAge > ai.GunKite.Rethink)
            {
                fighter.AiEscape = EscapePoint(d, world, fighter, opponent);
                fighter.AiEscapeAge = 0;
            }
            fighter.GoTo = fighter.AiEscape;
            fighter.Move = 1;
            fighter.Strafe = 0;
            fighter.Running = fighter.Stamina > ai.Passive.RunWhile;
        }

        /// <summary>Where to run (AI.gunKite): of the points a stride off all round, the farthest from him with room behind it, not past him.</summary>
        public static double[] EscapePoint(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            double[] safe = StageHooks.AskEscape(world, fighter, opponent);
            if (safe != null) return safe;
            var ai = d.Ai.Ai;
            var kite = ai.GunKite;
            double[] me = { HipX(fighter), HipZ(fighter) };
            double[] him = { HipX(opponent), HipZ(opponent) };
            double[] toHim = V3.Normalize(new[] { him[0] - me[0], 0, him[1] - me[1] });
            double[] best = null;
            double bestScore = double.NegativeInfinity;
            for (double index = 0; index < kite.Directions; index += 1)
            {
                double angle = (index / kite.Directions) * Math.PI * 2;
                double[] way = { JsMath.Cos(angle), JsMath.Sin(angle) };
                double limitX = world.Arena.HalfX - kite.WallMargin;
                double limitZ = world.Arena.HalfZ - kite.WallMargin;
                double[] at = { Js.Max(-limitX, Js.Min(limitX, me[0] + way[0] * kite.Stride)), Js.Max(-limitZ, Js.Min(limitZ, me[1] + way[1] * kite.Stride)) };
                double fromHim = JsMath.Hypot(at[0] - him[0], at[1] - him[1]);
                double toward = way[0] * toHim[0] + way[1] * toHim[2];
                double score = fromHim + kite.RoomWeight * Js.Min(Room(world, at), 2) - kite.PastWeight * Js.Max(0, toward) - ai.Cohesion.Escape * StrayFromLeader(d, world, fighter, at);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = new[] { at[0], 0, at[1] };
                }
            }
            return best;
        }
    }
}
