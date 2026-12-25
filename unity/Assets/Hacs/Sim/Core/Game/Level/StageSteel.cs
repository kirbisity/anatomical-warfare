// A stage's man puts his steel up, and draws it again: the weapon he holds off his hands and at his side, its weight off his arms; and back as he takes a weapon off the ground
// (Arms.UpdatePickup), with the wear and the charge it had. A level calls it for the man played; no battle does.
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    public static class StageSteel
    {
        /// <summary>Whether there is a weapon in his hands.</summary>
        public static bool Out(Fighter fighter) => fighter.Weapon != null && fighter.Weapon.Held;

        /// <summary>He puts up what he holds. False where he holds nothing, is in a stroke or is not on his feet.</summary>
        public static bool PutUp(World world, Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (!Out(fighter) || weapon.Spec.Mounted == true || fighter.Punch != null || fighter.State != FighterStates.Up) return false;
            weapon.Held = false;
            weapon.JsSet("held");
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            int main = weapon.Main == "l" ? P.LHand : P.RHand, off = weapon.Off == "r" ? P.RHand : P.LHand;
            Arms.AddParticleMass(fighter, main, -(weapon.Spec.Mass ?? 0) * shares.Main);
            if (shares.Off > 0) Arms.AddParticleMass(fighter, off, -(weapon.Spec.Mass ?? 0) * shares.Off);
            return true;
        }

        /// <summary>He draws what he put up. False where his hands are full, he has nothing at his side, or he is not on his feet.</summary>
        public static bool Draw(World world, Fighter fighter)
        {
            Weapon had = fighter.Weapon;
            if (had == null || had.Held || fighter.Punch != null || fighter.State != FighterStates.Up) return false;
            Arms.ArmFighter(world.Tables, world.Memo, fighter, Hands.StyleForWeapon(world.Tables, had.Kind), world.Rng, shield: false, makeGiven: true, make: had.Make);
            Arms.FitToHands(world, fighter);
            Weapon now = fighter.Weapon;
            if (now == null || ReferenceEquals(now, had)) return false;
            if (!string.IsNullOrEmpty(had.Colour)) { now.Colour = had.Colour; now.JsSet("colour"); }
            if (had.Wear != null && now.Kind == had.Kind) { now.Wear = had.Wear; now.JsSet("wear"); }
            if (now.Spec.Shot != null && had.Charges.HasValue) { now.Charges = had.Charges; now.JsSet("charges"); }
            return true;
        }
    }
}
