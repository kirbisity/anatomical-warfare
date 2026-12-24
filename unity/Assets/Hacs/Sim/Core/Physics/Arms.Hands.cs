// Slice C7.1 part 3: what is in his hands, as the fight takes it away (src/physics.js heldBlades :444, bladeFor :452, strokeOf :462, afoot
// :500, dropWeapon :519, dropOffWeapon :544, fitToHands :618, rearm :698, shakenLoose :728, dropShield :760, updatePickup :919, chip :1134,
// breakWeapon :1150, breakShield :1176, gripLoad :1199, strainGrip :1213). Each is the source's, in its order of evaluation and of draws.
//
// Not this slice's (the lead, 2026-12-06): the hand changes between them (regrip :555, changeHands :647, releaseWeapon :669, quatFromBasis
// :736, styleForWeapon :792) are A2's, called in Hands.cs (A8b-0). Content names the source holds here (ENGINE-ARCHITECTURE rule 4, ported as
// they are): :507 / :726 'mix', :736 the reasons' words ('dropped', 'disarmed', 'broken', 'split', 'wrenched') and the events' effects.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Arms
    {
        private static bool Held(Weapon weapon) => weapon != null && weapon.Held;

        private static string Lower(string text) => text.ToLowerInvariant();

        private static int HandOf(Tables t, string side) => Fighters.ParticleIndex(t, side + "Hand");

        /// <summary>heldBlades' first, the weapon if held, else null (no list made).</summary>
        public static Weapon HeldMain(Fighter fighter) => Held(fighter.Weapon) ? fighter.Weapon : null;

        /// <summary>heldBlades' off hand's blade if held, else null (no list made).</summary>
        public static Weapon HeldOff(Fighter fighter) => Held(fighter.OffWeapon) ? fighter.OffWeapon : null;

        /// <summary>
        /// heldBlades(fighter) (physics.js:444): the blades in his hands, held: the weapon and the off hand's. A new list each call, an empty one
        /// for none (the source shares one empty array, NO_BLADES; no caller writes into it, and the engine keeps no static state).
        /// </summary>
        public static List<Weapon> HeldBlades(Fighter fighter)
        {
            Weapon main = Held(fighter.Weapon) ? fighter.Weapon : null;
            Weapon off = Held(fighter.OffWeapon) ? fighter.OffWeapon : null;
            return off != null ? (main != null ? new List<Weapon> { main, off } : new List<Weapon> { off }) : main != null ? new List<Weapon> { main } : new List<Weapon>();
        }

        /// <summary>
        /// HeldBlades as two locals: the blades in his hands, held, in the list's order (the weapon, then the off hand's; `first` is null for none,
        /// `second` null unless there are two): what a caller that only reads the blades in turn takes, with no list made.
        /// </summary>
        public static void HeldPair(Fighter fighter, out Weapon first, out Weapon second)
        {
            Weapon main = Held(fighter.Weapon) ? fighter.Weapon : null;
            Weapon off = Held(fighter.OffWeapon) ? fighter.OffWeapon : null;
            first = main ?? off;
            second = main != null ? off : null;
        }

        /// <summary>bladeFor(fighter, spec) (physics.js:452): the off hand's blade for a blade move of that hand, else the weapon.</summary>
        public static Weapon BladeFor(Fighter fighter, MoveSpec spec)
        {
            Weapon off = fighter.OffWeapon;
            return Held(off) && spec?.Path == "blade" && FirstLetterIs(spec.Limb, off.Main) ? off : fighter.Weapon;
        }

        // `spec.limb[0] === off.main`: the limb's first letter (undefined for an empty string) against the hand's side.
        private static bool FirstLetterIs(string limb, string side) => limb.Length > 0 && side != null && side.Length == 1 && limb[0] == side[0];

        /// <summary>
        /// strokeOf(fighter, weapon) (physics.js:462): the stroke a blade is making now, or null: the strike in flight if it is that blade's,
        /// or the second blade's half of a two-bladed move (`punch.with`: a Punch too, since B10b merged the census' With into Punch: the
        /// source returns either as "the stroke", and what reads one reads the other).
        /// </summary>
        public static Punch StrokeOf(Fighter fighter, Weapon weapon)
        {
            Punch punch = fighter.Punch;
            if (punch == null || punch.Spec.Path != "blade" || !Held(weapon)) return null;
            if (BladeFor(fighter, punch.Spec) == weapon) return punch;
            Punch second = punch.With;
            return second != null && BladeFor(fighter, second.Spec) == weapon ? second : null;
        }

        /// <summary>
        /// afoot(world, fighter) (physics.js:500): on his feet with a weapon made for the saddle (`saddleOnly`), he lets it go and takes up his
        /// `footStyle`'s, or, with none of his own, draws as from a weapon lost (dropWeapon).
        /// </summary>
        public static void Afoot(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            Weapon weapon = fighter.Weapon;
            if (!Held(weapon) || weapon.Spec.SaddleOnly != true) return;
            string foot = !string.IsNullOrEmpty(fighter.FootStyle) && StyleOf(t, fighter.FootStyle) != null ? fighter.FootStyle : null;
            if (foot == null)
            {
                DropWeapon(world, fighter, "too long to fight with on foot");
                return;
            }
            Hands.ReleaseWeapon(world, fighter, "too long to fight with on foot", new double[] { 0, 0, 0 }, fighter.Weapon);
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.Style = foot;
            fighter.JsSet("style");
            if (fighter.State == "down")
            {
                fighter.PendingArm = foot;
                fighter.JsSet("pendingArm");
                return;
            }
            ArmFighter(t, world.Memo, fighter, foot, world.Rng);
            if (fighter.Weapon != null) Drew(world, fighter, "takes up the " + Lower(fighter.Weapon.Spec.Label));
        }

        /// <summary>
        /// dropWeapon(world, fighter, reason, push = [0, 0, 0]) (physics.js:519): he lets go of the weapon (it falls, or flies knocked away) and
        /// fights on with what follows: the short blade into his sword hand, or the next drawn (rearm). <paramref name="push"/> null: [0, 0, 0].
        /// </summary>
        public static void DropWeapon(World world, Fighter fighter, string reason, double[] push = null)
        {
            push = push ?? new double[] { 0, 0, 0 };
            Weapon weapon = fighter.Weapon;
            // A forearm weapon is the arm: it cannot be let go or knocked away.
            if (!Held(weapon) || weapon.Spec.Mounted == true)
            {
                if (fighter.State == "out") DropOffWeapon(world, fighter, reason);
                return;
            }
            Hands.ReleaseWeapon(world, fighter, reason, push, fighter.Weapon);
            if (fighter.State == "out")
            {
                DropOffWeapon(world, fighter, reason);
                return;
            }
            // Two blades, the long one gone: the short one is all he has, and it goes to his sword hand.
            if (Held(fighter.OffWeapon))
            {
                Hands.ChangeHands(world, fighter);
                return;
            }
            Rearm(world, fighter, weapon);
        }

        /// <summary>
        /// dropOffWeapon(world, fighter, reason, push = [0, 0, 0]) (physics.js:544): the off hand's blade lost; he fights on with the one he has,
        /// as the style says for one blade (`single`). <paramref name="push"/> null: [0, 0, 0].
        /// </summary>
        public static void DropOffWeapon(World world, Fighter fighter, string reason, double[] push = null)
        {
            push = push ?? new double[] { 0, 0, 0 };
            Weapon weapon = fighter.OffWeapon;
            if (!Held(weapon)) return;
            Hands.ReleaseWeapon(world, fighter, reason, push, weapon);
            fighter.OffWeapon = null;
            fighter.JsSet("offWeapon");
            string single = StyleOf(world.Tables, fighter.Style)?.JsSingle;
            if (fighter.State == "out" || string.IsNullOrEmpty(single) || !Held(fighter.Weapon)) return;
            Hands.Regrip(world, fighter, single);
        }

        /// <summary>
        /// fitToHands(world, fighter) (physics.js:618): what is in his hands fitted to the hands he has left (maiming.js): the shield of an arm
        /// gone and a blade of a hand gone fall; a weapon of both hands with one gone he holds in the other if that hand can (handling.js).
        /// </summary>
        public static void FitToHands(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            if (fighter.Shield != null && ArmGone(t, fighter, "l")) DropShield(world, fighter, "dropped");
            if (Held(fighter.OffWeapon) && ArmGone(t, fighter, fighter.OffWeapon.Main)) DropOffWeapon(world, fighter, "dropped");
            Weapon weapon = fighter.Weapon;
            if (!Held(weapon) || weapon.Spec.Mounted == true) return;
            if (ArmGone(t, fighter, weapon.Main))
            {
                DropWeapon(world, fighter, "dropped");
                return;
            }
            if (!weapon.TwoHanded || !ArmGone(t, fighter, weapon.Off)) return;
            WeaponSpec spec = WeaponSpec.JsWith(weapon.Spec, ("hands", "one"));
            Handling handled = HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(spec));
            if (!handled.CanHold)
            {
                DropWeapon(world, fighter, "dropped");
                return;
            }
            HandSharesResult before = Weapons.HandShares(weapon.Spec);
            double mass = weapon.Spec.Mass ?? double.NaN;
            AddParticleMass(fighter, HandOf(t, weapon.Main), mass * (1 - before.Main));
            AddParticleMass(fighter, HandOf(t, weapon.Off), -mass * before.Off);
            weapon.Spec = spec;
            weapon.JsSet("spec");
            weapon.TwoHanded = false;
            weapon.JsSet("twoHanded");
            weapon.Handling = handled;
            weapon.JsSet("handling");
            Drew(world, fighter, "holds the " + Lower(spec.Label) + " in one hand", weapon.Kind);
        }

        /// <summary>
        /// rearm(world, fighter, weapon) (physics.js:698): after losing <paramref name="weapon"/>, the next: his second (a backup or his kit's
        /// sidearm, drawn once), in the saddle his third, or his style's fallback, or bare hands ('mix'); down, drawn as he gets up.
        /// </summary>
        public static void Rearm(World world, Fighter fighter, Weapon weapon)
        {
            Tables t = world.Tables;
            GearTraits gear = fighter.Body.Gear;
            string second = fighter.SidearmDrawn == true ? null : gear.Sidearm != weapon.Kind ? gear.Sidearm : gear.Spare;
            string third = string.IsNullOrEmpty(second) && fighter.Mount != null && fighter.SaddleDrawn != true && !string.IsNullOrEmpty(gear.Saddle) && gear.Saddle != weapon.Kind ? gear.Saddle : null;
            string sidearmKind = second ?? third;
            string sidearm = !string.IsNullOrEmpty(sidearmKind) && StyleOf(t, sidearmKind) == null ? Loadout.DrawnStyle(t.Moves, sidearmKind) ?? Hands.StyleForWeapon(t, sidearmKind) : sidearmKind;
            string fallback = StyleOf(t, fighter.Style)?.Fallback;
            // His sword hand gone (maiming.js): nothing to draw into it; he fights with what he has left.
            string next = ArmGone(t, fighter, "r") ? "mix" : !string.IsNullOrEmpty(fallback) && fallback != "mix" ? fallback : sidearm ?? fallback ?? "mix";
            if (next == sidearm && !string.IsNullOrEmpty(second))
            {
                fighter.SidearmDrawn = true;
                fighter.JsSet("sidearmDrawn");
            }
            if (next == sidearm && !string.IsNullOrEmpty(third))
            {
                fighter.SaddleDrawn = true;
                fighter.JsSet("saddleDrawn");
            }
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            if (fighter.State == "down")
            {
                // Down, he draws the next weapon (if any) as he gets up.
                fighter.Style = next;
                fighter.JsSet("style");
                fighter.PendingArm = next;
                fighter.JsSet("pendingArm");
                return;
            }
            // (A sword drawn brings no shield with it: one he has stays on his arm.)
            ArmFighter(t, world.Memo, fighter, next, world.Rng, shield: next != sidearm);
            if (fighter.Weapon != null) Drew(world, fighter, "draws the " + Lower(fighter.Weapon.Spec.Label));
        }

        /// <summary>shakenLoose(world, fighter) (physics.js:728): going down shakes the grip: the weapon, the off blade, the shield may go with the fall.</summary>
        public static void ShakenLoose(World world, Fighter fighter)
        {
            CfgWorld cfg = world.Tables.Config.World;
            // (A weapon on a hose to his back, `tethered`: hanging there, taken up again as he rises.)
            if (Held(fighter.Weapon) && fighter.Weapon.Spec.Tethered != true && world.Rng.Next() < cfg.Weapons.DropOnFall) DropWeapon(world, fighter, "dropped");
            if (Held(fighter.OffWeapon) && world.Rng.Next() < cfg.Weapons.DropOnFall) DropOffWeapon(world, fighter, "dropped");
            if (fighter.Shield != null && world.Rng.Next() < cfg.Shield.DropOnFall) DropShield(world, fighter, "dropped");
        }

        /// <summary>
        /// dropShield(world, fighter, reason, push = [0, 0, 0]) (physics.js:760): the shield leaves his arm, its weight off the arm, and falls (or
        /// flies, wrenched) as a plate of its own; shattered or split, nothing whole is left. <paramref name="push"/> null: [0, 0, 0].
        /// </summary>
        public static void DropShield(World world, Fighter fighter, string reason, double[] push = null)
        {
            push = push ?? new double[] { 0, 0, 0 };
            if (fighter.Shield == null) return;
            Tables t = world.Tables;
            ShieldDisc shield = WeaponPose.ShieldDisc(t, fighter);
            ShieldSpec spec = fighter.Shield.Spec;
            AddParticleMass(fighter, P.LHand, -spec.Mass * 0.6);
            AddParticleMass(fighter, P.LElbow, -spec.Mass * 0.4);
            Rng random = world.Rng;
            if (reason != "shattered" && reason != "split")
            {
                var debris = new Debris
                {
                    Id = world.Debris.Count, Kind = "shield", Shield = fighter.Shield.Kind, Owner = fighter.Id, X = shield.Centre, Plate = true, Wear = fighter.Shield.Wear,
                    V = V3.Add(V3.Add(Fighters.Point(fighter.V, P.LHand), push), new[] { 0, 0.4, 0 }),
                };
                debris.Q = Hands.QuatFromBasis(shield.Across, shield.Up, shield.Normal);
                debris.Spin = Spin(random, 1, 3);
                debris.Radius = Weapons.ShieldReach(spec) ?? double.NaN;
                debris.Axis = new double[] { 0, 0, 1 };
                debris.Half = 0.02;
                debris.Resting = false;
                world.Debris.Add(debris);
            }
            fighter.Shield = null;
            fighter.JsSet("shield");
            world.Events.Add(new SimEvent
            {
                Time = world.Time, Kind = "disarmed", Fighter = fighter.Id, Point = shield.Centre,
                Effects = new List<string> { Lower(spec.Label) + " " + (reason == "wrenched" ? "torn from his arm" : reason == "split" ? "split apart" : "dropped") },
            });
        }

        /// <summary>`[0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (base + random() * range))`: a tumble's spin, two draws an axis.</summary>
        private static double[] Spin(Rng random, double from, double range)
        {
            var spin = new double[3];
            for (int i = 0; i < 3; i++)
            {
                double sign = random.Next() < 0.5 ? -1 : 1;
                spin[i] = sign * (from + random.Next() * range);
            }
            return spin;
        }

        /// <summary>
        /// updatePickup(world, fighter, dt) (physics.js:919): each frame of a pickup; once stooped `pickupSeconds` with the hand within
        /// `pickupReach` of it, the weapon (or the shield) is his: taken up as it was dropped (its make, colour, wear, rounds).
        /// </summary>
        public static void UpdatePickup(World world, Fighter fighter, double dt)
        {
            Pickup pickup = fighter.Pickup;
            if (pickup == null) return;
            Tables t = world.Tables;
            CfgWorldWeapons cfg = t.Config.World.Weapons;
            int index = (int)pickup.Debris;
            Debris debris = pickup.Debris == index && index >= 0 && index < world.Debris.Count ? world.Debris[index] : null;
            pickup.T += dt;
            if (debris == null || debris.Taken == true || fighter.State != "up" || pickup.T > cfg.PickupGiveUp)
            {
                fighter.Pickup = null;
                fighter.JsSet("pickup");
                return;
            }
            double reach = V3.Length(V3.Sub(Fighters.Point(fighter.X, debris.Kind == "shield" ? P.LHand : P.RHand), debris.X));
            if (pickup.T < cfg.PickupSeconds || reach > cfg.PickupReach) return;
            debris.Taken = true;
            fighter.Pickup = null;
            fighter.JsSet("pickup");
            if (debris.Kind == "shield")
            {
                ShieldSpec spec = t.Weapons.Shields[debris.Shield];
                fighter.Shield = new Shield { Kind = debris.Shield, Spec = spec, Strain = null, Wear = debris.Wear };
                fighter.JsSet("shield");
                AddParticleMass(fighter, P.LHand, spec.Mass * 0.6);
                AddParticleMass(fighter, P.LElbow, spec.Mass * 0.4);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "pickup", Fighter = fighter.Id, Effects = new List<string> { "takes up the " + Lower(spec.Label) } });
                if (world.Ear != null) SoundLog.SoundEvent(world, "mech", debris.X, SoundLog.Data(new Sound { Kind = "pickup", State = "open", Id = "debris" + Js.NumberToString(pickup.Debris) }, "at", "kind", "state", "id"));
                return;
            }
            if (Held(fighter.Weapon)) Hands.ReleaseWeapon(world, fighter, "dropped", new double[] { 0, 0, 0 }, fighter.Weapon);
            ArmFighter(t, world.Memo, fighter, Hands.StyleForWeapon(t, debris.Weapon), world.Rng, shield: false, makeGiven: true, make: debris.Make);
            // (A hand lost: a weapon of both hands taken up in the one he has, if he can.)
            FitToHands(world, fighter);
            if (!string.IsNullOrEmpty(debris.Colour) && fighter.Weapon != null)
            {
                fighter.Weapon.Colour = debris.Colour;
                fighter.Weapon.JsSet("colour");
            }
            // Worn as it was dropped: its edge as dull, its shaft as hacked (physics/wear.js).
            if (debris.Wear != null && fighter.Weapon?.Kind == debris.Weapon)
            {
                fighter.Weapon.Wear = debris.Wear;
                fighter.Weapon.JsSet("wear");
            }
            // A gun picked up is as it was dropped: its rounds left, and fired out, empty.
            if (fighter.Weapon?.Spec.Shot != null && debris.Charges.HasValue)
            {
                fighter.Weapon.Charges = debris.Charges;
                fighter.Weapon.JsSet("charges");
            }
            if (fighter.Weapon?.Spec.Shot != null && debris.Loaded == false)
            {
                fighter.Weapon.Loaded = false;
                fighter.Weapon.JsSet("loaded");
                if (fighter.Weapon.Spec.KeepsLoading != true) Ranged.Emptied(world, fighter);
            }
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "pickup", Fighter = fighter.Id, Weapon = debris.Weapon, Effects = new List<string> { "picks up the " + Lower(t.Weapons.Weapons[debris.Weapon].Label) } });
            // Heard: a weapon taken up off the floor.
            if (world.Ear != null) SoundLog.SoundEvent(world, "mech", debris.X, SoundLog.Data(new Sound { Kind = "pickup", State = "open", Id = "debris" + Js.NumberToString(pickup.Debris) }, "at", "kind", "state", "id"));
        }

        /// <summary>chip(world, fighter) (physics.js:1134): a brittle edge (obsidian) loses part of its cut, on armour, a shield or a steel blade.</summary>
        public static void Chip(World world, Fighter fighter) => Chip(world, fighter, fighter.Weapon);

        /// <summary>
        /// PARITY Deviations, FIX-1 Q5 (D39; oracle2 row fix1-q5-chip-blade): the blade that chips is the blade that struck (`weapon`), where the
        /// source chips fighter.weapon whichever of his blades met the steel (an obsidian off-hand blade never chipped). No draw.
        /// </summary>
        public static void Chip(World world, Fighter fighter, Weapon weapon)
        {
            double brittle = weapon?.Spec.Brittle ?? 0;
            if (!(brittle != 0 && !double.IsNaN(brittle))) return;
            weapon.Edge = (weapon.Edge ?? 1) * brittle;
            weapon.JsSet("edge");
            if (weapon.Edge < 0.25 && weapon.Dulled != true)
            {
                weapon.Dulled = true;
                weapon.JsSet("dulled");
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "chipped", Fighter = fighter.Id, Effects = new List<string> { "the obsidian edge is gone" } });
            }
        }

        /// <summary>breakWeapon(world, fighter, weapon, part, reason) (physics.js:1150), `at` left out: at the weapon's tip (`at = weapon.tip`).</summary>
        public static void BreakWeapon(World world, Fighter fighter, Weapon weapon, string part, string reason) => BreakWeapon(world, fighter, weapon, part, reason, (double[])weapon.Tip?.Clone());

        /// <summary>
        /// breakWeapon(world, fighter, weapon, part, reason, at) (physics.js:1150): a weapon breaks in his hands (physics/wear.js): a
        /// `weaponBroke` event, the pieces thrown off as splinters (a shaft's head end and butt; a blade's point end), and it is gone from his
        /// hands as a weapon knocked away is. <paramref name="at"/> null: where it bowed (a shaft halfway along its free wood, a blade a little
        /// below the middle).
        /// </summary>
        public static void BreakWeapon(World world, Fighter fighter, Weapon weapon, string part, string reason, double[] at)
        {
            if (!Held(weapon)) return;
            Tables t = world.Tables;
            WeaponSpec spec = weapon.Spec;
            double length = spec.Length ?? double.NaN;
            double handle = spec.Handle ?? double.NaN;
            double specRadius = spec.Radius ?? double.NaN;
            int main = HandOf(t, weapon.Main);
            double[] hand = Fighters.Point(fighter.X, main);
            double? free = part == "shaft" && weapon.Wear?.Build != null ? Weapons.FreeShaft(spec, weapon.Wear.Build) : null;
            bool freeTruthy = free.HasValue && free.Value != 0 && !double.IsNaN(free.Value);
            double along = Js.Max(0.1, Js.Min(length - 0.05, at != null ? V3.Dot(V3.Sub(at, hand), weapon.Dir) : freeTruthy ? free.Value / 2 : length * 0.6));
            bool wood = part == "shaft";
            double radius = wood ? Js.Min(specRadius, weapon.Wear?.Build?.ShaftRadius ?? specRadius) : Js.Min(specRadius, 0.012);
            double[] tossed = Fighters.Point(fighter.V, main);
            Rng random = world.Rng;
            void Piece(double from, double to, double[] kick)
            {
                var debris = new Debris
                {
                    Id = world.Debris.Count, Kind = "splinter", Wood = wood, Owner = fighter.Id, X = V3.Add(hand, V3.Scale(weapon.Dir, (from + to) / 2)),
                    V = V3.Add(tossed, new[] { kick[0], 1 + kick[1], kick[2] }), Q = WeaponPose.QuatFromTo(new double[] { 0, 1, 0 }, weapon.Dir),
                };
                debris.Spin = Spin(random, 4, 6);
                debris.Radius = radius;
                debris.Axis = new double[] { 0, 1, 0 };
                debris.Half = Js.Max(0.03, (to - from) / 2);
                debris.Resting = false;
                world.Debris.Add(debris);
            }
            double k0 = random.Next() - 0.5;
            double k2 = random.Next() - 0.5;
            Piece(along, length, new[] { k0, 0.5, k2 });
            if (wood)
            {
                double w0 = (random.Next() - 0.5) * 0.5;
                double w2 = (random.Next() - 0.5) * 0.5;
                Piece(-handle, along, new[] { w0, 0, w2 });
            }
            bool off = weapon == fighter.OffWeapon;
            var broke = new SimEvent
            {
                Time = world.Time, Kind = "weaponBroke", Fighter = fighter.Id, Weapon = weapon.Kind, Part = part, Reason = reason, Off = off ? true : (bool?)null,
                Point = V3.Add(hand, V3.Scale(weapon.Dir, along)), Effects = new List<string> { "the " + Lower(spec.Label) + "'s " + part + " " + reason },
            };
            // The literal's keys, `off` among them holding undefined unless it is the off hand's blade (`off: off || undefined`).
            broke.JsKeysFrom("time", "kind", "fighter", "weapon", "part", "reason", "off", "point", "effects");
            if (!off) broke.JsSetUndefined("off");
            world.Events.Add(broke);
            if (off) DropOffWeapon(world, fighter, "broken");
            else DropWeapon(world, fighter, "broken");
        }

        /// <summary>
        /// breakShield(world, fighter) (physics.js:1176): a shield's board splits apart on his arm (physics/wear.js): a `shieldBroke` event, its
        /// halves thrown off (two board splinters, each as tall as the shield and half as wide), the shield gone (dropShield 'split').
        /// (Until 12-20 a census gap that threw: any shield hacked apart ended the fight.)
        /// </summary>
        public static void BreakShield(World world, Fighter fighter)
        {
            if (fighter.Shield == null) return;
            ShieldDisc shield = WeaponPose.ShieldDisc(world.Tables, fighter);
            ShieldSpec spec = fighter.Shield.Spec;
            Rng random = world.Rng;
            // Each half: as tall as the shield, half as wide.
            double half = Weapons.ShieldReach(spec) ?? double.NaN;
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? -1 : 1;
                double[] hand = Fighters.Point(fighter.V, P.LHand);
                var debris = new Debris
                {
                    Id = world.Debris.Count, Kind = "splinter", Wood = true, Board = true, Owner = fighter.Id,
                    X = V3.Add(shield.Centre, V3.Scale(shield.Across, side * half * 0.5)),
                    V = V3.Add(hand, new[] { side * shield.Across[0] * 1.2, 0.8, side * shield.Across[2] * 1.2 }),
                    Q = Hands.QuatFromBasis(shield.Across, shield.Up, shield.Normal),
                };
                debris.Spin = Spin(random, 2, 4);
                debris.Radius = 0.02;
                debris.Axis = new double[] { 0, 1, 0 };
                debris.Half = half;
                debris.Resting = false;
                debris.Width = half;
                world.Debris.Add(debris);
            }
            var broke = new SimEvent
            {
                Time = world.Time, Kind = "shieldBroke", Fighter = fighter.Id, Shield = fighter.Shield.Kind, Reason = "split", Blows = fighter.Shield.Wear?.Blows,
                Point = shield.Centre, Effects = new List<string> { "the " + Lower(spec.Label) + " splits apart" },
            };
            // The literal's keys, `blows` among them (undefined for a shield with no wear yet).
            broke.JsKeysFrom("time", "kind", "fighter", "shield", "reason", "blows", "point", "effects");
            if (broke.Blows == null) broke.JsSetUndefined("blows");
            world.Events.Add(broke);
            DropShield(world, fighter, "split");
        }

        /// <summary>
        /// gripLoad(fighter, weapon, along) (physics.js:1199): how hard a knock on a held weapon at <paramref name="along"/> m from the main hand
        /// bears on the grip, against a knock on a one-hand sword met mid-blade (BLADES.gripLever).
        /// </summary>
        private static double GripLoad(Tables t, Fighter fighter, Weapon weapon, double along)
        {
            BladesGripLever lever = t.Weapons.Blades.GripLever;
            double palm = lever.Palm;
            double reference = lever.Reference;
            double[] force = fighter.Body.StrikeForce;
            double mainForce = force[HandOf(t, weapon.Main)];
            double oneHand = (0.5 + reference / palm) / (mainForce / 2);
            if (!weapon.TwoHanded) return (0.5 + System.Math.Abs(along) / palm) / (mainForce / 2) / oneHand;
            double off = V3.Dot(V3.Sub(Fighters.Point(fighter.X, HandOf(t, weapon.Off)), Fighters.Point(fighter.X, HandOf(t, weapon.Main))), weapon.Dir);
            double span = Js.Max(palm, System.Math.Abs(off));
            double middle = off / 2;
            // (The hand on the knock's side of the middle takes the push and the twist together.)
            string nearer = (along - middle) * off > 0 ? weapon.Off : weapon.Main;
            return (0.5 + System.Math.Abs(along - middle) / span) / force[HandOf(t, nearer)] / oneHand;
        }

        /// <summary>
        /// strainGrip(world, fighter, impulse, push = [0, 0, 0], weapon = fighter.weapon, along = null) (physics.js:1213): a blow jars the grip;
        /// strained past what the hand can hold, the weapon goes (a tethered one swings on its hose and is his again). <paramref name="push"/>
        /// null: [0, 0, 0]; <paramref name="weaponGiven"/> false: the source's default, his weapon; <paramref name="along"/> null: met nowhere
        /// along it (the lever 1).
        /// </summary>
        public static void StrainGrip(World world, Fighter fighter, double impulse, double[] push = null, Weapon weapon = null, double? along = null, bool weaponGiven = false)
        {
            push = push ?? new double[] { 0, 0, 0 };
            if (!weaponGiven && weapon == null) weapon = fighter.Weapon;
            if (!Held(weapon) || impulse <= 0) return;
            Tables t = world.Tables;
            BladesTable blades = t.Weapons.Blades;
            // A long lever off the hands is easier to tear away (`grip` < 1); the weapon's own mass soaks its share (BLADES.gripHold).
            LimbKg limbs = fighter.Body.LimbKg;
            double hands = blades.GripHold * (ArmKg(limbs, weapon.Main) + (weapon.TwoHanded ? ArmKg(limbs, weapon.Off) : 0));
            double handShare = hands / (hands + (weapon.Spec.Mass ?? 0));
            double lever = along == null ? 1 : GripLoad(t, fighter, weapon, along.Value);
            weapon.Strain += impulse * handShare * lever / (blades.GripImpulsePerNewton * (weapon.Spec.Grip ?? 1) * fighter.Body.StrikeForce[HandOf(t, weapon.Main)]);
            weapon.JsSet("strain");
            if (weapon.Strain < 1) return;
            // Torn from his hands, a weapon on a hose to his back (`tethered`) is not knocked away: it swings on the hose and he has it again.
            if (weapon.Spec.Tethered == true)
            {
                weapon.Strain = 0;
                weapon.JsSet("strain");
                return;
            }
            if (weapon == fighter.OffWeapon) DropOffWeapon(world, fighter, "disarmed", push);
            else DropWeapon(world, fighter, "disarmed", push);
        }

        /// <summary>`limbs[`${side}Arm`]` (an unknown side: undefined, NaN in the sum).</summary>
        private static double ArmKg(LimbKg limbs, string side) => side == "l" ? limbs.LArm : side == "r" ? limbs.RArm : double.NaN;

        /// <summary>A `drew` event: `{ time, kind: 'drew', fighter, weapon, effects: [effect] }`, the weapon his in hand unless named.</summary>
        private static void Drew(World world, Fighter fighter, string effect, string weapon = null) =>
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = weapon ?? fighter.Weapon.Kind, Effects = new List<string> { effect } });
    }
}
