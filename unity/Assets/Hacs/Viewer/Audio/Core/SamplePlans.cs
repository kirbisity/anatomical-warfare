using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// A take's plan (sfx/sampled.js): which set, how loud (trim), its pitch (rate), how long (seconds; NaN: the whole take; share: a part of it),
    /// its fade, what to skip, a low-pass; the layers played with it (`Extra`: each with its delay and how near it must be), and the synth part
    /// beside it (`Synth` at `SynthGain`).
    /// </summary>
    public sealed class SamplePlan
    {
        public string Set;
        public double Trim, Rate = 1, Seconds = double.NaN, Share = double.NaN, Fade = 0.05, Skip, Delay, Within = double.NaN, Lowpass = double.NaN;
        public double Fit = double.NaN, FitLow = 1, FitHigh = 1, FadeIn;
        public bool FromEnd, SampledOnly;
        public List<SamplePlan> Extra;
        public SoundParams Synth;
        public double SynthGain;

        public SamplePlan Copy()
        {
            var copy = (SamplePlan)MemberwiseClone();
            copy.Extra = Extra == null ? null : new List<SamplePlan>(Extra);
            return copy;
        }
    }

    /// <summary>sfx/sampled.js samplePlan and its tables, for the duel's events (and the breath, the charge); its jitter is the dice' site Jitter.</summary>
    public static class SamplePlans
    {
        private static readonly HashSet<string> Heads = new HashSet<string> { "blade", "point", "blunt" };
        private static readonly HashSet<string> Soft = new HashSet<string> { "flesh", "padded", "leather" };
        private static readonly HashSet<string> Hard = new HashSet<string> { "plate", "shieldmetal" };

        private static bool Rings(string covering, out string set, out double rate, out double trim)
        {
            switch (covering)
            {
                case "mail": set = "mail"; rate = 1; trim = 1; return true;
                case "lamellar": set = "lamellar"; rate = 1; trim = 1; return true;
                case "scale": set = "lamellar"; rate = 1.12; trim = 0.9; return true;
                default: set = null; rate = trim = 0; return false;
            }
        }

        private static bool Limb(string striker, out double rate, out double trim)
        {
            switch (striker)
            {
                case "fist": rate = 1.04; trim = 1.2; return true;
                case "elbow": rate = 1; trim = 1.2; return true;
                case "head": rate = 0.95; trim = 1.1; return true;
                case "knee": rate = 0.92; trim = 1.25; return true;
                case "foot": rate = 0.88; trim = 1.3; return true;
                case "body": rate = 0.8; trim = 1; return true;
                case "shield": rate = 0.85; trim = 1.15; return true;
                default: rate = trim = 0; return false;
            }
        }

        public static double Strength(double value, double low, double high) => SoundMath.Clamp(JsMath.Log(Math.Max(low, value) / low) / JsMath.Log(high / low), 0, 1);
        public static double MassRate(double mass, double reference = 1.2) => SoundMath.Clamp(JsMath.Pow(reference / Math.Max(0.1, SoundMath.Or(mass, reference)), 0.2), 0.82, 1.2);
        private static double Lerp(double a, double b, double s) => a + (b - a) * s;

        /// <summary>BLOW_TAIL: a heavier blow's take rings longer and fades slower.</summary>
        private static SamplePlan BlowTail(SamplePlan plan, double s)
        {
            double k = SoundMath.Clamp(s, 0, 1);
            if (!double.IsNaN(plan.Seconds)) plan.Seconds = plan.Seconds * Lerp(1.15, 1.8, k);
            plan.Fade = plan.Fade * Lerp(1.3, 2.4, k);
            return plan;
        }

        private sealed class Jitter
        {
            private readonly IAudioDice _dice;
            public Jitter(IAudioDice dice) { _dice = dice; }
            public double Of(double spread = 0.06) => 1 + (_dice.Next(AudioDiceSite.Jitter) * 2 - 1) * spread;
        }

        // ---- steps

        /// <summary>Whether the recorded steps in snow are there to be played (the stories' own, loaded with them): else snow is the grass takes slowed, as on the page.</summary>
        public static bool SnowSteps;

        private struct Ground { public string Walk, Run, Creep, Heavy; public double Trim, Rate, SynthGain; }

        private static bool GroundOf(string surface, bool heels, out Ground g)
        {
            if (heels)
            {
                switch (surface)
                {
                    case "stone": g = new Ground { Walk = "step-heel", Run = "step-heel", Trim = 1.1, Rate = 1 }; return true;
                    case "tile": g = new Ground { Walk = "step-heel", Run = "step-heel", Trim = 1.1, Rate = 1.05 }; return true;
                    case "wood": g = new Ground { Walk = "step-heel", Run = "step-heel", Trim = 1.1, Rate = 0.95, SynthGain = 0.35 }; return true;
                }
            }
            switch (surface)
            {
                case "stone": g = new Ground { Walk = "step-stone-walk", Run = "step-stone-run", Trim = 1, Rate = 1 }; return true;
                case "tile": g = new Ground { Walk = "step-stone-walk", Run = "step-stone-run", Trim = 0.95, Rate = 1.08 }; return true;
                case "grass": g = new Ground { Walk = "step-grass-walk", Run = "step-grass-run", Trim = 1, Rate = 1 }; return true;
                case "earth": g = new Ground { Walk = "step-grass-walk", Run = "step-grass-run", Trim = 0.75, Rate = 0.88, SynthGain = 0.5 }; return true;
                case "mud": g = new Ground { Walk = "step-mud", Run = "step-mud", Trim = 1, Rate = 1 }; return true;
                case "water": g = new Ground { Walk = "step-water", Run = "step-water", Trim = 1, Rate = 1 }; return true;
                case "wood": g = new Ground { Walk = "step-stone-walk", Run = "step-stone-run", Trim = 0.8, Rate = 0.86, SynthGain = 0.6 }; return true;
                case "sand": g = new Ground { Walk = "step-grass-walk", Run = "step-grass-run", Trim = 0.85, Rate = 0.92, SynthGain = 0.45 }; return true;
                case "snow" when SnowSteps: g = new Ground { Walk = "step-snow-walk", Run = "step-snow-run", Creep = "step-snow-creep", Heavy = "step-snow-heavy", Trim = 1.25, Rate = 1 }; return true;
                case "snow": g = new Ground { Walk = "step-grass-walk", Run = "step-grass-run", Trim = 0.85, Rate = 0.8, SynthGain = 0.6 }; return true;
                default: g = default; return false;
            }
        }

        private struct ShoeLayer { public string Set; public double Trim, Rate, Seconds, Fade, Delay; public bool Hard; }
        private struct Shoe { public double GainDb, Rate, Lowpass, Length; public ShoeLayer[] Layers; }

        private static Shoe ShoeOf(string kind)
        {
            Shoe S(double gainDb, double rate, double lowpass, double length, params ShoeLayer[] layers) => new Shoe { GainDb = gainDb, Rate = rate, Lowpass = lowpass, Length = length, Layers = layers };
            ShoeLayer L(string set, double trim, double rate, double seconds, double fade, double delay, bool hard = false) => new ShoeLayer { Set = set, Trim = trim, Rate = rate, Seconds = seconds, Fade = fade, Delay = delay, Hard = hard };
            const double none = double.NaN;
            switch (kind)
            {
                case "compactBoot": return S(0, 1, none, 1);
                case "bare": return S(-10, 0.88, 1200, 0.6, L("punch", 0.09, 1.4, 0.04, 0.02, 0.02, true));
                case "footRags": return S(-9, 0.9, 1100, 0.65);
                case "tabi": return S(-9, 0.92, 1300, 0.65);
                case "jipsin": return S(-9, 0.92, 1300, 0.65);
                case "sandal": return S(-3, 1.06, 5000, 0.8);
                case "turnshoe": return S(-6, 1.02, 2400, 0.7);
                case "ottomanBoot": return S(-6, 0.98, 2400, 0.75);
                case "feltBoot": return S(-6, 0.9, 1900, 0.8);
                case "clothBoot": return S(-8, 0.86, 1400, 0.8);
                case "jinBoot": return S(-3, 0.96, 3500, 0.9);
                case "ridingBoot": return S(1, 1.02, none, 1, L("step-heel", 0.5, 0.8, 0.09, 0.04, 0, true));
                case "dressShoe": return S(1, 1.1, none, 0.9, L("step-heel", 0.45, 1, 0.07, 0.03, 0, true));
                case "heelAnkleBoot": return S(0, 1.25, none, 0.8);
                case "platformShoe": return S(1, 0.92, none, 1);
                case "boxingBoot": return S(-7, 1.05, 2800, 0.65);
                case "trainer": return S(-9, 0.9, 1500, 0.75);
                case "hikingBoot": return S(-4, 0.84, 1800, 1);
                case "tacticalBoot": return S(-4, 0.86, 1900, 1);
                case "lugBoot": return S(-3, 0.8, 1600, 1);
                case "proximityBoot": return S(-3, 0.8, 1500, 1);
                case "sabaton": return S(-5, 1, 2800, 0.75, L("crossbow-latch", 0.3, 0.9, 0.08, 0.04, 0.05));
                case "lamellarBoot": return S(-2, 0.98, 4000, 0.9, L("crossbow-latch", 0.26, 1.15, 0.07, 0.04, 0.05));
                case "kogake": return S(-6, 1, 2600, 0.8, L("step-grass-walk", 0.25, 1.5, 0.1, 0.05, 0, true), L("mailstep", 0.2, 1.5, 0.09, 0.05, 0.05));
                default: return S(0, 1, none, 1);
            }
        }

        private static double ShoeGround(string surface)
        {
            switch (surface)
            {
                case "stone": return 1;
                case "tile": return 1;
                case "wood": return 0.9;
                case "earth": return 0.5;
                case "grass": return 0.35;
                case "sand": return 0.3;
                case "snow": return 0.3;
                case "mud": return 0.15;
                case "water": return 0.05;
                default: return 0.5;
            }
        }

        private static void ShoeStep(string kind, string surface, double strength, Jitter jitter, out double trim, out double rate, out double lowpass, out double length, List<SamplePlan> layers)
        {
            Shoe shoe = ShoeOf(kind);
            double share = ShoeGround(surface);
            double cutoff = !double.IsNaN(shoe.Lowpass) ? 16000 * JsMath.Pow(shoe.Lowpass / 16000, share) : double.NaN;
            if (shoe.Layers != null)
            {
                foreach (ShoeLayer layer in shoe.Layers)
                {
                    double t = layer.Trim * (layer.Hard ? share * share : Math.Min(1, 0.5 + 2 * share)) * Lerp(0.8, 1.2, strength);
                    if (t >= 0.08) layers.Add(new SamplePlan { Set = layer.Set, Trim = t, Rate = layer.Rate * jitter.Of(0.05), Seconds = layer.Seconds, Fade = layer.Fade, Skip = 0, Delay = layer.Delay, Within = 8 });
                }
            }
            trim = JsMath.Pow(10, shoe.GainDb * share / 20);
            rate = JsMath.Pow(shoe.Rate, share);
            lowpass = !double.IsNaN(cutoff) && cutoff != 0 && cutoff < 12000 ? cutoff : double.NaN;
            length = Math.Min(1, Lerp(1, shoe.Length, share));
        }

        private static bool StepArmour(string armour, out string set, out double trim, out double rate, out bool settle)
        {
            settle = false;
            switch (armour)
            {
                case "plate": set = "armourstep"; trim = 1.45; rate = 1; return true;
                case "mail": set = "mailstep"; trim = 1.5; rate = 1; return true;
                case "lamellar": set = "lamellarstep"; trim = 1.5; rate = 1; settle = true; return true;
                case "leather": set = "lamellarstep"; trim = 0.4; rate = 0.7; return true;
                default: set = null; trim = rate = 0; return false;
            }
        }

        private static double KitRate(double kit) => SoundMath.Clamp(JsMath.Pow(20 / Math.Max(1, SoundMath.Or(kit, 20)), 0.15), 0.88, 1.1);
        public static double StepWeight(double mass) => SoundMath.Clamp((SoundMath.Or(mass, 80) - 55) / (110 - 55), 0, 1);

        private static SamplePlan ArmourTake(string armour, double strength, double rate, Jitter jitter)
        {
            if (!StepArmour(armour, out string set, out double trim, out double specRate, out _)) return null;
            return new SamplePlan { Set = set, Trim = trim * Lerp(0.8, 1.3, strength), Rate = rate * specRate * jitter.Of(0.05), Seconds = double.NaN, Fade = 0.06, Skip = 0 };
        }

        private static void ArmourTakes(string armour, double strength, double rate, Jitter jitter, double share, List<SamplePlan> into)
        {
            SamplePlan take = ArmourTake(armour, strength, rate, jitter);
            if (take == null) return;
            take.Trim *= share;
            into.Add(take);
            StepArmour(armour, out _, out _, out _, out bool settle);
            if (settle)
            {
                SamplePlan more = take.Copy();
                more.Trim = take.Trim * 0.75;
                more.Rate = take.Rate * 0.9 * jitter.Of(0.05);
                more.Delay = take.Delay + 0.07;
                more.Within = 4;
                into.Add(more);
            }
        }

        private static SamplePlan GroundStep(SoundParams p, SoundEvent e, Jitter jitter)
        {
            if (!GroundOf(p.Surface, e.Heels, out Ground ground)) return null;
            double w = StepWeight(e.Mass);
            bool run = p.Pace >= 2.8;
            double paceDb = run ? 3 : p.Pace < 0.8 ? -3 : 0;
            var layers = new List<SamplePlan>();
            ShoeStep(e.Shoe, p.Surface, Strength(p.Pace, 0.5, 6), jitter, out double shoeTrim, out double shoeRate, out double shoeLowpass, out double shoeLength, layers);
            var plan = new SamplePlan { Set = run ? ground.Run : p.Pace < 0.8 && ground.Creep != null ? ground.Creep : w > 0.75 && ground.Heavy != null ? ground.Heavy : ground.Walk };
            plan.Rate = ground.Rate * shoeRate * Lerp(1.08, 0.87, w) * (run ? 1.04 : 1) * jitter.Of(0.04);
            plan.Trim = ground.Trim * shoeTrim * JsMath.Pow(10, (Lerp(-4, 4, w) + paceDb) / 20) * SoundMath.Or(p.GroundGain, 1);
            plan.Seconds = double.NaN;
            plan.Share = Lerp(0.6, 1, w) * shoeLength * (run ? 0.85 : 1);
            plan.Fade = Lerp(0.025, 0.12, w);
            plan.Skip = 0;
            plan.Lowpass = shoeLowpass;
            if (!(double.IsNaN(p.GroundGain) || p.GroundGain == 1)) foreach (SamplePlan layer in layers) layer.Trim = layer.Trim * p.GroundGain;
            plan.Extra = layers;
            if (ground.SynthGain != 0)
            {
                plan.Synth = p.Copy();
                plan.Synth.Armour = "none";
            }
            plan.SynthGain = ground.SynthGain * shoeTrim;
            return plan;
        }

        // ---- falls

        private static bool BodyFallGround(string surface, out double trim, out double rate)
        {
            switch (surface)
            {
                case "stone": trim = 2.4; rate = 1; return true;
                case "tile": trim = 2.4; rate = 1.03; return true;
                case "wood": trim = 2.5; rate = 0.97; return true;
                case "earth": trim = 2.2; rate = 0.94; return true;
                case "grass": trim = 2; rate = 0.94; return true;
                case "sand": trim = 1.8; rate = 0.9; return true;
                case "snow": trim = 1.7; rate = 0.9; return true;
                default: trim = rate = 0; return false;
            }
        }

        private static bool BodyFallWet(string surface, out string set, out double trim, out double rate, out double synthGain)
        {
            switch (surface)
            {
                case "water": set = "step-water"; trim = 2.4; rate = 0.7; synthGain = 0.5; return true;
                case "mud": set = "step-mud"; trim = 2.4; rate = 0.72; synthGain = 0.4; return true;
                default: set = null; trim = rate = synthGain = 0; return false;
            }
        }

        /// <summary>
        /// sfx/sampled.js samplePlan for an event of `type` with its family's `p`: the plan, or null where no take fits it (its family's synth
        /// plays instead). Its jitter draws in the JS's order (an object literal's fields in turn).
        /// </summary>
        public static SamplePlan Plan(string type, SoundParams p, SoundEvent e, IAudioDice dice)
        {
            var jitter = new Jitter(dice);
            switch (type)
            {
                case "hit":
                {
                    if (p.Striker == "lash")
                    {
                        double ls = Strength(p.Energy, 2, 40);
                        bool soft = Soft.Contains(p.Covering);
                        SamplePlan shackles = null;
                        if (e.Chained) shackles = new SamplePlan { Set = "shackle", Trim = Lerp(0.5, 0.9, ls), Rate = jitter.Of(0.06), Seconds = double.NaN, Fade = 0.06, Skip = 0, Delay = 0.04 };
                        var whip = new SamplePlan
                        {
                            Set = "whip", Trim = 2.5 * (soft ? 1 : 0.6) * Lerp(0.7, 1.25, ls), Rate = (soft ? 1 : 1.1) * Lerp(1.06, 0.96, ls) * jitter.Of(0.05),
                            Seconds = (soft ? 1 : 0.6) * Lerp(0.18, 0.55, ls), Fade = Lerp(0.05, 0.2, ls), Skip = 0, Synth = soft ? null : p, SynthGain = soft ? 0 : 0.6,
                        };
                        if (shackles != null) whip.Extra = new List<SamplePlan> { shackles };
                        return whip;
                    }
                    bool limb = Limb(p.Striker, out double limbRate, out double limbTrim);
                    if (!Heads.Contains(p.Striker) && !limb) return null;
                    double s = Strength(p.Energy, 5, 400);
                    double rate = MassRate(e.Mass) * jitter.Of();
                    if (e.Part == "head" && p.Covering == "plate" && p.Striker != "body")
                        return BlowTail(new SamplePlan { Set = "helmet", Trim = (limb ? 0.8 : 1) * Lerp(0.75, 1.15, s), Rate = rate * (p.Striker == "blunt" ? 0.88 : 1) * (limb ? 1.08 : 1), Seconds = Lerp(0.22, 0.75, s), Fade = Lerp(0.06, 0.3, s), Skip = 0 }, s);
                    if (p.Covering == "wood")
                        return BlowTail(new SamplePlan { Set = "woodshield", Trim = (limb ? limbTrim * 0.75 : 1) * Lerp(0.75, 1.15, s), Rate = (limb ? limbRate : rate) * (p.Striker == "blunt" ? 0.9 : 1), Seconds = Lerp(0.12, 0.32, s), Fade = Lerp(0.04, 0.14, s), Skip = 0 }, s);
                    if (limb)
                    {
                        double q = Strength(p.Energy, 3, 300);
                        var punch = new SamplePlan { Set = "punch", Trim = limbTrim * Lerp(0.75, 1.2, q), Rate = limbRate * jitter.Of(), Seconds = Lerp(0.1, 0.26, q), Fade = Lerp(0.03, 0.1, q), Skip = 0 };
                        if (Soft.Contains(p.Covering)) return BlowTail(punch, q);
                        if (Hard.Contains(p.Covering)) return BlowTail(new SamplePlan { Set = "platepunch", Trim = limbTrim * Lerp(0.7, 1.15, q), Rate = limbRate * jitter.Of(), Seconds = Lerp(0.12, 0.3, q), Fade = Lerp(0.04, 0.12, q), Skip = 0 }, q);
                        if (Rings(p.Covering, out string ringSet, out double ringRate, out double ringTrim))
                        {
                            punch.Extra = new List<SamplePlan> { new SamplePlan { Set = ringSet, Trim = ringTrim * Lerp(0.35, 0.6, q), Rate = ringRate * limbRate * jitter.Of(0.05), Seconds = Lerp(0.12, 0.25, q), Fade = Lerp(0.04, 0.1, q), Skip = 0 } };
                            return BlowTail(punch, q);
                        }
                        return null;
                    }
                    if (Soft.Contains(p.Covering))
                    {
                        if (p.Striker == "blunt") return BlowTail(new SamplePlan { Set = "bonehit", Trim = 1, Rate = rate, Seconds = Lerp(0.22, 0.75, s), Fade = Lerp(0.04, 0.2, s), Skip = 0 }, s);
                        if (p.Striker == "point" || p.Covering == "leather") return BlowTail(new SamplePlan { Set = "stab", Trim = 0.95 * Lerp(0.8, 1.15, s), Rate = rate, Seconds = Lerp(0.14, 0.4, s), Fade = Lerp(0.04, 0.15, s), Skip = 0 }, s);
                        return BlowTail(new SamplePlan { Set = "slice", Trim = 0.85, Rate = rate, Seconds = Lerp(0.22, 0.75, s), Fade = Lerp(0.04, 0.2, s), Skip = 0 }, s);
                    }
                    if (Rings(p.Covering, out string set, out double rRate, out double rTrim))
                        return BlowTail(new SamplePlan { Set = set, Trim = rTrim * Lerp(0.75, 1.15, s), Rate = rate * rRate * (p.Striker == "blunt" ? 0.88 : 1), Seconds = Lerp(0.15, 0.45, s), Fade = Lerp(0.04, 0.15, s), Skip = 0 }, s);
                    if (Hard.Contains(p.Covering))
                        return BlowTail(new SamplePlan { Set = "break", Trim = 0.9, Rate = rate * (p.Striker == "blunt" ? 0.85 : 1), Seconds = Lerp(0.2, 0.6, s), Fade = Lerp(0.05, 0.2, s), Skip = 0 }, s);
                    return null;
                }
                case "arrowhit":
                {
                    double s = Strength(p.Energy, 8, 280);
                    string covering = e.Covering ?? p.Covering;
                    double rate = 1.12 * jitter.Of();
                    SamplePlan Arrow(string set, double trim, double low, double high) => BlowTail(new SamplePlan { Set = set, Trim = trim * Lerp(0.75, 1.15, s), Rate = rate, Seconds = Lerp(low, high, s), Fade = Lerp(0.03, 0.12, s), Skip = 0 }, s);
                    if (Soft.Contains(covering)) return Arrow("stab", 0.9, 0.12, 0.3);
                    if (Rings(covering, out string set, out double rRate, out double rTrim))
                    {
                        SamplePlan plan = Arrow(set, rTrim, 0.12, 0.3);
                        plan.Rate = rate * rRate;
                        return plan;
                    }
                    if (Hard.Contains(covering))
                    {
                        SamplePlan plan = Arrow(e.Part == "head" ? "helmet" : "break", 0.85, 0.12, 0.35);
                        plan.Rate = rate * 1.1;
                        return plan;
                    }
                    if (covering == "wood") return Arrow("woodshield", 1, 0.1, 0.25);
                    return null;
                }
                case "wound":
                {
                    double s = p.Severity;
                    switch (p.Kind)
                    {
                        case "cut": return new SamplePlan { Set = "gore", Trim = 0.7, Rate = jitter.Of(), Seconds = Lerp(0.25, 0.85, s), Fade = Lerp(0.06, 0.25, s), Skip = 0 };
                        case "stab": return new SamplePlan { Set = "stab", Trim = Lerp(0.6, 0.9, s), Rate = Lerp(1.05, 0.92, s) * jitter.Of(0.05), Seconds = Lerp(0.15, 0.4, s), Fade = Lerp(0.04, 0.15, s), Skip = 0 };
                        case "bone": return new SamplePlan { Set = "bones", Trim = 1, Rate = jitter.Of(), Seconds = Lerp(0.15, 0.5, s), Fade = Lerp(0.03, 0.12, s), Skip = 0 };
                        case "crush": return new SamplePlan { Set = "bones", Trim = 1, Rate = 0.8 * jitter.Of(0.04), Seconds = double.NaN, Fade = 0.12, Skip = 0 };
                        default: return null;
                    }
                }
                case "clash":
                {
                    double s = Strength(p.Speed, 1, 20);
                    if (p.HasWood && p.WoodShaft) return HaftPlan(p, e, s, jitter);
                    if (p.HasWood)
                        return BlowTail(new SamplePlan { Set = "woodshield", Trim = Lerp(0.75, 1.15, s), Rate = SoundMath.Clamp(JsMath.Pow(p.WoodBase / 300, 0.5), 0.9, 1.3) * jitter.Of(), Seconds = Lerp(0.1, 0.3, s) * (300 / p.WoodBase), Fade = Lerp(0.04, 0.12, s), Skip = 0 }, s);
                    if (e.A == "shieldmetal" || e.B == "shieldmetal")
                    {
                        bool bluntShield = e.A == "blunt" || e.B == "blunt";
                        return BlowTail(new SamplePlan
                        {
                            Set = "shieldclang", Trim = Lerp(0.75, 1.15, s), Rate = MassRate(e.Mass) * (bluntShield ? 0.88 : 1) * jitter.Of(), Seconds = Lerp(0.2, 0.7, s), Fade = Lerp(0.05, 0.25, s), Skip = 0,
                            Synth = p.Scrape > 0 ? ScrapeSynth(p) : null, SynthGain = 0.7,
                        }, s);
                    }
                    if (e.Deflect && e.ByPlayer)
                    {
                        string deflectSet = e.Big ? "bigdeflect" : "deflect";
                        double deflectTrim = e.Big ? 2 : 1.6;
                        double hard = Strength(SoundMath.Or(e.Energy, 10), 10, 250);
                        return new SamplePlan { Set = deflectSet, Trim = deflectTrim * Lerp(0.75, 1.25, hard), Rate = MassRate(e.Mass) * Lerp(1.04, 0.94, hard) * jitter.Of(0.03), Seconds = double.NaN, Fade = 0.2, Skip = 0 };
                    }
                    bool blunt = p.NoModes || p.FirstModeLow;
                    double dRate = e.Deflect ? 0.8 : 1, dTrim = e.Deflect ? 2.3 : 1, dSeconds = e.Deflect ? 1.4 : 1;
                    return BlowTail(new SamplePlan
                    {
                        Set = "clash", Trim = dTrim, Rate = MassRate(e.Mass) * (blunt ? 0.85 : 1) * dRate * jitter.Of(), Seconds = Lerp(0.15, 0.8, s) * dSeconds, Fade = Lerp(0.04, 0.25, s), Skip = 0,
                        Synth = p.Scrape > 0 ? ScrapeSynth(p) : null, SynthGain = 0.7,
                    }, s);
                }
                case "step":
                {
                    var armour = new List<SamplePlan>();
                    ArmourTakes(p.Armour, Strength(p.Pace, 0.5, 6), KitRate(e.Kit), jitter, SoundMath.Or(p.ArmourGain, 1), armour);
                    SamplePlan ground = GroundStep(p, e, jitter);
                    if (ground != null)
                    {
                        var extra = new List<SamplePlan>(armour);
                        extra.AddRange(ground.Extra);
                        ground.Extra = extra;
                        return ground;
                    }
                    if (armour.Count == 0) return null;
                    SamplePlan first = armour[0];
                    first.Extra = armour.GetRange(1, armour.Count - 1);
                    first.Synth = p.Copy();
                    first.Synth.Armour = "none";
                    first.SynthGain = 0.8;
                    return first;
                }
                case "fall":
                case "land":
                {
                    bool armoured = p.Armour == "plate" || p.Armour == "mail" || p.Armour == "lamellar";
                    double s = Strength(p.Speed, 0.8, 9);
                    SoundParams synth = p.Copy();
                    synth.Armour = "none";
                    bool wet = p.Kind == "fall" && BodyFallWet(p.Surface, out _, out _, out _, out _);
                    BodyFallWet(p.Surface, out string wetSet, out double wetTrim, out double wetRate, out double wetSynthGain);
                    bool hasGround = p.Kind == "fall" && (BodyFallGround(p.Surface, out _, out _) || wet);
                    double groundTrim = 0, groundRate = 0;
                    if (hasGround && !BodyFallGround(p.Surface, out groundTrim, out groundRate)) { groundTrim = wetTrim; groundRate = wetRate; }
                    double w = SoundMath.Clamp((SoundMath.Or(e.Mass, 80) - 50) / (120 - 50), 0, 1);
                    SamplePlan body = null;
                    if (hasGround)
                    {
                        body = new SamplePlan { Set = wet ? wetSet : "bodyfall", Trim = groundTrim * Lerp(0.6, 1.15, s) * JsMath.Pow(10, Lerp(-3, 3, w) / 20) };
                        body.Rate = groundRate * SoundMath.Clamp(JsMath.Pow(80 / Math.Max(40, SoundMath.Or(e.Mass, 80)), 0.25), 0.85, 1.15) * jitter.Of(0.04);
                        body.Seconds = Lerp(0.3, 1.1, s) * Lerp(0.85, 1.2, w);
                        body.Fade = Lerp(0.06, 0.3, s);
                        body.Skip = 0;
                    }
                    if (!armoured)
                    {
                        if (body == null) return null;
                        body.Synth = wet ? synth : null;
                        body.SynthGain = wet ? wetSynthGain : 0;
                        return body;
                    }
                    if (p.Kind == "fall")
                    {
                        var clatter = new SamplePlan { Set = "clatter", Trim = (p.Armour == "plate" ? 0.75 : p.Armour == "lamellar" ? 0.6 : 0.5) * Lerp(0.6, 1.1, s) };
                        clatter.Rate = SoundMath.Clamp(JsMath.Pow(85 / Math.Max(40, SoundMath.Or(e.Mass, 85)), 0.2), 0.85, 1.15) * 0.9 * jitter.Of(0.04);
                        clatter.Seconds = Lerp(0.4, 1, s);
                        clatter.Fade = 0.2;
                        clatter.Skip = 0;
                        clatter.Extra = body != null ? new List<SamplePlan> { body } : new List<SamplePlan>();
                        clatter.Synth = body != null && !wet ? null : synth;
                        clatter.SynthGain = wet ? wetSynthGain : 1;
                        return clatter;
                    }
                    SamplePlan landed = ArmourTake(p.Armour, s, 0.9, jitter);
                    landed.Trim = landed.Trim * 0.65;
                    landed.Synth = synth;
                    landed.SynthGain = 1;
                    return landed;
                }
                case "clatter":
                {
                    double s = Strength(p.Speed, 1.2, 8);
                    return new SamplePlan { Set = "clatter", Trim = Lerp(0.6, 1, s), Rate = MassRate(p.Mass) * jitter.Of(), Seconds = Lerp(0.3, 1, s), Fade = Lerp(0.08, 0.3, s), Skip = 0 };
                }
                case "swing":
                {
                    if (e.Head == "fist" || e.Head == "foot")
                    {
                        double s = Strength(p.Speed, 4, 14);
                        return new SamplePlan
                        {
                            Set = "fistswing", Trim = 18 * Lerp(0.7, 1.3, s), Rate = SoundMath.Clamp(JsMath.Pow(p.Speed / 9, 0.15), 0.9, 1.12) * (e.Head == "foot" ? 0.85 : 1) * jitter.Of(0.05),
                            Seconds = SoundMath.Clamp(SoundMath.Or(e.Reach, 0.25), 0.15, 0.4) * Lerp(0.8, 1.2, s), Fade = 0.03, Skip = 0, FromEnd = true,
                        };
                    }
                    if (e.Head == "blade")
                    {
                        double s = Strength(p.Speed, 8, 35);
                        return new SamplePlan { Set = "bladeswing", Trim = Lerp(0.8, 1.2, s), Rate = SoundMath.Clamp(JsMath.Pow(p.Speed / 20, 0.2), 0.88, 1.15) * jitter.Of(0.05), Seconds = SoundMath.Clamp(p.Seconds * 1.6, 0.12, 0.3), Fade = 0.06, Skip = 0 };
                    }
                    if (e.Head != "blunt") return null;
                    return new SamplePlan { Set = "maceswing", Trim = 0.9, Rate = SoundMath.Clamp(JsMath.Pow(p.Speed / 15, 0.2), 0.85, 1.2) * jitter.Of(0.05), Seconds = SoundMath.Clamp(p.Seconds * 2, 0.25, 0.6), Fade = 0.12, Skip = 0.06 };
                }
                case "voice":
                {
                    CryInfo cry = e.Cry;
                    if (cry == null) return null;
                    double i = SoundMath.Clamp(cry.Intensity, 0, 1);
                    double hold = cry.Hold;
                    double share = cry.Held ? 1 : (cry.Kind == "hurt" ? Lerp(0.6, 1, i) : 1) * Math.Min(1, hold);
                    return new SamplePlan { Set = "voice-" + cry.Sex + "-" + cry.Kind, Trim = Lerp(0.55, 1, i), Rate = cry.Rate, Seconds = double.NaN, Share = share, Fade = CryFade(cry.Kind) * hold, Skip = 0 };
                }
                case "mortal":
                    return new SamplePlan { Set = "mortal", Trim = 1, Rate = jitter.Of(0.02), Seconds = double.NaN, Fade = 0.25, Skip = 0 };
                case "charge":
                    return new SamplePlan { Set = "charge", Trim = 1, Rate = jitter.Of(0.03), Seconds = double.NaN, Fade = 0.5, Skip = 0 };
                default:
                    return null;
            }
        }

        private static SoundParams ScrapeSynth(SoundParams p)
        {
            SoundParams synth = p.Copy();
            synth.NoModes = true;
            synth.FirstModeLow = false;
            return synth;
        }

        private static double CryFade(string kind)
        {
            switch (kind)
            {
                case "hurt": return 0.06;
                case "scream": return 0.12;
                case "moan": return 0.25;
                case "fear": return 0.1;
                case "dying": return 0.35;
                case "gag": return 0.08;
                case "flee": return 0.12;
                default: return 0.08;
            }
        }

        /// <summary>HAFT_SOUND: a staff or a spear's shaft met (sampled.js haftPlan).</summary>
        private static SamplePlan HaftPlan(SoundParams p, SoundEvent e, double s, Jitter jitter)
        {
            bool slide = p.Scrape > 0;
            bool both = p.WoodBoth && !slide;
            double rate = MassRate(e.Mass) * (both ? 1.15 : 1) * jitter.Of();
            double seconds = (slide ? Lerp(0.22, 0.5, s) : Lerp(0.16, 0.4, s)) * (both ? 0.7 : 1);
            var plan = new SamplePlan
            {
                Set = slide ? "haftslide" : "hafthit", Trim = slide ? Lerp(0.6, 1.05, s) : Lerp(0.7, 1.2, s), Rate = rate, Seconds = seconds,
                Fade = slide ? Lerp(0.06, 0.16, s) : Lerp(0.04, 0.14, s), Skip = 0, SampledOnly = true,
            };
            if (slide) return plan;
            BlowTail(plan, s);
            if (e.Deflect && !both)
                plan.Extra = new List<SamplePlan> { new SamplePlan { Set = "haftslide", Trim = 0.75 * Lerp(0.6, 1.05, s), Rate = rate, Seconds = Lerp(0.22, 0.5, s), Fade = Lerp(0.06, 0.16, s), Skip = 0, Delay = 0.04 } };
            return plan;
        }

        /// <summary>sampled.js breathPlan: a breath heard only when he is all but spent (BREATH_TAKES.from 0.67), else null.</summary>
        public static SamplePlan BreathPlan(double inSeconds, double outSeconds, bool inhale, double exertion, string sex, double rate)
        {
            if (!(exertion >= 0.67)) return null;
            return new SamplePlan
            {
                Set = "breath-" + (sex == "female" ? "female" : "male") + "-" + (inhale ? "in" : "out"), Trim = 1, Rate = rate, Seconds = (inhale ? inSeconds : outSeconds) * 1.05,
                Fade = inhale ? 0.08 : 0.12, Skip = 0,
            };
        }
    }
}
