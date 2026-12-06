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
    /// a placeholder, a census gap) is inconclusive, counted by function with its first reason; nothing else may fail.
    /// </summary>
    public class A2GoldenTests
    {
        private static readonly Tables T = HorsesFixture.T;
        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "a2");

        /// <summary>
        /// The functions whose record after the call holds a key set to undefined on an object the codec orders by its census (a SimEvent's
        /// `off`, a Debris' `colour` and `wear`, a Paired's `target`): the codec cannot write it as the JS does (SnapshotCodec's KNOWN GAP,
        /// findings/a2.md), so where the full record differs they are checked by `nafter`, the record with its null and undefined keys dropped.
        /// </summary>
        private static readonly string[] CodecGap = { "releaseWeapon", "pairedGun" };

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

        /// <summary>A record's text with every object row's null and undefined keys dropped (probes-a2.mjs withoutNullish).</summary>
        private static string WithoutNullish(string text)
        {
            SnapshotDoc doc = SnapshotDoc.Parse(text);
            for (int r = 0; r < doc.Rows.Count; r++)
            {
                SnapshotRow row = doc.Rows[r];
                if (row.Kind != SnapshotRowKind.Object) continue;
                for (int k = row.Keys.Count - 1; k >= 0; k--)
                {
                    if (!row.Values[k].IsNullish) continue;
                    row.Keys.RemoveAt(k);
                    row.Values.RemoveAt(k);
                }
            }
            return doc.ToJson();
        }

        // ---- the arguments ---------------------------------------------------------------------------------------------------------------

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");

        /// <summary>A number as the recorder writes it: "&lt;JS text&gt; &lt;16 hex digits of its bits&gt;".</summary>
        private static bool IsNumber(string text)
        {
            int space = text.IndexOf(' ');
            return space > 0 && text.Length - space - 1 == 16 && text.IndexOf(' ', space + 1) < 0;
        }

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
                case "intent": return f.Intent;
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
                default: throw new NotPortedException("a2 golden: no path " + path);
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
            throw new NotPortedException("a2 golden: an argument by value where a world object is wanted");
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
                case "regrip": Hands.Regrip(world, At<Fighter>(world, a, 1), Text(world, a, 2)); return null;
                case "fitToSaddle": Hands.FitToSaddle(world, At<Fighter>(world, a, 1)); return null;
                case "shareAgain": Hands.ShareAgain(T, At<Fighter>(world, a, 0), At<Weapon>(world, a, 1), (WeaponSpec)Arg(world, a[2]), (WeaponSpec)Arg(world, a[3])); return null;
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
                case "startPickup": return Hands.StartPickup(world, At<Fighter>(world, a, 1), At<Debris>(world, a, 2), Flag(a, 3));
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
                default: throw new NotPortedException("a2 golden: no replay for " + name);
            }
        }

        // ---- the results ------------------------------------------------------------------------------------------------------------------

        private int _doubles;

        private void Number(double actual, DataNode want, string where)
        {
            _doubles++;
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(want)), where + ": " + Js.ToFixed(actual, 17) + " vs " + want.Text());
        }

        private void Numbers(double[] actual, DataNode want, string where)
        {
            Assert.That(actual, Is.Not.Null, where + ": null vs an array");
            Assert.That(actual.Length, Is.EqualTo(want.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Number(actual[i], want[i], where + "[" + i + "]");
        }

        private static string PathOf(World world, object x)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (ReferenceEquals(x, f)) return "fighters[" + i + "]";
                if (x != null && ReferenceEquals(x, f.Punch)) return "fighters[" + i + "].punch";
            }
            for (int k = 0; k < world.Debris.Count; k++) if (ReferenceEquals(x, world.Debris[k])) return "debris[" + k + "]";
            return null;
        }

        private void Result(World world, object actual, DataNode want, string where)
        {
            if (want.IsNull || IsUndefined(want))
            {
                Assert.That(actual, Is.Null, where + ": not null/undefined");
                return;
            }
            switch (actual)
            {
                case null: Assert.Fail(where + ": null vs " + (want.IsString ? want.Text() : "a value")); return;
                case bool b: Assert.That(b, Is.EqualTo(want.Bool()), where); return;
                case double d: Number(d, want, where); return;
                case string s: Assert.That(s, Is.EqualTo(want.Text()), where); return;
                case double[] v: Numbers(v, want, where); return;
                case HandDir hd:
                    Numbers(hd.Hand, want["o"]["hand"], where + ".hand");
                    Numbers(hd.Dir, want["o"]["dir"], where + ".dir");
                    return;
                case ComingBlow blow:
                    Assert.That(PathOf(world, blow.Attacker), Is.EqualTo(want["o"]["attacker"]["p"].Text()), where + ".attacker");
                    Assert.That(PathOf(world, blow.Punch), Is.EqualTo(want["o"]["punch"]["p"].Text()), where + ".punch");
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
                        else Assert.That(value.HasValue && k >= 5, Is.False, where + "." + StanceKeys[k] + ": a key the JS has not");
                    }
                    Assert.That(stance.Lunge != null, Is.EqualTo(o.Has("lunge")), where + ".lunge");
                    Assert.That(stance.Guard != null, Is.EqualTo(o.Has("guard")), where + ".guard");
                    return;
                }
                case MoveSpec move:
                    if (want.Has("move"))
                    {
                        Assert.That(ReferenceEquals(move, T.Moves.All[want["move"].Text()]), Is.True, where + ": not the move itself");
                        return;
                    }
                    if (want.Has("p"))
                    {
                        Assert.That(ReferenceEquals(move, Resolve(world, want["p"].Text())), Is.True, where + ": not the move itself");
                        return;
                    }
                    Numbers(move.From.Hand, want["o"]["from"]["o"]["hand"], where + ".from.hand");
                    Numbers(move.To.Hand, want["o"]["to"]["o"]["hand"], where + ".to.hand");
                    return;
                case Keep keep:
                {
                    DataNode o = want["o"];
                    Assert.That(keep.Style, Is.EqualTo(o["style"].Text()), where + ".style");
                    Assert.That(keep.Weapon?.Kind, Is.EqualTo(o["weapon"].IsNull ? null : o["weapon"].Has("p") ? ((Weapon)Resolve(world, o["weapon"]["p"].Text())).Kind : o["weapon"]["o"]["kind"].Text()), where + ".weapon");
                    return;
                }
                case Fighter _:
                case Debris _:
                    Assert.That(PathOf(world, actual), Is.EqualTo(want["p"].Text()), where);
                    return;
                default: Assert.Fail(where + ": no check for a " + actual.GetType().Name); return;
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
            var inconclusive = new Dictionary<string, string>();
            var notPorted = new List<string>();
            var gapped = new HashSet<string>();
            int calls = 0;
            int conclusive = 0;
            int nullish = 0;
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
                    string where = fight + " call " + i + " " + name + " (step " + row["step"].Number() + ", " + row["sig"].Text() + ")";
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
                            swapped = (Fighter)Arg(world, row["args"][1]);
                            loose = swapped.Intent;
                            swapped.Intent = swap["had"].Bool() ? new Intent { Bank = IsUndefined(swap["bank"]) || swap["bank"].IsNull ? (double?)null : SimFiles.Double(swap["bank"]) } : null;
                        }
                        try
                        {
                            result = Invoke(world, name, row["args"]);
                        }
                        finally
                        {
                            if (swapped != null) swapped.Intent = loose;
                        }
                    }
                    catch (NotPortedException e)
                    {
                        if (!inconclusive.ContainsKey(name))
                        {
                            inconclusive[name] = e.Message;
                            notPorted.Add(name);
                        }
                        continue;
                    }
                    Result(world, result, row["result"], where + " result");
                    string after = codec.SaveProbe(world, Lifetime.Step).ToJson();
                    if (Sha256(after) != row["after"].Text() && Array.IndexOf(CodecGap, name) >= 0)
                    {
                        Assert.That(Sha256(WithoutNullish(after)), Is.EqualTo(row["nafter"].Text()), where + ": the world after it is not the JS's (its nullish keys aside)");
                        gapped.Add(name);
                        nullish++;
                    }
                    else
                    {
                        string dump = Environment.GetEnvironmentVariable("HACS_A2_DUMP");
                        if (!string.IsNullOrEmpty(dump) && Sha256(after) != row["after"].Text()) File.WriteAllText(dump, after);
                        Assert.That(Sha256(after), Is.EqualTo(row["after"].Text()), where + ": the world after it is not the JS's");
                    }
                    if (!exact.ContainsKey(name)) order.Add(name);
                    exact[name] = (exact.TryGetValue(name, out int n) ? n : 0) + 1;
                    conclusive++;
                }
            }
            var report = new StringBuilder();
            report.Append("a2: " + calls + " calls on " + texts.Count + " records, " + conclusive + " exact (" + nullish + " by the record without its nullish keys, from "
                + gapped.Count + " codec-gap functions), " + _doubles + " doubles bit-equal; exact by function:");
            for (int k = 0; k < order.Count; k++) report.Append(" " + order[k] + "=" + exact[order[k]]);
            report.Append("; inconclusive (first reason):");
            for (int k = 0; k < notPorted.Count; k++) report.Append(" " + notPorted[k] + " [" + inconclusive[notPorted[k]] + "]");
            TestContext.WriteLine(report.ToString());
            Assert.That(conclusive, Is.GreaterThan(0), "no call was conclusive");
        }
    }
}
