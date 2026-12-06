// ORC, the whole-step parity gate (unity/Tools~/live/orc.mjs records the JS side): a step of a real fight run in C# from the JS's world after the
// think (the probe record at before:step:begin), saved, and diffed against the JS's world after the step (after:step:end) at Relative 0: every
// number by its bits, everything discrete exact, rng.state exact. Per step: equal, differs (the first differing paths), stopped (the phase and
// the placeholder, with its source site and the C# frame that threw), threw (any other exception), or unloadable (the codec refused a record).
//
// With the walk's records (orc.mjs --walk: every step-level boundary of the step) it also names the first phase after which the C# world is no
// longer the JS's (each phase's after-world compared as the step runs), and runs every step phase alone from the JS's own before-world, so a
// step that stops early still lists what each later phase reaches.
//
// Stepping's own stubs (a NotImplementedException thrown by Stepping itself: the substep loop, CrashQueue, End) are not ported code and not a
// placeholder: the runner stands in for each with the source's lines (physics.js:5124-5125, :5190-5193, :5237-5238) and lists the stand-ins
// it used with the step; `Strict` stops there instead. Nothing here changes Sim/Core.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests.Orc
{
    public enum OrcOutcome
    {
        /// <summary>The step ran whole and its save is the JS's after-world, bit for bit.</summary>
        Equal,
        /// <summary>The step ran whole and its save differs in a number or another value (a string, a bool, a kind, a length).</summary>
        Differs,
        /// <summary>
        /// The codec's classes, kept apart from Differs (slice A5's; the gauge is the same, Relative 0): only undefined against null ...
        /// </summary>
        Nullish,
        /// <summary>... a key added, missing (an absent key against any value) or out of order ...</summary>
        Keys,
        /// <summary>... or identity: sharing between rows, or a row that is a table object in one and not the other.</summary>
        Identity,
        /// <summary>A placeholder (NotPortedException) stopped it.</summary>
        Stopped,
        /// <summary>Another exception stopped it.</summary>
        Threw,
        /// <summary>The codec could not load the before record (or save the world).</summary>
        Unloadable,
    }

    /// <summary>How a difference is classed: the codec's classes apart from a value's.</summary>
    public static class OrcClass
    {
        public const int Count = (int)OrcOutcome.Unloadable + 1;

        public static OrcOutcome Of(SnapshotDifference d)
        {
            if (d.Path.StartsWith("tables(", StringComparison.Ordinal) || d.Actual.EndsWith("sharing differs", StringComparison.Ordinal)) return OrcOutcome.Identity;
            if (d.Path.EndsWith(" (key order)", StringComparison.Ordinal) || d.Expected == "no key" || d.Actual == "no key") return OrcOutcome.Keys;
            if ((d.Expected == "undefined" && d.Actual == "null") || (d.Expected == "null" && d.Actual == "undefined")) return OrcOutcome.Nullish;
            return OrcOutcome.Differs;
        }

        /// <summary>Equal with none; Differs if any is a value's; else the codec class of the first.</summary>
        public static OrcOutcome Of(List<SnapshotDifference> found)
        {
            if (found.Count == 0) return OrcOutcome.Equal;
            for (int i = 0; i < found.Count; i++) if (Of(found[i]) == OrcOutcome.Differs) return OrcOutcome.Differs;
            return Of(found[0]);
        }

        /// <summary>The classes present, as `nullish+keys`.</summary>
        public static string Present(List<SnapshotDifference> found)
        {
            var names = new List<string>();
            for (int i = 0; i < found.Count; i++)
            {
                string name = Of(found[i]).ToString().ToLowerInvariant();
                if (!names.Contains(name)) names.Add(name);
            }
            return string.Join("+", names);
        }

        /// <summary>The run went whole (equal, or any class of difference).</summary>
        public static bool Ran(OrcOutcome outcome) => outcome <= OrcOutcome.Identity;
    }

    public sealed class OrcOptions
    {
        /// <summary>Stop at Stepping's own stubs instead of standing in for them.</summary>
        public bool Strict;
        /// <summary>Use the walk's boundary records where the step has them.</summary>
        public bool Walk = true;
        /// <summary>Differences kept per comparison (enough to class them: a value's difference anywhere among them makes it Differs).</summary>
        public int Limit = 64;
        /// <summary>A test's mutation, applied to the world after this phase runs (the runner's proof that it sees one ulp).</summary>
        public StepPhase? MutateAfter;
        public Action<World> Mutate;
    }

    /// <summary>One phase run alone from the JS's before-world (the walk).</summary>
    public sealed class OrcPhaseResult
    {
        public string Phase;
        public OrcOutcome Outcome;
        public string Reason;
        public string Site;
        public string FirstDifference;
        /// <summary>The classes of its differences (`nullish+keys`).</summary>
        public string Classes;
        /// <summary>Stepping.Run's time, without the load and the save.</summary>
        public double Ms;
    }

    public sealed class OrcStepResult
    {
        public string Fight;
        public int Step;
        public double Dt;
        public OrcOutcome Outcome;
        /// <summary>Where it stopped or threw: a step phase (`prelude`) or a substep's (`substeps.sub3.contacts`).</summary>
        public string Phase;
        /// <summary>The exception's message: a placeholder's names its source site (`not ported: physics.js:2828 opponentFor (C7.1)`).</summary>
        public string Reason;
        /// <summary>The C# frame that threw (`Physics/Roots.cs:123 Roots.Prelude`), when the build has line numbers.</summary>
        public string Site;
        public readonly List<SnapshotDifference> Differences = new List<SnapshotDifference>();
        /// <summary>Stepping's stubs the runner stood in for (substeps, crashQueue, end).</summary>
        public readonly List<string> StandIns = new List<string>();
        /// <summary>The walk: the step phases whose after-world was the JS's, in order, before the first that was not (or the stop).</summary>
        public readonly List<string> EqualPhases = new List<string>();
        /// <summary>The walk: the first step phase after which the C# world differs from the JS's, and how.</summary>
        public string DriftPhase;
        public readonly List<SnapshotDifference> DriftDifferences = new List<SnapshotDifference>();
        /// <summary>Each step phase's time in the whole run, as far as it ran (Stepping.Run only: the walk's checks are not timed).</summary>
        public readonly OrderedMap<string, double> PhaseMs = new OrderedMap<string, double>();
        /// <summary>The walk: each step phase alone from the JS's before-world.</summary>
        public readonly List<OrcPhaseResult> Alone = new List<OrcPhaseResult>();
        /// <summary>The kinds of the events the JS's step made (the index's).</summary>
        public string[] Kinds;
        public double Ms;
    }

    /// <summary>A recorded step (orc.mjs index.json): its files, relative to the fight's directory.</summary>
    public sealed class OrcRecordedStep
    {
        public string Fight;
        public string Dir;
        public int Step;
        public double Dt;
        public string Before;
        public string After;
        /// <summary>Boundary name (`after:step:press`) -> file, with the walk.</summary>
        public readonly OrderedMap<string, string> Boundaries = new OrderedMap<string, string>();
        public string[] Kinds;

        public static List<OrcRecordedStep> Index(string fightDir)
        {
            DataNode index = Data.Parse(File.ReadAllText(Path.Combine(fightDir, "index.json")), "index.json");
            var steps = new List<OrcRecordedStep>();
            string fight = index["fight"].Text();
            IReadOnlyList<DataNode> list = index["steps"].Items;
            for (int i = 0; i < list.Count; i++)
            {
                DataNode s = list[i];
                var step = new OrcRecordedStep { Fight = fight, Dir = fightDir, Step = s["step"].Int(), Dt = s["dt"].Number(), Before = s["before"].Text(), After = s["after"].Text() };
                IReadOnlyList<DataNode> bounds = s["boundaries"].Items;
                for (int b = 0; b < bounds.Count; b++) step.Boundaries[bounds[b]["boundary"].Text()] = bounds[b]["file"].Text();
                IReadOnlyList<DataNode> kinds = s["kinds"].Items;
                step.Kinds = new string[kinds.Count];
                for (int k = 0; k < kinds.Count; k++) step.Kinds[k] = kinds[k].Text();
                steps.Add(step);
            }
            return steps;
        }
    }

    public sealed class OrcRunner
    {
        private readonly Tables _tables;
        private readonly OrcOptions _options;

        public OrcRunner(Tables tables, OrcOptions options = null)
        {
            _tables = tables;
            _options = options ?? new OrcOptions();
        }

        /// <summary>A step phase's key in the JS probes: the enum name with a small first letter (Stepping.cs).</summary>
        public static string Key(StepPhase phase) => Small(phase.ToString());

        public static string Key(SubstepPhase phase) => Small(phase.ToString());

        private static string Small(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        private SnapshotDoc Read(OrcRecordedStep step, string file) => SnapshotDoc.Parse(File.ReadAllText(Path.Combine(step.Dir, file)));

        /// <summary>The whole step from the before record, and with the walk's records each phase's check and each phase alone.</summary>
        public OrcStepResult Run(OrcRecordedStep step)
        {
            var clock = Stopwatch.StartNew();
            var result = new OrcStepResult { Fight = step.Fight, Step = step.Step, Dt = step.Dt, Kinds = step.Kinds };
            bool walk = _options.Walk && step.Boundaries.Count > 2;
            var codec = new SnapshotCodec(_tables);
            World world;
            try
            {
                world = codec.LoadProbe(Read(step, step.Before));
            }
            catch (Exception e)
            {
                Fail(result, OrcOutcome.Unloadable, "load", e);
                result.Ms = clock.Elapsed.TotalMilliseconds;
                return result;
            }
            var tracker = new Tracker(this, step, codec, result, walk);
            try
            {
                RunStep(world, step.Dt, tracker, result.StandIns);
                SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
                result.Differences.AddRange(new SnapshotDiff { Relative = 0 }.Compare(Read(step, step.After), saved, _options.Limit));
                result.Outcome = OrcClass.Of(result.Differences);
                if (result.Outcome != OrcOutcome.Equal && result.DriftPhase == null && walk) result.DriftPhase = "(no phase: only the whole step)";
            }
            catch (NotPortedException e)
            {
                Fail(result, OrcOutcome.Stopped, tracker.Where, e);
            }
            catch (Exception e)
            {
                Fail(result, OrcOutcome.Threw, tracker.Where, e);
            }
            if (walk) Alone(step, result);
            result.Ms = clock.Elapsed.TotalMilliseconds;
            return result;
        }

        private static void Fail(OrcStepResult result, OrcOutcome outcome, string where, Exception e)
        {
            result.Outcome = outcome;
            result.Phase = where;
            result.Reason = Reason(e);
            result.Site = SiteOf(e);
        }

        private static string Reason(Exception e) => e is NotPortedException ? e.Message : e.GetType().Name + ": " + e.Message;

        /// <summary>
        /// Where it threw, in Sim/Core: the first frame (`Physics/Roots.cs:123 Roots.Prelude`); when that is a placeholder's own file (a
        /// *Placeholders, *Pending, *Seams file, or a helper that makes the exception), the frame that called it too, after a `&lt;`: the call to swap.
        /// </summary>
        public static string SiteOf(Exception e)
        {
            StackFrame[] frames = new StackTrace(e, true).GetFrames();
            if (frames == null) return "";
            string site = "";
            for (int i = 0; i < frames.Length; i++)
            {
                System.Reflection.MethodBase method = frames[i].GetMethod();
                if (method == null || method.DeclaringType == null) continue;
                string file = frames[i].GetFileName();
                string at = (file ?? "").Replace('\\', '/');
                int core = at.IndexOf("/Sim/Core/", StringComparison.Ordinal);
                if (file != null && core < 0) continue;
                if (core >= 0) at = at.Substring(core + "/Sim/Core/".Length);
                string frame = (file == null ? "" : at + ":" + frames[i].GetFileLineNumber().ToString(CultureInfo.InvariantCulture) + " ") + method.DeclaringType.Name + "." + method.Name;
                bool stand = at.Contains("Placeholder") || at.Contains("Pending") || at.Contains("Seams") || method.Name == "CensusGap";
                // (a placeholder's own frames: the outermost is kept, the member a swap replaces; then its caller)
                if (!stand) return site.Length > 0 ? site + " < " + frame : frame;
                site = frame;
            }
            return site;
        }

        // ---- the step: Stepping's phases in its order, a stand-in only where Stepping itself has none --------------------------------

        private void RunStep(World world, double dt, Tracker tracker, List<string> standIns)
        {
            for (int at = 0; at < Stepping.StepPhaseCount; at += 1)
            {
                StepPhase phase = (StepPhase)at;
                tracker.Before(world, phase);
                RunPhase(world, phase, dt, tracker, standIns);
                tracker.After(world, phase);
            }
        }

        private void RunPhase(World world, StepPhase phase, double dt, IPhaseProbe probe, List<string> standIns)
        {
            try
            {
                Stepping.Run(world, phase, dt, probe);
                return;
            }
            catch (NotImplementedException e) when (!_options.Strict && IsSteppingStub(e))
            {
                Note(standIns, Key(phase));
            }
            if (phase == StepPhase.Substeps) SubstepsStandIn(world, probe, standIns);
            else if (phase == StepPhase.End) EndStandIn(world, dt);
            else throw new InvalidOperationException("orc: no stand-in for Stepping's stub " + phase);
        }

        private void RunPhase(World world, SubstepPhase phase, in Substep substep, List<string> standIns)
        {
            try
            {
                Stepping.Run(world, phase, substep);
                return;
            }
            catch (NotImplementedException e) when (!_options.Strict && IsSteppingStub(e))
            {
                Note(standIns, Key(phase));
            }
            if (phase == SubstepPhase.CrashQueue) CrashQueueStandIn(world);
            else throw new InvalidOperationException("orc: no stand-in for Stepping's stub " + phase);
        }

        private static void Note(List<string> list, string name)
        {
            if (!list.Contains(name)) list.Add(name);
        }

        /// <summary>Thrown by Stepping itself (an unported line of the step's table), not by a phase it calls.</summary>
        private static bool IsSteppingStub(NotImplementedException e) => e.TargetSite != null && e.TargetSite.DeclaringType == typeof(Stepping);

        /// <summary>
        /// Stand-in for Stepping.Substeps (physics.js:5124-5125): `for (substep = 0; substep &lt; WORLD.substeps; substep += 1)`, `time = world.time +
        /// substep * h`, h as PhysicalMen kept it; each substep's phases in Stepping's order (RunSubstep's loop, so CrashQueue's stub can be stood in for).
        /// </summary>
        private void SubstepsStandIn(World world, IPhaseProbe probe, List<string> standIns)
        {
            double h = world.Engine.Physics.H ?? throw new InvalidOperationException("orc: Engine.Physics.H unset before the substeps");
            double substeps = world.Tables.Config.World.Substeps;
            for (int index = 0; index < substeps; index += 1)
            {
                var substep = new Substep(index, h, world.Time + index * h);
                for (int at = 0; at < Stepping.SubstepPhaseCount; at += 1)
                {
                    SubstepPhase phase = (SubstepPhase)at;
                    probe?.Before(world, phase, substep);
                    RunPhase(world, phase, substep, standIns);
                    probe?.After(world, phase, substep);
                }
            }
        }

        /// <summary>Stand-in for Stepping.CrashQueue (physics.js:5190-5193): each queued man's crashDv null, the queue cleared (the same list).</summary>
        private static void CrashQueueStandIn(World world)
        {
            if (world.CrashQueued == null) return;
            for (int at = 0; at < world.CrashQueued.Count; at += 1) world.CrashQueued[at].CrashDv = null; // js-for-of
            world.CrashQueued.Clear();
        }

        /// <summary>Stand-in for Stepping.End (physics.js:5237-5238).</summary>
        private static void EndStandIn(World world, double dt)
        {
            world.Time += dt;
            world.LastDt = dt;
        }

        // ---- the walk -------------------------------------------------------------------------------------------------------------------

        /// <summary>Each step phase alone, from the JS's world before it to the JS's world after it.</summary>
        private void Alone(OrcRecordedStep step, OrcStepResult result)
        {
            for (int at = 0; at < Stepping.StepPhaseCount; at += 1)
            {
                StepPhase phase = (StepPhase)at;
                string key = Key(phase);
                if (!step.Boundaries.TryGetValue("before:step:" + key, out string before) || !step.Boundaries.TryGetValue("after:step:" + key, out string after)) continue;
                var alone = new OrcPhaseResult { Phase = key };
                result.Alone.Add(alone);
                var codec = new SnapshotCodec(_tables);
                World world;
                try
                {
                    world = codec.LoadProbe(Read(step, before));
                }
                catch (Exception e)
                {
                    alone.Outcome = OrcOutcome.Unloadable;
                    alone.Reason = Reason(e);
                    continue;
                }
                var tracker = new Tracker(null, step, codec, null, false);
                try
                {
                    tracker.Before(world, phase);
                    var clock = Stopwatch.StartNew();
                    RunPhase(world, phase, step.Dt, tracker, new List<string>());
                    alone.Ms = clock.Elapsed.TotalMilliseconds;
                    if (_options.MutateAfter == phase) _options.Mutate(world);
                    List<SnapshotDifference> found = new SnapshotDiff { Relative = 0 }.Compare(Read(step, after), codec.SaveProbe(world, Lifetime.Step), _options.Limit);
                    alone.Outcome = OrcClass.Of(found);
                    if (found.Count > 0)
                    {
                        alone.FirstDifference = found[0].ToString();
                        alone.Classes = OrcClass.Present(found);
                    }
                }
                catch (NotPortedException e)
                {
                    alone.Outcome = OrcOutcome.Stopped;
                    alone.Reason = e.Message;
                    alone.Site = SiteOf(e);
                    if (phase == StepPhase.Substeps) alone.Phase = tracker.Where;
                }
                catch (Exception e)
                {
                    alone.Outcome = OrcOutcome.Threw;
                    alone.Reason = Reason(e);
                    alone.Site = SiteOf(e);
                    if (phase == StepPhase.Substeps) alone.Phase = tracker.Where;
                }
            }
        }

        /// <summary>Where the step is (the phase, the substep's phase), the test's mutation, and with the walk each step phase's after-world checked.</summary>
        private sealed class Tracker : IPhaseProbe
        {
            private readonly OrcRunner _runner;
            private readonly OrcRecordedStep _step;
            private readonly SnapshotCodec _codec;
            private readonly OrcStepResult _result;
            private readonly bool _walk;
            private string _phase = "";
            private string _substep = "";
            private bool _drifted;
            private readonly Stopwatch _clock = new Stopwatch();

            public Tracker(OrcRunner runner, OrcRecordedStep step, SnapshotCodec codec, OrcStepResult result, bool walk)
            {
                _runner = runner;
                _step = step;
                _codec = codec;
                _result = result;
                _walk = walk;
            }

            public string Where => _substep.Length > 0 ? _phase + "." + _substep : _phase;

            public void Before(World world, StepPhase phase)
            {
                _phase = Key(phase);
                _substep = "";
                _clock.Restart();
            }

            public void After(World world, StepPhase phase)
            {
                _clock.Stop();
                _substep = "";
                if (_runner == null) return;
                _result.PhaseMs[_phase] = _clock.Elapsed.TotalMilliseconds;
                if (_runner._options.MutateAfter == phase) _runner._options.Mutate(world);
                if (!_walk || _drifted || !_step.Boundaries.TryGetValue("after:step:" + _phase, out string file)) return;
                List<SnapshotDifference> found = new SnapshotDiff { Relative = 0 }.Compare(_runner.Read(_step, file), _codec.SaveProbe(world, Lifetime.Step), _runner._options.Limit);
                if (found.Count == 0)
                {
                    _result.EqualPhases.Add(_phase);
                    return;
                }
                _drifted = true;
                _result.DriftPhase = _phase;
                _result.DriftDifferences.AddRange(found);
            }

            public void Before(World world, SubstepPhase phase, in Substep substep) =>
                _substep = "sub" + substep.Index.ToString(CultureInfo.InvariantCulture) + "." + Key(phase);

            public void After(World world, SubstepPhase phase, in Substep substep) { }
        }
    }

    /// <summary>Every recorded step of a corpus directory (orc.mjs --corpus), run; and the report: TABLE.md and results.json.</summary>
    public static class OrcCorpus
    {
        public static List<OrcRecordedStep> Steps(string corpusDir)
        {
            var steps = new List<OrcRecordedStep>();
            string[] dirs = Directory.GetDirectories(corpusDir);
            Array.Sort(dirs, StringComparer.Ordinal);
            for (int i = 0; i < dirs.Length; i++) if (File.Exists(Path.Combine(dirs[i], "index.json"))) steps.AddRange(OrcRecordedStep.Index(dirs[i]));
            return steps;
        }

        /// <summary>The fights in the corpus's own order (corpus.json), else by name.</summary>
        public static List<string> FightOrder(string corpusDir, List<OrcStepResult> results)
        {
            var order = new List<string>();
            string file = Path.Combine(corpusDir, "corpus.json");
            if (File.Exists(file))
            {
                IReadOnlyList<DataNode> fights = Data.Parse(File.ReadAllText(file), "corpus.json")["fights"].Items;
                for (int i = 0; i < fights.Count; i++) order.Add(fights[i]["fight"].Text());
            }
            for (int i = 0; i < results.Count; i++) if (!order.Contains(results[i].Fight)) order.Add(results[i].Fight);
            return order;
        }

        private static string Cell(string text) => (text ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");

        private static string Short(OrcOutcome outcome) => outcome.ToString().ToLowerInvariant();

        /// <summary>A stop's key in the work list: the placeholder's message, or the exception's.</summary>
        private static string StopKey(string reason, string site) => reason + (string.IsNullOrEmpty(site) ? "" : " @ " + site);

        public static string Table(string corpusDir, List<OrcStepResult> results, string command)
        {
            var md = new StringBuilder();
            var counts = new int[OrcClass.Count];
            for (int i = 0; i < results.Count; i++) counts[(int)results[i].Outcome] += 1;
            md.Append("# ORC: the C# step on the JS's recorded worlds\n\n");
            md.Append("Regenerate: `").Append(command).Append("`. Corpus: ").Append(corpusDir.Replace('\\', '/')).Append(".\n");
            md.Append("Each step: the JS's world after the think (before:step:begin) loaded, the C# step run, saved, diffed against the JS's after:step:end at Relative 0. ");
            md.Append("Classes: differs is a value (a number's bits, a string, a bool, a kind, a length); nullish (undefined against null), keys (a key added, missing or out of order) ");
            md.Append("and identity (sharing, a table object) are the codec's, kept apart and never counted equal. ");
            md.Append("Stand-ins: Stepping's own stubs (the substep loop, crashQueue, end) run from the source's lines by the harness, listed per step.\n\n");
            md.Append("## Totals\n\n| steps |");
            for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(" |");
            md.Append("\n|---|");
            for (int c = 0; c < OrcClass.Count; c++) md.Append("---|");
            md.Append("\n| ").Append(results.Count).Append(" |");
            for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(counts[c]).Append(" |");
            md.Append("\n\n");

            // The work list: what stops each whole step first, by how many steps.
            var first = new Ranked();
            for (int i = 0; i < results.Count; i++)
            {
                OrcStepResult r = results[i];
                if (!OrcClass.Ran(r.Outcome)) first.Add(r.Reason, r.Phase, r.Site, r.Fight, r.Step);
            }
            md.Append("## Work list: what stops the whole step first, by steps stopped\n\n");
            first.Write(md, "steps");

            // With the walk: every phase alone, so a step's later phases are listed too.
            var alone = new Ranked();
            var aloneCounts = new int[OrcClass.Count];
            int aloneRuns = 0;
            var phaseCounts = new OrderedMap<string, int[]>();
            var firstDiff = new OrderedMap<string, string>();
            for (int i = 0; i < results.Count; i++)
            {
                OrcStepResult r = results[i];
                for (int p = 0; p < r.Alone.Count; p++)
                {
                    OrcPhaseResult a = r.Alone[p];
                    string phase = a.Phase.Split('.')[0];
                    aloneRuns += 1;
                    aloneCounts[(int)a.Outcome] += 1;
                    if (!phaseCounts.TryGetValue(phase, out int[] pc)) phaseCounts[phase] = pc = new int[OrcClass.Count];
                    pc[(int)a.Outcome] += 1;
                    if (a.Outcome != OrcOutcome.Equal && OrcClass.Ran(a.Outcome) && !firstDiff.ContainsKey(phase))
                        firstDiff[phase] = r.Fight + "@" + r.Step.ToString(CultureInfo.InvariantCulture) + " (" + a.Classes + ") " + a.FirstDifference;
                    if (OrcClass.Ran(a.Outcome)) continue;
                    alone.Add(a.Reason, a.Phase, a.Site, r.Fight, r.Step);
                }
            }
            if (aloneRuns > 0)
            {
                md.Append("\n## Each phase alone (the walk): from the JS's own world before it to the JS's after it\n\n");
                md.Append(aloneRuns).Append(" phase runs:");
                for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(aloneCounts[c]).Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(c + 1 < OrcClass.Count ? "," : ".");
                md.Append("\n\n| phase | runs |");
                for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(((OrcOutcome)c).ToString().ToLowerInvariant()).Append(" |");
                md.Append(" first difference |\n|---|---|");
                for (int c = 0; c < OrcClass.Count; c++) md.Append("---|");
                md.Append("---|\n");
                foreach (KeyValuePair<string, int[]> entry in phaseCounts) // js-for-of
                {
                    int runs = 0;
                    for (int c = 0; c < OrcClass.Count; c++) runs += entry.Value[c];
                    md.Append("| ").Append(entry.Key).Append(" | ").Append(runs).Append(" |");
                    for (int c = 0; c < OrcClass.Count; c++) md.Append(' ').Append(entry.Value[c]).Append(" |");
                    md.Append(' ').Append(Cell(firstDiff.TryGetValue(entry.Key, out string d) ? d : "")).Append(" |\n");
                }
                md.Append("\nWhat stops a phase run alone, by phase runs stopped:\n\n");
                alone.Write(md, "phase runs");
            }
            Timing(md, results);

            md.Append("\n## Per fight and step\n\n| fight | step | events | result | phase | first difference, or what stopped it | the walk | stand-ins | ms |\n|---|---|---|---|---|---|---|---|---|\n");
            List<string> fights = FightOrder(corpusDir, results);
            for (int f = 0; f < fights.Count; f++)
            {
                for (int i = 0; i < results.Count; i++)
                {
                    OrcStepResult r = results[i];
                    if (r.Fight != fights[f]) continue;
                    string what = r.Outcome == OrcOutcome.Equal ? "" : OrcClass.Ran(r.Outcome) ? "(" + OrcClass.Present(r.Differences) + ") " + r.Differences[0] : StopKey(r.Reason, r.Site);
                    var walk = new StringBuilder();
                    if (r.EqualPhases.Count > 0) walk.Append("equal through ").Append(r.EqualPhases[r.EqualPhases.Count - 1]);
                    if (r.DriftPhase != null)
                        walk.Append(walk.Length > 0 ? "; " : "").Append("first differs after ").Append(r.DriftPhase).Append(r.DriftDifferences.Count > 0 ? ": (" + OrcClass.Present(r.DriftDifferences) + ") " + r.DriftDifferences[0] : "");
                    if (r.Alone.Count > 0)
                    {
                        int equal = 0;
                        for (int p = 0; p < r.Alone.Count; p++) if (r.Alone[p].Outcome == OrcOutcome.Equal) equal += 1;
                        walk.Append(walk.Length > 0 ? "; " : "").Append("alone ").Append(equal).Append('/').Append(r.Alone.Count).Append(" equal");
                    }
                    md.Append("| ").Append(r.Fight).Append(" | ").Append(r.Step).Append(" | ").Append(Cell(Kinds(r))).Append(" | ").Append(Short(r.Outcome)).Append(" | ").Append(Cell(r.Phase))
                        .Append(" | ").Append(Cell(what)).Append(" | ").Append(Cell(walk.ToString())).Append(" | ").Append(string.Join(",", r.StandIns)).Append(" | ")
                        .Append(r.Ms.ToString("0", CultureInfo.InvariantCulture)).Append(" |\n");
                }
            }
            return md.ToString();
        }

        private static string Ms(double ms) => ms.ToString("0.000", CultureInfo.InvariantCulture);

        /// <summary>
        /// The first C# step bench: each step phase's time (Stepping.Run alone from the JS's world, Release, no load or save) over the phase runs that
        /// went whole, by fight; each phase's first run in the process left out (the JIT's).
        /// </summary>
        private static void Timing(StringBuilder md, List<OrcStepResult> results)
        {
            var samples = new OrderedMap<string, OrderedMap<string, List<double>>>();
            var seen = new List<string>();
            int dropped = 0;
            for (int i = 0; i < results.Count; i++)
            {
                OrcStepResult r = results[i];
                for (int p = 0; p < r.Alone.Count; p++)
                {
                    OrcPhaseResult a = r.Alone[p];
                    if (!OrcClass.Ran(a.Outcome)) continue;
                    if (!seen.Contains(a.Phase))
                    {
                        seen.Add(a.Phase);
                        dropped += 1;
                        continue;
                    }
                    if (!samples.TryGetValue(a.Phase, out OrderedMap<string, List<double>> byFight)) samples[a.Phase] = byFight = new OrderedMap<string, List<double>>();
                    if (!byFight.TryGetValue(r.Fight, out List<double> list)) byFight[r.Fight] = list = new List<double>();
                    list.Add(a.Ms);
                }
            }
            if (samples.Count == 0) return;
            md.Append("\n## Step bench (C#, Release): each phase's time in ms, over the phase runs that went whole (the walk; Stepping.Run only)\n\n");
            md.Append("The JS on this laptop: a duel's whole step 0.38 ms, sarhu60's 4.35 ms. A phase stopped by a placeholder has no time. ").Append(dropped).Append(" first runs left out (the JIT's). ");
            md.Append("A phase Stepping still stubs (end) is timed with its stub's throw and the runner's catch (most of its 0.04 ms).\n\n");
            md.Append("| phase | runs | mean | max | by fight: mean (runs) |\n|---|---|---|---|---|\n");
            foreach (KeyValuePair<string, OrderedMap<string, List<double>>> phase in samples) // js-for-of
            {
                int runs = 0;
                double sum = 0, max = 0;
                var byFight = new StringBuilder();
                foreach (KeyValuePair<string, List<double>> fight in phase.Value) // js-for-of
                {
                    double fightSum = 0;
                    for (int k = 0; k < fight.Value.Count; k++)
                    {
                        fightSum += fight.Value[k];
                        if (fight.Value[k] > max) max = fight.Value[k];
                    }
                    runs += fight.Value.Count;
                    sum += fightSum;
                    byFight.Append(byFight.Length > 0 ? ", " : "").Append(fight.Key).Append(' ').Append(Ms(fightSum / fight.Value.Count)).Append(" (").Append(fight.Value.Count).Append(')');
                }
                md.Append("| ").Append(phase.Key).Append(" | ").Append(runs).Append(" | ").Append(Ms(sum / runs)).Append(" | ").Append(Ms(max)).Append(" | ").Append(byFight).Append(" |\n");
            }
        }

        private static string Kinds(OrcStepResult r) => r.Kinds == null ? "" : string.Join(",", r.Kinds);

        /// <summary>Stops by placeholder (its message, which names the source site): the runs it stopped, the phases, the C# sites, the fights.</summary>
        private sealed class Ranked
        {
            private readonly OrderedMap<string, int> _runs = new OrderedMap<string, int>();
            private readonly OrderedMap<string, List<string>> _phases = new OrderedMap<string, List<string>>();
            private readonly OrderedMap<string, List<string>> _sites = new OrderedMap<string, List<string>>();
            private readonly OrderedMap<string, List<string>> _fights = new OrderedMap<string, List<string>>();

            private static void Distinct(OrderedMap<string, List<string>> map, string key, string value)
            {
                if (!map.TryGetValue(key, out List<string> list)) map[key] = list = new List<string>();
                if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value);
            }

            public void Add(string reason, string phase, string site, string fight, int step)
            {
                _runs[reason] = (_runs.TryGetValue(reason, out int n) ? n : 0) + 1;
                Distinct(_phases, reason, phase);
                Distinct(_sites, reason, site);
                Distinct(_fights, reason, fight);
            }

            public void Write(StringBuilder md, string what)
            {
                md.Append("| # | ").Append(what).Append(" | placeholder or exception (its source site) | phases | C# sites (a placeholder's caller after <) | fights |\n|---|---|---|---|---|---|\n");
                var keys = new List<string>();
                foreach (KeyValuePair<string, int> entry in _runs) keys.Add(entry.Key); // js-for-of
                keys.Sort((a, b) =>
                {
                    int byCount = _runs[b].CompareTo(_runs[a]);
                    return byCount != 0 ? byCount : string.CompareOrdinal(a, b);
                });
                for (int k = 0; k < keys.Count; k++)
                {
                    string key = keys[k];
                    md.Append("| ").Append(k + 1).Append(" | ").Append(_runs[key]).Append(" | ").Append(Cell(key)).Append(" | ").Append(Cell(string.Join(", ", _phases[key])))
                        .Append(" | ").Append(Cell(string.Join("; ", _sites[key]))).Append(" | ").Append(Cell(string.Join(", ", _fights[key]))).Append(" |\n");
                }
            }
        }

        /// <summary>results.json: one object per step, for a later tool.</summary>
        public static string Json(List<OrcStepResult> results)
        {
            var json = new StringBuilder("{\"steps\":[\n");
            for (int i = 0; i < results.Count; i++)
            {
                OrcStepResult r = results[i];
                json.Append(i == 0 ? "" : ",\n").Append("{\"fight\":").Append(Q(r.Fight)).Append(",\"step\":").Append(r.Step).Append(",\"outcome\":").Append(Q(Short(r.Outcome)))
                    .Append(",\"phase\":").Append(Q(r.Phase)).Append(",\"reason\":").Append(Q(r.Reason)).Append(",\"site\":").Append(Q(r.Site))
                    .Append(",\"differences\":[");
                for (int d = 0; d < r.Differences.Count; d++) json.Append(d == 0 ? "" : ",").Append(Q(r.Differences[d].ToString()));
                json.Append("],\"standIns\":[");
                for (int s = 0; s < r.StandIns.Count; s++) json.Append(s == 0 ? "" : ",").Append(Q(r.StandIns[s]));
                json.Append("],\"equalPhases\":[");
                for (int s = 0; s < r.EqualPhases.Count; s++) json.Append(s == 0 ? "" : ",").Append(Q(r.EqualPhases[s]));
                json.Append("],\"driftPhase\":").Append(Q(r.DriftPhase)).Append(",\"driftDifferences\":[");
                for (int d = 0; d < r.DriftDifferences.Count; d++) json.Append(d == 0 ? "" : ",").Append(Q(r.DriftDifferences[d].ToString()));
                json.Append("],\"alone\":[");
                for (int p = 0; p < r.Alone.Count; p++)
                {
                    OrcPhaseResult a = r.Alone[p];
                    json.Append(p == 0 ? "" : ",").Append("{\"phase\":").Append(Q(a.Phase)).Append(",\"outcome\":").Append(Q(Short(a.Outcome))).Append(",\"reason\":").Append(Q(a.Reason))
                        .Append(",\"site\":").Append(Q(a.Site)).Append(",\"firstDifference\":").Append(Q(a.FirstDifference)).Append(",\"classes\":").Append(Q(a.Classes))
                        .Append(",\"ms\":").Append(Ms(a.Ms)).Append('}');
                }
                json.Append("],\"phaseMs\":{");
                bool firstPhase = true;
                foreach (KeyValuePair<string, double> entry in r.PhaseMs) // js-for-of
                {
                    json.Append(firstPhase ? "" : ",").Append(Q(entry.Key)).Append(':').Append(Ms(entry.Value));
                    firstPhase = false;
                }
                json.Append("},\"ms\":").Append(r.Ms.ToString("0", CultureInfo.InvariantCulture)).Append('}');
            }
            return json.Append("\n]}\n").ToString();
        }

        private static string Q(string text)
        {
            if (text == null) return "null";
            var q = new StringBuilder("\"");
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\\') q.Append('\\').Append(c);
                else if (c < ' ') q.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else q.Append(c);
            }
            return q.Append('"').ToString();
        }
    }
}
