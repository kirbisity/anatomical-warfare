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
    public sealed class ScreenMissile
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
        private static ScreenMissile CoverMissileOfMan(Tables t, Fighter enemy)
        {
            WeaponSpec spec = enemy.Weapon != null && enemy.Weapon.Held ? enemy.Weapon.Spec : null;
            if (spec?.Ranged != true) return null;
            if (spec.Bow == true) return new ScreenMissile { Area = t.Shot.Cover.ArrowArea, Joules = t.Weapons.Arrow.Joules };
            if (spec.Shot?.Flame == true || spec.Shot == null) return null;
            return MissileOf(t, spec, spec.Shot.Energy ?? 1000);
        }

        /// <summary>The share of his head, chest and hips (COVER.marks) a missile has a clear way to, loosed by a man whose hips stand at `from` ([x, z]) with his head at `head`.</summary>
        private static double CoverSeenFrom(World world, Fighter fighter, double[] from, double[] head, ScreenMissile missile)
        {
            CoverTable spec = world.Tables.Shot.Cover;
            double[] at = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
            double apart = JsMath.Hypot(from[0] - at[0], from[1] - at[1]);
            double @out = spec.ShooterOut / Js.Max(spec.ShooterOut, apart);
            double[] muzzle = { head[0] + (at[0] - from[0]) * @out, head[1] - spec.ShooterUp, head[2] + (at[1] - from[1]) * @out };
            double seen = 0;
            for (int index = 0; index < spec.MarkParts.Length; index += 1)
            {
                double[] mark = ShotPending.Point(fighter.X, spec.MarkParticles[index]);
                mark[1] += spec.MarkUps[index];
                if (ScreensClear(world, muzzle, mark, missile)) seen += 1;
            }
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
            var enemies = new List<Fighter>();
            for (int index = 0; index < world.Fighters.Count; index += 1)
            {
                Fighter enemy = world.Fighters[index];
                if (ShotPending.Hostile(enemy, fighter) && enemy.Dormant != true && enemy.Hidden != true && ShotPending.InFight(enemy)) enemies.Add(enemy);
            }
            double Strength(Fighter enemy) => strength == null ? 1 : strength(enemy);
            // How much of him one of them can get at from `from` ([x, z], his hips; his head `head`), `apart` m off.
            double ReachFrom(Fighter enemy, double[] from, double[] head, double apart)
            {
                ScreenMissile missile = CoverMissileOfMan(world.Tables, enemy);
                return missile != null ? CoverSeenFrom(world, fighter, from, head, missile) : Js.Min(1, Js.Max(0.05, apart) / Js.Max(0.05, ShotPending.WalkingDistance(world, from, at)));
            }
            double? Weigh(Func<Fighter, double[], double, CoverLook> seen)
            {
                double weighed = 0;
                double open = 0;
                for (int index = 0; index < enemies.Count; index += 1)
                {
                    Fighter enemy = enemies[index];
                    double[] from = { enemy.X[P.Pelvis * 3], enemy.X[P.Pelvis * 3 + 2] };
                    double apart = JsMath.Hypot(from[0] - at[0], from[1] - at[1]);
                    CoverLook each = seen(enemy, from, apart);
                    if (each == null || each.Weight <= 0) continue;
                    weighed += each.Weight;
                    open += each.Weight * ReachFrom(enemy, each.From, each.Head, each.Apart);
                }
                return weighed > 0 ? open / weighed : (double?)null;
            }
            // Those within sight, by how near.
            double? value = Weigh((enemy, from, apart) => apart >= spec.Sight ? null : new CoverLook { Weight = Strength(enemy) * Js.Min(1, (spec.Sight - apart) / (spec.Sight - spec.Near)), From = from, Head = ShotPending.Point(enemy.X, P.Head), Apart = apart });
            // None of them yet within sight: what the works will leave open of him when they come, each as if come on along his line to `near` m of him.
            double result = value ?? Weigh((enemy, from, apart) =>
            {
                double share = spec.Near / Js.Max(spec.Near, apart);
                double[] to = { at[0] + (from[0] - at[0]) * share, at[1] + (from[1] - at[1]) * share };
                double[] head = ShotPending.Point(enemy.X, P.Head);
                return new CoverLook { Weight = Strength(enemy), From = to, Head = new[] { to[0] + head[0] - from[0], head[1], to[1] + head[2] - from[1] }, Apart = Js.Min(apart, spec.Near) };
            }) ?? 1;
            fighter.Exposure = new Exposure { At = world.Time, Value = result };
            return result;
        }
    }
}
