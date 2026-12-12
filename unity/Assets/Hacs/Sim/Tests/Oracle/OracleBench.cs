// ORACLE-2 (slice O2-3, part B): the bench (PLAN-b2 section 4, C) in the C#. Its cells are unity/oracle2/bench/index.json
// (unity/Tools~/oracle2/bench.mjs): per cell its probe, its prescribed input (`cell`), its createWorld call (`args`, and `rec` the record file
// of the objects among its arguments: OracleX1.Make's way) and the JS's numbers (`out`). Each cell's world is that call made again, its drive
// below is the probe's (bench/c1-point, c2-edge, c3-blunt, c4-drop, c5-rise, c6-helmet, c7-kick, c10-staff .mjs) line for line; its numbers, as the JS
// writes them (JSON.stringify's text, the same keys in the same order): the cell is the JS's when the two texts are the same, number for
// number. No think and no shared random stream: the world's own, seeded.
//
//   dotnet run -c Release --project unity/dotnet-sim/oracle -- --bench [--only C1,C4] [--bench-dir DIR]
//       every cell made and driven again; the first line the count (the JS's, differing, threw), then each cell that differs with the two
//       texts; exit 1 on any difference. (OracleBenchTests runs the same in `dotnet test unity/dotnet-sim`.)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests.Oracle
{
    /// <summary>One cell of the bench: what the JS gave, what the C# gave.</summary>
    public sealed class BenchCell
    {
        public string Id, Probe;
        public DataNode Cell, Args;
        public string Rec;
        /// <summary>The JS's numbers, as JSON.stringify writes them.</summary>
        public string Js;
        /// <summary>The C#'s, the same way (null until run); Threw the exception's first line when the drive threw.</summary>
        public string Cs, Threw;
        public bool Same => Cs != null && Cs == Js;
    }

    public static class OracleBench
    {
        /// <summary>unity/oracle2/bench beside the Unity project's Assets.</summary>
        public static string DefaultDir => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", "oracle2", "bench"));

        /// <summary>The bench's cells in the index's order.</summary>
        public static List<BenchCell> Load(string dir = null)
        {
            dir = dir ?? DefaultDir;
            string path = Path.Combine(dir, "index.json");
            DataNode root = Data.Parse(File.ReadAllText(path), "index.json");
            var cells = new List<BenchCell>();
            foreach (DataNode n in root["cells"].Items) // js-for-of
                cells.Add(new BenchCell
                {
                    Id = n["id"].Text(), Probe = n["probe"].Text(), Cell = n["cell"], Args = n["args"], Rec = Path.Combine(dir, n["rec"].Text()),
                    Js = OracleOut.JsonOf(n["out"]),
                });
            return cells;
        }

        /// <summary>Make the cell's world again and drive it; its numbers in <see cref="BenchCell.Cs"/>.</summary>
        public static void Run(Tables tables, BenchCell cell)
        {
            try
            {
                World world = OracleX1.Make(tables, new OracleJob { Id = cell.Id, X1Args = cell.Args, X1Rec = cell.Rec });
                cell.Cs = Drive(cell.Probe, cell.Cell, world);
            }
            catch (Exception error)
            {
                cell.Threw = error.GetType().Name + ": " + error.Message.Split('\n')[0];
                cell.Cs = "{\"threw\":" + JsJson.Quoted(cell.Threw) + "}";
            }
        }

        private static string Drive(string probe, DataNode cell, World world)
        {
            switch (probe)
            {
                case "C1": return Point(cell, world);
                case "C2": return Edge(cell, world);
                case "C3": return Blunt(cell, world);
                case "C4": return Drop(cell, world);
                case "C5": return Rising(cell, world);
                case "C6": return Helmet(cell, world);
                case "C7": return Kick(cell, world);
                case "C10": return Staff(cell, world);
                default: throw new NotSupportedException("bench: no drive for probe " + probe);
            }
        }

        // ---- what the probes share (bench/common.mjs) ---------------------------------------------------------------------------------------

        /// <summary>A cell's numbers: JSON.stringify of an object of numbers, words, booleans and nulls, in the order put.</summary>
        private sealed class Out
        {
            private readonly StringBuilder _text = new StringBuilder("{");

            public Out Put(string key, object value)
            {
                if (_text.Length > 1) _text.Append(',');
                _text.Append(JsJson.Quoted(key)).Append(':');
                if (value == null) _text.Append("null");
                else if (value is bool b) _text.Append(b ? "true" : "false");
                else if (value is string s) _text.Append(JsJson.Quoted(s));
                else if (value is double d) _text.Append(JsJson.NumberText(d));
                else if (value is int i) _text.Append(JsJson.NumberText(i));
                else throw new InvalidOperationException("bench out " + key + " holds a " + value.GetType().Name);
                return this;
            }

            public string Json() => _text.ToString() + "}";
        }

        /// <summary>common.mjs words: the effects joined as readBout joins them.</summary>
        private static string Words(SimEvent e) => e?.Effects == null ? "" : string.Join("; ", e.Effects);

        /// <summary>common.mjs brokenOf: the broken joints sorted (by UTF-16 code unit, as Array.sort), joined.</summary>
        private static string BrokenOf(Fighter fighter)
        {
            var names = new List<string>();
            if (fighter.Broken != null) foreach (string name in fighter.Broken) names.Add(name); // js-for-of
            names.Sort(StringComparer.Ordinal);
            return string.Join(",", names);
        }

        /// <summary>`event.target ?? null` (a part's name).</summary>
        private static string TargetOf(SimEvent e)
        {
            if (e == null || e.Target.IsNullish) return null;
            if (e.Target.Kind == JsKind.String) return e.Target.Text;
            throw new InvalidOperationException("bench: an event's target is a " + e.Target.Kind);
        }

        private static double? DamageOf(OrderedMap<string, double> damage, string part) =>
            part != null && damage != null && damage.TryGetValue(part, out double value) ? value : (double?)null;

        /// <summary>The first event from `from` on that passes (world.events.slice(from).find).</summary>
        private static SimEvent Find(World world, int from, Func<SimEvent, bool> test)
        {
            for (int i = from; i < world.Events.Count; i++)
                if (test(world.Events[i])) return world.Events[i];
            return null;
        }

        /// <summary>The probes' aims (wounds.js's): the head, the chest (0.55 of the way from the hips to the neck), the left thigh's middle.</summary>
        private static double[] Aim(string aim, Fighter man)
        {
            switch (aim)
            {
                case "head": return Fighters.Point(man.X, P.Head);
                case "chest": return V3.Lerp(Fighters.Point(man.X, P.Pelvis), Fighters.Point(man.X, P.Neck), 0.55);
                case "thigh": return V3.Lerp(Fighters.Point(man.X, P.LHip), Fighters.Point(man.X, P.LKnee), 0.5);
                default: throw new NotSupportedException("bench: aim " + aim);
            }
        }

        private static bool LandedOrBlocked(SimEvent e, Fighter attacker, Fighter defender) =>
            e.Attacker == attacker.Id && e.Defender == defender.Id && (e.Kind == "landed" || e.Kind == "blocked");

        // ---- the drives -----------------------------------------------------------------------------------------------------------------------

        /// <summary>C1 (bench/c1-point.mjs): an arrow of `joules` met from behind at the aim, at the cell's bounce.</summary>
        private static string Point(DataNode cell, World world)
        {
            Fighter shooter = world.Fighters[0], man = world.Fighters[1];
            Engine.Sim.PlaceFighter(shooter, -2, 0);
            Engine.Sim.PlaceFighter(man, 2, 0);
            Engine.Sim.Advance(world, 0.3);
            double[] place = Aim(cell["aim"].Text(), man);
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, man.Yaw);
            double[] from = { place[0] - 2 * facing[0], place[1] - 2 * facing[1], place[2] - 2 * facing[2] };
            double[] to = { place[0] + 0.5 * facing[0], place[1] + 0.5 * facing[1], place[2] + 0.5 * facing[2] };
            PathHit hit = Ranged.FirstHit(world, shooter, from, to);
            double[] dir = V3.Normalize(V3.Sub(to, from));
            int before = world.Events.Count;
            // (`bounce`: 0, or null for ArrowHit's own, ARROW.bounce)
            double? bounce = cell["bounce"].IsNumber ? cell["bounce"].Number() : (double?)null;
            if (hit != null) Ranged.ArrowHit(world, shooter, hit, dir, cell["joules"].Number() / world.Tables.Weapons.Arrow.Joules, bounce);
            SimEvent e = Find(world, before, one => one.Kind == "arrow");
            return new Out()
                .Put("met", hit?.Target)
                .Put("bounced", e?.Bounced == true)
                .Put("harm", e?.Harm)
                .Put("pierce", e?.Pierce)
                .Put("region", e?.Region)
                .Put("effects", Words(e))
                .Put("bleed", man.Bleed)
                .Put("gunshot", man.Gunshot)
                .Put("state", man.State)
                .Json();
        }

        /// <summary>C2 (bench/c2-edge.mjs): a katana's cut at an aim on a man of a kit.</summary>
        private static string Edge(DataNode cell, World world)
        {
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            double gap = cell["gap"].Number();
            string move = cell["move"].Text();
            Engine.Sim.PlaceFighter(me, -gap / 2, 0);
            Engine.Sim.PlaceFighter(him, gap / 2, 0);
            Engine.Sim.Advance(world, 0.6);
            int from = world.Events.Count;
            bool thrown = IntentFns.ThrowPunch(world, me, move, null, at: Aim(cell["aim"].Text(), him));
            Engine.Sim.Advance(world, world.Tables.Moves.All[move].Duration.Value + 0.25);
            SimEvent hit = Find(world, from, e => LandedOrBlocked(e, me, him));
            string part = TargetOf(hit);
            return new Out()
                .Put("thrown", thrown)
                .Put("hit", hit?.Kind)
                .Put("target", part)
                .Put("harm", hit?.Harm)
                .Put("energy", hit?.Energy)
                .Put("cut", hit?.Cut)
                .Put("effects", Words(hit))
                .Put("damage", string.IsNullOrEmpty(part) ? null : DamageOf(him.Damage, part))
                .Put("bleed", him.Bleed)
                .Put("broken", BrokenOf(him))
                .Put("state", him.State)
                .Json();
        }

        /// <summary>C3 (bench/c3-blunt.mjs): a blow at an aim on a man of a kit.</summary>
        private static string Blunt(DataNode cell, World world)
        {
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            double gap = cell["gap"].Number();
            string move = cell["move"].Text();
            Engine.Sim.PlaceFighter(me, -gap / 2, 0);
            Engine.Sim.PlaceFighter(him, gap / 2, 0);
            Engine.Sim.Advance(world, 0.6);
            int from = world.Events.Count;
            bool thrown = IntentFns.ThrowPunch(world, me, move, null, at: Aim(cell["aim"].Text(), him));
            Engine.Sim.Advance(world, world.Tables.Moves.All[move].Duration.Value + 0.25);
            SimEvent hit = Find(world, from, e => LandedOrBlocked(e, me, him));
            string part = TargetOf(hit);
            return new Out()
                .Put("thrown", thrown)
                .Put("hit", hit?.Kind)
                .Put("target", part)
                .Put("haft", hit?.Haft == true)
                .Put("force", hit?.Force)
                .Put("harm", hit?.Harm)
                .Put("energy", hit?.Energy)
                .Put("headDeltaV", hit?.HeadDeltaV)
                .Put("effects", Words(hit))
                .Put("damage", string.IsNullOrEmpty(part) ? null : DamageOf(him.Damage, part))
                .Put("trauma", string.IsNullOrEmpty(part) ? null : DamageOf(him.Trauma, part))
                .Put("broken", BrokenOf(him))
                .Put("state", him.State)
                .Json();
        }

        /// <summary>C4 (bench/c4-drop.mjs): a walk off a ledge `height` high.</summary>
        private static string Drop(DataNode cell, World world)
        {
            Fighter me = world.Fighters[0];
            Fighters.PlaceOnFloor(me, 1, 0, cell["height"].Number(), 0);
            Engine.Sim.Advance(world, 0.5);
            int from = world.Events.Count;
            Engine.Sim.Advance(world, 4, (current, dt) =>
            {
                me.GoTo = new double[] { 8, 0, 0 };
                me.Move = 1;
            });
            var impacts = new List<SimEvent>();
            for (int i = from; i < world.Events.Count; i++)
                if (world.Events[i].Kind == "impact" && world.Events[i].Fighter == me.Id) impacts.Add(world.Events[i]);
            SimEvent first = impacts.Count > 0 ? impacts[0] : null;
            double hardest = 0;
            foreach (SimEvent e in impacts) hardest = Math.Max(hardest, e.Speed ?? 0); // js-for-of
            return new Out()
                .Put("impacts", (double)impacts.Count)
                .Put("speed", first?.Speed)
                .Put("effects", Words(first))
                .Put("hardest", hardest)
                .Put("legL", me.LegDamage.L)
                .Put("legR", me.LegDamage.R)
                .Put("trunk", DamageOf(me.Damage, "trunk"))
                .Put("lThigh", DamageOf(me.Damage, "lThigh"))
                .Put("rThigh", DamageOf(me.Damage, "rThigh"))
                .Put("broken", BrokenOf(me))
                .Put("state", me.State)
                .Put("x", me.X[0])
                .Json();
        }

        /// <summary>The rise's stages (rising.js), in the order the probe writes their seconds.</summary>
        private static readonly string[] RiseStages = { "gather", "roll", "push", "step", "kneel", "stand" };

        /// <summary>C5 (bench/c5-rise.mjs): a man shoved over, fresh or spent, and his rise (tools/getting-up.js riseAlone).</summary>
        private static string Rising(DataNode cell, World world)
        {
            Fighter man = world.Fighters[0], other = world.Fighters[1];
            Engine.Sim.PlaceFighter(other, 4);
            Engine.Sim.Advance(world, 0.5);
            double shove = 0;
            foreach (double mass in man.Body.Masses) shove += mass; // js-for-of
            shove *= 3.5;
            double angle = cell["angle"].Number();
            Knocks.DeliverImpulse(world.Tables, new Impulse
            {
                Fighter = man,
                Shares = new List<double[]> { new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 0.5 }, new double[] { P.RShoulder, 0.5 }, new double[] { P.Pelvis, 0.3 } },
                Direction = new[] { JsMath.Cos(angle), 0.1, JsMath.Sin(angle) },
                ImpulseValue = shove,
            });
            var seconds = new double[RiseStages.Length];
            double? fellAt = null, stoodAt = null, riseTime = null, started = null;
            string stage = null;
            double tries = 0, stalls = 0;
            bool set = false, braced = false, crawled = false;
            bool spent = cell["condition"].Text() == "spent";
            for (double elapsed = 0; elapsed < 15; elapsed += 1.0 / 60)
            {
                Engine.Sim.Advance(world, 1.0 / 60);
                if (man.State == "down") fellAt = fellAt ?? elapsed;
                if (fellAt != null && !set)
                {
                    if (spent) man.Stamina = 0;
                    set = true;
                }
                if (man.State == "rising" && man.Rise != null)
                {
                    if (stage == null) tries += 1;
                    started = started ?? elapsed;
                    stage = man.Rise.Stage;
                    int at = Array.IndexOf(RiseStages, stage);
                    if (at < 0) throw new InvalidOperationException("C5: a stage of the rise the probe does not know: " + stage);
                    seconds[at] += 1.0 / 60;
                    if (man.Rise.Braced) braced = true;
                }
                else if (stage != null)
                {
                    if (man.State == "up" && man.Crawling != true)
                    {
                        stoodAt = elapsed;
                        riseTime = elapsed - started.Value;
                        break;
                    }
                    if (man.Crawling == true) crawled = true;
                    stalls += 1;
                    stage = null;
                }
            }
            Out numbers = new Out().Put("fellAt", fellAt).Put("tries", tries);
            for (int i = 0; i < RiseStages.Length; i++) numbers.Put(RiseStages[i], seconds[i]);
            return numbers
                .Put("stalls", stalls)
                .Put("braced", braced)
                .Put("crawled", crawled)
                .Put("stoodAt", stoodAt)
                .Put("riseTime", riseTime)
                .Put("stamina", man.Stamina)
                .Put("state", man.State)
                .Json();
        }

        /// <summary>C6 (bench/c6-helmet.mjs): a blow at the head of a man in a helmet.</summary>
        private static string Helmet(DataNode cell, World world)
        {
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            double gap = cell["gap"].Number();
            string move = cell["move"].Text();
            Engine.Sim.PlaceFighter(me, -gap / 2, 0);
            Engine.Sim.PlaceFighter(him, gap / 2, 0);
            Engine.Sim.Advance(world, 0.6);
            int from = world.Events.Count;
            bool thrown = IntentFns.ThrowPunch(world, me, move, null, at: Fighters.Point(him.X, P.Head));
            Engine.Sim.Advance(world, world.Tables.Moves.All[move].Duration.Value + 0.25);
            SimEvent hit = Find(world, from, e => LandedOrBlocked(e, me, him));
            return new Out()
                .Put("thrown", thrown)
                .Put("hit", hit?.Kind)
                .Put("target", TargetOf(hit))
                .Put("harm", hit?.Harm)
                .Put("force", hit?.Force)
                .Put("headDeltaV", hit?.HeadDeltaV)
                .Put("effects", Words(hit))
                .Put("head", DamageOf(him.Damage, "head"))
                .Put("helmetOff", him.HelmetOff != null)
                .Put("state", him.State)
                .Json();
        }

        /// <summary>C10 (bench/c10-staff.mjs): the monk's staff smash at a standing man (tools/oracle.js's staff job, no think).</summary>
        private static string Staff(DataNode cell, World world)
        {
            Fighter monk = world.Fighters[0], man = world.Fighters[1];
            double gap = cell["gap"].Number();
            Engine.Sim.PlaceFighter(monk, -gap / 2, 0);
            Engine.Sim.PlaceFighter(man, gap / 2, 0);
            Engine.Sim.Advance(world, 0.3);
            monk.Cooldown = 9;
            man.Cooldown = 9;
            bool thrown = IntentFns.ThrowPunch(world, monk, "staffSmash", cell["zone"].Text());
            int from = world.Events.Count;
            Engine.Sim.Advance(world, 1.4);
            SimEvent landed = null;
            double speed = 0, clash = 0;
            bool broke = false;
            for (int i = from; i < world.Events.Count; i++)
            {
                SimEvent e = world.Events[i];
                if (e.Kind == "landed" && e.Attacker == monk.Id && e.Punch == "staffSmash")
                {
                    landed = landed ?? e;
                    speed = JsMax(speed, e.Speed);
                }
                if (e.Kind == "clash" && (e.Fighter == monk.Id || e.Other == monk.Id)) clash = JsMax(clash, e.Energy ?? 0);
                if (e.Kind == "weaponBroke" && e.Fighter == monk.Id) broke = true;
            }
            return new Out()
                .Put("thrown", thrown)
                .Put("landed", landed != null)
                .Put("speed", landed != null ? speed : (double?)null)
                .Put("clash", clash)
                .Put("broke", broke)
                .Put("target", TargetOf(landed))
                .Put("harm", landed?.Harm)
                .Put("force", landed?.Force)
                .Put("effects", Words(landed))
                .Put("state", man.State)
                .Json();
        }

        /// <summary>Math.max(a, b) with b possibly undefined (NaN then, as the JS's Math.max of undefined).</summary>
        private static double JsMax(double a, double? b) => b.HasValue ? Math.Max(a, b.Value) : double.NaN;

        /// <summary>C7 (bench/c7-kick.mjs): a kick at a man of a kit, or one checking it.</summary>
        private static string Kick(DataNode cell, World world)
        {
            Fighter kicker = world.Fighters[0], target = world.Fighters[1];
            double gap = cell["gap"].Number();
            Engine.Sim.PlaceFighter(kicker, -gap / 2);
            Engine.Sim.PlaceFighter(target, gap / 2);
            Engine.Sim.Advance(world, 0.6);
            if (cell["target"].Text() == "check") IntentFns.Perform(world, target, "check");
            int from = world.Events.Count;
            bool thrown = IntentFns.ThrowPunch(world, kicker, cell["move"].Text(), cell["zone"].Text());
            Engine.Sim.Advance(world, 0.8);
            SimEvent hit = Find(world, from, e => LandedOrBlocked(e, kicker, target));
            return new Out()
                .Put("thrown", thrown)
                .Put("hit", hit?.Kind)
                .Put("target", TargetOf(hit))
                .Put("force", hit?.Force)
                .Put("harm", hit?.Harm)
                .Put("strikerShare", hit?.StrikerShare)
                .Put("strikerDeltaV", hit?.StrikerDeltaV)
                .Put("effects", Words(hit))
                .Put("legL", kicker.LegDamage.L)
                .Put("legR", kicker.LegDamage.R)
                .Put("kickerBroken", BrokenOf(kicker))
                .Put("targetState", target.State)
                .Json();
        }

        // ---- the run ------------------------------------------------------------------------------------------------------------------------

        /// <summary>The count line: cells the JS's, differing, threw.</summary>
        public static string Summary(List<BenchCell> cells)
        {
            int same = 0, threw = 0;
            var probes = new List<string>();
            foreach (BenchCell cell in cells) // js-for-of
            {
                if (cell.Same) same += 1;
                else if (cell.Threw != null) threw += 1;
                if (!probes.Contains(cell.Probe)) probes.Add(cell.Probe);
            }
            return (same == cells.Count ? "bench: the JS's, number for number: " : "bench: NOT the JS's: ") + same + " of " + cells.Count + " cells the same ("
                + string.Join(", ", probes) + "); " + (cells.Count - same - threw) + " differ; " + threw + " threw";
        }

        /// <summary>A differing cell: its id, the JS's text, the C#'s.</summary>
        public static string Line(BenchCell cell) => cell.Id + (cell.Threw != null ? " threw " + cell.Threw : "") + "\n  js " + cell.Js + "\n  cs " + cell.Cs;

        /// <summary>The command line (Program.cs `--bench`): every cell, or `--only` probes; exit 1 on a difference, 2 on a bad argument.</summary>
        public static int Cli(string[] args)
        {
            int at = Array.IndexOf(args, "--bench-dir");
            string dir = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            at = Array.IndexOf(args, "--only");
            string[] only = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            Tables tables = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
            List<BenchCell> cells = Load(dir);
            if (only != null) cells = cells.FindAll(cell => Array.IndexOf(only, cell.Probe) >= 0);
            if (cells.Count == 0) { Console.Error.WriteLine("bench: no cells (--only " + string.Join(",", only ?? new string[0]) + ")"); return 2; }
            var clock = Stopwatch.StartNew();
            foreach (BenchCell cell in cells) Run(tables, cell); // js-for-of
            Console.WriteLine(Summary(cells) + "; " + clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            int differing = 0;
            foreach (BenchCell cell in cells) // js-for-of
                if (!cell.Same)
                {
                    differing += 1;
                    Console.WriteLine(Line(cell));
                }
            return differing == 0 ? 0 : 1;
        }
    }
}
