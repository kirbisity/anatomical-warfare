// src/story/battles/03-pyongyang.js (slice B3-S2), line for line: Chapter 3, 8 February 1593, the storming of Pyongyang's walls. The southern troops go
// up three ladders against Konishi's garrison on one stretch of wall: 60 Ming (three columns of 17, eight fowling pieces behind, an officer, the
// retainers and two guns' crews) against 18 Japanese. The columns form up 120 m from the wall's foot and cross the open ground under its shot.
// The ground the columns cross is the place's own (places/pyongyang.js pyongyangPlan().outside): lane B7's, held by StoryPending.PyongyangOutside
// until it lands, so this battle is made up to that point and no further.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    public sealed class PyongyangBattle : StoryBattle
    {
        private const double SpecYear = 1593;
        // m from the wall's foot: where the columns form up, and where the stretch's guns are laid.
        private const double FormUp = 120;
        private const double GunsAt = 130;
        // (The wall's foot: x = 1, the attackers' side -x; the columns' first row at the form-up line.)
        private const double ColumnFront = 1 - FormUp;
        private static readonly double[] Ladders = { -6, 0, 6 };
        private static readonly string[] ColumnStyles = { "swordShield", "swordShield", "swordShield", "swordShield", "spear", "spear", "spear", "spear", "langxian", "dao", "dao", "langxian", "spear", "spear", "spear", "spear", "dao" };
        private const double Abreast = 4;
        private const int GunCount = 8;
        private const double GunX = ColumnFront - 5;
        private const double GunFrom = -7;
        private const double GunTo = 7;
        private static readonly double[] Officer = { ColumnFront - 4.5, 0 };
        // The generals' household men on the flanks of each ladder's column's front rank, two to a ladder, in crimson lamellar or crimson brigandine.
        private static readonly string[] RetainerStyles = { "guandao", "dao" };
        private static readonly double[] RetainerDesigns = { 5, 0 };
        private const double RetainerAhead = 0;
        private const double RetainerApart = 2.6;
        // Within each column: its two dao men are retainers too, and its second rank (the spears) wears the brigandine under the bell helmet.
        private static readonly double[] BrigandineDesigns = { 0, 2 };
        private static readonly Dictionary<double, double> Masked = new Dictionary<double, double> { [0] = 3, [2] = 4 };
        private static readonly (string Kind, double[] At, double[] Facing, double Arc, double Crew, string Load)[] Guns =
        {
            ("folangji", new[] { 1 - GunsAt, -4.0 }, new[] { 1.0, 0 }, 0.7, 2, "ball"),
            ("dajiangjun", new[] { 1 - GunsAt - 0.2, 4.0 }, new[] { 1.0, 0 }, 0.5, 4, "ball"),
        };

        private static readonly (string Style, double Z)[] Front =
        {
            ("yari", -6.6), ("yari", -5.4), ("yari", -0.6), ("yari", 0.6), ("yari", 5.4), ("yari", 6.6), ("matchlock", -8.2), ("archerYumi", -3.8), ("matchlock", -3), ("archerYumi", -2.2),
            ("matchlock", 2.2), ("archerYumi", 3), ("matchlock", 3.8), ("matchlock", 8.2),
        };

        private static readonly (string Style, double Z)[] Back = { ("katana", -6), ("naginata", -1), ("katana", 1), ("spear", 6) };

        private static readonly Dictionary<string, double[]> Rows = new Dictionary<string, double[]>
        {
            ["front"] = new[] { ColumnFront, -0.65 }, ["second"] = new[] { ColumnFront - 1.6, -0.65 }, ["rear"] = new[] { ColumnFront - 6.4, 0.0 },
            ["squadLeader"] = new[] { ColumnFront - 1.6, 1.95 }, ["officer"] = new[] { ColumnFront - 4.5, 0.0 },
        };

        private readonly StoryBattleKit _k;
        // The Japanese army's colours at Pyongyang (scenarios.js SEKIGAHARA_WEST: black and blue).
        private readonly DataNode _colours = StoryColours.Side("#1c2030", "#2a4a9a", "#1f3f8a");

        public PyongyangBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "pyongyang";
            N = 3;
            Year = SpecYear;
            Title = StoryName.Of("平壤登城", "The walls of Pyongyang");
            // The march across the approach at the drill's pace, and the storm's three minutes.
            Seconds = 180 + March(kit);
            // The place: the wall, its gate and the ground before it (places/pyongyang.js), walked before and after the battle (`roam`).
            View = StoryJs.Obj(("scene", JsValue.Of("pyongyang")), ("roam", JsValue.Of("pyongyang")), ("camera", StoryWorldBits.Camera(-0.9, 0.38, 22, 30)));
        }

        /// <summary>:61 PYONGYANG_MARCH: s, the march across the approach at the drill's pace.</summary>
        private static double March(StoryBattleKit kit) => Js.Round(FormUp / kit.Ai.Formation.Drill.Pace);

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            options ??= StorySetupOptions.None;
            Rng random = Rng.Seeded(seed);
            var design = StoryBattleKit.KoreaDesign;
            StoryWallWorks wall = StoryWalls.WallWorks(1, new[] { -9 - 0.5, 9 + 0.5 }, 4.5, 0, Ladders);
            BodyInputs Southern(string style, string rank = "eliteInfantry") => _k.Cast.MingSoldier(random, style, rank, "qi", design[rank == "elite" ? "mingElite" : "mingEliteInfantry"]);
            var red = new KoreaSide();
            var columns = new List<int>();
            foreach (double z in Ladders)
            {
                columns.Add(red.Men.Count);
                red.Add(StoryKorea.Rows(new[] { ColumnFront, z }, ColumnStyles, Abreast, 1.3, 1.6, -1, style => Southern(style)));
            }
            // The column's own men re-kitted (no draw of the random stream: the cast is the same men at every seed).
            foreach (int first in columns)
            {
                for (int k = 0; k < ColumnStyles.Length; k++)
                {
                    BodyInputs man = red.Men[first + k];
                    if (ColumnStyles[k] == "dao") man.Outfit = BodyOutfit.JsLiteral(("kind", "mingElite"), ("design", RetainerDesigns[k % 2]));
                    else if (Math.Floor(k / Abreast) == 1) man.Outfit = BodyOutfit.JsLiteral(("kind", "mingBrigandine"), ("design", BrigandineDesigns[k % 2]));
                    else continue;
                    man.SetKey("outfit");
                }
            }
            for (int k = 0; k < GunCount; k++) red.Add(Southern("matchlock"), GunX, GunFrom + ((GunTo - GunFrom) * k) / (GunCount - 1));
            red.Add(Southern("dao", "elite"), Officer[0], Officer[1]);
            // Each gun's crew behind it (physics/artillery.js postOf puts them at their posts on the first step).
            var guns = new List<GunOrder>();
            if (!options.NoGuns)
            {
                foreach ((string kind, double[] at, double[] facing, double arc, double crewSize, string load) in Guns)
                {
                    var crew = new double[(int)crewSize];
                    for (int k = 0; k < crew.Length; k++)
                    {
                        crew[k] = red.Men.Count;
                        red.Add(Southern("dao"), at[0] - 0.9 - 0.6 * Math.Floor(k / 2.0), at[1] + (k % 2 != 0 ? 0.8 : -0.8));
                    }
                    guns.Add(new GunOrder { Kind = kind, At = at, Facing = facing, Arc = arc, Load = load, Crew = crew });
                }
            }
            KoreaSeat seated = _k.Korea.Seat(life, red, StoryKorea.RowOf(life, Rows), SpecYear, design);
            var blue = new KoreaSide();
            string Rank(string style) => style == "katana" || style == "naginata" || style == "spear" ? "samurai" : "ashigaru";
            foreach ((string style, double z) in Front) blue.Add(_k.Cast.SengokuWarrior(random, _colours, style, Rank(style)), wall.Walk[0] + 0.45, z);
            foreach ((string style, double z) in Back) blue.Add(_k.Cast.SengokuWarrior(random, _colours, style, "samurai"), wall.Walk[0] + 1.9, z);
            // The samurai on the wall in the masked kabuto: the crescent and the sun disc given the masked designs of the same harness.
            foreach (BodyInputs man in blue.Men)
            {
                if (man.Outfit?.Kind == "samurai" && man.Outfit.Design.HasValue && Masked.TryGetValue(man.Outfit.Design.Value, out double masked))
                {
                    man.Outfit = BodyOutfit.JsWith(man.Outfit, ("design", masked));
                    man.SetKey("outfit");
                }
            }
            // The retainers, from a stream of their own (the rest of the cast is as it was at every seed).
            Rng household = Rng.Seeded(seed + 7919);
            foreach (double z in Ladders)
            {
                for (int k = 0; k < RetainerStyles.Length; k++) red.Add(_k.Cast.MingSoldier(household, RetainerStyles[k], "elite", "qi", RetainerDesigns[k % 2]), ColumnFront + RetainerAhead, z + (k != 0 ? RetainerApart : -RetainerApart));
            }
            KoreaBuilt built = StoryKorea.Assemble(red, blue, "red", seated.Hero, seated.Comrades);
            double[] slot = red.Places[seated.Hero];
            // (The ground the columns cross is the place's own outside field, drawn and stood on alike: physics/fieldworks.js `ground`.)
            Works works = new Works { Ditches = wall.Works.Ditches, Walls = wall.Works.Walls, Ladders = wall.Works.Ladders, Ground = new List<Ground> { StoryPending.PyongyangOutside() }, PlaceDraws = true };
            var setup = new StorySetup { Fighters = built.Fighters, View = View };
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(FormUp + 15, 9, works),
                Place = "pyongyang",
                // (Judged on strength left only after the march and the battle's own time: battleend.js.)
                TimeLimit = BattleEndSpec.TimeLimit + March(_k),
                // (Red is cast first: a crew man's index in red is his fighter's.)
                Artillery = guns,
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = 0, Layout = built.RedLayout, Discipline = 1 },
                    // The garrison holds the walk (formation.js drill, advance false): each man at his place, fighting whoever comes up to it.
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
