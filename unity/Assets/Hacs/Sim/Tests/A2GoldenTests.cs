using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice A2 (C7.1d) against the JS on real fights (Tools~/probes-a2.mjs -> Tests/Probes~/a2): each call the recorder took, with its real
    /// arguments, replayed on the probe record it was entered with (gzipped, by sha256). The record loads and saves back to its own bytes; the
    /// arguments are the record's own objects (by path), table rows (by key) or values; a loose intent updateIntent is building stands in the
    /// fighter's, his own kept aside with its `bank` (call.swap, as the recorder did). Then the result (EXACT by float64 bits) and the whole
    /// record after the call (sha256: every object it touched, its key order included). A call into another slice's code (NotPortedException:
    /// a placeholder, a census gap) or past this harness's reach (HarnessLimit) goes unchecked only where its own list names it (Stops,
    /// Limits), each call by itself; while any call goes unchecked the test ends Inconclusive, not Passed.
    /// </summary>
    public class A2GoldenTests
    {
        private static readonly Tables T = HorsesFixture.T;
        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a2");

        /// <summary>
        /// The calls allowed to stop at a placeholder (REVIEW-3 G2), by (fight, call, function) as each call's `where` begins, with the
        /// placeholder each stops at (its NotPortedException's message, whole; the slice that owns it is in the message). A call stopping at a
        /// placeholder no entry names fails; a listed call stopping at another fails; a listed call that reaches no placeholder now fails until
        /// its entry is taken out.
        /// </summary>
        private static readonly Dictionary<string, string> Stops = new Dictionary<string, string>
        {
            ["ride-knight call 6 couchedGap"] = "not ported: physics.js:2856 aimPoint (C7.1, TA7)",
            ["ride-knight call 7 couchedNear"] = "not ported: physics.js:2856 aimPoint (C7.1, TA7)",
            ["staff call 0 nearestOpponent"] = "not ported: physics.js:3982 inFight (C7.3b)",
        };

        /// <summary>
        /// The calls this harness cannot replay (HarnessLimit: a path it does not resolve, an argument by value it does not build, a function it
        /// has no replay for), by (fight, call, function), with the limit each meets: kept apart from Stops, so a limit of the recorder or of
        /// this test is never counted as a placeholder of the port, nor the other way round. The same rules as Stops.
        /// </summary>
        private static readonly Dictionary<string, string> Limits = new Dictionary<string, string>
        {
            // (The keep by value: the recorder writes restoreAfterFinisher's `keep` as plain data, not a world object; A2d (G5) records it.)
            ["matrix_katana_knight call 4 restoreAfterFinisher"] = "a2 golden: an argument by value where a world object is wanted",
        };

        /// <summary>A limit of this harness (not of the port): see Limits.</summary>
        private sealed class HarnessLimit : Exception
        {
            public HarnessLimit(string message) : base(message) { }
        }

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static string Gunzip(string path)
        {
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        // ---- the arguments ---------------------------------------------------------------------------------------------------------------

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");

        /// <summary>A number as the recorder writes it: "&lt;JS text&gt; &lt;16 hex digits of its bits&gt;".</summary>
        private static bool IsNumber(string text)
        {
            int space = text.IndexOf(' ');
            return space > 0 && text.Length - space - 1 == 16 && text.IndexOf(' ', space + 1) < 0;
        }

        /// <summary>While a call runs with a loose intent (call.swap): the fighter, and the intent the record holds in his (the argument's
        /// `fighters[i].intent`), his own stand-in in its place.</summary>
        private static Fighter s_swapped;

        private static Intent s_loose;

        /// <summary>An object of the record by its path (probes-a2.mjs pathOf).</summary>
        private static object Resolve(World world, string path)
        {
            if (path == "world") return world;
            if (path.StartsWith("debris[", StringComparison.Ordinal)) return world.Debris[int.Parse(path.Substring(7, path.Length - 8))];
            int close = path.IndexOf(']');
            Fighter f = world.Fighters[int.Parse(path.Substring(9, close - 9))];
            string rest = close + 1 < path.Length ? path.Substring(close + 2) : "";
            switch (rest)
            {
                case "": return f;
                case "weapon": return f.Weapon;
                case "offWeapon": return f.OffWeapon;
                case "punch": return f.Punch;
                case "punch.with": return f.Punch.With;
                case "seenPunch": return f.SeenPunch;
                case "intent": return ReferenceEquals(f, s_swapped) ? s_loose : f.Intent;
                case "defence": return f.Defence;
                case "shield": return f.Shield;
                case "paired": return f.Paired;
                case "paired.weapon": return f.Paired.Weapon;
                case "mount": return f.Mount;
                case "wornStandard": return f.WornStandard;
                case "weapon.spec": return f.Weapon.Spec;
                case "offWeapon.spec": return f.OffWeapon.Spec;
                case "paired.weapon.spec": return f.Paired.Weapon.Spec;
                case "weapon.saddled": return f.Weapon.Saddled;
                case "weapon.saddled.spec": return f.Weapon.Saddled.Spec;
                case "punch.spec": return f.Punch.Spec;
                case "punch.with.spec": return f.Punch.With.Spec;
                case "body": return f.Body;
                case "desired": return f.Desired;
                default: throw new HarnessLimit("a2 golden: no path " + path);
            }
        }

        /// <summary>An argument: a path, a table row, a number, a string, a boolean, null or undefined (null), or an array of numbers.</summary>
        private static object Arg(World world, DataNode a)
        {
            if (a.IsNull || IsUndefined(a)) return null;
            if (a.IsBool) return a.Bool();
            if (a.IsArray)
            {
                var values = new double[a.Count];
                for (int i = 0; i < a.Count; i++) values[i] = SimFiles.Double(a[i]);
                return values;
            }
            if (a.IsString) return IsNumber(a.Text()) ? (object)SimFiles.Double(a) : a.Text();
            if (a.Has("p")) return Resolve(world, a["p"].Text());
            if (a.Has("style")) return Arms.StyleOf(T, a["style"].Text());
            if (a.Has("move")) return T.Moves.All[a["move"].Text()];
            if (a.Has("weapon")) return T.Weapons.Weapons[a["weapon"].Text()];
            throw new HarnessLimit("a2 golden: an argument by value where a world object is wanted");
        }

        private static T1 At<T1>(World world, DataNode args, int index) where T1 : class => index < args.Count ? (T1)Arg(world, args[index]) : null;

        private static double Num(DataNode args, int index) => SimFiles.Double(args[index]);

        private static string Text(World world, DataNode args, int index) => index < args.Count ? (string)Arg(world, args[index]) : null;

        private static bool Flag(DataNode args, int index) => index < args.Count && args[index].IsBool && args[index].Bool();

        private static double[] Vec(DataNode node)
        {
            var values = new double[node.Count];
            for (int i = 0; i < node.Count; i++) values[i] = SimFiles.Double(node[i]);
            return values;
        }

        private static double? Opt(DataNode o, string key) => o.Has(key) && !o[key].IsNull && !IsUndefined(o[key]) ? SimFiles.Double(o[key]) : (double?)null;

        /// <summary>A stance by value (blendStance's `from` and `to`): its numbers; a `lunge` or `guard` held as a stand-in object (the result
        /// carries it on by reference only).</summary>
        private static Stance StanceOf(DataNode o)
        {
            o = o["o"];
            var stance = new Stance
            {
                Blade = Opt(o, "blade") ?? double.NaN, Crouch = Opt(o, "crouch") ?? double.NaN, Width = Opt(o, "width") ?? double.NaN,
                Lean = Opt(o, "lean") ?? double.NaN, GuardHeight = Opt(o, "guardHeight") ?? double.NaN,
                Stagger = Opt(o, "stagger"), Even = Opt(o, "even"), Weight = Opt(o, "weight"),
            };
            if (o.Has("lunge")) stance.Lunge = new Lunge();
            if (o.Has("guard")) stance.Guard = new Guard();
            return stance;
        }

        private static readonly string[] StanceKeys = { "blade", "crouch", "width", "lean", "guardHeight", "stagger", "even", "weight" };

        private static double? StanceValue(Stance s, string key)
        {
            switch (key)
            {
                case "blade": return s.Blade;
                case "crouch": return s.Crouch;
                case "width": return s.Width;
                case "lean": return s.Lean;
                case "guardHeight": return s.GuardHeight;
                case "stagger": return s.Stagger;
                case "even": return s.Even;
                case "weight": return s.Weight;
                default: throw new ArgumentException(key);
            }
        }

        // ---- the calls --------------------------------------------------------------------------------------------------------------------

        private static object Invoke(World world, string name, DataNode a)
        {
            switch (name)
            {
                case "goToGrips": return Hands.GoToGrips(world, At<Fighter>(world, a, 1));
                case "regrip": Hands.Regrip(world, At<Fighter>(world, a, 0), Text(world, a, 1)); return null;
                case "fitToSaddle": Hands.FitToSaddle(world, At<Fighter>(world, a, 1)); return null;
                case "shareAgain":
                {
                    // (`to` by value: fitToSaddle's `{ ...spec, hands: 'one' }` (physics.js:585), made from `from` with its hands.)
                    var from = (WeaponSpec)Arg(world, a[2]);
                    DataNode to = a[3];
                    WeaponSpec made = to.IsObject && to.Has("o") ? WeaponSpec.JsWith(from, ("hands", to["o"]["hands"].Text())) : (WeaponSpec)Arg(world, to);
                    if (to.IsObject && to.Has("o")) Assert.That(to["o"]["label"].Text(), Is.EqualTo(from.Label), "shareAgain: `to` is not `from` with its hands");
                    Hands.ShareAgain(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), from, made);
                    return null;
                }
                case "changeHands": Hands.ChangeHands(world, At<Fighter>(world, a, 1)); return null;
                case "releaseWeapon":
                    if (a.Count > 4) Hands.ReleaseWeapon(world, At<Fighter>(world, a, 1), Text(world, a, 2), (double[])Arg(world, a[3]), At<Weapon>(world, a, 4));
                    else Hands.ReleaseWeapon(world, At<Fighter>(world, a, 1), Text(world, a, 2), (double[])Arg(world, a[3]));
                    return null;
                case "quatFromBasis": return Hands.QuatFromBasis((double[])Arg(world, a[0]), (double[])Arg(world, a[1]), (double[])Arg(world, a[2]));
                case "useMounted": return Hands.UseMounted(world, At<Fighter>(world, a, 1), Text(world, a, 2));
                case "styleForWeapon": return Hands.StyleForWeapon(T, Text(world, a, 0));
                case "unloadBlade": Hands.UnloadBlade(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1)); return null;
                case "reloadBlade": Hands.ReloadBlade(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1)); return null;
                case "drawForFinisher": return Hands.DrawForFinisher(world, At<Fighter>(world, a, 1), Text(world, a, 2));
                case "restoreAfterFinisher": Hands.RestoreAfterFinisher(T, At<Fighter>(world, a, 0), (Keep)Arg(world, a[1])); return null;
                case "sidearmKindOf": return Hands.SidearmKindOf(T, At<Fighter>(world, a, 0));
                case "sidearmSwapReady": return Hands.SidearmSwapReady(T, At<Fighter>(world, a, 0));
                case "swapSidearm": return Hands.SwapSidearm(world, At<Fighter>(world, a, 1));
                case "startPickup":
                    // (Its options `{ swap }` by value, or none.)
                    return Hands.StartPickup(world, At<Fighter>(world, a, 1), At<Debris>(world, a, 2), a.Count > 3 && a[3].IsObject && a[3].Has("o") && a[3]["o"].Has("swap") && a[3]["o"]["swap"].IsBool && a[3]["o"]["swap"].Bool());
                case "putAway": Hands.PutAway(world, At<Fighter>(world, a, 1)); return null;
                case "blowComing": return WeaponIntentFns.BlowComing(world, At<Fighter>(world, a, 1));
                case "guardReading": return WeaponIntentFns.GuardReading(T, At<Fighter>(world, a, 0));
                case "blowRead": return WeaponIntentFns.BlowRead(world, At<Fighter>(world, a, 1), At<Punch>(world, a, 2), (double[])Arg(world, a[3]));
                case "coverArms": WeaponIntentFns.CoverArms(world, At<Fighter>(world, a, 1), At<Intent>(world, a, 2)); return null;
                case "interceptBlock":
                    return a.Count > 2 && !IsUndefined(a[2])
                        ? WeaponIntentFns.InterceptBlock(world, At<Fighter>(world, a, 1), At<Weapon>(world, a, 2))
                        : WeaponIntentFns.InterceptBlock(world, At<Fighter>(world, a, 1));
                case "longPoint": return WeaponIntentFns.LongPoint(T, At<Fighter>(world, a, 0), At<Punch>(world, a, 1));
                case "shieldOnLine": return WeaponIntentFns.ShieldOnLine(world, At<Fighter>(world, a, 1), (double[])Arg(world, a[2]));
                case "carryKind": return WeaponIntentFns.CarryKind(T, (WeaponSpec)Arg(world, a[0]));
                case "carriedTargets":
                    return WeaponIntentFns.CarriedTargets(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), new HandDir(Vec(a[2]["o"]["hand"]), Vec(a[2]["o"]["dir"])));
                case "runGait": return WeaponIntentFns.RunGait(T, At<Fighter>(world, a, 0));
                case "runTrunk": return WeaponIntentFns.RunTrunk(T, At<Fighter>(world, a, 0), Text(world, a, 1));
                case "runHand": return WeaponIntentFns.RunHand(T, At<Fighter>(world, a, 0), Text(world, a, 1), Text(world, a, 2));
                case "blendStance":
                {
                    DataNode to = a[1]["o"];
                    if (to.Has("blade")) return WeaponIntentFns.BlendStance(StanceOf(a[0]), StanceOf(a[1]), Num(a, 2));
                    var lunge = new StyleStanceLunge { Weight = Opt(to, "weight"), Crouch = Opt(to, "crouch"), Lean = Opt(to, "lean") };
                    return WeaponIntentFns.BlendStance(StanceOf(a[0]), lunge, Num(a, 2));
                }
                case "halfGripped":
                    return a.Count > 1 && !IsUndefined(a[1]) ? WeaponIntentFns.HalfGripped(At<Fighter>(world, a, 0), At<Weapon>(world, a, 1)) : WeaponIntentFns.HalfGripped(At<Fighter>(world, a, 0));
                case "halfGuard": return WeaponIntentFns.HalfGuard(At<Fighter>(world, a, 0), At<Weapon>(world, a, 1));
                case "weaponIntent": WeaponIntentFns.WeaponIntent(world, At<Fighter>(world, a, 1), At<Intent>(world, a, 2)); return null;
                case "heldOut":
                    WeaponIntentFns.HeldOut(world, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), At<Intent>(world, a, 2), At<StyleSpec>(world, a, 3), At<Punch>(world, a, 4), Flag(a, 5));
                    return null;
                case "strokeTargets": return WeaponIntentFns.StrokeTargets(world, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), At<Punch>(world, a, 2));
                case "pitchedSwing":
                    return WeaponIntentFns.PitchedSwing(world, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), At<Punch>(world, a, 2), Num(a, 3), a.Count > 4 ? (double[])Arg(world, a[4]) : null);
                case "closeCut": return WeaponIntentFns.CloseCut(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), At<MoveSpec>(world, a, 2), (double[])Arg(world, a[3]), Num(a, 4));
                case "withinSwing": return WeaponIntentFns.WithinSwing((double[])Arg(world, a[0]), Num(a, 1));
                case "offBladeIntent":
                    WeaponIntentFns.OffBladeIntent(world, At<Fighter>(world, a, 1), At<Intent>(world, a, 2), At<Weapon>(world, a, 3), At<Punch>(world, a, 4), Flag(a, 5));
                    return null;
                case "pairedGun": WeaponIntentFns.PairedGun(world, At<Fighter>(world, a, 1), At<Intent>(world, a, 2), Num(a, 3)); return null;
                case "shedStandard": return RiderReach.ShedStandard(world, At<Fighter>(world, a, 1));
                case "nearestOpponent": return RiderReach.NearestOpponent(world, At<Fighter>(world, a, 1));
                case "couchedGap": return RiderReach.CouchedGap(world, At<Fighter>(world, a, 1), At<Punch>(world, a, 2));
                case "couchedNear": return RiderReach.CouchedNear(world, At<Fighter>(world, a, 1), At<Punch>(world, a, 2));
                case "inRiderArc":
                    return a.Count > 2 && !IsUndefined(a[2])
                        ? RiderReach.InRiderArc(T, At<Fighter>(world, a, 0), (double[])Arg(world, a[1]), Text(world, a, 2))
                        : RiderReach.InRiderArc(T, At<Fighter>(world, a, 0), (double[])Arg(world, a[1]));
                default: throw new HarnessLimit("a2 golden: no replay for " + name);
            }
        }

        // ---- the results ------------------------------------------------------------------------------------------------------------------

        private int _doubles;

        /// <summary>A call whose result or world after it is not the JS's (kept, and the next call runs: the test fails at the end).</summary>
        private sealed class Mismatch : Exception
        {
            public Mismatch(string message) : base(message) { }
        }

        private static void Ok(bool holds, string where)
        {
            if (!holds) throw new Mismatch(where);
        }

        private static void Eq<TV>(TV actual, TV want, string where)
        {
            if (!EqualityComparer<TV>.Default.Equals(actual, want)) throw new Mismatch(where + ": " + actual + " vs " + want);
        }

        private void Number(double actual, DataNode want, string where)
        {
            _doubles++;
            Eq(SimFiles.Canonical(actual), SimFiles.Bits(want), where + ": " + Js.ToFixed(actual, 17) + " vs " + want.Text());
        }

        private void Numbers(double[] actual, DataNode want, string where)
        {
            Ok(actual != null, where + ": null vs an array");
            Eq(actual.Length, want.Count, where + ": length");
            for (int i = 0; i < actual.Length; i++) Number(actual[i], want[i], where + "[" + i + "]");
        }

        /// <summary>The world's object the JS returned (by its path: the first of the recorder's names for it, so one object held at two
        /// places, a punch that is one man's `punch` and another's `seenPunch`, is the same object here).</summary>
        private static void Same(World world, object actual, DataNode want, string where) =>
            Ok(ReferenceEquals(actual, Resolve(world, want["p"].Text())), where + ": not the world's " + want["p"].Text());

        private void Result(World world, object actual, DataNode want, string where)
        {
            if (want.IsNull || IsUndefined(want))
            {
                Ok(actual == null, where + ": not null/undefined");
                return;
            }
            switch (actual)
            {
                case null: throw new Mismatch(where + ": null vs " + (want.IsString ? want.Text() : "a value"));
                case bool b: Eq(b, want.Bool(), where); return;
                case double d: Number(d, want, where); return;
                case string s: Eq(s, want.Text(), where); return;
                case double[] v: Numbers(v, want, where); return;
                case HandDir hd:
                    Numbers(hd.Hand, want["o"]["hand"], where + ".hand");
                    Numbers(hd.Dir, want["o"]["dir"], where + ".dir");
                    return;
                case ComingBlow blow:
                    Same(world, blow.Attacker, want["o"]["attacker"], where + ".attacker");
                    Same(world, blow.Punch, want["o"]["punch"], where + ".punch");
                    Numbers(blow.Threat, want["o"]["threat"], where + ".threat");
                    Numbers(blow.Mine, want["o"]["mine"], where + ".mine");
                    return;
                case RunStride stride:
                    Number(stride.Swing, want["o"]["swing"], where + ".swing");
                    Number(stride.Spread, want["o"]["spread"], where + ".spread");
                    return;
                case RunTrunkFrame trunk:
                    Numbers(trunk.Shoulder, want["o"]["shoulder"], where + ".shoulder");
                    Numbers(trunk.Spine, want["o"]["spine"], where + ".spine");
                    Numbers(trunk.Front, want["o"]["front"], where + ".front");
                    return;
                case Stance stance:
                {
                    DataNode o = want["o"];
                    for (int k = 0; k < StanceKeys.Length; k++)
                    {
                        double? value = StanceValue(stance, StanceKeys[k]);
                        if (o.Has(StanceKeys[k])) Number(value ?? double.NaN, o[StanceKeys[k]], where + "." + StanceKeys[k]);
                        else Ok(!(value.HasValue && k >= 5), where + "." + StanceKeys[k] + ": a key the JS has not");
                    }
                    Eq(stance.Lunge != null, o.Has("lunge"), where + ".lunge");
                    Eq(stance.Guard != null, o.Has("guard"), where + ".guard");
                    return;
                }
                case MoveSpec move:
                    if (want.Has("move"))
                    {
                        Ok(ReferenceEquals(move, T.Moves.All[want["move"].Text()]), where + ": not the move itself");
                        return;
                    }
                    if (want.Has("p"))
                    {
                        Ok(ReferenceEquals(move, Resolve(world, want["p"].Text())), where + ": not the move itself");
                        return;
                    }
                    Numbers(move.From.Hand, want["o"]["from"]["o"]["hand"], where + ".from.hand");
                    Numbers(move.To.Hand, want["o"]["to"]["o"]["hand"], where + ".to.hand");
                    return;
                case Keep keep:
                {
                    DataNode o = want["o"];
                    Eq(keep.Style, o["style"].Text(), where + ".style");
                    Eq(keep.Weapon?.Kind, o["weapon"].IsNull ? null : o["weapon"].Has("p") ? ((Weapon)Resolve(world, o["weapon"]["p"].Text())).Kind : o["weapon"]["o"]["kind"].Text(), where + ".weapon");
                    return;
                }
                case Fighter _:
                case Debris _:
                    Same(world, actual, want, where);
                    return;
                default: throw new Mismatch(where + ": no check for a " + actual.GetType().Name);
            }
        }

        // ---- the test ---------------------------------------------------------------------------------------------------------------------

        [Test]
        [Timeout(3600000)]
        public void TheWeaponsIntentTheHandsAndTheRidersReachOnRealFights()
        {
            Assert.That(Directory.Exists(Dir), Is.True, "no fixtures: run node unity/Tools~/probes-a2.mjs");
            var texts = new Dictionary<string, string>();
            var roundTripped = new HashSet<string>();
            var exact = new Dictionary<string, int>();
            var order = new List<string>();
            var seen = new HashSet<string>();
            var uncheckedCalls = new List<string>();
            var stopped = new HashSet<string>();
            var listFailures = new List<string>();
            var failures = new List<string>();
            int calls = 0;
            int conclusive = 0;
            string[] fights = Directory.GetDirectories(Dir);
            Array.Sort(fights, StringComparer.Ordinal);
            for (int fi = 0; fi < fights.Length; fi++)
            {
                string fight = Path.GetFileName(fights[fi]);
                DataNode rows = Data.Parse(File.ReadAllText(Path.Combine(fights[fi], "index.json")), fight + "/index.json")["tables"]["calls"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    string name = row["name"].Text();
                    string key = fight + " call " + i + " " + name;
                    string where = key + " (step " + row["step"].Number() + ", " + row["sig"].Text() + ")";
                    seen.Add(key);
                    string before = row["before"].Text();
                    if (!texts.TryGetValue(before, out string text))
                    {
                        text = Gunzip(Path.Combine(fights[fi], before + ".json.gz"));
                        Assert.That(Sha256(text), Is.EqualTo(before), where + ": the record is not the one the call was taken on");
                        texts[before] = text;
                    }
                    var codec = new SnapshotCodec(T);
                    World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                    if (!roundTripped.Contains(before))
                    {
                        Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(before), where + ": the record does not round-trip as the JS wrote it");
                        roundTripped.Add(before);
                        world = codec.LoadProbe(SnapshotDoc.Parse(text));
                    }
                    calls++;
                    object result;
                    try
                    {
                        // (A loose intent: the record has it in the fighter's; his own, of which only `bank` is read, stands in while the call runs.)
                        Fighter swapped = null;
                        Intent loose = null;
                        if (row.Has("swap"))
                        {
                            DataNode swap = row["swap"];
                            swapped = (Fighter)Arg(world, row["args"][(int)swap["who"].Number()]);
                            loose = swapped.Intent;
                            s_swapped = swapped;
                            s_loose = loose;
                            swapped.Intent = swap["had"].Bool() ? new Intent { Bank = IsUndefined(swap["bank"]) || swap["bank"].IsNull ? (double?)null : SimFiles.Double(swap["bank"]) } : null;
                        }
                        try
                        {
                            result = Invoke(world, name, row["args"]);
                        }
                        finally
                        {
                            if (swapped != null) swapped.Intent = loose;
                            s_swapped = null;
                            s_loose = null;
                        }
                    }
                    catch (NotPortedException e)
                    {
                        Stopped(Stops, "Stops", key, where, e.Message, uncheckedCalls, stopped, listFailures);
                        continue;
                    }
                    catch (HarnessLimit e)
                    {
                        Stopped(Limits, "Limits", key, where, e.Message, uncheckedCalls, stopped, listFailures);
                        continue;
                    }
                    // (Every call is checked: a mismatch is kept and the next call runs, so one run lists them all; the test fails at the end.)
                    try
                    {
                        Result(world, result, row["result"], where + " result");
                        string after = codec.SaveProbe(world, Lifetime.Step).ToJson();
                        string dump = Environment.GetEnvironmentVariable("HACS_A2_DUMP");
                        if (!string.IsNullOrEmpty(dump) && Sha256(after) != row["after"].Text())
                        {
                            Directory.CreateDirectory(dump);
                            File.WriteAllText(Path.Combine(dump, fight + "-" + i + "-" + name + ".json"), after);
                        }
                        Eq(Sha256(after), row["after"].Text(), where + ": the world after it is not the JS's");
                    }
                    catch (Mismatch e)
                    {
                        failures.Add(e.Message);
                        continue;
                    }
                    if (!exact.ContainsKey(name)) order.Add(name);
                    exact[name] = (exact.TryGetValue(name, out int n) ? n : 0) + 1;
                    conclusive++;
                }
            }
            var report = new StringBuilder();
            report.Append("a2: " + calls + " calls on " + texts.Count + " records, " + conclusive + " exact, " + _doubles + " doubles bit-equal; exact by function:");
            for (int k = 0; k < order.Count; k++) report.Append(" " + order[k] + "=" + exact[order[k]]);
            report.Append("; unchecked, each listed (" + uncheckedCalls.Count + "):");
            for (int k = 0; k < uncheckedCalls.Count; k++) report.Append(" " + uncheckedCalls[k]);
            // (An entry stays only while its call stops where it says: one whose call ran past it, or names no call, is taken out.)
            Stale(Stops, "Stops", seen, stopped, listFailures);
            Stale(Limits, "Limits", seen, stopped, listFailures);
            TestContext.WriteLine(report.ToString());
            for (int k = 0; k < failures.Count; k++) TestContext.WriteLine("a2 MISMATCH " + failures[k]);
            for (int k = 0; k < listFailures.Count; k++) TestContext.WriteLine("a2 LIST " + listFailures[k]);
            Assert.That(failures, Is.Empty, failures.Count + " calls differ from the JS");
            Assert.That(listFailures, Is.Empty, listFailures.Count + " calls or entries break the lists of unchecked calls (Stops, Limits)");
            Assert.That(conclusive, Is.GreaterThan(0), "no call was conclusive");
            if (uncheckedCalls.Count > 0) Assert.Inconclusive(uncheckedCalls.Count + " of " + calls + " calls unchecked, each listed: " + string.Join("; ", uncheckedCalls));
        }

        /// <summary>A call that stopped (at a placeholder, or at a limit of this harness): unchecked if its list names it there, else a failure.</summary>
        private static void Stopped(Dictionary<string, string> list, string listName, string key, string where, string message, List<string> uncheckedCalls, HashSet<string> stopped, List<string> listFailures)
        {
            if (!list.TryGetValue(key, out string listed)) listFailures.Add(where + ": stops where no entry of " + listName + " names it: " + message);
            else if (listed != message) listFailures.Add(where + ": stops at \"" + message + "\", not where its entry in " + listName + " says (\"" + listed + "\")");
            else
            {
                uncheckedCalls.Add(key + " [" + listName + ": " + message + "]");
                stopped.Add(key);
            }
        }

        /// <summary>The entries of a list whose call did not stop where it says: it reaches no stop now, or there is no such call.</summary>
        private static void Stale(Dictionary<string, string> list, string listName, HashSet<string> seen, HashSet<string> stopped, List<string> listFailures)
        {
            foreach (KeyValuePair<string, string> entry in list)
            {
                if (!seen.Contains(entry.Key)) listFailures.Add(entry.Key + ": an entry of " + listName + " that names no call of the fixtures");
                else if (!stopped.Contains(entry.Key)) listFailures.Add(entry.Key + ": listed in " + listName + " as stopping at \"" + entry.Value + "\", but it reaches no stop now: take its entry out");
            }
        }
    }
}
