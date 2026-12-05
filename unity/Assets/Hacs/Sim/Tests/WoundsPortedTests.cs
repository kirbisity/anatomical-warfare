using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.4b: the source's unit tests of the wounds that run without a world (test/lodge.test.js, test/blunt.test.js, test/wear.test.js:
    /// the rest make one with createWorld, C7.1's), and the tripwires over the census stand-ins (scratchpad needs/c7-4b.md).
    /// </summary>
    public class WoundsPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        // ---- test/lodge.test.js ----

        /// <summary>test/lodge.test.js:58.</summary>
        [Test]
        public void WhatHoldsABladeLittleInFleshMuchInBoneMoreTheDeeperAPointBetweenBonesIsPinched()
        {
            double flesh = Lodge.LodgeHold(T, 0.06, 0, 0.15);
            double bone = Lodge.LodgeHold(T, 0.06, 0.02, 0.15);
            Assert.That(flesh > 50 && flesh < 150, Is.True, flesh + " N in flesh");
            Assert.That(bone > flesh + 400, Is.True, bone + " N with 2 cm of it in bone");
            Assert.That(Lodge.LodgeHold(T, 0.12, 0.05, 0.15) > bone, Is.True);
            Assert.That(Lodge.LodgeHold(T, 0.5, 0.5, 0.3) < T.Lodge.BoneMost + 2000, Is.True);
            double point0 = Lodge.LodgeHold(T, 0.2, 0, 0.03);
            Assert.That(Lodge.LodgeHold(T, 0.2, 0, 0.03, true) - point0, Is.EqualTo(T.Lodge.Pinch));
            // The skull is several times harder to go through than the neck: an edge bites into it and stops.
            SectionLeft skull = Lodge.SkullLeft(T, 0.47);
            LodgeDepthResult bite = Lodge.LodgeDepth(T, skull, 0.09, 0.09 * 0.85, 150, 0);
            Assert.That(bite.Bone > 0.02 && bite.Bone < 0.09, Is.True, bite.Bone * 100 + " cm into the skull at 150 J");
        }

        // ---- test/blunt.test.js ----

        /// <summary>test/blunt.test.js:114, the rule itself (its second half, on bodies, makes a world: createWorld, C7.1).</summary>
        [Test]
        public void AGuardGivesToWhatItsOwnerCannotHoldByDegreeWithHisStrength()
        {
            GuardGiven held = Blunt.GuardGives(T, 10, 3, 360, 0.16);
            Assert.That(held.Through, Is.EqualTo(0));
            Assert.That(held.Holds > 10, Is.True);
            double[] shares = { Blunt.GuardGives(T, 20, 3, 360, 0.16).Through, Blunt.GuardGives(T, 30, 3, 360, 0.16).Through, Blunt.GuardGives(T, 60, 3, 360, 0.16).Through };
            Assert.That(shares[0] > 0 && shares[0] < shares[1] && shares[1] < shares[2] && shares[2] < 1, Is.True, string.Join(",", shares));
            // A stronger arm holds more of the same blow; a closer guard less.
            Assert.That(Blunt.GuardGives(T, 25, 3, 700, 0.16).Through < Blunt.GuardGives(T, 25, 3, 360, 0.16).Through, Is.True);
            Assert.That(Blunt.GuardGives(T, 25, 3, 360, 0.05).Through > Blunt.GuardGives(T, 25, 3, 360, 0.16).Through, Is.True);
        }

        // ---- test/wear.test.js ----

        private static World Bare() => new World(T) { Events = new List<SimEvent>() };

        /// <summary>wear.test.js:13 `pieces(kind, count)`: a weapon in the hands of one of `count` different men (each piece its own strength).</summary>
        private static (Weapon Weapon, Fighter Fighter)[] Pieces(string kind, int count)
        {
            var all = new (Weapon, Fighter)[count];
            for (int id = 0; id < count; id++) all[id] = (Weapons.CreateWeapon(T, kind), new Fighter { Id = id });
            return all;
        }

        /// <summary>test/wear.test.js:27.</summary>
        [Test]
        public void ADullEdgeIsAWiderOneItCutsLessOfTheBlowAndLandsTheRestAsTheFlat()
        {
            World world = Bare();
            var (weapon, fighter) = Pieces("armingSword", 1)[0];
            Assert.That(WearFns.Keenness(T, weapon), Is.EqualTo(1));
            // A hard minute of parries edge to edge, ~2,000 J taken on steel: some three times as wide.
            WearFns.DullEdge(world, weapon, fighter, 0, 2000, 1);
            Assert.That(System.Math.Abs(weapon.Wear.Edge.Value - 3) < 1e-9, Is.True, weapon.Wear.Edge.Value.ToString("R"));
            double keen = WearFns.Keenness(T, weapon);
            Assert.That(keen > 0.5 && keen < 0.7, Is.True, keen.ToString("R"));
            HarmMixResult mix = WearFns.BluntEdge(T, weapon, new HarmMixResult(0.4, 1, 0.2));
            Assert.That(System.Math.Abs(mix.Cut - keen) < 1e-9, Is.True, "the cut is what the wider edge parts");
            Assert.That(System.Math.Abs(mix.Blunt - (0.4 + (1 - keen) * T.Config.World.Skill.FlatBlunt)) < 1e-9, Is.True, "the rest lands as the flat");
            Assert.That(mix.Pierce, Is.EqualTo(0.2), "the point is untouched");
            // Flesh does not dull it; soft iron dulls sooner than steel; it never grows past a fully rolled edge.
            var fresh = Pieces("armingSword", 1)[0];
            WearFns.DullEdge(world, fresh.Weapon, fresh.Fighter, 0, 500, 0);
            Assert.That(fresh.Weapon.Wear.Edge, Is.EqualTo(1));
            var roman = Pieces("gladius", 1)[0];
            WearFns.DullEdge(world, roman.Weapon, roman.Fighter, 0, 500, 1);
            var steel = Pieces("armingSword", 1)[0];
            WearFns.DullEdge(world, steel.Weapon, steel.Fighter, 0, 500, 1);
            Assert.That(roman.Weapon.Wear.Edge > steel.Weapon.Wear.Edge, Is.True);
            WearFns.DullEdge(world, steel.Weapon, steel.Fighter, 0, 1e7, 1);
            Assert.That(steel.Weapon.Wear.Edge, Is.EqualTo(T.Config.World.Wear.Flat));
        }

        /// <summary>test/wear.test.js:160.</summary>
        [Test]
        public void AShaftSnapsUnderAHeavyBlowAcrossItAndIsHackedThroughByEdges()
        {
            World world = Bare();
            var (weapon, fighter) = Pieces("longSpear", 1)[0];
            Assert.That(WearFns.StrikeShaft(world, weapon, fighter, 0, 50, 0), Is.Null, "a parry with it");
            Assert.That(WearFns.StrikeShaft(world, weapon, fighter, 0, weapon.Wear.ShaftStrength.Value * T.Config.World.Wear.Across, 0), Is.EqualTo("snapped"));
            var other = Pieces("longSpear", 1)[0];
            int cuts = 0;
            while (WearFns.StrikeShaft(world, other.Weapon, other.Fighter, 0, 100, 100) == null && cuts < 100) cuts += 1;
            Assert.That(cuts >= 3 && cuts <= 15, Is.True, cuts + " full sword cuts to hack it through");
            var sword = Pieces("armingSword", 1)[0];
            Assert.That(WearFns.StrikeShaft(world, sword.Weapon, sword.Fighter, 0, 1e5, 1e5), Is.Null, "a sword has no shaft");
        }

        // ---- the census stand-ins (needs/c7-4b.md) ----

        /// <summary>A man cut through the trunk: severTrunk's first write is a severed entry's `trunk`, a key the census never saw.</summary>
        [Test]
        public void CuttingAManInTwoThrowsAtTheTrunkKeyTheCensusNeverSaw()
        {
            World world = Bare();
            var defender = new Fighter { Id = 1 };
            var attacker = new Fighter { Id = 0 };
            Assert.That(() => Wounding.CutOff(world, defender, new CutWhere { Joint = "waist", Side = "" }, attacker),
                Throws.TypeOf<NotPortedException>().With.Message.Contains("fighter.severed[].trunk"));
        }

        /// <summary>stepHalves: a man in halves (trunkHalf's prototypes of him) is a world the census never saw.</summary>
        [Test]
        public void SteppingHalvesThrowsAtTheHalvesTheCensusNeverSaw()
        {
            var fighter = new Fighter { Id = 1, Halves = JsValue.OfObject(new List<JsValue>()) };
            Assert.That(() => Wounding.StepHalves(Bare(), fighter, 1.0 / 60, 0), Throws.TypeOf<NotPortedException>().With.Message.Contains("fighter.halves"));
        }

        /// <summary>
        /// armourwear.js wearArmour: the o-yoroi's sode cut five times hard at one spot reaches `gone` (kebiki: cap 0.4 a blow, gone at 2); its
        /// first write then is the piece's `gone`, a key the census never saw. The four blows before it wear the spot through every stage.
        /// </summary>
        [Test]
        public void AHangingPieceCutAwayThrowsAtTheGoneKeyTheCensusNeverSaw()
        {
            World world = Bare();
            var fighter = new Fighter { Id = 1 };
            var spot = new ArmourSpot { Spot = "lUpperArm:0", Piece = "sode:l", Construction = "kebiki" };
            var place = new WearPlace { Point = new double[] { 0, 1.4, 0 }, Velocity = new double[] { 0, 0, 0 }, Along = new double[] { 1, 0, 0 } };
            string[] stages = { null, null, "gaping", "loose", "loose" };
            for (int blow = 1; blow <= 4; blow++)
            {
                ArmourWearFns.WearArmour(world, fighter, spot, 1e4, place);
                Assert.That(fighter.ArmourWear.Pieces["sode:l"].Stage, Is.EqualTo(stages[blow]), "blow " + blow);
            }
            Assert.That(() => ArmourWearFns.WearArmour(world, fighter, spot, 1e4, place),
                Throws.TypeOf<NotPortedException>().With.Message.Contains("fighter.armourWear.pieces<>.gone"));
        }

        /// <summary>
        /// The tripwire over the stand-ins: each reads a key no engine type holds as absent, or throws at its write. Once the census declares one
        /// of those keys this fails, naming the stand-in to replace with the field (else the port would go on reading absent while the world
        /// holds a value).
        /// </summary>
        [Test]
        public void TheCensusStandInsStandForKeysNoEngineTypeHolds()
        {
            var standIns = new (string StandIn, System.Type On, string Key)[]
            {
                ("WoundsPending.FinisherMode (lodge.js:94 executionLodges)", typeof(Finisher), "mode"),
                ("WoundsPending.FinisherZone (physics.js:10458, :10525)", typeof(PunchFinisher), "zone"),
                ("WoundsPending.ColdHarm (physics.js:11880 bodyHarm)", typeof(Fighter), "coldHarm"),
                ("Wounding.ThrowDownOpen's CensusGap (physics.js:11547)", typeof(Fighter), "executableUntil"),
                ("Wounding.SeverTrunk's CensusGap (physics.js:10067)", typeof(Severed), "trunk"),
                ("ArmourWearFns.PieceGone and WearArmour's CensusGap (armourwear.js:223, :284)", typeof(Piece), "gone"),
                ("ArmourWearFns.WearArmour (armourwear.js: a fallen piece's debris)", typeof(Piece), "debris"),
                ("ArmourWearFns.WearArmour (armourwear.js: wear.fallenRow)", typeof(ArmourWear), "fallenRow"),
                ("Wounding.RegisterWeaponImpact's CensusGap (physics.js:10479 the assisted deflect)", typeof(SimEvent), "assisted"),
                ("Lodge.Barbed (lodge.js lodgeBlade: spec.barbed, no weapon has it)", typeof(WeaponSpec), "barbed"),
                ("RootsFeetPlaceholders.Ear at the wounds' sound sites (physics.js:10212, :10484, :10833, :10910, :10997, :11292, :11800, :11902, "
                    + "moveDebris's clatter)", typeof(World), "ear"),
            };
            // (The reflection finds a key the census does declare, read through the same rule: the tripwire can trip.)
            Assert.That(FieldOfKey(typeof(Fighter), "halves"), Is.EqualTo("Halves"));
            Assert.That(FieldOfKey(typeof(PunchFinisher), "gap"), Is.EqualTo("Gap"));
            var declared = new List<string>();
            foreach (var standIn in standIns) // js-for-of
            {
                string field = FieldOfKey(standIn.On, standIn.Key);
                if (field != null) declared.Add(standIn.On.Name + "." + standIn.Key + " is declared (" + field + "): replace " + standIn.StandIn + " with the field");
            }
            Assert.That(declared, Is.Empty);
        }

        /// <summary>
        /// What the stand-ins read: the value JS gets from a key no world the census saw holds. fighter.coldHarm is undefined, which bodyHarm
        /// reads as `(fighter.coldHarm || 0)`: 0. finisher.mode and punch.finisher.zone are undefined: null. world.ear and spec.barbed are
        /// undefined: falsy. If one of these changes, the port reads a value JS never did. (The stand-ins are internal or private, so the test
        /// reaches them by name.)
        /// </summary>
        [Test]
        public void TheCensusStandInsReadAsAbsent()
        {
            System.Type pending = typeof(Wounding).Assembly.GetType("Hacs.Sim.Physics.WoundsPending", true);
            Assert.That(StandIn(pending, "ColdHarm", new Fighter()), Is.EqualTo(0.0), "fighter.coldHarm");
            Assert.That(StandIn(pending, "FinisherMode", new Finisher()), Is.Null, "fighter.finisher.mode");
            Assert.That(StandIn(pending, "FinisherZone", new PunchFinisher()), Is.Null, "punch.finisher.zone");
            Assert.That(StandIn(typeof(Lodge), "Barbed", T.Weapons.Weapons["torch"]), Is.EqualTo(false), "weapon.spec.barbed");
            System.Type roots = typeof(Wounding).Assembly.GetType("Hacs.Sim.Physics.RootsFeetPlaceholders", true);
            Assert.That(StandIn(roots, "Ear", new World()), Is.EqualTo(false), "world.ear");
        }

        /// <summary>The static stand-in `name` of `on` (public or not) called with `argument`.</summary>
        private static object StandIn(System.Type on, string name, object argument)
        {
            System.Reflection.MethodInfo method = on.GetMethod(name,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, new[] { argument.GetType() }, null);
            Assert.That(method, Is.Not.Null, on.Name + "." + name + "(" + argument.GetType().Name + ")");
            return method.Invoke(null, new[] { argument });
        }

        /// <summary>The public field of `type` the codec binds to JS key `key` ([Js] key, else the name camelCased), or null.</summary>
        private static string FieldOfKey(System.Type type, string key)
        {
            System.Reflection.FieldInfo[] fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                var js = (JsAttribute)System.Attribute.GetCustomAttribute(fields[i], typeof(JsAttribute), false);
                string bound = js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1);
                if (bound == key) return fields[i].Name;
            }
            return null;
        }
    }
}
