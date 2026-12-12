// src/story/battles/04-byeokjegwan.js and 05-ulsan.js (slice B3-S2), line for line: Chapter 4 (27 February 1593), Byeokjegwan, Li Rusong's horse in a bowl
// of hills with a company of southern foot come up the road; and Chapter 5 (winter 1597-98), the siege of Ulsan, three ladder columns up the inner
// wall. (02-wokou is StoryBattles.Wokou.cs, 03-pyongyang StoryBattles.Pyongyang.cs.) Each battle's men and places are the battle's own numbers.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>The coat colours of the sides the Korea battles name (scenarios.js SEKIGAHARA_EAST's, and Kato's): `{ tint: { armor, lace }, banner }` as a side createWorld's casts read.</summary>
    public static class StoryColours
    {
        public static DataNode Side(string armor, string lace, string banner) =>
            Data.ParseJson("{\"tint\":{\"armor\":\"" + armor + "\",\"lace\":\"" + lace + "\"},\"banner\":\"" + banner + "\"}", "story colours");
    }

    public sealed class ByeokjegwanBattle : StoryBattle
    {
        private const double SpecYear = 1593;
        // The ground: the valley along x, the paddy: the reference man sinks ~12 cm into its thawed top, no further than the frozen ground under it.
        private static readonly (string Style, double X, double Z)[] Mounted = { ("mingLance", 2, -1.5), ("dao", 2, 1.5), ("threeEyed", 4, 0), ("dao", 0.5, 0) };
        private static readonly (string Style, double X, double Z)[] Foot = { ("guandao", 4.5, -2.5), ("dao", 4.5, 2.5), ("spear", 5.5, -1), ("dao", 5.5, 1), ("guandao", 3, 3.5) };
        private static readonly string[] ReliefStyles = { "swordShield", "langxian", "langxian", "swordShield", "spear", "spear", "spear", "spear", "matchlock", "matchlock", "matchlock", "dao" };

        private static readonly Dictionary<string, double[]> Rows = new Dictionary<string, double[]>
        {
            ["front"] = new[] { -12, -0.65 }, ["second"] = new[] { -13.6, -0.65 }, ["rear"] = new[] { -15.2, -0.65 }, ["squadLeader"] = new[] { -15.2, 1.95 }, ["officer"] = new[] { -17.0, 0 },
        };

        private readonly StoryBattleKit _k;
        private readonly DataNode _colours = StoryColours.Side("#9a1f18", "#1a1a1d", "#b3161b");

        public ByeokjegwanBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "byeokjegwan";
            N = 4;
            Year = SpecYear;
            Title = StoryName.Of("碧蹄馆", "Byeokjegwan");
            Seconds = 180;
            View = StoryWorldBits.View("sarhu", StoryWorldBits.Weather(10, 90, 0.65, 0.6, 0.75), StoryWorldBits.Camera(-0.6, 0.42, 26, 34));
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            Rng random = Rng.Seeded(seed);
            var design = StoryBattleKit.KoreaDesign;
            var red = new KoreaSide();
            foreach ((string style, double x, double z) in Mounted) red.Add(_k.Cast.MingHorseman(random, style), x, z);
            foreach ((string style, double x, double z) in Foot) red.Add(_k.Cast.With(_k.Cast.MingHorseman(random, style), ("mounted", false)), x, z);
            BodyInputs Southern(string style, string rank = "eliteInfantry") => _k.Cast.MingSoldier(random, style, rank, "qi", design[rank == "elite" ? "mingElite" : "mingEliteInfantry"]);
            red.Add(StoryKorea.Rows(new double[] { -12, 0 }, ReliefStyles, 4, 1.3, 1.6, -1, style => Southern(style)));
            red.Add(Southern("dao", "elite"), -17, 0);
            KoreaSeat seated = _k.Korea.Seat(life, red, StoryKorea.RowOf(life, Rows), SpecYear, design);
            var blue = new KoreaSide();
            BodyInputs Japanese(string style) => _k.Cast.SengokuWarrior(random, _colours, style, style == "katana" || style == "naginata" ? "samurai" : "ashigaru");
            // Ahead on the road, facing -x: their rows run back toward +x.
            blue.Add(StoryKorea.Rows(new double[] { 11, 0 }, StoryKorea.Styles(("katana", 3), ("yari", 7), ("matchlock", 4), ("bow", 2)), 8, 1.3, 1.6, 1, Japanese));
            // On each hill: a line along x on the slope, the shooters on the upper side.
            foreach (double sign in new double[] { 1, -1 })
            {
                KoreaSide line = StoryKorea.Rows(new double[] { 3, sign * 9 }, StoryKorea.Styles(("katana", 3), ("naginata", 1), ("yari", 8), ("matchlock", 5), ("bow", 3)), 10, 1.4, 1.6, 1, Japanese);
                // (koreaRows runs its rows along z; here the line runs along x up the slope's contour: x and z swapped about its middle.)
                for (int i = 0; i < line.Men.Count; i++) blue.Add(line.Men[i], 3 + (line.Places[i][1] - sign * 9), sign * (9 + (line.Places[i][0] - 3)));
            }
            KoreaBuilt built = StoryKorea.Assemble(red, blue, "red", seated.Hero, seated.Comrades);
            double[] slot = red.Places[seated.Hero];
            // (The ground's relief is left out: a plain field, as the regular battles are fought on.)
            Works works = StoryWalls.MergeWorks(StoryWorldBits.SoftWorks(StoryWorldBits.Soft(new double[] { -16, 16 }, new double[] { -5.5, 5.5 }, 0.12, 0.15, 2, 0.7, "mud", 0.6, 0.02)));
            var setup = new StorySetup { Fighters = built.Fighters, View = View };
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(22, 14, works),
                Place = "byeokjegwan",
                Formation = StoryWorldBits.Formation(new SideOrder { Front = 0, Layout = built.RedLayout }, new SideOrder { Front = 0, Layout = built.BlueLayout }),
            };
            setup.Player = built.Player;
            setup.Comrades = built.Comrades;
            setup.Slot = new StorySlot(slot[0], slot[1]);
            return setup;
        }
    }

    public sealed class UlsanBattle : StoryBattle
    {
        private const double SpecYear = 1598;
        private const double WallX = 0;
        private const double WallHeight = 6;
        private const double WallWalk = 2.5;
        private static readonly double[] Ladders = { -5, 0, 5 };
        private const double ColumnFront = -6;
        private static readonly string[] Southern = { "swordShield", "swordShield", "swordShield", "swordShield", "spear", "spear", "spear", "spear", "langxian", "dao", "dao", "langxian", "spear", "spear", "spear", "spear", "dao", "dao" };
        private static readonly string[] Northern = { "swordShield", "swordShield", "swordShield", "swordShield", "spear", "spear", "spear", "spear", "dao", "dao", "dao", "dao", "spear", "spear", "spear", "spear", "dao", "dao" };
        private const int GunCount = 8;
        private const double GunX = -14;
        private const double GunFrom = -7;
        private const double GunTo = 7;
        private static readonly double[][] Officers = { new[] { -15.0, -2 }, new[] { -15.0, 2 } };
        private static readonly (string Style, double Z)[] Front =
        {
            ("yari", -5.6), ("yari", -4.4), ("yari", -0.6), ("yari", 0.6), ("matchlock", 4.4), ("matchlock", 5.6), ("matchlock", -8), ("matchlock", -2.5), ("archerYumi", -2), ("matchlock", 2.5), ("archerYumi", 2), ("matchlock", 8), ("matchlock", -7),
        };
        private static readonly (string Style, double Z)[] Back = { ("katana", -5), ("naginata", 0), ("katana", 5) };
        private const double FrontAt = 0.4;
        private const double BackAt = 1.7;

        private static readonly Dictionary<string, double[]> Rows = new Dictionary<string, double[]>
        {
            ["front"] = new[] { -6, -0.65 }, ["second"] = new[] { -7.6, -0.65 }, ["rear"] = new[] { -12.4, -0.65 }, ["squadLeader"] = new[] { -7.6, 1.95 }, ["officer"] = new[] { -15, 2.0 },
        };

        private readonly StoryBattleKit _k;
        // Katō's men under his colours: black lacquer, white (scenarios.js's sides carry no Katō: a plain dark tint).
        private readonly DataNode _colours = StoryColours.Side("#18181c", "#d8d4c8", "#e8e4dc");

        public UlsanBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "ulsan";
            N = 5;
            Year = SpecYear;
            Title = StoryName.Of("蔚山", "Ulsan");
            Seconds = 180;
            View = StoryWorldBits.View("sarhu", StoryWorldBits.Weather(12, 100, 0.55, 0.65, 0.6), StoryWorldBits.Camera(-0.9, 0.36, 24, 32));
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            Rng random = Rng.Seeded(seed);
            var design = StoryBattleKit.KoreaDesign;
            double halfZ = 9 + 0.5;
            // (The slope up to the wall's foot is left out: the wall stands on the plain, as the regular battles' walls do.)
            StoryWallWorks wall = StoryWalls.WallWorks(WallX, new[] { -halfZ, halfZ }, WallHeight, 0, Ladders, WallWalk);
            var red = new KoreaSide();
            Func<string, string, BodyInputs> ming(string people) => (style, rank) =>
            {
                string r = rank ?? (people == "qi" ? "eliteInfantry" : "brigandine");
                string key = r == "elite" ? "mingElite" : r == "eliteInfantry" ? "mingEliteInfantry" : "mingBrigandine";
                return _k.Cast.MingSoldier(random, style, r, people, design[key]);
            };
            foreach (double z in Ladders)
            {
                bool southern = z == 0;
                Func<string, string, BodyInputs> make = ming(southern ? "qi" : "ming");
                red.Add(StoryKorea.Rows(new[] { ColumnFront, z }, southern ? Southern : Northern, 4, 1.3, 1.6, -1, style => make(style, null)));
            }
            for (int k = 0; k < GunCount; k++) red.Add(ming("ming")("matchlock", null), GunX, GunFrom + ((GunTo - GunFrom) * k) / (GunCount - 1));
            foreach (double[] at in Officers) red.Add(ming("qi")("dao", "elite"), at[0], at[1]);
            KoreaSeat seated = _k.Korea.Seat(life, red, StoryKorea.RowOf(life, Rows), SpecYear, design);
            var blue = new KoreaSide();
            string Rank(string style) => style == "katana" || style == "naginata" ? "samurai" : "ashigaru";
            foreach ((string style, double z) in Front) blue.Add(_k.Cast.SengokuWarrior(random, _colours, style, Rank(style)), wall.Walk[0] + FrontAt, z);
            foreach ((string style, double z) in Back) blue.Add(_k.Cast.SengokuWarrior(random, _colours, style, "samurai"), wall.Walk[0] + BackAt, z);
            KoreaBuilt built = StoryKorea.Assemble(red, blue, "red", seated.Hero, seated.Comrades);
            double[] slot = red.Places[seated.Hero];
            var setup = new StorySetup { Fighters = built.Fighters, View = View };
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(18, 9, wall.Works),
                // The air of Ulsan in the siege's winter (WORLD.heat.climates.ulsan).
                Place = "ulsan",
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = 0, Layout = built.RedLayout },
                    new SideOrder { Front = 0, Layout = built.BlueLayout, Drill = StoryWorldBits.Drill(false) }),
            };
            setup.Player = built.Player;
            setup.Comrades = built.Comrades;
            setup.Slot = new StorySlot(slot[0], slot[1]);
            // A storm (runner.js storyWatchStep): forward to his column's ladder, up it, onto the walk is his duty, not out of his place.
            setup.Storm = true;
            return setup;
        }
    }
}
