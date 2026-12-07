// src/audio/log.js, its eight readers (slice AUD-a): what a blow meets (coveringAt, armourOf, shieldCovering), what struck (limbStriker,
// weaponStriker), the part of a weapon two weapons met at (weaponPart), a man's voice (voiceOf) and where a particle is (particleAt), in the
// source's order, whole. Two are read by the simulation, not only by the ear: weaponPart gives the `parts` of every clash and of a blow on a
// shield (Wounds.Clashes, Wounds.Impacts: saved state; and which part of a blade dulls), shieldCovering the part a blow on a shield meets
// there. The rest are the writers' arguments. The writers (soundEvent, readSounds, soundHit, soundWound, soundVoice, soundDown, soundStep,
// trackSwing, trackPunchSwing; cutSeverity) are slice AUD-b's and join this class then.
// The module's tables and numbers are generated (Tools~/gen-soundlog.mjs, SoundLogTables.g.cs): ARMOUR_COVERING, HELM_COVERING, KIT_ARMOUR
// and MOVING_ARMOUR are world.Tables.SoundLog's; BARE_BELOW is BareBelow. outfits.js HELMETS is world.Tables.Outfits.Helmets. weaponPart's
// `WORLD.wear.shaftFrom` is the tables' config (t.Config.World.Wear.ShaftFrom), and buildOf's NO_BUILD the world's memo's (memo.Weapons).
// The answers are the source's strings.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// voiceOf's `{ size, mass, who, sex, age }` (log.js:166), its keys in that order (KeyOrder): his standing height (m), his body's own mass (kg,
    /// without his kit), his id, and his inputs' sex and age. A null is the source's undefined (or null: a body or inputs without the key;
    /// normalised inputs hold both, body.js normaliseInputs spreads DEFAULT_INPUTS).
    /// </summary>
    public sealed class Voice
    {
        public readonly double? Size;
        public readonly double? Mass;
        public readonly int Who;
        public readonly string Sex;
        public readonly double? Age;

        public Voice(double? size, double? mass, int who, string sex, double? age)
        {
            Size = size;
            Mass = mass;
            Who = who;
            Sex = sex;
            Age = age;
        }

        /// <summary>The object's keys in the source's order (the literal's).</summary>
        public static string[] KeyOrder() => new[] { "size", "mass", "who", "sex", "age" };
    }

    public static partial class SoundLog
    {
        // ---- what meets what (log.js:61-173) ----------------------------------------------------------------------------------------------------

        /// <summary>coveringAt(fighter, part) (log.js:105): what a blow on a fighter's part (a capsule key: head, trunk, lForearm...) meets: flesh, or what covers it there.</summary>
        public static string CoveringAt(Tables t, MemoTables memo, Fighter fighter, string part)
        {
            GearTraits gear = fighter.Body.Gear;
            GuardOver guard = Arms.ProtectionAt(t, gear, part);
            if (Js.Max(guard.Blunt ?? 0, guard.Cut ?? 0) < BareBelow) return "flesh";
            OutfitDesign look = Outfits.OutfitOf(t, memo, fighter.Body.Inputs).Look;
            if (part == "head")
            {
                string kind = look.Head?.Kind;
                return JsObj.At(t.SoundLog.HelmCovering, kind) ?? (JsObj.At(t.Outfits.Helmets, kind) != null && guard.Deflects == true ? "plate" : "padded");
            }
            string kit = JsObj.At(t.SoundLog.ArmourCovering, look.Armor?.Kind);
            if (JsObj.Truthy(kit)) return kit;
            return guard.Deflects == true ? "plate" : "padded";
        }

        /// <summary>armourOf(fighter) (log.js:123): the armour a fighter moves in, as his steps and falls sound: none | mail | plate | lamellar | leather | padded (his trunk's covering).</summary>
        public static string ArmourOf(Tables t, MemoTables memo, Fighter fighter)
        {
            string kind = Outfits.OutfitOf(t, memo, fighter.Body.Inputs).Look.Armor?.Kind;
            return JsObj.At(t.SoundLog.MovingArmour, kind) ?? JsObj.At(t.SoundLog.KitArmour, CoveringAt(t, memo, fighter, "trunk"));
        }

        /// <summary>shieldCovering(shield) (log.js:129): a shield's face as a blow sounds on it: a steel one rings (shieldmetal); boards, wicker, hide and plastic knock (wood); no shield, wood.</summary>
        public static string ShieldCovering(Shield shield) => shield?.Spec.Look == "steel" ? "shieldmetal" : "wood";

        /// <summary>limbStriker(limb) (log.js:134): what struck, for a blow of a limb (a move's `limb`: rHand, lFoot, rKnee, lElbow): fist, foot, knee or elbow, else body.</summary>
        public static string LimbStriker(string limb)
        {
            if (limb.EndsWith("Hand", System.StringComparison.Ordinal)) return "fist";
            if (limb.EndsWith("Foot", System.StringComparison.Ordinal)) return "foot";
            if (limb.EndsWith("Knee", System.StringComparison.Ordinal)) return "knee";
            if (limb.EndsWith("Elbow", System.StringComparison.Ordinal)) return "elbow";
            return "body";
        }

        /// <summary>weaponStriker(mix) (log.js:143): what struck, for a weapon's blow by how it landed (weapons.js harmMix): the weight (blunt), a point first (point), or an edge across (blade).</summary>
        public static string WeaponStriker(HarmMixResult mix)
        {
            if (mix.Cut + mix.Pierce <= mix.Blunt) return "blunt";
            return mix.Pierce > mix.Cut ? "point" : "blade";
        }

        /// <summary>
        /// weaponPart(weapon, along) (log.js:153): the part of a weapon two weapons met at, `along` m from the hand: wood (`haft`: a shaft, a staff,
        /// a wooden club, a gun's stock, a bow), else its head: an edge or a point (blade) or a weight (blunt). A grip and guard short of a blade
        /// are steel, a weight. `spec.strikeFrom` undefined reads NaN, so each comparison with it is false, as with the source's undefined.
        /// </summary>
        public static string WeaponPart(Tables t, MemoTables memo, Weapon weapon, double along)
        {
            WeaponSpec spec = weapon.Spec;
            Build build = Weapons.BuildOf(memo.Weapons, spec, t.Config.World.Wear.ShaftFrom);
            double strikeFrom = spec.StrikeFrom ?? double.NaN;
            // (A club of wood, a bat, a macuahuitl's body: wood from end to end.)
            if (spec.Build?.Wooden == true) return "haft";
            // (A staff is all pole, its striking length behind the hands: all of it wood.)
            if (JsObj.Truthy(build.Shaft) && !JsObj.Truthy(build.Edge) && strikeFrom < 0) return "haft";
            if (along < strikeFrom) return JsObj.Truthy(build.Shaft) || spec.Ranged == true || spec.Bow == true ? "haft" : "blunt";
            WeaponHarm harm = spec.Harm;
            return (harm?.Swing?.Cut ?? 0) > 0 || (harm?.Thrust?.Pierce ?? 0) > 0 || (harm?.Thrust?.Cut ?? 0) > 0 ? "blade" : "blunt";
        }

        /// <summary>voiceOf(fighter) (log.js:166): a man's voice, as the synthesised one is pitched: his standing height (m) and his body's own mass (kg, without his kit).</summary>
        public static Voice VoiceOf(Fighter fighter) =>
            new Voice(fighter.Body.HeightM, fighter.Body.BodyMassKg ?? fighter.Body.MassKg, fighter.Id, fighter.Body.Inputs?.Sex, fighter.Body.Inputs?.Age);

        /// <summary>particleAt(fighter, index) (log.js:171): where a fighter's particle is, [x, y, z] (a copy).</summary>
        public static double[] ParticleAt(Fighter fighter, int index) => new[] { fighter.X[index * 3], fighter.X[index * 3 + 1], fighter.X[index * 3 + 2] };
    }
}
