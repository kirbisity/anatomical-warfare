using System;
using System.IO;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5c, the census's gaps where the shot modules write (CensusGap.Write; needs/c7-5c-shot.md): each write path, from a real
    /// probe record (Probes~/c7-5c archers step 100), stops where it stands now. When E3 types the key (or the slice in front of it lands),
    /// its test here fails: port the write then.
    /// - spendMissile -> resupplyInLine (ranged.js:496 `fighter.supplied`): a man in his side's formation, on foot, at his last arrow: the
    ///   census write. (A real formation path: loose and fire reach it.)
    /// - castNet (net.js:22 `world.nets`): the net leaves the hand at physics.js point (C7.1), before the push.
    /// - The hang fire (ranged.js:1117 `world.hangFires`) has no test here: `damp` is only read under `world.stage` (ranged.js:1100), a key no
    ///   C# world can load (ShotPhaseTests' 'stage' row), and fire reaches point (C7.1) before it (comradeInLine). The 'stage' and
    ///   'hangFires' rows are its tripwires.
    /// And whip.js:93 `punch.target === null`: the census holds Punch.Target as a number, so no loaded punch is without a man.
    /// </summary>
    public class ShotCensusTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static World Archers() =>
            new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-5c", "archers", "step100", "232-before-arrows.json"))));

        /// <summary>The archer on his feet, his bow in hand, at his last arrow.</summary>
        private static Fighter AtHisLastArrow(World world)
        {
            Fighter archer = world.Fighters[1];
            Assert.That(archer.State, Is.EqualTo("up"));
            Assert.That(archer.Weapon.Held && archer.Weapon.Spec.Bow == true, Is.True, "his bow in hand");
            Assert.That(Ranged.AmmoCarried(archer, archer.Weapon), Is.LessThan(double.PositiveInfinity), "a quiver that runs out");
            archer.Arrows = 1;
            return archer;
        }

        [Test]
        public void TheLastArrowOfAManInHisSidesFormationIsBroughtUpFighterSuppliedHasNoField()
        {
            World world = Archers();
            Fighter archer = AtHisLastArrow(world);
            archer.Slot = new Slot { Ahead = 0, Across = 1 };
            var thrown = Assert.Throws<NotPortedException>(() => Ranged.SpendMissile(world, archer, archer.Weapon));
            Assert.That(thrown.Message, Is.EqualTo("not ported: census: fighter.supplied (ranged.js:496) has no field until E3 types it"));
            Assert.That(archer.Arrows, Is.EqualTo(0), "the arrow spent first (ranged.js:480)");
        }

        [Test]
        public void TheLastArrowOfAManOutOfAnyFormationSpendsTheBow()
        {
            World world = Archers();
            Fighter archer = AtHisLastArrow(world);
            Assert.That(archer.Slot, Is.Null);
            int events = world.Events.Count;
            Ranged.SpendMissile(world, archer, archer.Weapon);
            Assert.That(archer.Arrows, Is.EqualTo(0));
            Assert.That(archer.Weapon.Spent, Is.True);
            Assert.That(world.Events.Count, Is.EqualTo(events + 1));
            SimEvent empty = world.Events[events];
            Assert.That(empty.Kind, Is.EqualTo("quiverEmpty"));
            Assert.That(empty.Effects, Is.EqualTo(new[] { "his quiver is empty" }));
        }

        [Test]
        public void ANetCastStopsWhereItLeavesTheHandBeforeWorldNets()
        {
            World world = Archers();
            Fighter caster = world.Fighters[1];
            Assert.That(caster.State, Is.EqualTo("up"));
            // (His draw put by: a net is cast with no blow under way, net.js:16.)
            caster.Punch = null;
            Assert.That(NetFns.CastNet(world, caster, world.Fighters[0]), Is.False, "no net in hand: none cast");
            caster.Net = JsValue.OfObject(new OrderedMap<string, JsValue>(true) { ["held"] = JsValue.True });
            var thrown = Assert.Throws<NotPortedException>(() => NetFns.CastNet(world, caster, world.Fighters[0]));
            Assert.That(thrown.Message, Is.EqualTo("not ported: physics.js:2801 point (C7.1)"), "the census write (net.js:22 world.nets) lies behind it");
        }

        [Test]
        public void ALoadedPunchNeverCarriesANullTargetLoadingOneThrows()
        {
            SnapshotDoc doc = SnapshotDoc.Parse(@"{""version"":1,""root"":0,""rows"":[{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""punch"":{""r"":3}}},{""o"":{""target"":null}}]}");
            var thrown = Assert.Throws<FormatException>(() => new SnapshotCodec(T).Load(doc));
            Assert.That(thrown.Message, Does.Contain(".target"));
        }
    }
}
