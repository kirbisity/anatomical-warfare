// src/ai.js's world-bound readers that today's engine types carry (slice C8a, census class (b)): each reads only census fields of World and
// Fighter and functions already merged (Wounding.BodyHarm, Wounding.ReachOf, Brush.CaughtOf), line for line, in the source's order. Every other
// world-bound function of ai.js waits for C8b (scratchpad c8a/CENSUS.md lists each with what it waits for).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:1799 readingOf, :1805 reactionTime --------------------------------------------------------------------------------------

        /// <summary>How well he reads a blow coming, from his skill and his exercise (AI.reading).</summary>
        public static double ReadingOf(AiData d, Fighter fighter)
        {
            var spec = d.Ai.Ai.Reading;
            return spec.Base + spec.Skill * (fighter.Body.Skill ?? 0.5) + (1 - spec.Skill) * (fighter.Body.Inputs.Exercise ?? 0.5);
        }

        /// <summary>Seconds from a blow starting to his moving to it, before chance and daze: his reading's (readingOf), slower as he tires.</summary>
        public static double ReactionTime(AiData d, Tables t, Fighter fighter) =>
            d.Ai.Ai.ReactionSeconds - d.Ai.Ai.ReactionTrained * ReadingOf(d, fighter) + d.Ai.Ai.Reading.Tired * (1 - Js.Max(0, Js.Min(1, fighter.Stamina))) + t.Config.World.Worn.Reaction * (fighter.Worn ?? 0);

        // ---- ai.js:2511 troopQuality -----------------------------------------------------------------------------------------------------

        /// <summary>How trained and drilled he is, 0..1 (AI.hesitation.quality): his skill from levy to elite, his side's discipline.</summary>
        public static double TroopQuality(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.Hesitation.Quality;
            double trained = Js.Max(0, Js.Min(1, ((fighter.Body.Skill ?? 0.5) - spec.Levy) / (spec.Elite - spec.Levy)));
            return 1 - (1 - trained) * (1 - DisciplineOf(world, fighter));
        }

        // ---- ai.js:2782 heldByMine -------------------------------------------------------------------------------------------------------

        /// <summary>Whether `man` is held on a brush of a man of his side (physics/brush.js `caught`).</summary>
        public static bool HeldByMine(World world, Fighter fighter, Fighter man)
        {
            BrushHold caught = Brush.CaughtOf(man);
            return caught != null && world.Fighters[(int)caught.By].Corner == fighter.Corner;
        }

        // ---- ai.js:2983 adrenalineGain ---------------------------------------------------------------------------------------------------------

        /// <summary>How much adrenaline he makes: less with age past 25, more with his size; a woman's 0.8 of it.</summary>
        public static double AdrenalineGain(Fighter fighter)
        {
            var inputs = fighter.Body.Inputs;
            double age = Js.Max(0.45, Js.Min(1.2, 1.15 - 0.013 * ((inputs.Age ?? double.NaN) - 25)));
            double size = JsMath.Pow((fighter.Body.BodyMassKg ?? fighter.Body.MassKg ?? double.NaN) / 75, 0.25);
            return age * size * (inputs.Sex == "female" ? 0.8 : 1);
        }

        // ---- ai.js:3007 hurtShare, :3012 hurtDueShare -------------------------------------------------------------------------------------

        /// <summary>How hurt he is, 0..1: his body's harm, or his knockdowns (AI.panic.perKnockdown each), whichever is more.</summary>
        public static double HurtShare(AiData d, Tables t, Fighter fighter) =>
            Js.Min(1, Js.Max(Wounding.BodyHarm(t, fighter), d.Ai.Ai.Panic.PerKnockdown * fighter.Knockdowns));

        /// <summary>Where his hurt is going (hurtShare with the injury still to be felt: physics.js injure): the health bar's ghost.</summary>
        public static double HurtDueShare(AiData d, Tables t, Fighter fighter) =>
            Js.Min(1, Js.Max(Wounding.BodyHarm(t, fighter, true), d.Ai.Ai.Panic.PerKnockdown * fighter.Knockdowns));

        // ---- ai.js:3231 quarterOf ------------------------------------------------------------------------------------------------------------

        /// <summary>The share of men a side spares (world.quarter, else AI.quarter.spare).</summary>
        public static double QuarterOf(AiData d, World world, string corner)
        {
            if (world.Quarter != null && world.Quarter.TryGetValue(corner, out double? share) && share.HasValue) return share.Value;
            return d.Ai.Ai.Quarter.Spare;
        }

        // ---- ai.js:3712 disciplineOf -------------------------------------------------------------------------------------------------------

        /// <summary>His side's discipline (world.discipline), 0 where none is given.</summary>
        public static double DisciplineOf(World world, Fighter fighter) =>
            world.Discipline != null && world.Discipline.TryGetValue(fighter.Corner, out double discipline) ? discipline : 0;

        // ---- ai.js:3881 lethality, :3884 weaponDread, :3896 ringBout ------------------------------------------------------------------

        /// <summary>His weapon's threat (WEAPONS `threat`, 1 by default), 1 with nothing in hand.</summary>
        public static double Lethality(Fighter fighter) => fighter?.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec.Threat ?? 1 : 1;

        /// <summary>How much deadlier his weapon is than mine, 0..1 (one `lethalSpan` deadlier: 1), as near as he is.</summary>
        public static double WeaponDread(AiData d, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Panic;
            double deadlier = Js.Max(0, Js.Min(1, (Lethality(opponent) - Js.Max(1, spec.OwnWeapon * Lethality(fighter))) / spec.LethalSpan));
            if (deadlier == 0 || double.IsNaN(deadlier)) return 0;
            double apart = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            double near = Js.Max(0, Js.Min(1, 1 - (apart - Wounding.ReachOf(opponent) - spec.DreadNear) / spec.DreadFade));
            bool shoots = opponent.Weapon != null && opponent.Weapon.Held && (opponent.Weapon.Spec.Ranged == true || opponent.Weapon.Spec.Shot != null);
            double felt = Js.Min(1, (fighter.AiFelt?.Count ?? 0) / spec.Proven);
            return deadlier * Js.Max(near, shoots ? spec.DreadAtRange : 0) * (spec.Unproven + (1 - spec.Unproven) * felt);
        }

        /// <summary>A ring bout: the ropes, and nobody armed.</summary>
        public static bool RingBout(World world, Fighter fighter, Fighter opponent) =>
            world.Arena.Ring == true && !(fighter.Weapon != null && fighter.Weapon.Held) && !(opponent?.Weapon != null && opponent.Weapon.Held);
    }
}
