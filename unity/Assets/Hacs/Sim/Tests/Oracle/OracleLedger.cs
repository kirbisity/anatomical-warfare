// ORACLE-2 (slice O2-2): the C# writes the per-job ledger, line for line the schema unity/Tools~/oracle2/ledger.mjs writes (its header is the
// contract; judge.mjs reads either producer's file the same). The jobs are ORACLE-CS's (OracleRunner.Fight fights them, with a LedgerTap
// watching each step as ledger.mjs's `watched`/`close`/`follow` do), the JSON is ledger.mjs `canonical`: every object's keys sorted (a key that
// is an array index first, ascending, as a JS object lists them), numbers as JSON.stringify writes them, a non-finite number as
// { "$nonfinite": "NaN" | "Infinity" | "-Infinity" }, a key holding undefined left out, a typed array as an array.
//
// What is sampled, after every step (the step is closed by the next think's start, or after the advance): each man's `state` (moves), and
// his flags (flags): `punch` by object identity (its `to` the blow's type, true if it has none; null when it ends), `jump`, `stagger`,
// `crawling`, `clinch`, `pin` (true or false) and `rise` (the stage, true if it has none, or null), a flag set before the first step written at
// step 0. The events are world.events at the end, every one whole, read from the world's snapshot (SnapshotCodec.Save: the rows the JS's own
// snapshotWorld writes, so a key's presence, undefined or null, is the one the codec has proved equal to the JS's) and written as
// JSON.stringify writes the object.
//
// The dense second pass (ledger.mjs --dense): the fight to the end of one second's `advance`, each step of it recorded.
//
// --perturb: ledger.mjs `perturb` (tools/oracle.js :103-115) as the C# can: one number of a table scaled before the fights. physics/config.js
// by Tables.Perturbed; weapons.js by the same number scaled in the text of the content pack's tables/weapons.json before the tables are read
// (K-PACK: every table of weapons.js is in that file now).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests.Oracle
{
    /// <summary>What ledger.mjs's `watched`, `close` and `follow` keep of one fight: the moves, the flags, and (the dense pass) each step.</summary>
    public sealed class LedgerTap
    {
        /// <summary>One step of the dense pass: { i, t, men, hashThink, hash, events }, the events as a range of world.Events.</summary>
        public sealed class DenseStep
        {
            public int I;
            public double T;
            public string[] Men;
            public string HashThink, Hash;
            public int EventsFrom, EventsTo;
        }

        public readonly List<string> Moves = new List<string>();
        public readonly List<string> Flags = new List<string>();
        public readonly List<DenseStep> Dense = new List<DenseStep>();
        /// <summary>The steps fought (ledger.mjs `steps`).</summary>
        public int Steps;
        /// <summary>The index of the advance under way (ledger.mjs `call`).</summary>
        public int Call = -1;
        /// <summary>The dense pass: the index of the advance whose steps are recorded (the fight stops after it); -1 for the ledger.</summary>
        public readonly int DenseFrom;

        private string[] _states;
        private Punch[] _blows;
        private object[][] _doing;
        private DenseStep _record;
        private int _eventsFrom;

        // (O2-4a: `burning` and `mired`, the x1 set's burn and works readings; never set in the 1,056)
        private static readonly string[] FlagNames = { "jump", "stagger", "crawling", "clinch", "pin", "rise", "burning", "mired" };
        private static readonly object False = false;

        public LedgerTap(int denseFrom = -1) { DenseFrom = denseFrom; }

        public bool IsDense => DenseFrom >= 0;

        /// <summary>ledger.mjs `begin`: the men's states and flags as the world is made (a flag set already is written at step 0).</summary>
        public void Begin(World world)
        {
            int n = world.Fighters.Count;
            _states = new string[n];
            _blows = new Punch[n];
            _doing = new object[n][];
            for (int i = 0; i < n; i++)
            {
                _states[i] = world.Fighters[i].State;
                _doing[i] = new object[FlagNames.Length];
                for (int f = 0; f < FlagNames.Length; f++) _doing[i][f] = FlagNames[f] == "rise" ? null : False;
            }
            for (int i = 0; i < n; i++) Follow(world, world.Fighters[i], i);
        }

        /// <summary>The start of a step (the wrapped think's start), after the previous step was closed.</summary>
        public void ThinkBegins(World current)
        {
            _record = null;
            if (IsDense && Call == DenseFrom)
            {
                _record = new DenseStep { I = Steps, T = current.Time, Men = new string[current.Fighters.Count] };
                for (int i = 0; i < current.Fighters.Count; i++) _record.Men[i] = ManAt(current.Fighters[i]);
                _eventsFrom = current.Events.Count;
            }
        }

        /// <summary>After the think: the dense record's hashThink, and the step is counted and open.</summary>
        public void ThinkEnds(World current)
        {
            if (_record != null) _record.HashThink = WorldHash.Of(current);
            Steps += 1;
        }

        /// <summary>ledger.mjs `close` of the step under way: the moves sampled, the flags followed, the dense record finished.</summary>
        public void Close(World world)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.State != _states[i])
                {
                    Moves.Add("{\"fighter\":" + Num(fighter.Id) + ",\"from\":" + Str(_states[i]) + ",\"step\":" + Num(Steps) + ",\"t\":" + Num(world.Time) + ",\"to\":" + Str(fighter.State) + "}");
                    _states[i] = fighter.State;
                }
                Follow(world, fighter, i);
            }
            if (_record != null)
            {
                _record.Hash = WorldHash.Of(world);
                _record.EventsFrom = _eventsFrom;
                _record.EventsTo = world.Events.Count;
                Dense.Add(_record);
            }
            _record = null;
        }

        /// <summary>A man's flags against what they were after the last step: each change written (ledger.mjs `follow`).</summary>
        private void Follow(World world, Fighter fighter, int index)
        {
            Punch punch = fighter.Punch;
            if (!ReferenceEquals(punch, _blows[index]))
            {
                if (punch != null || _blows[index] != null)
                    Flags.Add("{\"fighter\":" + Num(fighter.Id) + ",\"flag\":\"punch\",\"step\":" + Num(Steps) + ",\"t\":" + Num(world.Time) + ",\"to\":" + (punch != null ? PunchTo(punch) : "null") + "}");
                _blows[index] = punch;
            }
            for (int f = 0; f < FlagNames.Length; f++)
            {
                object value = FlagValue(fighter, FlagNames[f]);
                if (!Equals(value, _doing[index][f]))
                {
                    Flags.Add("{\"fighter\":" + Num(fighter.Id) + ",\"flag\":\"" + FlagNames[f] + "\",\"step\":" + Num(Steps) + ",\"t\":" + Num(world.Time) + ",\"to\":" + Value(value) + "}");
                    _doing[index][f] = value;
                }
            }
        }

        /// <summary>`punch.type ?? true`, as JSON.</summary>
        private static string PunchTo(Punch punch) => punch.TypeValue == null ? "true" : Str(punch.TypeValue);

        /// <summary>ledger.mjs flagValue: `rise` its stage (`stage ?? true`) or null; `mired` `fighter.mired?.sunk > 0`; the rest `Boolean(fighter[flag])`.</summary>
        private static object FlagValue(Fighter fighter, string flag)
        {
            switch (flag)
            {
                case "rise": return fighter.Rise == null ? null : (object)(fighter.Rise.Stage ?? (object)true);
                case "jump": return fighter.Jump != null;
                case "stagger": return fighter.Stagger != 0 && !double.IsNaN(fighter.Stagger);
                case "crawling": return fighter.Crawling == true;
                case "clinch": return fighter.Clinch != null;
                case "pin": return fighter.Pin != null;
                case "burning": return fighter.Burning != null;
                case "mired": return fighter.Mired != null && fighter.Mired.Sunk > 0;
                default: throw new ArgumentException(flag);
            }
        }

        /// <summary>ledger.mjs manAt: what a man was doing as a step began, as one JSON object (keys sorted).</summary>
        private static string ManAt(Fighter fighter)
        {
            return "{\"clinch\":" + Bool(fighter.Clinch != null) + ",\"crawling\":" + Bool(fighter.Crawling == true) + ",\"jump\":" + Bool(fighter.Jump != null)
                + ",\"pin\":" + Bool(fighter.Pin != null) + ",\"punch\":" + (fighter.Punch != null ? PunchTo(fighter.Punch) : "null")
                + ",\"rise\":" + (fighter.Rise != null ? (fighter.Rise.Stage == null ? "true" : Str(fighter.Rise.Stage)) : "null")
                + ",\"stagger\":" + Bool(fighter.Stagger != 0 && !double.IsNaN(fighter.Stagger)) + ",\"state\":" + Str(fighter.State) + "}";
        }

        private static string Value(object value) => value == null ? "null" : value is bool b ? Bool(b) : Str((string)value);

        private static string Bool(bool b) => b ? "true" : "false";

        private static string Str(string s) => s == null ? "null" : JsJson.Quoted(s);

        /// <summary>A number as canonical writes it: JSON.stringify's text, a non-finite as { "$nonfinite" }.</summary>
        public static string Num(double x) => LedgerJson.Number(x);
    }

    /// <summary>ledger.mjs `canonical`, written out by hand.</summary>
    public static class LedgerJson
    {
        public static string Number(double x)
        {
            if (double.IsNaN(x)) return "{\"$nonfinite\":\"NaN\"}";
            if (double.IsPositiveInfinity(x)) return "{\"$nonfinite\":\"Infinity\"}";
            if (double.IsNegativeInfinity(x)) return "{\"$nonfinite\":\"-Infinity\"}";
            return Js.NumberToString(x == 0 ? 0 : x);
        }

        /// <summary>Whether a key is a JS array index (a canonical unsigned integer under 2^32 - 1): an object lists those first, ascending.</summary>
        private static bool IsIndex(string key, out uint index)
        {
            index = 0;
            if (key.Length == 0 || key.Length > 10 || (key.Length > 1 && key[0] == '0')) return false;
            for (int i = 0; i < key.Length; i++) if (key[i] < '0' || key[i] > '9') return false;
            ulong value = ulong.Parse(key, CultureInfo.InvariantCulture);
            if (value >= 4294967295UL) return false;
            index = (uint)value;
            return true;
        }

        /// <summary>The order JSON.stringify(sorted copy) lists the keys in: the array indices ascending, then the rest in UTF-16 code unit order.</summary>
        public static List<int> Order(IList<string> keys)
        {
            var order = new List<int>();
            for (int i = 0; i < keys.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                bool ia = IsIndex(keys[a], out uint na);
                bool ib = IsIndex(keys[b], out uint nb);
                if (ia && ib) return na.CompareTo(nb);
                if (ia) return -1;
                if (ib) return 1;
                return string.CompareOrdinal(keys[a], keys[b]);
            });
            return order;
        }

        /// <summary>A parsed data value (the job) as canonical writes it.</summary>
        public static void Node(StringBuilder sb, DataNode n)
        {
            if (n.IsNull) sb.Append("null");
            else if (n.IsNumber) sb.Append(Number(n.Number()));
            else if (n.IsString) sb.Append(JsJson.Quoted(n.Text()));
            else if (n.IsBool) sb.Append(n.Bool() ? "true" : "false");
            else if (n.IsArray)
            {
                sb.Append('[');
                for (int i = 0; i < n.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Node(sb, n[i]);
                }
                sb.Append(']');
            }
            else
            {
                var keys = new List<string>();
                var values = new List<DataNode>();
                foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
                {
                    keys.Add(member.Key);
                    values.Add(member.Value);
                }
                sb.Append('{');
                bool first = true;
                foreach (int i in Order(keys))
                {
                    sb.Append(first ? "" : ",").Append(JsJson.Quoted(keys[i])).Append(':');
                    Node(sb, values[i]);
                    first = false;
                }
                sb.Append('}');
            }
        }

        /// <summary>The oracle's record of a fight (`out`), keys sorted.</summary>
        public static void Out(StringBuilder sb, OracleOut o)
        {
            if (o == null)
            {
                sb.Append("null");
                return;
            }
            var keys = new List<string>();
            for (int i = 0; i < o.Keys.Count; i++) keys.Add(o.Keys[i].Key);
            sb.Append('{');
            bool first = true;
            foreach (int i in Order(keys))
            {
                object value = o.Keys[i].Value;
                sb.Append(first ? "" : ",").Append(JsJson.Quoted(keys[i])).Append(':');
                if (value == null) sb.Append("null");
                else if (value is OracleOut nested) Out(sb, nested);
                else if (value is string s) sb.Append(JsJson.Quoted(s));
                else sb.Append(Number((double)value));
                first = false;
            }
            sb.Append('}');
        }

        /// <summary>
        /// One snapshot value as canonical writes the JS value it stands for. An object's undefined and function members are left out (as
        /// JSON.stringify leaves them), an array's become null; a typed array is an array; a Set or a Map has no own keys: {}.
        /// </summary>
        public static void Snapshot(StringBuilder sb, SnapshotDoc doc, SnapshotValue v, int depth = 0)
        {
            switch (v.Kind)
            {
                case SnapshotValueKind.Null:
                case SnapshotValueKind.Undefined:
                case SnapshotValueKind.Function: sb.Append("null"); return;
                case SnapshotValueKind.Bool: sb.Append(v.Row != 0 ? "true" : "false"); return;
                case SnapshotValueKind.String: sb.Append(JsJson.Quoted(v.Text)); return;
                case SnapshotValueKind.Number: sb.Append(Number(v.Number)); return;
                case SnapshotValueKind.Ref: break;
                default: throw new ArgumentOutOfRangeException(nameof(v));
            }
            if (depth > 200) throw new InvalidOperationException("ledger: an event is nested deeper than 200 (a cycle?)");
            SnapshotRow row = doc.Rows[v.Row];
            switch (row.Kind)
            {
                case SnapshotRowKind.Object:
                {
                    var keys = new List<string>();
                    var at = new List<int>();
                    for (int i = 0; i < row.Keys.Count; i++)
                    {
                        SnapshotValueKind kind = row.Values[i].Kind;
                        if (kind == SnapshotValueKind.Undefined || kind == SnapshotValueKind.Function) continue;
                        keys.Add(row.Keys[i]);
                        at.Add(i);
                    }
                    sb.Append('{');
                    bool first = true;
                    foreach (int i in Order(keys))
                    {
                        sb.Append(first ? "" : ",").Append(JsJson.Quoted(keys[i])).Append(':');
                        Snapshot(sb, doc, row.Values[at[i]], depth + 1);
                        first = false;
                    }
                    sb.Append('}');
                    return;
                }
                case SnapshotRowKind.Array:
                case SnapshotRowKind.Typed:
                    sb.Append('[');
                    for (int i = 0; i < row.Values.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Snapshot(sb, doc, row.Values[i], depth + 1);
                    }
                    sb.Append(']');
                    return;
                default: sb.Append("{}"); return;
            }
        }
    }

    /// <summary>The ledger: every job's line, the dense pass, the digest check, the perturbation.</summary>
    public static class OracleLedger
    {
        public const string Schema = "hacs-oracle2-ledger/1";
        public const string DenseSchema = "hacs-oracle2-dense/1";

        /// <summary>unity/oracle2/ledger-515af919-s32.digest.json beside the Unity project's Assets.</summary>
        public static string DefaultDigest => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "oracle2", "ledger-515af919-s32.digest.json"));

        // ---- the perturbation --------------------------------------------------------------------------------------------------------

        private static readonly Regex SpecPattern = new Regex(@"^([\w/.-]+\.js):([\w.$]+)\*([-\d.e]+)$");

        /// <summary>tools/oracle.js perturb: the Tables with one number of one table scaled, as `module.js:TABLE.key.key*factor` says.</summary>
        public static Tables Perturbed(Tables tables, string spec)
        {
            if (spec == null) return tables;
            Match match = SpecPattern.Match(spec);
            if (!match.Success) throw new ArgumentException("--perturb " + spec + ": expected module.js:TABLE.key.key*factor");
            string module = match.Groups[1].Value;
            if (module == "physics/config.js") return tables.Perturbed(spec);
            if (module != "weapons.js") throw new ArgumentException("--perturb " + spec + ": " + module + " is not reachable from the C# yet");
            string[] path = match.Groups[2].Value.Split('.');
            double factor = Js.ToNumber(match.Groups[3].Value);
            // (weapons.js's tables are the content pack's tables/weapons.json since K-PACK: the pack's tables with that one file scaled)
            DataFolder pack = DataFolder.Content();
            var texts = new OrderedMap<string, string>();
            foreach (string name in pack.List("tables")) texts["tables/" + name] = pack.Read("tables/" + name); // js-for-of
            texts[WeaponsTables.File] = ScaleNumber(texts[WeaponsTables.File], "tables", path, factor, spec);
            return Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name), DataFolder.OfTexts(texts));
        }

        /// <summary>The number at <c>tables.TABLE.key...</c> of a JSON text scaled by <paramref name="factor"/> (the text of every other byte kept).</summary>
        private static string ScaleNumber(string text, string root, string[] path, double factor, string spec)
        {
            var want = new List<string> { root };
            want.AddRange(path);
            var stack = new List<string>(); // the key of each open container (null for an array)
            string pendingKey = null;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c == '"')
                {
                    int end = i + 1;
                    while (text[end] != '"') end += text[end] == '\\' ? 2 : 1;
                    string s = text.Substring(i + 1, end - i - 1);
                    int after = end + 1;
                    while (after < text.Length && char.IsWhiteSpace(text[after])) after += 1;
                    if (after < text.Length && text[after] == ':') pendingKey = s;
                    i = end + 1;
                }
                else if (c == '{' || c == '[')
                {
                    stack.Add(c == '{' ? pendingKey : null);
                    pendingKey = null;
                    i += 1;
                }
                else if (c == '}' || c == ']')
                {
                    stack.RemoveAt(stack.Count - 1);
                    pendingKey = null;
                    i += 1;
                }
                else if (c == '-' || (c >= '0' && c <= '9'))
                {
                    int end = i;
                    while (end < text.Length && "+-0123456789.eE".IndexOf(text[end]) >= 0) end += 1;
                    if (pendingKey != null && stack.Count == want.Count)
                    {
                        bool match = pendingKey == want[want.Count - 1];
                        for (int k = 1; match && k < want.Count; k++) match = stack[k] == want[k - 1];
                        if (match)
                        {
                            double old = Js.ParseNumber(text.Substring(i, end - i));
                            return text.Substring(0, i) + Js.NumberToString(old * factor) + text.Substring(end);
                        }
                    }
                    pendingKey = null;
                    i = end;
                }
                else
                {
                    if (c == ',') pendingKey = null;
                    i += 1;
                }
            }
            throw new ArgumentException("--perturb " + spec + ": not a number of the pack's tables/weapons.json (" + string.Join(".", want) + ")");
        }

        // ---- one job -----------------------------------------------------------------------------------------------------------------

        [ThreadStatic] private static SnapshotCodec _codec;

        /// <summary>
        /// One job's ledger line (ledger.mjs fightJob): `denseFrom` -1, or the dense record of the advance of that index (the fight stops
        /// after it). An exception (a job the core does not reach) goes on up.
        /// </summary>
        public static string Line(Tables tables, AiData ai, OracleCorpus corpus, OracleJob job, int denseFrom = -1)
        {
            var result = new OracleResult { Job = job };
            var tap = new LedgerTap(denseFrom);
            World world = OracleRunner.Fight(tables, ai, corpus, job, result, null, tap);
            // The events, whole, as the codec writes them, and only they: ledger.mjs writes `world.events`, not the world's snapshot (a world
            // with a man cut through the trunk has no snapshot, simsnapshot.js:60). One codec a thread: its reflection is cached per codec.
            if (_codec == null) _codec = new SnapshotCodec(tables);
            SnapshotDoc doc = _codec.SaveEvents(world);
            SnapshotRow events = doc.Rows[doc.Root];
            if (events.Values.Count != world.Events.Count) throw new InvalidOperationException("ledger: the snapshot holds " + events.Values.Count + " events, the world " + world.Events.Count);
            var sb = new StringBuilder(1 << 16);
            if (denseFrom >= 0)
            {
                // { events, from, id, job, reached, steps: [{ events, hash, hashThink, i, men, t }] }  (keys sorted)
                sb.Append("{\"from\":").Append(LedgerJson.Number(denseFrom)).Append(",\"id\":").Append(JsJson.Quoted(job.Id)).Append(",\"job\":");
                LedgerJson.Node(sb, job.Job);
                sb.Append(",\"reached\":").Append(tap.Dense.Count > 0 ? "true" : "false").Append(",\"steps\":[");
                for (int s = 0; s < tap.Dense.Count; s++)
                {
                    LedgerTap.DenseStep step = tap.Dense[s];
                    if (s > 0) sb.Append(',');
                    sb.Append("{\"events\":[");
                    for (int e = step.EventsFrom; e < step.EventsTo; e++)
                    {
                        if (e > step.EventsFrom) sb.Append(',');
                        LedgerJson.Snapshot(sb, doc, events.Values[e]);
                    }
                    sb.Append("],\"hash\":").Append(JsJson.Quoted(step.Hash)).Append(",\"hashThink\":").Append(JsJson.Quoted(step.HashThink))
                        .Append(",\"i\":").Append(LedgerJson.Number(step.I)).Append(",\"men\":[").Append(string.Join(",", step.Men)).Append("],\"t\":").Append(LedgerJson.Number(step.T)).Append('}');
                }
                return sb.Append("]}").ToString();
            }
            string winner = Engine.Sim.BoutWinner(world);
            sb.Append("{\"end\":{\"men\":[");
            for (int f = 0; f < world.Fighters.Count; f++)
            {
                Fighter fighter = world.Fighters[f];
                // (no man has the keys `health` and `blood`: his life is `fighter.life`, so JSON.stringify leaves them out; findings/a11a.md)
                if (f > 0) sb.Append(',');
                sb.Append("{\"corner\":").Append(JsJson.Quoted(fighter.Corner)).Append(",\"id\":").Append(LedgerJson.Number(fighter.Id))
                    .Append(",\"stamina\":").Append(LedgerJson.Number(fighter.Stamina)).Append(",\"state\":").Append(JsJson.Quoted(fighter.State)).Append('}');
            }
            sb.Append("],\"over\":").Append(world.Over ? "true" : "false").Append(",\"steps\":").Append(world.Steps == null ? "null" : LedgerJson.Number(world.Steps.Value))
                .Append(",\"stepsFought\":").Append(LedgerJson.Number(tap.Steps)).Append(",\"time\":").Append(LedgerJson.Number(world.Time))
                .Append(",\"winner\":").Append(string.IsNullOrEmpty(winner) ? "null" : JsJson.Quoted(winner)).Append("},\"events\":[");
            for (int e = 0; e < events.Values.Count; e++)
            {
                if (e > 0) sb.Append(',');
                LedgerJson.Snapshot(sb, doc, events.Values[e]);
            }
            sb.Append("],\"flags\":[").Append(string.Join(",", tap.Flags)).Append("],\"hash0\":").Append(JsJson.Quoted(result.Hash0)).Append(",\"hashEnd\":").Append(JsJson.Quoted(result.End))
                .Append(",\"hashes\":[");
            for (int h = 0; h < result.Hashes.Count; h++) sb.Append(h > 0 ? "," : "").Append(JsJson.Quoted(result.Hashes[h]));
            sb.Append("],\"id\":").Append(JsJson.Quoted(job.Id)).Append(",\"job\":");
            LedgerJson.Node(sb, job.Job);
            sb.Append(",\"moves\":[").Append(string.Join(",", tap.Moves)).Append("],\"out\":");
            LedgerJson.Out(sb, result.Out);
            return sb.Append('}').ToString();
        }

        // ---- many jobs ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The jobs' lines, in the jobs' order, on <paramref name="threads"/> threads (a deep think's stack: 16 MB). <paramref name="denseFrom"/>:
        /// the dense advance of a job (null: the ledger). The first exception stops the run and goes up; or, given <paramref name="stops"/> (O2-4a:
        /// the x1 set, whose set pieces reach code the core may not have), a job that throws is written there (`id: C#: stops at site (the
        /// exception)`) and its line left null, and the run goes on.
        /// </summary>
        public static string[] Lines(Tables tables, AiData ai, OracleCorpus corpus, IReadOnlyList<OracleJob> jobs, int threads, Func<OracleJob, int> denseFrom, Action<int> progress, List<string> stops = null)
        {
            var lines = new string[jobs.Count];
            int next = -1;
            int done = 0;
            Exception failed = null;
            var workers = new List<Thread>();
            for (int t = 0; t < Math.Max(1, Math.Min(threads, jobs.Count)); t++)
            {
                var worker = new Thread(() =>
                {
                    while (failed == null)
                    {
                        int at = Interlocked.Increment(ref next);
                        if (at >= jobs.Count) return;
                        try
                        {
                            lines[at] = Line(tables, ai, corpus, jobs[at], denseFrom == null ? -1 : denseFrom(jobs[at]));
                        }
                        catch (Exception e) when (stops != null)
                        {
                            lock (stops) stops.Add(jobs[at].Id + ": C#: stops at " + Hacs.Sim.Tests.Orc.OrcRunner.SiteOf(e) + " (" + e.GetType().Name + ": " + e.Message + ")");
                        }
                        catch (Exception e)
                        {
                            failed = new InvalidOperationException(jobs[at].Id + ": " + e.GetType().Name + ": " + e.Message + " @ " + Hacs.Sim.Tests.Orc.OrcRunner.SiteOf(e), e);
                            return;
                        }
                        int n = Interlocked.Increment(ref done);
                        if (progress != null) progress(n);
                    }
                }, 16 * 1024 * 1024);
                worker.Start();
                workers.Add(worker);
            }
            for (int t = 0; t < workers.Count; t++) workers[t].Join();
            if (failed != null) throw failed;
            return lines;
        }

        /// <summary>The ledger file's text: its head line (the schema, ledger.mjs readLedger's), then each job's line.</summary>
        public static string File(string[] lines, string perturb, int jobs, bool dense)
        {
            var sb = new StringBuilder();
            sb.Append("{\"jobs\":").Append(jobs).Append(",\"perturb\":").Append(perturb == null ? "null" : JsJson.Quoted(perturb))
                .Append(",\"root\":\".\",\"schema\":").Append(JsJson.Quoted(dense ? DenseSchema : Schema))
                .Append(",\"source\":\"unity/dotnet-sim/oracle (OracleLedger.cs)\"}\n");
            for (int i = 0; i < lines.Length; i++) if (lines[i] != null) sb.Append(lines[i]).Append('\n');
            return sb.ToString();
        }

        /// <summary>sha256 of a line's UTF-8 text, in lower-case hex (ledger.mjs sha256).</summary>
        public static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(new UTF8Encoding(false).GetBytes(text));
                var hex = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        /// <summary>
        /// The ledger's digest against the committed one (ledger.mjs --check): each job's sha256 of its line against the digest file's. The
        /// differing ids, and the jobs the digest holds that were not fought.
        /// </summary>
        public static List<string> CheckDigest(IReadOnlyList<OracleJob> jobs, string[] lines, string digestFile, out int checkedJobs)
        {
            DataNode digests = Data.Parse(System.IO.File.ReadAllText(digestFile), Path.GetFileName(digestFile))["digests"];
            var differing = new List<string>();
            checkedJobs = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                if (!digests.Has(jobs[i].Id)) continue;
                checkedJobs += 1;
                // (a job the C# stops in, O2-4a's x1: no line, so not the digest's)
                if (lines[i] == null || Sha256(lines[i]) != digests[jobs[i].Id].Text()) differing.Add(jobs[i].Id);
            }
            return differing;
        }
    }
}
