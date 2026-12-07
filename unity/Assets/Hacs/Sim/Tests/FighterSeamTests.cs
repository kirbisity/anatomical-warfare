using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The four C7.1 seams the engine's own types implement since A8b-1 (REVIEW-5 4.2: no adapter class): IPoleFighter on Fighter, IPoleWeapon on
    /// Weapon and IStroke on Punch (Engine/Fighter.Pole.cs), IJumpFighter and IJumpWading (Fighter.Jump.cs), IMaimFighter (Fighter.Maim.cs),
    /// IOverdraftFighter (Fighter.Overdraft.cs). Each test writes through the seam, as the port does, and reads the man: a write through the seam
    /// is a write to him (and, on a Weapon or Fighter that carries its JS key log, the key logged as the source's statement leaves it).
    /// With them, the tripwires of the two keys the jump's seam reads as absent (D19; needs/a8a.md, needs/a8b1.md).
    /// </summary>
    public sealed class FighterSeamTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static bool Undefined(IJsKeyLogged o, string key)
        {
            JsKeyLog log = o.KeyLog;
            for (int i = 0; i < log.Count; i++) if (log.KeyAt(i) == key) return log.UndefinedAt(i);
            Assert.Fail("the key log has no `" + key + "`");
            return false;
        }

        // ---- the pole's grip -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AWriteThroughThePoleSeamIsAWriteToTheWeapon()
        {
            WeaponSpec listed = T.Weapons.Weapons["longsword"];
            var weapon = new Weapon { Spec = listed, Dir = new double[] { 1, 0, 0 } };
            ((IJsKeyLogged)weapon).KeyLog = JsKeyLog.Of("kind", "spec", "dir");
            IPoleWeapon pole = weapon;
            var grip = new Grip { Lead = 0.7, Flipped = false };
            var stroke = new Punch { T = 0.25 };
            double[] turned = { -1, 0, 0 };

            pole.GripBase = listed;
            pole.Grip = grip;
            pole.GripSpec = listed;
            pole.OffSide = -1;
            pole.GripStroke = stroke;
            pole.Dir = turned;

            Assert.That(weapon.GripBase, Is.SameAs(listed));
            Assert.That(weapon.Grip, Is.SameAs(grip));
            Assert.That(weapon.GripSpec, Is.SameAs(listed));
            Assert.That(weapon.OffSide, Is.EqualTo(-1));
            Assert.That(weapon.GripStroke, Is.SameAs(stroke), "the stroke is the Punch itself (polegrip.js:86 compares it by reference)");
            Assert.That(pole.GripStroke, Is.SameAs(stroke));
            Assert.That(weapon.Dir, Is.SameAs(turned));
            JsKeyLog log = ((IJsKeyLogged)weapon).KeyLog;
            var keys = new List<string>();
            for (int i = 0; i < log.Count; i++) keys.Add(log.KeyAt(i));
            Assert.That(keys, Is.EqualTo(new[] { "kind", "spec", "dir", "gripBase", "grip", "gripSpec", "offSide", "gripStroke" }), "each new key joins Object.keys last, in the order set");
            Assert.That(Undefined(weapon, "gripBase"), Is.False);

            // A headed weapon back at its own grip (polegrip.js:119-122): the four keys stay, holding undefined.
            pole.GripBase = null;
            pole.GripSpec = null;
            pole.Grip = null;
            pole.OffSide = null;
            Assert.That(weapon.GripBase, Is.Null);
            Assert.That(weapon.GripSpec, Is.Null);
            Assert.That(weapon.Grip, Is.Null);
            Assert.That(weapon.OffSide, Is.Null);
            foreach (string key in new[] { "gripBase", "gripSpec", "grip", "offSide" }) Assert.That(Undefined(weapon, key), Is.True, key + " holds undefined");
            Assert.That(log.Count, Is.EqualTo(8), "no key is taken away");
        }

        [Test]
        public void PoleGripWritesTheMansOwnWeapon()
        {
            // slidingHandAlong (polegrip.js:129) keeps the side on the weapon; offHandSide (:141) reads it back off a sliding grip.
            WeaponSpec listed = T.Weapons.Weapons["longsword"];
            var weapon = new Weapon { Spec = listed, GripBase = listed };
            double along = PoleGrip.SlidingHandAlong(weapon, -0.3, 0.05, 0.02);
            Assert.That(weapon.OffSide.HasValue, Is.True, "slidingHandAlong wrote weapon.offSide on the Weapon itself");
            Assert.That(Math.Sign(along), Is.EqualTo(Math.Sign(weapon.OffSide.Value)));
            Assert.That(PoleGrip.OffHandSide(weapon), Is.EqualTo(weapon.OffSide.Value));
            Assert.That(PoleGrip.OffHandSide(new Weapon { Spec = listed, OffSide = -1 }), Is.EqualTo(1), "no sliding grip: ahead");
        }

        [Test]
        public void AFighterAndAPunchAreThePolesFighterAndStroke()
        {
            var fighter = new Fighter { Yaw = 1.25 };
            Assert.That(((IPoleFighter)fighter).Yaw, Is.EqualTo(1.25));
            MoveSpec spec = null;
            foreach (KeyValuePair<string, MoveSpec> move in T.Moves.All) { spec = move.Value; break; }
            var punch = new Punch { T = 0.5, Spec = spec };
            IStroke stroke = punch;
            Assert.That(stroke.T, Is.EqualTo(0.5));
            Assert.That(stroke.Spec, Is.SameAs(spec));
        }

        // ---- the jump --------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AWriteThroughTheJumpSeamIsAWriteToTheMan()
        {
            var body = new BodyModel();
            var fighter = new Fighter { Body = body, State = "up" };
            ((IJsKeyLogged)fighter).KeyLog = JsKeyLog.Of("id", "body");
            ((IJsKeyLogged)fighter).KeyLog.Set("jumpBody", true);
            IJumpFighter jumper = fighter;
            var cache = new JumpBody { Body = body, LegForce = 1 };
            jumper.JumpBody = cache;
            Assert.That(fighter.JumpBody, Is.SameAs(cache), "fighter.jumpBody = cache (jump.js:39) is the man's own field");
            Assert.That(jumper.JumpBody, Is.SameAs(cache));
            Assert.That(Undefined(fighter, "jumpBody"), Is.False);
            Assert.That(jumper.Body, Is.SameAs(body));
        }

        [Test]
        public void TheJumpSeamReadsTheMansFieldsByTheirTruth()
        {
            var fighter = new Fighter { State = "up" };
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.Null, "a man on his feet with nothing in hand");
            fighter.Air = true;
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("air"));
            fighter.Air = null;
            fighter.Crawling = true;
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("crawling"));
            fighter.Crawling = false;
            fighter.Mount = new Horse();
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("mounted"));
            fighter.Mount = null;
            fighter.Punch = new Punch();
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("busy"));
            fighter.Punch = null;
            fighter.Tending = JsValue.Of(true);
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("busy"));
            fighter.Tending = JsValue.Undefined;
            fighter.Stagger = 0.2;
            Assert.That(Jump.JumpBlocked(fighter, 0), Is.EqualTo("reeling"));
            fighter.Stagger = 0;
            fighter.JumpReadyAt = 3;
            Assert.That(Jump.JumpBlocked(fighter, 2), Is.EqualTo("recovering"));
            Assert.That(Jump.JumpBlocked(fighter, 3), Is.Null);
            fighter.State = "down";
            Assert.That(Jump.JumpBlocked(fighter, 3), Is.EqualTo("down"));
        }

        private static HashSet<string> KeysOf(Type type)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++)
            {
                if (fields[f].IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)fields[f].GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1));
            }
            return keys;
        }

        /// <summary>The tripwire of the two keys the jump's seam reads as absent: when the census gains one, a generated field binds it and this fails.</summary>
        [Test]
        public void TheCensusHasNeitherKeyTheJumpSeamStandsInFor()
        {
            HashSet<string> wading = KeysOf(typeof(Wading));
            Assert.That(wading, Does.Contain("gear"), "Wading no longer binds world.fighters[].wading.gear: point this test at the type that does");
            Assert.That(wading, Does.Not.Contain("jump"), "world.fighters[].wading.jump is now Wading's: read it in Engine/Fighter.Jump.cs (IJumpWading.Jump, jump.js:52: a number, else null) and drop this key here");
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("state"), "Fighter no longer binds world.fighters[].state: point this test at the type that does");
            Assert.That(fighters, Does.Not.Contain("kneel"), "world.fighters[].kneel is now Fighter's: read its truth in Engine/Fighter.Jump.cs (IJumpFighter.Kneel, jump.js:125) and drop this key here");
            Assert.That(((IJumpWading)new Wading()).Jump, Is.Null, "a wading's `jump` reads absent: WORLD.jump.wade");
            Assert.That(Jump.WadeFactor(T.Config, new Fighter { Wading = new Wading() }), Is.EqualTo(T.Config.World.Jump.Wade));
            Assert.That(Jump.WadeFactor(T.Config, new Fighter()), Is.EqualTo(1));
        }

        // ---- the maiming -----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AWriteThroughTheMaimSeamIsAWriteToTheMan()
        {
            var fighter = new Fighter { Body = new BodyModel { MassKg = 80, Gear = new GearTraits() }, State = "up" };
            ((IJsKeyLogged)fighter).KeyLog = JsKeyLog.Of("id", "body");
            FighterVessel opened = Maiming.OpenArtery(T, fighter, "knee", () => 0.999, true);
            Assert.That(fighter.Vessels, Is.Not.Null, "`fighter.vessels ??= []` made the man's own list");
            Assert.That(fighter.Vessels.Count, Is.EqualTo(1));
            Assert.That(fighter.Vessels[0], Is.SameAs(opened), "the vessel opened is the one kept on him");
            List<FighterVessel> list = fighter.Vessels;
            Maiming.OpenArtery(T, fighter, "elbow", () => 0.999, true);
            Assert.That(fighter.Vessels, Is.SameAs(list), "the second vessel is pushed onto the same list");
            Assert.That(list.Count, Is.EqualTo(2));
            double before = list[0].Rate;
            double lost = Maiming.StepVessels(T, fighter, 0.5);
            Assert.That(lost, Is.GreaterThan(0));
            Assert.That(fighter.Vessels[0].Rate, Is.LessThan(before), "stepVessels eases the man's own vessel");

            Maiming.FeelShock(T, fighter, 0.4, 12);
            Assert.That(fighter.MaimShock, Is.EqualTo(0.4));
            Assert.That(fighter.MaimShockAt, Is.EqualTo(12));
            Assert.That(Undefined(fighter, "vessels"), Is.False);
            Assert.That(Undefined(fighter, "maimShock"), Is.False);
            Assert.That(Undefined(fighter, "maimShockAt"), Is.False);
        }

        // ---- the overdraft ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void AWriteThroughTheOverdraftSeamIsAWriteToTheMan()
        {
            var fighter = new Fighter { Stamina = 0.5 };
            Overdraft.DrawStamina(T.Config, fighter, 0.2);
            Assert.That(fighter.Stamina, Is.EqualTo(0.5 - 0.2), "drawStamina drew the man's own stamina");
            IOverdraftFighter drawn = fighter;
            drawn.Stamina = 0.125;
            Assert.That(fighter.Stamina, Is.EqualTo(0.125));
            Assert.That(drawn.FaintDue, Is.False, "an undefined faintDue is falsy");
            drawn.FaintDue = true;
            Assert.That(fighter.FaintDue.Kind, Is.EqualTo(JsKind.Bool));
            Assert.That(fighter.FaintDue.Bool, Is.True);
            drawn.WindDebt = 0.75;
            Assert.That(fighter.WindDebt, Is.EqualTo(0.75));
            fighter.Player = true;
            Assert.That(drawn.Player, Is.True);
            Assert.That(Overdraft.Overdraws(fighter), Is.True);
            fighter.Player = null;
            Assert.That(Overdraft.Overdraws(fighter), Is.False);
            fighter.Blackout = JsValue.Of(0.3);
            Assert.That(drawn.Blackout, Is.EqualTo(0.3));
        }
    }
}
