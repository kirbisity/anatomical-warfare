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
    /// The AI cluster's functions that C8b part 2's census rerun found free (scratchpad c8b2/FREE.md) against the JS on real fights
    /// (Tools~/golden/ai-think.mjs -> Tests/Golden/ai-think.json), on ai-world's seven committed probe records. `reads`: each function on the
    /// same men as the JS, its result EXACT by float64 bits; the world unchanged after (the record saved again has the JS's sha256), so
    /// perceptionOf.s calls with a man played (world.perceiver set for the call, then put back) leave it as they found it.
    /// </summary>
    public class AiThinkGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-think");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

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

        private static string RecordText(string record)
        {
            string path = Path.Combine(ProbeDir, record);
            if (!record.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllText(path);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private int _doubles;
        private int _bitEqual;

        private void Number(double actual, DataNode expected, string where)
        {
            _doubles++;
            if (SimFiles.Canonical(actual) == SimFiles.Bits(expected))
            {
                _bitEqual++;
                return;
            }
            Assert.Fail(where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        /// <summary>A result against the JS's encoding (ai-think.mjs enc: f64 numbers, {f: id}, {o: [[key, value]...]}, {u: 0}).</summary>
        private void Same(object value, DataNode r, string where)
        {
            switch (value)
            {
                case null: Assert.That(r.IsNull || (r.IsObject && r.Has("u")), Is.True, where + ": null or undefined, the JS " + r.ToString()); break;
                case double d: Number(d, r, where); break;
                case bool b: Assert.That(b, Is.EqualTo(r.Bool()), where); break;
                case string text: Assert.That(r.IsNull ? null : r.Text(), Is.EqualTo(text), where); break;
                case Fighter man: Assert.That(r.IsObject && r.Has("f") && r["f"].Number() == man.Id, Is.True, where + ": the man " + man.Id + ", the JS " + r.ToString()); break;
                case double[] list:
                    Assert.That(list.Length, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < list.Length; i++) Number(list[i], r[i], where + "[" + i + "]");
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

        private static KeyValuePair<string, object> Pair(string key, object value) => new KeyValuePair<string, object>(key, value);

        /// <summary>perceptionOf's result as the golden spreads it (`engaged` a list in the Set's order).</summary>
        private static object Spread(Perception view)
        {
            if (view == null) return null;
            var engaged = new List<object>();
            foreach (double? id in view.Engaged) engaged.Add(id == null ? null : (object)id.Value);   // js-for-of
            return new[] { Pair("id", view.Id), Pair("at", view.At), Pair("eye", view.Eye), Pair("ahead", view.Ahead), Pair("cos", view.Cos), Pair("engaged", engaged.ToArray()) };
        }

        private static Fighter Man(World world, DataNode a) => a.IsNull ? null : world.Fighters[(int)a["f"].Number()];

        private static double[] Doubles(DataNode a)
        {
            var list = new double[a.Count];
            for (int i = 0; i < a.Count; i++) list[i] = SimFiles.Double(a[i]);
            return list;
        }

        private static OrderedSet<double> Ids(DataNode a)
        {
            var ids = new OrderedSet<double>();
            for (int i = 0; i < a.Count; i++) ids.Add(a[i].Number());
            return ids;
        }

        /// <summary>
        /// A writer of ai-think.mjs's `calls`, on the world as the calls before it left it. teamSpacing and wayRound are writers: their
        /// crowdgrid.js crowdNear leaves its list in the live grid's `found`, which the probe record holds.
        /// </summary>
        private static object Write(World world, string fn, DataNode a)
        {
            switch (fn)
            {
                case "teamSpacing": return Spread(AiFns.TeamSpacingOf(D, world, Man(world, a[0]), Man(world, a[1]), a[2].IsNull ? (double?)null : SimFiles.Double(a[2])));
                case "wayRound": return AiFns.WayRound(world, Man(world, a[0]), Man(world, a[1]), Doubles(a[2]));
                case "sideDoctrine": return DoctrineFns.SideDoctrine(D, world, a[0].Text());
                case "keepCommanders": BattleGeneralFns.KeepCommanders(world); return null;
                case "keepGenerals": AiFns.KeepGenerals(D, world, Ids(a[0]["players"])); return null;
                case "keepLeaders": AiFns.KeepLeaders(D, world); return null;
                case "keepSides":
                    // (`{ sides: 'fresh' }`: world.sides emptied first, `world.sides = {}`, so the sides are made afresh.)
                    if (a.Count > 0 && a[0].Has("sides")) world.Sides = new OrderedMap<string, Side>(jsObjectKeys: true);
                    AiFns.KeepSides(D, world);
                    return null;
                case "springAmbush": AiFns.SpringAmbush(D, world); return null;
                // C8b6: the rest of the preamble, each with ai-think.mjs's state variant first (`{ shockCursor: 0 }`, `{ braceLooked: 'none' }`
                // deleted, `{ review: 'due' }` on every formation, `{ openingHoldUntil: 'none' }` deleted).
                case "keepShock":
                    if (a.Count > 1 && a[1].Has("shockCursor"))
                    {
                        world.ShockCursor = 0;
                        world.JsSet("shockCursor");
                    }
                    AiFns.KeepShock(D, world, SimFiles.Double(a[0]));
                    return null;
                case "keepBraces":
                    if (a.Count > 1 && a[1].Has("braceLooked"))
                    {
                        world.BraceLooked = null;
                        world.JsDelete("braceLooked");
                    }
                    AiFns.KeepBraces(D, world, Ids(a[0]["players"]));
                    return null;
                case "moveFormations":
                    if (a.Count > 1 && a[1].Has("review") && world.Formations != null)
                        foreach (var pair in world.Formations) pair.Value.Review = 0;   // js-for-of
                    FormationFns.MoveFormations(D, world, SimFiles.Double(a[0]), f => AiFns.HurtShare(D, world.Tables, f));
                    return null;
                case "moveWings": FormationFns.MoveWings(D, world, SimFiles.Double(a[0])); return null;
                case "keepOrders":
                    if (a.Count > 1 && a[1].Has("openingHoldUntil"))
                    {
                        world.OpeningHoldUntil = null;
                        world.JsDelete("openingHoldUntil");
                    }
                    CommandFns.KeepOrders(D, world, SimFiles.Double(a[0]));
                    return null;
                case "keepDoctrine": DoctrineFns.KeepDoctrine(D, world); return null;
                case "takeUpStandard": return AiFns.TakeUpStandard(D, world, Man(world, a[0]));
                case "roundFallen": AiFns.RoundFallen(world, Man(world, a[0])); return null;
                case "keepPlace": AiFns.KeepPlace(D, world, Man(world, a[0])); return null;
                default: throw new InvalidOperationException("ai-think: no writer " + fn);
            }
        }

        /// <summary>teamSpacing's result as the JS object, its keys in the source's order.</summary>
        private static object Spread(TeamSpacing s) =>
            new[] { Pair("strafe", s.Strafe), Pair("blocked", s.Blocked), Pair("kickRoom", s.KickRoom), Pair("leanOn", s.LeanOn) };

        /// <summary>
        /// perceptionOf with the man `perceiver` played (world.perceiver set for the call, then put back as it was), or as the world is.
        /// With `punch: { target: null }`, his stroke is one at nobody for the call (ai-think.mjs strokeAtNobody), then put back.
        /// </summary>
        private static Perception PerceivedAs(World world, DataNode a)
        {
            if (a["perceiver"].IsNull) return AiFns.PerceptionOf(D, world);
            // (world.perceiver, the harness's own write, which the source's step never makes, goes to its storage field: its setter would log a key absent
            // from the record and leave it there, null, when put back (A5a-null-2b, DECISION-SETTER-LOG: C#-only writes stay silent).)
            double? before = world.StoredPerceiver;
            world.StoredPerceiver = a["perceiver"].Number();
            Fighter man = world.Fighters[(int)a["perceiver"].Number()];
            Punch stroke = man.Punch;
            if (a.Has("punch"))
            {
                Assert.That(a["punch"]["target"].IsNull, Is.True, "ai-think.mjs strokeAtNobody's stroke has a null target");
                man.Punch = new Punch { Target = null };
            }
            try
            {
                return AiFns.PerceptionOf(D, world);
            }
            finally
            {
                world.StoredPerceiver = before;
                man.Punch = stroke;
            }
        }

        private static OrderedMap<double, double> Crowds(DataNode a)
        {
            var crowds = new OrderedMap<double, double>();
            DataNode list = a["crowds"];
            for (int i = 0; i < list.Count; i++) crowds[list[i][0].Number()] = SimFiles.Double(list[i][1]);
            return crowds;
        }

        private static object Invoke(World world, string fn, DataNode a)
        {
            switch (fn)
            {
                case "perceptionOf": return Spread(PerceivedAs(world, a[0]));
                case "perceivedBy": return AiFns.PerceivedBy(D, a[0]["perceiver"].IsNull ? null : PerceivedAs(world, a[0]), Man(world, a[1]));
                case "pursuedByOthers": return AiFns.PursuedByOthers(D, world, Man(world, a[0]), Man(world, a[1]), Crowds(a[2]));
                case "brokenArms": return AiFns.BrokenArms(world.Tables, Man(world, a[0]));
                case "horseFailing": return AiFns.HorseFailing(D, world.Tables, world.Fighters[(int)a[0]["horse"].Number()].Mount);
                case "battleField": return AiFns.BattleField(D, world, Man(world, a[0]));
                case "outOfLine": return AiFns.OutOfLine(Man(world, a[0]));
                case "inSight": return AiFns.InSight(world.Tables, Man(world, a[0]), Man(world, a[1]));
                case "heldByMyBrush": return AiFns.HeldByMyBrush(D, world, Man(world, a[0]));
                case "uphillStrafe": return AiFns.UphillStrafe(D, Man(world, a[0]), Man(world, a[1]));
                case "lineBlocked": return AiFns.LineBlocked(D, world, Man(world, a[0]), Man(world, a[1]), SimFiles.Double(a[2]));
                case "waitingTurn": return AiFns.WaitingTurn(D, world, Man(world, a[0]), Man(world, a[1]));
                case "strengthOf": return AiFns.StrengthOf(D, world.Tables, Man(world, a[0]));
                case "stillFighting": return AiFns.StillFighting(Man(world, a[0]));
                case "strengthNow": return AiFns.StrengthNow(D, world.Tables, Man(world, a[0]));
                case "fallenFromCommand": return AiFns.FallenFromCommand(Man(world, a[0]));
                case "isCommander": return BattleGeneralFns.IsCommander(world, Man(world, a[0]));
                case "doctrineOfInputs":
                {
                    Fighter man = world.Fighters[(int)a[0]["inputs"].Number()];
                    return DoctrineFns.DoctrineOfInputs(man.Body?.Inputs ?? DoctrineFns.FighterInputsOf(man));
                }
                case "successorOf": return AiFns.SuccessorOf(D, world, a[0].Text(), Doubles(a[1]), a[2].IsNull ? null : Ids(a[2]["passed"]));
                case "generalOf": return AiFns.GeneralOf(world, a[0].Text());
                case "swingFouled": return AiFns.SwingFouled(world, Man(world, a[0]), world.Tables.Moves.All[a[1]["move"].Text()], Man(world, a[2]));
                // C8b6's readers (standingOf outside a think: no headcount, it counts).
                case "guardingAgainst": return AiFns.GuardingAgainst(world, Man(world, a[0]));
                case "generalFear": return AiFns.GeneralFear(D, world, Man(world, a[0]));
                case "generalCharging": return AiFns.GeneralCharging(world, Man(world, a[0]));
                case "keepByGeneral": return AiFns.KeepByGeneral(D, world, Man(world, a[0]));
                case "rageTarget": return AiFns.RageTarget(D, world, Man(world, a[0]));
                case "shockFear": return AiFns.ShockFear(D, world, Man(world, a[0]));
                case "knowsNoFear": return AiFns.KnowsNoFear(D, world, Man(world, a[0]));
                case "relentless": return AiFns.Relentless(D, world.Tables, Man(world, a[0]));
                case "standingOf": return AiFns.StandingOf(world, a[0].Text());
                default: throw new InvalidOperationException("ai-think: no call " + fn);
            }
        }

        /// <summary>
        /// ai.js:896 thinkAll whole, inside the crowd grid (World an ICrowdWorld), the end state of this test's ratchet (the lead's ruling on
        /// B5's finding, FIX-M16): since B5's riders every ai-think site thinks whole, so on Sarhu's 60 at step 600 (riders and men on foot,
        /// taken inside a step) the think runs to its end with no placeholder reached, and what it did there (the crowd grid live, fieldSeen) is
        /// undone on the way out: fieldSeen is null again, and the crowd grid live before (the record's step grid) is live again. (The think's
        /// grids, ai.js nearGrid and sightGrid and crowdgrid.js's 'think' grid, are filled and stay filled, as the JS's do: they are in the
        /// record, so it is not the record before.) Inside the think, where no exception stops it now: thinkAll is seeingField over thinkEach
        /// (ai.js:896-907, Think.ThinkAll); the same think on a twin of the record looks at the crowd grid and fieldSeen as thinkEach returns,
        /// still inside seeingField, and leaves its world as thinkAll leaves the first (the two saved after, equal).
        /// </summary>
        [Test]
        public void ThinkAllRunsWholeInTheCrowdGridAndUndoesItAfter()
        {
            DataNode golden = Golden["sites"][1];
            Assert.That(golden["fight"].Text(), Is.EqualTo("battle-sarhu60"));
            Lifetime from = golden.Has("substep") ? Lifetime.Substep : Lifetime.Step;
            string text = RecordText(golden["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Physics.ICrowdGridState grids = ((Physics.ICrowdWorld)world).CrowdGridState;
            Physics.ICrowdGridCells live = grids.Live;
            Assert.That(live, Is.Not.SameAs(grids.Think), "the record's live grid is the step's, not the think's");
            const double dt = 1.0 / 60;
            try
            {
                Hacs.Sim.AI.Think.ThinkAll(D, world, dt);
            }
            catch (NotPortedException waits)
            {
                Assert.Fail("the think on Sarhu's 60 at step 600 waits again, at " + waits.Message);
            }
            Assert.That(world.Engine.Ai.FieldSeen, Is.Null, "fieldSeen after the think");
            Assert.That(grids.Think.World, Is.Null, "the 'think' grid's world after the think (crowdgrid.js:90 grid.world = null)");
            Assert.That(grids.Live, Is.SameAs(live), "the crowd grid live before the think (the record's step grid) is not put back");

            // Inside the think (crowdgrid.js:80-91 withCrowdGrid: the 'think' grid live, filled for this world), on the twin.
            var twinCodec = new SnapshotCodec(T);
            World twin = twinCodec.LoadProbe(SnapshotDoc.Parse(text));
            Physics.ICrowdGridState twinGrids = ((Physics.ICrowdWorld)twin).CrowdGridState;
            Physics.ICrowdGridCells twinLive = twinGrids.Live;
            Physics.ICrowdGridCells liveInside = null;
            object gridWorldInside = null;
            World fieldSeenInside = null;
            Hacs.Sim.AI.Think.SeeingField(D, twin, () =>
            {
                Hacs.Sim.AI.Think.ThinkEach(D, twin, dt, new OrderedSet<double>());
                liveInside = twinGrids.Live;
                gridWorldInside = twinGrids.Live?.World;
                fieldSeenInside = twin.Engine.Ai.FieldSeen;
            });
            Assert.That(liveInside, Is.SameAs(twinGrids.Think), "inside the think, the live crowd grid is the 'think' grid");
            Assert.That(gridWorldInside, Is.SameAs(twin), "inside the think, the 'think' grid is filled for this world");
            Assert.That(fieldSeenInside, Is.SameAs(twin), "inside the think, fieldSeen is this world");
            Assert.That(twin.Engine.Ai.FieldSeen, Is.Null, "fieldSeen after the twin's think");
            Assert.That(twinGrids.Think.World, Is.Null, "the 'think' grid's world after the twin's think");
            Assert.That(twinGrids.Live, Is.SameAs(twinLive), "the crowd grid live before the twin's think is not put back");
            Assert.That(Sha256(twinCodec.SaveProbe(twin, from).ToJson()), Is.EqualTo(Sha256(codec.SaveProbe(world, from).ToJson())),
                "the think looked into is not thinkAll's: the twin's world after it differs from thinkAll's");
        }

        /// <summary>
        /// Review D1: a stroke at nobody (`punch.target` null: physics.js:3012, a swing at the air, control.js:937) puts null in perceptionOf's
        /// `engaged` (ai.js:1122), as a JS Set holds it. The reviewer's case: the 2v2 record, the man 0 played; against the JS's perception by bits.
        /// </summary>
        [Test]
        public void PerceptionOfKeepsAStrokeAtNobodyAsNullInEngaged()
        {
            DataNode golden = Golden["sites"][0];
            Assert.That(golden["fight"].Text(), Is.EqualTo("2v2"));
            string text = RecordText(golden["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            DataNode rows = golden["reads"];
            int found = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                if (row["fn"].Text() != "perceptionOf" || !row["a"][0].Has("punch")) continue;
                found++;
                Assert.That(row["a"][0]["perceiver"].Number(), Is.EqualTo(0), "the reviewer's case: the man 0 played");
                DataNode engaged = null;
                DataNode o = row["r"]["o"];
                for (int k = 0; k < o.Count; k++) if (o[k][0].Text() == "engaged") engaged = o[k][1];
                bool jsHasNull = false;
                for (int k = 0; k < engaged.Count; k++) if (engaged[k].IsNull) jsHasNull = true;
                Assert.That(jsHasNull, Is.True, "the JS's engaged holds null");
                Same(Invoke(world, "perceptionOf", row["a"]), row["r"], "2v2 read " + i + " perceptionOf, a stroke at nobody");
            }
            Assert.That(found, Is.EqualTo(1), "the 2v2 site's stroke-at-nobody read");
            Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(golden["sha"].Text()), "the read put his stroke back");
        }

        /// <summary>
        /// perceptionOf with nobody played: no table (and no large battle) or no camera, null; a table duel's camera, the source's `camera.at`
        /// read (View.At since A6's census, F5: until then this asserted the NotPortedException naming it): no mark, null; a mark, what the
        /// camera takes in about it.
        /// </summary>
        [Test]
        public void PerceptionOfWithNobodyPlayedIsNullOrTheCameraBranchWaits()
        {
            DataNode golden = Golden["sites"][0];
            World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(RecordText(golden["record"].Text())));
            world.Perceiver = null;
            Assert.That(Physics.TableDuelFns.TableOn(world), Is.False, "the 2v2 is no table duel");
            world.View = new View { Eye = new double[] { 0, 0 }, Ahead = new double[] { 1, 0 }, Half = 0.5 };
            Assert.That(AiFns.PerceptionOf(D, world), Is.Null, "no table: null, the camera not read");
            world.LargeBattle = true;
            world.View = null;
            Assert.That(AiFns.PerceptionOf(D, world), Is.Null, "a table and no camera: null");
            world.View = new View { Eye = new double[] { 0, 0 }, Ahead = new double[] { 1, 0 }, Half = 0.5 };
            Assert.That(AiFns.PerceptionOf(D, world), Is.Null, "a table and a camera with no mark (`!camera?.at`): null");
            world.View.At = new double[] { 1, 2 };
            Perception view = AiFns.PerceptionOf(D, world);
            Assert.That(view.Id, Is.EqualTo(-1), "the watcher is nobody");
            Assert.That(view.At, Is.SameAs(world.View.At), "about the camera's mark");
        }

        [Test]
        public void FreeFunctionsOnSevenRealFights()
        {
            DataNode sites = Golden["sites"];
            Assert.That(sites.Count, Is.EqualTo(7));
            int reads = 0;
            var perFunction = new OrderedMap<string, int>();
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode golden = sites[s];
                string text = RecordText(golden["record"].Text());
                Lifetime from = golden.Has("substep") ? Lifetime.Substep : Lifetime.Step;
                Assert.That(Sha256(text), Is.EqualTo(golden["sha"].Text()), golden["record"].Text() + ": not the record the golden was made on (rerun ai-think.mjs)");
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                string fight = golden["fight"].Text();
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": the record does not round-trip as the JS wrote it");
                DataNode rows = golden["reads"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    string fn = row["fn"].Text();
                    string where = fight + " read " + i + " " + fn;
                    perFunction[fn] = (perFunction.TryGetValue(fn, out int had) ? had : 0) + 1;
                    // (No read throws in the JS today. One that does needs the exact C# exception its throw stands for, named here, before it joins.)
                    Assert.That(row.Has("threw"), Is.False, where + ": the JS threw " + (row.Has("threw") ? row["threw"].Text() : "") + ", and no exact C# exception is named for it");
                    Same(Invoke(world, fn, row["a"]), row["r"], where);
                    reads++;
                }
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": a reader wrote to the world");
            }
            TestContext.WriteLine("ai-think: " + reads + " reads, " + perFunction.Count + " functions; " + _bitEqual + " of " + _doubles + " doubles bit-equal");
            // The golden's counts (scratchpad c8b3/count-golden.mjs on ai-think.json), so a golden that loses rows fails here.
            Assert.That(reads, Is.EqualTo(ReadsExpected), "reads");
            Assert.That(_doubles, Is.EqualTo(DoublesExpected), "doubles compared");
            Assert.That(_bitEqual, Is.EqualTo(_doubles), "doubles bit-equal");
            var counts = new List<string>();
            foreach (var pair in perFunction) counts.Add(pair.Key + " " + pair.Value);   // js-for-of
            Assert.That(counts, Is.EqualTo(ReadsPerFunction), "reads per function, in the golden's order");
        }

        /// <summary>
        /// The writers on the seven sites, after the reads (ai-think.mjs `calls`): C8b part 3's teamSpacing and wayRound (crowdNear's list left
        /// in the live grid's `found`), then C8b part 4's: each side's doctrine (the world.sideDoctrines memo), keepCommanders (no Battle Mode:
        /// nothing), keepGenerals with nobody played and then with the first chosen man played; C8b parts 5 and 6's preamble (keepLeaders to
        /// keepDoctrine, then on the states that reach their work) and each chosen man's takeUpStandard, roundFallen and keepPlace. Each call's
        /// result, and the whole probe record after it by sha256, are the JS's; a row that stops at another lane's placeholder is Inconclusive
        /// only where WritersInconclusive lists it (BRIEF-THINK-COMMON rule 4), and then it must be its site's last call.
        /// </summary>
        [Test]
        [Timeout(3600000)]   // (Unity's Mono took 646 s at f212e1ee, every value exact (A12 W2d); the framework's default stops a test at 180 s)
        public void WritersOnSevenRealFights()
        {
            DataNode sites = Golden["sites"];
            int calls = 0;
            var perFunction = new OrderedMap<string, int>();
            var inconclusive = new List<string>();
            var unlisted = new List<string>();
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode golden = sites[s];
                Lifetime from = golden.Has("substep") ? Lifetime.Substep : Lifetime.Step;
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(RecordText(golden["record"].Text())));
                string fight = golden["fight"].Text();
                DataNode rows = golden["calls"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    string fn = row["fn"].Text();
                    string where = fight + " call " + i + " " + fn;
                    perFunction[fn] = (perFunction.TryGetValue(fn, out int had) ? had : 0) + 1;
                    Assert.That(row.Has("threw"), Is.False, where + ": the JS threw " + (row.Has("threw") ? row["threw"].Text() : "") + ", and no exact C# exception is named for it");
                    string listed = InconclusiveAt(where);
                    object result;
                    try
                    {
                        result = Write(world, fn, row["a"]);
                    }
                    catch (NotPortedException stop)
                    {
                        Assert.That(i, Is.EqualTo(rows.Count - 1), where + ": stopped at a placeholder (" + stop.Message + ") before its site's last call (the C# world after it is not the JS's)");
                        if (listed == null) unlisted.Add("\"" + where + "\", \"" + stop.Message + "\"");
                        else Assert.That(stop.Message, Does.StartWith(listed), where + ": Inconclusive, but at another placeholder than the one listed");
                        inconclusive.Add(where);
                        calls++;
                        continue;
                    }
                    Assert.That(listed, Is.Null, where + ": ran whole, but WritersInconclusive lists it (" + listed + "): take it off the list");
                    Same(result, row["r"], where);
                    Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(row["sha"].Text()), where + ": the world after it is not the JS's");
                    calls++;
                }
            }
            var counts = new List<string>();
            foreach (var pair in perFunction) counts.Add(pair.Key + " " + pair.Value);   // js-for-of
            TestContext.WriteLine("ai-think writers: " + calls + " calls: " + string.Join(", ", counts) + "; Inconclusive " + inconclusive.Count + ": " + string.Join(", ", inconclusive));
            Assert.That(unlisted, Is.Empty, "rows stopped at a placeholder that WritersInconclusive does not list: " + string.Join("; ", unlisted));
            Assert.That(calls, Is.EqualTo(CallsExpected), "calls");
            Assert.That(counts, Is.EqualTo(CallsPerFunction), "calls per function, in the golden's order");
            Assert.That(inconclusive.Count, Is.EqualTo(WritersInconclusive.Length / 2), "every row WritersInconclusive lists is reached");
        }

        /// <summary>
        /// The writer rows that stop at another lane's placeholder (BRIEF-THINK-COMMON rule 4), as pairs: "&lt;fight&gt; call &lt;n&gt; &lt;fn&gt;"
        /// and the start of the placeholder's message. keepBraces with no look yet (ai-think.mjs: each site's last call) reaches ai.js:1882 foeOf
        /// (C8e) wherever a horse of the other side comes on at a pace with men before it. A row that stops and is not here fails; a row here
        /// that runs whole fails until it is taken off.
        /// </summary>
        private static readonly string[] WritersInconclusive =
        {
            // Sarhu's 60 at step 600: a rider at a pace with men on foot before him. (The riders' record runs whole and exact: no man on foot
            // there passes the checks before foeOf.)
        };

        private static string InconclusiveAt(string where)
        {
            for (int i = 0; i + 1 < WritersInconclusive.Length; i += 2) if (WritersInconclusive[i] == where) return WritersInconclusive[i + 1];
            return null;
        }

        // (Counted from the golden by scratchpad c8b5/count-golden.mjs: reads, the f64 doubles in their results, and the writers' calls.)
        private const int CallsExpected = 605;
        private static readonly string[] CallsPerFunction =
        {
            "teamSpacing 156", "wayRound 208", "sideDoctrine 14", "keepCommanders 7", "keepGenerals 14", "keepLeaders 7", "keepSides 14", "springAmbush 7",
            "keepShock 14", "keepBraces 14", "moveFormations 14", "moveWings 7", "keepOrders 14", "keepDoctrine 7", "takeUpStandard 52", "roundFallen 52",
            "keepPlace 4",
        };

        private const int ReadsExpected = 2223;
        private const int DoublesExpected = 961;
        private static readonly string[] ReadsPerFunction =
        {
            "perceptionOf 66", "perceivedBy 564", "pursuedByOthers 156", "brokenArms 52", "battleField 52", "outOfLine 52", "inSight 52", "heldByMyBrush 52",
            "uphillStrafe 52", "lineBlocked 104", "waitingTurn 52", "swingFouled 69", "strengthOf 52", "stillFighting 52", "strengthNow 52",
            "fallenFromCommand 52", "isCommander 52", "doctrineOfInputs 52", "successorOf 104", "generalOf 14", "guardingAgainst 52", "generalFear 52",
            "generalCharging 52", "keepByGeneral 52", "rageTarget 52", "shockFear 52", "knowsNoFear 52", "relentless 52", "standingOf 52", "horseFailing 2",
        };
    }
}
