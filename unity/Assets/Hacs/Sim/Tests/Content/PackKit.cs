// C-CUT: the content a battle is made from, read from one content pack (DataFolder), and world 0 of a level or of a custom battle made
// from it, as LevelWorld0Tests.Run and CustomWorld0Tests.Run make them (main.js's set-up, cited there) but over this kit's own content,
// so two packs can be set side by side in one process.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    internal sealed class PackKit
    {
        public Tables T;
        public FactionBook Factions;
        public RosterCards Roster;
        public CastMakers Cast;
        public ArmyThemes Themes;
        public Scenarios Scenarios;
        public ArmyCost Cost;
        public Muster Muster;
        public RandomArmy Armies;
        public UnitEditor Editor;
        public CustomBattles Custom;

        private static string ReadData(string name) => SimFiles.Read("Data", name);

        /// <summary>A kit over the content tables of <paramref name="content"/>, its items (the engine's item tables) from the game's pack.</summary>
        internal static PackKit Of(DataFolder content) => Of(content, DataFolder.Content());

        /// <summary>A kit over the content tables of <paramref name="content"/> and the item tables of <paramref name="items"/> (K-PACK's proof: the old ones or the pack's).</summary>
        internal static PackKit Of(DataFolder content, DataFolder items)
        {
            var k = new PackKit { T = Tables.Load(ReadData, items, new HacsPack(content)) };
            k.Factions = new FactionBook(k.T, FactionsTables.Load(content));
            k.Roster = new RosterCards(k.T, k.Factions, RosterCardsTables.Load(content), ReadData);
            k.Themes = new ArmyThemes(k.T, ArmyThemesTables.Load(content));
            k.Cast = new CastMakers(k.T, CastTables.Load(content));
            k.Scenarios = new Scenarios(k.T, k.Cast, ScenariosTables.Load(content), k.Themes);
            k.Cost = new ArmyCost(k.T, ArmyCostTables.Load());
            k.Muster = new Muster(k.T, k.Factions, k.Scenarios, k.Themes, MusterTables.Load(content));
            k.Armies = new RandomArmy(k.T, k.Factions, k.Roster, k.Scenarios, k.Cost, k.Themes, k.Muster, RandomArmyTables.Load(content));
            k.Editor = new UnitEditor(k.T, k.Cost, k.Cast, UnitEditTables.Load(content));
            k.Custom = new CustomBattles(k.T, k.Factions, k.Roster, k.Scenarios, k.Cost, k.Themes, k.Muster, k.Armies, k.Editor, CustomBattleTables.Load(content));
            return k;
        }

        /// <summary>World 0 of the SCENARIOS level <paramref name="key"/> at <paramref name="seed"/> (LevelWorld0Tests.Run).</summary>
        internal World LevelWorld(string key, int seed)
        {
            var setup = new BoutSetup { Mode = "level", Scenario = key, Muster = null };
            var bout = (SimSetup.ScenarioBoutLevel)SimSetup.SimLevel(setup, Scenarios);
            ScenarioLevel level = bout.Level;
            WorldContent content = WorldContent.Load(T);
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            if (level.Cast != null)
            {
                CastSides sides = level.Cast(Rng.Seeded(seed));
                rosters["red"] = sides["red"];
                rosters["blue"] = sides["blue"];
            }
            else
            {
                List<(BodyInputs Inputs, string Corner)> fighters = Scenarios.ScenarioFighters(level);
                for (int i = 0; i < fighters.Count; i++) rosters[fighters[i].Corner] = new List<BodyInputs> { fighters[i].Inputs };
            }
            bool stage = level.Stage.Truthy;
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (level.Cast != null && !stage) Leads(content, rosters, lead, null);
            setup.Place = level.Scene;
            setup.General = new BoutGeneral { Corner = "red", Index = lead["red"] };
            setup.BattleMode = !stage;
            return Made(setup, bout, rosters, seed, content);
        }

        /// <summary>World 0 of a custom battle at <paramref name="seed"/> (CustomWorld0Tests.Run).</summary>
        internal World CustomWorld(LevelPlain battle, int seed, Hacs.Sim.AI.AiData generals = null)
        {
            MusterSetup muster = Custom.CustomSetup(battle);
            string playSide = muster.Lead.Truthy ? muster.Lead["corner"].Text() : "red";
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (muster.Lead.Truthy) lead[playSide] = (int)muster.Lead["index"].Number();
            ScenarioLevel scenario = Custom.CustomLevelOf(muster.Battle).Level;
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            for (int c = 0; c < Corners.Length; c++) rosters[Corners[c]] = muster.Cast[Corners[c]].ConvertAll(BodyInputsClone.Of);
            WorldContent content = WorldContent.Load(T);
            if (scenario.Cast != null && !scenario.Stage.Truthy) Leads(content, rosters, lead, muster.Lead.Truthy ? muster.Lead["corner"].Text() : null);
            var setup = new BoutSetup { Mode = "level", Scenario = Custom.Key, Muster = muster };
            IBoutLevel bout = SimSetup.SimLevel(setup, Scenarios, Muster, Custom);
            ScenarioLevel level = ((SimSetup.CustomBoutLevel)bout).Level;
            setup.Place = level.Scene;
            setup.General = new BoutGeneral { Corner = playSide, Index = lead[playSide] };
            setup.BattleMode = !level.Stage.Truthy;
            return Made(setup, bout, rosters, seed, content, generals);
        }

        private static readonly string[] Corners = { "red", "blue" };

        private static void Leads(WorldContent content, OrderedMap<string, List<BodyInputs>> rosters, OrderedMap<string, int> lead, string played)
        {
            WorldOptions kit = content.Given(new WorldOptions());
            for (int c = 0; c < Corners.Length; c++)
            {
                if (played == Corners[c]) continue;
                int index = Worlds.DefaultGeneralIndex(kit, rosters[Corners[c]]);
                lead[Corners[c]] = index < 0 ? 0 : index;
            }
        }

        private World Made(BoutSetup setup, IBoutLevel bout, OrderedMap<string, List<BodyInputs>> rosters, int seed, WorldContent content, Hacs.Sim.AI.AiData generals = null)
        {
            var entries = new List<BoutEntry>();
            for (int c = 0; c < Corners.Length; c++)
            {
                List<BodyInputs> men = rosters[Corners[c]];
                for (int i = 0; i < men.Count; i++) entries.Add(new BoutEntry { Inputs = men[i], Corner = Corners[c] });
            }
            var names = new OrderedMap<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                string name = entries[i].Inputs.Name;
                int count = (names.TryGetValue(name, out int had) ? had : 0) + 1;
                names[name] = count;
                if (count > 1) entries[i].Inputs = BodyInputs.JsWith(entries[i].Inputs, ("name", name.Split(' ')[0] + " " + count));
            }
            setup.Entries = entries;
            setup.Seed = seed;
            setup.SimQuality = "high";
            if (generals == null) return SimWorld.CreateWorld(T, SimSetup.WorldCallOf(setup, bout, null), content);
            // The whole of createSim (sim.js:77): Battle Mode's generals too (:87 armGenerals), a custom battle's guards made by randomarmy.js
            // guardRetainer (RandomArmy.GuardRetainer), which SimGenerals.Of leaves to its caller.
            return SimSetup.CreateSim(setup, bout, null, call => SimWorld.CreateWorld(T, call, content), (world, corner, index, custom, guards) =>
                Hacs.Sim.AI.BattleGeneralFns.ArmGenerals(generals, world, corner, index, custom, null, (inputs, than) => content.Cost.NoBetterKit(world.Memo, inputs, than),
                    (general, at) => Armies.GuardRetainer(general, (int)at)));
        }
    }
}
