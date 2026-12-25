using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Content
{
    /// <summary>A side put past its ground is brought onto it whole, and no two men of it stand on one spot (Muster.IntoZoneWhole, SetApart).</summary>
    public class WholeSideTests
    {
        private static LiveContent K => new LiveContent();

        private sealed class LiveContent
        {
            public readonly Hacs.Game.Host.LiveHostData Data = EraWorlds.HostData.Value;
            public Muster Muster => Data.Game.Muster;
            public CustomBattles Custom => Data.Game.Custom;
        }

        private static List<double[]> Block(double x, double z, int ranks, int files, double step) =>
            Enumerable.Range(0, ranks * files).Select(i => new[] { x - i / files * step, z + (i % files) * step }).ToList();

        private static List<bool> Foot(int n) => Enumerable.Repeat(false, n).ToList();

        private static double Least(List<double[]> places)
        {
            double least = double.PositiveInfinity;
            for (int i = 0; i < places.Count; i++)
                for (int j = 0; j < i; j++) least = Math.Min(least, Math.Sqrt(Math.Pow(places[i][0] - places[j][0], 2) + Math.Pow(places[i][1] - places[j][1], 2)));
            return least;
        }

        // (the subway's platform: a block four files wide has to close up)
        private static bool Small(SetupZone zone) => zone.Z[1] - zone.Z[0] < 3;

        private static ScenarioLevel Level(string map) => K.Custom.CustomLevelOf(K.Custom.ChangeBattle(K.Custom.FirstBattle(), LevelPlain.Of(map))).Level;

        private static IEnumerable<string> Maps() => EraWorlds.HostData.Value.Game.Custom.MapKeys();

        [TestCaseSource(nameof(Maps))]
        public void ABlockPutPastTheEdgeKeepsItsShape(string map)
        {
            ScenarioLevel level = Level(map);
            foreach (string corner in new[] { "red", "blue" })
            {
                SetupZone zone = K.Muster.ZoneOf(level, corner);
                if (Small(zone)) continue;
                foreach (double[] off in new[] { new[] { 30.0, 0 }, new[] { -40.0, 3 }, new[] { 0.0, 60 }, new[] { 25.0, -80 } })
                {
                    List<double[]> asked = Block((zone.X[0] + zone.X[1]) / 2 + off[0], off[1], 3, 4, 1.0), put = K.Muster.IntoZoneWhole(level, corner, asked, Foot(12));
                    for (int i = 0; i < 12; i++)
                    {
                        Assert.That(K.Muster.InZone(level, corner, put[i], 1e-9), map + " " + corner + ": on its ground");
                        Assert.That(put[i][0] - put[0][0], Is.EqualTo(asked[i][0] - asked[0][0]).Within(1e-9));
                        Assert.That(put[i][1] - put[0][1], Is.EqualTo(asked[i][1] - asked[0][1]).Within(1e-9));
                    }
                }
                List<double[]> well = Block((zone.X[0] + zone.X[1]) / 2 + 1, -1.5, 3, 4, 1.0);
                Assert.That(K.Muster.IntoZoneWhole(level, corner, well, Foot(12)), Is.EqualTo(well), "men who stand well are left");
            }
        }

        [TestCaseSource(nameof(Maps))]
        public void NoTwoMenStandOnOneSpotHoweverTheyWerePut(string map)
        {
            ScenarioLevel level = Level(map);
            SetupZone zone = K.Muster.ZoneOf(level, "red");
            int most = (int)Math.Min(Muster.Standing(zone), 200);
            List<double[]> put = K.Muster.IntoZoneWhole(level, "red", Enumerable.Range(0, most).Select(_ => new[] { 500.0, 500.0 }).ToList(), Foot(most));
            Assert.That(Least(put), Is.GreaterThanOrEqualTo(Muster.BodyWidth - 1e-9), "all on one spot");
            if (Small(zone)) return;
            put = K.Muster.IntoZoneWhole(level, "red", Block(zone.X[1], zone.Z[0] - 30, 2, 40, 2.0), Foot(80));
            Assert.That(put.All(at => K.Muster.InZone(level, "red", at, 1e-9)));
            Assert.That(Least(put), Is.GreaterThanOrEqualTo(Muster.BodyWidth - 1e-9), "a line longer than the ground");
            put = K.Muster.SetApart(level, "red", Enumerable.Range(0, 8).Select(_ => new[] { zone.X[0], 0.0 }).ToList(), Enumerable.Repeat(true, 8).ToList());
            Assert.That(Least(put), Is.GreaterThanOrEqualTo(Muster.HorseWidth - 1e-9), "riders");
        }

        /// <summary>A battle on the subway is fought on a carriage's length of the platform, over the duel's edge and drop; each side has its half of it, as many men as every ground takes, and no two on one spot.</summary>
        [Test]
        public void ASideOnTheSubwayHasItsHalfOfTheCarriagesLength()
        {
            LiveContent k = K;
            CustomLevel made = k.Custom.CustomLevelOf(k.Custom.ChangeBattle(k.Custom.FirstBattle(), LevelPlain.Of("subway")));
            LevelPlain arena = made.Level.Data["arena"];
            Assert.That(arena["halfX"].Number() * 2, Is.EqualTo(20));
            Assert.That(arena["halfZ"].Number(), Is.EqualTo(1.35));
            Assert.That(arena["drop"]["at"].Number(), Is.EqualTo(2.1));
            Assert.That(arena["drop"]["floor"].Number(), Is.EqualTo(-1.2));
            foreach (string corner in new[] { "red", "blue" })
            {
                SetupZone zone = k.Muster.ZoneOf(made.Level, corner);
                Assert.That(zone.X[1] - zone.X[0], Is.EqualTo(6.4).Within(1e-9), "from the ground between the sides to the end");
                Assert.That(Muster.Standing(zone), Is.EqualTo(52));
            }
            Assert.That(made.SideCap, Is.EqualTo(52));
            Assert.That(made.TotalCap, Is.EqualTo(104));
        }

        [TestCaseSource(nameof(Maps))]
        public void ABattlesFileWithItsMenPastTheirGroundIsFoughtFromIt(string map)
        {
            LevelPlain Side(double x) => LevelPlain.Object(("men", LevelPlain.Array(Block(x, -4, 3, 4, 1.0).Select(at => LevelPlain.Object(("unit", LevelPlain.Of("ming.elite.guandao")), ("at", LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(at[0]), LevelPlain.Of(at[1]) })))).ToList())), ("formation", LevelPlain.Of("hand")));
            LevelPlain settled = K.Custom.SettleBattle(LevelPlain.Object(("map", LevelPlain.Of(map)), ("factions", LevelPlain.Object(("red", LevelPlain.Of("ming")), ("blue", LevelPlain.Of("ming")))), ("sides", LevelPlain.Object(("red", Side(200)), ("blue", Side(-200))))));
            ScenarioLevel level = K.Custom.CustomLevelOf(settled).Level;
            foreach (string corner in new[] { "red", "blue" })
            {
                LevelPlain men = settled["sides"][corner]["men"];
                bool small = Small(K.Muster.ZoneOf(level, corner));
                Assert.That(men.Count, Is.EqualTo(12));
                List<double[]> put = Enumerable.Range(0, men.Count).Select(i => new[] { men[i]["at"][0].Number(), men[i]["at"][1].Number() }).ToList();
                Assert.That(put.All(at => K.Muster.InZone(level, corner, at, 1e-9)), corner);
                if (small) Assert.That(Least(put), Is.GreaterThanOrEqualTo(Muster.BodyWidth - 1e-9), corner);
                else Assert.That(Least(put), Is.EqualTo(1.0).Within(1e-9), corner + " as it was drawn up");
            }
        }
    }
}
