// ORC's chain (W1 round 2; ENGINE-ROADMAP A9's "60 and 600 steps chained from one record", and A12's loop): a fight thought and stepped in
// C# alone from one JS record, step after step, and compared with the JS at every step the corpus recorded.
//
// A fight's recorded steps r1 < r2 < ... (unity/Tools~/live/orc.mjs: step<k>/think.json the world before the k-th think, 000-before-begin.json
// after it, NNN-after-end.json after the step) cut it into legs. The first leg starts from r1's think.json, loaded. Each step k of a leg is
// the driver's own loop (unity/Tools~/replay.mjs fights: `S.thinkAll(world, dt)` then `S.step(world, dt)`): Think.ThinkAll, Stepping.Step. At
// a recorded step the world after the think is compared with 000-before-begin.json at Carried (as ThinkParity compares it), the world at
// after:step:end, saved inside the step as ORC saves it, with the after record at Relative 0, and sim.js worldHash with the index's. A leg
// that ends equal hands its world on, never reloaded: the next leg is chained. A leg that differs, stops or throws ends the chain there, and
// the next leg starts again from the JS's record at its first step (reported as `resumed`), so one defect does not hide the legs after it.
//
// What this is not yet: A12 starts from C#'s own world 0 (Sim.CreateWorld) and ends at the verdict; here world 0 is the JS's record.
//
// The CLI: `dotnet run -c Release --project unity/dotnet-sim/orc -- --chain --corpus <dir> [--fight <name>] [--table <md>]`: the corpus's
// replay fights (index.json's driver), or the one named.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests.Orc
{
    /// <summary>One leg: the steps from one recorded step to the next, and how it ended.</summary>
    public sealed class OrcChainLeg
    {
        public string Fight;
        /// <summary>The leg's first step, and the recorded step it ends at (compared there).</summary>
        public int From;
        public int To;
        /// <summary>Whether its world was the leg before's (chained), not the JS's record loaded.</summary>
        public bool Chained;
        /// <summary>Whether its world has come, leg by leg, from the fight's first record (so its engine state is the whole fight's).</summary>
        public bool FromFirst;
        public OrcOutcome Outcome;
        /// <summary>`think` or `step`: which comparison differed first, or where it stopped; with the step it was at.</summary>
        public string Where;
        public int At;
        public string Reason;
        public string Site;
        public readonly List<SnapshotDifference> Differences = new List<SnapshotDifference>();
        /// <summary>sim.js worldHash after the leg's last step: the index's and C#'s (null where the leg did not get there).</summary>
        /// <summary>A resumed leg: the differences under `engine.` left out of its step's comparison (OrcChainRunner.AddStepDifferences).</summary>
        public int EngineLeftOut;
        public string HashExpected;
        public string HashGot;
        public double Ms;
    }

    public sealed class OrcChainRunner
    {
        private readonly Tables _tables;
        private readonly AiData _ai;
        private readonly int _limit;

        public OrcChainRunner(Tables tables, AiData ai, int limit = 16)
        {
            _tables = tables;
            _ai = ai;
            _limit = limit;
        }

        private sealed class Recorded
        {
            public int Step;
            public double Dt;
            public string Think;
            public string Before;
            public string After;
            public string HashAfter;
        }

        /// <summary>The fight's driver (index.json: replay, corpus, mechanism, live).</summary>
        public static string Driver(string fightDir)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            return index.Has("driver") && !index["driver"].IsNull ? index["driver"].Text() : null;
        }

        private static List<Recorded> Index(string fightDir, out string fight)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            fight = index["fight"].Text();
            var steps = new List<Recorded>();
            IReadOnlyList<DataNode> list = index["steps"].Items;
            for (int i = 0; i < list.Count; i++)
            {
                DataNode s = list[i];
                steps.Add(new Recorded
                {
                    Step = s["step"].Int(),
                    Dt = s["dt"].Number(),
                    Think = s.Has("think") && !s["think"].IsNull ? s["think"].Text() : null,
                    Before = s["before"].Text(),
                    After = s["after"].Text(),
                    HashAfter = s.Has("hash") && !s["hash"].IsNull ? s["hash"].Items[1].Text() : null,
                });
            }
            return steps;
        }

        /// <summary>
        /// The men the driver's think leaves out (thinkAll's third argument). The replays think for every man but the staff smash's monk
        /// (unity/Tools~/replay.mjs:169 `S.thinkAll(current, dt, new Set([monk.id]))`, the monk being world.fighters[0]).
        /// </summary>
        private static OrderedSet<double> Still(string fight, World world)
        {
            var still = new OrderedSet<double>();
            if (fight == "staff") still.Add(world.Fighters[0].Id);
            return still;
        }

        /// <summary>Saves the world at after:step:end, inside the step, when asked to.</summary>
        private sealed class EndSaver : IPhaseProbe
        {
            private readonly SnapshotCodec _codec;
            public bool Save;
            public SnapshotDoc Saved;
            public string Phase = "";

            public EndSaver(SnapshotCodec codec) { _codec = codec; }

            public void Before(World world, StepPhase phase) { Phase = OrcRunner.Key(phase); }

            public void After(World world, StepPhase phase)
            {
                if (Save && phase == StepPhase.End) Saved = _codec.SaveProbe(world, Lifetime.Step);
            }

            public void Before(World world, SubstepPhase phase, in Substep substep) { }

            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }

        private SnapshotDoc Read(string dir, string file) => SnapshotDoc.Parse(File.ReadAllText(Path.Combine(dir, file)));

        /// <summary>A fight's legs, in order. A fight whose steps have no think record (its driver thinks inside the source) has none.</summary>
        public List<OrcChainLeg> Run(string fightDir, Action<OrcChainLeg> each = null)
        {
            List<Recorded> steps = Index(fightDir, out string fight);
            var legs = new List<OrcChainLeg>();
            World world = null;
            SnapshotCodec codec = null;
            bool fromFirst = false;
            for (int i = 0; i < steps.Count; i++)
            {
                Recorded to = steps[i];
                int from = i == 0 ? to.Step : steps[i - 1].Step + 1;
                var leg = new OrcChainLeg { Fight = fight, From = from, To = to.Step, Chained = world != null, HashExpected = to.HashAfter };
                var clock = Stopwatch.StartNew();
                if (world == null)
                {
                    // (No world handed on: this leg is the recorded step alone, from the JS's record before its think.)
                    leg.From = to.Step;
                    fromFirst = i == 0;
                    if (to.Think == null)
                    {
                        Fail(leg, OrcOutcome.Unloadable, "load", to.Step, "no think.json: the driver thinks inside the source", null);
                    }
                    else
                    {
                        try
                        {
                            codec = new SnapshotCodec(_tables);
                            world = codec.LoadProbe(Read(fightDir, to.Think));
                            Hacs.Sim.Physics.Ladders.SeedLoaded(world);
                        }
                        catch (Exception e)
                        {
                            world = null;
                            Fail(leg, OrcOutcome.Unloadable, "load", to.Step, e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e));
                        }
                    }
                }
                leg.FromFirst = fromFirst;
                if (world != null && !Leg(fightDir, fight, world, codec, leg, to)) world = null;
                leg.Ms = clock.Elapsed.TotalMilliseconds;
                legs.Add(leg);
                each?.Invoke(leg);
            }
            return legs;
        }

        /// <summary>The leg's steps run on <paramref name="world"/>; true when it ended equal to the JS, so the world may be handed on.</summary>
        private bool Leg(string fightDir, string fight, World world, SnapshotCodec codec, OrcChainLeg leg, Recorded to)
        {
            var saver = new EndSaver(codec);
            for (int k = leg.From; k <= to.Step; k++)
            {
                bool recorded = k == to.Step;
                string where = "think";
                try
                {
                    Hacs.Sim.AI.Think.ThinkAll(_ai, world, to.Dt, Still(fight, world));
                    if (recorded)
                    {
                        var expectedCodec = new SnapshotCodec(_tables);
                        SnapshotDoc expected = expectedCodec.SaveProbe(expectedCodec.LoadProbe(Read(fightDir, to.Before)), Lifetime.Carried);
                        leg.Differences.AddRange(new SnapshotDiff { Relative = 0 }.Compare(expected, codec.SaveProbe(world, Lifetime.Carried), _limit));
                        if (leg.Differences.Count > 0)
                        {
                            leg.Outcome = OrcClass.Of(leg.Differences);
                            leg.Where = where;
                            leg.At = k;
                            return false;
                        }
                    }
                    where = "step";
                    saver.Save = recorded;
                    saver.Saved = null;
                    Stepping.Step(world, to.Dt, saver);
                    if (!recorded) continue;
                    SnapshotDoc saved = saver.Saved ?? throw new InvalidOperationException("orc: the step returned without its after:step:end");
                    leg.HashGot = Hacs.Game.WorldHash.Of(world);
                    AddStepDifferences(leg, new SnapshotDiff { Relative = 0 }.Compare(Read(fightDir, to.After), saved, leg.FromFirst ? _limit : ScratchLimit));
                    leg.Outcome = OrcClass.Of(leg.Differences);
                    leg.Where = leg.Outcome == OrcOutcome.Equal ? null : where;
                    leg.At = k;
                    if (leg.Outcome == OrcOutcome.Equal && leg.HashExpected != null && leg.HashGot != leg.HashExpected)
                    {
                        // (The record equal and the hash not: the hash reads what the record does not hold. Never seen; a difference if it is.)
                        leg.Outcome = OrcOutcome.Differs;
                        leg.Where = "hash";
                        leg.Reason = "worldHash: expected " + leg.HashExpected + ", got " + leg.HashGot;
                    }
                    return leg.Outcome == OrcOutcome.Equal;
                }
                catch (NotPortedException e)
                {
                    Fail(leg, OrcOutcome.Stopped, where == "step" ? "step." + saver.Phase : where, k, e.Message, OrcRunner.SiteOf(e));
                    return false;
                }
                catch (Exception e)
                {
                    Fail(leg, OrcOutcome.Threw, where == "step" ? "step." + saver.Phase : where, k, e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e));
                    return false;
                }
            }
            return true;
        }

        /// <summary>How many differences a resumed leg's step is read for, before the engine's are left out.</summary>
        private const int ScratchLimit = 4096;

        /// <summary>
        /// The step's differences onto the leg. A resumed leg's world came from think.json, a Carried record, which does not hold the
        /// engine's Step-lifetime state (the think's grids and the crowd grids' pools, whose lengths are the fight's high-water marks): C#
        /// makes them afresh, so under `engine.` a resumed leg, and every leg chained onto it, cannot be the JS's, and those paths are left
        /// out of it (counted in <see cref="OrcChainLeg.EngineLeftOut"/>). A leg whose world has come from the fight's first record
        /// (<see cref="OrcChainLeg.FromFirst"/>) is compared whole.
        /// </summary>
        private void AddStepDifferences(OrcChainLeg leg, List<SnapshotDifference> found)
        {
            for (int i = 0; i < found.Count; i++)
            {
                if (!leg.FromFirst && found[i].Path.StartsWith("engine.", StringComparison.Ordinal)) leg.EngineLeftOut += 1;
                else if (leg.Differences.Count < _limit) leg.Differences.Add(found[i]);
            }
        }

        private static void Fail(OrcChainLeg leg, OrcOutcome outcome, string where, int at, string reason, string site)
        {
            leg.Outcome = outcome;
            leg.Where = where;
            leg.At = at;
            leg.Reason = reason;
            leg.Site = site;
        }

        private static string Cell(string text)
        {
            if (text == null) return "";
            string one = text.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
            return one.Length > 260 ? one.Substring(0, 260) + "..." : one;
        }

        private static string What(OrcChainLeg leg) =>
            leg.Outcome == OrcOutcome.Equal ? "" : leg.Where + "@" + leg.At.ToString(CultureInfo.InvariantCulture) + ": "
                + (leg.Differences.Count > 0 ? leg.Differences[0].ToString() : leg.Reason + (leg.Site != null ? " @ " + leg.Site : ""));

        /// <summary>One line per leg, for the console.</summary>
        public static string Line(OrcChainLeg leg) =>
            "chain " + leg.Fight + " " + leg.From.ToString(CultureInfo.InvariantCulture) + ".." + leg.To.ToString(CultureInfo.InvariantCulture) + (leg.Chained ? " chained " : " resumed ")
                + leg.Outcome.ToString().ToLowerInvariant() + " " + Cell(What(leg)) + (leg.EngineLeftOut > 0 ? " [engine: " + leg.EngineLeftOut.ToString(CultureInfo.InvariantCulture) + " left out]" : "") + " (" + leg.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms)";

        /// <summary>The table: per fight, how far the chain ran from its first record, its legs by outcome, and each leg that is not equal.</summary>
        public static string Table(string corpusDir, List<OrcChainLeg> legs)
        {
            var md = new StringBuilder();
            md.Append("# ORC's chain: a fight thought and stepped in C# from one JS record\n\n");
            md.Append("Corpus: `").Append(corpusDir.Replace('\\', '/')).Append("`. Each leg runs from one recorded step to the next (Think.ThinkAll, Stepping.Step per step) ")
                .Append("and is compared at its last step: after the think at Carried, at after:step:end at Relative 0, and by worldHash. A leg that ends equal hands its world on ")
                .Append("(chained); after one that does not, the next starts from the JS's record (resumed), and its step and those of the legs chained onto it are compared without the paths under `engine.` ")
                .Append("(the engine's Step-lifetime state is not in a Carried record, so C# has made it afresh). `Chain from 1` is the last step reached from the first record with ")
                .Append("every leg equal. Made by `dotnet run -c Release --project unity/dotnet-sim/orc -- --chain --corpus <dir> --table <md>`.\n\n");
            md.Append("| Fight | Last step | Chain from 1 | Legs | Equal | Not equal | Longest chain (steps) |\n|---|---:|---:|---:|---:|---:|---:|\n");
            var bad = new StringBuilder();
            int at = 0;
            while (at < legs.Count)
            {
                string fight = legs[at].Fight;
                int count = 0, equal = 0, reached = 0, longest = 0, run = 0, runFrom = 0, last = 0;
                bool whole = true;
                for (; at < legs.Count && legs[at].Fight == fight; at++)
                {
                    OrcChainLeg leg = legs[at];
                    count += 1;
                    last = leg.To;
                    if (!leg.Chained) runFrom = leg.From;
                    if (leg.Outcome == OrcOutcome.Equal)
                    {
                        equal += 1;
                        run = leg.To - runFrom + 1;
                        if (run > longest) longest = run;
                        if (whole) reached = leg.To;
                    }
                    else
                    {
                        whole = false;
                        bad.Append("| ").Append(fight).Append(" | ").Append(leg.From.ToString(CultureInfo.InvariantCulture)).Append("..").Append(leg.To.ToString(CultureInfo.InvariantCulture))
                            .Append(" | ").Append(leg.Chained ? "chained" : "resumed").Append(" | ").Append(leg.Outcome.ToString().ToLowerInvariant()).Append(" | ").Append(Cell(What(leg))).Append(" |\n");
                    }
                }
                md.Append("| ").Append(fight).Append(" | ").Append(last.ToString(CultureInfo.InvariantCulture)).Append(" | ").Append(reached.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                    .Append(count.ToString(CultureInfo.InvariantCulture)).Append(" | ").Append(equal.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                    .Append((count - equal).ToString(CultureInfo.InvariantCulture)).Append(" | ").Append(longest.ToString(CultureInfo.InvariantCulture)).Append(" |\n");
            }
            if (bad.Length > 0) md.Append("\n## The legs that are not equal\n\n| Fight | Steps | World | Outcome | First difference or stop |\n|---|---|---|---|---|\n").Append(bad);
            return md.ToString();
        }

        /// <summary>The CLI's --chain mode (Program.cs hands it the arguments).</summary>
        public static int Main(Tables tables, string corpus, string only, string table)
        {
            var runner = new OrcChainRunner(tables, AiData.Load(name => SimFiles.Read("Data", name)));
            var fights = new List<string>(Directory.GetDirectories(corpus));
            fights.Sort(StringComparer.Ordinal);
            var legs = new List<OrcChainLeg>();
            for (int i = 0; i < fights.Count; i++)
            {
                if (!File.Exists(Path.Combine(fights[i], "index.json"))) continue;
                if (only != null && Path.GetFileName(fights[i]) != only) continue;
                // (The replays' loop is this one. A census or mechanism fight has its own driver, which may do more between steps than think:
                // chained only when asked for by name.)
                if (only == null && Driver(fights[i]) != "replay") continue;
                legs.AddRange(runner.Run(fights[i], leg => Console.WriteLine(Line(leg))));
            }
            if (table != null) File.WriteAllText(table, Table(corpus, legs));
            int equal = 0;
            for (int i = 0; i < legs.Count; i++) if (legs[i].Outcome == OrcOutcome.Equal) equal += 1;
            Console.WriteLine("chain: " + legs.Count + " legs: " + equal + " equal, " + (legs.Count - equal) + " not");
            return 0;
        }
    }
}
