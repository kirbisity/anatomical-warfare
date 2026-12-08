using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The leaf body modules' workloads (slice C4a: aging.js, physiology.js, maiming.js, armourkinds.js, coverage.js), the same as the section "leaf body modules" of
    /// Tools~/bench/bench.mjs: same names, inputs and checksums. Registered by one line in Program.cs.
    /// </summary>
    internal sealed class BenchBody : IMaimBody
    {
        public double? BodyMassKg { get; set; }
        public double? MassKg { get; set; }
        public double? Skill { get; set; }
        public double? Courage { get; set; }
    }

    internal sealed class BenchFighter : IMaimFighter
    {
        public BenchBody Body { get; set; }
        IMaimBody IMaimFighter.Body => Body;
        public string State { get; set; }
        public double? Bleed { get; set; }
        public double? Adrenaline { get; set; }
        public List<FighterVessel> Vessels { get; set; }
        public double? MaimShock { get; set; }
        public double? MaimShockAt { get; set; }
    }

    internal static class LeafBodyBench
    {
        private const int Ageings = 300_000;
        private const int Settles = 20;
        private const int CoverRepeats = 60;
        private const int Wounds = 100_000;
        private const int LeafLoads = 20;

        private static readonly string[] Levels = { "wrist", "elbow", "shoulder", "ankle", "knee", "hip" };
        private static readonly string[] Parts = { "trunk", "upperArm", "forearm", "thigh", "shank" };

        public static void Register(List<KeyValuePair<string, Func<string>>> workloads, string dataDir)
        {
            Func<string, string> read = name => File.ReadAllText(Path.Combine(dataDir, name));
            Tables t = Tables.Load(read);
            var kinds = new List<string>(t.LeafBody.ArmorKinds.Names()) { "plate" };
            int settleRun = 0; // (the source memoises settleComposition: every call here is on inputs not asked for before, so the work is done)

            workloads.Add(new KeyValuePair<string, Func<string>>("leafbody.load", () =>
            {
                double sum = 0;
                for (int i = 0; i < LeafLoads; i++)
                {
                    LeafBodyTables loaded = LeafBodyTables.Load(read);
                    sum += loaded.ArmorKinds.Count + loaded.Maiming.BloodPerKg;
                }
                return sum.ToString("R", CultureInfo.InvariantCulture);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("leafbody.ageing", () =>
            {
                double sum = 0;
                var inputs = new BodyInputs();
                for (int i = 0; i < Ageings; i++)
                {
                    inputs.Sex = i % 2 == 0 ? "male" : "female";
                    inputs.Age = 18 + ((i * 37) % 83);
                    inputs.Exercise = ((i * 13) % 11) / 10.0;
                    AgeingResult r = Aging.Ageing(t, inputs, (i % 40) / 100.0, (i % 7) / 10.0);
                    sum += r.Muscle + r.Strength + r.Fast + r.Joints + r.Aerobic + r.Bone + r.Stoop;
                }
                return sum.ToString("R", CultureInfo.InvariantCulture);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("leafbody.settle", () =>
            {
                settleRun += 1;
                double sum = 0;
                for (int i = 0; i < Settles; i++)
                {
                    var inputs = new BodyInputs
                    {
                        Sex = i % 2 == 0 ? "male" : "female", HeightCm = 160 + ((i * 7) % 40), Age = 20 + ((i * 11) % 50), Exercise = (i % 10) / 10.0,
                        Calories = 1800 + ((i * 173) % 3500) + settleRun,
                    };
                    SettledBody body = Physiology.SettleComposition(t, inputs, 1);
                    sum += body.Weight + body.Fat;
                }
                return Js.ToFixed(sum, 3);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("leafbody.coverage", () =>
            {
                double sum = 0;
                string[] sides = { "l", "r" };
                for (int r = 0; r < CoverRepeats; r++)
                {
                    for (int k = 0; k < kinds.Count; k++)
                    {
                        for (int s = 0; s < sides.Length; s++)
                        {
                            ArmourCover cover = Coverage.CoverageOf(t, kinds[k], new CoverOptions { Fists = "gauntlet", Hands = "tekko", Feet = "sabaton", Side = sides[s] });
                            double[] counts = { cover.Trunk.Count, cover.UpperArm.Count, cover.Forearm.Count, cover.Thigh.Count, cover.Shank.Count };
                            for (int p = 0; p < Parts.Length; p++)
                                sum += counts[p] + Coverage.CoveredShare(t, cover, Parts[p]) + Coverage.CoveredShare(t, cover, Parts[p], true) + (Coverage.MostStuff(t, cover, Parts[p]) == "steel" ? 1 : 0);
                        }
                    }
                }
                return sum.ToString("R", CultureInfo.InvariantCulture);
            }));

            workloads.Add(new KeyValuePair<string, Func<string>>("leafbody.maiming", () =>
            {
                double sum = 0;
                for (int i = 0; i < Wounds; i++)
                {
                    double draw = (i % 10) / 10.0;
                    var fighter = new BenchFighter { Body = new BenchBody { BodyMassKg = 50 + (i % 60), Skill = (i % 10) / 10.0 } };
                    Maiming.OpenArtery(t, fighter, Levels[i % 6], () => draw, i % 7 == 0);
                    double lost = 0;
                    for (int step = 0; step < 20; step++) lost += Maiming.StepVessels(t, fighter, 0.25);
                    fighter.MaimShock = 0.5 + (i % 5) / 10.0;
                    fighter.MaimShockAt = 0;
                    sum += lost + Maiming.BleedingNow(fighter) + Maiming.MaimFear(t, fighter, 10);
                }
                return Js.ToFixed(sum, 4);
            }));
        }
    }
}
