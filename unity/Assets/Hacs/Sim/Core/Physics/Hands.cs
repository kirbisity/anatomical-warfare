// Slice A2 (C7.1d): what is in his hands changing (src/physics.js :480-910): goToGrips :480, regrip :555, fitToSaddle :577, shareAgain
// :604, changeHands :647, releaseWeapon :669, quatFromBasis :736, useMounted :782, styleForWeapon :792, unloadBlade :799, reloadBlade
// :807, drawForFinisher :819, restoreAfterFinisher :832, sidearmKindOf :847, sidearmSwapReady :855, swapSidearm :865, startPickup :882,
// putAway :903. The rest of that range (afoot, dropWeapon, dropOffWeapon, fitToHands, rearm, shakenLoose, dropShield, updatePickup) is
// C7.1 part 3's (TA7, Arms.Hands.cs), called there.
//
// The source's own private functions (regrip, shareAgain, changeHands, releaseWeapon, quatFromBasis, unloadBlade, reloadBlade, putAway) are
// public here: TA7's ported callers reach them (dropOffWeapon, dropWeapon, afoot, dropShield).
// Content names held here (ENGINE-ARCHITECTURE rule 4, ported as they are, listed for slices S1 and S5 in scratchpad/a2/DISPATCH.md):
// 'ringen' (:489), 'mix' (:655), 'dagger' (:851).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Hands
    {
        // `spec.x` where the source reads a number the spec may lack: undefined is NaN in the arithmetic.
        private static double N(double? x) => x ?? double.NaN;

        // P[`${side}Hand`] by the weapon's side (a weapon's hand is "l" or "r").
        private static int Hand(Tables t, string side) => Fighters.ParticleIndex(t, side + "Hand");

        private static double[] Zero() => new double[] { 0, 0, 0 };

        /// <summary>
        /// goToGrips(world, fighter) (physics.js:480): he lets his weapon fall (and the second blade) and goes to grips with his hands (STYLES.ringen).
        /// False if he has nothing held to let go (or it is part of his arm).
        /// </summary>
        public static bool GoToGrips(World world, Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true || fighter.State != "up" || fighter.Mount != null) return false;
            ReleaseWeapon(world, fighter, "lets his weapon fall to wrestle", Zero());
            if (fighter.OffWeapon != null && fighter.OffWeapon.Held)
            {
                ReleaseWeapon(world, fighter, "lets it fall", Zero(), fighter.OffWeapon);
                fighter.OffWeapon = null;
                fighter.JsSet("offWeapon");
            }
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.Punch = null;
            fighter.JsSet("punch");
            Arms.ArmFighter(world.Tables, world.Memo, fighter, "ringen", world.Rng, shield: false);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "grips", Fighter = fighter.Id, Effects = A2Pending.One("lets his weapon fall and goes to grips") });
            return true;
        }

        /// <summary>regrip(fighter, styleKey) (physics.js:555): another style with the weapon in hand, held as it holds it (its `grip`): the weight shared again.</summary>
        public static void Regrip(World world, Fighter fighter, string styleKey)
        {
            Tables t = world.Tables;
            Weapon weapon = fighter.Weapon;
            HandSharesResult before = Weapons.HandShares(weapon.Spec);
            WeaponSpec spec = Arms.GripSpec(t, world.Memo, weapon.Kind, Arms.StyleOf(t, styleKey).Grip, weapon.Make);
            HandSharesResult after = Weapons.HandShares(spec);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), N(weapon.Spec.Mass) * (after.Main - before.Main));
            Arms.AddParticleMass(fighter, Hand(t, weapon.Off), N(weapon.Spec.Mass) * (after.Off - before.Off));
            weapon.Spec = spec;
            weapon.JsSet("spec");
            weapon.TwoHanded = spec.Hands != "one";
            weapon.JsSet("twoHanded");
            weapon.Handling = HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(spec));
            weapon.JsSet("handling");
            fighter.Style = styleKey;
            fighter.JsSet("style");
        }

        /// <summary>
        /// fitToSaddle(world, fighter) (physics.js:577): a sword one hand can wield held in the one hand from the saddle (the other on the reins),
        /// in both again once he is off the horse. Once a step, as cheap as a look when nothing changes.
        /// </summary>
        public static void FitToSaddle(World world, Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true) return;
            if (fighter.Mount != null && weapon.Saddled == null)
            {
                WeaponSpec spec = weapon.Spec;
                if (spec.Hands == "one" || !(spec.OneHand == true || spec.Hands == "hybrid")) return;
                WeaponSpec one = WeaponSpec.JsWith(spec, ("hands", "one"));
                Handling handled = HandlingFns.HandlingOf(world.Tables.Handling, fighter.Body, HandlingSpec.Of(one));
                if (!handled.CanHold) return;
                weapon.Saddled = new Saddled { Spec = spec, Handling = weapon.Handling };
                weapon.JsSet("saddled");
                ShareAgain(world.Tables, fighter, weapon, spec, one);
                weapon.Spec = one;
                weapon.JsSet("spec");
                weapon.TwoHanded = false;
                weapon.JsSet("twoHanded");
                weapon.Handling = handled;
                weapon.JsSet("handling");
            }
            else if (fighter.Mount == null && weapon.Saddled != null)
            {
                WeaponSpec spec = weapon.Saddled.Spec;
                Handling handled = weapon.Saddled.Handling;
                weapon.Saddled = null;
                weapon.JsSetUndefined("saddled");
                ShareAgain(world.Tables, fighter, weapon, weapon.Spec, spec);
                weapon.Spec = spec;
                weapon.JsSet("spec");
                weapon.TwoHanded = spec.Hands != "one";
                weapon.JsSet("twoHanded");
                weapon.Handling = handled;
                weapon.JsSet("handling");
                // (A hand lost while he rode: in the one he has, if he can.)
                Arms.FitToHands(world, fighter);
            }
        }

        /// <summary>shareAgain(fighter, weapon, from, to) (physics.js:604): a weapon's weight shared again between the hands, from one grip of it to another.</summary>
        public static void ShareAgain(Tables t, Fighter fighter, Weapon weapon, WeaponSpec from, WeaponSpec to)
        {
            HandSharesResult before = Weapons.HandShares(from);
            HandSharesResult after = Weapons.HandShares(to);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), N(weapon.Spec.Mass) * (after.Main - before.Main));
            Arms.AddParticleMass(fighter, Hand(t, weapon.Off), N(weapon.Spec.Mass) * (after.Off - before.Off));
        }

        /// <summary>
        /// changeHands(world, fighter) (physics.js:647): the long blade lost with the short one still in his off hand, he takes it into his
        /// sword hand (its weight goes with it) and fights in its style.
        /// </summary>
        public static void ChangeHands(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            Weapon off = fighter.OffWeapon;
            Arms.AddParticleMass(fighter, Hand(t, off.Main), -N(off.Spec.Mass));
            fighter.OffWeapon = null;
            fighter.JsSet("offWeapon");
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.SidearmDrawn = true;
            fighter.JsSet("sidearmDrawn");
            if (fighter.Punch != null && fighter.Punch.Spec.Path == "blade")
            {
                fighter.Punch = null;
                fighter.JsSet("punch");
            }
            string next = StyleForWeapon(t, off.Kind) ?? "mix";
            List<string> effects = A2Pending.One("takes the " + off.Spec.Label.ToLowerInvariant() + " in his sword hand");
            if (fighter.State == "down")
            {
                fighter.Style = next;
                fighter.JsSet("style");
                fighter.PendingArm = next;
                fighter.JsSet("pendingArm");
                return;
            }
            Arms.ArmFighter(t, world.Memo, fighter, next, world.Rng, shield: false);
            if (fighter.Weapon != null)
            {
                fighter.Weapon.Strain = off.Strain;
                fighter.Weapon.JsSet("strain");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.Weapon.Kind, Effects = effects });
            }
        }

        /// <summary>releaseWeapon(world, fighter, reason, push) (physics.js:669) of his weapon (the source's default, `weapon = fighter.weapon`).</summary>
        public static void ReleaseWeapon(World world, Fighter fighter, string reason, double[] push) => ReleaseWeapon(world, fighter, reason, push, fighter.Weapon);

        /// <summary>
        /// releaseWeapon(world, fighter, reason, push, weapon) (physics.js:669): the weapon (or the off hand's blade) leaves his hands and falls as a
        /// loose thing (no other drawn in its place); shattered or broken, nothing whole is left to pick up.
        /// </summary>
        public static void ReleaseWeapon(World world, Fighter fighter, string reason, double[] push, Weapon weapon)
        {
            Tables t = world.Tables;
            if (weapon.Spec.Mounted == true) return;
            bool second = weapon == fighter.OffWeapon;
            weapon.Held = false;
            weapon.JsSet("held");
            // A whip let go: its thong is no longer swung (it lies with the handle).
            weapon.Rope = null;
            weapon.JsSet("rope");
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), -N(weapon.Spec.Mass) * shares.Main);
            if (JsTruth.Of(shares.Off)) Arms.AddParticleMass(fighter, Hand(t, weapon.Off), -N(weapon.Spec.Mass) * shares.Off);
            double[] hand = Fighters.Point(fighter.X, Hand(t, weapon.Main));
            WeaponSpec spec = weapon.Spec;
            double[] centre = V3.Add(hand, V3.Scale(weapon.Dir, (N(spec.Length) - N(spec.Handle)) / 2));
            Rng random = world.Rng;
            // Shattered (a lance on plate) or broken (physics/wear.js): splinters, nothing whole left to pick up (breakWeapon throws the pieces).
            if (reason != "shattered" && reason != "broken")
            {
                var debris = new Debris
                {
                    Id = world.Debris.Count, Kind = "weapon", Weapon = weapon.Kind, Owner = fighter.Id, X = centre, Loaded = weapon.Loaded, Charges = weapon.Charges,
                    Make = weapon.Make, Colour = weapon.Colour, Wear = weapon.Wear,
                    V = V3.Add(V3.Add(Fighters.Point(fighter.V, Hand(t, weapon.Main)), push), new double[] { 0, 0.6, 0 }),
                    Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, weapon.Dir),
                };
                var spin = new double[3];
                for (int i = 0; i < 3; i++)
                {
                    double sign = random.Next() < 0.5 ? -1 : 1;
                    spin[i] = sign * (3 + random.Next() * 6);
                }
                debris.Spin = spin;
                debris.Radius = N(spec.Radius) * 1.6;
                debris.Axis = new double[] { 0, 1, 0 };
                debris.Half = (N(spec.Length) + N(spec.Handle)) / 2;
                debris.Resting = false;
                // The literal's keys, `charges`, `colour` and `wear` among them holding undefined where the weapon's do (a weapon's null there is
                // undefined: the census never saw one null); `make` is `weapon.make ?? null`.
                debris.JsKeysFrom("id", "kind", "weapon", "owner", "x", "loaded", "charges", "make", "colour", "wear", "v", "q", "spin", "radius", "axis", "half", "resting");
                if (weapon.Charges == null) debris.JsSetUndefined("charges");
                if (weapon.Colour == null) debris.JsSetUndefined("colour");
                if (weapon.Wear == null) debris.JsSetUndefined("wear");
                world.Debris.Add(debris);
            }
            // The stroke it was making ends; with two blades, only its own.
            if (!second && (fighter.Punch?.Spec.Path == "blade" || fighter.Punch?.Spec.Path == "aim"))
            {
                fighter.Punch = null;
                fighter.JsSet("punch");
            }
            else if (second && fighter.Punch != null)
            {
                if (fighter.Punch.With != null && Arms.BladeFor(fighter, fighter.Punch.With.Spec) == weapon) { fighter.Punch.With = null; fighter.Punch.JsSet("with"); }   // (physics.js:691 `punch.with = null`: the key kept, null)
                else if (Arms.BladeFor(fighter, fighter.Punch.Spec) == weapon)
                {
                    fighter.Punch = null;
                    fighter.JsSet("punch");
                }
            }
            string said = reason == "disarmed" ? spec.Label + " knocked away" : reason == "shattered" ? spec.Label + " shattered" : reason == "broken" ? spec.Label + " broken"
                : reason == "lodged" ? spec.Label + " left in the wound" : spec.Label + " dropped";
            var disarmed = new SimEvent { Time = world.Time, Kind = "disarmed", Fighter = fighter.Id, Weapon = weapon.Kind, Off = second ? true : (bool?)null, Point = hand, Effects = A2Pending.One(said) };
            // The literal's keys, `off` among them holding undefined unless it is the off hand's blade (`off: second || undefined`).
            disarmed.JsKeysFrom("time", "kind", "fighter", "weapon", "off", "point", "effects");
            if (!second) disarmed.JsSetUndefined("off");
            world.Events.Add(disarmed);
        }

        /// <summary>quatFromBasis(x, y, z) (physics.js:736): a rotation (x, y, z, w) taking the unit axes to these three (a right-handed basis).</summary>
        public static double[] QuatFromBasis(double[] x, double[] y, double[] z)
        {
            double trace = x[0] + y[1] + z[2];
            double[] q;
            if (trace > 0)
            {
                double s = 0.5 / JsMath.Sqrt(trace + 1);
                q = new[] { (y[2] - z[1]) * s, (z[0] - x[2]) * s, (x[1] - y[0]) * s, 0.25 / s };
            }
            else if (x[0] > y[1] && x[0] > z[2])
            {
                double s = 2 * JsMath.Sqrt(1 + x[0] - y[1] - z[2]);
                q = new[] { 0.25 * s, (y[0] + x[1]) / s, (z[0] + x[2]) / s, (y[2] - z[1]) / s };
            }
            else if (y[1] > z[2])
            {
                double s = 2 * JsMath.Sqrt(1 + y[1] - x[0] - z[2]);
                q = new[] { (y[0] + x[1]) / s, 0.25 * s, (z[1] + y[2]) / s, (z[0] - x[2]) / s };
            }
            else
            {
                double s = 2 * JsMath.Sqrt(1 + z[2] - x[0] - y[1]);
                q = new[] { (z[0] + x[2]) / s, (z[1] + y[2]) / s, 0.25 * s, (x[1] - y[0]) / s };
            }
            double length = JsMath.Hypot(q[0], q[1], q[2], q[3]);
            return new[] { q[0] / length, q[1] / length, q[2] / length, q[3] / length };
        }

        /// <summary>
        /// useMounted(world, fighter, styleKey) (physics.js:782): another forearm weapon taken up (a style whose weapon is `mounted`): the one in use
        /// goes back to its arm, the other is in use at once (no draw). False if what he holds is not a forearm weapon.
        /// </summary>
        public static bool UseMounted(World world, Fighter fighter, string styleKey)
        {
            if (fighter.Weapon != null && fighter.Weapon.Spec.Mounted != true) return false;
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            Arms.ArmFighter(world.Tables, world.Memo, fighter, styleKey, world.Rng, shield: false);
            fighter.MountedSince = fighter.Stats.Thrown;
            return true;
        }

        /// <summary>styleForWeapon(kind) (physics.js:792): the style a weapon picked up off the floor is fought in (the first not hidden, else the first); null for none.</summary>
        public static string StyleForWeapon(Tables t, string kind)
        {
            OrderedMap<string, StyleSpec> styles = t.Moves.Styles;
            for (int s = 0; s < styles.Slots; s++)
                if (styles.TryAt(s, out string key, out StyleSpec style) && style.Weapon == kind && style.Hidden != true) return key;
            for (int s = 0; s < styles.Slots; s++)
                if (styles.TryAt(s, out string key, out StyleSpec style) && style.Weapon == kind) return key;
            return null;
        }

        /// <summary>unloadBlade(fighter, weapon) (physics.js:799): a blade in the hands leaves them without falling: its weight off the hands it rode on.</summary>
        public static void UnloadBlade(Tables t, Fighter fighter, Weapon weapon)
        {
            if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true) return;
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), -N(weapon.Spec.Mass) * shares.Main);
            if (JsTruth.Of(shares.Off)) Arms.AddParticleMass(fighter, Hand(t, weapon.Off), -N(weapon.Spec.Mass) * shares.Off);
        }

        /// <summary>reloadBlade(fighter, weapon) (physics.js:807): the same blade back in the hands.</summary>
        public static void ReloadBlade(Tables t, Fighter fighter, Weapon weapon)
        {
            if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true) return;
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), N(weapon.Spec.Mass) * shares.Main);
            if (JsTruth.Of(shares.Off)) Arms.AddParticleMass(fighter, Hand(t, weapon.Off), N(weapon.Spec.Mass) * shares.Off);
        }

        /// <summary>
        /// drawForFinisher(world, fighter, kind) (physics.js:819): `kind` into his sword hand, what he held put by (its weight off his hands) to be
        /// taken up again by RestoreAfterFinisher. Returns what was put by, or null if he could not hold the blade (nothing changed then).
        /// </summary>
        public static Keep DrawForFinisher(World world, Fighter fighter, string kind)
        {
            Tables t = world.Tables;
            var keep = new Keep { Weapon = fighter.Weapon, OffWeapon = KeptOffWeapon(fighter), Style = fighter.Style, Mixed = fighter.Mixed, SidearmDrawn = fighter.SidearmDrawn };
            UnloadBlade(t, fighter, fighter.Weapon);
            UnloadBlade(t, fighter, fighter.OffWeapon);
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.OffWeapon = null;
            fighter.JsSet("offWeapon");
            Arms.ArmFighter(t, world.Memo, fighter, StyleForWeapon(t, kind), world.Rng, shield: false, makeGiven: true, make: null);
            if (fighter.Weapon != null && fighter.Weapon.Held) return keep;
            RestoreAfterFinisher(t, fighter, keep);
            return null;
        }

        /// <summary>What he holds put by, nothing drawn in its place (a hold on a man wants both hands); RestoreAfterFinisher, or the sidearm's button, puts it back in them.</summary>
        internal static void PutBy(World world, Fighter fighter)
        {
            fighter.Stowed = JsValue.OfObject(new Keep { Weapon = fighter.Weapon, OffWeapon = KeptOffWeapon(fighter), Style = fighter.Style, Mixed = fighter.Mixed, SidearmDrawn = fighter.SidearmDrawn });
            UnloadBlade(world.Tables, fighter, fighter.Weapon);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "sheathed", Fighter = fighter.Id, Weapon = fighter.Weapon.Kind, Effects = new List<string> { "sheathes the " + LabelOf(fighter.Weapon) } });
            fighter.Weapon = null;
            fighter.JsSet("weapon");
        }

        /// <summary>What he put by, in his hands again.</summary>
        internal static void TakeBack(World world, Fighter fighter)
        {
            var kept = fighter.Stowed.Object as Keep;
            fighter.Stowed = JsValue.Null;
            if (kept != null) RestoreAfterFinisher(world.Tables, fighter, kept);
        }

        // `keep.offWeapon = fighter.offWeapon`: his second weapon, null where it is gone (goToGrips, a second weapon let fall, changeHands), or
        // undefined where he never had one. Keep.OffWeapon is a JsValue holding the three since B-CEN (shape-overrides PLACE_TYPES; the census
        // at 515af919 saw a Weapon or undefined only).
        private static JsValue KeptOffWeapon(Fighter fighter)
        {
            if (fighter.OffWeapon != null) return JsValue.OfObject(fighter.OffWeapon);
            return A2Pending.Undefined(fighter, "offWeapon") ? JsValue.Undefined : JsValue.Null;
        }

        /// <summary>restoreAfterFinisher(fighter, keep) (physics.js:832): the blade put by back in his hands; the finisher's own (if still in them) away.</summary>
        public static void RestoreAfterFinisher(Tables t, Fighter fighter, Keep keep)
        {
            if (fighter.Weapon != null && fighter.Weapon.Held) UnloadBlade(t, fighter, fighter.Weapon);
            fighter.Weapon = keep.Weapon;
            fighter.JsSet("weapon");
            // (Keep.OffWeapon: a Weapon, null or undefined, as his own was: KeptOffWeapon.)
            fighter.OffWeapon = keep.OffWeapon.Object as Weapon;
            if (keep.OffWeapon.Kind == JsKind.Undefined) fighter.JsSetUndefined("offWeapon");
            else fighter.JsSet("offWeapon");
            fighter.Style = keep.Style;
            fighter.JsSet("style");
            fighter.Mixed = keep.Mixed;
            fighter.JsSet("mixed");
            // (Keep.sidearmDrawn: true, false or undefined, as his own was.)
            fighter.SidearmDrawn = keep.SidearmDrawn;
            if (keep.SidearmDrawn == null) fighter.JsSetUndefined("sidearmDrawn");
            else fighter.JsSet("sidearmDrawn");
            ReloadBlade(t, fighter, fighter.Weapon);
            ReloadBlade(t, fighter, fighter.OffWeapon);
        }

        /// <summary>
        /// sidearmKindOf(fighter) (physics.js:847): the sidearm a man with a bow, a crossbow or a gun draws in its place (his kit's; for a bow or a
        /// crossbow without one, a dagger), as a weapon kind; null if none.
        /// </summary>
        public static string SidearmKindOf(Tables t, Fighter fighter)
        {
            string named = fighter.Body.Gear.Sidearm;
            if (!string.IsNullOrEmpty(named)) return t.Weapons.Weapons[named] != null ? named : Arms.StyleOf(t, named)?.Weapon;
            WeaponSpec spec = fighter.Weapon?.Spec;
            return spec != null && spec.Ranged == true && (spec.Shot == null || spec.Shot.Bolt == true) ? "dagger" : null;
        }

        /// <summary>sidearmSwapReady(fighter) (physics.js:855): whether he can put his missile weapon by for his sidearm now, or take it up again.</summary>
        public static bool SidearmSwapReady(Tables t, Fighter fighter)
        {
            if (fighter.State != "up" || fighter.Punch != null || fighter.Pickup != null || fighter.Crawling == true || fighter.Clinch != null || fighter.Reloading == true) return false;
            if (JsTruth.Of(fighter.Stowed)) return true;
            return fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Ranged == true && fighter.Weapon.Spec.Mounted != true && !string.IsNullOrEmpty(SidearmKindOf(t, fighter));
        }

        /// <summary>
        /// swapSidearm(world, fighter) (physics.js:865): the bow (or crossbow, or gun) slung and his sidearm drawn (kept, as the finisher's blade puts
        /// by what he held); pressed again, the sidearm back in its sheath and the bow taken up. False if not now.
        /// </summary>
        public static bool SwapSidearm(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            if (!SidearmSwapReady(t, fighter)) return false;
            // (ported 12-20: the census never saw a bow slung, so both arms threw; the yard's sidearm step does it, and the throw ended the run)
            if (JsTruth.Of(fighter.Stowed))
            {
                var bow = fighter.Stowed.Object as Keep;
                fighter.Stowed = JsValue.Null;
                if (bow != null) RestoreAfterFinisher(t, fighter, bow);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.Weapon?.Kind, Effects = new List<string> { "takes up the " + LabelOf(fighter.Weapon) + " again" } });
                return true;
            }
            Keep kept = DrawForFinisher(world, fighter, SidearmKindOf(t, fighter));
            if (kept == null) return false;
            fighter.Stowed = JsValue.OfObject(kept);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.Weapon.Kind, Effects = new List<string> { "slings the " + LabelOf(kept.Weapon) + " and draws the " + LabelOf(fighter.Weapon) } });
            return true;
        }

        // (`weapon?.spec.label.toLowerCase()`: undefined in the page's words where there is none)
        private static string LabelOf(Weapon weapon) => weapon?.Spec?.Label != null ? weapon.Spec.Label.ToLowerInvariant() : "undefined";

        /// <summary>startPickup(world, fighter, debris, { swap }) (physics.js:882): stoop for a weapon on the floor: he crouches and reaches for it.</summary>
        public static bool StartPickup(World world, Fighter fighter, Debris debris, bool swap = false)
        {
            Tables t = world.Tables;
            // The standard is taken up whatever is in the hands: that is let fall.
            bool standard = debris.Weapon != null && !string.IsNullOrEmpty(t.Weapons.Weapons[debris.Weapon]?.Flag);
            // A shield is taken up on the other arm, whatever is in the hand.
            bool shield = debris.Kind == "shield";
            if (shield && fighter.Shield != null && !swap) return false;
            bool held = fighter.Weapon != null && fighter.Weapon.Held;
            if (fighter.State != "up" || (held && !standard && !shield && !swap) || fighter.Punch != null || fighter.Pickup != null || debris.Taken == true || debris.Resting != true) return false;
            if (swap && shield && fighter.Shield != null) Arms.DropShield(world, fighter, "dropped");
            if (swap && !shield && !standard && fighter.Weapon != null && fighter.Weapon.Held) PutAway(world, fighter);
            // Stooping for a standard, he lets go of what is in his hands first.
            if (standard && fighter.Weapon != null && fighter.Weapon.Held) ReleaseWeapon(world, fighter, "dropped", Zero());
            fighter.Pickup = new Pickup { Debris = debris.Id, T = 0 };
            fighter.JsSet("pickup");
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            return true;
        }

        /// <summary>
        /// putAway(world, fighter) (physics.js:903): what is in his hand put away for a weapon he stoops for: the kit's sidearm he drew goes back in its
        /// sheath (to draw again: rearm); anything else is let fall.
        /// </summary>
        public static void PutAway(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            Weapon weapon = fighter.Weapon;
            if (fighter.SidearmDrawn != true || weapon.Spec.Mounted == true)
            {
                ReleaseWeapon(world, fighter, "dropped", Zero());
                return;
            }
            weapon.Held = false;
            weapon.JsSet("held");
            HandSharesResult shares = Weapons.HandShares(weapon.Spec);
            Arms.AddParticleMass(fighter, Hand(t, weapon.Main), -N(weapon.Spec.Mass) * shares.Main);
            if (JsTruth.Of(shares.Off)) Arms.AddParticleMass(fighter, Hand(t, weapon.Off), -N(weapon.Spec.Mass) * shares.Off);
            if (fighter.Punch?.Spec.Path == "blade")
            {
                fighter.Punch = null;
                fighter.JsSet("punch");
            }
            fighter.SidearmDrawn = false;
            fighter.JsSet("sidearmDrawn");
            // (The census' since B1b-2's control:sidearm: its key order is the codec's.)
            var sheathed = new SimEvent { Time = world.Time, Kind = "sheathed", Fighter = fighter.Id, Weapon = weapon.Kind, Effects = new List<string> { "sheathes the " + weapon.Spec.Label.ToLowerInvariant() } };
            sheathed.JsKeysFrom("time", "kind", "fighter", "weapon", "effects");
            world.Events.Add(sheathed);
        }
    }
}
