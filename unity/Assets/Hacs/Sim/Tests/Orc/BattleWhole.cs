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
        /// <summary>`whole` (every step equal and the verdict), `verdict` (every step equal, the verdict not), `stop` (NotPortedException),
        /// `throws` (another exception), `differs` (a hash), `not made` (world 0 not made).</summary>
        public string Outcome;
        /// <summary>The step (1-based) and half (`think`, `step`) where it stopped or differed.</summary>
        public int At;
        public string Half;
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

        /// <summary>
        /// The fight recorded in <paramref name="fightDir"/> (its index.json, world0/, step1/think.json where there is one), run from C#'s
        /// world 0 to the index's last step or the first stop. <paramref name="say"/> hears a line at the end.
        /// </summary>
        public static BattleWholeRow Run(Tables tables, AiData ai, string fightDir, Action<string> say = null)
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
            int k = 0;
            string half = "think";
            try
            {
                for (k = 1; k <= hashes.Count; k++)
                {
                    half = "think";
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);
                    if (Hacs.Game.WorldHash.Of(world) != hashes[k - 1][0]) { row.Outcome = "differs"; break; }
                    half = "step";
                    Stepping.Step(world, dt);
                    if (Hacs.Game.WorldHash.Of(world) != hashes[k - 1][1]) { row.Outcome = "differs"; break; }
                    row.Equal = k;
                }
            }
            catch (Exception e)
            {
                row.Outcome = e is NotPortedException ? "stop" : "throws";
                row.Stop = e.Message;
                row.StopType = e.GetType().Name;
                row.Site = OrcRunner.SiteOf(e);
            }
            if (row.Outcome != null)
            {
                row.At = k;
                row.Half = half;
            }
            else
            {
                row.VerdictDiffers = OrcWhole.VerdictDiffers(world, lines[lines.Count - 1], out row.VerdictSaid);
                row.Outcome = row.VerdictDiffers == null ? "whole" : "verdict";
            }
            row.Ms = clock.Elapsed.TotalMilliseconds;
            say?.Invoke(Line(row));
            return row;
        }

        /// <summary>The row in a line.</summary>
        public static string Line(BattleWholeRow row)
        {
            string head = row.Fight + " (" + row.Men.ToString(CultureInfo.InvariantCulture) + " men): " + row.Equal.ToString(CultureInfo.InvariantCulture) + " of "
                + row.Steps.ToString(CultureInfo.InvariantCulture) + " steps equal";
            string at = " at step " + row.At.ToString(CultureInfo.InvariantCulture) + " (" + row.Half + ")";
            switch (row.Outcome)
            {
                case "whole": return head + ", whole (" + row.VerdictSaid + ")";
                case "verdict": return head + ", the verdict differs: " + row.VerdictDiffers;
                case "differs": return head + ", the hash differs" + at;
                case "not made": return row.Fight + ": world 0 not made: " + row.StopType + ": " + row.Stop + " @ " + row.Site;
                default: return head + ", stops" + at + ": " + row.StopType + ": " + row.Stop + " @ " + row.Site;
            }
        }
    }
}
