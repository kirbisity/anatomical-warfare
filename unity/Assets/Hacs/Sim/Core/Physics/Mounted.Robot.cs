// src/physics/mounted.js:500-778 (slice C7.5b): a robot dog's jump and the turret on its back. Their state (a robot's spec keys, `horse.air`,
// `horse.lift`, `horse.jumpReadyAt`, `horse.kick`, `weapon.turret`) E4a typed, and is read; no corpus world holds it, and what would write it
// (the jump, the turret's laying and recoil) is not ported yet: it throws (Census). What the source does without it is ported (a horse has no
// legs for a jump; a weapon with no turret state is laid). The frame functions (turretLine) are whole. See Mounted.cs for the file's plan.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// mounted.js:510 mountJumpOf's result `{ v, stroke, push, height, reach }` (m/s, m, body weights, m, m). Kept in `horse.air.model` by a
    /// jump (E4a types that place as its own class, Model).
    /// </summary>
    public sealed class MountJumpModel
    {
        public double V;
        public double Stroke;
        public double Push;
        public double Height;
        public double Reach;
    }

    public static partial class Mounted
    {
        // ---- a robot's jump (:500-626) ------------------------------------------------------------------------------------------------------

        /// <summary>:510 mountJumpOf: what a robot's legs give a jump now; null: it has no legs for one (`horse.spec?.legs`: a horse has none).</summary>
        public static MountJumpModel MountJumpOf(World world, Horse horse)
        {
            if (!SpecHasLegs(horse)) return null;
            throw Census("mounted.js:511 mountJumpOf: horse.spec.legs (a robot's knees)");
        }

        /// <summary>:530 mountJumpLead: how far ahead (m) a robot running at its pace must start a jump to be off the ground and rising over something there.</summary>
        public static double MountJumpLead(World world, Horse horse)
        {
            MountJumpModel model = MountJumpOf(world, horse);
            if (model == null || model.V <= 0) return 0;
            DogJump jump = world.Tables.RobotDogs.DogJump;
            return Math.Abs(horse.Speed) * (jump.Crouch + (2 * model.Stroke) / model.V + 0.06) + 0.1;
        }

        /// <summary>:537 mountJumpBlocked: why a robot cannot jump now (a word), or null.</summary>
        public static string MountJumpBlocked(World world, Horse horse)
        {
            if (horse == null || !SpecHasLegs(horse)) return "no legs for it";
            if (horse.State != "up") return "down";
            if (AirPhase(horse) != null) return "air";
            if (world.Time < (JumpReadyAt(horse) ?? double.NegativeInfinity)) return "recovering";
            if (horse.Lame == true) return "hurt";
            return null;
        }

        /// <summary>`horse.jumpReadyAt` (a robot's, after a landing).</summary>
        private static double? JumpReadyAt(Horse horse) => horse.JumpReadyAt;

        /// <summary>:550 mountJump: a robot dog jumps (`kind` 'up', 'leap' or 'aside', along `heading`, null: its own way). False if it cannot.</summary>
        public static bool MountJump(World world, Horse horse, string kind = "up", double? heading = null)
        {
            _ = heading ?? horse.Yaw;
            if (MountJumpBlocked(world, horse) != null) return false;
            MountJumpModel model = MountJumpOf(world, horse);
            if (model == null || model.V <= 0) return false;
            throw Census("mounted.js:555 mountJump: horse.air");
        }

        /// <summary>:560 stepMountJump: each substep of a jump (only with `horse.air`).</summary>
        private static void StepMountJump(World world, Horse horse, double h) => throw Census("mounted.js:560 stepMountJump: horse.air, horse.lift");

        // ---- a turret on a robot's back (:628-778) ------------------------------------------------------------------------------------------

        /// <summary>:641 turretPivot: the turret's trunnion (world), over the robot's seat.</summary>
        private static double[] TurretPivot(World world, Fighter fighter, Weapon weapon)
        {
            Horse horse = fighter.Mount;
            double[] seat = (horse.Shape ?? world.Tables.HorseShape).Seat;
            return HorsePoint(horse, new[] { seat[0] * horse.Withers, seat[1] * horse.Withers + weapon.Spec.Turret.Height, 0 });
        }

        /// <summary>:648 robotDirection: a direction in the robot's frame (x ahead, y up, z its left), in the world: turned, pitched and rocked with it.</summary>
        private static double[] RobotDirection(Horse horse, double[] local)
        {
            double[] origin = HorsePoint(horse, new[] { 0, 0.76 * horse.Withers, 0 });
            return V3.Sub(HorsePoint(horse, new[] { local[0], 0.76 * horse.Withers + local[1], local[2] }), origin);
        }

        /// <summary>:654 turretLine: the barrel's line at a pan and tilt (rad, the robot's frame) in the world.</summary>
        public static double[] TurretLine(Horse horse, double pan, double tilt) =>
            V3.Normalize(RobotDirection(horse, new[] { JsMath.Cos(tilt) * JsMath.Cos(pan), JsMath.Sin(tilt), -JsMath.Cos(tilt) * JsMath.Sin(pan) }));

        /// <summary>:662 stepTurret: each substep, lay the turret toward `mark` (`weapon.turret ??= {...}`: state the census' Weapon does not hold).</summary>
        public static void StepTurret(World world, Fighter fighter, Weapon weapon, double[] mark, double h) => throw Census("mounted.js:665 stepTurret: weapon.turret");

        /// <summary>
        /// :741 turretLaid: whether the turret lies on `mark` within `within` rad (null: the turret's `lay`, read as the source's default is: a weapon
        /// with no turret spec throws there). A weapon with no turret state (`weapon.turret`, none in the census' Weapon) is laid.
        /// </summary>
        public static bool TurretLaid(Weapon weapon, double[] mark, double? within = null)
        {
            _ = within ?? weapon.Spec.Turret.Lay;
            if (!HasTurretState(weapon) || mark == null) return true;
            throw Census("mounted.js:742 turretLaid: weapon.turret");
        }

        /// <summary>:754 turretRecoil: a round fired from the turret: its recoil into the gun and the robot. Nothing without a horse or turret state.</summary>
        public static void TurretRecoil(World world, Fighter fighter, Weapon weapon, double impulse)
        {
            Horse horse = fighter.Mount;
            if (horse == null || !HasTurretState(weapon)) return;
            throw Census("mounted.js:759 turretRecoil: weapon.turret, horse.kick");
        }

        /// <summary>`weapon.turret` (stepTurret's state), truthy.</summary>
        private static bool HasTurretState(Weapon weapon) => weapon.Turret != null;
    }
}
