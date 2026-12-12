// B-CEN: physics.js:819-840 drawForFinisher and restoreAfterFinisher over a man's second weapon (Physics/Hands.cs), the stop the lead met on
// X1's trajectories (corpus-scenario-wokou step 1235: a finisher drawn while the second weapon slot is null) turned into what the source
// does. `keep.offWeapon = fighter.offWeapon` keeps what the slot holds, null where his second weapon is gone (physics.js:486 goToGrips, :548
// one let fall, :650 changeHands), undefined where he never had one, and restoreAfterFinisher puts it back as it was (Keep.OffWeapon a
// JsValue of the three since B-CEN: shape-overrides PLACE_TYPES).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class FinisherDrawTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly WorldContent Content = WorldContent.Load(T);

        private static World Swordsman()
        {
            BodyInputs inputs = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            inputs.Style = "longsword";
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = inputs, Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["light"]), Corner = "blue" },
            };
            return Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = 1 }));
        }

        /// <summary>Whether `key` reads undefined on him (absent, or held undefined): false where it holds a value or null.</summary>
        private static bool Undefined(Fighter fighter, string key)
        {
            JsKeyLog log = ((IJsKeyLogged)fighter).KeyLog;
            for (int i = 0; i < log.Count; i++) if (log.KeyAt(i) == key) return log.UndefinedAt(i);
            return true;
        }

        [Test]
        public void HisSecondWeaponGone_TheFinishersBladeKeepsItsNull_AndGivesNullBack()
        {
            World world = Swordsman();
            Fighter man = world.Fighters[0];
            Weapon sword = man.Weapon;
            // (His second weapon let fall: `fighter.offWeapon = null`, physics.js:548.)
            man.OffWeapon = null;
            man.JsSet("offWeapon");
            Keep keep = Hands.DrawForFinisher(world, man, "dagger");
            Assert.That(keep, Is.Not.Null, "he can hold the dagger");
            Assert.That(keep.OffWeapon, Is.EqualTo(JsValue.Null), "`keep.offWeapon`: null, as the slot held");
            Assert.That(keep.Weapon, Is.SameAs(sword));
            Assert.That(man.Weapon?.Held == true && man.Weapon.Kind == "dagger", Is.True, "the finisher's blade in his sword hand");
            Hands.RestoreAfterFinisher(T, man, keep);
            Assert.That(man.Weapon, Is.SameAs(sword), "his sword back");
            Assert.That((man.OffWeapon, Undefined(man, "offWeapon")), Is.EqualTo(((Weapon)null, false)), "`fighter.offWeapon = keep.offWeapon`: null, not undefined");
        }

        [Test]
        public void HeNeverHadASecondWeapon_TheKeepHoldsUndefined_AndGivesUndefinedBack()
        {
            World world = Swordsman();
            Fighter man = world.Fighters[0];
            Assert.That(man.OffWeapon == null && Undefined(man, "offWeapon"), Is.True, "createFighter: offWeapon undefined, and a longsword leaves it so");
            Keep keep = Hands.DrawForFinisher(world, man, "dagger");
            Assert.That(keep.OffWeapon.Kind, Is.EqualTo(JsKind.Undefined));
            Hands.RestoreAfterFinisher(T, man, keep);
            Assert.That(man.OffWeapon == null && Undefined(man, "offWeapon"), Is.True, "undefined again");
        }
    }
}
