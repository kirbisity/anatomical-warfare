// Slice C7.5c: an arrow's projectile (ranged.js:557 arrowProjectile's `{ kg, velocity, curve, calibre }`, fields in World.Fields.g.cs)
// as physics/ballistics.js flies it. The source hands this very object to flightStep and dragRate, whose WeakMaps key their drag shape
// by it (PARITY D11: a Projectile's own fields here); so each ArrowProjectile has one ballistics Projectile, made on first need. `curve`
// is a number: a constant drag coefficient (ballistics.js dragShape's `typeof curve === 'number'`), CurveCd.
namespace Hacs.Sim.Engine
{
    public sealed partial class ArrowProjectile
    {
        private Physics.Projectile _flight;

        /// <summary>The ballistics projectile this arrow (or bolt) flies as: its fields, and the drag shape and range table its own.</summary>
        internal Physics.Projectile Flight => _flight ?? (_flight = new Physics.Projectile { Kg = Kg, Velocity = Velocity, CurveCd = Curve, Calibre = Calibre });
    }
}
