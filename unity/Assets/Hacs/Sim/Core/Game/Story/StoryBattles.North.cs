// src/story/battles/06-liaodong.js, 07-sarhu.js and 08-hunriver.js (slice B3-S2), line for line: the story's three Liaodong battles, each listing its men as
// it really stood (every man with his place on the field and his part there, StoryNorth), the hero stood in the place of a man of his rank and the comrades
// still living beside him. Their deploy screens' data is StoryBattlesTables (generated); their setups read the choice through StoryDeploy.Resolve.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    /// <summary>The deploy choice a setup was built with, `{ formation, post }` (JS strings or null).</summary>
    internal static class StoryDeployed
    {
        public static (string Formation, string Post) Of(JsValue resolved)
        {
            JsValue formation = StoryJs.Get(resolved, "formation");
            JsValue post = StoryJs.Get(resolved, "post");
            return (formation.Kind == JsKind.String ? formation.Text : null, post.Kind == JsKind.String ? post.Text : null);
        }

        public static JsValue Value(string formation, string post) => StoryJs.Obj(("formation", formation == null ? JsValue.Null : JsValue.Of(formation)), ("post", post == null ? JsValue.Null : JsValue.Of(post)));
    }

    public sealed class LiaodongBattle : StoryBattle
    {
        private const double SpecYear = 1618;
        private const int Squads = 4;
        private const double SquadWidth = 4.9;
        private const double FrontAt = -6;
        private const double Chief = 4.2;
        private const double Design = 0;
        private const string People = "mingSouth";
        private const double SupportGap = 2.4;

        /// <summary>LIAODONG.supportGap (06-liaodong.js): the second line's gap behind the first (m).</summary>
        public const double SupportGapMetres = SupportGap;
        private const double SquareInside = 1.9;

        private readonly StoryBattleKit _k;
        private readonly double[][] _squad;

        public LiaodongBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "liaodong";
            N = 6;
            Year = SpecYear;
            Title = StoryName.Of("辽东边哨", "A Patrol on the Liaodong Frontier");
            Seconds = 180;
            Deploy = StoryBattlesTables.Deploy("liaodong");
            // The squad of twelve as Qi drew it up (scenarios.js MANDARIN_DUCK): [style, back, across].
            DataNode duck = kit.Scenarios.Tables["MANDARIN_DUCK"];
            _squad = new double[duck.Count][];
            _styles = new string[duck.Count];
            for (int i = 0; i < duck.Count; i++)
            {
                _styles[i] = duck[i][0].Text();
                _squad[i] = new[] { duck[i][1].Number(), duck[i][2].Number() };
            }
        }

        private readonly string[] _styles;

        private static JsValue ViewData() =>
            StoryWorldBits.View("sarhu", StoryWorldBits.Weather(30, 140, 0.7, 0.6, 0.75), StoryWorldBits.Camera(-0.5, 0.42, 26, 34));

        /// <summary>:77 LIAODONG_DEPTH: a squad's depth (m): its leader's place behind its shields.</summary>
        private double Depth
        {
            get
            {
                double depth = double.NegativeInfinity;
                for (int i = 0; i < _squad.Length; i++) depth = Js.Max(depth, _squad[i][0]);
                return depth;
            }
        }

        /// <summary>:86 liaodongSquads(formation): where each squad stands (its shields' middle `at`, the way it faces `face`), and the 哨长's place.</summary>
        public (List<(double[] At, double[] Face)> Squads, double[] Chief) SquadsOf(string formation)
        {
            double Across(double k, double count) => (k - (count - 1) / 2) * SquadWidth;
            var placed = new List<(double[], double[])>();
            if (formation == "support")
            {
                double behind = Depth + SupportGap;
                for (int k = 0; k < Squads; k++) placed.Add((new[] { k < 2 ? FrontAt : FrontAt - behind, Across(k % 2, 2) }, new[] { 1.0, 0 }));
                return (placed, new[] { FrontAt - behind - Chief, 0 });
            }
            if (formation == "square")
            {
                double half = Depth + SquareInside;
                double[] middle = { FrontAt - half, 0 };
                // Left (-z), front (+x), right (+z), rear (-x): squad k's face.
                double[][] faces = { new[] { 0.0, -1 }, new[] { 1.0, 0 }, new[] { 0.0, 1 }, new[] { -1.0, 0 } };
                foreach (double[] face in faces) placed.Add((new[] { middle[0] + face[0] * half, middle[1] + face[1] * half }, face));
                return (placed, middle);
            }
            for (int k = 0; k < Squads; k++) placed.Add((new[] { FrontAt, Across(k, Squads) }, new[] { 1.0, 0 }));
            return (placed, new[] { FrontAt - Chief, 0 });
        }

        /// <summary>:106 liaodongPatrol(random, formation): the patrol, man by man: each squad as Qi drew it up, where its formation stands it; its 哨长.</summary>
        private List<NorthMan> Patrol(Rng random, string formation)
        {
            var plan = SquadsOf(formation);
            var men = new List<NorthMan>();
            for (int squad = 0; squad < Squads; squad++)
            {
                double[] at = plan.Squads[squad].At;
                double[] face = plan.Squads[squad].Face;
                // The squad's right hand (forward x up): +z facing +x.
                double[] right = { -face[1], face[0] };
                for (int m = 0; m < _squad.Length; m++)
                {
                    double back = _squad[m][0], across = _squad[m][1];
                    BodyInputs inputs = _k.Cast.MingSoldier(random, _styles[m], "brigandine", People, Design);
                    // His part: the shields and brushes in front, the spears and guns behind them, the rear pair, the leader at the back.
                    string role = _styles[m] == "dao" ? "lead" : back < 0.5 ? "front" : back < 1.5 ? "second" : "rear";
                    // A man `back` behind the shields stands that far against the squad's face, `across` to its left.
                    men.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = new[] { at[0] - face[0] * back - right[0] * across, at[1] - face[1] * back - right[1] * across }, Role = role, Unit = JsValue.Of(squad) });
                }
            }
            BodyInputs head = _k.Cast.MingSoldier(random, "dao", "brigandine", People, Design);
            var leads = new List<JsValue>();
            for (int squad = 0; squad < Squads; squad++) leads.Add(JsValue.Of(squad));
            men.Add(new NorthMan { Inputs = head, Name = StoryNorth.Name(head), At = plan.Chief, Role = "officer", Unit = JsValue.Of("chief"), Leads = leads });
            return men;
        }

        /// <summary>:131 liaodongRaiders(random): the banner men on foot in loose rows on the rise, the Bayara on horse at its two ends.</summary>
        private List<NorthMan> Raiders(Rng random)
        {
            List<string> styles = StoryNorth.Styles(("spear", 9), ("dao", 7), ("guandao", 4), ("manchuBow", 14));
            var foot = new List<BodyInputs>();
            foreach (string style in styles) foot.Add(_k.Cast.Bannerman(random, style));
            List<double[]> places = StoryNorth.Block(foot.Count, new[] { 16.0, 0 }, 12, 2.0, 2.2);
            var men = new List<NorthMan>();
            for (int index = 0; index < foot.Count; index++) men.Add(new NorthMan { Inputs = foot[index], Name = StoryNorth.Name(foot[index]), At = places[index] });
            List<string> bayara = StoryNorth.Styles(("bayaraBow", 4), ("bayaraLance", 2));
            for (int index = 0; index < bayara.Count; index++)
            {
                BodyInputs inputs = _k.Cast.Bannerman(random, bayara[index], "bayara", null, true);
                double side = index % 2 != 0 ? -1 : 1;
                men.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = new[] { 20 + Math.Floor(index / 2.0) * 2.5, side * 12 } });
            }
            return men;
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            options ??= StorySetupOptions.None;
            Rng random = Rng.Seeded(seed);
            JsValue lifeYear = StoryJs.Get(life, "year");
            double year = lifeYear.IsNullish ? SpecYear : lifeYear.Number;
            (string formation, string post) = StoryDeployed.Of(_k.Deploy.Resolve(AsValue(), life, options.Deploy));
            List<NorthMan> red = Patrol(random, formation);
            List<NorthMan> blue = Raiders(random);
            // His squad: the second from the right of the line as it faces them; at a post he chose, the 哨长's place, or the leader's place of that post's squad.
            int? postSquad = post == "right" ? (formation == "square" ? 2 : formation == "support" ? 1 : Squads - 1) : post == "left" ? 0 : post == "second" ? 2 : (int?)null;
            double[] near;
            if (post == "chief") near = SquadsOf(formation).Chief;
            else if (postSquad.HasValue)
            {
                near = null;
                foreach (NorthMan man in red) if (StoryJs.Same(man.Unit, JsValue.Of(postSquad.Value)) && man.Role == "lead") { near = man.At; break; }
            }
            else near = new[] { FrontAt, -(1 - (Squads - 1) / 2.0) * SquadWidth };
            NorthPlaced placed = _k.North.Place(life, red, near, year, post != null ? (post == "chief" ? "officer" : "lead") : null);
            NorthSides sides = StoryNorth.Sides(red, blue);
            var setup = new StorySetup { Fighters = sides.Fighters, Names = sides.Names };
            Soft stream = StoryWorldBits.Soft(new[] { 1.0, 3.5 }, new[] { -16.0 - 1, 16.0 + 1 }, 0.08, 0.15, 1.2, 0.8, "mud", 0.6, 0.25, "x", "depth", "firm", "viscosity", "footing", "surface", "edge", "water", "z");
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(30, 16, StoryWorldBits.SoftWorks(stream)),
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = 0, Layout = sides.RedLayout, Loose = 0.08, Drill = StoryWorldBits.Drill(false, squad: true, holdFire: true) },
                    new SideOrder { Front = 0, Layout = sides.BlueLayout, Loose = 0.6 }),
                Place = "sarhu",
                Climate = "liaodong1618",
            };
            setup.View = ViewData();
            setup.Deploy = StoryDeployed.Value(formation, post);
            setup.Player = placed.Player;
            setup.Comrades = placed.Comrades;
            setup.Squad = placed.Squad;
            setup.Slot = placed.Slot;
            return setup;
        }
    }

    public sealed class SarhuBattle : StoryBattle
    {
        private const double SpecYear = 1619;

        /// <summary>SARHU1619.ridge.from and .hillside.from (07-sarhu.js:68-69): where the ridge and the hillside rise from the valley floor (m in x).</summary>
        public const double RidgeFrom = 2, HillsideFrom = -8;
        private static readonly double[] Files = { -4, -2.4 };
        private const double Pitch = 2.4;
        private const double Head = 12;
        // The column closed up: its foot four files abreast across the valley floor.
        private static readonly double[] ClosedFiles = { -5.6, -4, -2.4, -0.8 };
        private const double RiderGap = 3;
        private static readonly string[] Household = { "dao", "spear", "dao" };

        private static readonly (string Unit, string Rank, string People, string[] Styles)[] Companies =
        {
            ("zhejiang", "brigandine", "mingSouth", new[] { "spear", "matchlock", "swordShield" }),
            ("south1", "brigandine", "mingSouth", new[] { "spear", "swordShield", "spear", "dao", "swordShield", "mingBow", "spear" }),
            ("south2", "garrison", "mingSouth", new[] { "spear", "dao", "spear", "mingBow", "spear", "dao", "spear", "mingBow" }),
        };

        private const double RidgeDesign = 2;
        private static readonly double[] FlankDesigns = { 4, 5 };
        private const double Signal = 3;

        private readonly StoryBattleKit _k;

        public SarhuBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "sarhu";
            N = 7;
            Year = SpecYear;
            Title = StoryName.Of("萨尔浒·阿布达里冈", "Sarhu: the Ridge of Abdali");
            Seconds = 240;
            Deploy = StoryBattlesTables.Deploy("sarhu");
        }

        private static JsValue ViewData() =>
            StoryWorldBits.View("sarhu", StoryWorldBits.Weather(12, 95, 0.6, 0.6, 0.65), StoryWorldBits.Camera(-0.5, 0.45, 30, 38));

        /// <summary>:83 sarhu1619Column(random, formation): the column: its riders at the head, then each company two abreast (or, `closed`, four), head to tail; each man's part in it.</summary>
        private List<NorthMan> Column(Rng random, string formation)
        {
            double[] files = formation == "closed" ? ClosedFiles : Files;
            int abreast = files.Length;
            var men = new List<NorthMan>();
            for (int index = 0; index < Household.Length; index++)
            {
                BodyInputs inputs = _k.Cast.MingHorseman(random, Household[index]);
                double[] at = { Files[index % 2], Head + RiderGap + Math.Floor(index / 2.0) * RiderGap };
                if (index == 0)
                {
                    men.Add(new NorthMan { Inputs = _k.Cast.With(inputs, ("name", "Liu Ting")), Name = StoryName.Of("刘綎", "Liu Ting"), At = at, Role = "officer", Unit = JsValue.Of("household"), Named = true });
                    continue;
                }
                men.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = at, Role = "rear", Unit = JsValue.Of("household") });
            }
            int rank = 0;
            foreach ((string unit, string kit, string people, string[] styles) in Companies)
            {
                for (int index = 0; index < styles.Length; index++)
                {
                    BodyInputs inputs = _k.Cast.MingSoldier(random, styles[index], kit, people);
                    int row = rank + index / abreast;
                    // His part: the company's first man leads it; the first file its front, the others its second; its last rank its rear.
                    int last = (styles.Length - 1) / abreast;
                    int file = (index + 1) % abreast;
                    string role = index == 0 ? "lead" : index / abreast == last ? "rear" : file == 0 ? "front" : "second";
                    men.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = new[] { files[file], Head - row * Pitch }, Role = role, Unit = JsValue.Of(unit) });
                }
                rank += (int)Math.Ceiling(styles.Length / (double)abreast);
            }
            return men;
        }

        /// <summary>:114 sarhu1619Jin(random): the Jin: Hong Taiji's on the ridge, Daišan's on the hillside, his horse behind them.</summary>
        private List<NorthMan> Jin(Rng random)
        {
            List<NorthMan> Block(List<string> styles, double[] at, double perRow, double spacing, double rowSpacing, double back, Func<string, int, BodyInputs> make)
            {
                List<double[]> places = StoryNorth.Block(styles.Count, at, perRow, spacing, rowSpacing, back);
                var block = new List<NorthMan>();
                for (int index = 0; index < styles.Count; index++)
                {
                    BodyInputs inputs = make(styles[index], index);
                    block.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = places[index] });
                }
                return block;
            }
            List<NorthMan> ridge = Block(StoryNorth.Styles(("spear", 12), ("dao", 6), ("guandao", 6), ("manchuBow", 16)), new[] { 15.0, 0 }, 14, 2.4, 2.4, 1, (style, index) => _k.Cast.Bannerman(random, style, "banner", RidgeDesign));
            // Hong Taiji among his men on the ridge top (born November 1592: twenty-six).
            ridge[0].Inputs = _k.Cast.With(ridge[0].Inputs, ("name", "Hong Taiji"), ("age", 26.0));
            ridge[0].Name = StoryName.Of("皇太极", "Hong Taiji");
            List<NorthMan> flank = Block(StoryNorth.Styles(("spear", 6), ("dao", 4), ("manchuBow", 8)), new[] { -15.0, 0 }, 9, 2.4, 2.4, -1, (style, index) => _k.Cast.Bannerman(random, style, "banner", FlankDesigns[index % FlankDesigns.Length]));
            List<NorthMan> horse = Block(StoryNorth.Styles(("bayaraLance", 5), ("bayaraBow", 5)), new[] { -21.0, 0 }, 10, 3, 3, -1, (style, index) => _k.Cast.Bannerman(random, style, "bayara", null, true));
            // Daišan at the head of his horse (born 1583: thirty-five).
            horse[0].Inputs = _k.Cast.With(horse[0].Inputs, ("name", "Daišan"), ("age", 35.0));
            horse[0].Name = StoryName.Of("代善", "Daišan");
            var jin = new List<NorthMan>(ridge);
            jin.AddRange(flank);
            jin.AddRange(horse);
            return jin;
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            options ??= StorySetupOptions.None;
            Rng random = Rng.Seeded(seed);
            JsValue lifeYear = StoryJs.Get(life, "year");
            double year = lifeYear.IsNullish ? SpecYear : lifeYear.Number;
            (string formation, string post) = StoryDeployed.Of(_k.Deploy.Resolve(AsValue(), life, options.Deploy));
            List<NorthMan> red = Column(random, formation);
            List<NorthMan> blue = Jin(random);
            // A junior man of the column: in its middle company, the southern regulars'; at a post he chose, that post's unit (the riders nearest Liu Ting; the last company's head).
            string unit = post == "head" ? "household" : post == "tail" ? "south2" : "south1";
            var ofUnit = new List<NorthMan>();
            foreach (NorthMan man in red) if (StoryJs.Same(man.Unit, unit)) ofUnit.Add(man);
            double[] near = post == "head" ? red[0].At : post == "tail" ? ofUnit[0].At : ofUnit[(int)Math.Floor(ofUnit.Count / 2.0)].At;
            NorthPlaced placed = post == "head" ? _k.North.Place(life, red, near, year, null, JsValue.Of(unit))
                : post == "tail" ? _k.North.Place(life, red, near, year, "lead", JsValue.Of(unit))
                : _k.North.Place(life, red, near, year);
            NorthSides sides = StoryNorth.Sides(red, blue);
            var setup = new StorySetup { Fighters = sides.Fighters, Names = sides.Names };
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                // The valley's floor (the ridge and the hillside not raised): a plain field.
                Arena = StoryWorldBits.Arena(30, 20, new Works { Ditches = new List<Ditch>() }),
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = 0, Layout = sides.RedLayout, Loose = 0.3 },
                    new SideOrder { Front = 0, Layout = sides.BlueLayout, Loose = 0.6, Ambush = new AmbushOrder { Signal = Signal } }),
                Place = "sarhu",
                Climate = "abdali1619",
            };
            setup.View = ViewData();
            setup.Deploy = StoryDeployed.Value(formation, post);
            setup.Player = placed.Player;
            setup.Comrades = placed.Comrades;
            setup.Squad = placed.Squad;
            setup.Slot = placed.Slot;
            return setup;
        }
    }

    public sealed class HunRiverBattle : StoryBattle
    {
        private const double SpecYear = 1621;
        private const double FormUp = 60;
        private const double OfficerAt = 10;

        // The camp's men, each [unit, kit rank, style, x, z, part]: x toward the Jin's main side (+x, the river's), z across.
        public static readonly (string Unit, string Rank, string Style, double X, double Z, string Part)[] Camp =
        {
            ("zhejiang", "brigandine", "spear", 6.6, -4.5, "front"), ("zhejiang", "brigandine", "langxian", 6.6, -1.5, "front"),
            ("zhejiang", "brigandine", "swordShield", 6.6, 1.5, "front"), ("zhejiang", "brigandine", "spear", 6.6, 4.5, "front"),
            ("zhejiang", "brigandine", "dao", 6.1, -0.8, "second"), ("zhejiang", "brigandine", "dao", 6.1, 0.8, "second"),
            ("zhejiang", "brigandine", "dao", 4.4, 0, "lead"),
            ("zhejiang", "brigandine", "spear", 3, -6.6, "front"), ("zhejiang", "brigandine", "dao", -3, -6.6, "front"),
            ("zhejiang", "brigandine", "spear", 0, 6.6, "front"),
            ("household", "elite", "guandao", 3.4, 1.6, "officer"),
            ("household", "elite", "dao", -6.1, -0.8, "front"), ("household", "elite", "dao", -6.1, 0.8, "front"),
            ("household", "elite", "guandao", 3.4, -1.6, "named:qiJin"), ("household", "elite", "swordShield", 0, 1.2, "named:tong"),
            ("household", "elite", "guandao", -1.2, -1, "named:chen"),
            ("sichuan", "garrison", "spear", -6.6, 0, "front"), ("sichuan", "garrison", "spear", -3, 6.6, "front"),
        };

        // How the camp's men may stand (the deploy screen's `formation`): each the places it changes in `camp` (its index: [x, z, part]).
        private static readonly Dictionary<string, Dictionary<int, (double X, double Z, string Part)>> Formations = new Dictionary<string, Dictionary<int, (double, double, string)>>
        {
            ["stood"] = new Dictionary<int, (double, double, string)>(),
            ["square"] = new Dictionary<int, (double, double, string)> { [1] = (0, -6.6, "front"), [2] = (3, 6.6, "front") },
            ["reserve"] = new Dictionary<int, (double, double, string)> { [1] = (1.6, -0.9, "second"), [2] = (1.6, 0.9, "second"), [16] = (1.6, -2.7, "second"), [17] = (1.6, 2.7, "second") },
        };

        // Where an officer stands (the deploy screen's `post`): behind the face he holds.
        private static readonly Dictionary<string, double[]> Posts = new Dictionary<string, double[]>
        {
            ["main"] = new[] { 3.4, 1.6 }, ["rear"] = new[] { -3.4, -1.6 }, ["side"] = new[] { -1.6, 3.4 }, ["reserve"] = new[] { 0.0, -2.7 },
        };

        private static readonly Dictionary<string, (string Zh, string En)> Named = new Dictionary<string, (string, string)>
        {
            ["qiJin"] = ("戚金", "Qi Jin"), ["tong"] = ("童仲揆", "Tong Zhongkui"), ["chen"] = ("陈策", "Chen Ce"),
        };

        private static readonly Dictionary<string, string> People = new Dictionary<string, string> { ["zhejiang"] = "qi", ["household"] = "mingSouth", ["sichuan"] = "mingSouth" };
        private static readonly Dictionary<string, double> Design = new Dictionary<string, double> { ["brigandine"] = 0, ["elite"] = 0, ["garrison"] = 1 };
        private const double Discipline = 1;
        private const double InnerCount = 30;
        private static readonly double[] Rings = { FormUp, FormUp + 3 };
        private const double HorseRing = FormUp + 6.5;

        private readonly StoryBattleKit _k;
        private readonly double _march;

        public HunRiverBattle(StoryBattleKit kit)
        {
            _k = kit;
            // s: the walk in from there at a drilled line's steady pace (formation.js DRILL).
            _march = Js.Round(FormUp / kit.Ai.Formation.Drill.Pace);
            Id = "hunriver";
            N = 8;
            Year = SpecYear;
            Title = StoryName.Of("浑河血战", "The Hun River");
            // The walk in from the form-up line, and the fight's five minutes.
            Seconds = 300 + _march;
            Deploy = StoryBattlesTables.Deploy("hunriver");
        }

        private static JsValue ViewData() => StoryJs.Obj(("scene", JsValue.Of("sarhu")), ("weather", JsValue.Null), ("camera", StoryWorldBits.Camera(-0.5, 0.55, 30, 40)));

        /// <summary>:101 hunriverCamp(random, formation, post): the camp's men, each in his place: as the camp stood, or drawn up as `formation` says, the officer's place at `post`.</summary>
        private List<NorthMan> CampMen(Rng random, string formation, string post)
        {
            Formations.TryGetValue(formation ?? "", out var moved);
            var men = new List<NorthMan>();
            for (int index = 0; index < Camp.Length; index++)
            {
                var entry = Camp[index];
                double x, z;
                string part;
                if (index == OfficerAt)
                {
                    double[] spot = Posts.TryGetValue(post ?? "", out double[] chosen) ? chosen : Posts["main"];
                    (x, z, part) = (spot[0], spot[1], entry.Part);
                }
                else if (moved != null && moved.TryGetValue(index, out var changed)) (x, z, part) = changed;
                else (x, z, part) = (entry.X, entry.Z, entry.Part);
                BodyInputs inputs = _k.Cast.MingSoldier(random, entry.Style, entry.Rank, People[entry.Unit], Design[entry.Rank]);
                if (part.StartsWith("named:", StringComparison.Ordinal))
                {
                    var name = Named[part.Substring(6)];
                    men.Add(new NorthMan { Inputs = _k.Cast.With(inputs, ("name", name.En)), Name = StoryName.Of(name.Zh, name.En), At = new[] { x, z }, Role = "officer", Unit = JsValue.Of(entry.Unit), Named = true });
                    continue;
                }
                // The officer's place behind the main face commands the Zhejiang men there (and the camp's others: its few, all his to hold).
                List<JsValue> leads = part == "officer" ? new List<JsValue> { JsValue.Of("zhejiang"), JsValue.Of("household"), JsValue.Of("sichuan") } : null;
                men.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = new[] { x, z }, Role = part, Unit = JsValue.Of(entry.Unit), Leads = leads });
            }
            return men;
        }

        /// <summary>:122 hunriverJin(random): the Jin round it: the banner men in two rings (the hand-to-hand men inside, the archers out), the horse beyond.</summary>
        private List<NorthMan> Jin(Rng random)
        {
            List<string> styles = StoryNorth.Styles(("spear", 18), ("dao", 9), ("guandao", 7), ("manchuBow", 22));
            // `.sort((a, b) => (a === 'manchuBow') - (b === 'manchuBow'))`: the bows last, the rest as they were.
            Js.StableSort(styles, (a, b) => (a == "manchuBow" ? 1 : 0) - (b == "manchuBow" ? 1 : 0));
            List<double[]> Ring(int count, double radius, double offset = 0)
            {
                var ring = new List<double[]>(count);
                for (int index = 0; index < count; index++)
                {
                    double angle = ((index + offset) / count) * Math.PI * 2;
                    ring.Add(new[] { radius * JsMath.Cos(angle), radius * JsMath.Sin(angle) });
                }
                return ring;
            }
            var places = Ring((int)InnerCount, Rings[0]);
            places.AddRange(Ring(styles.Count - (int)InnerCount, Rings[1], 0.5));
            var jin = new List<NorthMan>();
            for (int index = 0; index < styles.Count; index++)
            {
                BodyInputs inputs = _k.Cast.Bannerman(random, styles[index]);
                jin.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = places[index] });
            }
            List<string> riders = StoryNorth.Styles(("bayaraLance", 6), ("bayaraBow", 6));
            List<double[]> horsePlaces = Ring(riders.Count, HorseRing, 0.25);
            for (int index = 0; index < riders.Count; index++)
            {
                BodyInputs inputs = _k.Cast.Bannerman(random, riders[index], "bayara", null, true);
                jin.Add(new NorthMan { Inputs = inputs, Name = StoryNorth.Name(inputs), At = horsePlaces[index] });
            }
            return jin;
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            options ??= StorySetupOptions.None;
            Rng random = Rng.Seeded(seed);
            JsValue lifeYear = StoryJs.Get(life, "year");
            double year = lifeYear.IsNullish ? SpecYear : lifeYear.Number;
            (string formation, string post) = StoryDeployed.Of(_k.Deploy.Resolve(AsValue(), life, options.Deploy));
            List<NorthMan> red = CampMen(random, formation, post ?? "main");
            List<NorthMan> blue = Jin(random);
            // His place: on the main face, where Qi Jin stood; at a post he chose, the officer's place behind that face.
            NorthPlaced placed = post != null ? _k.North.Place(life, red, Posts[post], year, "officer") : _k.North.Place(life, red, new[] { 4.4, 0 }, year);
            NorthSides sides = StoryNorth.Sides(red, blue);
            var setup = new StorySetup { Fighters = sides.Fighters, Names = sides.Names };
            var guns = new List<GunOrder>();
            if (!options.NoGuns)
            {
                // (The camp is cast first: a crew man's place in `camp` is his fighter's index.)
                guns.Add(new GunOrder { Kind = "folangji", At = new[] { 7.0, 0 }, Facing = new[] { 1.0, 0 }, Arc = 1.1, Crew = new[] { 4.0, 5 } });
                guns.Add(new GunOrder { Kind = "folangji", At = new[] { -7.0, 0 }, Facing = new[] { -1.0, 0 }, Arc = 1.1, Crew = new[] { 11.0, 12 } });
            }
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                // The plain round the camp out past the horse's ring.
                Arena = StoryWorldBits.Arena(FormUp + 15, FormUp + 15),
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = 0, Layout = sides.RedLayout, Loose = 0.1, Drill = StoryWorldBits.Drill(false), Discipline = Discipline },
                    new SideOrder { Front = 0, Layout = sides.BlueLayout, Loose = 0.5 }),
                Place = "sarhu",
                Climate = "hunriver1621",
                // (Judged on strength left only after the walk in and the battle's own time: battleend.js.)
                TimeLimit = BattleEndSpec.TimeLimit + _march,
                Artillery = guns,
            };
            setup.View = ViewData();
            setup.Deploy = StoryDeployed.Value(formation, post);
            setup.Player = placed.Player;
            setup.Comrades = placed.Comrades;
            setup.Squad = placed.Squad;
            setup.Slot = placed.Slot;
            return setup;
        }
    }
}
