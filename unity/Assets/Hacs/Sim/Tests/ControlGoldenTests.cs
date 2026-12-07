using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hacs.Game.Control;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B1a: the player control's plain-value functions against Tests/Golden/control.json (unity/Tools~/golden/control.mjs, run on the live
    /// source): sweeps of keyStick, stickPace, keyThrottle, attackLayout, attackAt, moveName, attackWhere, wantedBend, stairBend and runSteer, every double
    /// by its bits, each result's keys in the source's order. Each test names the rows that differ.
    /// </summary>
    public class ControlGoldenTests
    {
        private static Func<string, string> ReadData => name => SimFiles.Read("Data", name);
        private static readonly Tables T = Tables.Load(ReadData);
        private static readonly ControlTables C = ControlTables.Load(ReadData);
        private static readonly RunSteerTable Rs = RunSteerTables.Load(ReadData).RunSteer;
        private static readonly DataNode G = SimFiles.Golden("control");

        private static double D(DataNode node) => SimFiles.Double(node);

        private static double[] Ds(DataNode node) => node.Items.Select(D).ToArray();

        private static void Same(List<string> fails, string row, string what, double actual, DataNode expected)
        {
            if (SimFiles.Canonical(actual) != SimFiles.Bits(expected)) fails.Add(row + " " + what + ": " + actual.ToString("R") + " is not " + expected.Text());
        }

        private static void Same(List<string> fails, string row, string what, double? actual, DataNode expected)
        {
            if (expected.IsNull != (actual == null)) fails.Add(row + " " + what + ": " + (actual?.ToString("R") ?? "null") + " is not " + (expected.IsNull ? "null" : expected.Text()));
            else if (actual != null) Same(fails, row, what, actual.Value, expected);
        }

        private static void Same(List<string> fails, string row, string what, double[] actual, DataNode expected)
        {
            if (expected.IsNull || actual == null)
            {
                if (expected.IsNull != (actual == null)) fails.Add(row + " " + what + ": null-ness differs");
                return;
            }
            if (actual.Length != expected.Count) fails.Add(row + " " + what + ": length " + actual.Length + " is not " + expected.Count);
            else for (int i = 0; i < actual.Length; i++) Same(fails, row, what + "[" + i + "]", actual[i], expected[i]);
        }

        private static void Same(List<string> fails, string row, string what, string actual, DataNode expected)
        {
            string want = expected.IsNull ? null : expected.Text();
            if (actual != want) fails.Add(row + " " + what + ": " + (actual ?? "null") + " is not " + (want ?? "null"));
        }

        private static void Same(List<string> fails, string row, string what, bool actual, DataNode expected)
        {
            if (actual != expected.Bool()) fails.Add(row + " " + what + ": " + actual + " is not " + expected.Bool());
        }

        private static void Pass(List<string> fails, int rows)
        {
            Assert.That(rows, Is.GreaterThan(0));
            Assert.That(fails, Is.Empty, fails.Count + " differences over " + rows + " rows; the first: " + string.Join(" | ", fails.Take(10)));
        }

        // ---- the keys of each result, in the source's order ---------------------------------------------------------------------------------

        private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        [TestCase("keyStick", typeof(ControlStickInput))]
        [TestCase("stickPace", typeof(StickPace))]
        [TestCase("attackLayout", typeof(PadPlace))]
        [TestCase("attackAt", typeof(PadAttack))]
        [TestCase("moveName", typeof(MoveNaming))]
        [TestCase("attackWhere", typeof(AttackWhereWords))]
        [TestCase("wantedBend", typeof(SteerWallBend))]
        public void ResultKeysAreTheSourcesInItsOrder(string function, Type result)
        {
            string[] want = G["keys"][function].Items.Select(k => k.Text()).ToArray();
            string[] have = result.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.MetadataToken).Select(f => Camel(f.Name)).ToArray();
            Assert.That(have, Is.EqualTo(want));
        }

        [Test]
        public void NewOrdersHasTheSourcesKeysInItsOrder()
        {
            // control.js:167, as written: the sidecar sends orders as fields over newOrders() (Tools~/live/PROTOCOL.md).
            string[] have = typeof(ControlOrders).GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.MetadataToken).Select(f => Camel(f.Name)).ToArray();
            Assert.That(have, Is.EqualTo(G["keys"]["newOrders"].Items.Select(k => k.Text()).ToArray()));
            ControlOrders orders = ControlFns.NewOrders();
            Assert.That(orders.Lock, Is.Null);
            Assert.That(orders.Stick, Is.Null);
            Assert.That(orders.KeyStick, Is.Null);
            Assert.That(orders.Guard || orders.Jump || orders.RunBroken || orders.Winded || orders.Spacing, Is.False);
            Assert.That(orders.Requests, Is.Empty);
            Assert.That(orders.RunSteer.Bend, Is.EqualTo(0));
            Assert.That(orders.RunSteer.SpeedCap, Is.Null);
            Assert.That(orders.Charge == null && orders.Charged == null && orders.Circle == null && orders.Execute == null, Is.True);
            Assert.That(orders.ArtAskedUntil, Is.EqualTo(0));
            Assert.That(ControlFns.NewOrders(), Is.Not.SameAs(orders), "a fresh object each call");
        }

        // ---- control.js ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void KeyStickOverEveryHeldSetBothFlagsAndTwoCameras()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["keyStick"].Items;
            IReadOnlyList<DataNode> cameras = G["cameras"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                string[] held = r["held"].Items.Select(k => k.Text()).ToArray();
                DataNode camera = cameras[r["camera"].Int()];
                bool running = r["running"].Bool();
                double throttle = D(r["throttle"]);
                string row = "keyStick[" + i + "] {" + string.Join(",", held) + "} camera " + r["camera"].Int() + (running ? " running " + throttle.ToString("R") : "");
                ControlStickInput stick = ControlFns.KeyStick(C, held, Ds(camera["ahead"]), Ds(camera["right"]), running, throttle);
                if (r["out"].IsNull != (stick == null)) { fails.Add(row + ": " + (stick == null ? "null" : "a stick") + " where the source has " + (r["out"].IsNull ? "null" : "a stick")); continue; }
                if (stick == null) continue;
                Same(fails, row, "dir", stick.Dir, r["out"]["dir"]);
                Same(fails, row, "amount", stick.Amount, r["out"]["amount"]);
            }
            Pass(fails, rows.Count);
        }

        [Test]
        public void StickPaceAndKeyThrottleOverAGrid()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["stickPace"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                double amount = D(rows[i]["amount"]);
                string row = "stickPace[" + i + "] " + amount.ToString("R");
                StickPace pace = ControlFns.StickPace(C, amount);
                Same(fails, row, "pace", pace.Pace, rows[i]["out"]["pace"]);
                Same(fails, row, "running", pace.Running, rows[i]["out"]["running"]);
                Same(fails, row, "run", pace.Run, rows[i]["out"]["run"]);
            }
            IReadOnlyList<DataNode> throttles = G["keyThrottle"].Items;
            for (int i = 0; i < throttles.Count; i++)
            {
                double held = D(throttles[i]["held"]);
                Same(fails, "keyThrottle[" + i + "] " + held.ToString("R"), "out", ControlFns.KeyThrottle(C, held), throttles[i]["out"]);
            }
            Pass(fails, rows.Count + throttles.Count);
        }

        [Test]
        public void AttackLayoutOfEveryStyle()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["attackLayout"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                string style = rows[i]["style"].Text();
                List<PadPlace> pad = ControlFns.AttackLayout(C, T, style);
                IReadOnlyList<DataNode> want = rows[i]["out"].Items;
                string row = "attackLayout[" + i + "] " + style;
                if (pad.Count != want.Count) { fails.Add(row + ": " + pad.Count + " places, the source " + want.Count); continue; }
                for (int k = 0; k < pad.Count; k++)
                {
                    Same(fails, row + "[" + k + "]", "move", pad[k].Move, want[k]["move"]);
                    Same(fails, row + "[" + k + "]", "x", pad[k].X, want[k]["x"]);
                    Same(fails, row + "[" + k + "]", "y", pad[k].Y, want[k]["y"]);
                }
            }
            Pass(fails, rows.Count);
        }

        [Test]
        public void AttackAtOfEveryStyleOverThePad()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["attackAt"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                double x = D(r["x"]), y = D(r["y"]);
                string row = "attackAt[" + i + "] " + r["style"].Text() + " (" + x.ToString("R") + ", " + y.ToString("R") + ")";
                PadAttack at = ControlFns.AttackAt(C, T, r["style"].Text(), x, y);
                if (r["out"].IsNull != (at == null)) { fails.Add(row + ": null-ness differs"); continue; }
                if (at == null) continue;
                Same(fails, row, "move", at.Move, r["out"]["move"]);
                Same(fails, row, "zone", at.Zone, r["out"]["zone"]);
            }
            Pass(fails, rows.Count);
        }

        [Test]
        public void MoveNameOfEveryMoveAndName()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["moveName"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                string key = rows[i]["key"].Text();
                string row = "moveName[" + i + "] '" + key + "'";
                MoveNaming named = null;
                try
                {
                    named = ControlFns.MoveName(C, T, key);
                }
                catch (InvalidOperationException)
                {
                    if (!rows[i].Has("throws")) fails.Add(row + ": throws, the source does not");
                    continue;
                }
                if (rows[i].Has("throws")) { fails.Add(row + ": the source throws (" + rows[i]["throws"].Text() + ")"); continue; }
                Same(fails, row, "name", named.Name, rows[i]["out"]["name"]);
                Same(fails, row, "gloss", named.Gloss, rows[i]["out"]["gloss"]);
            }
            Pass(fails, rows.Count);
        }

        [Test]
        public void AttackWhereOverItsZonesAndSides()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["attackWhere"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                string zone = rows[i]["zone"].IsNull ? null : rows[i]["zone"].Text();
                double x = D(rows[i]["x"]);
                string row = "attackWhere[" + i + "] " + (zone ?? "null") + " " + x.ToString("R");
                AttackWhereWords words = ControlFns.AttackWhere(zone, x);
                Same(fails, row, "height", words.Height, rows[i]["out"]["height"]);
                Same(fails, row, "side", words.Side, rows[i]["out"]["side"]);
                Same(fails, row, "arrow", words.Arrow, rows[i]["out"]["arrow"]);
            }
            Pass(fails, rows.Count);
        }

        // ---- runsteer.js ----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void WantedBendOverSyntheticFeelers()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["wantedBend"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                var felt = r["felt"].Items.Select(f => new Feeler { Angle = D(f["angle"]), Free = D(f["free"]), Normal = f["normal"].IsNull ? null : Ds(f["normal"]), Edge = f["edge"].Bool() }).ToList();
                double[] way = Ds(r["way"]);
                string row = "wantedBend[" + i + "]";
                SteerWallBend bend = r["within"].IsNull ? RunSteerFns.WantedBend(felt, way, Rs) : RunSteerFns.WantedBend(felt, way, Rs, D(r["within"]));
                Same(fails, row, "bend", bend.Bend, r["out"]["bend"]);
                Same(fails, row, "engaged", bend.Engaged, r["out"]["engaged"]);
                Same(fails, row, "glide", bend.Glide, r["out"]["glide"]);
                Same(fails, row, "front", bend.Front, r["out"]["front"]);
            }
            Pass(fails, rows.Count);
        }

        [Test]
        public void StairBendOverLinesAndWays()
        {
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["stairBend"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                SteerStairLine line = r["line"].IsNull ? null : new SteerStairLine { Way = Ds(r["line"]["way"]), Steep = D(r["line"]["steep"]) };
                Same(fails, "stairBend[" + i + "]", "out", RunSteerFns.StairBend(line, Ds(r["way"]), Rs), r["out"]);
            }
            Pass(fails, rows.Count);
        }

        private static double Num(DataNode node, string key, double absent = 0) => node.Has(key) && !node[key].IsNull ? node[key].Number() : absent;

        private static double[] Pair(DataNode node) => node.Items.Select(v => v.Number()).ToArray();

        /// <summary>The golden's terrain (terrain.js slabOf, wallOf, rampOf objects as JSON), made by the C# terrain.</summary>
        private static TerrainData GoldenTerrain()
        {
            var solids = new List<SolidSpec>();
            foreach (DataNode s in G["terrain"].Items)
            {
                string kind = s["kind"].Text();
                double yaw = Num(s, "yaw");
                if (kind == "slab") solids.Add(Terrain.SlabOf(Pair(s["at"]), Pair(s["size"]), s["top"].Number(), yaw));
                else if (kind == "wall") solids.Add(Terrain.WallOf(Pair(s["at"]), Pair(s["size"]), s["bottom"].Number(), s["top"].Number(), yaw));
                else if (kind == "ramp") solids.Add(Terrain.RampOf(Pair(s["at"]), Pair(s["size"]), s["from"].Number(), s["to"].Number(), yaw));
                else throw new InvalidOperationException("a solid of kind " + kind);
            }
            return Terrain.CreateTerrain(T.Config, solids);
        }

        [Test]
        public void RunSteerOverPlacesWaysAndSpeedsByAWallARampAndAMan()
        {
            TerrainData terrain = GoldenTerrain();
            var fails = new List<string>();
            IReadOnlyList<DataNode> rows = G["runSteer"].Items;
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                var fighter = new Fighter { Root = Ds(r["root"]), Lift = D(r["lift"]), RootVelocity = Ds(r["rootVelocity"]), Air = false };
                var other = new Fighter { State = G["other"]["state"].Text(), Root = Ds(G["other"]["root"]) };
                var world = new World(T) { Arena = new Arena { Terrain = terrain }, Fighters = new List<Fighter> { fighter, other } };
                double[] way = Ds(r["way"]);
                string drop = r["drop"].Text();
                var state = new RunSteerState { Bend = 0 };
                string row = "runSteer[" + i + "] at (" + fighter.Root[0].ToString("R") + ", " + fighter.Root[1].ToString("R") + ") way (" + way[0].ToString("R") + ", " + way[1].ToString("R") + ")" + (drop != "none" ? " drops " + drop : "");
                IReadOnlyList<DataNode> steps = r["steps"].Items;
                for (int s = 0; s < steps.Count; s++)
                {
                    double[] heading = RunSteerFns.RunSteer(Rs, world, fighter, state, way, 1.0 / 60, dir => drop == "all" || (drop == "bent" && dir[0] > way[0] + 1e-9));
                    Same(fails, row + " step " + s, "out", heading, steps[s]["out"]);
                    Same(fails, row + " step " + s, "bend", state.Bend, steps[s]["bend"]);
                    Same(fails, row + " step " + s, "speedCap", state.SpeedCap, steps[s]["speedCap"]);
                }
            }
            Pass(fails, rows.Count);
        }
    }
}
