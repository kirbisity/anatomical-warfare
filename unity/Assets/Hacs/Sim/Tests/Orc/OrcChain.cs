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
// A12 (W2c): from C#'s own world 0 too (Sim.CreateWorld from the fight's recorded createWorld arguments, its set-up run in C#: OrcFights.cs),
// the legs and the run alone start from it at step 1, and the fight ends at its verdict (OrcWhole); by default world 0 is the JS's record.
//
// A dense index (orc.mjs --dense, A12's W2b: `dense` holds every step's worldHash after the think and after the step, the full records at
// step 1, every 10th step, the last and each step with an event): every step a leg runs is compared by worldHash at both halves too, and a
// leg stops at the first that differs (`think.hash` or `step.hash` at that step), so it names the step and half, not only its end; the
// pair's records are one more recording (`orc.mjs --dense --fight F --steps k-1,k --out <the corpus>`). And the fight is run once more
// alone (Alone): from its first record to its last step, never reloaded, compared by worldHash at every step's two halves only, the first
// step and half where C#'s hash parts from the JS's (records' null-against-undefined and key-order differences move no hash).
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
        /// <summary>With a dense index: the worldHashes compared at its steps' two halves (the last one compared is the first that differs).</summary>
        public int HashesCompared;
        public double Ms;
    }

    /// <summary>A dense fight run alone: C# from its first record to its last step, never reloaded, compared by worldHash at every half.</summary>
    public sealed class OrcChainAlone
    {
        public string Fight;
        /// <summary>The dense index's steps, and the full records among them.</summary>
        public int Steps;
        public int Records;
        /// <summary>The first record's step (the run's start), and the last step whose two hashes were both the JS's.</summary>
        public int From;
        public int Ran;
        /// <summary>Where it parted from the JS (0: never): the step, `think` or `step` (the half), the hashes; or the stop's outcome.</summary>
        public int At;
        public string Half;
        public string Expected;
        public string Got;
        public OrcOutcome Outcome;
        public string Reason;
        public string Site;
        public double Ms;
        /// <summary>The world after the last step it ran (C#'s: the verdict is read from it).</summary>
        public World World;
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

        /// <summary>A dense index's lines: per step (1-based) the JS's worldHash after the think (half 0) and after the step (half 1).</summary>
        private sealed class Dense
        {
            public readonly List<string> Think = new List<string>();
            public readonly List<string> Step = new List<string>();

            public int Count => Think.Count;

            /// <summary>The hash of step <paramref name="step"/>'s half, or null past the index's last step.</summary>
            public string Hash(int step, int half) => step >= 1 && step <= Think.Count ? (half == 0 ? Think : Step)[step - 1] : null;

            public static Dense Of(DataNode index)
            {
                if (!index.Has("dense") || index["dense"].IsNull) return null;
                var dense = new Dense();
                IReadOnlyList<DataNode> lines = index["dense"].Items;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i]["step"].Int() != i + 1) throw new InvalidDataException("orc chain: the dense index's line " + i + " is step " + lines[i]["step"].Int() + ", not " + (i + 1));
                    IReadOnlyList<DataNode> hash = lines[i]["hash"].Items;
                    dense.Think.Add(hash[0].Text());
                    dense.Step.Add(hash[1].Text());
                }
                return dense;
            }
        }

        private static List<Recorded> Index(string fightDir, out string fight, out Dense dense)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            fight = index["fight"].Text();
            dense = Dense.Of(index);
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

        /// <summary>The men the driver's think leaves out (thinkAll's third argument): OrcFights.Still.</summary>
        private static OrderedSet<double> Still(string fight, World world) => OrcFights.Still(fight, world);

        /// <summary>The world the last <see cref="Run(string, World, SnapshotCodec, Action{OrcChainLeg})"/> ended with (null: its last leg did not end equal).</summary>
        public World Last { get; private set; }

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
        public List<OrcChainLeg> Run(string fightDir, Action<OrcChainLeg> each = null) => Run(fightDir, null, null, each);

        /// <summary>
        /// A fight's legs from <paramref name="start"/>, the fight's world 0 made by C# (saved by <paramref name="startCodec"/>): its first leg runs
        /// from step 1 to the first recorded step on it, and every leg chained from it is compared whole (`engine.` too). Null: from the first
        /// record, loaded.
        /// </summary>
        public List<OrcChainLeg> Run(string fightDir, World start, SnapshotCodec startCodec, Action<OrcChainLeg> each)
        {
            List<Recorded> steps = Index(fightDir, out string fight, out Dense dense);
            var legs = new List<OrcChainLeg>();
            World world = start;
            SnapshotCodec codec = startCodec;
            bool fromFirst = start != null;
            Last = null;
            for (int i = 0; i < steps.Count; i++)
            {
                Recorded to = steps[i];
                int from = i == 0 ? (start != null ? 1 : to.Step) : steps[i - 1].Step + 1;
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
                            // (W2a: a first record whose world has already stepped is not the fight's first: the staff smash's is 18 thinks
                            // and steps in, replay.mjs:163-175, so its engine state is the set-up's, which no Carried record holds.)
                            if (world.Steps != null) fromFirst = false;
                        }
                        catch (Exception e)
                        {
                            world = null;
                            Fail(leg, OrcOutcome.Unloadable, "load", to.Step, e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e));
                        }
                    }
                }
                leg.FromFirst = fromFirst;
                if (world != null && !Leg(fightDir, fight, world, codec, leg, to, dense)) world = null;
                leg.Ms = clock.Elapsed.TotalMilliseconds;
                legs.Add(leg);
                each?.Invoke(leg);
            }
            Last = world;
            return legs;
        }

        /// <summary>
        /// The leg's steps run on <paramref name="world"/>; true when it ended equal to the JS, so the world may be handed on. With a dense
        /// index each step's two halves are compared by worldHash too (a recorded step's record first: it names what differs).
        /// </summary>
        private bool Leg(string fightDir, string fight, World world, SnapshotCodec codec, OrcChainLeg leg, Recorded to, Dense dense)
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
                    if (!HashHolds(leg, dense, k, 0, world)) return false;
                    where = "step";
                    saver.Save = recorded;
                    saver.Saved = null;
                    Stepping.Step(world, to.Dt, saver);
                    if (!recorded)
                    {
                        if (!HashHolds(leg, dense, k, 1, world)) return false;
                        continue;
                    }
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
                    // (The dense line's hash after the step is the record's, compared just now: counted, not compared twice.)
                    if (dense != null && dense.Hash(k, 1) != null) leg.HashesCompared += 1;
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

        /// <summary>
        /// With a dense index: C#'s worldHash at step <paramref name="k"/>'s half (0 after the think, 1 after the step) against the JS's; false,
        /// and the leg differs there (`think.hash` or `step.hash`), when they part. True with no dense index or past its last step.
        /// </summary>
        private static bool HashHolds(OrcChainLeg leg, Dense dense, int k, int half, World world)
        {
            string expected = dense?.Hash(k, half);
            if (expected == null) return true;
            leg.HashesCompared += 1;
            string got = Hacs.Game.WorldHash.Of(world);
            if (got == expected) return true;
            leg.Outcome = OrcOutcome.Differs;
            leg.Where = half == 0 ? "think.hash" : "step.hash";
            leg.At = k;
            leg.Reason = "worldHash after the " + (half == 0 ? "think" : "step") + ": expected " + expected + ", got " + got;
            return false;
        }

        /// <summary>
        /// A dense fight alone: loaded from its first record's think.json, thought and stepped to the index's last step with no record loaded
        /// again, compared by worldHash at every step's two halves (no record: the legs compare those), stopped at the first that differs or
        /// at a stop. Null for a fight with no dense index.
        /// </summary>
        public OrcChainAlone Alone(string fightDir) => Alone(fightDir, null, null);

        /// <summary>The same from <paramref name="start"/>, the fight's world 0 made by C#, at step 1 (null: from the first record, loaded).</summary>
        public OrcChainAlone Alone(string fightDir, World start, SnapshotCodec startCodec)
        {
            List<Recorded> steps = Index(fightDir, out string fight, out Dense dense);
            if (dense == null) return null;
            var clock = Stopwatch.StartNew();
            var alone = new OrcChainAlone { Fight = fight, Steps = dense.Count, Records = steps.Count, Outcome = OrcOutcome.Equal };
            if (start == null && (steps.Count == 0 || steps[0].Think == null))
            {
                alone.Outcome = OrcOutcome.Unloadable;
                alone.Reason = "no first record with a think.json";
                return alone;
            }
            alone.From = start != null ? 1 : steps[0].Step;
            alone.Ran = alone.From - 1;
            World world = start;
            SnapshotCodec codec = startCodec ?? new SnapshotCodec(_tables);
            if (world == null)
            {
                try
                {
                    world = codec.LoadProbe(Read(fightDir, steps[0].Think));
                    Hacs.Sim.Physics.Ladders.SeedLoaded(world);
                }
                catch (Exception e)
                {
                    alone.Outcome = OrcOutcome.Unloadable;
                    alone.Reason = e.GetType().Name + ": " + e.Message;
                    alone.Site = OrcRunner.SiteOf(e);
                    return alone;
                }
            }
            var saver = new EndSaver(codec);
            double dt = steps.Count > 0 ? steps[0].Dt : 1.0 / 60.0;
            for (int k = alone.From; k <= dense.Count; k++)
            {
                string where = "think";
                try
                {
                    Hacs.Sim.AI.Think.ThinkAll(_ai, world, dt, Still(fight, world));
                    if (!AloneHolds(alone, dense, k, 0, world)) break;
                    where = "step";
                    Stepping.Step(world, dt, saver);
                    if (!AloneHolds(alone, dense, k, 1, world)) break;
                    alone.Ran = k;
                }
                catch (NotPortedException e)
                {
                    AloneStops(alone, OrcOutcome.Stopped, k, where == "step" ? "step." + saver.Phase : where, e.Message, OrcRunner.SiteOf(e));
                    break;
                }
                catch (Exception e)
                {
                    AloneStops(alone, OrcOutcome.Threw, k, where == "step" ? "step." + saver.Phase : where, e.GetType().Name + ": " + e.Message, OrcRunner.SiteOf(e));
                    break;
                }
            }
            alone.Ms = clock.Elapsed.TotalMilliseconds;
            alone.World = world;
            return alone;
        }

        private static bool AloneHolds(OrcChainAlone alone, Dense dense, int k, int half, World world)
        {
            string got = Hacs.Game.WorldHash.Of(world);
            string expected = dense.Hash(k, half);
            if (got == expected) return true;
            alone.Outcome = OrcOutcome.Differs;
            alone.At = k;
            alone.Half = half == 0 ? "think" : "step";
            alone.Expected = expected;
            alone.Got = got;
            return false;
        }

        private static void AloneStops(OrcChainAlone alone, OrcOutcome outcome, int k, string half, string reason, string site)
        {
            alone.Outcome = outcome;
            alone.At = k;
            alone.Half = half;
            alone.Reason = reason;
            alone.Site = site;
        }

        /// <summary>One line for the console: how far a dense fight ran alone.</summary>
        public static string Line(OrcChainAlone alone) =>
            "alone " + alone.Fight + " " + alone.From.ToString(CultureInfo.InvariantCulture) + ".." + alone.Steps.ToString(CultureInfo.InvariantCulture) + " " + AloneWhat(alone)
                + " (" + alone.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms)";

        private static string AloneWhat(OrcChainAlone alone)
        {
            string ran = "ran to " + alone.Ran.ToString(CultureInfo.InvariantCulture);
            switch (alone.Outcome)
            {
                case OrcOutcome.Equal: return "equal at every half: " + ran;
                case OrcOutcome.Differs:
                    return alone.Half + ".hash@" + alone.At.ToString(CultureInfo.InvariantCulture) + ": worldHash after the " + alone.Half + ": expected " + alone.Expected + ", got " + alone.Got + "; " + ran;
                default:
                    return alone.Outcome.ToString().ToLowerInvariant() + " " + alone.Half + "@" + alone.At.ToString(CultureInfo.InvariantCulture) + ": " + alone.Reason
                        + (alone.Site != null ? " @ " + alone.Site : "") + "; " + ran;
            }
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
                + (leg.Differences.Count > 0 ? Told(leg.Differences[0]) : leg.Reason + (leg.Site != null ? " @ " + leg.Site : ""));

        /// <summary>
        /// A difference as a line tells it: a key order from where the two orders part (the key there, the one before it, and five more on
        /// each side), so a cell cut at 260 characters still names it; any other as SnapshotDifference says it.
        /// </summary>
        public static string Told(SnapshotDifference d)
        {
            if (!d.Path.EndsWith(" (key order)", StringComparison.Ordinal)) return d.ToString();
            string[] expected = d.Expected.Split(','), got = d.Actual.Split(',');
            int at = 0;
            while (at < expected.Length && at < got.Length && expected[at] == got[at]) at++;
            return d.Path + ": parts at key " + at.ToString(CultureInfo.InvariantCulture) + " (after " + (at > 0 ? expected[at - 1] : "none") + "): expected "
                + From(expected, at) + ", got " + From(got, at);
        }

        private static string From(string[] keys, int at) =>
            at >= keys.Length ? "(the end)" : string.Join(",", keys, at, Math.Min(6, keys.Length - at)) + (at + 6 < keys.Length ? ",..." : "");

        /// <summary>One line per leg, for the console.</summary>
        public static string Line(OrcChainLeg leg) =>
            "chain " + leg.Fight + " " + leg.From.ToString(CultureInfo.InvariantCulture) + ".." + leg.To.ToString(CultureInfo.InvariantCulture) + (leg.Chained ? " chained " : " resumed ")
                + leg.Outcome.ToString().ToLowerInvariant() + " " + Cell(What(leg)) + (leg.EngineLeftOut > 0 ? " [engine: " + leg.EngineLeftOut.ToString(CultureInfo.InvariantCulture) + " left out]" : "") + " (" + leg.Ms.ToString("0", CultureInfo.InvariantCulture) + " ms)";

        /// <summary>
        /// The table: per fight, how far the chain ran from its first record, its legs by outcome, and each leg that is not equal; with dense
        /// fights (<paramref name="alone"/>), per fight the first step and half that differs, among the legs and alone.
        /// </summary>
        public static string Table(string corpusDir, List<OrcChainLeg> legs, List<OrcChainAlone> alone = null)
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
            if (alone != null && alone.Count > 0) md.Append(DenseTable(legs, alone));
            if (bad.Length > 0) md.Append("\n## The legs that are not equal\n\n| Fight | Steps | World | Outcome | First difference or stop |\n|---|---|---|---|---|\n").Append(bad);
            return md.ToString();
        }

        /// <summary>The dense fights' section: per fight its steps and records, the hashes its legs compared, its first difference, alone's.</summary>
        private static string DenseTable(List<OrcChainLeg> legs, List<OrcChainAlone> alone)
        {
            var md = new StringBuilder();
            md.Append("\n## Every step (dense index)\n\n")
                .Append("A dense fight's index holds the JS's worldHash after the think and after the step at every step (`orc.mjs --dense`), its full records at ")
                .Append("step 1, every 10th step, the last and each step with an event. Its legs compare both halves of every step they run, and stop at the first ")
                .Append("that differs (`think.hash`, `step.hash`); `First difference` is the fight's first leg not equal, `First hash difference` its first leg ")
                .Append("stopped by a hash (a leg resumed after a difference starts again from the JS's record). `Alone`: the fight from its first record to its last ")
                .Append("step in C# with no record loaded again, compared by worldHash at both halves of every step (no record: a null against undefined or a key's ")
                .Append("order moves no hash), to the first half that differs. A step's records on demand: `node unity/Tools~/live/orc.mjs --dense --fight <fight> ")
                .Append("--steps <k-1>,<k> --out <this corpus>`, then the chain again.\n\n")
                .Append("| Fight | Steps | Records | Hashes compared by the legs | First difference | First hash difference | Alone: first hash difference | Alone ran to |\n")
                .Append("|---|---:|---:|---:|---|---|---|---:|\n");
            for (int i = 0; i < alone.Count; i++)
            {
                OrcChainAlone a = alone[i];
                int compared = 0;
                OrcChainLeg first = null, firstHash = null;
                for (int l = 0; l < legs.Count; l++)
                {
                    if (legs[l].Fight != a.Fight) continue;
                    compared += legs[l].HashesCompared;
                    if (legs[l].Outcome == OrcOutcome.Equal) continue;
                    if (first == null) first = legs[l];
                    if (firstHash == null && legs[l].Where != null && legs[l].Where.EndsWith(".hash", StringComparison.Ordinal)) firstHash = legs[l];
                }
                md.Append("| ").Append(a.Fight).Append(" | ").Append(a.Steps.ToString(CultureInfo.InvariantCulture)).Append(" | ").Append(a.Records.ToString(CultureInfo.InvariantCulture))
                    .Append(" | ").Append(compared.ToString(CultureInfo.InvariantCulture)).Append(" of ").Append((a.Steps * 2).ToString(CultureInfo.InvariantCulture))
                    .Append(" | ").Append(first == null ? "none" : Cell(What(first)))
                    .Append(" | ").Append(firstHash == null ? "none" : Cell(What(firstHash)))
                    .Append(" | ").Append(a.Outcome == OrcOutcome.Equal ? "none" : Cell(AloneWhat(a)))
                    .Append(" | ").Append(a.Ran.ToString(CultureInfo.InvariantCulture)).Append(" |\n");
            }
            return md.ToString();
        }

        /// <summary>The CLI's --chain mode (Program.cs hands it the arguments).</summary>
        public static int Main(Tables tables, string corpus, string only, string table)
        {
            var runner = new OrcChainRunner(tables, AiData.Load(name => SimFiles.Read("Data", name)));
            var fights = new List<string>(Directory.GetDirectories(corpus));
            fights.Sort(StringComparer.Ordinal);
            var legs = new List<OrcChainLeg>();
            var alone = new List<OrcChainAlone>();
            for (int i = 0; i < fights.Count; i++)
            {
                if (!File.Exists(Path.Combine(fights[i], "index.json"))) continue;
                if (only != null && Path.GetFileName(fights[i]) != only) continue;
                // (The replays' loop is this one. A census or mechanism fight has its own driver, which may do more between steps than think:
                // chained only when asked for by name.)
                if (only == null && Driver(fights[i]) != "replay") continue;
                legs.AddRange(runner.Run(fights[i], leg => Console.WriteLine(Line(leg))));
                // (A dense fight: alone too.)
                OrcChainAlone one = runner.Alone(fights[i]);
                if (one == null) continue;
                Console.WriteLine(Line(one));
                alone.Add(one);
            }
            if (table != null) File.WriteAllText(table, Table(corpus, legs, alone));
            int equal = 0;
            for (int i = 0; i < legs.Count; i++) if (legs[i].Outcome == OrcOutcome.Equal) equal += 1;
            Console.WriteLine("chain: " + legs.Count + " legs: " + equal + " equal, " + (legs.Count - equal) + " not");
            return 0;
        }
    }
}
