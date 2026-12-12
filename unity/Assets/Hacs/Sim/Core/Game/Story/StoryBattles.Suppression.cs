// src/story/battles/01-suppression.js (slice B3-S2), line for line: Story mode, Level 1 (c. 1587), the "bandit" suppression. A garrison company (28 men
// and riders at one man in four) walks up to a column of starving refugees (60 of an age to stand against it), the hero in its line, his brother in
// the column. The men are as cast, the ratio as stated; nothing is tuned to an outcome. Its cast draws from the seeded stream in the source's order.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    public sealed class SuppressionBattle : StoryBattle
    {
        // :24 SUPPRESSION: the company at one man in four (112 / 4): the foot in three ranks, and the riders.
        private static readonly (int Count, string[] Styles)[] Ranks =
        {
            (9, new[] { "spear" }),
            (8, new[] { "spear" }),
            (8, new[] { "dao", "mingBow", "dao", "mingBow" }),
        };

        private static readonly string[] Riders = { "dao", "spear", "spear" };
        private const int Refugees = 60;
        private static readonly (double Share, string Style)[] Arms = { (0.7, "unskilled"), (0.15, "staff"), (0.15, "knife") };
        private const double Spacing = 1.1;
        private const double RowSpacing = 1.3;
        private const double GarrisonFront = 9;
        private const double RefugeesFront = 7;
        private const double CrowdPerRow = 12;
        private const double CrowdLoose = 0.75;

        private static readonly string[][] Surnames =
        {
            new[] { "王", "Wang" }, new[] { "李", "Li" }, new[] { "张", "Zhang" }, new[] { "刘", "Liu" }, new[] { "陈", "Chen" }, new[] { "杨", "Yang" }, new[] { "赵", "Zhao" }, new[] { "黄", "Huang" },
            new[] { "周", "Zhou" }, new[] { "吴", "Wu" }, new[] { "徐", "Xu" }, new[] { "朱", "Zhu" }, new[] { "楼", "Lou" }, new[] { "金", "Jin" }, new[] { "何", "He" }, new[] { "郭", "Guo" },
        };

        private static readonly string[][] SoldierNames =
        {
            new[] { "大", "Da" }, new[] { "二", "Er" }, new[] { "三", "San" }, new[] { "四", "Si" }, new[] { "五", "Wu" }, new[] { "阿六", "Aliu" }, new[] { "虎", "Hu" }, new[] { "宝", "Bao" },
            new[] { "顺", "Shun" }, new[] { "贵", "Gui" }, new[] { "福", "Fu" }, new[] { "明", "Ming" },
        };

        private static readonly string[][] RefugeeNames =
        {
            new[] { "老三", "Laosan" }, new[] { "二郎", "Erlang" }, new[] { "小六", "Xiaoliu" }, new[] { "大狗", "Dagou" }, new[] { "拴柱", "Shuanzhu" }, new[] { "铁柱", "Tiezhu" },
            new[] { "狗蛋", "Goudan" }, new[] { "老五", "Laowu" }, new[] { "阿根", "Agen" }, new[] { "水生", "Shuisheng" }, new[] { "长生", "Changsheng" }, new[] { "来福", "Laifu" },
        };

        private readonly StoryBattleKit _k;

        public SuppressionBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "suppression";
            N = 1;
            Year = 1587;
            Title = StoryName.Of("剿\"匪\"", "The \"Bandit\" Suppression");
            Seconds = 150;
            View = StoryJs.Obj(
                ("scene", JsValue.Of("plain")),
                ("weather", StoryJs.Obj(("fog", StoryJs.Arr(JsValue.Of(24), JsValue.Of(120))), ("sky", JsValue.Of(0.7)), ("pale", JsValue.Of(0.8)), ("sun", JsValue.Of(1.0)))),
                ("camera", StoryJs.Obj(("yaw", JsValue.Of(-0.5)), ("pitch", JsValue.Of(0.42)), ("distance", JsValue.Of(22)), ("maxDistance", JsValue.Of(28)))));
            // Over when the column is gone from the field: each of its men down, crawling off or fled (not when it first breaks, as a battle is decided).
            Ends = world =>
            {
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "blue" && IntentFns.InFight(world.Fighters[i])) return false;
                return true;
            };
        }

        /// <summary>:50 suppressionPick(list, random): `list[Math.floor(random() * list.length)]`.</summary>
        private static string[] Pick(string[][] list, Rng random) => list[(int)Math.Floor(random.Next() * list.Length)];

        /// <summary>:53 suppressionName(random, given): a name both ways from the tables ({ zh, en }).</summary>
        private static (string Zh, string En) NameOf(Rng random, string[][] given)
        {
            string[] sur = Pick(Surnames, random);
            string[] first = Pick(given, random);
            return (sur[0] + first[0], sur[1] + " " + first[1]);
        }

        /// <summary>:60 suppressionDraw(pairs, random): one of [share, value] pairs by its share.</summary>
        private static string Draw((double Share, string Style)[] pairs, Rng random)
        {
            double roll = random.Next();
            for (int i = 0; i < pairs.Length; i++)
            {
                if (roll < pairs[i].Share) return pairs[i].Style;
                roll -= pairs[i].Share;
            }
            return pairs[pairs.Length - 1].Style;
        }

        /// <summary>:68 suppressionLayout(): the slots of the foot in the formation's `layout` ([back, across], m), in cast order, and the index of each rank's first.</summary>
        private static (List<double[]> Layout, List<int> Firsts) LayoutOf()
        {
            var layout = new List<double[]>();
            var firsts = new List<int>();
            for (int row = 0; row < Ranks.Length; row++)
            {
                firsts.Add(layout.Count);
                int count = Ranks[row].Count;
                for (int index = 0; index < count; index++) layout.Add(new[] { row * RowSpacing, (index - (count - 1) / 2.0) * Spacing });
            }
            return (layout, firsts);
        }

        /// <summary>:79 suppressionBeside(rank, at): the slots beside the hero's in his rank, nearest first: right, left, two right, two left, ... (indices into the rank's men).</summary>
        private static List<int> Beside(int rank, int at)
        {
            int count = Ranks[rank].Count;
            var order = new List<int>();
            for (int step = 1; order.Count < count - 1; step += 1)
            {
                if (at + step < count) order.Add(at + step);
                if (at - step >= 0) order.Add(at - step);
                if (step > count) break;
            }
            return order;
        }

        /// <summary>:92 suppressionBrother(life, random): the brother (life.family.brother): a coal carrier gone hungry with the column, empty-handed.</summary>
        private (BodyInputs Inputs, JsValue Name) Brother(JsValue life, Rng random)
        {
            JsValue family = StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(life, "family"), "brother"), StoryJs.Obj());
            BodyInputs man = StoryPending.StarvedRebel(random);
            JsValue name = StoryJs.Coalesce(StoryJs.Get(family, "name"), StoryName.Of("陈大", "Chen Da"));
            JsValue given = StoryJs.Get(family, "inputs");
            BodyInputs spread = given.IsNullish ? man : BodyInputs.JsSpread(man, StoryJs.InputsOf(given));
            JsValue year = StoryJs.Get(life, "year");
            JsValue born = StoryJs.Get(family, "born");
            // A carrier's back and legs (he carried coal on a pole all his life: `exercise` a labourer's), starved as the rest.
            object age = StoryJs.Truthy(year) && StoryJs.Truthy(born) ? (object)(StoryJs.ToNumber(year) - StoryJs.ToNumber(born)) : (man.Age.HasValue ? (object)man.Age.Value : JsValue.Undefined);
            BodyInputs inputs = _k.Cast.Normalise(_k.Cast.With(spread, ("name", name.IsNullish ? null : StoryJs.Get(name, "en").Text), ("style", "unskilled"), ("age", age), ("exercise", Js.Max(man.Exercise ?? double.NaN, 0.45))));
            return (inputs, name);
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            Rng random = Rng.Seeded(seed);
            (List<double[]> layout, List<int> firsts) = LayoutOf();
            JsValue lifeYear = StoryJs.Get(life, "year");
            double year = lifeYear.IsNullish ? Year : lifeYear.Number;
            var foot = new List<(BodyInputs Inputs, JsValue Name)>();
            // The foot, rank by rank.
            foreach ((int count, string[] styles) in Ranks)
            {
                for (int index = 0; index < count; index++)
                {
                    (string zh, string en) = NameOf(random, SoldierNames);
                    BodyInputs man = _k.Cast.MingSoldier(random, styles[index % styles.Length], "garrison", "mingSouth");
                    foot.Add((_k.Cast.Normalise(_k.Cast.With(man, ("name", en))), StoryName.Of(zh, en)));
                }
            }
            // His place: the rank his life says (front, second, rear), the middle of it.
            JsValue place = StoryJs.Get(life, "place");
            int rank = Math.Max(0, place.Kind == JsKind.String ? Array.IndexOf(new[] { "front", "second", "rear" }, place.Text) : -1);
            int middle = (int)Math.Floor(Ranks[rank].Count / 2.0);
            int heroIndex = firsts[rank] + middle;
            foot[heroIndex] = (_k.Life.HeroInputs(life, year), StoryJs.Get(StoryJs.Get(life, "hero"), "name"));
            // His comrades still living, beside him in his rank, the closest bond nearest.
            var comrades = new OrderedMap<string, int>(true);
            List<int> beside = Beside(rank, middle);
            var living = new List<JsValue>();
            List<JsValue> all = StoryJs.ListOf(StoryJs.Get(life, "comrades")) ?? new List<JsValue>();
            for (int i = 0; i < all.Count; i++) if (StoryJs.Truthy(StoryJs.Get(all[i], "alive"))) living.Add(all[i]);
            Js.StableSort(living, (a, b) => StoryJs.ToNumber(StoryJs.Get(b, "bond")) - StoryJs.ToNumber(StoryJs.Get(a, "bond")));
            for (int order = 0; order < living.Count; order++)
            {
                if (order >= beside.Count) continue;
                int index = firsts[rank] + beside[order];
                foot[index] = (_k.Life.ComradeFighter(living[order], year), StoryJs.Get(living[order], "name"));
                comrades[StoryJs.ToStr(StoryJs.Get(living[order], "id"))] = index;
            }
            var riders = new List<(BodyInputs Inputs, JsValue Name)>();
            for (int index = 0; index < Riders.Length; index++)
            {
                JsValue name = index == 0 ? StoryName.Of("百户", "the Company Commander") : default;
                if (index != 0)
                {
                    (string zh, string en) = NameOf(random, SoldierNames);
                    name = StoryName.Of(zh, en);
                }
                riders.Add((_k.Cast.With(_k.Cast.MingHorseman(random, Riders[index]), ("name", StoryJs.Get(name, "en").Text)), name));
            }
            // The column: its men as the hungry are, armed as they came.
            var column = new List<(BodyInputs Inputs, JsValue Name)>();
            for (int i = 0; i < Refugees; i++)
            {
                (string zh, string en) = NameOf(random, RefugeeNames);
                string style = Draw(Arms, random);
                column.Add((_k.Cast.Normalise(_k.Cast.With(StoryPending.StarvedRebel(random), ("name", en), ("style", style))), StoryName.Of(zh, en)));
            }
            // His brother among them, in the first rows of the crowd.
            (BodyInputs Inputs, JsValue Name) brother = Brother(life, random);
            int brotherAt = (int)Math.Floor(random.Next() * CrowdPerRow * 2);
            column[brotherAt] = brother;
            var red = new List<(BodyInputs Inputs, JsValue Name)>(foot);
            red.AddRange(riders);
            var setup = new StorySetup { Fighters = new List<StoryFighter>() };
            foreach (var man in red) setup.Fighters.Add(new StoryFighter(man.Inputs, "red"));
            foreach (var man in column) setup.Fighters.Add(new StoryFighter(man.Inputs, "blue"));
            foreach (var man in red) setup.Names.Add(man.Name);
            foreach (var man in column) setup.Names.Add(man.Name);
            comrades["brother"] = red.Count + brotherAt;
            double[] heroAt = layout[heroIndex];
            Works works = StoryWorldBits.SoftWorks(StoryWorldBits.Soft(new double[] { 15, 21 }, new double[] { -13, 13 }, 0.22, 0.4, 2, 0.65, "mud", 0.8, 0.03));
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(26, 13, works),
                Formation = StoryWorldBits.Formation(
                    new SideOrder { Front = GarrisonFront, Layout = layout.ToArray(), Loose = 0.08, Drill = StoryWorldBits.Drill(true, charge: 5), Wings = new WingsOrder { Side = 1, Release = 12, By = 30 } },
                    new SideOrder { Front = RefugeesFront, Spacing = Spacing, RowSpacing = RowSpacing, PerRow = CrowdPerRow, Loose = CrowdLoose }),
                Place = "plain",
            };
            setup.View = View;
            setup.Player = heroIndex;
            setup.Comrades = comrades;
            // His place in the line as it was drawn up (red stands at -x: createWorld puts a layout's man at x = -(front + back), z = -across).
            setup.Slot = new StorySlot(-(GarrisonFront + heroAt[0]), -heroAt[1]);
            // The men of his file and rank he would lead as a squad leader: the rank's men either side of him (a ten-man file, 小旗).
            setup.Squad = new List<int>();
            for (int i = 0; i < beside.Count && i < 9; i++) setup.Squad.Add(firsts[rank] + beside[i]);
            return setup;
        }
    }
}
