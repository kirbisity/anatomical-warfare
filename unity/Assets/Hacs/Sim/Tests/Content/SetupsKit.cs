// Slice B6d: the content a set-up test reads, made once a run as the source's modules load once a process: the factions and roster (FactionsTests'),
// the scenarios and their casts, army costs, themes, the muster, the random armies, the unit editor and the custom battle.
using Hacs.Content;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Tests
{
    internal static class SetupsKit
    {
        private static Kit _kit;

        internal sealed class Kit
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
            /// <summary>The tests' own memos (the source test's module memos: outfitOf, isMounted, manCost read through them).</summary>
            public MemoTables Memo = new MemoTables();
        }

        internal static Kit Get()
        {
            if (_kit != null) return _kit;
            Tables t = FactionsTests.T;
            var kit = new Kit { T = t, Factions = FactionsTests.F, Roster = FactionsTests.R };
            kit.Themes = new ArmyThemes(t, ArmyThemesTables.Load());
            kit.Cast = new CastMakers(t, CastTables.Load());
            kit.Scenarios = new Scenarios(t, kit.Cast, RankMakesTests.Tables, kit.Themes);
            kit.Cost = new ArmyCost(t, ArmyCostTables.Load());
            kit.Muster = new Muster(t, kit.Factions, kit.Scenarios, kit.Themes, MusterTables.Load());
            kit.Armies = new RandomArmy(t, kit.Factions, kit.Roster, kit.Scenarios, kit.Cost, kit.Themes, kit.Muster, RandomArmyTables.Load());
            kit.Editor = new UnitEditor(t, kit.Cost, kit.Cast, UnitEditTables.Load());
            kit.Custom = new CustomBattles(t, kit.Factions, kit.Roster, kit.Scenarios, kit.Cost, kit.Themes, kit.Muster, kit.Armies, kit.Editor, CustomBattleTables.Load());
            _kit = kit;
            return kit;
        }
    }
}
