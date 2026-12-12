// src/scenarios.js:537 qiJiguangLevel({ morale, tactics, weapons, trench }) (slice B3-S2), the level made with each of what won it, or without: the
// part a caller reads of it, its floor (arena, with Qi's trench before the squads where the battle draws them), the sides' orders (the raiders'
// and the squads', drilled under Qi's discipline) and the squads' men. Only the default level's data is in the scenario tables (Content/Scenarios);
// this is the function, over the same tables (QI, QI_DRILL, QI_DISCIPLINE, QI_TRENCH, QI_UNARMED_MIX, WOKOU, WOKOU_RAIDERS_ORDER, SPREAD). The level's
// words and look (title, place, blurb, weather, camera, roster) are the page's, which the story's wokou battle does not read: not held here.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>qiJiguangLevel's options (each on by default).</summary>
    public sealed class QiOptions
    {
        public bool Morale = true;
        public bool Tactics = true;
        public bool Weapons = true;
        public bool Trench = true;
    }

    /// <summary>The level qiJiguangLevel returns, as far as it is read.</summary>
    public sealed class QiLevel
    {
        public string Scene;
        public Arena Arena;
        /// <summary>`formation.red`, `formation.blue`.</summary>
        public SideOrder Red;
        public SideOrder Blue;
        /// <summary>`cast(random).blue`: Qi's squads, each man in the squad's order (`weapons` as given).</summary>
        public Func<Rng, List<BodyInputs>> BlueCast;

        /// <summary>`cast(() => 0.5).blue.map((man) => man.style)`: the squads' styles in order (a constant random draws no man's own: the styles are the squad's).</summary>
        public List<string> BlueStyles;
    }

    public sealed class QiJiguang
    {
        private readonly CastMakers _cast;
        private readonly DataNode _d;

        public QiJiguang(CastMakers cast, ScenariosTables tables)
        {
            _cast = cast;
            _d = tables.Tables;
        }

        /// <summary>:524 qiArmy(random, { weapons }): Qi's army, its squads, and where each man stands (a formation `layout`).</summary>
        private (List<BodyInputs> Men, List<double[]> Layout, List<string> Styles) Army(Func<Rng> random, bool weapons)
        {
            DataNode qi = _d["QI"];
            string[] unarmed = CastMakers.Strings(_d["QI_UNARMED_MIX"]);
            var men = new List<BodyInputs>();
            var layout = new List<double[]>();
            var styles = new List<string>();
            double squads = qi["squads"].Number();
            for (int squad = 0; squad < squads; squad += 1)
            {
                double middle = (squad - (squads - 1) / 2) * qi["squadWidth"].Number();
                int index = 0;
                foreach (DataNode member in qi["squad"].Items)
                {
                    string style = weapons ? member[0].Text() : unarmed[index];
                    styles.Add(style);
                    if (random != null) men.Add(_cast.MingSoldier(random(), style, "eliteInfantry", _d["MING_PEOPLE"]["qi"].Text(), qi["design"]["eliteInfantry"].Number()));
                    layout.Add(new[] { member[1].Number(), middle + member[2].Number() });
                    index += 1;
                }
            }
            return (men, layout, styles);
        }

        private static double SpreadScale(double red, double blue, double factor, double least)
        {
            double gap = red + blue;
            return gap > 0 ? Js.Max(factor, least / gap) : factor;
        }

        /// <summary>:1013 apartScale({ red, blue }, { scene, arena }) with no `spread` of its own: how far apart a battle draws its armies.</summary>
        private double ApartScale(double red, double blue, string scene, double halfX)
        {
            DataNode spread = _d["SPREAD"];
            DataNode room = scene != null && spread["room"].Has(scene) ? spread["room"][scene] : null;
            double before = SpreadScale(red, blue, spread["before"]["factor"].Number(), spread["before"]["least"].Number());
            double fit = room != null ? 1 + (room["halfX"].Number() - halfX) / Js.Max(Js.Max(1e-6, red), blue) : double.PositiveInfinity;
            return Js.Max(before, Js.Min(SpreadScale(red, blue, spread["factor"].Number(), spread["least"].Number()), fit));
        }

        /// <summary>:489 qiTrench(frontAt): Qi's trench where the battle draws the squads' front (the shields' line) to (`frontAt`, m along x).</summary>
        private Works Trench(double frontAt)
        {
            DataNode trench = _d["QI_TRENCH"];
            double before = trench["before"].Number();
            double apron = trench["apron"].Number();
            DataNode profile = trench["profile"];
            DataNode points = trench["points"];
            double back = profile[profile.Count - 1][0].Number();
            double widest = double.NegativeInfinity;
            for (int i = 0; i < points.Count; i++) widest = Js.Max(widest, points[i][1].Number() + back * points[i][3].Number());
            double line = frontAt - before - widest;
            var dug = new List<double[]>();
            for (int i = 0; i < points.Count; i++) dug.Add(new[] { line + points[i][1].Number(), points[i][0].Number(), points[i][2].Number(), points[i][3].Number() });
            var shape = new List<double[]>();
            for (int i = 0; i < profile.Count; i++) shape.Add(new[] { profile[i][0].Number(), profile[i][1].Number() });
            return new Works { Ditches = new List<Ditch> { new Ditch { Points = dug, Profile = shape, Apron = apron } } };
        }

        /// <summary>:537 qiJiguangLevel(options).</summary>
        public QiLevel Level(QiOptions options = null)
        {
            options ??= new QiOptions();
            DataNode wokou = _d["WOKOU"];
            DataNode order = _d["WOKOU_RAIDERS_ORDER"];
            double front = wokou["front"].Number();
            (_, List<double[]> layout, List<string> styles) = Army(null, options.Weapons);
            SideOrder blue = options.Tactics
                ? new SideOrder { Front = front, Layout = layout.ToArray(), Loose = 0.1, Drill = Drill(_d["QI_DRILL"]) }
                : new SideOrder { Front = front, Spacing = 1.2, RowSpacing = 1.6, PerRow = 8, Loose = 0.25 };
            blue.Discipline = options.Morale ? _d["QI_DISCIPLINE"].Number() : 0;
            // The trench is dug before the squads where the battle draws them (SPREAD: the lines start further apart than a level's own numbers put
            // them, the works are not moved with them), the bank's back foot `before` m short of the shields.
            double frontAt = front * ApartScale(front, front, "jiangnan", 14);
            Works works = options.Trench ? Trench(frontAt) : null;
            return new QiLevel
            {
                Scene = "jiangnan",
                Arena = StoryWorldBits.Arena(14, 9, works),
                Red = RaidersOrder(wokou["raiders"], order, wokou["lead"].Number(), front),
                Blue = blue,
                BlueCast = random => Army(() => random, options.Weapons).Men,
                BlueStyles = styles,
            };
        }

        private static Drill Drill(DataNode drill)
        {
            return StoryWorldBits.Drill(drill["advance"].Bool(), squad: drill.Has("squad") ? drill["squad"].Bool() : (bool?)null, holdFire: drill.Has("holdFire") ? drill["holdFire"].Bool() : (bool?)null);
        }

        private static double Count(DataNode styles)
        {
            double sum = 0;
            foreach (var member in styles.Members) sum += member.Value.Number();
            return sum;
        }

        /// <summary>:389 raidersOrder(mix): the raiders' order, the Japanese in the front ranks, the Chinese in the rows behind (`layout`).</summary>
        private static SideOrder RaidersOrder(DataNode mix, DataNode order, double lead, double front)
        {
            double spacing = order["spacing"].Number();
            double rowSpacing = order["rowSpacing"].Number();
            double perRow = order["perRow"].Number();
            var layout = new List<double[]>();
            void Rows(double men, double back)
            {
                for (int index = 0; index < men; index++)
                {
                    double row = Math.Floor(index / perRow);
                    double inRow = Js.Min(perRow, men - row * perRow);
                    layout.Add(new[] { back + row * rowSpacing, (index % perRow - (inRow - 1) / 2) * spacing });
                }
            }
            double japanese = Count(mix["ronin"]) + Count(mix["samurai"]);
            double behind = (Math.Ceiling(japanese / perRow) - 1) * rowSpacing;
            Rows(japanese, -lead);
            Rows(Count(mix["chinese"]), behind);
            return new SideOrder { Front = front, Spacing = spacing, RowSpacing = rowSpacing, PerRow = perRow, Loose = order["loose"].Number(), Layout = layout.ToArray() };
        }
    }
}
