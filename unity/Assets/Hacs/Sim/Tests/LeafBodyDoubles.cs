using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Tests
{
    /// <summary>Test doubles for the seams of the leaf body modules (IMaimBody, IMaimFighter, IStatsSegment, IStatsBody): plain fields.</summary>
    internal sealed class MaimBody : IMaimBody
    {
        public double? BodyMassKg { get; set; }
        public double? MassKg { get; set; }
        public double? Skill { get; set; }
        public double? Courage { get; set; }
    }

    internal sealed class MaimFighter : IMaimFighter
    {
        public MaimBody Body { get; set; } = new MaimBody();
        IMaimBody IMaimFighter.Body => Body;
        public string State { get; set; }
        public double? Bleed { get; set; }
        public double? Adrenaline { get; set; }
        public List<FighterVessel> Vessels { get; set; }
        public double? MaimShock { get; set; }
        public double? MaimShockAt { get; set; }
    }

    internal sealed class StatsSeg : IStatsSegment
    {
        public double Muscle { get; set; }
        public double Fat { get; set; }
        public double SkinRadius { get; set; }
    }

    internal sealed class StatsBodyDouble : IStatsBody
    {
        public BodyInputs Inputs { get; set; }
        public IStatsSegment LThigh { get; set; }
        public IStatsSegment RThigh { get; set; }
        public IStatsSegment LShank { get; set; }
        public IStatsSegment RShank { get; set; }
        public IStatsSegment LUpperArm { get; set; }
        public IStatsSegment RUpperArm { get; set; }
        public IStatsSegment LForearm { get; set; }
        public IStatsSegment RForearm { get; set; }
        public IStatsSegment Trunk { get; set; }
        public double FatKg { get; set; }
        public double TScore { get; set; }
        public SettledBody Composition { get; set; }
        public double? BodyMassKg { get; set; }
        public double? MassKg { get; set; }
        public double MuscleKg { get; set; }
        public double? AgeQuality { get; set; }
        public double ThighLength { get; set; }
        public double ShankLength { get; set; }
        public double StatureM { get; set; }
    }
}
