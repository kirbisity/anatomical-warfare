using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Hacs.Game.Host;
using Hacs.Sim.Engine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Which seeds give a duel worth filming: each is fought by the simulation alone, with nothing changed, and the clean ones (the two in the looks asked, both strike, nobody falls,
    /// nothing cut off, over ten seconds of it) are ranked, whoever wins. The best one's moments go into the list of shots (its shots 4 the exchange, 5 the slow one, 6 the end), the next two
    /// beside it. Plain code: the console tool compiles this file too; in the editor it is run by the live bridge:
    /// <c>bridge.sh send exec '{"method":"Hacs.Viewer.Showcase.Editor.DuelPick.Run","args":["-pickShots","FILE","-pickOut","DIR","-pickLast","60"]}' -t 1800</c>
    /// </summary>
    public static class DuelPick
    {
        private const double FaceOff = 3;

        private struct Found { public double Score, First, Exchange, Slow, End; public int Seed; }

        /// <param name="assets">The project's Assets/Hacs folder.</param>
        public static void Pick(string assets, string red, string blue, string place, int redDesign, int blueDesign, int last, string shots, string others, Action<string> say)
        {
            string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            var data = new LiveHostData(n => File.ReadAllText(Path.Combine(assets, "Sim", "Data", n)), p => File.ReadAllText(Path.Combine(assets, "..", "..", "..", "assets", p)));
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
            string text = File.ReadAllText(shots).Replace("\r\n", "\n");
            int rank = 0;
            foreach (Found f in good.OrderByDescending(g => g.Score).Take(3))
            {
                string filled = Regex.Replace(text, @"(?m)^  seed \d+$", "  seed " + f.Seed);
                filled = Regex.Replace(filled, "(?m)^# Seed .*$", "# Seed " + f.Seed + ": first contact " + N(f.First) + " s, the exchange " + N(f.Exchange) + ", slow " + N(f.Slow) + ", the end " + N(f.End) + ".");
                foreach ((string shot, double at) in new[] { ("4-exchange", f.Exchange), ("5-slow", f.Slow), ("6-end", f.End + 0.7) })
                    filled = Regex.Replace(filled, "(shot " + shot + @"\n(?:  .*\n)*?  start )[\d.]+", "${1}" + N(at));
                string to = rank++ == 0 ? shots : Path.Combine(others, "duel-seed-" + f.Seed + ".txt");
                File.WriteAllText(to, filled);
                say("choice " + rank + ": seed " + f.Seed + ", exchange " + N(f.Exchange) + ", slow " + N(f.Slow) + ", end " + N(f.End) + " -> " + to);
            }
            if (rank == 0) say("no clean fight among these seeds: the list is unchanged");
        }

#if UNITY_EDITOR
        public static void Run()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            string After(string name, string without)
            {
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : without;
            }
            string shots = After("-pickShots", null) ?? throw new ArgumentException("-pickShots FILE is missing"), folder = After("-pickOut", Path.GetDirectoryName(shots));
            var said = new StringBuilder();
            Pick(Path.Combine(UnityEngine.Application.dataPath, "Hacs"), "mingGuandao", "ronin", "pyongyang", 0, 2, int.Parse(After("-pickLast", "60"), CultureInfo.InvariantCulture), shots, folder,
                line => { said.Append(line).Append('\n'); UnityEngine.Debug.Log("[pick] " + line.Split('\n')[0]); });
            File.WriteAllText(Path.Combine(folder, "pick.txt"), said.ToString());
        }
#endif
    }
}
