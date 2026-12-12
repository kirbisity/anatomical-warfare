// Physics/Worlds.cs SpacedRoom (physics.js:2553) with the caller's `riding`, and PlaceWings (formation.js:539) over plain riders with an
// index callback: as muster.js:219 and :278 call them (lane B6d, from Content), against the JS by bits (Tests/Golden/worlds-reach.json,
// unity/Tools~/golden/worlds-reach.mjs): each room's across and deep; each rider's place in call order and the side he is marked on.
// createWorld's own calls (SpacedRoom with Riding; the List<Fighter> PlaceWings, a thin caller of the plain form now) are held where they
// were: World0ParityTests' committed fights against the JS world byte for byte (scenario-agincourt's sides hold wings).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class WorldsReachTests
    {
        private static readonly Tables T = HorsesFixture.T;
        private static DataNode golden;

        private static DataNode Golden => golden ?? (golden = Data.Parse(SimFiles.Read("Tests", "Golden", "worlds-reach.json"), "worlds-reach.json")["tables"]);

        private static long Bits(double value) => System.BitConverter.DoubleToInt64Bits(value);

        private static Arena Floor(DataNode floor) => new Arena { HalfX = floor[0].Number(), HalfZ = floor[1].Number() };

        private static double? Opt(DataNode o, string key) => o.Has(key) ? o[key].Number() : (double?)null;

        /// <summary>The golden's order (JSON as the JS was given it; null: none) as the SideOrder createWorld and drawUp hand over.</summary>
        private static SideOrder OrderOf(DataNode o)
        {
            if (o.IsNull) return null;
            var order = new SideOrder
            {
                Placed = o.Has("placed") ? o["placed"].Bool() : (bool?)null,
                Ambush = o.Has("ambush") ? new AmbushOrder { Signal = o["ambush"]["signal"].Number() } : null,
                PerRow = Opt(o, "perRow"),
                Spacing = Opt(o, "spacing"),
                RowSpacing = Opt(o, "rowSpacing"),
                ShootersFront = Opt(o, "shootersFront"),
            };
            if (o.Has("layout"))
            {
                order.Layout = new double[o["layout"].Count][];
                for (int i = 0; i < order.Layout.Length; i++) order.Layout[i] = new[] { o["layout"][i][0].Number(), o["layout"][i][1].Number() };
            }
            return order;
        }

        [Test]
        public void SpacedRoomWithTheCallersRiding()
        {
            DataNode rooms = Golden["rooms"];
            Assert.That(rooms.Count, Is.EqualTo(270));
            for (int i = 0; i < rooms.Count; i++)
            {
                DataNode c = rooms[i];
                var team = new List<BodyInputs>();
                var riders = new List<BodyInputs>();
                for (int k = 0; k < c["team"].Count; k++)
                {
                    BodyInputs man = BodyInputsClone.Of(T.Body.Presets[c["team"][k].Text()]);
                    team.Add(man);
                    if (c["riders"][k].Number() != 0) riders.Add(man);
                }
                bool Rides(BodyInputs inputs)
                {
                    for (int r = 0; r < riders.Count; r++) if (ReferenceEquals(riders[r], inputs)) return true;
                    return false;
                }
                Worlds.RoomScale room = Worlds.SpacedRoom(T, team, OrderOf(c["order"]), Floor(c["floor"]), c["front"].Number(), Rides);
                Assert.That(Bits(room.Across), Is.EqualTo(SimFiles.Bits(c["across"])), "room " + i + ": across");
                Assert.That(Bits(room.Deep), Is.EqualTo(SimFiles.Bits(c["deep"])), "room " + i + ": deep");
            }
        }

        [Test]
        public void PlaceWingsOverPlainRiders()
        {
            DataNode layouts = Golden["wings"];
            Assert.That(layouts.Count, Is.EqualTo(576));
            for (int i = 0; i < layouts.Count; i++)
            {
                DataNode c = layouts[i];
                int count = (int)c["count"].Number();
                DataNode o = c["order"];
                var wings = new WingsOrder { Side = Opt(o, "side"), Abreast = Opt(o, "abreast"), Spacing = Opt(o, "spacing"), Out = Opt(o, "out"), Back = Opt(o, "back"), RankBack = Opt(o, "rankBack") };
                DataNode horse = c["horse"];
                var places = new List<(int Index, long X, long Z)>();
                var sides = new double?[count];
                Worlds.PlaceWings(T, count, c["sign"].Number(), wings, c["foot"][0].Number(), c["foot"][1].Number(), Floor(c["floor"]),
                    (index, x, z) => places.Add((index, Bits(x), Bits(z))), horse.IsNull ? 0 : horse["length"].Number(), horse.IsNull ? 0 : horse["width"].Number(),
                    (index, side) => sides[index] = side);
                DataNode want = c["places"];
                Assert.That(places.Count, Is.EqualTo(want.Count), "layout " + i + ": riders put");
                for (int k = 0; k < want.Count; k++)
                {
                    Assert.That(places[k].Index, Is.EqualTo((int)want[k][0].Number()), "layout " + i + ", place " + k + ": whom");
                    Assert.That(places[k].X, Is.EqualTo(SimFiles.Bits(want[k][1])), "layout " + i + ", place " + k + ": x");
                    Assert.That(places[k].Z, Is.EqualTo(SimFiles.Bits(want[k][2])), "layout " + i + ", place " + k + ": z");
                }
                for (int k = 0; k < count; k++) Assert.That(sides[k], Is.EqualTo(c["sides"][k].Number()), "layout " + i + ", rider " + k + ": his wing's side");
            }
        }
    }
}
