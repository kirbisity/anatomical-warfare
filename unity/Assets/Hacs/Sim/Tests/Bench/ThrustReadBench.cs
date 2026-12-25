// A measurement, not a test: where a landed thrust's speed comes from. For each blade blow that lands: how much room the hands had (from
// the hand as the drive began to the place struck, less the weapon's length: under 0, the mark was nearer than the weapon is long), how far
// the hand went along the line in the drive, and the speed along the line just before it landed, kept apart: the arms' (the hand against his
// own hips), his own going, the other man's coming, and the blade's turning (how fast the place struck was moving by the turn alone).
// dotnet test unity/dotnet-sim -c Release --filter Name~ThrustsAreRead, with HACS_SCENES, HACS_SEEDS, HACS_SECONDS, HACS_BENCH_OUT.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    [Explicit("a measurement: run by name")]
    public class ThrustReadBench
    {
        private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out int v) && v > 0 ? v : fallback;
        private static readonly double[] Rooms = { -0.4, -0.1, 0.1, 0.4 };
        private static readonly string[] RoomNames = { "the mark over 0.4 m inside the weapon's length", "0.1 to 0.4 m inside", "at its length (within 0.1 m)", "0.1 to 0.4 m of room", "over 0.4 m of room" };

        internal sealed class Blow
        {
            public string Weapon, Mode, Where;
            public bool Haft;
            public double Room, Travel, Arms, Own, His, Turn, Speed, Energy, Joules, Apart, Along;
            public List<string> Effects;
        }

        private sealed class Drive { public Punch Stroke; public double[] From; public bool Begun; }

        private static double[] P3(double[] a, int i) => new[] { a[i * 3], a[i * 3 + 1], a[i * 3 + 2] };
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double Len(double[] a) => Math.Sqrt(Dot(a, a));

        private sealed class Snap { public double[] X, V; public double[][] Dir = new double[2][], Before = new double[2][]; }

        private static List<Blow> Fought(string scene, int seed, double most)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            var blows = new List<Blow>();
            Fighter[] men = { world.Fighters[0], world.Fighters[1] };
            var drives = new[] { new[] { new Drive(), new Drive() }, new[] { new Drive(), new Drive() } };
            var snaps = new[] { new Snap(), new Snap() };
            int read = 0;
            double dt = 1.0 / 60;
            while (world.Time < most && world.Verdict == null)
            {
                // (The state before the step the blow lands in: the contact changes the hand's speed.)
                for (int i = 0; i < 2; i++)
                {
                    snaps[i].X = (double[])men[i].X.Clone();
                    snaps[i].V = (double[])men[i].V.Clone();
                    for (int k = 0; k < 2; k++)
                    {
                        Weapon w = k == 0 ? men[i].Weapon : men[i].OffWeapon;
                        snaps[i].Before[k] = snaps[i].Dir[k];
                        snaps[i].Dir[k] = w?.Dir == null ? null : (double[])w.Dir.Clone();
                    }
                }
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                for (int i = 0; i < 2; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        Weapon w = k == 0 ? men[i].Weapon : men[i].OffWeapon;
                        Drive d = drives[i][k];
                        Punch stroke = w == null || !w.Held ? null : Arms.StrokeOf(men[i], w);
                        if (stroke != d.Stroke) { d.Stroke = stroke; d.Begun = false; d.From = null; }
                        if (stroke != null && !d.Begun && stroke.T >= (stroke.Spec.Windup ?? 0))
                        {
                            d.Begun = true;
                            int hand = w.Main == "l" ? P.LHand : P.RHand;
                            d.From = P3(men[i].X, hand).Concat(P3(men[i].X, P.Pelvis)).ToArray();
                        }
                    }
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Kind != "landed" || !e.Attacker.HasValue || !e.Defender.HasValue || e.Point == null) continue;
                    int i = men[0].Id == e.Attacker.Value ? 0 : men[1].Id == e.Attacker.Value ? 1 : -1;
                    if (i < 0 || men[1 - i].Id != e.Defender.Value) continue;
                    int k = e.Off == true ? 1 : 0;
                    Weapon w = k == 0 ? men[i].Weapon : men[i].OffWeapon;
                    Drive d = drives[i][k];
                    Snap mine = snaps[i], other = snaps[1 - i];
                    if (w == null || e.Weapon == null || d.From == null || mine.Dir[k] == null) continue;
                    int hand = w.Main == "l" ? P.LHand : P.RHand;
                    double[] line = mine.Dir[k];
                    double[] handNow = P3(mine.X, hand), hips = P3(mine.X, P.Pelvis);
                    double[] start = { d.From[0], d.From[1], d.From[2] }, startHips = { d.From[3], d.From[4], d.From[5] };
                    double along = Len(Sub(e.Point, handNow));
                    double turn = 0;
                    if (mine.Before[k] != null) turn = Len(Sub(line, mine.Before[k])) / dt * along;
                    blows.Add(new Blow
                    {
                        Weapon = w.Kind + " " + (w.Spec.Length ?? 0).ToString("0.00", CultureInfo.InvariantCulture) + " m", Mode = e.Mode ?? "", Haft = e.Haft == true, Where = e.Target.Text,
                        Room = Len(Sub(e.Point, start)) - (w.Spec.Length ?? 0),
                        Travel = Dot(Sub(Sub(handNow, hips), Sub(start, startHips)), line),
                        Arms = Dot(Sub(P3(mine.V, hand), P3(mine.V, P.Pelvis)), line),
                        Own = Dot(P3(mine.V, P.Pelvis), line),
                        His = -Dot(P3(other.V, P.Pelvis), line),
                        Turn = turn, Speed = e.Speed ?? 0, Energy = e.Energy ?? 0, Joules = e.PointJoules ?? 0, Along = along,
                        Apart = Math.Sqrt(Math.Pow(mine.X[P.Pelvis * 3] - other.X[P.Pelvis * 3], 2) + Math.Pow(mine.X[P.Pelvis * 3 + 2] - other.X[P.Pelvis * 3 + 2], 2)),
                        Effects = e.Effects,
                    });
                }
            }
            return blows;
        }

        private static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        private static double Mid(IEnumerable<double> of) { var s = of.OrderBy(x => x).ToList(); return s.Count == 0 ? 0 : s[s.Count / 2]; }
        private static int Room(double room) { int k = 0; while (k < Rooms.Length && room >= Rooms[k]) k++; return k; }

        [Test]
        public void ThrustsAreRead()
        {
            string[] scenes = (Environment.GetEnvironmentVariable("HACS_SCENES") ?? "mingGuandao:ronin").Split(',');
            int seeds = Env("HACS_SEEDS", 60);
            double most = Env("HACS_SECONDS", 90);
            var jobs = new List<(int scene, int seed)>();
            for (int at = 0; at < scenes.Length; at++) for (int seed = 1; seed <= seeds; seed++) jobs.Add((at, seed));
            var found = new List<Blow>[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Env("HACS_THREADS", 4) }, j => found[j] = Fought(scenes[jobs[j].scene], jobs[j].seed, most));
            var o = new StringBuilder("## landed blade blows by the room the hands had, " + seeds + " seeds a duel to " + most + " s: " + string.Join(", ", scenes) + "\n\n"
                + "Speeds are along the blade's line in the step before the blow, m/s (medians): the arms' (hand against his own hips), his own going, the other's coming, and the turning (the place struck, by the blade's turn alone, any way). Travel: how far the hand went along the line since the drive began, m.\n");
            foreach (var weapon in found.SelectMany(b => b).GroupBy(b => b.Weapon).OrderBy(g => g.Key))
            {
                o.Append("\n### ").Append(weapon.Key).Append("\n| blow | room | n | hips apart m | travel m | under 5 cm travel % | arms | own going | other's coming | turning | told speed | energy J | point J | what it did |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
                foreach (var kind in weapon.GroupBy(b => b.Haft ? "haft" : b.Mode).OrderBy(g => g.Key))
                    foreach (var room in kind.GroupBy(b => Room(b.Room)).OrderBy(g => g.Key))
                    {
                        var all = room.ToList();
                        var effects = all.Where(b => b.Effects != null).SelectMany(b => b.Effects).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " " + g.Count());
                        o.Append("| ").Append(kind.Key).Append(" | ").Append(RoomNames[room.Key]).Append(" | ").Append(all.Count).Append(" | ").Append(F(Mid(all.Select(b => b.Apart)))).Append(" | ").Append(F(Mid(all.Select(b => b.Travel))))
                            .Append(" | ").Append(F(100.0 * all.Count(b => b.Travel < 0.05) / all.Count, "0")).Append(" | ").Append(F(Mid(all.Select(b => b.Arms)), "0.0")).Append(" | ").Append(F(Mid(all.Select(b => b.Own)), "0.0"))
                            .Append(" | ").Append(F(Mid(all.Select(b => b.His)), "0.0")).Append(" | ").Append(F(Mid(all.Select(b => b.Turn)), "0.0")).Append(" | ").Append(F(Mid(all.Select(b => b.Speed)), "0.0"))
                            .Append(" | ").Append(F(Mid(all.Select(b => b.Energy)), "0")).Append(" | ").Append(F(Mid(all.Select(b => b.Joules)), "0")).Append(" | ").Append(string.Join(", ", effects)).Append(" |\n");
                    }
            }
            string text = o.ToString();
            TestContext.Progress.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, text);
        }
    }
}
