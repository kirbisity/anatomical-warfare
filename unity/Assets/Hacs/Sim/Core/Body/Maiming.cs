// src/maiming.js (slice C4a): a limb lost or ruined: the stump's bleeding from the great vessel cut there, and the shock of it. MAIMING is loaded from
// Sim/Data/maiming.json (generated class MaimingTable); ARM_CUTS and LEG_CUTS are the module's Sets (LeafBodyTables.ArmCuts, LegCuts).
// The fields these functions read and write on the fighter are in Fighter.Maiming.cs.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>`{ level, rate, clot, clamped }`: a great vessel opened (kept on the fighter as `vessels`). Level is a key of MAIMING.vessels.</summary>
    public sealed class Vessel
    {
        public string Level;
        public double Rate;
        public double Clot;
        public bool Clamped;
    }

    public static class Maiming
    {
        /// <summary>The level (a key of MAIMING.vessels) a broken joint (lElbow, rKnee, ...) lies at, or null.</summary>
        public static string BrokenLevel(string joint)
        {
            string name = joint.Length >= 1 ? joint.Substring(1) : "";
            return name == "Elbow" ? "elbow" : name == "Knee" ? "knee" : name == "Hip" ? "hip" : null;
        }

        // `fighter.body.bodyMassKg ?? fighter.body.massKg`, undefined (NaN in arithmetic) when neither is there.
        private static double? MassOf(Fighter fighter) => fighter.Body.BodyMassKg ?? fighter.Body.MassKg;

        /// <summary>His blood, ml.</summary>
        public static double BloodMl(Tables t, Fighter fighter) => t.LeafBody.Maiming.BloodPerKg * Js.Coalesce(MassOf(fighter), double.NaN);

        /// <summary>
        /// The great vessel at `level` opened (a limb cut off there, or `ruin`: torn open by the edge): its bleeding (a share of his blood a second) and its
        /// easing, drawn for this cut (`random`: whether it clamps; not called for a ruin). Kept on him as `vessels`. Returns the vessel opened.
        /// </summary>
        public static Vessel OpenArtery(Tables t, Fighter fighter, string level, Func<double> random, bool ruin = false)
        {
            MaimingTable m = t.LeafBody.Maiming;
            TableObject spec = m.Vessels.Obj(level) ?? throw new InvalidOperationException("MAIMING.vessels." + level + " is undefined (the source throws a TypeError reading it)");
            bool clamped = !ruin && random() < spec.NumOrNaN("clamp");
            double ratio = Js.Coalesce(MassOf(fighter) ?? m.FlowRefKg, double.NaN) / m.FlowRefKg;
            double size = JsMath.Pow(ratio, m.FlowExponent);
            double flow = (ruin ? spec.NumOrNaN("real") * m.Ruin.Flow : spec.NumOrNaN("flow") * (clamped ? m.Clamped.Flow : 1)) * size;
            var vessel = new Vessel { Level = level, Rate = flow / BloodMl(t, fighter), Clot = spec.NumOrNaN("clot") * (clamped ? m.Clamped.Clot : 1), Clamped = clamped };
            if (fighter.Vessels == null) fighter.Vessels = new List<Vessel>();
            fighter.Vessels.Add(vessel);
            return vessel;
        }

        /// <summary>The blood (share) his opened vessels lose over `dt` s, each easing as it closes.</summary>
        public static double StepVessels(Tables t, Fighter fighter, double dt)
        {
            double lost = 0;
            List<Vessel> vessels = fighter.Vessels;
            if (vessels == null) return lost;
            for (int i = 0; i < vessels.Count; i++)
            {
                Vessel vessel = vessels[i];
                lost += vessel.Rate * dt;
                vessel.Rate *= JsMath.Exp(-dt / vessel.Clot);
            }
            return lost;
        }

        /// <summary>How fast he bleeds now, a share of his blood a second: his wounds and his opened vessels.</summary>
        public static double BleedingNow(Fighter fighter)
        {
            double sum = 0;
            List<Vessel> vessels = fighter.Vessels;
            if (vessels != null) for (int i = 0; i < vessels.Count; i++) sum = sum + vessels[i].Rate;
            return Js.Coalesce(fighter.Bleed, 0) + sum;
        }

        /// <summary>Whether he is bleeding fast: a great vessel open (MAIMING.fastBleed), the health bar draining.</summary>
        public static bool BleedingFast(Tables t, Fighter fighter) => fighter.State != FighterStates.Out && BleedingNow(fighter) >= t.LeafBody.Maiming.FastBleed;

        /// <summary>The shock of a limb lost at `level` (or broken there, `broken`), 0..: before his kit and his nerve take their share.</summary>
        public static double ShockOf(Tables t, Fighter fighter, string level, bool broken = false)
        {
            MaimingTable m = t.LeafBody.Maiming;
            double skill = Js.Coalesce(fighter.Body.Skill, 0.5);
            return m.Shock.NumOrNaN(level) * (broken ? m.Broken : 1) * (1 - m.Trained * skill);
        }

        /// <summary>The shock felt: set on him at `time` (added to what is left of any before).</summary>
        public static void FeelShock(Tables t, Fighter fighter, double amount, double time)
        {
            fighter.MaimShock = MaimFear(t, fighter, time) + amount;
            fighter.MaimShockAt = time;
        }

        /// <summary>What is left of the shock at `time`.</summary>
        public static double MaimFear(Tables t, Fighter fighter, double time)
        {
            double? shock = fighter.MaimShock;
            if (!shock.HasValue || shock.Value == 0 || double.IsNaN(shock.Value)) return 0;
            return shock.Value * JsMath.Pow(0.5, (time - Js.Coalesce(fighter.MaimShockAt, double.NaN)) / t.LeafBody.Maiming.ShockHalfLife);
        }

        /// <summary>How long the man played is stunned by a shock of `amount`: his kit's courage and his adrenaline take it off.</summary>
        public static double PlayerStun(Tables t, Fighter fighter, double amount)
        {
            double courage = Js.Coalesce(fighter.Body.Gear.Courage, 0);
            return t.LeafBody.Maiming.Player.Stun * Js.Min(1, amount) * (1 - courage) * (1 - Js.Min(1, Js.Coalesce(fighter.Adrenaline, 0)));
        }
    }
}
