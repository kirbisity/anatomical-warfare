// src/physiology.js (slice C4a): what a person's eating and training make of them. PHYSIOLOGY, STATS and REFERENCE_PROFILES are generated tables
// (LeafTables.g.cs), read through `Tables` (t.LeafBody). Every function is the source's, in its order of evaluation.
//
// The source's module state, `settledBodies` (a Map memoising settleComposition, cleared past 2000 entries), is a `SettleCache` the caller owns
// (the World's): the same results with or without it, a pure speed-up. Pass null to compute every time.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>`{ lean, fat }`.</summary>
    public readonly struct LeanFat
    {
        public readonly double Lean;
        public readonly double Fat;

        public LeanFat(double lean, double fat)
        {
            Lean = lean;
            Fat = fat;
        }
    }

    /// <summary>`{ lean, fat, weight, bodyFat, bmi, rmr, tdee, weeks, capped }` (settleComposition's result; also the `composition` of a built body).</summary>
    public sealed class SettledBody
    {
        public double Lean;
        public double Fat;
        public double Weight;
        public double BodyFat;
        public double Bmi;
        public double Rmr;
        public double Tdee;
        public double Weeks;

        /// <summary>null, 'min' or 'max': the BMI bound the weight was held to.</summary>
        public string Capped;

        public SettledBody Copy() => (SettledBody)MemberwiseClone();
    }

    /// <summary>The memo of settleComposition (`settledBodies`): owned by whoever runs the simulation, not shared.</summary>
    public sealed class SettleCache
    {
        internal readonly OrderedMap<string, SettledBody> Bodies = new OrderedMap<string, SettledBody>();

        /// <summary>`settledBodies.size`.</summary>
        public int Count => Bodies.Count;
    }

    /// <summary>The stat sheet of a built body (`deriveStats`'s result).</summary>
    public sealed class DerivedStats
    {
        public double Weight;
        public double BodyFat;
        public double Lean;
        public double Fat;
        public double Bmi;
        public double Rmr;
        public double Tdee;
        public double TScore;
        public double Arm;
        public double Squat;
        public double Bench;
        public double Grip;
        public double Sprint;
        public double Impact;
        public double Starving;
    }

    /// <summary>One segment of a built body as deriveStats reads it: `segments[key].tissue.muscle`, `.tissue.fat`, `.skinRadius`.</summary>
    // SEAM (C6a): body.js's segment type implements this.
    public interface IStatsSegment
    {
        double Muscle { get; }
        double Fat { get; }
        double SkinRadius { get; }
    }

    /// <summary>What deriveStats reads of `body` (buildBody's result), JS names in PascalCase. Null is JS undefined.</summary>
    // SEAM (C6a): body.js's BodyModel implements this.
    public interface IStatsBody
    {
        BodyInputs Inputs { get; }
        IStatsSegment LThigh { get; }
        IStatsSegment RThigh { get; }
        IStatsSegment LShank { get; }
        IStatsSegment RShank { get; }
        IStatsSegment LUpperArm { get; }
        IStatsSegment RUpperArm { get; }
        IStatsSegment LForearm { get; }
        IStatsSegment RForearm { get; }
        IStatsSegment Trunk { get; }
        double FatKg { get; }
        double TScore { get; }
        SettledBody Composition { get; }
        double? BodyMassKg { get; }
        double? MassKg { get; }
        double MuscleKg { get; }
        double? AgeQuality { get; }
        /// <summary>`lengths.thigh`.</summary>
        double ThighLength { get; }
        /// <summary>`lengths.shank`.</summary>
        double ShankLength { get; }
        double StatureM { get; }
    }

    /// <summary>This body's Forbes curve, fat to lean, with what depends only on the body worked out once (`leanCurve`'s closure).</summary>
    public sealed class LeanCurve
    {
        private readonly double _baseline;
        private readonly double _slope;
        private readonly double _baselineFat;
        private readonly double _floor;

        internal LeanCurve(double baseline, double slope, double baselineFat, double floor)
        {
            _baseline = baseline;
            _slope = slope;
            _baselineFat = baselineFat;
            _floor = floor;
        }

        public double At(double fat) => Js.Max(_floor, _baseline + _slope * JsMath.Log(fat / _baselineFat));
    }

    public static class Physiology
    {
        /// <summary>
        /// `inputs.exercise` in arithmetic (physiology.js:69, :145, :241, :303): a key holding null is 0, an absent or undefined one NaN, as JS
        /// reads them. BodyInputs.Exercise is null for both; the record's keys tell them apart (a BodyInputs made in code with no keys: NaN).
        /// </summary>
        private static double ExerciseOf(BodyInputs inputs) => inputs.Exercise ?? (inputs.IsUndefined("exercise") ? double.NaN : 0);

        /// <summary>`${inputs.exercise}` in the settled bodies' key: "null" for a key holding null, "undefined" for an absent one.</summary>
        private static string ExerciseKey(BodyInputs inputs) => inputs.Exercise.HasValue || inputs.IsUndefined("exercise") ? KeyOf(inputs.Exercise) : "null";

        /// <summary>Exercise hours a week for an exercise level.</summary>
        public static double ExerciseHours(Tables t, double level)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            return p.HoursAtFull * JsMath.Pow(Js.Max(0, level), p.HoursCurve);
        }

        /// <summary>Baseline lean mass (kg) at baseline fat, for this height, sex, frame and exercise.</summary>
        public static double BaselineLean(Tables t, BodyInputs inputs, double frameLean = 1, double? exerciseGiven = null)
        {
            PhysiologyTableFfmi ffmi = t.LeafBody.Physiology.Ffmi;
            double[] row = ffmi.Arr(inputs.Sex) ?? ffmi.Male;
            double bas = row[0], linear = row[1], steep = row[2];
            // (`exerciseGiven`: his inputs with that exercise, `{ ...inputs, exercise }`, read without the copy.)
            double level = Js.Max(0, Js.Min(1, exerciseGiven ?? ExerciseOf(inputs)));
            double height = inputs.HeightCm / 100;
            // What the years have left of the muscle (aging.js).
            return (bas + linear * level + steep * JsMath.Pow(level, 5)) * height * height * frameLean * Aging.Ageing(t, inputs, exerciseGiven: exerciseGiven).Muscle;
        }

        private static double ScaledBaselineFat(Tables t, BodyInputs inputs)
        {
            double height = inputs.HeightCm / 100;
            double q = height / 1.75;
            return t.LeafBody.Physiology.BaselineFatKg.NumOrNaN(inputs.Sex) * (q * q);
        }

        /// <summary>Lean mass that goes with a given fat mass on this body's Forbes curve.</summary>
        private static double LeanForFat(Tables t, BodyInputs inputs, double fat, double frameLean) => MakeLeanCurve(t, inputs, frameLean).At(fat);

        /// <summary>This body's Forbes curve, fat to lean (`leanCurve`).</summary>
        public static LeanCurve MakeLeanCurve(Tables t, BodyInputs inputs, double frameLean)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            double baseline = BaselineLean(t, inputs, frameLean);
            // (physiology.js:91 `baselineLean({ ...inputs, exercise: 0 })`: the exercise given, not a copy of his inputs: BaselineLean reads
            // exercise only through ExerciseOf and Ageing, and keeps nothing.)
            double sedentary = BaselineLean(t, inputs, frameLean, exerciseGiven: 0);
            double q = inputs.HeightCm / 175;
            double slope = p.ForbesC * (q * q);
            double baselineFat = ScaledBaselineFat(t, inputs);
            double floor = sedentary * p.MinimumLeanShare;
            return new LeanCurve(baseline, slope, baselineFat, floor);
        }

        /// <summary>A fed body's split held at its fat floor (PHYSIOLOGY.fedFat): the same weight, less of it lean, more of it fat.</summary>
        private static LeanFat FedFloor(Tables t, BodyInputs inputs, LeanFat split)
        {
            PhysiologyTableFedFat fedFat = t.LeafBody.Physiology.FedFat;
            double lean = split.Lean, fat = split.Fat;
            double weight = lean + fat;
            double height = inputs.HeightCm / 100;
            double fedFromBmi = fedFat.FedFromBmi, starvedBmi = fedFat.StarvedBmi;
            double defended = Js.Max(0, Js.Min(1, (weight / (height * height) - starvedBmi) / (fedFromBmi - starvedBmi)));
            double floor = (fedFat.Num(inputs.Sex) ?? fedFat.Male) * defended;
            if (fat >= floor * weight) return new LeanFat(lean, fat);
            return new LeanFat(weight * (1 - floor), weight * floor);
        }

        private static LeanFat CompositionForEnergy(Tables t, BodyInputs inputs, double energy, double frameLean) =>
            FedFloor(t, inputs, EnergyComposition(t, inputs, energy, frameLean));

        private static LeanFat EnergyComposition(Tables t, BodyInputs inputs, double energy, double frameLean)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            double minFat = p.EssentialFatKg.NumOrNaN(inputs.Sex);
            LeanCurve leanAt = MakeLeanCurve(t, inputs, frameLean);
            double low = minFat;
            double high = 400;
            // With the fat spent, starvation burns protein: lean goes on falling until the BMI floor stops it.
            if (energy <= p.LeanKcalPerKg * leanAt.At(low) + p.FatKcalPerKg * low) return new LeanFat(Js.Max(1, (energy - p.FatKcalPerKg * low) / p.LeanKcalPerKg), low);
            for (int step = 0; step < 60; step += 1)
            {
                double middle = (low + high) / 2;
                if (p.LeanKcalPerKg * leanAt.At(middle) + p.FatKcalPerKg * middle < energy) low = middle;
                else high = middle;
            }
            return new LeanFat(leanAt.At(low), low);
        }

        /// <summary>Resting metabolic rate, kcal/day.</summary>
        public static double RestingMetabolism(Tables t, double lean, double fat)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            return Js.Max(400, p.RmrPerLeanKg * lean + p.RmrPerFatKg * fat + p.RmrBase);
        }

        /// <summary>What age leaves of the expenditure lean and fat predict (PHYSIOLOGY.metabolicAgeing); the source's default age is 27.</summary>
        public static double MetabolicAge(Tables t, double? age)
        {
            PhysiologyTableMetabolicAgeing m = t.LeafBody.Physiology.MetabolicAgeing;
            double a = Js.Coalesce(age, 27);
            return 1 - m.PerYear * Js.Max(0, a - m.From);
        }

        /// <summary>Total daily energy expenditure, kcal/day.</summary>
        public static double DailyExpenditure(Tables t, BodyInputs inputs, double lean, double fat)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            double weight = lean + fat;
            double exercise = (ExerciseHours(t, ExerciseOf(inputs)) * p.ExerciseKcalPerKgHour * weight) / 7;
            return (RestingMetabolism(t, lean, fat) * p.DailyActivityFactor + p.EverydayKcalPerKg * weight) * MetabolicAge(t, inputs.Age) + exercise;
        }

        /// <summary>
        /// Simulate the body that daily `calories` and `exercise` settle into. With a <paramref name="cache"/> a body asked for again with the same inputs is
        /// not simulated again (the source's `settledBodies`); the result is a copy either way.
        /// </summary>
        public static SettledBody SettleComposition(Tables t, BodyInputs inputs, double frameLean = 1, SettleCache cache = null)
        {
            if (cache == null) return SimulateComposition(t, inputs, frameLean);
            // The source's key is the template text of the six values; the same values by their bits (-0 and 0 are the one text "0").
            string key = (inputs.Sex ?? "undefined") + "|" + KeyOf(inputs.HeightCm) + "|" + KeyOf(inputs.Age) + "|" + ExerciseKey(inputs) + "|" + KeyOf(inputs.Calories) + "|" + KeyOf(frameLean);
            if (cache.Bodies.TryGetValue(key, out SettledBody known)) return known.Copy();
            SettledBody settled = SimulateComposition(t, inputs, frameLean);
            if (cache.Bodies.Count > 2000) cache.Bodies.Clear();
            cache.Bodies[key] = settled;
            return settled.Copy();
        }

        private static string KeyOf(double? x)
        {
            if (!x.HasValue) return "undefined";
            double v = x.Value;
            if (double.IsNaN(v)) return "NaN";
            return "" + BitConverter.DoubleToInt64Bits(v == 0 ? 0.0 : v);
        }

        private static SettledBody SimulateComposition(Tables t, BodyInputs inputs, double frameLean)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            double height = inputs.HeightCm / 100;
            double bounds0 = p.Bmi.Min * height * height, bounds1 = p.Bmi.Max * height * height;
            double lean = BaselineLean(t, inputs, frameLean), fat = ScaledBaselineFat(t, inputs);
            double energy = p.LeanKcalPerKg * lean + p.FatKcalPerKg * fat;
            double weeks = 0;
            string capped = null;
            double calories = inputs.Calories ?? double.NaN;
            for (int week = 0; week < p.WeeksSimulated; week += 1)
            {
                double balance = calories - DailyExpenditure(t, inputs, lean, fat);
                energy = Js.Max(0, energy + balance * 7);
                LeanFat split = CompositionForEnergy(t, inputs, energy, frameLean);
                lean = split.Lean;
                fat = split.Fat;
                // Weight is held to BMI 10-100: beyond that is not a body to fight in.
                double weight = lean + fat;
                if (weight < bounds0 || weight > bounds1)
                {
                    double target = Js.Min(bounds1, Js.Max(bounds0, weight));
                    capped = weight < bounds0 ? "min" : "max";
                    split = ScaleToWeight(t, inputs, target, frameLean);
                    lean = split.Lean;
                    fat = split.Fat;
                    energy = p.LeanKcalPerKg * lean + p.FatKcalPerKg * fat;
                }
                if (Math.Abs(balance) > 15) weeks = week + 1;
            }
            double finalWeight = lean + fat;
            return new SettledBody
            {
                Lean = lean,
                Fat = fat,
                Weight = finalWeight,
                BodyFat = fat / finalWeight,
                Bmi = finalWeight / (height * height),
                Rmr = RestingMetabolism(t, lean, fat) * MetabolicAge(t, inputs.Age),
                Tdee = DailyExpenditure(t, inputs, lean, fat),
                Weeks = weeks,
                Capped = capped,
            };
        }

        private static LeanFat ScaleToWeight(Tables t, BodyInputs inputs, double weight, double frameLean) =>
            FedFloor(t, inputs, CurveAtWeight(t, inputs, weight, frameLean));

        private static LeanFat CurveAtWeight(Tables t, BodyInputs inputs, double weight, double frameLean)
        {
            LeanCurve leanAt = MakeLeanCurve(t, inputs, frameLean);
            double low = t.LeafBody.Physiology.EssentialFatKg.NumOrNaN(inputs.Sex);
            if (leanAt.At(low) + low >= weight) return new LeanFat(weight - low, low);
            double high = 400;
            for (int step = 0; step < 60; step += 1)
            {
                double middle = (low + high) / 2;
                if (leanAt.At(middle) + middle < weight) low = middle;
                else high = middle;
            }
            return new LeanFat(leanAt.At(low), low);
        }

        /// <summary>The daily calories at which this body settles at a given weight: for slider bounds and presets.</summary>
        public static double CaloriesForWeight(Tables t, BodyInputs inputs, double weight, double frameLean = 1)
        {
            LeanFat split = ScaleToWeight(t, inputs, weight, frameLean);
            return DailyExpenditure(t, inputs, split.Lean, split.Fat);
        }

        /// <summary>Calories that settle at a given body-fat share.</summary>
        public static double CaloriesForBodyFat(Tables t, BodyInputs inputs, double bodyFat, double frameLean = 1)
        {
            // (The source builds the curve again for each of its 60 steps and for the last; one curve is the same numbers.)
            LeanCurve curve = MakeLeanCurve(t, inputs, frameLean);
            double low = 0.5;
            double high = 400;
            for (int step = 0; step < 60; step += 1)
            {
                double fat = (low + high) / 2;
                if (fat / (curve.At(fat) + fat) < bodyFat) low = fat;
                else high = fat;
            }
            return DailyExpenditure(t, inputs, curve.At(low), low);
        }

        /// <summary>The calorie range that spans BMI 10 to 100 for this body: [low, high].</summary>
        public static double[] CalorieRange(Tables t, BodyInputs inputs, double frameLean = 1)
        {
            PhysiologyTable p = t.LeafBody.Physiology;
            double height = inputs.HeightCm / 100;
            return new[] { CaloriesForWeight(t, inputs, p.Bmi.Min * height * height, frameLean), CaloriesForWeight(t, inputs, p.Bmi.Max * height * height, frameLean) };
        }

        /// <summary>Bone mineral density as a T-score (0 = young adult mean).</summary>
        public static double BoneTScore(Tables t, BodyInputs inputs, double weight, double bodyFat)
        {
            PhysiologyTableBone bone = t.LeafBody.Physiology.Bone;
            double height = inputs.HeightCm / 100;
            double referenceWeight = bone.ReferenceBmi.NumOrNaN(inputs.Sex) * height * height;
            double starvation = bone.Starvation * Js.Max(0, (bone.LowFat.NumOrNaN(inputs.Sex) - bodyFat) / 0.06);
            // The years' loss (aging.js): a man's slow and steady, a woman's fast at menopause.
            double aged = Aging.Ageing(t, inputs, bodyFat).Bone;
            return (inputs.Sex == "female" ? bone.Female : 0) + bone.Exercise * (ExerciseOf(inputs) - 0.3) + bone.Weight * JsMath.Log(weight / referenceWeight) - starvation + aged;
        }

        /// <summary>How starved the body is: 0 above the essential-fat margin, ~1 at essential fat.</summary>
        public static double Starvation(Tables t, BodyInputs inputs, double bodyFat) =>
            Js.Max(0, (t.LeafBody.Physiology.Bone.LowFat.NumOrNaN(inputs.Sex) - bodyFat) / 0.06);

        /// <summary>The stat sheet for a built body: what a lab would measure.</summary>
        public static DerivedStats DeriveStats(Tables t, IStatsBody body)
        {
            StatsTable stats = t.LeafBody.Stats;
            BodyInputs inputs = body.Inputs;
            SettledBody composition = body.Composition;
            double fatKg = body.FatKg, tScore = body.TScore;
            // The man, not his armour.
            double massKg = Js.Coalesce(body.BodyMassKg ?? body.MassKg, double.NaN);
            double exercise = ExerciseOf(inputs);
            double recruitment = 0.55 + 0.55 * exercise;
            // A fixed build (a robot, an animal) is not fed: never starving.
            double starving = inputs.HasBuild ? 0 : Starvation(t, inputs, composition.BodyFat);
            StatsTableStarvationWeakness sw = stats.StarvationWeakness;
            double wasted = inputs.HasBuild ? 0 : 0.5 * Js.Min(1, starving) + 0.5 * Js.Max(0, Js.Min(1, (sw.FromBmi - composition.Bmi) / sw.Span));
            double weakness = 1 / (1 + sw.K * JsMath.Pow(wasted, sw.Power));
            double legs = (((0 + body.LThigh.Muscle) + body.RThigh.Muscle) + body.LShank.Muscle) + body.RShank.Muscle;
            double arms = (((0 + body.LUpperArm.Muscle) + body.RUpperArm.Muscle) + body.LForearm.Muscle) + body.RForearm.Muscle;
            double trunk = body.Trunk.Muscle;
            // The years weaken each kilo of muscle left (aging.js, body.js `ageQuality`): the fight's force has it, so the sheet does.
            double aged = body.AgeQuality ?? 1;
            bool female = inputs.Sex == "female";
            double Lift(double k, double exponent, double bas, bool upperBody) =>
                k * JsMath.Pow(body.MuscleKg, exponent) * (bas + exercise) * (upperBody && female ? stats.FemaleUpperBody : 1) * weakness * aged;
            double squat = Lift(stats.Squat.K, stats.Squat.Exponent, stats.Squat.Base, false) - stats.Squat.Carried * massKg;
            double bench = Lift(stats.Bench.K, stats.Bench.Exponent, stats.Bench.Base, true) - stats.Bench.Carried;
            double grip = Lift(stats.Grip.K, stats.Grip.Exponent, stats.Grip.Base, true);
            double legLength = body.ThighLength + body.ShankLength;
            double q = body.StatureM / 1.75;
            double referenceMass = 75 * (q * q);
            double topSpeed = stats.SprintTopSpeedPerMetre * legLength * (0.75 + stats.SprintTrained * exercise) * Js.Min(1.1, JsMath.Pow(referenceMass / massKg, stats.SprintMassPenalty));
            double sprint = SprintTime(stats.SprintForcePerMuscle * JsMath.Pow(legs, 2.0 / 3) * recruitment * weakness * (female ? stats.FemaleSprint : 1), topSpeed, massKg);
            double armour = trunk + 0.9 * fatKg * Js.Min(1, body.Trunk.Fat / Js.Max(1, fatKg) * 1.7) + 0.4 * arms;
            double impact = stats.ImpactPerArmour * JsMath.Pow(armour, stats.ImpactExponent) * Js.Max(0.1, 1 + stats.ImpactBone * tScore) * (1 + stats.ImpactBracing * exercise) * JsMath.Pow(weakness, 0.5);
            IStatsSegment upperArm = body.LUpperArm;
            return new DerivedStats
            {
                Weight = massKg, BodyFat = composition.BodyFat, Lean = composition.Lean, Fat = fatKg, Bmi = composition.Bmi,
                Rmr = composition.Rmr, Tdee = composition.Tdee, TScore = tScore,
                Arm = 2 * Math.PI * upperArm.SkinRadius * stats.ArmShape * 100,
                Squat = squat, Bench = bench, Grip = grip, Sprint = sprint, Impact = impact, Starving = starving,
            };
        }

        /// <summary>
        /// 30 m from a standing start under a linear force-velocity profile (Samozino): force falls from its maximum to nothing at top speed. A body whose legs cannot
        /// push its own weight cannot run at all.
        /// </summary>
        public static double SprintTime(double maxForce, double topSpeed, double mass)
        {
            if (maxForce < mass * 9.81 * 0.3) return double.PositiveInfinity;
            double distance = 0;
            double speed = 0;
            double time = 0;
            double dt = 0.005;
            while (distance < 30 && time < 60)
            {
                double accel = (maxForce / mass) * (1 - speed / topSpeed);
                speed += accel * dt;
                distance += speed * dt;
                time += dt;
            }
            return time;
        }

        /// <summary>Inputs that settle at a profile's weight and body fat: exercise from its lean, calories from its expenditure.</summary>
        public static BodyInputs InputsForProfile(Tables t, ReferenceProfile profile, double heightCm = 175, double frameLean = 1)
        {
            var bas = new BodyInputs { Sex = profile.Sex, HeightCm = heightCm, Frame = profile.Frame, Age = 27 };
            double fat = profile.Weight * profile.BodyFat;
            double lean = profile.Weight - fat;
            double low = 0;
            double high = 1;
            for (int step = 0; step < 50; step += 1)
            {
                double exercise = (low + high) / 2;
                BodyInputs at = bas.Copy();
                at.Exercise = exercise;
                if (LeanForFat(t, at, fat, frameLean) < lean) low = exercise;
                else high = exercise;
            }
            double ex = (low + high) / 2;
            BodyInputs result = bas.Copy();
            result.Exercise = ex;
            result.Calories = Js.Round(DailyExpenditure(t, result, lean, fat));
            return result;
        }
    }
}
