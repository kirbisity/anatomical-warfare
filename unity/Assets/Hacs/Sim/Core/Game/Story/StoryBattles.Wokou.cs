// src/story/battles/02-wokou.js (slice B3-S2), line for line: Chapter 2, c. 1588, a raid from the sea on a Zhejiang water town, met by a company of southern
// soldiers drilled in Qi Jiguang's mandarin-duck squads (36 men, three squads) against thirty-six raiders (4 ronin, 1 samurai, 31 Chinese). The hero in
// his squad's place by his rank and his place in the line; his living comrades in the places of his squad nearest his.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    public sealed class WokouBattle : StoryBattle
    {
        private const double SpecYear = 1588;
        private const int Squads = 3;
        // The squads' front (m from the middle of the square); the raiders' as far the other way (Qi's level drawn apart: 8 x 1.5).
        private const double Front = 12;
        private const double OfficerBack = 2;
        // The squad's slot (index in Qi's squad of twelve) for each place: front the left shield, second a first-row spear, rear a second-row spear, the squad leader his own place at the back.
        private static readonly Dictionary<string, int> Slot = new Dictionary<string, int> { ["front"] = 0, ["second"] = 7, ["rear"] = 9, ["squadLeader"] = 11 };
        private const string Kit = "mingEliteInfantry";
        // Not all one kit (the user's call, 2026-11-15): some men in each squad in the vermilion kettle hat over the olive coat, some in the regular's plain brigandine.
        private static readonly int[] RedHat = { 3, 5, 9 };
        private static readonly Dictionary<int, double> Brigandine = new Dictionary<int, double> { [6] = 0, [7] = 0, [10] = 1 };

        private readonly StoryBattleKit _k;

        public WokouBattle(StoryBattleKit kit)
        {
            _k = kit;
            Id = "wokou";
            N = 2;
            Year = SpecYear;
            Title = StoryName.Of("倭寇犯境", "Raiders from the sea");
            Seconds = 180;
            // What the engine draws it in: the canal town (places/canaltown.js), which can be walked before and after the battle (`roam`).
            View = StoryJs.Obj(
                ("scene", JsValue.Of("canaltown")), ("roam", JsValue.Of("canaltown")),
                ("camera", StoryJs.Obj(("yaw", JsValue.Of(-0.5)), ("pitch", JsValue.Of(0.42)), ("distance", JsValue.Of(22)), ("maxDistance", JsValue.Of(28)))));
        }

        /// <summary>:57 koreaSquad(): Qi's squad of twelve, each man's [style, back, across] about his squad's middle (from qiJiguangLevel's layout).</summary>
        private (Drill Drill, double? Discipline, List<(string Style, double Back, double Across)> Squad) KoreaSquad()
        {
            QiLevel level = _k.Qi.Level(new QiOptions { Trench = false });
            double[][] layout = level.Blue.Layout;
            const double middle = -2.45;
            var squad = new List<(string, double, double)>();
            for (int index = 0; index < 12; index++) squad.Add((level.BlueStyles[index], layout[index][0], layout[index][1] - middle));
            return (level.Blue.Drill, level.Blue.Discipline, squad);
        }

        public override StorySetup Setup(JsValue life, double seed = 1, StorySetupOptions options = null)
        {
            Rng random = Rng.Seeded(seed);
            var design = StoryBattleKit.KoreaDesign;
            var (drill, discipline, squad) = KoreaSquad();
            // Raiders: the Japanese at the front, the rōnin among them, the Chinese behind (scenarios.js wokouRaiders' order).
            var raiders = new List<BodyInputs>();
            for (int i = 0; i < 4; i++) raiders.Add(_k.Cast.RoninWarrior(random, "ronin"));
            for (int i = 0; i < 1; i++)
            {
                BodyInputs man = _k.Cast.WokouSamurai(random, "katana");
                raiders.Add(_k.Cast.With(man, ("outfit", BodyOutfit.JsWith(man.Outfit, ("bareHead", true)))));
            }
            for (int i = 0; i < 17; i++) raiders.Add(_k.Cast.WokouRaider(random, "dao", "chinese"));
            for (int i = 0; i < 14; i++) raiders.Add(_k.Cast.WokouRaider(random, "spear", "chinese"));
            // The company: three squads side by side, each man at his place (blue, at +x: x = front + back, z = across).
            var men = new List<BodyInputs>();
            var places = new List<double[]>();
            for (int s = 0; s < Squads; s++)
            {
                double middle = (s - (Squads - 1) / 2.0) * 4.9;
                foreach ((string style, double back, double across) in squad)
                {
                    BodyInputs man = _k.Korea.StandIn(random, style, Kit, "qi", design);
                    int slot = men.Count % 12;
                    if (Brigandine.TryGetValue(slot, out double coat))
                    {
                        man.Outfit = BodyOutfit.JsLiteral(("kind", "mingBrigandine"), ("design", coat));
                        man.SetKey("outfit");
                    }
                    else if (Array.IndexOf(RedHat, slot) >= 0)
                    {
                        man.Outfit = BodyOutfit.JsWith(man.Outfit, ("helm", BodyOutfitKit.JsLiteral(("kind", "mingBrigandine"), ("design", 0.0))));
                        man.SetKey("outfit");
                    }
                    men.Add(man);
                    places.Add(new[] { Front + back, middle + across });
                }
            }
            // His squad: the middle one. His place by rank and place in the line.
            int first = (int)Math.Floor(Squads / 2.0) * 12;
            string kit = StoryKorea.HeroKit(life);
            int heroIndex;
            JsValue rank = StoryJs.Get(life, "rank");
            if (StoryJs.Same(rank, "officer"))
            {
                heroIndex = men.Count;
                men.Add(null);
                places.Add(new[] { Front + squad[11].Back + OfficerBack, 0 });
            }
            else
            {
                JsValue place = StoryJs.Get(life, "place");
                string key = StoryJs.Same(rank, "squadLeader") ? "squadLeader" : place.Kind == JsKind.String ? place.Text : null;
                heroIndex = first + (key != null && Slot.TryGetValue(key, out int at) ? at : Slot["front"]);
            }
            string heroStyle = StoryJs.Same(rank, "officer") ? "dao" : squad[heroIndex - first].Style;
            men[heroIndex] = _k.Korea.Fighter(StoryJs.Get(life, "hero"), SpecYear, StoryKorea.KitFor(kit, men[heroIndex]?.Outfit?.Kind), heroStyle, design);
            // His comrades in the places of his squad nearest his.
            double[] heroAt = places[heroIndex];
            var near = new List<int>();
            for (int k = 0; k < 12; k++) if (first + k != heroIndex) near.Add(first + k);
            Js.StableSort(near, (a, b) => JsMath.Hypot(places[a][0] - heroAt[0], places[a][1] - heroAt[1]) - JsMath.Hypot(places[b][0] - heroAt[0], places[b][1] - heroAt[1]));
            var comrades = new OrderedMap<string, int>(true);
            List<JsValue> living = StoryKorea.Comrades(life);
            for (int k = 0; k < living.Count && k < near.Count; k++)
            {
                int index = near[k];
                string rankKit = StoryKorea.KitOfRank(StoryJs.Get(living[k], "rank")) ?? "mingGarrison";
                men[index] = _k.Korea.Fighter(living[k], SpecYear, StoryKorea.KitFor(rankKit, men[index].Outfit?.Kind), squad[index - first].Style, design);
                comrades[StoryJs.ToStr(StoryJs.Get(living[k], "id"))] = index;
            }
            var red = new KoreaSide();
            foreach (BodyInputs man in raiders) red.Men.Add(man);
            var blue = new KoreaSide();
            blue.Men.AddRange(men);
            blue.Places.AddRange(places);
            KoreaBuilt built = StoryKorea.Assemble(red, blue, "blue", heroIndex, comrades);
            var setup = new StorySetup { Fighters = built.Fighters };
            setup.Options = new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = StoryWorldBits.Arena(18, 9),
                Place = "jiangnan",
                Formation = StoryWorldBits.Formation(
                    // The raiders as they come on: a loose crowd nine abreast (scenarios.js WOKOU_RAIDERS_ORDER).
                    new SideOrder { Front = Front, Spacing = 1.3, RowSpacing = 1.6, PerRow = 9, Loose = 0.5 },
                    new SideOrder { Front = 0, Layout = built.BlueLayout, Loose = 0.1, Drill = drill, Discipline = discipline }),
            };
            setup.View = View;
            setup.Player = built.Player;
            setup.Comrades = built.Comrades;
            setup.Slot = new StorySlot(heroAt[0], heroAt[1]);
            // The men of his squad, nearest him first (a file leader orders the nearest four, a squad leader all eleven), and the man over him: his squad's leader, while he is under one.
            int shift = built.Fighters.Count - men.Count;
            setup.Squad = new List<int>();
            foreach (int index in near) setup.Squad.Add(shift + index);
            if (StoryJs.Same(rank, "soldier")) setup.Superior = shift + first + Slot["squadLeader"];
            return setup;
        }
    }
}
