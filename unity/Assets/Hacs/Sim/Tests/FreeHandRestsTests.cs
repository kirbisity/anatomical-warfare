using System;
using System.Linq;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man with a weapon in one hand and nothing in the other holds the free hand where his school puts it, or low at his side
    /// (WeaponIntentFns.RestOffHand): never at his chin, which is the guard of a man who fights with his hands (the pose's default for a hand
    /// nothing has asked for). Swordsmen, and archers and gunners with nothing levelled.
    /// </summary>
    public class FreeHandRestsTests
    {
        [TestCase("ronin:wuxia")]
        [TestCase("mingDangpa:mingEliteInfantry")]
        [TestCase("archer:footBow")]
        [TestCase("crossbowman:mingCrossbow")]
        [TestCase("mingGun:teppo")]
        [TestCase("mingThreeEyed:kanabo")]
        [TestCase("retiarius:murmillo")]
        [TestCase("shaolin:bat")]
        [TestCase("plate:tosei")]
        [TestCase("tumu")]
        [TestCase("qiJiguang")]
        [TestCase("agincourt")]
        public void AFreeHandBesideAWeaponIsNotHeldAtTheChin(string scene)
        {
            World world = BodyDumpBench.Started(scene, 1, out ControlPlay play, out SimHost sim);
            long seen = 0, high = 0;
            string worst = "";
            // (who was loading, or had a shield, or was in a net, before the step, and has lost it in it: his mind may stop the loading in a step whose pose was asked while he still rammed, and the hand is on the gun again at the next; qiJiguang's man 32 at 4.48 s, one step)
            var loading = new bool[world.Fighters.Count];
            while (world.Time < 6)
            {
                for (int i = 0; i < loading.Length; i++) loading[i] = world.Fighters[i].Reloading == true || world.Fighters[i].Shield != null || world.Fighters[i].Netted != null;
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    if (man.State != FighterStates.Up || man.Mount != null || man.Desired == null || man.Intent == null) continue;
                    if (man.Weapon == null || !man.Weapon.Held || man.Shield != null || (man.OffWeapon != null && man.OffWeapon.Held) || man.Net?.Held == true) continue;
                    if (man.Punch != null || man.Defence != null || man.Clinch != null || man.Pickup != null || man.Pin != null || man.AimAt.HasValue || man.Reloading == true || (i < loading.Length && loading[i]) || man.Netted != null) continue;
                    if (man.Intent.TwoHanded == true || man.RunPose > 0 || Arms.StyleOf(world.Tables, man.Style)?.OffGuard != null) continue;
                    int hand = man.Weapon.Off == "l" ? P.LHand : P.RHand;
                    if (man.Desired[hand] == null || man.Desired[P.Neck] == null) continue;
                    seen++;
                    // (Asked for higher than a tenth of his height under his neck: at his chest or his chin.)
                    if (man.Desired[hand][1] > man.Desired[P.Neck][1] - 0.1 * man.Body.HeightM.Value)
                    {
                        high++;
                        if (worst.Length == 0)
                        {
                            double[] asked = hand == P.LHand ? man.Intent.LHand : man.Intent.RHand;
                            double H = man.Body.HeightM.Value;
                            worst = "man " + man.Id + " " + man.Style + " " + man.Weapon.Kind + " hands " + man.Weapon.Spec.Hands + " off " + man.Weapon.Off + " at " + world.Time.ToString("0.00") + " s; intent's hand "
                                + (asked == null ? "none" : (asked[0] / H).ToString("0.00") + " " + (asked[1] / H).ToString("0.00") + " " + (asked[2] / H).ToString("0.00"))
                                + " H; posed hand y " + (man.Desired[hand][1] / H).ToString("0.00") + " neck y " + (man.Desired[P.Neck][1] / H).ToString("0.00") + " hips y " + (man.Desired[P.Pelvis][1] / H).ToString("0.00")
                                + "; walking " + man.Walking + " carry " + man.Carry + " weaponArms " + (man.Intent.WeaponArms == null ? "none" : string.Join(",", man.Intent.WeaponArms))
                                + " detail " + man.Detail + " display " + (man.Display != null) + " rally " + (man.Rally != null) + " nearest foe " + man.NearestFoe;
                        }
                    }
                }
            }
            if (seen == 0) Assert.Ignore("no man here waits with one hand free: " + scene);
            Assert.That(high, Is.EqualTo(0), "samples of a free hand asked for at the chest or chin, of " + seen + "; the first: " + worst);
        }

        /// <summary>
        /// With nobody left to fight, any man's guard comes down, armed or not (IntentFns.RunCarry, standing): a fist-fighter whose man is out
        /// does not stand with his fists at his chin.
        /// </summary>
        [TestCase("boxer:muayThai")]
        [TestCase("ronin:wuxia")]
        public void WithNobodyLeftToFightTheGuardComesDown(string scene)
        {
            World world = BodyDumpBench.Started(scene, 1, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters.First(f => f.Mount == null);
            foreach (Fighter other in world.Fighters) if (other != man) other.State = FighterStates.Out;
            while (world.Time < 4) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
            Assert.That(man.State, Is.EqualTo(FighterStates.Up));
            double chest = man.Desired[P.Neck][1] - 0.1 * man.Body.HeightM.Value;
            foreach (int hand in new[] { P.LHand, P.RHand })
            {
                bool holds = man.Weapon != null && man.Weapon.Held && (man.Intent.TwoHanded == true || (man.Weapon.Off == "l" ? P.RHand : P.LHand) == hand);
                if (!holds) Assert.That(man.Desired[hand][1], Is.LessThan(chest), "an empty hand's height asked, against a tenth of his height under his neck");
            }
        }
    }
}
