// ORACLE-CS: the behaviour oracle's duel and reference fights (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH) fought by the C# core, job by job,
// against the JS's fight of each (unity/oracle/jobs-515af919-s32.json, written by unity/Tools~/oracle-jobs.mjs, whose every `out` is the
// committed baseline's own record of that job).
//
// A job is fought as tools/oracle.js runJob fights it (:117-166): the world by Sim.CreateWorld of the two roster men as tools/simcases.js
// duel and kitDuel make them (inputsOf: a clone of the roster's inputs, here read afresh from the jobs file's `roster`; kitted: `style` and
// `outfit` replaced), a fresh engine state and fresh memos (D7: the JS fights each job in a fresh process); `advance(world, 1, think)` a
// second at a time with thinkAll until boutWinner or the limit; the staff smash's set-up as :143-150. The record is tools/oracle.js:71-98
// readBout read off world.Events line for line, the WOUND_KINDS patterns taken from the jobs file's corpus (the baseline's `woundKinds`:
// each pattern's source), not written again here.
//
// The exact measure: per job, `out` equal to the JS's key for key and value for value (a number by its JS text, which is its bits), the
// step count, world.time, world.over and boutWinner equal, and sim.js worldHash equal on world 0, after each whole second and at the end.
// A job that throws is `stopped` (NotPortedException: the core's own word that it does not reach there yet) or `threw` (anything else),
// with its site in Sim/Core and the second it was in.
//
// The level-2 measure is not made here: <see cref="OracleRunner.Candidate"/> writes the fought jobs' `{ job, out }` in the oracle's schema,
// and tools/oracle.js --rebuild and tools/oraclecheck.js judge it (no second copy of the metrics).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Orc;
using ThinkFn = Hacs.Sim.Engine.Think;

namespace Hacs.Sim.Tests.Oracle
{
    /// <summary>One job of the jobs file: the oracle's job and the JS's fight of it.</summary>
    public sealed class OracleJob
    {
        public int Index;
        public string Id;
        /// <summary>`matrix`, `pair` or `staff`.</summary>
        public string Type;
        /// <summary>The job as the oracle has it (`{ type, weapon, armour, seed }` ...), written into the candidate as it is.</summary>
        public DataNode Job;
        public string Weapon, Armour, A, B;
        /// <summary>O2-4a: an x1 set piece's createWorld call (`args`, the record file) and its notes (its cell is <see cref="Cell"/>).</summary>
        public string X1Rec;
        public DataNode X1Args, X1Notes;
        public double Seed, Gap;
        public bool Parrying;
        /// <summary>The JS's record of the fight (the baseline's own).</summary>
        public DataNode Out;
        public double? Steps;
        public double Time;
        public bool Over;
        public string Winner;
        public string Hash0, End;
        public string[] Hashes;

        /// <summary>The metric group the job is one sample of: `matrix/weapon/armour`, `pair/a/b`, `staff/standing|parrying/gap`.</summary>
        public string Cell => Id.Substring(0, Id.LastIndexOf('/'));
    }

    /// <summary>The jobs file: the corpus (the baseline's), the roster men's inputs, the jobs.</summary>
    public sealed class OracleCorpus
    {
        public string Path;
        public DataNode Root;
        public string MatrixBody, MatrixFoe, StaffMonk, StaffKnight;
        public double MatrixSeconds, PairSeconds, StaffSeconds;
        /// <summary>WOUND_KINDS in its order: each kind and its pattern (tools/oracle.js:61-68), from the pattern's source in the corpus.</summary>
        public readonly List<KeyValuePair<string, Regex>> WoundKinds = new List<KeyValuePair<string, Regex>>();
        public readonly List<OracleJob> Jobs = new List<OracleJob>();

        /// <summary>unity/oracle/jobs-515af919-s32.json beside the Unity project's Assets (SimFiles.Root is Assets/Hacs/Sim).</summary>
        public static string DefaultPath => System.IO.Path.GetFullPath(System.IO.Path.Combine(SimFiles.Root, "..", "..", "..", "oracle", "jobs-515af919-s32.json"));

        public static OracleCorpus Load(string path = null)
        {
            path = path ?? DefaultPath;
            var corpus = new OracleCorpus { Path = path, Root = Data.Parse(File.ReadAllText(path), System.IO.Path.GetFileName(path)) };
            DataNode c = corpus.Root["corpus"];
            corpus.MatrixBody = c["matrix"]["body"].Text();
            corpus.MatrixFoe = c["matrix"]["foe"].Text();
            corpus.MatrixSeconds = c["matrix"]["seconds"].Number();
            corpus.PairSeconds = c["pairSeconds"].Number();
            corpus.StaffMonk = c["staffSmash"]["monk"].Text();
            corpus.StaffKnight = c["staffSmash"]["knight"].Text();
            corpus.StaffSeconds = c["staffSmash"]["seconds"].Number();
            // (a JS RegExp's source, no flags: ECMAScript keeps \b and the classes ASCII, as the JS's are without the `u` flag)
            foreach (KeyValuePair<string, DataNode> kind in c["woundKinds"].Members) // js-for-of
                corpus.WoundKinds.Add(new KeyValuePair<string, Regex>(kind.Key, new Regex(kind.Value.Text(), RegexOptions.ECMAScript)));
            IReadOnlyList<DataNode> jobs = corpus.Root["jobs"].Items;
            for (int i = 0; i < jobs.Count; i++)
            {
                DataNode n = jobs[i];
                DataNode j = n["job"];
                var job = new OracleJob
                {
                    Index = i, Id = n["id"].Text(), Type = j["type"].Text(), Job = j, Seed = j["seed"].Number(), Out = n["out"],
                    Steps = n["steps"].IsNull ? (double?)null : n["steps"].Number(), Time = n["time"].Number(), Over = n["over"].Bool(),
                    Winner = n["winner"].IsNull ? null : n["winner"].Text(), Hash0 = n["hash0"].Text(), End = n["end"].Text(),
                };
                if (job.Type == "matrix")
                {
                    job.Weapon = j["weapon"].Text();
                    job.Armour = j["armour"].Text();
                }
                else if (job.Type == "pair")
                {
                    job.A = j["a"].Text();
                    job.B = j["b"].Text();
                }
                else if (job.Type == "staff")
                {
                    job.Parrying = j["parrying"].Bool();
                    job.Gap = j["gap"].Number();
                }
                else throw new FormatException(path + ": job " + job.Id + " of type " + job.Type);
                job.Hashes = new string[n["hashes"].Count];
                for (int h = 0; h < job.Hashes.Length; h++) job.Hashes[h] = n["hashes"][h].Text();
                corpus.Jobs.Add(job);
            }
            return corpus;
        }

        /// <summary>tools/simcases.js:25 inputsOf(key): `structuredClone(WARRIOR.get(key))`, a fresh object each call (read afresh from the file).</summary>
        public BodyInputs InputsOf(string key)
        {
            DataNode roster = Root["roster"];
            if (!roster.Has(key)) throw new ArgumentException("no roster warrior '" + key + "'");
            return BodyInputs.Read(roster[key], new TableLinks());
        }

        /// <summary>tools/simcases.js:36 kitted(body, { style, outfit }): `inputs.style = style; inputs.outfit = { kind: outfit }`.</summary>
        public BodyInputs Kitted(string body, string style, string outfit) =>
            BodyInputs.JsWith(InputsOf(body), ("style", style), ("outfit", BodyOutfit.JsLiteral(("kind", outfit))));

        /// <summary>
        /// The sample the gate fights (OracleJobsTests): each matrix cell and each pair at seeds 1 and 2 (the row's man in each corner), each
        /// staff cell at seed 1; and <see cref="HelmetJob"/>.
        /// </summary>
        public List<OracleJob> Sample()
        {
            var sample = new List<OracleJob>();
            for (int i = 0; i < Jobs.Count; i++)
                if (Jobs[i].Seed == 1 || (Jobs[i].Seed == 2 && Jobs[i].Type != "staff") || Jobs[i].Id == HelmetJob) sample.Add(Jobs[i]);
            return sample;
        }

        /// <summary>
        /// The job a helmet is knocked off soonest in (step 55 of 180; physics.js:7817 knockHelmetOff), which no job at seeds 1 and 2 reaches:
        /// in the sample so the gate fights that moment (ORACLE-CS found the core stopped there: Props.KnockHelmetOff).
        /// </summary>
        public const string HelmetJob = "matrix/katana/footman/24";
    }

    /// <summary>A fight's record as the oracle keeps it: an object's keys in order, each a number, a string, null or an object of the same.</summary>
    public sealed class OracleOut
    {
        public readonly List<KeyValuePair<string, object>> Keys = new List<KeyValuePair<string, object>>();

        public OracleOut Put(string key, object value)
        {
            Keys.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        /// <summary>`JSON.stringify(out)`: a number as JS writes it (NaN and the infinities as null), null as null.</summary>
        public string Json()
        {
            var text = new StringBuilder("{");
            for (int i = 0; i < Keys.Count; i++)
            {
                if (i > 0) text.Append(',');
                text.Append(JsJson.Quoted(Keys[i].Key)).Append(':').Append(Leaf(Keys[i].Value));
            }
            return text.Append('}').ToString();
        }

        private static string Leaf(object value)
        {
            if (value == null) return "null";
            if (value is OracleOut nested) return nested.Json();
            if (value is string s) return JsJson.Quoted(s);
            if (value is double d) return JsJson.NumberText(d);
            throw new InvalidOperationException("OracleOut holds a " + value.GetType().Name);
        }

        /// <summary>`JSON.stringify` of a parsed JSON value (an object's keys in the file's order).</summary>
        public static string JsonOf(DataNode n)
        {
            if (n.IsNull) return "null";
            if (n.IsNumber) return JsJson.NumberText(n.Number());
            if (n.IsString) return JsJson.Quoted(n.Text());
            if (n.IsBool) return n.Bool() ? "true" : "false";
            var text = new StringBuilder();
            if (n.IsArray)
            {
                text.Append('[');
                for (int i = 0; i < n.Count; i++) text.Append(i > 0 ? "," : "").Append(JsonOf(n[i]));
                return text.Append(']').ToString();
            }
            text.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
            {
                text.Append(first ? "" : ",").Append(JsJson.Quoted(member.Key)).Append(':').Append(JsonOf(member.Value));
                first = false;
            }
            return text.Append('}').ToString();
        }

        /// <summary>What differs from the JS's record, key by key (`landed 3, the JS's 4`); none where the two are the same text.</summary>
        public List<string> Differences(DataNode theirs, string prefix = "")
        {
            var differs = new List<string>();
            var mine = new List<string>();
            for (int i = 0; i < Keys.Count; i++) mine.Add(Keys[i].Key);
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in theirs.Members) keys.Add(member.Key); // js-for-of
            if (string.Join(",", mine) != string.Join(",", keys)) differs.Add(prefix + "keys " + string.Join(",", mine) + ", the JS's " + string.Join(",", keys));
            for (int i = 0; i < Keys.Count; i++)
            {
                if (!theirs.Has(Keys[i].Key)) continue;
                DataNode want = theirs[Keys[i].Key];
                if (Keys[i].Value is OracleOut nested && want.IsObject) differs.AddRange(nested.Differences(want, prefix + Keys[i].Key + "."));
                else if (Leaf(Keys[i].Value) != JsonOf(want)) differs.Add(prefix + Keys[i].Key + " " + Leaf(Keys[i].Value) + ", the JS's " + JsonOf(want));
            }
            return differs;
        }
    }

    public enum OracleOutcome
    {
        /// <summary>`out`, the end's numbers and every hash equal.</summary>
        Exact,
        /// <summary>Fought to its end, and a hash, the end or `out` differs.</summary>
        Differs,
        /// <summary>NotPortedException: the core does not reach there yet.</summary>
        Stopped,
        /// <summary>Any other exception.</summary>
        Threw,
    }

    /// <summary>One job fought by the C#.</summary>
    public sealed class OracleResult
    {
        public OracleJob Job;
        public OracleOutcome Outcome;
        /// <summary>The C#'s record (null where the fight threw before its end).</summary>
        public OracleOut Out;
        public string Hash0, End;
        public readonly List<string> Hashes = new List<string>();
        public int? Steps;
        public double Time;
        public bool Over;
        public string Winner;
        /// <summary>
        /// The first hash that differs: 0 world 0's, k the k-th of `hashes` (a duel's k-th second; the staff smash's 1 settled, 2 thrown, 3
        /// watched), -1 none (only the end's numbers or `out` differ).
        /// </summary>
        public int First = -1;
        /// <summary>Whether `out` is the JS's (a fight whose hashes differ may still be read the same).</summary>
        public bool OutEqual;
        public readonly List<string> OutDiffers = new List<string>();
        /// <summary>What else differs at the end (steps, time, over, winner).</summary>
        public readonly List<string> EndDiffers = new List<string>();
        /// <summary>A thrown job: the exception's message, its site in Sim/Core (OrcRunner.SiteOf), and the whole seconds fought before it.</summary>
        public string Reason, Site;
        public int Seconds;
        /// <summary>Whether every hash taken before it threw was the JS's.</summary>
        public bool EqualUntilThrown;
        public double Ms;
    }

    public static class OracleRunner
    {
        /// <summary>A JS value's truthiness (`event.target &amp;&amp; ...`).</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return v.Number != 0;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>tools/oracle.js:71-98 readBout(world, me, foe, boutWinner): the record of one fight from `me`'s side, line for line.</summary>
        public static OracleOut ReadBout(OracleCorpus corpus, World world, int me, int foe)
        {
            string winner = Engine.Sim.BoutWinner(world);
            Fighter mine = world.Fighters[me];
            string result = !string.IsNullOrEmpty(winner) ? (winner == mine.Corner ? "win" : "loss") : "draw";
            var wounds = new double[corpus.WoundKinds.Count];
            double landed = 0;
            double landedOn = 0;
            double disarmedMe = 0, disarmedFoe = 0, deflectsBy = 0, halfSwordMe = 0, halfSwordFoe = 0, severed = 0, weaponBroke = 0;
            string ended = null;
            for (int e = 0; e < world.Events.Count; e++)
            {
                SimEvent ev = world.Events[e];
                if (ev.Kind == "landed" && Truthy(ev.Target) && ev.Punch != "execute")
                {
                    if (ev.Attacker == me && ev.Defender == foe)
                    {
                        landed += 1;
                        // `(event.effects ?? []).join('; ')` (a null or undefined element joins as the empty string, as string.Join's null does)
                        string text = ev.Effects == null ? "" : string.Join("; ", ev.Effects);
                        for (int k = 0; k < corpus.WoundKinds.Count; k++)
                            if (corpus.WoundKinds[k].Value.IsMatch(text)) wounds[k] += 1;
                    }
                    else if (ev.Attacker == foe && ev.Defender == me) landedOn += 1;
                }
                if (ev.Kind == "disarmed")
                {
                    if (ev.Fighter == me) disarmedMe += 1;
                    else disarmedFoe += 1;
                }
                if (ev.Kind == "deflect" && ev.Fighter == me) deflectsBy += 1;
                if (ev.Kind == "halfSword")
                {
                    if (ev.Fighter == me) halfSwordMe += 1;
                    else halfSwordFoe += 1;
                }
                if (ev.Kind == "severed" && ev.Fighter == foe) severed += 1;
                if (ev.Kind == "weaponBroke" && ev.Fighter == me) weaponBroke += 1;
                if (ended == null && (ev.Kind == "killed" || ev.Kind == "knockout" || ev.Kind == "bledOut")) ended = ev.Kind;
            }
            bool won = !string.IsNullOrEmpty(winner);
            var woundsOut = new OracleOut();
            for (int k = 0; k < corpus.WoundKinds.Count; k++) woundsOut.Put(corpus.WoundKinds[k].Key, wounds[k]);
            return new OracleOut()
                .Put("result", result)
                .Put("seconds", won ? (object)world.Time : null)
                .Put("end", won ? (ended ?? "other") : "none")
                .Put("landed", landed)
                .Put("landedOn", landedOn)
                .Put("wounds", woundsOut)
                .Put("disarmedMe", disarmedMe)
                .Put("disarmedFoe", disarmedFoe)
                .Put("deflectsBy", deflectsBy)
                .Put("halfSwordMe", halfSwordMe)
                .Put("halfSwordFoe", halfSwordFoe)
                .Put("severed", severed)
                .Put("weaponBroke", weaponBroke);
        }

        /// <summary>
        /// One job fought as tools/oracle.js runJob fights it (:117-166), into <paramref name="result"/>: world 0's hash, the hash after each
        /// whole second (the staff smash: settled, thrown, watched), the record. <paramref name="dense"/>: takes each step's [worldHash after
        /// the think, worldHash after the step] (the think wrapped: the hash as a think begins is the hash after the step before), as
        /// unity/Tools~/oracle-jobs.mjs --dense writes them. An exception leaves what was taken before it and goes on up.
        /// </summary>
        public static World Fight(Tables tables, AiData ai, OracleCorpus corpus, OracleJob job, OracleResult result, List<string[]> dense = null, LedgerTap tap = null)
        {
            World world = null;
            string open = null;
            // O2-2: with a tap (the ORACLE-2 ledger) each step is closed, and its moves, flags and (the dense pass) record taken, as ledger.mjs does.
            bool watching = dense != null || tap != null;
            bool stopped = false;
            Action close = () =>
            {
                if (open != null)
                {
                    if (dense != null) dense.Add(new[] { open, WorldHash.Of(world) });
                    tap?.Close(world);
                }
                open = null;
            };
            Func<ThinkFn, ThinkFn> watched = think => !watching ? think : (ThinkFn)((current, dt) =>
            {
                close();
                tap?.ThinkBegins(current);
                think(current, dt);
                tap?.ThinkEnds(current);
                open = dense != null ? WorldHash.Of(current) : "";
            });
            // ledger.mjs `stepped`: the advance counted; after it the step closed and the hash taken; the dense pass stops after its advance.
            Action<double, ThinkFn> advance = (seconds, think) =>
            {
                if (tap != null) tap.Call += 1;
                Engine.Sim.Advance(world, seconds, think);
                if (watching) close();
                result.Hashes.Add(WorldHash.Of(world));
                if (tap != null && tap.IsDense && tap.Call >= tap.DenseFrom) stopped = true;
            };
            Func<BodyInputs, BodyInputs, World> duel = (red, blue) => Engine.Sim.CreateWorld(tables, new List<WorldEntry>
            {
                new WorldEntry { Inputs = red, Corner = "red" },
                new WorldEntry { Inputs = blue, Corner = "blue" },
            }, new WorldOptions
            {
                Seed = Js.ToUint32(job.Seed),
                // (armycost.js kitLevel is content the core does not hold (C9m); a side of one man is its own general whatever it is:
                // sidegeneral.js:24, as OrcFights.Flagship has it)
                KitLevel = inputs => double.NaN,
            });
            Action<double> fightOut = seconds =>
            {
                ThinkFn think = watched((current, dt) => Hacs.Sim.AI.Think.ThinkAll(ai, current, dt));
                for (int second = 0; second < seconds && !stopped && string.IsNullOrEmpty(Engine.Sim.BoutWinner(world)); second += 1) advance(1, think);
            };
            bool meRed = job.Seed % 2 == 1;
            try
            {
                if (job.Type == "matrix")
                {
                    BodyInputs mine = corpus.Kitted(corpus.MatrixBody, job.Weapon, job.Armour);
                    BodyInputs theirs = corpus.Kitted(corpus.MatrixBody, corpus.MatrixFoe, job.Armour);
                    world = duel(meRed ? mine : theirs, meRed ? theirs : mine);
                    tap?.Begin(world);
                    result.Hash0 = WorldHash.Of(world);
                    fightOut(corpus.MatrixSeconds);
                    if (!stopped) result.Out = ReadBout(corpus, world, meRed ? 0 : 1, meRed ? 1 : 0);
                }
                else if (job.Type == "pair")
                {
                    world = meRed ? duel(corpus.InputsOf(job.A), corpus.InputsOf(job.B)) : duel(corpus.InputsOf(job.B), corpus.InputsOf(job.A));
                    tap?.Begin(world);
                    result.Hash0 = WorldHash.Of(world);
                    fightOut(corpus.PairSeconds);
                    if (!stopped) result.Out = ReadBout(corpus, world, meRed ? 0 : 1, meRed ? 1 : 0);
                }
                else if (job.Type == "x1")
                {
                    // O2-4a: a set piece of jobs-x1.mjs (OracleX1.Drive: its world, its drive); the record readBout from fighters[0]'s side.
                    var ctx = new X1Context
                    {
                        Begin = made =>
                        {
                            world = made;
                            tap?.Begin(world);
                            result.Hash0 = WorldHash.Of(world);
                        },
                        Advance = (seconds, think) =>
                        {
                            advance(seconds, watched(think ?? ((current, dt) => { })));
                            return !stopped;
                        },
                    };
                    if (OracleX1.Drive(tables, ai, job, ctx) && !stopped) result.Out = ReadBout(corpus, world, 0, 1);
                }
                else
                {
                    // tools/oracle.js:143-165 (test/staffflex.test.js): placed `gap` apart, settled 0.3 s, the smash thrown, 1.4 s watched.
                    world = duel(corpus.InputsOf(corpus.StaffMonk), corpus.InputsOf(corpus.StaffKnight));
                    tap?.Begin(world);
                    result.Hash0 = WorldHash.Of(world);
                    Fighter monk = world.Fighters[0];
                    Fighter knight = world.Fighters[1];
                    Engine.Sim.PlaceFighter(monk, -job.Gap / 2, 0);
                    Engine.Sim.PlaceFighter(knight, job.Gap / 2, 0);
                    ThinkFn think = watched((current, dt) =>
                    {
                        if (!job.Parrying) return;
                        var played = new OrderedSet<double>();
                        played.Add(monk.Id);
                        Hacs.Sim.AI.Think.ThinkAll(ai, current, dt, played);
                    });
                    advance(0.3, think);
                    if (stopped) goto fought;
                    monk.Cooldown = 9;
                    if (!job.Parrying) knight.Cooldown = 9;
                    bool thrown = IntentFns.ThrowPunch(world, monk, "staffSmash", "head");
                    result.Hashes.Add(WorldHash.Of(world));
                    int from = world.Events.Count;
                    advance(corpus.StaffSeconds, think);
                    if (stopped) goto fought;
                    double landed = 0;
                    double speed = 0;
                    double clash = 0;
                    double broke = 0;
                    for (int e = from; e < world.Events.Count; e++)
                    {
                        SimEvent ev = world.Events[e];
                        if (ev.Kind == "landed" && ev.Attacker == monk.Id && ev.Punch == "staffSmash")
                        {
                            landed = 1;
                            // `Math.max(speed, event.speed)`: NaN where the event has no speed
                            speed = Js.Max(speed, ev.Speed ?? double.NaN);
                        }
                        if (ev.Kind == "clash" && (ev.Fighter == monk.Id || ev.Other == monk.Id)) clash = Js.Max(clash, ev.Energy ?? 0);
                        if (ev.Kind == "weaponBroke" && ev.Fighter == monk.Id) broke = 1;
                    }
                    result.Out = new OracleOut().Put("thrown", thrown ? 1.0 : 0.0).Put("landed", landed).Put("speed", landed != 0 ? (object)speed : null).Put("clash", clash).Put("broke", broke);
                }
                fought:;
            }
            finally
            {
                if (world != null)
                {
                    result.Steps = world.Steps;
                    result.Time = world.Time;
                    result.Over = world.Over;
                }
            }
            result.Winner = Engine.Sim.BoutWinner(world);
            result.End = WorldHash.Of(world);
            return world;
        }

        /// <summary>One job fought and compared with the JS's fight of it.</summary>
        public static OracleResult Run(Tables tables, AiData ai, OracleCorpus corpus, OracleJob job)
        {
            var clock = Stopwatch.StartNew();
            var result = new OracleResult { Job = job };
            Exception thrown = null;
            try
            {
                Fight(tables, ai, corpus, job, result);
            }
            catch (Exception e)
            {
                thrown = e;
            }
            // The hashes, in the order taken: world 0's, then each second's.
            if (result.Hash0 != null && result.Hash0 != job.Hash0) result.First = 0;
            for (int i = 0; result.First < 0 && i < result.Hashes.Count; i++)
                if (i >= job.Hashes.Length || result.Hashes[i] != job.Hashes[i]) result.First = i + 1;
            if (thrown != null)
            {
                result.Outcome = thrown is NotPortedException ? OracleOutcome.Stopped : OracleOutcome.Threw;
                result.Reason = thrown is NotPortedException ? thrown.Message : thrown.GetType().Name + ": " + thrown.Message;
                result.Site = OrcRunner.SiteOf(thrown);
                result.Seconds = result.Hashes.Count;
                result.EqualUntilThrown = result.First < 0 && result.Hash0 != null;
                result.Ms = clock.Elapsed.TotalMilliseconds;
                return result;
            }
            if (result.First < 0 && result.Hashes.Count != job.Hashes.Length) result.First = result.Hashes.Count + 1;
            if (result.End != job.End) result.EndDiffers.Add("the end's worldHash " + result.End + ", the JS's " + job.End);
            if ((double?)result.Steps != job.Steps) result.EndDiffers.Add("steps " + Text(result.Steps) + ", the JS's " + Text(job.Steps));
            if (JsJson.NumberText(result.Time) != JsJson.NumberText(job.Time)) result.EndDiffers.Add("time " + JsJson.NumberText(result.Time) + ", the JS's " + JsJson.NumberText(job.Time));
            if (result.Over != job.Over) result.EndDiffers.Add("over " + result.Over + ", the JS's " + job.Over);
            if ((result.Winner ?? "") != (job.Winner ?? "")) result.EndDiffers.Add("winner " + (result.Winner ?? "none") + ", the JS's " + (job.Winner ?? "none"));
            result.OutDiffers.AddRange(result.Out.Differences(job.Out));
            result.OutEqual = result.OutDiffers.Count == 0 && result.Out.Json() == OracleOut.JsonOf(job.Out);
            result.Outcome = result.First < 0 && result.EndDiffers.Count == 0 && result.OutEqual ? OracleOutcome.Exact : OracleOutcome.Differs;
            result.Ms = clock.Elapsed.TotalMilliseconds;
            return result;
        }

        private static string Text(double? x) => x == null ? "none" : JsJson.NumberText(x.Value);

        private static string Text(int? x) => x == null ? "none" : x.Value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// The jobs on <paramref name="threads"/> threads, one world a thread at a time; the tables and the think's data are one run's, read
        /// only, and each world has its own engine state and memos. The results in the jobs' order.
        /// </summary>
        public static OracleResult[] RunAll(Tables tables, AiData ai, OracleCorpus corpus, IReadOnlyList<OracleJob> jobs, int threads, Action<OracleResult, int> each = null)
        {
            var results = new OracleResult[jobs.Count];
            int next = -1;
            int done = 0;
            var workers = new List<Thread>();
            for (int t = 0; t < Math.Max(1, Math.Min(threads, jobs.Count)); t++)
            {
                // (a deep think's stack: the test host's default is the main thread's 1 MB, as a thread pool's)
                var worker = new Thread(() =>
                {
                    while (true)
                    {
                        int at = Interlocked.Increment(ref next);
                        if (at >= jobs.Count) return;
                        results[at] = Run(tables, ai, corpus, jobs[at]);
                        int n = Interlocked.Increment(ref done);
                        if (each != null) lock (results) each(results[at], n);
                    }
                }, 16 * 1024 * 1024);
                worker.Start();
                workers.Add(worker);
            }
            for (int t = 0; t < workers.Count; t++) workers[t].Join();
            return results;
        }

        /// <summary>One line for a job that is not exact (and `exact` for one that is).</summary>
        public static string Line(OracleResult r)
        {
            if (r.Outcome == OracleOutcome.Exact) return r.Job.Id + " exact";
            if (r.Outcome == OracleOutcome.Stopped || r.Outcome == OracleOutcome.Threw)
                return r.Job.Id + " " + (r.Outcome == OracleOutcome.Stopped ? "stopped" : "threw") + " in " + Where(r.Job, r.Seconds + 1) + " (step " + Text(r.Steps) + "; "
                    + (r.Hash0 == null ? "world 0 not made" : r.EqualUntilThrown ? "every hash before it the JS's" : "the hashes differ from " + Where(r.Job, r.First)) + "): " + r.Reason + " @ " + r.Site;
            var said = new StringBuilder(r.Job.Id + " differs");
            if (r.First >= 0) said.Append(": the hashes from ").Append(Where(r.Job, r.First));
            else said.Append(": no hash");
            if (r.EndDiffers.Count > 0) said.Append("; ").Append(string.Join("; ", r.EndDiffers));
            said.Append(r.OutEqual ? "; `out` equal" : "; `out`: " + string.Join("; ", r.OutDiffers));
            return said.ToString();
        }

        /// <summary>A hash's place in words: world 0, a duel's second, the staff smash's stage.</summary>
        public static string Where(OracleJob job, int first)
        {
            if (first <= 0) return "world 0";
            if (job.Type != "staff") return "second " + first.ToString(CultureInfo.InvariantCulture);
            return first == 1 ? "the 0.3 s settled" : first == 2 ? "the throw" : "the 1.4 s watched";
        }

        // ---- the candidate (level 2) -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The candidate in the oracle's schema (docs/oracle.md): `{ schema, producer, corpus, fights: [{ job, out }] }` of the jobs fought to
        /// their end, for `node tools/oracle.js --rebuild` (which derives the metrics) and tools/oraclecheck.js. A job that threw has no record
        /// and is not in `fights`: the producer counts them (`fought`, `stopped`, `threw`, `notAttempted`) and names them (`left`).
        /// </summary>
        public static string Candidate(OracleCorpus corpus, IReadOnlyList<OracleResult> results, string commit, double wallSeconds)
        {
            int fought = 0, stopped = 0, threw = 0;
            var left = new List<string>();
            var fights = new StringBuilder();
            for (int i = 0; i < results.Count; i++)
            {
                OracleResult r = results[i];
                if (r.Outcome == OracleOutcome.Stopped) stopped += 1;
                if (r.Outcome == OracleOutcome.Threw) threw += 1;
                if (r.Out == null)
                {
                    left.Add(JsJson.Quoted(r.Job.Id));
                    continue;
                }
                fights.Append(fought > 0 ? ",\n" : "").Append("  {\"job\":").Append(OracleOut.JsonOf(r.Job.Job)).Append(",\"out\":").Append(r.Out.Json()).Append('}');
                fought += 1;
            }
            DataNode producer = corpus.Root["baselineProducer"];
            var text = new StringBuilder("{\n \"schema\": \"hacs-oracle/1\",\n \"producer\": {");
            text.Append("\"engine\":\"hacs-csharp\",\"commit\":").Append(commit == null ? "null" : JsJson.Quoted(commit))
                .Append(",\"runtime\":").Append(JsJson.Quoted(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription))
                .Append(",\"date\":").Append(JsJson.Quoted(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)))
                .Append(",\"seeds\":").Append(OracleOut.JsonOf(producer["seeds"])).Append(",\"seedBase\":").Append(OracleOut.JsonOf(producer["seedBase"]))
                .Append(",\"battleSeeds\":0,\"quick\":false")
                .Append(",\"jobs\":").Append(corpus.Jobs.Count.ToString(CultureInfo.InvariantCulture))
                .Append(",\"fought\":").Append(fought.ToString(CultureInfo.InvariantCulture))
                .Append(",\"stopped\":").Append(stopped.ToString(CultureInfo.InvariantCulture))
                .Append(",\"threw\":").Append(threw.ToString(CultureInfo.InvariantCulture))
                .Append(",\"notAttempted\":").Append((corpus.Jobs.Count - results.Count).ToString(CultureInfo.InvariantCulture))
                .Append(",\"battles\":\"not fought (scenarios.js, custombattle.js, muster.js: b2)\"")
                .Append(",\"left\":[").Append(string.Join(",", left)).Append(']')
                .Append(",\"wallSeconds\":").Append(Math.Round(wallSeconds).ToString(CultureInfo.InvariantCulture)).Append("},\n");
            text.Append(" \"corpus\": ").Append(OracleOut.JsonOf(corpus.Root["corpus"])).Append(",\n \"fights\": [\n").Append(fights).Append("\n ]\n}\n");
            return text.ToString();
        }

        // ---- the table ---------------------------------------------------------------------------------------------------------------------

        private static string Cell(string text)
        {
            string one = (text ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
            return one.Length > 400 ? one.Substring(0, 400) + "..." : one;
        }

        /// <summary>The run's first line: fought, exact, differing, stopped, threw, not attempted.</summary>
        public static string Summary(OracleCorpus corpus, IReadOnlyList<OracleResult> results)
        {
            var n = new int[4];
            int outEqual = 0;
            for (int i = 0; i < results.Count; i++)
            {
                n[(int)results[i].Outcome] += 1;
                if (results[i].Out != null && results[i].OutEqual) outEqual += 1;
            }
            return "oracle-cs: " + n[0] + " of " + corpus.Jobs.Count + " exact; attempted " + results.Count + ": fought to the end " + (n[0] + n[1]) + " (exact " + n[0] + ", differing " + n[1]
                + ", `out` equal " + outEqual + "), stopped " + n[2] + " (NotPortedException), threw " + n[3] + "; not attempted " + (corpus.Jobs.Count - results.Count)
                + " of the " + corpus.Jobs.Count + " duel and reference jobs; the 24 battle jobs are not fought";
        }

        /// <summary>
        /// The exact table: per job type and cell, the jobs exact, differing (and of those, `out` still equal), stopped and thrown; then the
        /// sites the stops are at, and every job that is not exact with its first differing second and what `out` differs in.
        /// </summary>
        public static string Table(OracleCorpus corpus, IReadOnlyList<OracleResult> results, string command, double wallSeconds, int threads)
        {
            var md = new StringBuilder("# ORACLE-CS: the oracle's duel and reference jobs fought by the C# core, job by job\n\n");
            md.Append(Summary(corpus, results)).Append("\n\n");
            md.Append("The JS's fights: `").Append(System.IO.Path.GetFileName(corpus.Path)).Append("` (unity/Tools~/oracle-jobs.mjs: every `out` the committed baseline's). A job is **exact** when `out` is the ")
                .Append("JS's key for key and number for number, the step count, world.time, world.over and boutWinner are equal, and sim.js worldHash is equal on world 0, after each ")
                .Append("whole second and at the end. **Stopped**: NotPortedException. **Threw**: any other exception. Made by `").Append(command).Append("` in ")
                .Append(wallSeconds.ToString("0", CultureInfo.InvariantCulture)).Append(" s on ").Append(threads.ToString(CultureInfo.InvariantCulture)).Append(" thread(s).\n\n");
            md.Append("| Cell | Jobs | Exact | Differing | of them `out` equal | Stopped | Threw |\n|---|---:|---:|---:|---:|---:|---:|\n");
            var cells = new List<string>();
            var byCell = new Dictionary<string, int[]>();
            var total = new int[6];
            var byType = new Dictionary<string, int[]>();
            var types = new List<string>();
            for (int i = 0; i < results.Count; i++)
            {
                OracleResult r = results[i];
                string cell = r.Job.Cell;
                if (!byCell.ContainsKey(cell))
                {
                    byCell[cell] = new int[6];
                    cells.Add(cell);
                }
                if (!byType.ContainsKey(r.Job.Type))
                {
                    byType[r.Job.Type] = new int[6];
                    types.Add(r.Job.Type);
                }
                foreach (int[] row in new[] { byCell[cell], byType[r.Job.Type], total })
                {
                    row[0] += 1;
                    row[1 + (int)r.Outcome] += 1;
                    if (r.Outcome == OracleOutcome.Differs && r.OutEqual) row[5] += 1;
                }
            }
            Action<string, int[]> line = (name, row) => md.Append("| ").Append(name).Append(" | ").Append(row[0]).Append(" | ").Append(row[1]).Append(" | ").Append(row[2]).Append(" | ")
                .Append(row[5]).Append(" | ").Append(row[3]).Append(" | ").Append(row[4]).Append(" |\n");
            for (int i = 0; i < cells.Count; i++) line(cells[i], byCell[cells[i]]);
            for (int i = 0; i < types.Count; i++) line("**" + types[i] + "**", byType[types[i]]);
            line("**all**", total);

            // The sites: where the stops and throws are, by how many jobs.
            var sites = new List<string>();
            var bySite = new Dictionary<string, List<OracleResult>>();
            for (int i = 0; i < results.Count; i++)
            {
                OracleResult r = results[i];
                if (r.Outcome != OracleOutcome.Stopped && r.Outcome != OracleOutcome.Threw) continue;
                string key = (r.Outcome == OracleOutcome.Stopped ? "stopped" : "threw") + " | " + Cell(r.Reason) + " | " + Cell(r.Site);
                if (!bySite.ContainsKey(key))
                {
                    bySite[key] = new List<OracleResult>();
                    sites.Add(key);
                }
                bySite[key].Add(r);
            }
            if (sites.Count > 0)
            {
                sites.Sort((a, b) => bySite[b].Count != bySite[a].Count ? bySite[b].Count.CompareTo(bySite[a].Count) : string.CompareOrdinal(a, b));
                md.Append("\n## Where the jobs stop\n\n| Jobs | Hashes the JS's until then | Outcome | Reason | Site (Sim/Core) | Cells | The earliest |\n|---:|---:|---|---|---|---|---|\n");
                for (int s = 0; s < sites.Count; s++)
                {
                    List<OracleResult> list = bySite[sites[s]];
                    var inCells = new List<string>();
                    OracleResult earliest = list[0];
                    int equal = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (!inCells.Contains(list[i].Job.Cell)) inCells.Add(list[i].Job.Cell);
                        if ((list[i].Steps ?? 0) < (earliest.Steps ?? 0)) earliest = list[i];
                        if (list[i].EqualUntilThrown) equal += 1;
                    }
                    md.Append("| ").Append(list.Count).Append(" | ").Append(equal).Append(" | ").Append(sites[s]).Append(" | ").Append(Cell(string.Join(", ", inCells))).Append(" | ")
                        .Append(earliest.Job.Id).Append(", step ").Append(Text(earliest.Steps)).Append(" |\n");
                }
            }
            md.Append("\n## Every job that is not exact\n\n");
            int listed = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Outcome == OracleOutcome.Exact) continue;
                md.Append("- ").Append(Cell(Line(results[i]))).Append('\n');
                listed += 1;
            }
            if (listed == 0) md.Append("None.\n");
            return md.ToString();
        }

        /// <summary>
        /// One job's outcome as a line of JSON: `{ id, outcome, first, outEqual, steps, end, reason, out }` (what the C# made of the job:
        /// nothing of the machine, the day or the build in it, so two runs of one core give the same line). A thrown job's site is not in
        /// it: it is read off the stack, whose frames differ between a Debug and a Release build (a placeholder's one-line method is
        /// inlined in one and not the other); the reason names the source's line, and the table and <see cref="Line"/> give the site.
        /// </summary>
        public static string JsonLine(OracleResult r)
        {
            return new StringBuilder("{\"id\":").Append(JsJson.Quoted(r.Job.Id)).Append(",\"outcome\":").Append(JsJson.Quoted(r.Outcome.ToString().ToLowerInvariant()))
                .Append(",\"first\":").Append(r.First.ToString(CultureInfo.InvariantCulture)).Append(",\"outEqual\":").Append(r.Out != null && r.OutEqual ? "true" : "false")
                .Append(",\"steps\":").Append(r.Steps == null ? "null" : r.Steps.Value.ToString(CultureInfo.InvariantCulture))
                .Append(",\"end\":").Append(r.End == null ? "null" : JsJson.Quoted(r.End))
                .Append(",\"reason\":").Append(r.Reason == null ? "null" : JsJson.Quoted(r.Reason))
                .Append(",\"out\":").Append(r.Out == null ? "null" : r.Out.Json()).Append('}').ToString();
        }

        /// <summary>
        /// The C#'s measure as a file (unity/oracle/csharp-515af919-s32.json, written by the CLI's --json): every job's <see cref="JsonLine"/>,
        /// one a line. OracleJobsTests holds the core to it: a job it calls exact stays exact, and one it does not is named as known.
        /// </summary>
        public static string Json(IReadOnlyList<OracleResult> results)
        {
            var text = new StringBuilder("{\n \"version\": 1,\n \"schema\": \"hacs-oracle-csharp/1\",\n \"source\": \"dotnet run -c Release --project unity/dotnet-sim/oracle -- --json <this file>\",\n \"jobs\": [\n");
            for (int i = 0; i < results.Count; i++) text.Append("  ").Append(JsonLine(results[i])).Append(i + 1 < results.Count ? ",\n" : "\n");
            return text.Append(" ]\n}\n").ToString();
        }

        // ---- dense: one job, every step ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// One job against `node unity/Tools~/oracle-jobs.mjs --dense ID --out FILE`: the first step (counted from the job's first step, the
        /// staff smash's 0.3 s included) and half (after the think, after the step) whose worldHash is not the JS's, or where it threw.
        /// </summary>
        public static string Dense(Tables tables, AiData ai, OracleCorpus corpus, OracleJob job, string against)
        {
            DataNode theirs = Data.Parse(File.ReadAllText(against), System.IO.Path.GetFileName(against));
            if (theirs["id"].Text() != job.Id) throw new ArgumentException(against + " holds " + theirs["id"].Text() + ", not " + job.Id);
            IReadOnlyList<DataNode> want = theirs["dense"].Items;
            var dense = new List<string[]>();
            var result = new OracleResult { Job = job };
            Exception thrown = null;
            try
            {
                Fight(tables, ai, corpus, job, result, dense);
            }
            catch (Exception e)
            {
                thrown = e;
            }
            var said = new StringBuilder("dense " + job.Id + ": ");
            if (result.Hash0 != null && result.Hash0 != theirs["hash0"].Text()) said.Append("world 0's worldHash " + result.Hash0 + ", the JS's " + theirs["hash0"].Text() + "; ");
            int first = -1;
            string half = null;
            for (int k = 0; first < 0 && k < dense.Count && k < want.Count; k++)
            {
                if (dense[k][0] != want[k][0].Text())
                {
                    first = k + 1;
                    half = "after the think (" + dense[k][0] + ", the JS's " + want[k][0].Text() + ")";
                }
                else if (dense[k][1] != want[k][1].Text())
                {
                    first = k + 1;
                    half = "after the step (" + dense[k][1] + ", the JS's " + want[k][1].Text() + ")";
                }
            }
            if (first > 0) said.Append("the first differing step " + first + " of the JS's " + want.Count + ", " + half);
            else said.Append("every hash of " + Math.Min(dense.Count, want.Count) + " step(s) the JS's" + (thrown == null && dense.Count != want.Count ? "; " + dense.Count + " steps, the JS's " + want.Count : ""));
            if (thrown != null)
                said.Append("; " + (thrown is NotPortedException ? "stopped" : "threw") + " in step " + (dense.Count + 1) + " of the JS's " + want.Count + ": "
                    + (thrown is NotPortedException ? thrown.Message : thrown.GetType().Name + ": " + thrown.Message) + " @ " + OrcRunner.SiteOf(thrown));
            return said.ToString();
        }
    }
}
