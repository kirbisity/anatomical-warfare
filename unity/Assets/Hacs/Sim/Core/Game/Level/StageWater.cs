// src/levelmode/water.js (slice B3-L2): standing water (the crypt's flooded way, the cistern, the cesspool; a battle's soaked ground), where it lies
// and what a man does to it as he wades, as pure data and decisions. A body of water is the census' Water (world.stage.level.waters[]: a section's
// `water` decor with its section). waterViscosity and wadeDrag for a battle's soft ground are Physics/FieldWorks.cs (:709-717); waterViscosity is
// here again for a stage's water (its own `viscosity`, else its murk's), as level.js reads it. wadeDrag over a stage's water is level.js's (B3-L4a).
// The ripples are plain records (WaterRipple, a pool of them), as kitwater.js keeps them; `memory` is waterSources' Map of the frame before.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>water.js:19 WATER (and :49 BATTLE_WATER): how ripples and splashes are made, and the viscosity by murk.</summary>
    public sealed class WaterSpec
    {
        public double Ripples, Speed, Life, FootSpeed, StepGap, WakeSpeed, WakeGap, WakeBack, SplashSpeed, SplashDrops, DropSpeed, BigDrops, Above;

        /// <summary>`viscosity[murk]`: clear 1, sludge 1.6, mud 2; null for a murk it has none for.</summary>
        public double? Viscosity(string murk)
        {
            switch (murk)
            {
                case "clear": return 1;
                case "sludge": return 1.6;
                case "mud": return 2;
                default: return null;
            }
        }

        /// <summary>`{ ...spec }`.</summary>
        public WaterSpec Copy() => (WaterSpec)MemberwiseClone();
    }

    /// <summary>A ripple: `{ x, z, born (s), amp, water (id, or null) }`.</summary>
    public sealed class WaterRipple
    {
        public double X, Z, Born, Amp;
        public string Water;
    }

    /// <summary>A pool of ripples: `{ list, max }`.</summary>
    public sealed class RipplePool
    {
        public List<WaterRipple> List = new List<WaterRipple>();
        public double Max;
    }

    /// <summary>A ripple's ring now: `{ radius, strength }`.</summary>
    public sealed class RippleRing
    {
        public double Radius, Strength;
    }

    /// <summary>A splash: `{ at, count, speed, water }`.</summary>
    public sealed class WaterSplash
    {
        public double[] At;
        public double Count, Speed;
        public string Water;
    }

    /// <summary>A man as waterSources reads him: `{ id, feet: [[x, y, z], [x, y, z]], hips: [x, y, z] }`.</summary>
    public sealed class WaterMan
    {
        public double Id;
        public double[][] Feet;
        public double[] Hips;
    }

    /// <summary>What waterSources keeps of a man from the frame before: `{ time, feet, hips, stepAt, wakeAt, inWater }`.</summary>
    public sealed class WaterKept
    {
        public double Time;
        public double[][] Feet;
        public double[] Hips;
        public double[] StepAt;
        public double WakeAt;
        public bool InWater;
    }

    /// <summary>waterSources' result: `{ ripples, splashes }`.</summary>
    public sealed class WaterSources
    {
        public List<WaterRipple> Ripples = new List<WaterRipple>();
        public List<WaterSplash> Splashes = new List<WaterSplash>();
    }

    /// <summary>water.js:96 STENCH.</summary>
    public static class StageStench
    {
        public const double Near = 1.5, Far = 9, Above = 2.5, Thin = 0.7, Thick = 1, ThickFrom = 1.6, ThickAt = 2, Waist = 0.5;
    }

    public static class StageWaterFns
    {
        /// <summary>water.js:19 WATER (a fresh copy: a caller's changes are its own).</summary>
        public static WaterSpec Water() => new WaterSpec
        {
            Ripples = 24, Speed = 0.75, Life = 2.6, FootSpeed = 0.55, StepGap = 0.3, WakeSpeed = 0.35, WakeGap = 0.22, WakeBack = 0.35,
            SplashSpeed = 2.6, SplashDrops = 4, DropSpeed = 3.2, BigDrops = 26, Above = 0.06,
        };

        /// <summary>water.js:49 BATTLE_WATER: WATER's keys, with a battle's fewer, shorter-lived rings.</summary>
        public static WaterSpec BattleWater()
        {
            WaterSpec spec = Water();
            spec.Ripples = 40;
            spec.Life = 1.7;
            spec.FootSpeed = 0.9;
            spec.StepGap = 0.55;
            spec.WakeSpeed = 0.6;
            spec.WakeGap = 0.8;
            spec.SplashSpeed = 3.2;
            return spec;
        }

        /// <summary>
        /// water.js:56 worksWaters(works, over = 0.008): a body of water over each soft place of mud with water standing on it, as a stage's `water`
        /// decor: `{ kind, id: 'field-k', shape, murk, viscosity, at, size, bed }` (no section).
        /// </summary>
        public static List<Water> WorksWaters(Works works, double over = 0.008)
        {
            var waters = new List<Water>();
            List<Soft> soft = works?.Soft;
            if (soft == null) return waters;
            int index = 0;
            for (int i = 0; i < soft.Count; i++)
            {
                Soft area = soft[i];
                if (!(area.Surface == "mud" && area.Water > 0)) continue;
                waters.Add(new Water
                {
                    Kind = "water", Id = "field-" + index, Shape = area.Shape ?? "rect", Murk = area.Murk ?? "mud", Viscosity = area.Viscosity,
                    At = new[] { (area.X[0] + area.X[1]) / 2, over + area.Water, (area.Z[0] + area.Z[1]) / 2 }, Size = new[] { area.X[1] - area.X[0], area.Z[1] - area.Z[0] }, Bed = -area.Firm,
                });
                index += 1;
            }
            return waters;
        }

        /// <summary>water.js:67 stageWaters(stage): every section's `water` decor, with its section's id.</summary>
        public static List<Water> StageWaters(Def stage)
        {
            var waters = new List<Water>();
            for (int s = 0; s < stage.Sections.Count; s++)
            {
                Section section = stage.Sections[s];
                if (section.Decor == null) continue;
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor decor = section.Decor[d];
                    if (decor.Kind != "water") continue;
                    // (`{ ...decor, section }`: a water decor's keys are kind, id, shape, at, size, bed, murk and viscosity, the census' Water's.)
                    waters.Add(new Water { Kind = decor.Kind, Id = decor.Id, Shape = decor.Shape, At = decor.At, Size = Numbers(decor.Size), Bed = decor.Bed ?? double.NaN, Murk = decor.Murk, Viscosity = decor.Viscosity, Section = section.Id });
                }
            }
            return waters;
        }

        private static double[] Numbers(JsValue value)
        {
            if (value.IsNullish) return null;
            if (value.Object is double[] numbers) return numbers;
            var list = (IList<JsValue>)value.Object;
            var made = new double[list.Count];
            for (int i = 0; i < made.Length; i++) made[i] = list[i].Number;
            return made;
        }

        /// <summary>water.js:74 waterContains: whether (x, z) lies over the water's surface (its rectangle or ellipse).</summary>
        public static bool WaterContains(Water water, double x, double z)
        {
            double dx = x - water.At[0];
            double dz = z - water.At[2];
            double hw = water.Size[0] / 2;
            double hd = water.Size[1] / 2;
            if (water.Shape == "ellipse") return (dx * dx) / (hw * hw) + (dz * dz) / (hd * hd) <= 1;
            return Math.Abs(dx) <= hw && Math.Abs(dz) <= hd;
        }

        /// <summary>water.js:84 waterAt: the water a point [x, y, z] is in (under its surface, `above` m over it at most, not a hand below its bed), or null.</summary>
        public static Water WaterAt(IList<Water> waters, double x, double y, double z, double above = 0.06)
        {
            for (int i = 0; i < waters.Count; i++)
            {
                Water water = waters[i];
                if (y > water.At[1] + above || y < water.Bed - 0.3) continue;
                if (WaterContains(water, x, z)) return water;
            }
            return null;
        }

        /// <summary>water.js:211 waterViscosity, of a stage's water: its own `viscosity`, else its murk's (WATER.viscosity), else 1.</summary>
        public static double WaterViscosity(Water water) => water.Viscosity ?? Water().Viscosity(water.Murk) ?? 1;

        /// <summary>water.js:99 waterStench: a body of water's stink, 0..1: none but for sludge, by how thick it is.</summary>
        public static double WaterStench(Water water)
        {
            if (water.Murk != "sludge") return 0;
            double v = water.Viscosity ?? 1.6;
            double share = Js.Max(0, Js.Min(1, (v - StageStench.ThickFrom) / (StageStench.ThickAt - StageStench.ThickFrom)));
            return StageStench.Thin + (StageStench.Thick - StageStench.Thin) * share;
        }

        /// <summary>water.js:107 stenchAt: the smell at a man's head from the waters (0..1): the strongest, full within `near` m of an edge, none past `far`.</summary>
        public static double StenchAt(IList<Water> waters, double x, double y, double z)
        {
            double most = 0;
            for (int i = 0; i < waters.Count; i++)
            {
                Water water = waters[i];
                double reek = WaterStench(water);
                if (reek <= most) continue;
                double hw = water.Size[0] / 2;
                double hd = water.Size[1] / 2;
                double dx = x - water.At[0];
                double dz = z - water.At[2];
                double outside;
                if (water.Shape == "ellipse") outside = Js.Max(0, JsMath.Hypot(dx / hw, dz / hd) - 1) * Js.Min(hw, hd);
                else outside = JsMath.Hypot(Js.Max(0, Math.Abs(dx) - hw), Js.Max(0, Math.Abs(dz) - hd));
                double up = Js.Max(0, Math.Abs(y - water.At[1]) - StageStench.Above);
                double apart = JsMath.Hypot(outside, up);
                double share = Js.Max(0, Js.Min(1, 1 - (apart - StageStench.Near) / (StageStench.Far - StageStench.Near)));
                most = Js.Max(most, reek * share);
            }
            return most;
        }

        /// <summary>water.js:128 waterDepth: how deep the water is over its bed (m).</summary>
        public static double WaterDepth(Water water) => water.At[1] - water.Bed;

        /// <summary>water.js:131 newRipples: a pool of ripples (max WATER.ripples by default).</summary>
        public static RipplePool NewRipples(double max = 24) => new RipplePool { Max = max };

        /// <summary>water.js:134 addRipple: add a ripple; the oldest (the first of the earliest born) goes when the pool is full.</summary>
        public static WaterRipple AddRipple(RipplePool pool, WaterRipple ripple)
        {
            if (pool.List.Count >= pool.Max)
            {
                int oldest = 0;
                for (int k = 1; k < pool.List.Count; k += 1) if (pool.List[k].Born < pool.List[oldest].Born) oldest = k;
                pool.List.RemoveAt(oldest);
            }
            pool.List.Add(ripple);
            return ripple;
        }

        /// <summary>water.js:145 ageRipples: forget the ripples that have died out by `time`.</summary>
        public static RipplePool AgeRipples(RipplePool pool, double time, WaterSpec config = null)
        {
            config ??= Water();
            var kept = new List<WaterRipple>();
            for (int i = 0; i < pool.List.Count; i++) if (time - pool.List[i].Born < config.Life) kept.Add(pool.List[i]);
            pool.List = kept;
            return pool;
        }

        /// <summary>water.js:151 rippleRing: a ripple's ring now, or null once it has died out (or before it is born).</summary>
        public static RippleRing RippleRingAt(WaterRipple ripple, double time, WaterSpec config = null)
        {
            config ??= Water();
            double age = time - ripple.Born;
            if (age < 0 || age >= config.Life) return null;
            return new RippleRing { Radius = age * config.Speed, Strength = ripple.Amp * JsMath.Pow(1 - age / config.Life, 2) };
        }

        /// <summary>
        /// water.js:162 waterSources: what the men do to the water this frame (`memory`: id -> what was kept the frame before, updated): a foot ringing
        /// the water as it moves in it, a wake behind a man wading, a splash from a running foot, a big ring and drops from a body come down into it.
        /// </summary>
        public static WaterSources Sources(IList<Water> waters, IList<WaterMan> men, OrderedMap<double, WaterKept> memory, double time, WaterSpec config = null)
        {
            config ??= Water();
            var made = new WaterSources();
            for (int m = 0; m < men.Count; m++)
            {
                WaterMan man = men[m];
                WaterKept kept = memory.TryGetValue(man.Id, out WaterKept had) ? had : null;
                double dt = kept != null ? time - kept.Time : 0;
                var feet = new double[man.Feet.Length][];
                for (int k = 0; k < feet.Length; k++) feet[k] = (double[])man.Feet[k].Clone();
                var next = new WaterKept
                {
                    Time = time, Feet = feet, Hips = (double[])man.Hips.Clone(),
                    StepAt = kept?.StepAt ?? new[] { double.NegativeInfinity, double.NegativeInfinity }, WakeAt = kept?.WakeAt ?? double.NegativeInfinity, InWater = false,
                };
                memory[man.Id] = next;
                // (A man put somewhere new, or the first sight of him, is not a man moving: nothing is made from it.)
                if (kept == null || dt <= 0 || dt > 0.25) continue;
                double low = man.Hips[1];
                for (int k = 0; k < man.Feet.Length; k++) low = Js.Min(low, man.Feet[k][1]);
                Water hipsWater = WaterAt(waters, man.Hips[0], low, man.Hips[2]);
                next.InWater = hipsWater != null;
                // A body coming down into the water fast: the hips falling, and the feet just gone under.
                double fall = (kept.Hips[1] - man.Hips[1]) / dt;
                if (hipsWater != null && fall > config.DropSpeed && !kept.InWater)
                {
                    made.Ripples.Add(new WaterRipple { X = man.Hips[0], Z = man.Hips[2], Born = time, Amp = Js.Min(2.2, 0.8 + fall / config.DropSpeed * 0.5), Water = hipsWater.Id });
                    made.Splashes.Add(new WaterSplash { At = new[] { man.Hips[0], hipsWater.At[1], man.Hips[2] }, Count = config.BigDrops, Speed = Js.Min(6, 1.5 + fall * 0.4), Water = hipsWater.Id });
                    next.StepAt = new[] { time, time };
                    next.WakeAt = time;
                    continue;
                }
                for (int k = 0; k < man.Feet.Length; k++)
                {
                    double[] foot = man.Feet[k];
                    Water water = WaterAt(waters, foot[0], foot[1], foot[2], config.Above);
                    if (water == null) continue;
                    double[] before = kept.Feet[k];
                    double speed = JsMath.Hypot(foot[0] - before[0], foot[1] - before[1], foot[2] - before[2]) / dt;
                    bool entered = before[1] > water.At[1] + config.Above;
                    if ((speed > config.FootSpeed || entered) && time - next.StepAt[k] >= config.StepGap)
                    {
                        next.StepAt[k] = time;
                        made.Ripples.Add(new WaterRipple { X = foot[0], Z = foot[2], Born = time, Amp = Js.Min(1, 0.35 + speed * 0.18), Water = water.Id });
                        if (speed > config.SplashSpeed) made.Splashes.Add(new WaterSplash { At = new[] { foot[0], water.At[1], foot[2] }, Count = config.SplashDrops, Speed = Js.Min(3.5, speed * 0.6), Water = water.Id });
                    }
                }
                // The wake: the hips moving through the water leave rings behind them.
                if (hipsWater != null)
                {
                    double vx = (man.Hips[0] - kept.Hips[0]) / dt;
                    double vz = (man.Hips[2] - kept.Hips[2]) / dt;
                    double speed = JsMath.Hypot(vx, vz);
                    if (speed > config.WakeSpeed && time - next.WakeAt >= config.WakeGap)
                    {
                        next.WakeAt = time;
                        double back = config.WakeBack / speed;
                        made.Ripples.Add(new WaterRipple { X = man.Hips[0] - vx * back, Z = man.Hips[2] - vz * back, Born = time, Amp = Js.Min(0.9, 0.25 + speed * 0.12), Water = hipsWater.Id });
                    }
                }
            }
            return made;
        }
    }
}
