// src/physics/beltpistol.js (slice C7.5c): a pistol carried at the belt (a weapon with `belt`: WEAPONS.wheellockPistol), drawn with the free
// hand at a heavily armoured man about to close, fired once (Ranged.Fire takes it as a second gun) and let fall. stepPistol is physics.js
// updateTimers's (:6383, C7.3a calls it). fighter.beltPistol `{ kind, left, fired?, restUntil? }` and fighter.pistolling `{ kind, hand,
// target, t, ready, haft, firedAt, dropped, dir }` are the census's BeltPistol and Pistolling (E4a). DRAWN_FROM and POINTED are
// world.Tables.Shot's.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using static Hacs.Sim.Physics.ShotJs;

namespace Hacs.Sim.Physics
{
    public static class BeltPistolFns
    {
        /// <summary>What a man carries at his belt (gear.pistol, outfits.js gearTraits): `{ kind, left }`, or undefined.</summary>
        public static BeltPistol CarriedPistol(Tables t, GearTraits gear)
        {
            string kind = gear?.Pistol;
            WeaponSpec spec = kind != null ? t.Weapons.Weapons[kind] : null;
            return spec?.Belt == true ? new BeltPistol { Kind = kind, Left = 1 } : null;
        }

        /// <summary>Whether a man is heavily armoured: his kit as worn is plated, and holds at least BELT_PISTOL.trunk of a ball over the trunk.</summary>
        public static bool HeavyArmour(World world, Fighter man)
        {
            Tables t = world.Tables;
            string kind = Outfits.OutfitOf(t, world.Memo, ShotPending.OutfitInputs(man.Body.Inputs)).Kind;
            OutfitSpec outfit = kind != null ? t.Outfits.Outfits[kind] : null;
            OutfitProtectionBullet bullet = man.Body.Gear.Protection?.Bullet;
            return outfit?.Plated == true && (bullet != null ? bullet.Torso : 0) >= t.Weapons.BeltPistol.Trunk;
        }

        /// <summary>The hand he would draw it with: the off hand of a weapon held, his right if he holds none; null if no hand is free.</summary>
        public static string PistolHand(Fighter fighter)
        {
            if (fighter.Shield != null || (fighter.OffWeapon != null && fighter.OffWeapon.Held)) return null;
            Weapon weapon = fighter.Weapon;
            if (weapon != null && weapon.Held && weapon.Spec.Mounted == true) return null;
            // In the saddle only beside a one-handed weapon (or none): the reins hand takes it.
            if (fighter.Mount != null && weapon != null && weapon.Held && (weapon.TwoHanded || weapon.Spec.SaddleOnly == true)) return null;
            return weapon != null && weapon.Held ? weapon.Off ?? "l" : "r";
        }

        // The middle of a man's trunk, where the ball is pointed.
        private static double[] ChestOf(Fighter man) => V3.Lerp(ShotPending.Point(man.X, P.Pelvis), ShotPending.Point(man.X, P.Neck), 0.6);

        private static double ApartOf(Fighter a, Fighter b) => JsMath.Hypot(b.X[P.Pelvis * 3] - a.X[P.Pelvis * 3], b.X[P.Pelvis * 3 + 2] - a.X[P.Pelvis * 3 + 2]);

        /// <summary>Whether he would draw his pistol on `opponent` now (see the head of beltpistol.js).</summary>
        public static bool PistolChoice(World world, Fighter fighter, Fighter opponent)
        {
            BeltPistolTable spec = world.Tables.Weapons.BeltPistol;
            if (!(fighter.BeltPistol?.Left > 0) || fighter.Pistolling != null || opponent == null || opponent.State != "up" || world.Time < (fighter.BeltPistol.RestUntil ?? 0)) return false;
            if (fighter.State != "up" || fighter.Punch != null || fighter.Clinch != null || fighter.Crawling == true || fighter.Netted != null || fighter.Pain != null || fighter.Throwing != null || fighter.Pickup != null
                || fighter.Reloading == true || fighter.Finisher != null || fighter.Panicked == true) return false;
            if (fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Spec.Ranged == true) return false;
            if (PistolHand(fighter) == null || !HeavyArmour(world, opponent)) return false;
            double apart = ApartOf(fighter, opponent);
            if (apart < spec.From || apart > spec.LookFrom) return false;
            // A long weapon still keeping him out (his point past the pistol's range, he not yet inside where its head begins): no draw.
            WeaponSpec held = fighter.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec : null;
            if (held != null && U(held.Length) > spec.FireAt && apart > U(held.StrikeFrom)) return false;
            // Before him (within ~60° of his facing).
            double[] local = ShotPending.ToLocal(fighter, ShotPending.Point(opponent.X, P.Pelvis));
            return local[0] > 0 && Math.Abs(local[2]) < local[0] * 1.8;
        }

        /// <summary>Draw it at `opponent`. Returns whether he did.</summary>
        public static bool StartPistol(World world, Fighter fighter, Fighter opponent)
        {
            Tables t = world.Tables;
            BeltPistolTable spec = t.Weapons.BeltPistol;
            string hand = PistolHand(fighter);
            if (hand == null) return false;
            bool haft = fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.TwoHanded;
            fighter.Pistolling = new Pistolling { Kind = fighter.BeltPistol.Kind, Hand = hand, Target = opponent.Id, T = 0, Ready = spec.Draw + (haft ? spec.FreeHaft : 0), Haft = haft, FiredAt = null, Dropped = false };
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "drew", Fighter = fighter.Id, Weapon = fighter.BeltPistol.Kind, Effects = new List<string> { "draws the " + t.Weapons.Weapons[fighter.BeltPistol.Kind].Label.ToLowerInvariant() } });
            return true;
        }

        /// <summary>
        /// The pistol of `kind` in his `hand` fired at `target`'s chest (Ranged.Fire takes it as a second gun: not his own weapon). Returns whether
        /// the charge was spent (fired, or a flash in the pan); false when a comrade on the line held it.
        /// </summary>
        public static bool PistolShot(World world, Fighter fighter, string hand, string kind, Fighter target)
        {
            double[] at = ChestOf(target);
            double[] from = ShotPending.Point(fighter.X, Hand(hand));
            var pistol = new Weapon { Kind = kind, Spec = world.Tables.Weapons.Weapons[kind], Held = true, Main = hand, Off = hand == "l" ? "r" : "l", Dir = V3.Normalize(V3.Sub(at, from)), Loaded = true, Charges = 1, Make = null };
            Ranged.Fire(world, fighter, pistol, at, target.Id);
            return !pistol.Loaded;
        }

        // It leaves his hand: a loose thing on the ground (spent), as a weapon let fall does.
        private static void LetFall(World world, Fighter fighter, Pistolling pistolling)
        {
            pistolling.Dropped = true;
            fighter.BeltPistol.Left = 0;
            string kind = pistolling.Kind;
            string side = pistolling.Hand;
            WeaponSpec spec = world.Tables.Weapons.Weapons[kind];
            double[] hand = ShotPending.Point(fighter.X, Hand(side));
            world.Debris.Add(new Debris
            {
                Id = world.Debris.Count, Kind = "weapon", Weapon = kind, Owner = fighter.Id, X = hand, Loaded = false, Charges = 0, Make = null,
                V = V3.Add(ShotPending.Point(fighter.V, Hand(side)), new[] { 0, 0.5, 0 }), Q = new double[] { 0, 0, 0, 1 }, Spin = new double[] { 2, 3, 1 }, Radius = U(spec.Radius) * 1.6,
                Axis = new double[] { 0, 1, 0 }, Half = (U(spec.Length) + U(spec.Handle)) / 2, Resting = false,
            });
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "disarmed", Fighter = fighter.Id, Weapon = kind, Point = hand, Effects = new List<string> { spec.Label + " let fall" } });
        }

        /// <summary>The pistol drawn, each step (see the head of beltpistol.js). (physics.js updateTimers calls it: C7.3a.)</summary>
        public static void StepPistol(World world, Fighter fighter, double dt)
        {
            BeltPistolTable spec = world.Tables.Weapons.BeltPistol;
            Pistolling pistolling = fighter.Pistolling;
            pistolling.T += dt;
            // Down, held, netted: it falls from his hand (unfired, it is lost with him).
            if (fighter.State != "up" || fighter.Netted != null || fighter.Pain != null || fighter.Crawling == true || fighter.Clinch != null)
            {
                if (!pistolling.Dropped) LetFall(world, fighter, pistolling);
                fighter.Pistolling = null;
                fighter.JsSet("pistolling");
                return;
            }
            // Which way the pistol in his hand points (its drawing, weaponview.js): down at his side as it comes out, up at the man's chest as it is raised.
            double t = pistolling.T;
            double ready = pistolling.Ready;
            string side = pistolling.Hand;
            Fighter aimed = FighterAt(world, pistolling.Target);
            double[] from = ShotPending.Point(fighter.X, Hand(side));
            double[] aim = aimed != null ? V3.Normalize(V3.Sub(ChestOf(aimed), from)) : new[] { JsMath.Cos(fighter.Yaw), 0, -JsMath.Sin(fighter.Yaw) };
            double raised = pistolling.Dropped ? 0 : Js.Min(1, t / Js.Max(0.05, ready));
            pistolling.Dir = V3.Normalize(V3.Lerp(new[] { aim[0] * 0.3, -1, aim[2] * 0.3 }, aim, raised));
            if (pistolling.FiredAt == null)
            {
                if (t < ready) return;
                Fighter target = FighterAt(world, pistolling.Target);
                double apart = target != null ? ApartOf(fighter, target) : double.PositiveInfinity;
                if (target != null && target.State == "up" && apart <= spec.FireAt)
                {
                    double[] local = ShotPending.ToLocal(fighter, ShotPending.Point(target.X, P.Pelvis));
                    if (local[0] > 0)
                    {
                        if (PistolShot(world, fighter, side, pistolling.Kind, target))
                        {
                            pistolling.FiredAt = pistolling.T;
                            fighter.BeltPistol.Fired = (fighter.BeltPistol.Fired ?? 0) + 1;
                        }
                    }
                }
                // Not come on (or gone down) in the time he holds it up: back in the belt, unfired.
                if (pistolling.FiredAt == null && (pistolling.T > ready + spec.Hold || target == null || target.State == "out"))
                {
                    fighter.Pistolling = null;
                    fighter.JsSet("pistolling");
                    fighter.BeltPistol.RestUntil = world.Time + spec.Rest;
                }
                return;
            }
            double since = pistolling.T - pistolling.FiredAt.Value;
            if (!pistolling.Dropped && since >= spec.LetFall) LetFall(world, fighter, pistolling);
            if (since >= spec.LetFall + (pistolling.Haft ? spec.Regrip : 0)) { fighter.Pistolling = null; fighter.JsSet("pistolling"); }
        }

        /// <summary>The drawing arm: from the belt to pointed out at him, held there for the shot, and down as it is let fall.</summary>
        public static void PistolPose(Tables t, Fighter fighter, Intent intent)
        {
            Pistolling pistolling = fighter.Pistolling;
            double H = U(fighter.Body.HeightM);
            string side = pistolling.Hand;
            double sign = side == "l" ? 1 : -1;
            double up = pistolling.Dropped ? 0 : Js.Min(1, pistolling.T / Js.Max(0.05, pistolling.Ready));
            double ease = up * up * (3 - 2 * up);
            double[] hand = V3.Lerp(t.Shot.DrawnFrom, t.Shot.Pointed, ease);
            double[] place = { hand[0] * H, hand[1] * H, hand[2] * H * sign };
            if (side == "l") intent.LHand = place;
            else if (side == "r") intent.RHand = place;
            else throw new InvalidOperationException("intent." + (side ?? "undefined") + "Hand is no field of the intent");
            intent.JsSet(side + "Hand");
            intent.TwoHanded = false;
        }
    }
}
