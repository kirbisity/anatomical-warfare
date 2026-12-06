// src/parrykeen.js (slice C8a): a blade's parrying (PARRY_KEEN), its two world-bound readers that today's engine types carry (census class (b)),
// line for line. The reference blade is PARRY_KEEN.keen.ref, a key of the weapons registry (data, not code). parryBeat reads physics.js
// guardReading and physics/deflect.js deflectWindow, not yet merged: it waits for C8b (scratchpad c8a/CENSUS.md).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static class ParryKeenFns
    {
        // ---- parrykeen.js:38 parryKeen, :50 parryWilling ------------------------------------------------------------------------------------

        /// <summary>His blade's parrying (PARRY_KEEN.keen): 1 for the reference blade with no guard; 0 with nothing in hand.</summary>
        public static double ParryKeen(AiData d, Tables t, Fighter fighter)
        {
            WeaponSpec weapon = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec : null;
            if (weapon == null || weapon.Ranged == true || weapon.LongGun == true) return 0;
            var spec = d.ParryKeen.ParryKeen.Keen;
            double reach = fighter.Body.Reach ?? double.NaN;
            double quick = Js.Min(spec.QuickMost, JsMath.Sqrt(Effort.WeaponInertia(t.Weapons.Weapons[spec.Ref], reach) / Js.Max(1e-6, Effort.WeaponInertia(weapon, reach))));
            double cover = Js.Min(1, (weapon.Length ?? double.NaN) / spec.Cover);
            // (Math.max(0, ...reaches): an absent reach is undefined, NaN.)
            double guard = 0;
            foreach (GuardBar part in Hilt.GuardBars(weapon)) guard = Js.Max(guard, part.Reach ?? double.NaN); // js-for-of
            return quick * cover * (1 + spec.GuardShare * Js.Min(1, guard / spec.GuardFull));
        }

        /// <summary>How many times as often he answers a blow with his blade for its parrying (PARRY_KEEN.willing): 1 for a weapon that parries no better than a zweihander.</summary>
        public static double ParryWilling(AiData d, Tables t, Fighter fighter)
        {
            var spec = d.ParryKeen.ParryKeen.Willing;
            return Js.Min(spec.Most, 1 + spec.Gain * Js.Max(0, ParryKeen(d, t, fighter) - spec.Floor));
        }
    }
}
