// The tables of the leaf body modules (slice C4a: aging.js, physiology.js, maiming.js, armourkinds.js, coverage.js), immutable after Load. MAIMING and ARMOR_KINDS
// are read from Sim/Data (maiming.json, armourkinds.json); the others are not in the data export and are the source's own values (generated, LeafTables.g.cs).
using System;
using Hacs.Sim.Armour;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    public sealed class LeafBodyTables
    {
        /// <summary>aging.js AGEING.</summary>
        public readonly AgeingTable Ageing;

        /// <summary>aging.js GREYING.</summary>
        public readonly GreyingTable Greying;

        /// <summary>physiology.js PHYSIOLOGY.</summary>
        public readonly PhysiologyTable Physiology;

        /// <summary>physiology.js STATS.</summary>
        public readonly StatsTable Stats;

        /// <summary>physiology.js REFERENCE_PROFILES, in order.</summary>
        public readonly ReferenceProfile[] ReferenceProfiles;

        /// <summary>maiming.js MAIMING (Sim/Data/maiming.json).</summary>
        public readonly MaimingTable Maiming;

        /// <summary>maiming.js ARM_CUTS: the joints an arm comes off at.</summary>
        public readonly OrderedSet<string> ArmCuts = new OrderedSet<string>();

        /// <summary>maiming.js LEG_CUTS.</summary>
        public readonly OrderedSet<string> LegCuts = new OrderedSet<string>();

        /// <summary>armourkinds.js ARMOR_KINDS (Sim/Data/armourkinds.json).</summary>
        public readonly ArmourKindTable ArmorKinds;

        /// <summary>coverage.js ARMOUR_COVER.</summary>
        public readonly ArmourCoverTable ArmourCover;

        /// <summary>coverage.js EDGE_TURNS: whether a stuff turns an edge.</summary>
        public readonly EdgeTurnsTable EdgeTurns;

        /// <summary>coverage.js COVERED_STUFF.</summary>
        public readonly CoveredStuffTable CoveredStuff;

        private LeafBodyTables(DataNode maiming, DataNode armourKinds)
        {
            Ageing = LeafSources.AgeingSource();
            Greying = LeafSources.GreyingSource();
            Physiology = LeafSources.PhysiologySource();
            Stats = LeafSources.StatsSource();
            ReferenceProfiles = LeafSources.ReferenceProfilesSource();
            Maiming = MaimingTable.Read(maiming["tables"]["MAIMING"]);
            string[] arm = LeafSources.ArmCuts();
            for (int i = 0; i < arm.Length; i++) ArmCuts.Add(arm[i]);
            string[] leg = LeafSources.LegCuts();
            for (int i = 0; i < leg.Length; i++) LegCuts.Add(leg[i]);
            ArmorKinds = ArmourKindTable.Read(armourKinds);
            ArmourCover = LeafSources.ArmourCoverSource();
            EdgeTurns = LeafSources.EdgeTurnsSource();
            CoveredStuff = LeafSources.CoveredStuffSource();
        }

        /// <summary>Builds the tables: <paramref name="readData"/> returns the text of a file of Sim/Data by its name.</summary>
        public static LeafBodyTables Load(Func<string, string> readData) =>
            new LeafBodyTables(Data.Parse(readData("maiming.json"), "maiming.json"), Data.Parse(readData("armourkinds.json"), "armourkinds.json"));
    }
}
