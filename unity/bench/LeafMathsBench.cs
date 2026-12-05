using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The leaf-maths workloads (slice C3a): terrain.js, ballistics.js, overdraft.js and press.js. The same as the "leaf maths" section of Tools~/bench/bench.mjs
    /// (same names, same inputs from the same LCG, same checksums). Only paths with no transcendental on them (no sin/cos/exp/pow/cbrt: yaw 0 solids, projectiles
    /// with a calibre) so the checksums are bit-equal across V8 and .NET.
    /// </summary>
    internal sealed class PressBenchBody : IPressBody
    {
        public double MassKg { get; set; }
    }

    internal sealed class BenchMan : IOverdraftFighter, IPressFighter
    {
        public int Id { get; set; }
        public string State { get; set; } = "up";
        public PressBenchBody Body { get; set; }
        IPressBody IPressFighter.Body => Body;
        public bool HasMount { get; set; }
        public bool Crawling { get; set; }
        public bool Air { get; set; }
        public bool Dormant { get; set; }
        public double[] GroundSlope { get; set; }
        public PressRecord Press { get; set; }
        public double[] Knock { get; set; }
        public double[] RootVelocity { get; set; }
        public bool Player { get; set; }
        public bool Overdraw { get; set; }
        public double Stamina { get; set; } = 1;
        public double? FaintGrace { get; set; }
        public bool FaintDue { get; set; }
        public double? WindDebt { get; set; }
        public double? Blackout { get; set; }
    }

    internal sealed class BenchWorld : IPressWorld
    {
        public IReadOnlyList<IPressFighter> Fighters { get; set; }
        public PressContacts Press { get; set; }
    }

    internal static class LeafMathsBench
    {
        private const int TerrainQueries = 400_000;
        private const int Flights = 60;
        private const int Draws = 3_000_000;
        private const int PressMen = 40;
        private const int PressSteps = 400;

        private static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        // The inputs' own stream: the LCG of test/terrain.test.js (doubles on both sides: the same rounding).
        private sealed class Lcg
        {
            private double _seed;
            public Lcg(double seed) { _seed = seed; }
            public double Next()
            {
                _seed = (_seed * 1103515245 + 12345) % 2147483648;
                return _seed / 2147483648;
            }
        }

        public static void Add(List<KeyValuePair<string, Func<string>>> workloads, Tables tables)
        {
            Config config = tables.Config;
            BallisticsSpec ballistics = tables.Ballistics;

            workloads.Add(new KeyValuePair<string, Func<string>>("terrain.query", () =>
            {
                var solids = new List<SolidSpec>
                {
                    Terrain.SlabOf(new double[] { 0, 0 }, new double[] { 60, 60 }, 0),
                    Terrain.StairsOf(new double[] { 4, 4 }, new double[] { 6, 3 }, 12, 0, 0.2),
                    Terrain.RampOf(new double[] { -10, 6 }, new double[] { 8, 4 }, 0, 1.5),
                    Terrain.SlabOf(new double[] { -9, -10 }, new double[] { 6, 4 }, 2.4, 0, 1),
                    Terrain.WallOf(new double[] { 12, 0 }, new double[] { 0.4, 14 }, 0, 2.2),
                    Terrain.WallOf(new double[] { -4, -4 }, new double[] { 8, 0.3 }, 0, 1.0),
                    Terrain.CeilingOf(new double[] { 14, -14 }, new double[] { 6, 6 }, 3),
                };
                TerrainData terrain = Terrain.CreateTerrain(config, solids);
                var random = new Lcg(777);
                double sum = 0;
                int moved = 0, blocked = 0;
                for (int i = 0; i < TerrainQueries; i++)
                {
                    double x = (random.Next() - 0.5) * 50;
                    double z = (random.Next() - 0.5) * 50;
                    double y = random.Next() * 4;
                    double floor = Terrain.FloorAt(terrain, x, z, y);
                    if (floor > double.NegativeInfinity) sum += floor;
                    if (i % 4 == 0)
                    {
                        var at = new double[] { x, z };
                        if (Terrain.PushOut(config, terrain, at, 0.3, y - 0.5, y + 1.2)) { moved++; sum += at[0] + at[1]; }
                    }
                    if (i % 8 == 0 && Terrain.RayBlocked(terrain, new double[] { x, z }, new double[] { z, x }, 1.5)) blocked++;
                    if (i % 16 == 0) sum += Terrain.SweepReach(terrain, new double[] { x, 1.5, z }, new double[] { 0.6, 0, 0.8 }, 12);
                }
                return R(sum) + ":" + moved + ":" + blocked;
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("ballistics.flight", () =>
            {
                double sum = 0;
                for (int f = 0; f < Flights; f++)
                {
                    // (A fresh projectile each time: its drag shape and range table are made again, as the first shot of a fight makes them.)
                    var projectile = new Projectile { Kg = 0.0125, Velocity = 700 + f * 4, Curve = "g7", Bc = 0.55, Calibre = 0.00762 };
                    RangeTable table = Ballistics.RangeTableOf(ballistics, projectile);
                    sum += table.Speed[table.Speed.Count - 1] + table.Drop[table.Drop.Count - 1];
                    for (int d = 0; d < 400; d += 7) sum += Ballistics.AtRange(ballistics, projectile, d + 0.5).Joules;
                    List<FlightChord> chords = Ballistics.TraceFlight(ballistics, projectile, new double[] { 0, 1.4, 0 }, new double[] { projectile.Velocity, f, 0.5 }, 0);
                    sum += chords.Count + chords[chords.Count - 1].To[0];
                }
                return R(sum);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("overdraft.draw", () =>
            {
                var random = new Lcg(31);
                var man = new BenchMan { Player = true, Stamina = 1 };
                double sum = 0;
                for (int i = 0; i < Draws; i++)
                {
                    man.Player = (i & 3) != 0;
                    Overdraft.DrawStamina(config, man, random.Next() * 0.02 - 0.004);
                    sum += Overdraft.FatigueScale(config, man.Stamina) + Overdraft.OverdraftDepth(config, man.Stamina) + Overdraft.RecoveryShare(config, man.Stamina) + Overdraft.StaminaBarOf(config, man.Stamina).Fill;
                    if (man.Stamina > 1) man.Stamina = 1;
                }
                return R(sum) + ":" + R(man.Stamina);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("press.solve", () =>
            {
                var men = new List<BenchMan>();
                for (int i = 0; i < PressMen; i++)
                {
                    var man = new BenchMan { Id = i, State = "up", Body = new PressBenchBody { MassKg = 70 + (i % 5) * 6 }, Knock = new double[] { 0, 0, 0 }, RootVelocity = new double[] { 0, 0 } };
                    if (i % 7 == 3) man.GroundSlope = new double[] { -0.1, 0.02 };
                    men.Add(man);
                }
                var world = new BenchWorld { Fighters = men };
                var random = new Lcg(5);
                double sum = 0;
                for (int step = 0; step < PressSteps; step++)
                {
                    for (int i = 0; i + 1 < PressMen; i++)
                    {
                        if (random.Next() < 0.9) Press.RecordContact(world, men[i + 1], men[i], new double[] { 1, 0, 0.1 * (random.Next() - 0.5) }, 0.02);
                        if (i + 2 < PressMen && random.Next() < 0.3) Press.RecordContact(world, men[i + 2], men[i], new double[] { 0.9, 0, 0.3 }, 0.01);
                    }
                    for (int i = 0; i < PressMen; i++) Press.SetDrive(config, men[i], i < PressMen / 2 ? new double[] { 1, 0 } : new double[] { 0, 0 }, 1);
                    Press.SolvePress(config, world, 1.0 / 60, one => 0.8);
                    for (int i = 0; i < PressMen; i++)
                    {
                        sum += men[i].Press.Load + men[i].Knock[0] + men[i].Knock[2];
                        men[i].Knock[0] *= 0.9;
                        men[i].Knock[2] *= 0.9;
                    }
                }
                return R(sum);
            }));
        }
    }
}
