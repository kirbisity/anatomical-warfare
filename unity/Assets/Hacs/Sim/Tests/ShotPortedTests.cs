using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5c: the source's tests of the shot modules that run without a world (createWorld, advance: C7.1, C6b), with the same numbers
    /// and tolerances. test/suppression.test.js 'what passes'; test/beltpistol.test.js the wheellock pistol's two; test/reload.test.js
    /// 'each gun is loaded its own way' and 'the magazine change'; test/ballistics.test.js 'held over for the drop' (its flight: gunFlight and
    /// heldOver; its holdover and judged share are BallisticsTests') and 'arrows lose energy to the air'.
    /// Deferred, each needing a world made and stepped: the rest of suppression (every one builds its field with createWorld and advance;
    /// the functions they call are checked on probe-record fighters by ShotSuppressionGoldenTests), beltpistol, reload, ballistics, and every test of ammo,
    /// arrowpath, artillery (cover.js), bowcast ('an arrow knocks a man'), fieldworks (missileInHorse), horsepeoples, lastgate, levelplayer,
    /// matchlock, optimal, pikeshot, robodogs, throwable, whip, weapons ('the retiarius throws his net').
    /// </summary>
    public class ShotPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static WeaponSpec Spec(string kind) => T.Weapons.Weapons[kind];

        /// <summary>A table projectile as ballistics flies it (ranged.js: the source hands the table's own object to ballistics.js).</summary>
        private static Projectile Flown(WeaponShot shot) => Ranged.TableProjectile(T, new ShotMemo(), shot);

        // ---- test/suppression.test.js ----

        [Test]
        public void WhatPassesABallCracksAndWeighsMostAnArrowUnderAFiftiethTheWeightFallsOffWithin16Metres()
        {
            WeaponShot matchlock = T.Weapons.Matchlock;
            WeaponShot flintlock = T.Weapons.Flintlock;
            double ball = Suppression.PassWeight(T, matchlock.Projectile.Velocity, matchlock.Energy.Value);
            double musket = Suppression.PassWeight(T, flintlock.Projectile.Velocity, flintlock.Energy.Value);
            double pistol = Suppression.PassWeight(T, T.Weapons.Gun.Projectile.Velocity, T.Weapons.Gun.Energy);
            double arrow = Suppression.PassWeight(T, 55, 100);
            Assert.That(ball > musket && ball > pistol, Is.True, Js.NumberToString(ball) + " " + Js.NumberToString(musket) + " " + Js.NumberToString(pistol));
            Assert.That(arrow < ball / 50, Is.True, "an arrow " + Js.NumberToString(arrow));
            Assert.That(Suppression.PassFalloff(T, 0.1), Is.EqualTo(1));
            Assert.That(Suppression.PassFalloff(T, T.Shot.NearMiss.Reach), Is.EqualTo(0));
            Assert.That(Suppression.PassFalloff(T, 0.6) > Suppression.PassFalloff(T, 1.0) && Suppression.PassFalloff(T, 1.0) > Suppression.PassFalloff(T, 1.4), Is.True);
        }

        // ---- test/beltpistol.test.js ----

        private static double EnergyAt(double m)
        {
            WeaponShot pistol = T.Weapons.WheellockPistol;
            double speed = Ballistics.AtRange(T.Ballistics, Flown(pistol), m).Speed;
            return 0.5 * pistol.Projectile.Kg * speed * speed;
        }

        [Test]
        public void WheellockPistolAbout15GramsAt250To350OneChargeFiredOnceCarriedAtTheBelt()
        {
            WeaponSpec spec = Spec("wheellockPistol");
            Assert.That(spec.Belt == true && spec.FiresOnce == true && spec.Ranged == true, Is.True);
            Assert.That(spec.Shot.Ammo, Is.EqualTo(1));
            WeaponShot pistol = T.Weapons.WheellockPistol;
            Assert.That(pistol.Projectile.Velocity >= 250 && pistol.Projectile.Velocity <= 350, Is.True);
            Assert.That(pistol.Energy > 600 && pistol.Energy < 900, Is.True);
        }

        [Test]
        public void WheellockPistolThroughAKnightsPistolProofHarnessAtPointBlankNotAtRange()
        {
            Assert.That(EnergyAt(T.Weapons.BeltPistol.FireAt) > 650, Is.True, "at its firing distance the ball has more than the harness is proof to");
            Assert.That(EnergyAt(30) < 650, Is.True, "thirty metres off it is turned");
            Assert.That(EnergyAt(T.Weapons.BeltPistol.FireAt) < 900, Is.True, "a coat proof to 900 J (the Ming elite) turns it even close");
        }

        // ---- test/reload.test.js ----

        [Test]
        public void EachGunIsLoadedItsOwnWay()
        {
            // `Object.fromEntries(Object.entries(WEAPONS).filter(([, spec]) => spec.shot).map(([kind, spec]) => [kind, reloadKind(spec.shot)]))`
            var kinds = new OrderedMap<string, string>();
            TableMap<WeaponSpec> weapons = T.Weapons.Weapons;
            for (int i = 0; i < weapons.Count; i++)
                if (weapons.ValueAt(i).Shot != null) kinds[weapons.KeyAt(i)] = Ranged.ReloadKind(weapons.ValueAt(i).Shot);
            Assert.That(kinds["rifle"], Is.EqualTo("magazine"));
            Assert.That(kinds["shotgun"], Is.EqualTo("tube"));
            Assert.That(kinds["matchlock"], Is.EqualTo("muzzle"));
            Assert.That(kinds["threeEyed"], Is.EqualTo("muzzle"));
            Assert.That(kinds["crossbow"], Is.EqualTo("span"));
            Assert.That(kinds["nu"], Is.EqualTo("span"));
            Assert.That(kinds["adams"], Is.EqualTo("cylinder"));
            Assert.That(Ranged.ReloadKind(null), Is.Null, "no shot, nothing to load");
        }

        [Test]
        public void TheMagazineChangeTheEmptyDropsTheHandGoesToThePouchAndBackAFreshOneInBetween()
        {
            StagedLoad change = T.Shot.MagazineChange;
            const double H = 1.8;
            double[] hand = { change.Hand[0] * H, change.Hand[1] * H, change.Hand[2] * H };
            double[] dir = change.Dir;
            double[] atPouch = Ranged.LoadStop(change, change.Take, hand, dir, 1, H);
            double[] pouch = { change.Pouch[0] * H, change.Pouch[1] * H, change.Pouch[2] * H };
            Assert.That(JsMath.Hypot(atPouch[0] - pouch[0], atPouch[1] - pouch[1], atPouch[2] - pouch[2]) < 1e-9, Is.True, "at the pouch as it takes the fresh one");
            double[] rightPouch = Ranged.LoadStop(change, change.Take, hand, dir, -1, H);
            Assert.That(rightPouch[2] < 0 && atPouch[2] > 0, Is.True, "the pouch is on the support hand's side");
            double[] seated = Ranged.LoadStop(change, change.Seat, hand, dir, 1, H);
            Assert.That(seated[1] < hand[1], Is.True, "the well is under the gun");

            WeaponShot rifle = Spec("rifle").Shot;
            var fighter = new Fighter { Reloading = true };
            ReloadPropsResult At(double share) => Ranged.ReloadProps(T, fighter, new Weapon { Spec = Spec("rifle"), Loaded = false, Reloaded = share * rifle.ReloadSeconds });
            Assert.That(new object[] { At(0).OnGun, At(0).InHand, At(0).DropAge }, Is.EqualTo(new object[] { true, false, null }), "at first, the empty still in");
            Assert.That(new[] { At(0.2).OnGun, At(0.2).InHand }, Is.EqualTo(new[] { false, false }), "dropped; the hand on its way to the pouch");
            Assert.That(At(0.2).DropAge > 0, Is.True);
            Assert.That(new[] { At(0.5).OnGun, At(0.5).InHand }, Is.EqualTo(new[] { false, true }), "the fresh one in the hand");
            Assert.That(new[] { At(0.9).OnGun, At(0.9).InHand }, Is.EqualTo(new[] { true, false }), "seated");
            Assert.That(Ranged.ReloadProps(T, new Fighter { Reloading = false }, new Weapon { Spec = Spec("rifle"), Loaded = false, Reloaded = 0 }), Is.Null, "not reloading, nothing to draw");
            Assert.That(Ranged.ReloadProps(T, fighter, new Weapon { Spec = Spec("matchlock"), Loaded = false, Reloaded = 1 }), Is.Null, "a matchlock has no magazine");
            // A shotgun: a shell in the hand from the belt to the port, for each round.
            WeaponShot shotgun = Spec("shotgun").Shot;
            double perShell = shotgun.ReloadSeconds / shotgun.Rounds.Value;
            ReloadPropsResult Shell(double share) => Ranged.ReloadProps(T, fighter, new Weapon { Spec = Spec("shotgun"), Loaded = false, Reloaded = 2 * perShell + share * perShell });
            Assert.That(Shell(0.2).InHand, Is.EqualTo(true));
            Assert.That(Shell(T.Shot.TubeLoad.Pushed + 0.1).InHand, Is.EqualTo(false), "pushed into the tube");
        }

        // ---- test/ballistics.test.js ----

        [Test]
        public void HeldOverForTheDropAtTheDistanceTheBallComesDownOnTheMarkLaidOnTheLineItFallsShort()
        {
            double[] muzzle = { 0, 1.4, 0 };
            Projectile matchlock = Flown(T.Weapons.Matchlock);
            double HeightAt(double[] dir, double x)
            {
                // `gunFlight({ arena: null }, ...).find((c) => c.to[0] >= x)`
                List<FlightChord> chords = Ranged.GunFlight(T, null, matchlock, muzzle, dir);
                FlightChord chord = null;
                for (int i = 0; i < chords.Count && chord == null; i++) if (chords[i].To[0] >= x) chord = chords[i];
                double s = (x - chord.From[0]) / (chord.To[0] - chord.From[0]);
                return chord.From[1] + (chord.To[1] - chord.From[1]) * s;
            }
            double[] level = { 1, 0, 0 };
            Assert.That(HeightAt(level, 100) < muzzle[1] - 0.4, Is.True, "a level shot falls ~half a metre by 100 m");
            Assert.That(Math.Abs(HeightAt(Ranged.HeldOver(T, level, matchlock, 100), 100) - muzzle[1]) < 0.05, Is.True, "held over, it is on the mark");
            // (The holdover of a rifle against a matchlock's and the judged share: BallisticsTests.ARifleHardlyNeedsHoldoverAndANoviceJudgesADistanceShort.)
        }

        [Test]
        public void ArrowsLoseEnergyToTheAirAsTheyFlyALightArrowFasterABoltAndAHeavyWarArrowLeast()
        {
            var memo = new ShotMemo();
            ArrowProjectile war = Ranged.ArrowProjectileOf(T, memo, Spec("longbow"));
            // (A light arrow: the steppe bow's 65 g.)
            ArrowProjectile light = Ranged.ArrowProjectileOf(T, memo, Spec("compositeBow"));
            ArrowProjectile bolt = Ranged.ArrowProjectileOf(T, memo, null, T.Weapons.Crossbow);
            Assert.That(war.Kg > 0.06 && war.Kg < 0.1, Is.True, "war arrow " + Js.NumberToString(Js.Round(war.Kg * 1000)) + " g");
            Assert.That(light.Kg < war.Kg, Is.True, "the steppe arrow is the lighter");
            double Share(ArrowProjectile projectile, double d) => JsMath.Exp(-2 * Ballistics.DragRate(T.Ballistics, Ranged.ArrowFlight(memo, projectile), projectile.Velocity) * d);
            Assert.That(Share(light, 60) < Share(war, 60) && Share(light, 60) < Share(bolt, 60), Is.True);
            Assert.That(Math.Abs(Share(war, 60) - Share(bolt, 60)) < 0.02, Is.True);
            Assert.That(Share(war, 60) > 0.7 && Share(war, 60) < 0.92, Is.True, "a war arrow keeps " + Js.ToFixed(Share(war, 60), 2) + " of its energy over 60 m");
        }
    }
}
