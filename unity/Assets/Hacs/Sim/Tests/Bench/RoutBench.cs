using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// How a side breaks in the proof's custom battle (BigBattleBench's file: England's commons against ashigaru, one line each, 8 m apart): each second, per side, the men standing,
    /// broken, off the field and down, and the share that has been within 3 m of an enemy; for every man who breaks, what he felt (his fear, its terms off the field, his nerve against
    /// the nearest enemy, the runners beside him) and whether fear alone broke him or he went after runners. HACS_ROUT_MEN (150), HACS_ROUT_KINDS (ej,je,ee,jj: who is red and who
    /// blue, e the English picks, j the Japanese), HACS_SEEDS (3), HACS_ROUT_FOR (45 s), HACS_BENCH_OUT.
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class RoutBench
    {
        private static readonly string[] English = { "commons.rebel.pitchfork", "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "commons.rebel.bow", "england.archer.shortSword" };
        private static readonly string[] Japanese = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };

        private static string File(int perSide, char red, char blue, string[][] unitOf)
        {
            var o = new StringBuilder("{\"version\":1,\"map\":\"field\",\"weather\":null,\"factions\":{\"red\":\"" + (red == 'e' ? "england" : "japanese") + "\",\"blue\":\"" + (blue == 'e' ? "england" : "japanese") + "\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{");
            for (int s = 0; s < 2; s++)
            {
                char who = s == 0 ? red : blue;
                int dir = s == 0 ? -1 : 1;
                unitOf[s] = new string[perSide];
                o.Append(s == 0 ? "\"red\":{\"men\":[" : ",\"blue\":{\"men\":[");
                for (int i = 0; i < perSide; i++)
                {
                    int row = i / 37, col = i % 37;
                    double x = dir * (4 + row * 1.8), z = (col - 18) * 1.5;
                    string unit = i == 0 ? (who == 'e' ? "plate@england" : "nanban") : (who == 'e' ? English : Japanese)[i % 6];
                    unitOf[s][i] = unit;
                    o.Append(i > 0 ? "," : "").Append("{\"unit\":\"").Append(unit).Append("\",\"at\":[").Append(x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                        .Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(']').Append(i == 0 ? ",\"leads\":true}" : "}");
                }
                o.Append("],\"formation\":\"hand\",\"generated\":true}");
            }
            return o.Append("},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}").ToString();
        }

        private static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        [Test, Timeout(14400000)]
        public void HowASideBreaks()
        {
            int men = int.TryParse(Environment.GetEnvironmentVariable("HACS_ROUT_MEN"), out int m) ? m : 150;
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HACS_SEEDS"), out int sd) ? sd : 3;
            double lasts = double.TryParse(Environment.GetEnvironmentVariable("HACS_ROUT_FOR"), NumberStyles.Float, CultureInfo.InvariantCulture, out double l) ? l : 45;
            string[] kinds = (Environment.GetEnvironmentVariable("HACS_ROUT_KINDS") ?? "ej,je,ee,jj").Split(',');
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            foreach (string kind in kinds)
                for (int seed = 1; seed <= seeds; seed++)
                {
                    var o = new StringBuilder("### " + kind + " men " + men + " seed " + seed + "\n");
                    try { Fight(kind, men, seed, lasts, o); }
                    catch (Exception e) { o.Append("ERROR ").Append(e.GetType().Name).Append(' ').Append(e.Message.Split('\n')[0]).Append('\n'); }
                    if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, o.ToString());
                    else TestContext.Progress.WriteLine(o.ToString());
                }
        }

        private static void Fight(string kind, int men, int seed, double lasts, StringBuilder o)
        {
            var unitOf = new string[2][];
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (k, payload, length) => { if (k == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length).Split('\n')[0]); });
            string file = File(men / 2, kind[0], kind[1], unitOf);
            // HACS_ROUT_PLACES=army: the same men drawn up as the custom screen draws up an army (RandomArmy.ArmyPlaces: shot a screen in front, long arms in the front ranks,
            // light foot on the wings, the general centre-back), by the screen's own road: a side placed by hand is drawn up again when the ground changes; there and back.
            if (Environment.GetEnvironmentVariable("HACS_ROUT_PLACES") == "army")
            {
                var custom = BigBattleBench.HostData.Value.Game.Custom;
                string other = custom.MapKeys().First(key => key != "field");
                lock (BigBattleBench.HostData)
                {
                    var battle = Hacs.Content.LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(file, "rout"));
                    file = custom.ChangeBattle(custom.ChangeBattle(battle, map: Hacs.Content.LevelPlain.Of(other)), map: Hacs.Content.LevelPlain.Of("field")).Json();
                }
            }
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"custom\",\"battle\":" + file + "},\"seed\":" + seed + ",\"playAs\":-1}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            if (errors.Count > 0) throw new InvalidOperationException(errors[0]);
            SimHost sim = host.Host;
            ControlPlay play = BigBattleBench.HostData.Value.Play.Fresh();
            World world = host.World;
            world.NoFieldGenerals = true;
            string mends = Environment.GetEnvironmentVariable("HACS_ROUT_MENDS") ?? "";
            world.RoutNoLossWhileOnField = mends.Contains("a");
            world.RoutByShare = mends.Contains("b");
            world.RoutNerveByNearness = mends.Contains("c");
            AiData d = play.Ai;
            int n = world.Fighters.Count, read = 0;
            var met = new bool[n];
            // (The men of a side in the file's order are the side's first men in the world's; guards and others after them have no pick here.)
            var seen = new Dictionary<string, int> { ["red"] = 0, ["blue"] = 0 };
            var unit = new string[n];
            for (int i = 0; i < n; i++)
            {
                Fighter man = world.Fighters[i];
                if (!seen.ContainsKey(man.Corner)) { unit[i] = "other"; continue; }
                int k = seen[man.Corner]++;
                string[] of = unitOf[man.Corner == "red" ? 0 : 1];
                unit[i] = k < of.Length ? of[k] : "guard";
            }
            o.Append("discipline red ").Append(N(AiFns.DisciplineOf(world, world.Fighters[0]))).Append(" men ").Append(n).Append('\n');
            foreach (string corner in new[] { "red", "blue" })
                foreach (IGrouping<string, int> g in Enumerable.Range(0, n).Where(i => world.Fighters[i].Corner == corner).GroupBy(i => unit[i]).OrderBy(q => q.Key))
                {
                    Fighter one = world.Fighters[g.First()];
                    o.Append("PICK ").Append(corner).Append(' ').Append(g.Key).Append(" x").Append(g.Count()).Append(" weapon ").Append(one.Weapon?.Kind ?? "hands").Append(" courage ").Append(N(one.Body.Gear.Courage))
                        .Append(" strength ").Append(N(g.Average(i => AiFns.StrengthNow(d, world.Tables, world.Fighters[i])))).Append(" skill ").Append(N(g.Average(i => world.Fighters[i].Body.Skill ?? 0.5)))
                        .Append(" reach ").Append(N(Wounding.ReachOf(one))).Append(" threat ").Append(N(AiFns.Lethality(one))).Append('\n');
                }
            double next = 0;
            var breaks = new Dictionary<string, int>();
            var brokeAs = new string[n];
            var brokeAt = new double[n];
            while (world.Time < lasts && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++)
                {
                    SimEvent e = world.Events[read];
                    if (e.Fighter == null) continue;
                    // A man who broke and is back (steadied, held by his blood, come back from the edge), or off the field for good: by how he broke.
                    if ((e.Kind == "rally" || e.Kind == "fled") && brokeAs[(int)e.Fighter.Value] != null)
                    {
                        Fighter back = world.Fighters[(int)e.Fighter.Value];
                        string what = back.Corner + " " + brokeAs[(int)e.Fighter.Value] + (e.Kind == "fled" ? " left the field" : " rallied (" + (e.Effects != null && e.Effects.Count > 0 ? e.Effects[0] : "") + ")");
                        breaks[what] = (breaks.TryGetValue(what, out int had) ? had : 0) + 1;
                        if (e.Kind == "rally") o.Append("RALLY ").Append(N(world.Time)).Append(' ').Append(what).Append(" after ").Append(N(world.Time - brokeAt[(int)e.Fighter.Value])).Append('\n');
                        continue;
                    }
                    if (e.Kind != "panic") continue;
                    Fighter man = world.Fighters[(int)e.Fighter.Value];
                    Fighter foe = null;
                    double apart = double.PositiveInfinity;
                    foreach (Fighter other in world.Fighters)
                    {
                        if (other.Corner == man.Corner || other.State != "up" || other.Fled == true) continue;
                        double far = Math.Sqrt(Math.Pow(other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], 2) + Math.Pow(other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2], 2));
                        if (far < apart) { apart = far; foe = other; }
                    }
                    double fear = man.Fear ?? 0;
                    double[] terms = man.FieldFear?.Terms;
                    double runners = AiFns.RunnersSeen(d, world, man, d.Ai.Ai.Rout.Follow.Beside);
                    string why = fear > d.Ai.Ai.Panic.BreakAt ? "fear" : "follows";
                    brokeAs[(int)e.Fighter.Value] = why;
                    brokeAt[(int)e.Fighter.Value] = world.Time;
                    string key = man.Corner + " " + why;
                    breaks[key] = (breaks.TryGetValue(key, out int was) ? was : 0) + 1;
                    key = man.Corner + " " + why + (met[(int)e.Fighter.Value] ? " met" : " unmet");
                    breaks[key] = (breaks.TryGetValue(key, out was) ? was : 0) + 1;
                    o.Append("BREAK ").Append(N(world.Time)).Append(' ').Append(man.Corner).Append(' ').Append(unit[(int)e.Fighter.Value]).Append(' ').Append(why).Append(" fear ").Append(N(fear))
                        .Append(" nerve ").Append(foe != null ? N(AiFns.Confidence(d, man, foe, world)) : "-").Append(" dread ").Append(foe != null ? N(AiFns.WeaponDread(d, man, foe)) : "-")
                        .Append(" foeAt ").Append(N(apart)).Append(" met ").Append(met[(int)e.Fighter.Value] ? 1 : 0).Append(" felt ").Append(N(man.AiFelt?.Count ?? 0)).Append(" hurt ").Append(N(AiFns.HurtShare(d, world.Tables, man)))
                        .Append(" runnersBeside ").Append(N(runners)).Append(" terms[rout,company,standing,exchange,general,shock,volley] ").Append(terms == null ? "-" : string.Join(",", terms.Select(N))).Append('\n');
                }
                if (world.Time < next) continue;
                next += 1;
                for (int i = 0; i < n; i++)
                {
                    if (met[i]) continue;
                    Fighter man = world.Fighters[i];
                    foreach (Fighter other in world.Fighters)
                    {
                        if (other.Corner == man.Corner || other.State != "up") continue;
                        double dx = other.X[P.Pelvis * 3] - man.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - man.X[P.Pelvis * 3 + 2];
                        if (dx * dx + dz * dz < 9) { met[i] = true; break; }
                    }
                }
                o.Append("T ").Append(N(world.Time));
                foreach (string corner in new[] { "red", "blue" })
                {
                    int all = 0, standing = 0, broken = 0, fled = 0, down = 0, touched = 0;
                    double fearSum = 0;
                    var termSum = new double[7];
                    for (int i = 0; i < n; i++)
                    {
                        Fighter man = world.Fighters[i];
                        if (man.Corner != corner) continue;
                        all++;
                        if (met[i]) touched++;
                        if (man.Fled == true) fled++;
                        else if (man.State != "up" && man.State != "rising" || man.Crawling == true || man.Yielded != null) down++;
                        else if (man.Panicked == true) broken++;
                        else
                        {
                            standing++;
                            fearSum += man.Fear ?? 0;
                            if (man.FieldFear?.Terms != null) for (int k = 0; k < 7; k++) termSum[k] += man.FieldFear.Terms[k];
                        }
                    }
                    Side side = world.Sides != null && world.Sides.TryGetValue(corner, out Side sd) ? sd : null;
                    o.Append(" | ").Append(corner).Append(" standing ").Append(standing).Append(" broken ").Append(broken).Append(" fled ").Append(fled).Append(" down ").Append(down).Append(" met ").Append(N((double)touched / all))
                        .Append(" lost ").Append(N(side?.Lost ?? 0)).Append(" shock ").Append(N(side?.Shock ?? 0)).Append(" fear ").Append(N(standing > 0 ? fearSum / standing : 0)).Append(" terms ")
                        .Append(string.Join(",", termSum.Select(t => N(standing > 0 ? t / standing : 0))));
                }
                o.Append('\n');
            }
            o.Append("BREAKS ").Append(string.Join("; ", breaks.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value))).Append('\n');
        }
    }
}
