using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/ballistics.test.js, the assertions that call ballistics.js alone, with the same numbers and tolerances. The weapons' own projectiles (GUN, MATCHLOCK, THREE_EYED, RIFLE:
    /// weapons.js, not ported) are the ones the golden script read from the live module (leafmaths.json, ballistics.projectiles, `export:NAME`): read by name, not typed.
    /// Partial ports (the assertions that need no other module): 'every round loses energy with distance' keeps the energies falling, the three-eyed gun's half of the matchlock's
    /// and Song Yingchang's 80 paces (`kept(...)`, which divides by the weapon's `energy` field of weapons.js, is deferred); 'held over for the drop' keeps the rifle-against-
    /// matchlock holdover and the judged share (the flight itself is ranged.js gunFlight).
    /// Deferred (they need physics.js createWorld/advance, ai.js, cast.js, ranged.js arrowProjectile/gunFlight/heldOver, weapons.js ARROW/CROSSBOW/WEAPONS): `a matchlock at 60 m: held over, a
    /// steady master hits the man`, `arrows lose energy to the air as they fly`, `an arrow lobbed over a man before him`.
    /// </summary>
    public class BallisticsTests
    {
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static BallisticsSpec B => Loaded.Ballistics;
        private static readonly DataNode Named = SimFiles.Golden("leafmaths")["ballistics"]["projectiles"];

        private static Projectile Weapon(string name)
        {
            for (int i = 0; i < Named.Count; i++) if (Named[i]["name"].Text() == name) return LeafMathsGoldenTests.ProjectileOf(Named[i]["projectile"]);
            throw new ArgumentException("no projectile " + name + " in the golden file");
        }

        [Test]
        public void WithCarriesTheBallisticsTablesItDoesNotRebuildThem()
        {
            Tables other = Loaded.With(Loaded.Config.Clone());
            Assert.That(other.Ballistics, Is.SameAs(Loaded.Ballistics));
            Assert.That(other.BallGun, Is.SameAs(Loaded.BallGun));
        }

        [Test]
        public void ARoundBallShedsAbout25MetresPerSecondAMetreFrom450AsTheGrazArmouryMeasuredItsGunsBalls()
        {
            var ball = new Projectile { Kg = 0.025, Velocity = 454, Curve = "sphere" };
            double lost = (ball.Velocity - Ballistics.AtRange(B, ball, 24).Speed) / 24;
            Assert.That(lost > 1.8 && lost < 3, Is.True, Js.ToFixed(lost, 2) + " m/s per m");
            // (A constant Cd of 0.47, the slow sphere's, would give half of it: the drag rises through the speed of sound.)
            Assert.That(Ballistics.DragRate(B, ball, 450) > 1.8 * Ballistics.DragRate(B, ball, 150), Is.True);
        }

        [Test]
        public void EveryRoundLosesEnergyWithDistanceTheThreeEyedGunHasLeast()
        {
            foreach (string name in new[] { "export:GUN", "export:MATCHLOCK", "export:THREE_EYED", "export:RIFLE" })
            {
                Projectile p = Weapon(name);
                var energies = new double[4];
                double[] distances = { 0, 30, 60, 120 };
                for (int i = 0; i < 4; i++) energies[i] = Ballistics.AtRange(B, p, distances[i]).Joules;
                for (int k = 1; k < energies.Length; k += 1) Assert.That(energies[k] < energies[k - 1], Is.True, name + " " + string.Join(" > ", energies));
            }
            Projectile three = Weapon("export:THREE_EYED");
            Projectile matchlock = Weapon("export:MATCHLOCK");
            foreach (double d in new double[] { 0, 50, 120 }) Assert.That(Ballistics.AtRange(B, three, d).Joules < Ballistics.AtRange(B, matchlock, d).Joules / 2, Is.True);
            // Song Yingchang's 80 paces (~120 m): the teppo's ball still has a third of its muzzle energy, ~340 J, at ~230 m/s.
            RangeRow song = Ballistics.AtRange(B, matchlock, 120);
            Assert.That(song.Joules > 280 && song.Joules < 400 && song.Speed > 200, Is.True, Js.ToFixed(song.Joules, 0) + " J at " + Js.ToFixed(song.Speed, 0) + " m/s");
        }

        [Test]
        public void ARifleHardlyNeedsHoldoverAndANoviceJudgesADistanceShort()
        {
            Assert.That(Ballistics.Holdover(B, Weapon("export:RIFLE"), 100) < Ballistics.Holdover(B, Weapon("export:MATCHLOCK"), 100) / 4, Is.True, "a rifle hardly needs it");
            // A novice judges a distance short (and so holds over too little); a master, true.
            Assert.That(Ballistics.JudgedShare(B, 0) < 0.9 && Ballistics.JudgedShare(B, 1) == 1, Is.True);
        }

        [Test]
        public void TheRangeTableIsTheFlightSpeedFallsAndDropGrowsMetreByMetre()
        {
            RangeTable table = Ballistics.RangeTableOf(B, Weapon("export:MATCHLOCK"));
            foreach (int d in new[] { 10, 50, 100, 150 }) Assert.That(table.Speed[d] < table.Speed[d - 1] && table.Drop[d] > table.Drop[d - 1], Is.True, "metre " + d);
        }
    }
}
