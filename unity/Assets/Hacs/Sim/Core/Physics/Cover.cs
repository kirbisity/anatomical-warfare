// src/physics/cover.js (slice C7.5c): what a battle's works do to the missiles crossing them (a screen's Poncelet stress), and how much
// of a man the enemy can get at from where they stand (exposureOf). COVER is world.Tables.Shot.Cover. The works themselves are
// fieldworks.js's (C7.5d: worksOf, FieldWorks.WorksOf over the world's memo since A8a; walkingDistance), and physics.js's hostile, inFight, point.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>A hand missile as a screen meets it (missileOf): `{ area, joules }`.</summary>
    public struct ScreenMissile
    {
        public double Area;
        public double Joules;
    }

    /// <summary>screenOnPath's result: `{ s, wall, point, cost, stops, left }`.</summary>
    public sealed class ScreenHit
    {
        public double S;
        public Wall Wall;
        public double[] Point;
        public double Cost;
        public bool Stops;
        public double Left;
    }

    /// <summary>One enemy's look at him in exposureOf's `weigh`: `{ weight, from, head, apart }`.</summary>
    internal sealed class CoverLook
    {
        public double Weight;
        public double[] From;
        public double[] Head;
        public double Apart;
    }

    public static class CoverFns
    {
        /// <summary>The frontal area (m²) and energy (J) a hand missile meets a screen with: a fired weapon's shot, or an arrow (`spec` null: none).</summary>
        public static ScreenMissile MissileOf(Tables t, WeaponSpec spec, double energy)
        {
            CoverTable cover = t.Shot.Cover;
            if (spec == null || spec.Bow == true || spec.Shot?.Bolt == true) return new ScreenMissile { Area = cover.ArrowArea, Joules = energy };
            return new ScreenMissile { Area = cover.BallArea, Joules = energy };
        }

        /// <summary>`missileOf({ bow: true }, energy)`: an arrow's (the source's literal spec, whose only key is `bow`).</summary>
        public static ScreenMissile ArrowMissile(Tables t, double energy) => new ScreenMissile { Area = t.Shot.Cover.ArrowArea, Joules = energy };

        /// <summary>
        /// The first screen on a missile's way from `from` to `to` (world points), below its top where it crosses: { s (share of the way),
        /// point, wall, cost (J it would take to go through), stops (its `missile.joules` not enough), left (J after it) }, or null.
        /// </summary>
        public static ScreenHit ScreenOnPath(World world, double[] from, double[] to, ScreenMissile missile)
        {
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            if (works?.Screens == null || works.Screens.Count == 0) return null;
            double dx = to[0] - from[0];
            double dz = to[2] - from[2];
            double bestS = double.NaN;
            Wall bestWall = null;
            for (int index = 0; index < works.Screens.Count; index += 1)
            {
                Wall wall = works.Screens[index];
                // Where the way's line meets the wall's on the floor (both as segments).
                double ex = wall.B[0] - wall.A[0];
                double ez = wall.B[1] - wall.A[1];
                double denominator = dx * ez - dz * ex;
                if (Math.Abs(denominator) < 1e-12) continue;
                double rx = wall.A[0] - from[0];
                double rz = wall.A[1] - from[2];
                double s = (rx * ez - rz * ex) / denominator;
                double t = (rx * dz - rz * dx) / denominator;
                if (s < 0 || s > 1 || t < 0 || t > 1) continue;
                double y = from[1] + (to[1] - from[1]) * s;
                if (y > wall.ScreenHeight || y < 0) continue;
                if (bestWall != null && s >= bestS) continue;
                bestS = s;
                bestWall = wall;
            }
            if (bestWall == null) return null;
            double cost = world.Tables.Shot.Cover.StressOf(bestWall.Cover.Material) * missile.Area * bestWall.Cover.Thick;
            return new ScreenHit
            {
                S = bestS, Wall = bestWall, Point = new[] { from[0] + dx * bestS, from[1] + (to[1] - from[1]) * bestS, from[2] + dz * bestS },
                Cost = cost, Stops = missile.Joules <= cost, Left = Js.Max(0, missile.Joules - cost),
            };
        }

        /// <summary>Whether a missile from `from` to `to` gets there (no screen on the way stops it).</summary>
        public static bool ScreensClear(World world, double[] from, double[] to, ScreenMissile missile)
        {
            ScreenHit hit = ScreenOnPath(world, from, to, missile);
            return !(hit != null && hit.Stops);
        }

        /// <summary>The missile a man looses (an arrow, a ball), for what a screen does to it; null if he has none ready to loose.</summary>
        private static ScreenMissile? CoverMissileOfMan(Tables t, Fighter enemy)
        {
            WeaponSpec spec = enemy.Weapon != null && enemy.Weapon.Held ? enemy.Weapon.Spec : null;
            if (spec?.Ranged != true) return null;
            if (spec.Bow == true) return new ScreenMissile { Area = t.Shot.Cover.ArrowArea, Joules = t.Weapons.Arrow.Joules };
            if (spec.Shot?.Flame == true || spec.Shot == null) return null;
            return MissileOf(t, spec, spec.Shot.Energy ?? 1000);
        }

        /// <summary>The share of his head, chest and hips (COVER.marks) a missile has a clear way to, loosed by a man whose hips stand at `from` ([x, z]) with his head at `head`.</summary>
        private static double CoverSeenFrom(World world, Fighter fighter, double[] from, double[] head, ScreenMissile missile, double known = double.NaN)
        {
            CoverTable spec = world.Tables.Shot.Cover;
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            // (`known`: that very Hypot, already made by the caller, whose `from` is the shooter's own hips; NaN: not given.)
            double apart = known == known ? known : JsMath.Hypot(from[0] - atX, from[1] - atZ);
            double @out = spec.ShooterOut / Js.Max(spec.ShooterOut, apart);
            V3Pool pool = world.Engine.Physics.Vec;
            int slots = pool.Mark();
            double[] muzzle = pool.Of(head[0] + (atX - from[0]) * @out, head[1] - spec.ShooterUp, head[2] + (atZ - from[1]) * @out);
            double seen = 0;
            // (One array for each mark in turn: ScreensClear reads it and keeps nothing.)
            double[] mark = pool.Take();
            for (int index = 0; index < spec.MarkParts.Length; index += 1)
            {
                int at = spec.MarkParticles[index] * 3;
                mark[0] = fighter.X[at];
                mark[1] = fighter.X[at + 1];
                mark[2] = fighter.X[at + 2];
                mark[1] += spec.MarkUps[index];
                if (ScreensClear(world, muzzle, mark, missile)) seen += 1;
            }
            pool.Release(slots);
            return seen / spec.MarkParts.Length;
        }

        /// <summary>
        /// How much of him the enemy round him can get at (0 nothing, 1 all), from the geometry of the works; on open ground 1. Kept in
        /// `fighter.exposure`. `strength` (null: `() => 1`): what each enemy counts for.
        /// </summary>
        public static double ExposureOf(World world, Fighter fighter, Func<Fighter, double> strength = null)
        {
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            if (works == null) return 1;
            Exposure cached = fighter.Exposure;
            CoverTable spec = world.Tables.Shot.Cover;
            if (cached != null && world.Time - cached.At < spec.Every && world.Time >= cached.At) return cached.Value;
            double[] at = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
            // (The enemies are the men world.Fighters holds, in its order, who pass the test below: it is read where the list was, not kept in one.)
            List<Fighter> everyone = world.Fighters;
            // One look at a time, in these: each is read at once and none kept (the look's From, Head and Apart, as the source's `{ weight, from, head, apart }`).
            var look = new CoverLook();
            double[] fromOf = new double[2], toOf = new double[2];
            double[] headOf = new double[3];
            double Strength(Fighter enemy) => strength == null ? 1 : strength(enemy);
            // How much of him one of them can get at from `from` ([x, z], his hips; his head `head`), `apart` m off.
            double ReachFrom(Fighter enemy, double[] from, double[] head, double apart, bool fromHips)
            {
                ScreenMissile? missile = CoverMissileOfMan(world.Tables, enemy);
                return missile != null ? CoverSeenFrom(world, fighter, from, head, missile.Value, fromHips ? apart : double.NaN) : Js.Min(1, Js.Max(0.05, apart) / Js.Max(0.05, ShotPending.WalkingDistance(world, from, at)));
            }
            // Those within sight, by how near (`near` false), or, none yet within sight, what the works will leave open of him when they come, each as
            // if come on along his line to `near` m of him (true).
            double? Weigh(bool coming)
            {
                double weighed = 0;
                double open = 0;
                // (Within sight only, by how near: a man whose offset's square is clearly past sight's is skipped before the tests and the Hypot, which
                // would only have skipped him after them; a NaN offset fails this test and goes the long way.)
                double sightLimit = !coming && spec.Sight > 0 && spec.Sight < 1e9 ? spec.Sight * (1 + 1e-9) : double.PositiveInfinity;
                sightLimit *= sightLimit;
                for (int index = 0; index < everyone.Count; index += 1)
                {
                    Fighter enemy = everyone[index];
                    double offsetX = enemy.X[P.Pelvis * 3] - at[0], offsetZ = enemy.X[P.Pelvis * 3 + 2] - at[1];
                    if (offsetX * offsetX + offsetZ * offsetZ > sightLimit) continue;
                    if (!(ShotPending.Hostile(enemy, fighter) && enemy.Dormant != true && enemy.Hidden != true && ShotPending.InFight(enemy))) continue;
                    fromOf[0] = enemy.X[P.Pelvis * 3];
                    fromOf[1] = enemy.X[P.Pelvis * 3 + 2];
                    double[] from = fromOf;
                    double apart = JsMath.Hypot(from[0] - at[0], from[1] - at[1]);
                    if (!coming)
                    {
                        if (apart >= spec.Sight) continue;
                        look.Weight = Strength(enemy) * Js.Min(1, (spec.Sight - apart) / (spec.Sight - spec.Near));
                        look.From = from;
                        headOf[0] = enemy.X[P.Head * 3];
                        headOf[1] = enemy.X[P.Head * 3 + 1];
                        headOf[2] = enemy.X[P.Head * 3 + 2];
                        look.Head = headOf;
                        look.Apart = apart;
                    }
                    else
                    {
                        double share = spec.Near / Js.Max(spec.Near, apart);
                        toOf[0] = at[0] + (from[0] - at[0]) * share;
                        toOf[1] = at[1] + (from[1] - at[1]) * share;
                        double head0 = enemy.X[P.Head * 3], head1 = enemy.X[P.Head * 3 + 1], head2 = enemy.X[P.Head * 3 + 2];
                        look.Weight = Strength(enemy);
                        look.From = toOf;
                        headOf[0] = toOf[0] + head0 - from[0];
                        headOf[1] = head1;
                        headOf[2] = toOf[1] + head2 - from[1];
                        look.Head = headOf;
                        look.Apart = Js.Min(apart, spec.Near);
                    }
                    if (look.Weight <= 0) continue;
                    weighed += look.Weight;
                    open += look.Weight * ReachFrom(enemy, look.From, look.Head, look.Apart, !coming);
                }
                return weighed > 0 ? open / weighed : (double?)null;
            }
            double? value = Weigh(false);
            double result = value ?? Weigh(true) ?? 1;
            fighter.Exposure = new Exposure { At = world.Time, Value = result };
            return result;
        }
    }
}
