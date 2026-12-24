using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Game.Host;
using Hacs.Sim.Engine;

namespace Hacs.Player
{
    /// <summary>
    /// Which seeds give a duel worth filming: each is fought by the simulation alone, with nothing changed, and the clean ones (the two in the looks asked, both strike, nobody falls,
    /// nothing cut off, over ten seconds of it) are ranked, whoever wins. The best one's moments are written into copies of the lists of shots (its shots 4 the exchange, 5 the slow one,
    /// 6 the end; the take's whole length), under the same names; the next two's as choice2-NAME and choice3-NAME. Plain code: <c>-hacsWalk pick</c> runs it in a player
    /// (PlayerProof.Film), and the console tool compiles this file too.
    /// </summary>
    public static class DuelPick
    {
        private const double FaceOff = 3;

        private struct Found { public double Score, First, Exchange, Slow, End; public int Seed; }

        public static void Pick(LiveHostData data, string red, string blue, string place, int redDesign, int blueDesign, int last, string[] lists, string folder, Action<string> say)
        {
            string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            GameEntry entry = GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"" + red + "\"],\"blue\":[\"" + blue + "\"],\"place\":\"" + place + "\",\"faceOff\":3}");
            var rows = new List<(double Score, string Line)>();
            var good = new List<Found>();
            int dressed = 0;
            for (int seed = 1; seed <= last; seed++)
            {
                GameBout made = GameEntries.Create(entry, seed, data.Game, data.Modes.Of("versus"), -1);
                World world = made.World;
                if (world.Fighters[0].Body.Inputs.Outfit.Design != redDesign || world.Fighters[1].Body.Inputs.Outfit.Design != blueDesign) continue;
                dressed++;
                var host = new SimHost(data.Play.Fresh(), world, () => 0, made.Setup.Mode, null, null, 600) { FaceOff = FaceOff };
                var beats = new List<double>();
                var landed = new int[2];
                int seen = 0, met = 0, falls = 0, cut = 0;
                double over = 0;
                string how = "";
                var log = new StringBuilder();
                for (int i = 0; i < 60 * 150; i++)
                {
                    host.Tick(new HostTick { Dt = 1 / 60.0, Speed = 1 });
                    for (; seen < world.Events.Count; seen++)
                    {
                        SimEvent e = world.Events[seen];
                        int by = e.Attacker.HasValue ? (int)e.Attacker.Value : -1;
                        switch (e.Kind)
                        {
                            case "landed": case "glance": if (by == 0 || by == 1) landed[by]++; beats.Add(world.Time); break;
                            case "blocked": case "parry": case "deflect": case "clash": case "bladeBlock": met++; beats.Add(world.Time); break;
                            case "fell": case "stumble": falls++; break;
                            case "severed": case "decapitated": cut++; break;
                        }
                        if (e.Kind != "step" && e.Kind != "strategy") log.Append(N(world.Time)).Append(e.Kind).Append(by >= 0 ? ":" + by : "").Append(' ');
                    }
                    if (world.Verdict == null && !world.Fighters.Any(f => f.State == "out")) continue;
                    if (over == 0) { over = world.Time; how = string.Join("/", world.Fighters.Select(f => f.State)); }
                    if (world.Time > over + 1) break;
                }
                double score = (over == 0 ? -30 : Math.Min(over - FaceOff, 30)) + 4 * Math.Min(landed[0], 3) + 4 * Math.Min(landed[1], 3) + 1.5 * Math.Min(met, 8) - 8 * falls - 40 * cut - (over > 0 && over < 14 ? 25 : 0) - (over > 50 ? 10 : 0);
                rows.Add((score, "seed " + seed + " score " + N(score) + ", ends " + N(over) + " " + how + ", hits " + landed[0] + "-" + landed[1] + ", met " + met + ", falls " + falls + ", cut " + cut + "\n    " + log));
                if (over <= FaceOff + 10 || cut > 0 || falls > 0 || landed[0] == 0 || landed[1] == 0) continue;
                var one = new Found { Score = score, Seed = seed, End = over, First = beats[0] };
                int most = 0;
                foreach (double t in beats)
                {
                    if (t + 4.6 > over - 1) break;
                    int count = beats.Count(x => x >= t && x <= t + 4.6);
                    if (count > most) { most = count; one.Exchange = t - 0.4; }
                }
                most = 0;
                foreach (double t in beats)
                {
                    double from = t - 0.6;
                    if (t > over - 1) break;
                    if (from + 1.85 > one.Exchange && from < one.Exchange + 5) continue;
                    int count = beats.Count(x => x >= from + 0.4 && x <= from + 1.45);
                    if (count > most) { most = count; one.Slow = from; }
                }
                if (one.Exchange > 0 && one.Slow > 0) good.Add(one);
            }
            say(dressed + " of " + last + " seeds dress them so");
            foreach ((double _, string line) in rows.OrderByDescending(r => r.Score).Take(12)) say(line);
            Directory.CreateDirectory(folder);
            int rank = 0;
            foreach (Found f in good.OrderByDescending(g => g.Score).Take(3))
            {
                rank++;
                foreach (string list in lists)
                {
                    string filled = File.ReadAllText(list).Replace("\r\n", "\n");
                    filled = Regex.Replace(filled, @"(?m)^  seed \d+$", "  seed " + f.Seed);
                    filled = Regex.Replace(filled, "(?m)^# Seed .*$", "# Seed " + f.Seed + ": first contact " + N(f.First) + " s, the exchange " + N(f.Exchange) + ", slow " + N(f.Slow) + ", the end " + N(f.End) + ".");
                    foreach ((string shot, string word, double to) in new[] { ("4-exchange", "start", f.Exchange), ("5-slow", "start", f.Slow), ("6-end", "start", f.End + 0.7), ("take", "length", f.End + 2) })
                        filled = Regex.Replace(filled, "(shot " + shot + @"\n(?:  .*\n)*?  " + word + @" )[\d.]+", "${1}" + N(to));
                    File.WriteAllText(Path.Combine(folder, (rank == 1 ? "" : "choice" + rank + "-") + Path.GetFileName(list)), filled);
                }
                say("choice " + rank + ": seed " + f.Seed + ", exchange " + N(f.Exchange) + ", slow " + N(f.Slow) + ", end " + N(f.End));
            }
            // (and the two in the other corners, for a picture with the first man facing the other way: only who wears what)
            var turned = new List<string>();
            GameEntry other = GameEntry.Parse("{\"mode\":\"versus\",\"red\":[\"" + blue + "\"],\"blue\":[\"" + red + "\"],\"place\":\"" + place + "\"}");
            for (int seed = 1; seed <= last && turned.Count < 8; seed++)
            {
                World world = GameEntries.Create(other, seed, data.Game, data.Modes.Of("versus"), -1).World;
                if (world.Fighters[0].Body.Inputs.Outfit.Design == blueDesign && world.Fighters[1].Body.Inputs.Outfit.Design == redDesign) turned.Add(seed.ToString(CultureInfo.InvariantCulture));
            }
            say("the other way round, dressed so at seeds " + string.Join(" ", turned));
            if (rank == 0) say("no clean fight among these seeds: no list written");
        }
    }
}
