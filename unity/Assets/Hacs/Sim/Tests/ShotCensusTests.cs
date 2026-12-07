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
    /// - spendMissile -> resupplyInLine (ranged.js:496 `fighter.supplied`): E4a typed it; the write runs (a real formation path: loose and
    ///   fire reach it).
    /// - castNet (net.js:22 `world.nets`): the net leaves the hand at physics.js point (C7.1), before the push.
    /// - The hang fire (ranged.js:1117 `world.hangFires`) has no test here: `damp` is only read under `world.stage` (ranged.js:1100; E4a typed
    ///   the stage, which has no `damp`), and fire reaches point (C7.1) before it (comradeInLine). ShotPhaseTests' 'hangFires' row is its
    ///   tripwire.
    /// And whip.js:93 `punch.target === null`: E4a holds Punch.Target as `double?`, null where the source's is.
    /// </summary>
    public class ShotCensusTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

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

        /// <summary>
        /// resupplyInLine (ranged.js:494): a man in his side's formation, on foot, at his last arrow, is brought a fresh load: `fighter.supplied`
        /// counts it (E4a typed the key; the tripwire that stood here, a throw at that write, fired and was retired), his arrows are what he
        /// carries again, he waits SUPPLY.seconds to shoot, and a `resupplied` event says so. The bow is not spent.
        /// </summary>
        [Test]
        public void TheLastArrowOfAManInHisSidesFormationIsBroughtUp()
        {
            World world = Archers();
            Fighter archer = AtHisLastArrow(world);
            archer.Slot = new Slot { Ahead = 0, Across = 1 };
            Assert.That(archer.Supplied, Is.Null);
            double carried = Ranged.AmmoCarried(archer, archer.Weapon);
            double cooldown = archer.Cooldown;
            int events = world.Events.Count;
            Ranged.SpendMissile(world, archer, archer.Weapon);
            Assert.That(archer.Supplied, Is.EqualTo(1.0), "fighter.supplied");
            Assert.That(archer.Arrows, Is.EqualTo(carried), "his load is his own again");
            Assert.That(archer.Cooldown, Is.EqualTo(Js.Max(cooldown, T.Weapons.Supply.Seconds)));
            Assert.That(archer.Weapon.Spent, Is.Not.True);
            Assert.That(world.Events.Count, Is.EqualTo(events + 1));
            Assert.That(world.Events[events].Kind, Is.EqualTo("resupplied"));
            Assert.That(world.Events[events].Effects, Is.EqualTo(new[] { "fresh sheaves brought up to the line" }));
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
            caster.Net = new Net { Held = true };
            // (The tripwire that stood here, a throw at point's placeholder with the census write net.js:22 world.nets behind it, fired when
            // C7.1's Fighters.Point was wired in I1a, and was flipped, D19: the cast now runs to its end, net.js:16-34.)
            int events = world.Events.Count, nets = world.Nets?.Count ?? 0;
            Assert.That(NetFns.CastNet(world, caster, world.Fighters[0]), Is.True, "a held net, a man up and no blow: cast");
            Assert.That(caster.Net.Held, Is.False, "it has left his hand");
            Assert.That(world.Nets.Count, Is.EqualTo(nets + 1), "net.js:22 world.nets: one more in flight");
            Assert.That(world.Nets[nets].State, Is.EqualTo("flying"));
            Assert.That(world.Nets[nets].Owner, Is.EqualTo(caster.Id));
            Assert.That(world.Events.Count, Is.EqualTo(events + 1));
            Assert.That(world.Events[events].Kind, Is.EqualTo("netCast"));
        }

        /// <summary>
        /// whip.js:93 `punch.target === null`: E4a typed punch.target `double?` (throwPunch writes `target?.id ?? null`, never undefined), so a
        /// loaded punch without a man holds null, which Whip's strokeMan reads as the source does. (The tripwire that stood here, a load that
        /// threw on a null target, fired and was retired.)
        /// </summary>
        [Test]
        public void ALoadedPunchCarriesANullTargetOrAMan()
        {
            Punch Loaded(string target) => new SnapshotCodec(T).Load(SnapshotDoc.Parse(
                @"{""version"":1,""root"":0,""rows"":[{""o"":{""fighters"":{""r"":1}}},{""a"":[{""r"":2}]},{""o"":{""punch"":{""r"":3}}},{""o"":{""target"":" + target + "}}]}")).Fighters[0].Punch;
            Assert.That(Loaded("null").Target, Is.Null);
            Assert.That(Loaded("3").Target, Is.EqualTo(3.0));
        }
    }
}
