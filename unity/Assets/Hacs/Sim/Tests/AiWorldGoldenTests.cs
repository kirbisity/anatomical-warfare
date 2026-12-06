using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The AI cluster's world-bound functions that C8b part 1 ported (readers, the generator's users, writers) against the JS on real fights
    /// (Tools~/golden/ai-world.mjs -> Tests/Golden/ai-world.json), on ai-readers' five committed probe records, C7.5b's riders at a substep's
    /// horses and C7.5d's Qi Jiguang level (gzipped; its formations). `reads`: each reader on the same
    /// men as the JS, the world unchanged after. `calls`: the generator's users and the writers replayed in the JS's order on the loaded
    /// record: each result, the generator's state before and after the call (world.rng.state), and after each writer the sha256 of the whole
    /// probe record as the codec saves it, which must be the JS's (every touched object, its key order included). EXACT by float64 bits but
    /// for the results the bit-equal count prints (cadenceOf's Math.exp, rideTo's trigonometry are V8's own maths here: also exact).
    /// </summary>
    public class AiWorldGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-world");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");
        private const double Dt = 1.0 / 60;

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

        /// <summary>A committed record's JSON text (a scenario level's is kept gzipped).</summary>
        private static string RecordText(string record)
        {
            string path = Path.Combine(ProbeDir, record);
            if (!record.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllText(path);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>
        /// The writers that set a key to `undefined` (giveUpGuard guardUntil, chokeUp chokeLead, heldTooLong holdingShot) or to null where the
        /// record holds it undefined (enrage hesitant), last in each site's calls: SnapshotCodec saves the first as null when it was loaded with
        /// a value and leaves it out when it was absent, the second as undefined (findings/c8b.md, SnapshotCodec.cs Remember and its KNOWN GAP),
        /// so where the full record differs their rows are checked by `nsha`: the same record with every object row's null and undefined keys
        /// dropped. Everything else of the record (and the result and generator) is exact.
        /// </summary>
        private static readonly string[] CodecGap = { "enrage", "chokeUp", "heldTooLong", "giveUpGuard" };

        /// <summary>A record's text with every object row's null and undefined keys dropped (ai-world.mjs withoutNullish).</summary>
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

        private int _doubles;
        private int _bitEqual;

        private void Number(double actual, DataNode expected, string where)
        {
            _doubles++;
            long want = SimFiles.Bits(expected);
            if (SimFiles.Canonical(actual) == want)
            {
                _bitEqual++;
                return;
            }
            Assert.Fail(where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        private static bool IsUndefined(DataNode node) => node.IsObject && node.Has("u");

        /// <summary>A result against the JS's encoding (run in ai-world.mjs: f64 numbers, {f: id}, {strategy: key}, {o: [[key, value]...]}, {u: 0}).</summary>
        private void Same(object value, DataNode r, string where)
        {
            switch (value)
            {
                case null: Assert.That(r.IsNull || IsUndefined(r), Is.True, where + ": null"); break;
                case double d: Number(d, r, where); break;
                case int n: Number(n, r, where); break;
                case bool b: Assert.That(b, Is.EqualTo(r.Bool()), where); break;
                case string s: Assert.That(s, Is.EqualTo(r.Text()), where); break;
                case Fighter f: Assert.That(r.IsObject && r.Has("f") ? r["f"].Number() : double.NaN, Is.EqualTo(f.Id), where + ": the man"); break;
                case StrategySpec plan: Assert.That(T.Moves.Strategies[r["strategy"].Text()], Is.SameAs(plan), where + ": the plan"); break;
                case double[] list: SameList(list, r, where); break;
                case List<double> list: SameList(list.ToArray(), r, where); break;
                case List<string> texts:
                    Assert.That(texts.Count, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < texts.Count; i++) Assert.That(texts[i], Is.EqualTo(r[i].Text()), where + "[" + i + "]");
                    break;
                case object[] items:
                    Assert.That(items.Length, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < items.Length; i++) Same(items[i], r[i], where + "[" + i + "]");
                    break;
                case KeyValuePair<string, object>[] pairs:
                    DataNode o = r["o"];
                    Assert.That(pairs.Length, Is.EqualTo(o.Count), where + ": its keys");
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        Assert.That(pairs[i].Key, Is.EqualTo(o[i][0].Text()), where + ": key " + i);
                        Same(pairs[i].Value, o[i][1], where + "." + pairs[i].Key);
                    }
                    break;
                default: Assert.Fail(where + ": a " + value.GetType().Name); break;
            }
        }

        private void SameList(double[] list, DataNode r, string where)
        {
            Assert.That(list.Length, Is.EqualTo(r.Count), where + ": its length");
            for (int i = 0; i < list.Length; i++) Number(list[i], r[i], where + "[" + i + "]");
        }

        private static KeyValuePair<string, object> Pair(string key, object value) => new KeyValuePair<string, object>(key, value);

        // ---- the arguments ------------------------------------------------------------------------------------------------------------

        private sealed class Site
        {
            public World World;
            public OrderedMap<string, Ride> NewRides = new OrderedMap<string, Ride>();
        }

        private static Fighter Man(World world, DataNode a) => a.IsNull ? null : world.Fighters[(int)a["f"].Number()];

        private static double Num(DataNode a) => SimFiles.Double(a);

        private static double[] Vec(DataNode a)
        {
            DataNode v = a["v"];
            var list = new double[v.Count];
            for (int i = 0; i < v.Count; i++) list[i] = SimFiles.Double(v[i]);
            return list;
        }

        private static List<Fighter> Side(World world, string corner)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) men.Add(world.Fighters[i]);
            return men;
        }

        private static Formation FormationOf(World world, DataNode a) => a.IsObject && a["formation"].IsString && world.Formations != null && world.Formations.TryGetValue(a["formation"].Text(), out Formation form) ? form : null;

        private static List<Fighter> Members(World world, string corner)
        {
            Formation form = world.Formations[corner];
            var men = new List<Fighter>();
            for (int i = 0; i < form.Members.Length; i++) men.Add(world.Fighters[(int)form.Members[i]]);
            return men;
        }

        private static Finisher State(World world, DataNode s)
        {
            var state = new Finisher { Phase = s.Has("phase") ? s["phase"].Text() : null, Standing = s.Has("standing") && s["standing"].Bool(), Started = s.Has("started") ? Num(s["started"]) : double.NaN };
            if (s.Has("tries")) state.Tries = Num(s["tries"]);
            if (s.Has("thrustAt") && !s["thrustAt"].IsNull) state.ThrustAt = Num(s["thrustAt"]);
            if (s.Has("mode")) state.Mode = s["mode"].Text();
            if (s.Has("entry")) state.Entry = new Entry { Zone = s["entry"]["zone"].Text() };
            return state;
        }

        private static Ride RideOf(Site site, DataNode a)
        {
            if (a.Has("ride")) return site.World.Fighters[(int)a["ride"].Number()].Ride;
            return new Ride();
        }

        /// <summary>One call, as ai-world.mjs makes it (its name, its tagged arguments); a void call returns null.</summary>
        private static object Invoke(Site site, string fn, DataNode a)
        {
            World world = site.World;
            Tables t = world.Tables;
            switch (fn)
            {
                // ai.js readers
                case "doctrineMiddle": return AiFns.DoctrineMiddle(Side(world, a[0]["side"].Text()));
                case "fallenSeen":
                {
                    string corner = a[0]["fallen"].Text();
                    Side side = null;
                    if (world.Sides != null) world.Sides.TryGetValue(corner, out side);
                    return AiFns.FallenSeen(D, world, side?.Fallen, Vec(a[1]));
                }
                case "menAround": return AiFns.MenAround(D, world, null, Num(a[1]), Num(a[2]), Num(a[3]));
                case "thinkSlot": return AiFns.ThinkSlot(world, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "owedBeforeSlot": return AiFns.OwedBeforeSlot(world, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "nearestTo":
                {
                    var others = new List<Fighter>();
                    int but = (int)a[0]["others"].Number();
                    for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Id != but) others.Add(world.Fighters[i]);
                    return AiFns.NearestTo(others, Vec(a[1]));
                }
                case "strayFromLeader": return AiFns.StrayFromLeader(D, world, Man(world, a[0]), Vec(a[1]));
                case "fromMyLeader": return AiFns.FromMyLeader(world, Man(world, a[0]), Man(world, a[1]));
                case "leavesHeld": return AiFns.LeavesHeld(D, world, Man(world, a[0]), Man(world, a[1]));
                case "shootsAt": return AiFns.ShootsAt(t, Man(world, a[0]));
                case "outreached": return AiFns.Outreached(D, Man(world, a[0]), Man(world, a[1]));
                case "comradeWentIn": return AiFns.ComradeWentIn(D, world, Man(world, a[0]));
                case "headReach": return AiFns.HeadReach(t, Man(world, a[0]), Man(world, a[1]));
                case "wayBlocked": return AiFns.WayBlocked(world, Man(world, a[0]), Vec(a[1]), Num(a[2]), Num(a[3]), Num(a[4]));
                case "knotWeight": return AiFns.KnotWeight(D, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "strangeness": return AiFns.Strangeness(D, t, world.Memo, Man(world, a[0]), a[1].Text());
                case "volleyFear": return AiFns.VolleyFear(world, Man(world, a[0]));
                case "followRate": return AiFns.FollowRate(D, world, Man(world, a[0]));
                case "room": return AiFns.Room(world, Vec(a[0]));
                case "crawlTarget": return AiFns.CrawlTarget(D, world, Vec(a[0]), Vec(a[1]), a[2].Bool());
                case "pushCost": return AiFns.PushCost(t, Man(world, a[0]), Num(a[1]));
                case "holdsFire": return AiFns.HoldsFire(D, Man(world, a[0]), FormationOf(world, a[1]), Num(a[2]));
                // command.js readers
                case "enemyLine":
                {
                    List<Fighter> line = CommandFns.EnemyLine(world, a[0].Text());
                    var ids = new double[line.Count];
                    for (int i = 0; i < line.Count; i++) ids[i] = line[i].Id;
                    return ids;
                }
                case "commandAt": return CommandFns.CommandAt(Man(world, a[0]));
                case "wayToEnemy": return CommandFns.WayToEnemy(world, a[0].Text(), Vec(a[1]));
                case "shutBehind": return CommandFns.ShutBehind(D, world, Vec(a[0]), Vec(a[1]));
                case "inStateToHear": return CommandFns.InStateToHear(Man(world, a[0]));
                case "withinReach": return a.Count > 2 ? CommandFns.WithinReach(D, Man(world, a[0]), Man(world, a[1]), Num(a[2])) : CommandFns.WithinReach(D, Man(world, a[0]), Man(world, a[1]));
                // formation.js readers
                case "shoots": return FormationFns.Shoots(Man(world, a[0]));
                case "shotRanks": return FormationFns.ShotRanks(D, world, FormationOf(world, a[0]));
                case "walkingGap": return FormationFns.WalkingGap(world, a[0].Text(), FormationOf(world, a[1]), Num(a[2]));
                case "slotAt": return FormationFns.SlotAt(FormationOf(world, a[0]), Man(world, a[1]).Slot);
                case "ringOf": return FormationFns.RingOf(FormationOf(world, a[0]), Man(world, a[1]).Slot);
                case "volleyCalled": return FormationFns.VolleyCalled(D, world, FormationOf(world, a[0]), Man(world, a[1]));
                case "behindInFile": return FormationFns.BehindInFile(D, Members(world, a[0]["members"].Text()), Man(world, a[1]).Slot);
                case "aheadInFile": return FormationFns.AheadInFile(D, Members(world, a[0]["members"].Text()), Man(world, a[1]).Slot);
                case "aheadOfSlot": return FormationFns.AheadOfSlot(Man(world, a[0]), FormationOf(world, a[1]));
                case "fromSlot": return FormationFns.FromSlot(Man(world, a[0]), FormationOf(world, a[1]), Man(world, a[2]));
                // finisher.js readers
                case "within": return FinisherFns.Within(Man(world, a[0]), Man(world, a[1]), Num(a[2]));
                case "homeSince": return FinisherFns.HomeSince(world, Man(world, a[0]), Man(world, a[1]), Num(a[2]));
                case "struckSince": return FinisherFns.StruckSince(world, Man(world, a[0]), Num(a[1]));
                case "executionProfile":
                {
                    ExecutionProfile p = FinisherFns.ExecutionProfileOf(D, Man(world, a[0]), State(world, a[1]["state"]));
                    if (p == null) return null;
                    if (p.Body.HasValue) return new[] { Pair("body", p.Body.Value), Pair("lean", p.Lean), Pair("depth", p.Depth), Pair("blunt", p.Blunt), Pair("gap", p.Gap), Pair("drive", p.Drive.Value), Pair("zone", p.Zone) };
                    return new[] { Pair("gap", p.Gap), Pair("zone", p.Zone), Pair("blunt", p.Blunt), Pair("lean", p.Lean), Pair("depth", p.Depth) };
                }
                case "brokenOff": return FinisherFns.BrokenOff(D, world, Man(world, a[0]), State(world, a[1]["state"]), Man(world, a[2]));
                // riding.js readers
                case "groundVelocity": return RidingFns.GroundVelocity(Man(world, a[0]));
                case "swordSide": return RidingFns.SwordSide(Man(world, a[0]));
                case "markZone": return RidingFns.MarkZone(Man(world, a[0]), Man(world, a[1]));
                case "wheelPace": return RidingFns.WheelPace(D, t, world.Fighters[(int)a[0]["horse"].Number()].Mount, Num(a[1]));
                case "chargePace": return RidingFns.ChargePace(D, world.Fighters[(int)a[0]["horse"].Number()].Mount, Num(a[1]));
                // doctrine.js, battlegeneral.js readers
                case "laneClear": return DoctrineFns.LaneClear(D, world, Man(world, a[0]), Vec(a[1]), Man(world, a[2]));
                case "inHedge": return DoctrineFns.InHedge(world, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "packedAbout": return DoctrineFns.PackedAbout(world, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "nearestFoe": return DoctrineFns.NearestFoe(world, Man(world, a[0]));
                case "footNear": return DoctrineFns.FootNear(world, Man(world, a[0]), Man(world, a[1]), Num(a[2]));
                case "freshName": return BattleGeneralFns.FreshName(world, a[0].IsNull ? null : a[0].Text());
                // the generator's users
                case "pickDefence":
                    return AiFns.PickDefence(D, t.Moves.Styles[a[0]["style"].Text()], world.Fighters[(int)a[1]["punch"].Number()].Punch, world.Rng, Num(a[2]), a[3].Bool(), a[4].Bool(), Num(a[5]));
                case "restAfterAttack": return AiFns.RestAfterAttack(D, Man(world, a[0]), t.Moves.Styles[a[1]["style"].Text()], world.Rng);
                case "breaks": return AiFns.Breaks(D, world, Man(world, a[0]), Num(a[1]), Num(a[2]));
                case "followsRunners": return AiFns.FollowsRunners(D, world, Man(world, a[0]), Num(a[1]));
                case "waitsOnPoint": return AiFns.WaitsOnPoint(D, world, Man(world, a[0]), Man(world, a[1]), world.Fighters[(int)a[2]["cadence"].Number()].AiCadence);
                case "grantsQuarter": return AiFns.GrantsQuarter(D, world, a[0].Text(), Man(world, a[1]));
                case "drawPass":
                {
                    Ride ride = RideOf(site, a[0]);
                    RidingFns.DrawPass(D, world, ride, Num(a[1]));
                    return new[] { ride.Plan.Aim, ride.Plan.Side, ride.Plan.Pace, ride.HoldUntil };
                }
                case "chooseStrategy": return AiFns.ChooseStrategy(D, world, Man(world, a[0]), Man(world, a[1]), Num(a[2]));
                case "switchMix": AiFns.SwitchMix(D, world, Man(world, a[0]), Num(a[1])); return null;
                case "cadenceOf":
                {
                    CadenceRates c = AiFns.CadenceOf(D, world, Man(world, a[0]), t.Moves.Styles[a[1]["style"].Text()], t.Moves.Strategies[a[2]["strategy"].Text()], Num(a[3]));
                    return new[] { Pair("work", c.Work), Pair("move", c.Move), Pair("burst", c.Burst), Pair("mobility", c.Mobility), Pair("opening", c.Opening), Pair("nerve", c.Nerve) };
                }
                // the writers
                case "recordStartPlaces": CommandFns.RecordStartPlaces(world); return null;
                case "startPlaces":
                {
                    OrderedMap<string, double[]> places = CommandFns.StartPlaces(world, Man(world, a[0]), Vec(a[1]), Side(world, a[2]["side"].Text()));
                    var entries = new List<object>();
                    foreach (KeyValuePair<string, double[]> entry in places) entries.Add(new object[] { entry.Key, entry.Value }); // js-for-of (Object.entries)
                    return entries.ToArray();
                }
                case "keepFearMap":
                {
                    FearMap map = FearMapFns.KeepFearMap(D, world, D.Ai.Ai.Standing, (f) => f.Stamina, (f) => f.State == "up");
                    return map == null ? null : new object[] { map.Corners.ToArray(), map.OriginX, map.OriginZ, map.Nx, map.Nz, map.Cell };
                }
                case "nearestOnMap":
                {
                    MapNearest near = FearMapFns.NearestOnMap(world, world.FearMap.Map, a[1].Text(), Num(a[2]), Num(a[3]), (f) => f.State == "up");
                    return near == null ? null : new[] { Pair("who", (double)near.Who), Pair("apart", near.Apart) };
                }
                case "slotsMiddle":
                {
                    string corner = a[0]["formation"].Text();
                    List<Fighter> members = Members(world, corner);
                    var standing = new List<Fighter>();
                    for (int i = 0; i < members.Count; i++) if (members[i].State != "out") standing.Add(members[i]);
                    SlotsMiddleOf m = FormationFns.SlotsMiddle(FormationOf(world, a[0]), standing);
                    return new[] { Pair("at", m.At), Pair("ring", m.Ring), Pair("radius", m.Radius) };
                }
                case "volleyDue": return FormationFns.VolleyDue(D, world, FormationOf(world, a[0]), Man(world, a[1]));
                case "walkToSlot": return FormationFns.WalkToSlot(D, Man(world, a[0]), FormationOf(world, a[1]), Man(world, a[2]));
                case "fallIn": FormationFns.FallIn(world, Man(world, a[0]), FormationOf(world, a[1])); return null;
                case "retireShooters": FormationFns.RetireShooters(D, Members(world, a[0]["members"].Text()), FormationOf(world, a[1])); return null;
                case "relieveWounded": FormationFns.RelieveWounded(D, world, Members(world, a[0]["members"].Text()), (m) => AiFns.HurtShare(D, t, m)); return null;
                case "relieveSpent": FormationFns.RelieveSpent(D, world, Members(world, a[0]["members"].Text()), (m) => AiFns.HurtShare(D, t, m)); return null;
                case "closeRanks": FormationFns.CloseRanks(D, world, Members(world, a[0]["members"].Text())); return null;
                case "relieveShooters": FormationFns.RelieveShooters(D, world, Members(world, a[0]["members"].Text()), FormationOf(world, a[1])); return null;
                case "swapSlots": FormationFns.SwapSlots(Man(world, a[0]), Man(world, a[1])); return null;
                case "appointGeneral": AiFns.AppointGeneral(world, world.Generals[a[0]["general"].Text()], Man(world, a[1]), a[2].Text()); return null;
                case "feel": AiFns.Feel(world, Man(world, a[0]), world.Events[(int)a[1]["e"].Number()]); return null;
                case "surge": AiFns.Surge(D, t, Man(world, a[0]), world.Events[(int)a[1]["e"].Number()]); return null;
                case "keepElbowRoom": AiFns.KeepElbowRoom(D, world, Man(world, a[0])); return null;
                case "chokeUp": AiFns.ChokeUp(D, t, Man(world, a[0]), Man(world, a[1]), Num(a[2])); return null;
                case "leanForLane": AiFns.LeanForLane(D, Man(world, a[0]), a[1]["blocked"].Number(), Num(a[2])); return null;
                case "heldTooLong": return AiFns.HeldTooLong(D, world, Man(world, a[0]), a[1].IsNull ? null : a[1].Text());
                case "timedBeat": AiFns.TimedBeat(world, Man(world, a[0])); return null;
                case "breakOff": AiFns.BreakOff(D, Man(world, a[0]), world.Fighters[(int)a[1]["punch"].Number()].Punch); return null;
                case "goToPlace": CommandFns.GoToPlace(D, Man(world, a[0]), Vec(a[1]), Man(world, a[2])); return null;
                case "keepPatience": return RidingFns.KeepPatience(D, world, Man(world, a[0]), RideOf(site, a[1]));
                case "roundOwnFoot": return RidingFns.RoundOwnFoot(D, world, Man(world, a[0]), Vec(a[1]), Vec(a[2]));
                case "rideTo": DoctrineFns.RideTo(world, Man(world, a[0]), Vec(a[1]), Num(a[2]), a[3].IsNull ? null : Vec(a[3])); return null;
                case "holdWing": RidingFns.HoldWing(Man(world, a[0]), Num(a[1])); return null;
                case "pinWeightOn": FinisherFns.PinWeightOn(D, Man(world, a[0])); return null;
                case "logFinisher":
                {
                    var effects = new List<string>();
                    for (int i = 0; i < a[3].Count; i++) effects.Add(a[3][i].Text());
                    FinisherFns.LogFinisher(world, Man(world, a[0]), a[1].Text(), Man(world, a[2]), effects);
                    return null;
                }
                case "giveUpGuard": AiFns.GiveUpGuard(Man(world, a[0])); return null;
                case "enrage": AiFns.Enrage(D, world, Man(world, a[0]), Man(world, a[1])); return null;
                case "comeBack": AiFns.ComeBack(D, world, Man(world, a[0])); return null;
                case "standStill": AiFns.StandStill(Man(world, a[0])); return null;
                case "leaveField": AiFns.LeaveField(world, Man(world, a[0]), a[1].Text()); return null;
                default: throw new InvalidOperationException("ai-world: no call " + fn);
            }
        }

        private void Check(Site site, DataNode row, string where)
        {
            string fn = row["fn"].Text();
            if (row.Has("threw"))
            {
                Assert.Catch(() => Invoke(site, fn, row["a"]), where + ": the JS threw " + row["threw"].Text());
                return;
            }
            Same(Invoke(site, fn, row["a"]), row["r"], where);
        }

        [Test]
        [Timeout(3600000)]   // (Unity's Mono takes about 23-29 minutes, most of it hashing the whole record after each writer call; .NET about 4.5)
        public void ReadersGeneratorUsersAndWritersOnSevenRealFights()
        {
            DataNode sites = Golden["sites"];
            Assert.That(sites.Count, Is.EqualTo(7));
            int reads = 0;
            int calls = 0;
            int hashed = 0;
            int nullish = 0;
            var seen = new OrderedSet<string>();
            var gapped = new OrderedSet<string>();
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode golden = sites[s];
                string text = RecordText(golden["record"].Text());
                Lifetime from = golden.Has("substep") ? Lifetime.Substep : Lifetime.Step;
                Assert.That(Sha256(text), Is.EqualTo(golden["sha"].Text()), golden["record"].Text() + ": not the record the golden was made on (rerun ai-world.mjs)");
                var codec = new SnapshotCodec(T);
                var site = new Site { World = codec.LoadProbe(SnapshotDoc.Parse(text)) };
                World world = site.World;
                string fight = golden["fight"].Text();
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": the record does not round-trip as the JS wrote it");
                DataNode rows = golden["reads"];
                for (int i = 0; i < rows.Count; i++)
                {
                    seen.Add(rows[i]["fn"].Text());
                    Check(site, rows[i], fight + " read " + i + " " + rows[i]["fn"].Text());
                    reads++;
                }
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": a reader wrote to the world");
                rows = golden["calls"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    string where = fight + " call " + i + " " + row["fn"].Text();
                    seen.Add(row["fn"].Text());
                    Assert.That((double)world.Rng.State, Is.EqualTo(row["rb"].Number()), where + ": the generator before");
                    Check(site, row, where);
                    Assert.That((double)world.Rng.State, Is.EqualTo(row["ra"].Number()), where + ": the generator after");
                    if (row.Has("sha"))
                    {
                        string after = codec.SaveProbe(world, from).ToJson();
                        // (HACS_AI_WORLD_DUMP=<file> writes the first differing record, to diff with ai-world.mjs's AI_WORLD_DUMP.)
                        string dump = Environment.GetEnvironmentVariable("HACS_AI_WORLD_DUMP");
                        if (!string.IsNullOrEmpty(dump) && Sha256(after) != row["sha"].Text()) File.WriteAllText(dump, after);
                        if (Sha256(after) != row["sha"].Text() && Array.IndexOf(CodecGap, row["fn"].Text()) >= 0)
                        {
                            // (The codec cannot yet save a key set to undefined as the JS does: the record with its nullish keys dropped.)
                            Assert.That(Sha256(WithoutNullish(after)), Is.EqualTo(row["nsha"].Text()), where + ": the world after it is not the JS's (its nullish keys aside)");
                            gapped.Add(row["fn"].Text());
                            nullish++;
                        }
                        else Assert.That(Sha256(after), Is.EqualTo(row["sha"].Text()), where + ": the world after it is not the JS's");
                        hashed++;
                    }
                    calls++;
                }
            }
            for (int g = 0; g < CodecGap.Length; g++)
                Assert.That(gapped.Contains(CodecGap[g]), Is.True, CodecGap[g] + " is listed in CodecGap but every record after it matched in full: drop it from the list (and ai-world.mjs's)");
            TestContext.WriteLine("ai-world: " + reads + " reads, " + calls + " calls (" + hashed + " worlds hashed: " + (hashed - nullish) + " by the full record, " + nullish
                + " by the record without its nullish keys, from the " + gapped.Count + " codec-gap writers), " + seen.Count + " functions; " + _bitEqual + " of " + _doubles
                + " doubles bit-equal");
        }
    }
}
