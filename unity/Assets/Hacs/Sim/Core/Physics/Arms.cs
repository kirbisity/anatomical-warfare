// Slice C7.1: a style taken up (src/physics.js armFighter :310-366 and its helpers: addParticleMass :300, gripSpec :369, ownStyle :375,
// shieldMakeFor :385, weaponMakeFor :392, madeSpec :406, armOffHand :420, offGuardTargets :438; armGone :4001).
//
// Content names the source holds here (ENGINE-ARCHITECTURE rule 4, ported as they are, for the seam slice): :321-322 `STYLES.boxing` /
// 'boxing', the style a man falls back to (a role, Roles.FallbackStyle, at S1). madeSpecs (:404) is the identity memo MemoTables.MadeSpecs.
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Arms
    {
        /// <summary>STYLES[key], or null (JS undefined) for a key the table lacks or none.</summary>
        public static StyleSpec StyleOf(Tables t, string key) => key != null && t.Moves.Styles.TryGetValue(key, out StyleSpec style) ? style : null;

        /// <summary>addParticleMass(fighter, index, kg) (physics.js:300).</summary>
        public static void AddParticleMass(Fighter fighter, int index, double kg)
        {
            fighter.Body.Masses[index] += kg;
            fighter.InvMass[index] = 1 / fighter.Body.Masses[index];
        }

        /// <summary>armGone(fighter, side) (physics.js:4001): the elbow broken, or the arm cut off at a joint of ARM_CUTS.</summary>
        public static bool ArmGone(Tables t, Fighter fighter, string side)
        {
            if (fighter.Broken != null && fighter.Broken.Contains(side == "l" ? "lElbow" : side == "r" ? "rElbow" : side + "Elbow")) return true;
            if (fighter.Severed == null) return false;
            for (int i = 0; i < fighter.Severed.Count; i++)
            {
                Severed cut = fighter.Severed[i];
                if (cut.Side == side && t.LeafBody.ArmCuts.Contains(cut.Joint)) return true;
            }
            return false;
        }

        /// <summary>
        /// armFighter(fighter, styleKey, { random, shield = true, make }) (physics.js:310): take up a style, its weapon into the hands (its mass
        /// with it) and its shield onto the off forearm. <paramref name="makeGiven"/>: the source's `make !== undefined` (the weapon taken up as
        /// it was made, <paramref name="make"/> its make or null); otherwise his people's own style and make.
        /// </summary>
        public static void ArmFighter(Tables t, MemoTables memo, Fighter fighter, string styleKey, Rng random, bool shield = true, bool makeGiven = false, string make = null)
        {
            // His people's own spear for the spear (a style's `own`), unless he took this one up as it was made (`make`).
            if (!makeGiven) styleKey = OwnStyle(t, memo, styleKey, fighter.Body.Inputs);
            StyleSpec mixed = StyleOf(t, styleKey);
            // Mixed: one of its styles now, switching as he goes.
            if (mixed?.Mix != null)
            {
                fighter.Mixed = styleKey;
                fighter.JsSet("mixed");
                fighter.Style = mixed.Mix[(int)System.Math.Floor(random.Next() * mixed.Mix.Length)];
                fighter.JsSet("style");
                return;
            }
            StyleSpec style = StyleOf(t, styleKey) ?? StyleOf(t, "boxing");
            fighter.Style = StyleOf(t, styleKey) != null ? styleKey : "boxing";
            fighter.JsSet("style");
            if (!string.IsNullOrEmpty(style.Weapon))
            {
                fighter.Mixed = null;
                fighter.JsSet("mixed");
            }
            // (Not onto an arm he has lost.)
            if (shield && !string.IsNullOrEmpty(style.Shield) && fighter.Shield == null && !ArmGone(t, fighter, "l"))
            {
                string kind = ShieldMakeFor(t, memo, style.Shield, fighter.Body.Inputs);
                ShieldSpec spec = t.Weapons.Shields[kind];
                fighter.Shield = new Shield { Kind = kind, Spec = spec, Strain = null, Wear = null };
                fighter.JsSet("shield");
                AddParticleMass(fighter, P.LHand, spec.Mass * 0.6);
                AddParticleMass(fighter, P.LElbow, spec.Mass * 0.4);
            }
            if (style.Net == true && fighter.Net == null)
            {
                fighter.Net = new Net { Held = true };
                fighter.JsSet("net");
            }
            if (string.IsNullOrEmpty(style.Weapon)) return;
            // A style may hold its weapon otherwise than it is made to be held (`grip`). Made where his people made it (a weapon's `makes`), or
            // as the one he took up was made (`make`).
            string madeBy = makeGiven ? make : WeaponMakeFor(t, memo, style.Weapon, fighter.Body.Inputs);
            WeaponSpec weaponSpec = GripSpec(t, memo, style.Weapon, style.Grip, madeBy);
            // Too heavy for him to hold out (handling.js): he fights without it.
            Handling handled = HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(weaponSpec));
            if (!handled.CanHold)
            {
                fighter.CannotWield = style.Weapon;
                fighter.JsSet("cannotWield");
                // (Two blades too much for one hand: the one in both hands, if the style says.)
                string instead = !string.IsNullOrEmpty(style.OffWeapon) ? style.JsSingle : style.Fallback;
                if (!string.IsNullOrEmpty(instead) && instead != styleKey) ArmFighter(t, memo, fighter, instead, random, shield: false);
                return;
            }
            // Not into a hand he has lost (maiming.js): the hand it is held in gone, nothing is taken up.
            if (ArmGone(t, fighter, weaponSpec.Hand == "l" ? "l" : "r")) return;
            Weapon weapon = Weapons.CreateWeapon(t, style.Weapon);
            weapon.Spec = weaponSpec;
            weapon.Make = madeBy;
            weapon.TwoHanded = weaponSpec.Hands != "one";
            weapon.Handling = handled;
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            // A forearm weapon (`mounted`) weighs as part of the body already (its kit's mass).
            if (weapon.Spec.Mounted != true)
            {
                AddParticleMass(fighter, Fighters.ParticleIndex(t, weapon.Main + "Hand"), (weapon.Spec.Mass ?? double.NaN) * shares.Main);
                if (shares.Off != 0) AddParticleMass(fighter, Fighters.ParticleIndex(t, weapon.Off + "Hand"), (weapon.Spec.Mass ?? double.NaN) * shares.Off);
            }
            HandDir guard = Weapons.GuardTargets(style, fighter.Body);
            weapon.Dir = Yaw.Rotate(guard.Dir, fighter.Yaw);
            weapon.Tip = V3.Add(Fighters.Point(fighter.X, Fighters.ParticleIndex(t, weapon.Main + "Hand")), V3.Scale(weapon.Dir, weapon.Spec.Length ?? double.NaN));
            fighter.Weapon = weapon;
            fighter.JsSet("weapon");
            if (!string.IsNullOrEmpty(style.OffWeapon) && fighter.OffWeapon == null) ArmOffHand(t, fighter, style);
        }

        /// <summary>gripSpec(kind, grip, make = null) (physics.js:369): a weapon's spec as a style holds it (`hands` as its `grip` says: a new object).</summary>
        internal static WeaponSpec GripSpec(Tables t, MemoTables memo, string kind, string grip, string make)
        {
            WeaponSpec spec = MadeSpec(t, memo, kind, make);
            return !string.IsNullOrEmpty(grip) && grip != spec.Hands ? WeaponSpec.JsWith(spec, ("hands", grip)) : spec;
        }

        /// <summary>ownStyle(key, inputs) (physics.js:375): his kit's own style of a style's `own` (by his kit, else his faction), else that style.</summary>
        public static string OwnStyle(Tables t, MemoTables memo, string key, BodyInputs inputs)
        {
            OrderedMap<string, string> own = StyleOf(t, key)?.Own;
            if (own == null || inputs == null) return key;
            string kit = inputs.Outfit?.Kind;
            string pick = (!string.IsNullOrEmpty(kit) ? Lookup(own, kit) : null) ?? Lookup(own, Outfits.FactionOf(t, memo, inputs));
            return !string.IsNullOrEmpty(pick) && StyleOf(t, pick) != null ? pick : key;
        }

        private static string Lookup(OrderedMap<string, string> map, string key) => key != null && map.TryGetValue(key, out string value) ? value : null;

        private static string Lookup(TableMap<string> map, string key) => key != null && map.TryGetValue(key, out string value) ? value : null;

        /// <summary>shieldMakeFor(kind, inputs) (physics.js:385): the shield a style's `shield` is in this man's hands (its `makes`), else that shield.</summary>
        private static string ShieldMakeFor(Tables t, MemoTables memo, string kind, BodyInputs inputs)
        {
            TableMap<string> makes = t.Weapons.Shields[kind]?.Makes;
            if (makes == null || inputs == null) return kind;
            string own = Lookup(makes, inputs.Outfit?.Kind) ?? Lookup(makes, Outfits.FactionOf(t, memo, inputs));
            return !string.IsNullOrEmpty(own) && t.Weapons.Shields[own] != null ? own : kind;
        }

        /// <summary>weaponMakeFor(kind, inputs) (physics.js:392): whose make of a weapon he carries (his own, his kit's, his people's), or null.</summary>
        private static string WeaponMakeFor(Tables t, MemoTables memo, string kind, BodyInputs inputs)
        {
            TableMap<WeaponSpec> makes = t.Weapons.Weapons[kind]?.Makes;
            if (makes == null || inputs == null) return null;
            // (The man's own make first, `inputs.makes` by weapon: cast.js orderMan's.)
            string mine = MakesOf(inputs, kind);
            if (!string.IsNullOrEmpty(mine) && makes[mine] != null) return mine;
            // (A kit's own make first, as a shield's; then his people's.)
            string kit = inputs.Outfit?.Kind;
            if (!string.IsNullOrEmpty(kit) && makes[kit] != null) return kit;
            string faction = Outfits.FactionOf(t, memo, inputs);
            return faction != null && makes[faction] != null ? faction : null;
        }

        /// <summary>`inputs.makes?.[kind]` (physics.js:394): his own make for this weapon kind (cast.js:1149 orderMan's), undefined where he has none.</summary>
        private static string MakesOf(BodyInputs inputs, string kind) => inputs.Makes != null && inputs.Makes.TryGetValue(kind, out string mine) ? mine : null;

        /// <summary>madeSpec(kind, make) (physics.js:406): a weapon as one people made it (`{ ...spec, ...own }`), the same object each time (madeSpecs).</summary>
        internal static WeaponSpec MadeSpec(Tables t, MemoTables memo, string kind, string make)
        {
            WeaponSpec spec = t.Weapons.Weapons[kind];
            WeaponSpec own = !string.IsNullOrEmpty(make) ? spec.Makes?[make] : null;
            if (own == null) return spec;
            string id = kind + "/" + make;
            if (!memo.MadeSpecs.ContainsKey(id)) memo.MadeSpecs[id] = WeaponSpec.JsSpread(spec, own);
            return memo.MadeSpecs[id];
        }

        /// <summary>armOffHand(fighter, style) (physics.js:420): a second blade in the off hand, held and moved on its own.</summary>
        private static void ArmOffHand(Tables t, Fighter fighter, StyleSpec style)
        {
            WeaponSpec spec = t.Weapons.Weapons[style.OffWeapon];
            Handling handled = HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(spec));
            if (!handled.CanHold) return;
            Weapon weapon = Weapons.CreateWeapon(t, style.OffWeapon);
            weapon.Main = "l";
            weapon.Off = "r";
            weapon.TwoHanded = false;
            weapon.Handling = handled;
            AddParticleMass(fighter, P.LHand, spec.Mass ?? double.NaN);
            HandDir guard = OffGuardTargets(style, fighter.Body);
            weapon.Dir = Yaw.Rotate(guard.Dir, fighter.Yaw);
            weapon.Tip = V3.Add(Fighters.Point(fighter.X, P.LHand), V3.Scale(weapon.Dir, spec.Length ?? double.NaN));
            fighter.OffWeapon = weapon;
            fighter.JsSet("offWeapon");
            if (fighter.Body.Gear?.Sidearm == style.OffWeapon)
            {
                fighter.SidearmDrawn = true;
                fighter.JsSet("sidearmDrawn");
            }
        }

        /// <summary>offGuardTargets(style, body) (physics.js:438): where the off hand's blade rests in the guard (`offGuard`, in heights, local).</summary>
        internal static HandDir OffGuardTargets(StyleSpec style, BodyModel body)
        {
            double[] hand = style.OffGuard != null ? style.OffGuard.Hand : new[] { 0.2, 0.6, 0.1 };
            double[] dir = style.OffGuard != null ? style.OffGuard.Dir : new[] { 0.8, 0.6, 0 };
            return new HandDir(V3.Scale(hand, body.HeightM ?? double.NaN), V3.Normalize(dir));
        }
    }
}
