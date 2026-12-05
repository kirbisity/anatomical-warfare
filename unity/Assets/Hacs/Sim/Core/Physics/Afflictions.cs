// src/physics/afflictions.js (slice C7.5a): two afflictions besides being tired, each a number or two on the man: nausea from filth
// (its smell, `fighter.stench`, and his standing in it, `fighter.steeped`) and the chill of the cold on his hands (`fighter.cold`).
// Tuning: AFFLICT below. Calls into other slices' code: DownUpPlaceholders.
//
// Keys the census never saw (needs/c7-5a.md), read as undefined, a write throwing until E4 adds them: `fighter.nausea`,
// `fighter.stench`, `fighter.steeped`, `fighter.coldHarm`, `fighter.body.inputs.wader`, `world.groundChill`, `fighter.cold.groundUntil`,
// `fighter.cold.ground`. No state holds a stench or a man steeped, so stepNausea returns at its first test; stepCold runs whole until
// the hands are numb enough to harm (`coldHarm`).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.DownUpPlaceholders;

namespace Hacs.Sim.Physics
{
    /// <summary>`fighter.nausea` (afflictions.js:179): `{ level, smelt, gagged, nextHeave, heaveAt }`. No field on the fighter yet (census gap).</summary>
    public sealed class NauseaState
    {
        public double Level;
        public double Smelt;
        public bool Gagged;
        public double? NextHeave;
        public double HeaveAt;
    }

    /// <summary>groundContact's result (afflictions.js:254): `{ share, tau, at, frozen }`.</summary>
    public sealed class GroundContact
    {
        public double Share;
        public double Tau;
        public double At;
        public bool Frozen;
    }

    /// <summary>One of AFFLICT.cold.ground.kinds (afflictions.js:136): `{ tau, most?, least?, frozen?, freezes? }`.</summary>
    public sealed class GroundKind
    {
        public readonly double Tau;
        public readonly double? Most;
        public readonly double? Least;
        public readonly bool Frozen;
        public readonly string Freezes;

        public GroundKind(double tau, double? most = null, double? least = null, bool frozen = false, string freezes = null)
        {
            Tau = tau;
            Most = most;
            Least = least;
            Frozen = frozen;
            Freezes = freezes;
        }
    }

    public static class Afflictions
    {
        /// <summary>afflictions.js:32 AFFLICT.nausea.</summary>
        public static class AfflictNausea
        {
            public const double Rise = 0.25, Fall = 1.0 / 50, Adapt = 90, AdaptFloor = 0.5, Ceiling = 0.45, Recovery = 0.35, Sink = 0.05;
            public const double GagFrom = 0.2, RetchFrom = 0.45, RetchEveryFrom = 4, RetchEveryTo = 10, RetchWind = 0.14, HeaveSeconds = 0.9;
        }

        /// <summary>afflictions.js:53 AFFLICT.cold.</summary>
        public static class AfflictCold
        {
            public const double Blood = 34, StartBlood = 0.6, PerfuseFrom = 0.15, PerfuseWatts = 350, PerfuseLeast = 0.1;
            public const double Tau = 300, KeepTau = 2.5, Keep = 0.5, Clothes = 0.85, WetTau = 6, WaterFloor = 0.5;
            public const double ShellShare = 0.35, ShellFatK = 0.2, ShellFatDensity = 900, ShellFatUnder = 0.7, ShellMuscleK = 0.42, ShellMuscleDensity = 1060;
            public const double From = 20, Full = 8, StrengthAt1 = 0.75, Shiver = 0.004;
            public const double HarmFrom = 0.75, HarmRate = 0.0006, FrostFrom = 0, FrostRate = 0.0006, HarmMost = 0.5, Fatal = 1;
            public const double GroundPoseCrawl = 0.4, GroundPoseLying = 0.3, GroundHarmMost = 1, GroundFreezeAt = 0, GroundLook = 0.5;
            public const bool GroundEverywhere = false;

            /// <summary>AFFLICT.cold.dress[kind] (afflictions.js:72): null where the outfit has none.</summary>
            public static double? Dress(string kind)
            {
                switch (kind)
                {
                    case "none": return 0.05;
                    case "sumo": return 0.05;
                    case "mma": return 0.1;
                    case "sports": return 0.2;
                    case "rags": return 0.3;
                    case "retiarius": return 0.1;
                    case "hoplomachus": return 0.15;
                    case "thraex": return 0.15;
                    case "murmillo": return 0.15;
                    case "secutor": return 0.15;
                    case "commodus": return 0.2;
                    case "lorarius": return 0.2;
                    case "maximus": return 0.4;
                    case "mexicaElite": return 0.4;
                    case "silverback": return 1.1;
                    case "monkeyFur": return 1.1;
                    case "joseonCivilian": return 0.7;
                    default: return null;
                }
            }

            /// <summary>AFFLICT.cold.ground.kinds[name] (afflictions.js:136): null for a name it does not know.</summary>
            public static GroundKind GroundKindOf(string name)
            {
                switch (name)
                {
                    case "snow": return new GroundKind(3, most: 0, frozen: true);
                    case "ice": return new GroundKind(6, most: 0, frozen: true);
                    case "frozen": return new GroundKind(5, most: 0, frozen: true);
                    case "stone": return new GroundKind(5);
                    case "earth": return new GroundKind(3, freezes: "frozen");
                    case "mud": return new GroundKind(5, least: 0.5, freezes: "frozen");
                    case "wood": return new GroundKind(1.5);
                    default: return null;
                }
            }

            /// <summary>AFFLICT.cold.ground.surfaces[name] (afflictions.js:145): audio/surface.js's names to the kinds; null where it has none.</summary>
            public static string GroundSurface(string name)
            {
                switch (name)
                {
                    case "grass": return "earth";
                    case "sand": return "earth";
                    case "tile": return "stone";
                    default: return null;
                }
            }
        }

        private static double AfflictClamp(double value) => Js.Max(0, Js.Min(1, value));

        // ---- census gaps ----

        /// <summary>`fighter.nausea`: no field (census gap), undefined in every state.</summary>
        private static NauseaState NauseaStateOf(Fighter fighter) => null;

        private static NauseaState SetNausea(Fighter fighter, NauseaState value) => throw CensusGap("fighter.nausea", "afflictions.js:179 stepNausea");

        /// <summary>`fighter.stench`, `fighter.steeped` (set by levelmode/level.js): no fields (census gap), undefined in every state.</summary>
        private static double? Stench(Fighter fighter) => null;

        private static double? Steeped(Fighter fighter) => null;

        /// <summary>`fighter.body.inputs.wader`: no field (census gap), undefined in every state.</summary>
        private static bool Wader(BodyModel body) => false;

        /// <summary>`world.groundChill` (a stage's): no field (census gap), undefined in every state.</summary>
        private static bool GroundChill(World world) => false;

        /// <summary>`fighter.cold.groundUntil`: no field (census gap), undefined in every state.</summary>
        private static double? GroundUntil(Engine.Cold cold) => null;

        /// <summary>`fighter.coldHarm`: no field (census gap), undefined in every state.</summary>
        private static double? ColdHarm(Fighter fighter) => null;

        // ---- Nausea ----

        /// <summary>afflictions.js:159 nauseaOf: his nausea, 0..1.</summary>
        public static double NauseaOf(Fighter fighter) => NauseaStateOf(fighter)?.Level ?? 0;

        /// <summary>afflictions.js:162 staminaCeiling: the stamina bar's ceiling for his nausea: 1 clear, lower the sicker.</summary>
        public static double StaminaCeiling(Fighter fighter) => 1 - AfflictNausea.Ceiling * NauseaOf(fighter);

        /// <summary>afflictions.js:165 nauseaRecovery: his recovery's share for his nausea.</summary>
        public static double NauseaRecovery(Fighter fighter) => 1 - AfflictNausea.Recovery * NauseaOf(fighter);

        /// <summary>afflictions.js:168 recoverUnder: a stamina recovered by `gain`, not past his ceiling (and, over it already, kept where it is).</summary>
        public static double RecoverUnder(Fighter fighter, double gain)
        {
            double ceiling = StaminaCeiling(fighter);
            return Js.Min(Js.Max(ceiling, fighter.Stamina), fighter.Stamina + gain);
        }

        /// <summary>
        /// afflictions.js:174 stepNausea: each step, his nausea toward what he smells and stands in; the first gag; a heave now and then.
        /// Nothing for a man never near filth.
        /// </summary>
        public static void StepNausea(World world, Fighter fighter, double dt)
        {
            double smell = Stench(fighter) ?? 0;
            double steeped = Steeped(fighter) ?? 0;
            if (NauseaStateOf(fighter) == null && smell <= 0 && steeped <= 0) return;
            NauseaState state = NauseaStateOf(fighter) ?? SetNausea(fighter, new NauseaState { Level = 0, Smelt = 0, Gagged = false, NextHeave = null, HeaveAt = double.NegativeInfinity });
            if (fighter.Body.Gear.Machine || Wader(fighter.Body) || fighter.State == "out") return;
            state.Smelt = smell > 0.05 ? state.Smelt + dt : Js.Max(0, state.Smelt - dt);
            double worn = AfflictNausea.AdaptFloor + (1 - AfflictNausea.AdaptFloor) * JsMath.Exp(-state.Smelt / AfflictNausea.Adapt);
            double exposure = Js.Max(steeped, smell * worn);
            double rate = exposure > state.Level ? AfflictNausea.Rise : AfflictNausea.Fall;
            state.Level += (exposure - state.Level) * (1 - JsMath.Exp(-rate * dt));
            if (state.Level < 1e-4 && exposure <= 0) state.Level = 0;
            // The first breath of it.
            if (!state.Gagged && Js.Max(smell, steeped) >= AfflictNausea.GagFrom)
            {
                state.Gagged = true;
                state.HeaveAt = world.Time;
                SoundVoice(world, fighter, "gag", Js.Max(smell, steeped));
            }
            // His stamina over his ceiling sinks to it.
            double ceiling = StaminaCeiling(fighter);
            if (fighter.Stamina > ceiling) fighter.Stamina = Js.Max(ceiling, fighter.Stamina - AfflictNausea.Sink * dt);
            // A heave: winded, heard, and the next one drawn.
            if (state.Level < AfflictNausea.RetchFrom)
            {
                state.NextHeave = null;
                return;
            }
            // (`world.random ?? Math.random`: the world's stream.)
            state.NextHeave ??= world.Time + HeaveInterval(world, state);
            if (world.Time < state.NextHeave || fighter.State != "up") return;
            state.NextHeave = world.Time + HeaveInterval(world, state);
            state.HeaveAt = world.Time;
            double loss = Js.Min(Js.Max(0, fighter.Stamina), AfflictNausea.RetchWind * state.Level);
            fighter.Stamina -= loss;
            fighter.WindDebt = fighter.WindDebt + loss;
            SoundVoice(world, fighter, "gag", state.Level);
        }

        /// <summary>stepNausea's `interval` (afflictions.js:202): s to the next heave, over the nausea.</summary>
        private static double HeaveInterval(World world, NauseaState state) =>
            (AfflictNausea.RetchEveryFrom + (AfflictNausea.RetchEveryTo - AfflictNausea.RetchEveryFrom) * world.Rng.Next()) / state.Level;

        /// <summary>afflictions.js:214 heaveOf: how far into a heave the screen is (0 none .. 1 at its start), for the view.</summary>
        public static double HeaveOf(Fighter fighter, double time)
        {
            double at = NauseaStateOf(fighter)?.HeaveAt ?? double.NegativeInfinity;
            return AfflictClamp(1 - (time - at) / AfflictNausea.HeaveSeconds);
        }

        // ---- Cold ----

        /// <summary>afflictions.js:222 chillOf: his chill, 0 (hands warm) .. 1 (numb).</summary>
        public static double ChillOf(Fighter fighter)
        {
            if (fighter.Cold == null) return 0;
            double hands = fighter.Cold.Hands;
            return AfflictClamp((AfflictCold.From - hands) / (AfflictCold.From - AfflictCold.Full));
        }

        /// <summary>afflictions.js:230 coldStrength: his muscles' drive for the cold: 1 warm, `strengthAt1` numb.</summary>
        public static double ColdStrength(Fighter fighter) => 1 - (1 - AfflictCold.StrengthAt1) * ChillOf(fighter);

        /// <summary>afflictions.js:233 groundChills: whether a world's ground chills a man down on it.</summary>
        public static bool GroundChills(World world) => AfflictCold.GroundEverywhere || GroundChill(world);

        /// <summary>
        /// afflictions.js:240 groundContact: the ground he is against, crawling or lying, in air at `air` C: or null standing, on nothing
        /// it knows, or in a world whose ground does not chill. What he is on is looked at every `look` s.
        /// </summary>
        public static GroundContact GroundContactOf(World world, Fighter fighter, double air)
        {
            string pose = JsTruth.Of(fighter.Crawling) ? "crawl" : fighter.State == "down" ? "lying" : null;
            if (pose == null || !GroundChills(world)) return null;
            Engine.Cold cold = fighter.Cold;
            double time = world.Time;
            if (!(time < GroundUntil(cold)))
            {
                // `cold.groundUntil = time + look`, `cold.ground = surfaceAt(...)`: no fields (census gap).
                throw CensusGap("fighter.cold.groundUntil", "afflictions.js:247 groundContact");
            }
            string ground = null; // `cold.ground`: census gap, undefined
            GroundKind kind = AfflictCold.GroundKindOf(AfflictCold.GroundSurface(ground) ?? ground);
            if (kind == null) return null;
            if (kind.Freezes != null && air <= AfflictCold.GroundFreezeAt) kind = AfflictCold.GroundKindOf(kind.Freezes);
            return new GroundContact
            {
                Share = pose == "crawl" ? AfflictCold.GroundPoseCrawl : AfflictCold.GroundPoseLying, Tau = kind.Tau,
                At = Js.Max(kind.Least ?? double.NegativeInfinity, Js.Min(kind.Most ?? double.PositiveInfinity, air)),
                Frozen = kind.Frozen && air <= AfflictCold.GroundFreezeAt,
            };
        }

        /// <summary>
        /// afflictions.js:261 tissueInsulation: his own tissue's insulation in the cold (m^2 K/W): the fat under his skin and his muscle,
        /// each a layer over his skin's `area` (m^2).
        /// </summary>
        public static double TissueInsulation(BodyModel body, double area)
        {
            double fat = ((body.FatKg ?? 0) * AfflictCold.ShellFatUnder) / AfflictCold.ShellFatDensity / area;
            double muscle = (body.MuscleKg ?? 0) / AfflictCold.ShellMuscleDensity / area;
            return fat / AfflictCold.ShellFatK + muscle / AfflictCold.ShellMuscleK;
        }

        /// <summary>
        /// afflictions.js:273 stepShell: his body's shell toward its heat balance: short of heat it cools by the shortfall over its heat
        /// store; with heat to spare it warms back, never past where it began. Returns its fall, C.
        /// </summary>
        private static double StepShell(World world, Fighter fighter, Kit kit, double made, double air, double dt)
        {
            Engine.Cold cold = fighter.Cold;
            CfgWorldHeat heat = world.Tables.Config.World.Heat;
            // (His kit's insulation, skin to air, per m^2; his tissue's, kitHeat's `tissue`.)
            double kitR = kit.Area / kit.Conductance;
            double lost = (kit.Area * (heat.Skin - cold.Shell - air)) / (kitR + kit.Tissue);
            double store = AfflictCold.ShellShare * heat.HeatCapacity * fighter.Body.BodyMassKg.Value;
            cold.Shell = Js.Max(0, cold.Shell + ((lost - made) * dt) / store);
            return cold.Shell;
        }

        /// <summary>
        /// afflictions.js:289 stepCold (from physics/heat.js stepHeat, with `kit` his kit's heat, `made` the heat his body makes, `dry`
        /// what the air takes off his skin, W): his hands toward where the blood and the air and his kit put them, and the ground under
        /// him if he is down on it; his shivering; frostbite.
        /// </summary>
        public static void StepCold(World world, Fighter fighter, Kit kit, double made, double dry, double dt)
        {
            double air = world.Climate?.Air ?? world.Tables.Config.World.Heat.Reference.Air;
            // `fighter.cold ??= { hands: null, harm: 0, shell: 0 }`: the hands' null (Engine.Cold.Hands is a number in every state) is `fresh`.
            bool fresh = fighter.Cold == null;
            Engine.Cold cold = fighter.Cold ??= new Engine.Cold { Hands = double.NaN, Harm = 0, Shell = 0 };
            double blood = Js.Max(AfflictCold.PerfuseLeast, AfflictClamp(AfflictCold.PerfuseFrom + (made - dry) / AfflictCold.PerfuseWatts));
            // (The blood his hands get: the colder as his shell has cooled.)
            double warm = AfflictCold.Blood - StepShell(world, fighter, kit, made, air, dt);
            double clothes = AfflictCold.Clothes * (AfflictCold.Dress(fighter.Body.Inputs?.Outfit?.Kind ?? "none") ?? 1);
            double wrapped = Js.Min(1.1, clothes + Js.Max(0, 1 - clothes) * AfflictClamp(kit.Cover));
            double held = air + (warm - air) * AfflictCold.Keep * wrapped;
            if (fresh) cold.Hands = Js.Min(AfflictCold.Blood - 2, AfflictCold.StartBlood * AfflictCold.Blood + (1 - AfflictCold.StartBlood) * held);
            double target = blood * warm + (1 - blood) * held;
            double tau = AfflictCold.Tau * (1 + (AfflictCold.KeepTau - 1) * Js.Min(1, wrapped));
            GroundContact ground = fighter.Wading != null ? null : GroundContactOf(world, fighter, air);
            if (fighter.Wading != null)
            {
                target = blood * warm + (1 - blood) * Js.Max(AfflictCold.WaterFloor, air);
                tau /= AfflictCold.WetTau;
            }
            else if (ground != null)
            {
                // The skin on the ground goes to it bare, the rest to the air through what he wears: the two rates add.
                double toAir = (1 - ground.Share) / tau;
                double toGround = (ground.Share * ground.Tau) / AfflictCold.Tau;
                target = blood * warm + (1 - blood) * ((toAir * held + toGround * ground.At) / (toAir + toGround));
                tau = 1 / (toAir + toGround);
            }
            cold.Hands += (target - cold.Hands) * (1 - JsMath.Exp(-dt / tau));
            double chill = ChillOf(fighter);
            if (chill > 0 && fighter.Stamina > 0) fighter.Stamina = Js.Max(0, fighter.Stamina - (AfflictCold.Shiver * chill * dt) / Js.Max(0.2, fighter.Body.Aerobic.Value));
            if (chill > AfflictCold.HarmFrom)
            {
                double rate = AfflictCold.HarmRate * ((chill - AfflictCold.HarmFrom) / (1 - AfflictCold.HarmFrom)) + AfflictCold.FrostRate * Js.Max(0, AfflictCold.FrostFrom - cold.Hands);
                // (On frozen ground the ceiling is all of him; back on his feet, what he took there is kept.)
                cold.Harm = Js.Max(cold.Harm, Js.Min(ground != null && ground.Frozen ? AfflictCold.GroundHarmMost : AfflictCold.HarmMost, cold.Harm + rate * dt));
                // `fighter.coldHarm = cold.harm`: no field (census gap).
                throw CensusGap("fighter.coldHarm", "afflictions.js:322 stepCold");
            }
        }

        /// <summary>afflictions.js:327 frozenToDeath: whether the cold has killed him (its harm at AFFLICT.cold.fatal).</summary>
        public static bool FrozenToDeath(Fighter fighter) => (ColdHarm(fighter) ?? 0) >= AfflictCold.Fatal;
    }
}
