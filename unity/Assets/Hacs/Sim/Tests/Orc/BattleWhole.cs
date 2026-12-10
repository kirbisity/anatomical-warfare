// B10a (PLAN-b2 section 3): a battle whole from C#'s own world 0 against the JS's dense recording, as far as it runs. The fight is recorded by
// ORC's dense recorder (unity/Tools~/live/orc.mjs: a replay fight, or a census corpus fight that thinks then steps, `--steps 1,N
// --dense-record --every 100000`): its createWorld call in <fight>/world0/, every step's two worldHashes in index.json, the records of step 1
// and step N. The C# makes world 0 from the recorded call (OrcFights.Made: the tables the fight runs with, the call, the fight's set-up after
// it), compares it with step 1's think.json at Carried, then thinks (Think.ThinkAll, nobody left out but OrcFights.Still's) and steps
// (Stepping.Step) at the index's dt, its worldHash compared after the think and after the step, every step, to the index's last; there the
// verdict (world.over, world.verdict, boutWinner) against the index's last line. What stops it is the row: a NotPortedException's text and
// site, another exception's, or the first step and half whose hash differs.
//
// unity/Tools~/probes-b10-whole.mjs --table runs it through the bench (`dotnet run -c Release --project unity/bench -- whole --fight DIR`) and
// writes unity/Docs~/lead/B10-TABLE.md; BattleWholeTests runs the committed rows (Tests/Probes~/b10-whole/) the same way.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests.Orc
{
    /// <summary>One fight run from C#'s world 0 against its dense index: how far it ran equal, and what stopped it.</summary>
    public sealed class BattleWholeRow
    {
        public string Fight;
        public int Men;
        /// <summary>Steps in the JS's dense index (the fight's steps, to its cut or its end).</summary>
        public int Steps;
        /// <summary>Steps whose two hashes the C# gave equal, from step 1.</summary>
        public int Equal;
        /// <summary>World 0 against step 1's think.json at Carried: null where equal or not read (no think.json); else the count and the first.</summary>
        public string World0;
        /// <summary>`whole` (every step equal and the verdict), `verdict` (every step equal, the verdict not), `ends` (run to its end, a winner
        /// or the steps asked, with no stop, a hash having differed on the way: D47), `stop` (NotPortedException), `throws` (another exception),
        /// `not made` (world 0 not made). (The first three run to the end with no stop: D47's goal.)</summary>
        public string Outcome;
        /// <summary>The step (1-based) and half (`think`, `step`) where it stopped.</summary>
        public int At;
        public string Half;
        /// <summary>The first step (1-based) and half whose hash is not the JS's; 0 and null where none of the JS's steps differs (D47: logged, not chased).</summary>
        public int DiffersAt;
        public string DiffersHalf;
        /// <summary>The steps the C# ran (to its winner, the steps asked, or its stop); its winner (boutWinner, null for none); world.time at the end.</summary>
        public int Ran;
        public string Winner;
        public double Seconds;
        /// <summary>Each side's men not up (state not 'up': down, out, crawling, dead), [red, blue]: every 600 steps (tools/oracle.js's battle
        /// curve, at 10, 20, 30 s), and at the end.</summary>
        public List<int[]> Curve = new List<int[]>();
        public int[] Down;
        /// <summary>The JS's own end, where its index runs to it (a winner, or as many steps as the C# was asked): its winner, `none` for none; else null.</summary>
        public string JsWinner;
        /// <summary>The exception's text (a NotPortedException's: `not ported: <site>`), its type, and the C# frame it came from (OrcRunner.SiteOf).</summary>
        public string Stop;
        public string StopType;
        public string Site;
        /// <summary>The verdict at the end: what the C# says, and null where the JS's is the same, else what differs.</summary>
        public string VerdictSaid;
        public string VerdictDiffers;
        public double Ms;
    }

    public static class BattleWhole
    {
        /// <summary>The dense index's lines' hashes: [after the think, after the step] per step.</summary>
        public static List<string[]> Hashes(DataNode index)
        {
            var hashes = new List<string[]>();
            foreach (DataNode line in index["dense"].Items) hashes.Add(new[] { line["hash"][0].Text(), line["hash"][1].Text() });
            return hashes;
        }

        /// <summary>Each side's men not up (tools/oracle.js:181 `down`): [red, blue].</summary>
        public static int[] DownOf(World world)
        {
            var down = new int[2];
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.State == FighterStates.Up) continue;
                if (fighter.Corner == "red") down[0]++;
                else if (fighter.Corner == "blue") down[1]++;
            }
            return down;
        }

        /// <summary>
        /// The fight recorded in <paramref name="fightDir"/> (its index.json, world0/, step1/think.json where there is one), run from C#'s
        /// world 0 as the corpus driver runs it (probe/corpus.mjs stepOut: think then step, to a winner or <paramref name="until"/> steps; the
        /// index's own length where none is given), each step's hashes compared with the index's while they are equal; past the first that is
        /// not, it runs on to its end (D47: a battle is judged by running to its verdict with no stop and its outcome by statistics; a hash
        /// difference is logged, not chased). <paramref name="say"/> hears a line at the end.
        /// </summary>
        public static BattleWholeRow Run(Tables tables, AiData ai, string fightDir, Action<string> say = null, int? until = null)
        {
            var clock = Stopwatch.StartNew();
            string fight = Path.GetFileName(fightDir.TrimEnd('/', '\\'));
            var row = new BattleWholeRow { Fight = fight };
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            List<string[]> hashes = Hashes(index);
            IReadOnlyList<DataNode> lines = index["dense"].Items;
            row.Steps = hashes.Count;
            double dt = index["dt"].Number();
            bool table = index.Has("table") && index["table"].Bool();
            World world;
            SnapshotCodec codec;
            try
            {
                if (table != OrcFights.TableDuel(fight)) throw new InvalidOperationException("the index runs the table duel " + (table ? "on" : "off") + ", OrcFights.TableDuel " + (table ? "off" : "on"));
                world = OrcFights.Made(tables, ai, fight, Path.Combine(fightDir, "world0"), out codec);
            }
            catch (Exception e)
            {
                row.Outcome = "not made";
                row.Stop = e.Message;
                row.StopType = e.GetType().Name;
                row.Site = OrcRunner.SiteOf(e);
                row.Ms = clock.Elapsed.TotalMilliseconds;
                say?.Invoke(Line(row));
                return row;
            }
            row.Men = world.Fighters.Count;
            if (File.Exists(Path.Combine(fightDir, "step1", "think.json")))
            {
                try
                {
                    List<SnapshotDifference> differences = OrcWhole.World0Differences(fightDir, world, codec);
                    if (differences.Count > 0) row.World0 = differences.Count + (differences.Count >= 16 ? "+" : "") + " differ, the first " + OrcChainRunner.Told(differences[0]);
                }
                catch (Exception e)
                {
                    // (the JS's record of it not loaded, a table object the Tables do not hold: the run from C#'s world 0 goes on)
                    row.World0 = "not compared: step 1's think.json not loaded: " + e.GetType().Name + ": " + e.Message;
                }
            }
            OrderedSet<double> still = OrcFights.Still(fight, world);
            int steps = until ?? hashes.Count;
            // (a corpus fight's driver stops at a side's win, stepOut; a replay's runs its length on past it, as the JS recorded)
            bool toWinner = !index.Has("driver") || index["driver"].Text() == "corpus";
            bool comparing = true;
            int k = 0;
            string half = "think";
            try
            {
                // (stepOut: `for (index < steps && !boutWinner(world))`)
                while (k < steps && !(toWinner && Engine.Sim.BoutWinner(world) != null))
                {
                    k++;
                    half = "think";
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                    if (comparing && k <= hashes.Count && Hacs.Game.WorldHash.Of(world) != hashes[k - 1][0]) comparing = Differs(row, k, half);
                    half = "step";
                    Stepping.Step(world, dt);
                    row.Ran = k;
                    if (comparing && k <= hashes.Count && Hacs.Game.WorldHash.Of(world) != hashes[k - 1][1]) comparing = Differs(row, k, half);
                    if (comparing && k <= hashes.Count) row.Equal = k;
                    if (k % 600 == 0) row.Curve.Add(DownOf(world));
                }
            }
            catch (Exception e)
            {
                row.Outcome = e is NotPortedException ? "stop" : "throws";
                row.Stop = e.Message;
                row.StopType = e.GetType().Name;
                row.Site = OrcRunner.SiteOf(e);
            }
            row.Winner = Engine.Sim.BoutWinner(world);
            row.Seconds = world.Time;
            row.Down = DownOf(world);
            DataNode last = lines.Count > 0 ? lines[lines.Count - 1] : null;
            // (the JS ran to its own end: to a winner, or as many steps as the C# was asked)
            if (last != null && (Named(last, "winner") || hashes.Count >= steps)) row.JsWinner = Named(last, "winner") ? last["winner"].Text() : "none";
            if (row.Outcome != null)
            {
                row.At = k;
                row.Half = half;
            }
            else if (row.DiffersAt > 0 || row.Ran != hashes.Count) row.Outcome = "ends";
            else
            {
                row.VerdictDiffers = OrcWhole.VerdictDiffers(world, last, out row.VerdictSaid);
                row.Outcome = row.VerdictDiffers == null ? "whole" : "verdict";
            }
            row.Ms = clock.Elapsed.TotalMilliseconds;
            say?.Invoke(Line(row));
            return row;
        }

        /// <summary>The first hash not the JS's: noted, and the comparing stops (false).</summary>
        private static bool Differs(BattleWholeRow row, int k, string half)
        {
            row.DiffersAt = k;
            row.DiffersHalf = half;
            return false;
        }

        /// <summary>A line's key holding a non-empty string (the index's `winner`: a corner, or null).</summary>
        private static bool Named(DataNode line, string key) => line.Has(key) && line[key].IsString && line[key].Text().Length > 0;

        /// <summary>The row in a line.</summary>
        public static string Line(BattleWholeRow row)
        {
            string head = row.Fight + " (" + row.Men.ToString(CultureInfo.InvariantCulture) + " men): " + row.Equal.ToString(CultureInfo.InvariantCulture) + " of "
                + row.Steps.ToString(CultureInfo.InvariantCulture) + " steps equal";
            string at = " at step " + row.At.ToString(CultureInfo.InvariantCulture) + " (" + row.Half + ")";
            string end = "; ran " + row.Ran.ToString(CultureInfo.InvariantCulture) + " steps, winner " + (row.Winner ?? "none") + ", down "
                + (row.Down == null ? "?" : row.Down[0].ToString(CultureInfo.InvariantCulture) + "/" + row.Down[1].ToString(CultureInfo.InvariantCulture));
            switch (row.Outcome)
            {
                case "whole": return head + ", whole (" + row.VerdictSaid + ")" + end;
                case "verdict": return head + ", the verdict differs: " + row.VerdictDiffers + end;
                case "ends":
                    return head + (row.DiffersAt > 0 ? ", the hash differs at step " + row.DiffersAt.ToString(CultureInfo.InvariantCulture) + " (" + row.DiffersHalf + ")" : "")
                        + ", runs to its end" + end;
                case "not made": return row.Fight + ": world 0 not made: " + row.StopType + ": " + row.Stop + " @ " + row.Site;
                default: return head + ", stops" + at + ": " + row.StopType + ": " + row.Stop + " @ " + row.Site;
            }
        }
    }
}
