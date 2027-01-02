// src/physics/heat.js (slice C7.3a), whole: body heat and the cost of carrying armour (WORLD.heat). No module state in the source; the
// fighter's heat is `fighter.heat` (the engine's Heat, its kit the engine's Kit). afflictions.js (C7.5a) is reached through placeholders
// (RootsFeetPlaceholders) until the lead joins the slices. A number the source may read as undefined reads as NaN here (`N`).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class HeatFns
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>
        /// J a kg of body a man has beyond his breath for a run: about 200 m past what his breath can keep up (runners' D', 150 to 250 m; from coaches' tables, no soldier's figure
        /// found: an estimate) at the run's 4 J a kg a metre. (The bar's own joules, staminaJoules, are the game's quick bar's, some four times smaller: a run drawn from them would empty
        /// a man in 20 s who lasts two minutes.)
        /// </summary>
        private const double BeyondBreath = 800;

        /// <summary>freshHeat(): a fighter's heat state, fresh: at the resting core, nothing drawn yet.</summary>
        public static Heat FreshHeat(Config config) => new Heat { Core = config.World.Heat.Core, Last = 1, Debt = 0, Kit = null, ToSweat = 0, Spare = 1, Stores = 1, Dry = 0, Wind = 1 };

        /// <summary>Saturation vapour pressure of water (kPa) at `celsius` (Magnus formula).</summary>
        private static double Saturation(double celsius) => 0.6108 * JsMath.Exp((17.27 * celsius) / (celsius + 237.3));

        /// <summary>
        /// climateOf(place): the air of a place (WORLD.heat.climates), the table's own object (a census Climate: gen-config KINDS, engine-review
        /// RULING-6), temperate where the place is not named.
        /// </summary>
        public static Climate ClimateOf(Config config, string place)
        {
            CfgWorldHeatClimates climates = config.World.Heat.Climates;
            return (Climate)climates.Held(place) ?? climates.Temperate;
        }

        /// <summary>evaporationShare(climate): how readily sweat evaporates in this air, as a share of temperate air's.</summary>
        public static double EvaporationShare(Config config, Climate climate) => EvaporationShare(config, climate.Air, climate.Humidity);

        /// <summary>evaporationShare for an air given by its two numbers (the world's `climate`, or a table's).</summary>
        public static double EvaporationShare(Config config, double air, double humidity)
        {
            CfgWorldHeat spec = config.World.Heat;
            double skin = Saturation(spec.Skin);
            return Gap(skin, air, humidity) / Gap(skin, spec.Reference.Air, spec.Reference.Humidity);
        }

        private static double Gap(double skin, double air, double humidity) => Js.Max(0, skin - humidity * Saturation(air));

        /// <summary>coverAt(protection, region): a region's cover by his kit, 0..1: its armour's blunt or cut there.</summary>
        private static double CoverAt(OutfitProtection protection, string region)
        {
            if (protection.Regions != null && protection.Regions.TryGetValue(region, out OutfitGuard own))
                return Js.Max(0, Js.Min(1, Js.Max(own.Blunt ?? 0, own.Cut ?? 0)));
            return Js.Max(0, Js.Min(1, Js.Max(protection.Has("blunt") ? protection.Blunt : 0, protection.Has("cut") ? protection.Cut : 0)));
        }

        /// <summary>
        /// kitHeat(fighter): what his kit does to his heat and his breath, worked out once per kit (and again when his helmet is knocked off):
        /// `cover`, `conductance` (W/K), `breath`, `armourKg` and `carriedKg`, `tissue` (afflictions.js tissueInsulation).
        /// </summary>
        public static Kit KitHeat(Config config, Fighter fighter)
        {
            BodyModel body = fighter.Body;
            GearTraits gear = body.Gear;
            CfgWorldHeat spec = config.World.Heat;
            bool bare = fighter.HelmetOff != null;
            string key = bare ? "bare" : "worn";
            if (fighter.Heat.Kit != null && fighter.Heat.Kit.Key == key) return fighter.Heat.Kit;
            OutfitProtection protection = gear.Protection;
            CfgWorldHeatSkinShare share = spec.SkinShare;
            // (`gear.protection ?? {}`: no protection reads every cover as 0.)
            double cover = protection == null ? 0 : (bare ? 0 : share.Head * CoverAt(protection, "head")) + share.Trunk * CoverAt(protection, "torso") + share.Limb * CoverAt(protection, "limb");
            // A layer worn under the kit (outfits.js UNDER_ARMOUR: double armour) is another garment: its cover adds to the coat's.
            UnderArmourSpec under = gear.Under;
            double layer = under != null ? (share.Trunk * under.Skin.Trunk + share.Limb * under.Skin.Limb) * Js.Max(N(under.Guard.Blunt), N(under.Guard.Cut)) : 0;
            double clo = spec.Clothes + spec.Armour * (cover + layer);
            double heightCm = (body.HeightM ?? 1.75) * 100;
            double area = 0.007184 * JsMath.Pow(N(body.BodyMassKg), 0.425) * JsMath.Pow(heightCm, 0.725);
            bool closed = !bare && (gear.HelmFace == "closed" || gear.HelmFace == "sealed");
            double breath = (gear.Breastplate > 0 ? spec.Breath.Breastplate : 1) * (closed ? spec.Breath.ClosedHelm : 1);
            // A load on the back is carried at the plain rate; a pack already lowers his aerobic (body.js `packed`) and is left out;
            // a powered frame carries its own weight; the rest of the kit's mass is armour on his limbs and trunk.
            double packKg = body.Inputs?.Outfit?.PackKg ?? 0;
            double carriedKg = gear.Assist != null ? 0 : Js.Max(0, gear.CarriedShare * N(body.BodyMassKg));
            double armourKg = gear.Assist != null ? 0 : Js.Max(0, (body.GearKg ?? 0) - packKg - carriedKg);
            double conductance = area / (spec.AirInsulation + clo * spec.Clo);
            double tissue = Afflictions.TissueInsulation(body, area);
            fighter.Heat.Kit = new Kit { Key = key, Cover = cover, Area = area, Conductance = conductance, Breath = breath, ArmourKg = armourKg, CarriedKg = carriedKg, Tissue = tissue };
            return fighter.Heat.Kit;
        }

        /// <summary>Metabolic power (W) of moving at `speed` m/s, per kg moved: walking or running (WORLD.heat walk, run).</summary>
        private static double MovingWattsPerKg(CfgWorldHeat spec, double speed)
        {
            if (speed < spec.Still) return 0;
            return (speed >= spec.RunFrom ? spec.Run : spec.Walk) * speed;
        }

        /// <summary>His horizontal speed over the ground (m/s); nothing in the saddle (the horse carries him).</summary>
        private static double GroundSpeed(Fighter fighter)
        {
            if (fighter.Mount != null || fighter.State != FighterStates.Up) return 0;
            double[] v = fighter.RootVelocity ?? new double[] { 0, 0 };
            return JsMath.Hypot(v[0], v[1]);
        }

        /// <summary>
        /// His kit as kilos of his own body that would cost as much to move at this pace: each place's weight at its own rate (tables/armourbuild.json `carry`: a kilo on the foot
        /// costs over five times one on the trunk, a kilo on the trunk what a kilo of himself does), and the drag of stiff layers over his legs. (The web's one rate for all armour,
        /// armourPerKg, is read no more.) A load alone, as a machine's, at the plain rate.
        /// </summary>
        private static double LoadKg(CfgWorldHeat spec, Fighter fighter, Kit kit, double speed)
        {
            BodyLoad load = fighter.Body.Load;
            if (load == null) return (kit.ArmourKg + kit.CarriedKg) * spec.CarriedPerKg;
            // (A pack already lowers his aerobic, body.js `packed`: its own kilos are left out.)
            return Js.Max(0, (speed >= spec.RunFrom ? load.RunKg : load.WalkKg) - (fighter.Body.Inputs?.Outfit?.PackKg ?? 0));
        }

        /// <summary>What a metre of his own run (gait.js runSpeed, not his sprint) takes of his bar, his kit on him: 0 for one his breath keeps up with.</summary>
        public static double RunCost(World world, Fighter fighter)
        {
            Config config = world.Tables.Config;
            CfgWorldHeat spec = config.World.Heat;
            double speed = GaitFns.RunSpeed(world, fighter, false), bodyKg = N(fighter.Body.BodyMassKg);
            if (!(speed > spec.Still)) return 0;
            double moving = MovingWattsPerKg(spec, speed) * (bodyKg + LoadKg(spec, fighter, KitHeat(config, fighter), speed));
            double breath = spec.StaminaJoules * config.World.StaminaRecovery * Js.Max(1e-6, N(fighter.Body.Aerobic));
            return Js.Max(0, moving - breath) / (BeyondBreath * bodyKg * speed);
        }

        /// <summary>loadWatts(fighter): the extra metabolic power (W) his armour and load cost him to move at his speed now.</summary>
        public static double LoadWatts(Config config, Fighter fighter)
        {
            Kit kit = KitHeat(config, fighter);
            CfgWorldHeat spec = config.World.Heat;
            double speed = GroundSpeed(fighter);
            return MovingWattsPerKg(spec, speed) * LoadKg(spec, fighter, kit, speed);
        }

        /// <summary>The metabolic power (W) of moving his own body at his speed now, above his rest.</summary>
        internal static double MovingWatts(Config config, Fighter fighter) => MovingWattsPerKg(config.World.Heat, GroundSpeed(fighter)) * N(fighter.Body.BodyMassKg);

        /// <summary>
        /// stepHeat(world, fighter, dt): before his recovery this step, the stamina his load costs him to move (drawn, never past empty) and the
        /// heat of everything he has drawn since the last step. A machine neither tires nor warms.
        /// </summary>
        public static void StepHeat(World world, Fighter fighter, double dt, double extraWatts = 0, double drank = 0)
        {
            Config config = world.Tables.Config;
            Heat heat = fighter.Heat;
            if (fighter.Body.Gear.Machine || fighter.State == FighterStates.Out)
            {
                heat.Last = fighter.Stamina;
                heat.Debt = fighter.WindDebt;
                return;
            }
            CfgWorldHeat spec = config.World.Heat;
            Kit kit = KitHeat(config, fighter);
            double aerobic = Js.Max(1e-6, N(fighter.Body.Aerobic));
            double bodyKg = N(fighter.Body.BodyMassKg);
            double speed = GroundSpeed(fighter);
            // What he drew since the last step, less the wind knocked out of him (owed back, not spent). While he sprints (the player's
            // run mode) what he draws is the run's, and its heat is reckoned below from his speed.
            double knocked = Js.Max(0, fighter.WindDebt - heat.Debt);
            bool runMode = fighter.RunMode == true;
            double drawn = runMode ? 0 : Js.Max(0, heat.Last - fighter.Stamina - knocked);
            // Moving his body and his load, in watts (the load's heat whatever its stamina).
            double moving = MovingWattsPerKg(spec, speed) * bodyKg + LoadWatts(config, fighter);
            // What his breath can pay for, above his rest, is what fills his bar when he stands (staminaRecovery of its joules). Moving comes out of the same breath: what is left over fills
            // the bar the slower, and past all of it, at a run, the rest is drawn from what he has beyond his breath, which is the critical-power law. (The web charged an AI's run nothing,
            // and his armour a rate of its own, loadDraw.) The player's sprint has its own cost and its own recovery, set against a man in plate; mud's (slogCost) counts his labour in it.
            double breath = spec.StaminaJoules * config.World.StaminaRecovery * aerobic;
            bool charged = runMode || (fighter.Mired != null && fighter.Mired.Sunk > 0);
            heat.Spare = charged ? 1 : Js.Max(0, 1 - moving / breath);
            if (!charged && moving > breath) fighter.Stamina = Js.Max(Js.Min(0, fighter.Stamina), fighter.Stamina - (moving - breath) * dt / (BeyondBreath * bodyKg));
            double metabolic = (drawn * aerobic * spec.StaminaJoules) / dt + moving + extraWatts;
            double made = spec.RestWatts * bodyKg + metabolic * (1 - spec.Efficiency);
            // (`world.climate ?? climateOf(null)`: temperate air where the world names none.)
            double air, humidity;
            if (world.Climate != null)
            {
                air = world.Climate.Air;
                humidity = world.Climate.Humidity;
            }
            else
            {
                air = spec.Climates.Temperate.Air;
                humidity = spec.Climates.Temperate.Humidity;
            }
            double dry = kit.Conductance * (spec.Skin - air);
            // (A record, read by no physics: the heat his dry skin could not lose, J since the fight began.)
            heat.ToSweat = heat.ToSweat + Js.Max(0, made - dry) * dt;
            double sweat = SweatWatts(config, heat.Core);
            double evaporated = sweat * (1 - spec.EvapBlocked * kit.Cover) * EvaporationShare(config, air, humidity);
            heat.Core = Js.Max(spec.Core, heat.Core + ((made - dry - evaporated) * dt) / (spec.HeatCapacity * bodyKg));
            // What the work and the sweat take of his slow reserves (Reserves.cs).
            Reserves.Step(config, fighter, spec.RestWatts * bodyKg + metabolic, sweat, air, dt, drank);
            // His hands and feet in the cold (physics/afflictions.js): the blood his spare heat sends them, the air, his kit's cover.
            RootsFeetPlaceholders.StepCold(world, fighter, kit, made, dry, dt);
        }

        /// <summary>sweatWatts(core): the sweat his core's heat calls for now, as W of evaporation.</summary>
        public static double SweatWatts(Config config, double core)
        {
            CfgWorldHeat spec = config.World.Heat;
            return Js.Min(spec.SweatMost, Js.Max(0, spec.SweatPerDegree * (core - spec.SweatFrom)));
        }

        /// <summary>heatMark(fighter): the bar as it leaves this step, for the next step's reading of what was drawn.</summary>
        public static void HeatMark(Fighter fighter)
        {
            fighter.Heat.Last = fighter.Stamina;
            fighter.Heat.Debt = fighter.WindDebt;
        }

        /// <summary>heatStrain(fighter): how far into heat strain he is, 0 (at or under strainFrom) to 1 (at the limit or past it).</summary>
        public static double HeatStrain(Config config, Fighter fighter)
        {
            CfgWorldHeat spec = config.World.Heat;
            double core = fighter.Heat != null ? fighter.Heat.Core : spec.Core;
            return Js.Max(0, Js.Min(1, (core - spec.StrainFrom) / (spec.Limit - spec.StrainFrom)));
        }

        /// <summary>heatRecovery(fighter): his recovery's share for his heat and his breathing in his kit, his nausea, and his side's coming in worn.</summary>
        public static double HeatRecovery(Config config, Fighter fighter)
        {
            CfgWorldHeat spec = config.World.Heat;
            double breath = fighter.Heat?.Kit != null ? fighter.Heat.Kit.Breath : 1;
            return breath * (fighter.Heat != null ? fighter.Heat.Spare * fighter.Heat.Wind : 1) * (1 - (1 - spec.RecoveryAtLimit) * HeatStrain(config, fighter)) * RootsFeetPlaceholders.NauseaRecovery(fighter) * (1 - config.World.Worn.Recovery * (fighter.Worn ?? 0));
        }

        /// <summary>heatStrength(fighter): his muscles' drive for his heat (1 to `weakFrom`, falling to `strengthAtLimit` at the limit), and for the cold in his hands.</summary>
        public static double HeatStrength(Config config, Fighter fighter) => StrengthIn(config, fighter, Afflictions.ColdStrength(fighter));

        /// <summary>
        /// The drive of his legs: the heat's share as HeatStrength's, and for the cold that of the legs themselves. Their muscles are large, lie deep and cool with his body's shell; the cold in
        /// his fingers is not in his thighs (a woman who had lain two minutes in the snow, her hands cold in it, could not get up off it again though nothing but her hands was cold).
        /// </summary>
        public static double LegStrength(Config config, Fighter fighter) => StrengthIn(config, fighter, Afflictions.ColdLegs(fighter));

        private static double StrengthIn(Config config, Fighter fighter, double cold)
        {
            CfgWorldHeat spec = config.World.Heat;
            double core = fighter.Heat != null ? fighter.Heat.Core : spec.Core;
            if (core <= spec.WeakFrom) return cold;
            return cold * (1 - (1 - spec.StrengthAtLimit) * Js.Min(1, (core - spec.WeakFrom) / (spec.Limit - spec.WeakFrom)));
        }
    }
}
