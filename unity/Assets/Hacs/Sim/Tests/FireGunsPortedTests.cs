using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's tests of flame.js, artillery.js and tableduel.js (slice C7.5e), ported with their cases and assertions as they are, as far as
    /// they need nothing past these modules' tables and pure functions. Ported:
    ///   test/flame.test.js:57 'the jet is aimed up for the range and carries 25-32 m at most ...' (aimJet and the test's own `landing`);
    ///   test/artillery.test.js:36 'tissue drag: a ball keeps exp(-ρ Cd A L / m) of its energy ...' (tissueLoss);
    ///   test/firesuit.test.js:48 'a suit's budget is its TPP rating ...' (OUTFITS' fireproof, suitBudget, suitThrough);
    ///   test/torch.test.js:49 'the torch: a pitch-pine stave of 0.65 m ...', its first three assertions (WEAPONS.torch, torchFlameHeight); the rest
    ///   makes a world (createWorld, levelPreset: C7.1);
    ///   test/tableduel.test.js:100 'any battle of more than seventy men ...', its first three assertions (TABLE_DUEL.from, largeBattleOf); the rest
    ///   makes battles (battleOf, createSim: C8).
    /// Deferred, each running a world (createWorld, step, thinkAll, stepFlame on placed men; scaledBattle): flame.test.js :63-:180, artillery.test.js
    /// :44-:209, firesuit.test.js :65-:136, torch.test.js :65-:182, tableduel.test.js :15-:78.
    /// Then this slice's own checks: TABLE_DUEL on the Config (a Clone's switch is its own); kindleTorches with and without a lit torch; the
    /// tripwire over the census stand-ins.
    /// </summary>
    public class FireGunsPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        /// <summary>flame.test.js:16 `landing`: where a jet aimed `angle` up comes down to the height `rise` (m along the floor), flown as the lumps fly.</summary>
        private static double Landing(double angle, double rise = 0)
        {
            double dt = 1.0 / 240;
            double slow = JsMath.Exp(-T.Flame.Drag * dt);
            double[] at = { 0, 0 };
            double[] v = { JsMath.Cos(angle) * T.Flame.Speed, JsMath.Sin(angle) * T.Flame.Speed };
            for (double t = 0; t < 6; t += dt)
            {
                v[1] -= T.Config.World.Gravity * dt;
                v[0] *= slow;
                v[1] *= slow;
                at[0] += v[0] * dt;
                at[1] += v[1] * dt;
                if (v[1] < 0 && at[1] <= rise) return at[0];
            }
            return at[0];
        }

        [Test]
        public void TheJetIsAimedUpForTheRangeAndCarries25To32mAtMost_FlameLine57()
        {
            foreach (double distance in new double[] { 3, 8, 15, 20 }) // js-for-of
                Assert.That(System.Math.Abs(Landing(Flame.AimJet(T, distance, 0)) - distance) < 0.3, Is.True, Js.NumberToString(distance) + " m");
            double most = Landing(Flame.AimJet(T, 200, 0));
            Assert.That(most > 25 && most < 32, Is.True, Js.ToFixed(most, 1) + " m at most");
        }

        [Test]
        public void TissueDragABallKeepsExpOfItsEnergy_ArtilleryLine36()
        {
            TissueLoss light = Physics.Artillery.TissueLossOf(T, 0.025, 2.05e-4, 1000, 0.25);
            TissueLoss heavy = Physics.Artillery.TissueLossOf(T, 5, 9e-3, 270000, 0.25);
            Assert.That(System.Math.Abs(light.Kept - JsMath.Exp(-1060 * 0.47 * 2.05e-4 * 0.25 / 0.025)) < 1e-9, Is.True);
            Assert.That(light.Kept < 0.5, Is.True, "a musket ball loses most of itself in a torso (" + Js.ToFixed(light.Kept, 2) + " kept)");
            Assert.That(heavy.Kept > 0.75, Is.True, "a great gun's ball keeps most (" + Js.ToFixed(heavy.Kept, 2) + " kept)");
        }

        [Test]
        public void ASuitsBudgetIsItsTppRating_FiresuitLine48()
        {
            foreach (string kind in new[] { "proximity", "fireEntry" }) // js-for-of
            {
                OutfitFireproof fireproof = T.Outfits.Outfits[kind].Fireproof;
                double seconds = Flame.SuitBudget(T, fireproof) / (84 * (1 - fireproof.Reflect * 0.5));
                Assert.That(System.Math.Abs(seconds - fireproof.Tpp / 2) < 0.5, Is.True, kind + ": " + Js.ToFixed(seconds, 1) + " s for TPP " + Js.NumberToString(fireproof.Tpp));
            }
            // NFPA 1971's proximity floor is TPP 35 (17.5 s); the film turns >90% of the radiant heat.
            OutfitFireproof proximity = T.Outfits.Outfits["proximity"].Fireproof;
            Assert.That(proximity.Tpp >= 35 && proximity.Reflect >= 0.9, Is.True);
            Assert.That(T.Outfits.Outfits["fireEntry"].Fireproof.Tpp > proximity.Tpp, Is.True);
            // Through: the leak while the budget lasts, all of it once it is spent and the suit burnt through.
            OutfitFireproof suit = proximity;
            Assert.That(Flame.SuitThrough(suit, 0.5), Is.EqualTo(suit.Leak));
            Assert.That(Flame.SuitThrough(suit, 1), Is.EqualTo(suit.Leak));
            Assert.That(Flame.SuitThrough(suit, 1 + suit.Breach / 2) > 0.4 && Flame.SuitThrough(suit, 1 + suit.Breach / 2) < 0.6, Is.True);
            Assert.That(Flame.SuitThrough(suit, 1 + suit.Breach), Is.EqualTo(1));
        }

        [Test]
        public void TheTorchAPitchPineStaveOf065m_TorchLine49_TheTablesPart()
        {
            WeaponSpec torch = T.Weapons.Weapons["torch"];
            Assert.That(System.Math.Abs(torch.Length.Value + torch.Handle.Value - 0.65) < 0.051, Is.True, "about 60-70 cm");
            Assert.That(torch.Torch.Head > 0.1 && System.Math.Abs(torch.StrikeFrom.Value - (torch.Length.Value - torch.Torch.Head)) < 1e-9, Is.True, "only the head strikes");
            // (Heskestad's height for a ~5 kW fire on a 7 cm head.)
            Assert.That(System.Math.Abs(Flame.TorchFlameHeight(T, torch) - 0.376) < 0.01, Is.True, Js.NumberToString(Flame.TorchFlameHeight(T, torch)));
        }

        [Test]
        public void AnyBattleOfMoreThanSeventyMenIsALargeOne_TableduelLine100_TheTablesPart()
        {
            Assert.That(T.Config.TableDuel.From, Is.EqualTo(70));
            Assert.That(TableDuelFns.LargeBattleOf(new World(T) { Fighters = new List<Fighter>(new Fighter[70]) }), Is.False);
            Assert.That(TableDuelFns.LargeBattleOf(new World(T) { Fighters = new List<Fighter>(new Fighter[71]) }), Is.True);
        }

        // ---- this slice's own ------------------------------------------------------------------------------------------------------------------

        /// <summary>TABLE_DUEL is a per-fight switch (tools/oracle.js sets `enabled`): a Clone of the Config has its own table, the loaded one untouched.</summary>
        [Test]
        public void TableDuelIsTheConfigsAndACloneHasItsOwn()
        {
            Config clone = T.Config.Clone();
            Assert.That(clone.TableDuel, Is.Not.SameAs(T.Config.TableDuel));
            clone.TableDuel.Enabled = true;
            clone.TableDuel.InFull = 6;
            Assert.That(T.Config.TableDuel.Enabled, Is.False);
            Assert.That(T.Config.TableDuel.InFull, Is.EqualTo(60));
            Assert.That(TableDuelFns.TableOn(new World(T.With(clone))), Is.True);
            Assert.That(TableDuelFns.TableOn(new World(T)), Is.False);
            Assert.That(() => clone.WithTableDuel(clone.TableDuel), Throws.InvalidOperationException, "set once, by Tables.Load");
        }

        /// <summary>
        /// kindleTorches (flame.js:386): a world with no lit torch is left as it is (no fire state); one with a torch alight in a hand gets the
        /// fire's state with its torches on (flameStateOf, :121). (E4a typed `world.flame`; the throw that stood for it here fired and was retired.)
        /// </summary>
        [Test]
        public void KindleTorchesWithAndWithoutATorchAlight()
        {
            WeaponSpec torch = T.Weapons.Weapons["torch"];
            var unlit = new World(T) { Fighters = new List<Fighter> { new Fighter { Weapon = new Weapon { Kind = "torch", Spec = torch, Held = true, Lit = false } }, new Fighter() } };
            Flame.KindleTorches(unlit);
            Assert.That(Flame.FlameOf(unlit), Is.Null);
            var lit = new World(T) { Fighters = new List<Fighter> { new Fighter(), new Fighter { OffWeapon = new Weapon { Kind = "torch", Spec = torch, Held = true, Lit = true } } } };
            Flame.KindleTorches(lit);
            FlameState flame = Flame.FlameOf(lit);
            Assert.That(flame, Is.SameAs(lit.Flame));
            Assert.That(flame.Torches, Is.True);
            Assert.That(flame.Blobs, Is.Empty);
            Assert.That(flame.Free, Is.Empty);
            Assert.That(flame.Patches, Is.Empty);
            Assert.That(flame.Valves.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// The census stand-ins' last three keys, the tripwire's (it read each as absent until the census declared it, then fired): E4c declared
        /// fighter.seared (a dictionary of SearedPart), horse.burning (a HorseBurning) and world.view.at (ADDED), so Flame.SearedOf,
        /// Flame.HorseBurningOf and TableDuelFns.ViewAtOf read the fields: each answers what its field holds. (E4a's: the test below.)
        /// </summary>
        [Test]
        public void TheStandInsE4cTypedReadTheirFields()
        {
            Assert.That(FieldOfKey(typeof(Fighter), "seared"), Is.EqualTo("Seared"));
            Assert.That(FieldOfKey(typeof(Horse), "burning"), Is.EqualTo("Burning"));
            Assert.That(FieldOfKey(typeof(View), "at"), Is.EqualTo("At"));
            var seared = new OrderedMap<string, SearedPart>(jsObjectKeys: true) { ["head"] = new SearedPart { Rise = 2, Areal = 3 } };
            Assert.That(Accessor(typeof(Flame), "SearedOf", new Fighter { Seared = seared }), Is.SameAs(seared), "fighter.seared");
            Assert.That(Accessor(typeof(Flame), "SearedOf", new Fighter()), Is.Null, "fighter.seared absent");
            var burning = new HorseBurning { Fuel = 1, Heat = 2, Since = 3 };
            Assert.That(Accessor(typeof(Flame), "HorseBurningOf", new Horse { Burning = burning }), Is.SameAs(burning), "horse.burning");
            Assert.That(Accessor(typeof(Flame), "HorseBurningOf", new Horse()), Is.Null, "horse.burning absent");
            double[] at = { 4, -5 };
            Assert.That(Accessor(typeof(TableDuelFns), "ViewAtOf", new World { View = new View { At = at } }), Is.SameAs(at), "world.view.at");
            Assert.That(Accessor(typeof(TableDuelFns), "ViewAtOf", new World()), Is.Null, "world.view absent");
        }

        /// <summary>The stand-ins whose keys E4a typed read the fields: each answers what the field holds (the tripwire above stood for them until it fired).</summary>
        [Test]
        public void TheStandInsE4aTypedReadTheirFields()
        {
            System.Type flame = typeof(Flame);
            System.Type duel = typeof(TableDuelFns);
            System.Type artillery = typeof(Physics.Artillery);
            Assert.That(Accessor(flame, "HeatCOf", new Fighter { HeatC = 12.5 }), Is.EqualTo(12.5), "fighter.heatC");
            var light = new CarriedLight { Kind = "torch", Hand = "rHand" };
            Assert.That(Accessor(flame, "CarriesLightOf", new Fighter { CarriesLight = light }), Is.SameAs(light), "fighter.carriesLight");
            Assert.That(Accessor(flame, "SuitSpentOf", new Fighter { SuitSpent = 0.5 }), Is.EqualTo(0.5), "fighter.suitSpent");
            Assert.That(Accessor(flame, "HorseHeatCOf", new Horse { HeatC = 3.0 }), Is.EqualTo(3.0), "horse.heatC");
            RobotDog dog = T.RobotDogs.RobotDogs["spot"];
            Assert.That(dog.Machine, Is.True, "robotdogs.js spot: machine: true");
            Assert.That(Accessor(flame, "HorseMachine", new Horse { Spec = dog }), Is.EqualTo(true), "horse.spec.machine (flame)");
            Assert.That(Accessor(artillery, "HorseMachine", new Horse { Spec = dog }), Is.EqualTo(true), "horse.spec.machine (artillery)");
            Assert.That(Accessor(flame, "HorseHarmTrunkFatal", new Horse { Spec = dog }), Is.EqualTo(dog.Harm.TrunkFatal), "horse.spec.harm.trunkFatal");
            var heard = new World { Ear = new Ear() };
            Assert.That(Accessor(flame, "EarOf", heard), Is.EqualTo(true), "world.ear (flame)");
            Assert.That(Accessor(artillery, "EarOf", heard), Is.EqualTo(true), "world.ear (artillery)");
            Assert.That(Accessor(duel, "DetailShareOf", new World { DetailShare = 0.25 }), Is.EqualTo(0.25), "world.detailShare");
            double[] eye = { 1, 2, 3 };
            Assert.That(Accessor(duel, "ViewEyeOf", new World { View = new View { Eye = eye } }), Is.SameAs(eye), "world.view.eye");
            Assert.That(Accessor(duel, "HorseAirOf", new Horse { Air = new Air() }), Is.EqualTo(true), "horse.air");
            Assert.That(Accessor(duel, "DrivenOf", new Fighter { Driven = true }), Is.EqualTo(true), "fighter.driven");
        }

        /// <summary>The static accessor `name` of `on` (public or not) called with `argument`.</summary>
        private static object Accessor(System.Type on, string name, object argument)
        {
            System.Reflection.MethodInfo method = on.GetMethod(name,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, new[] { argument.GetType() }, null);
            Assert.That(method, Is.Not.Null, on.Name + "." + name + "(" + argument.GetType().Name + ")");
            return method.Invoke(null, new[] { argument });
        }

        /// <summary>
        /// The member of `type` the port reads JS key `key` by: the public field the codec binds to it ([Js] key, else the name camelCased),
        /// or, where that field is a setter-logged property's storage (gen-shape's `Stored&lt;Name&gt;`, A5a-null-2b), the property; null if none.
        /// </summary>
        private static string FieldOfKey(System.Type type, string key)
        {
            System.Reflection.FieldInfo[] fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                var js = (JsAttribute)System.Attribute.GetCustomAttribute(fields[i], typeof(JsAttribute), false);
                string bound = js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1);
                if (bound != key) continue;
                string property = fields[i].Name.StartsWith("Stored", System.StringComparison.Ordinal) ? fields[i].Name.Substring("Stored".Length) : null;
                return property != null && type.GetProperty(property) != null ? property : fields[i].Name;
            }
            return null;
        }

        /// <summary>The two phases on a world with no fire and no guns do nothing (physics.js:5230 `if (world.artillery)`, :5232 `if (world.flame)`).</summary>
        [Test]
        public void ThePhasesLeaveAWorldWithoutFireOrGunsAsItIs()
        {
            var world = new World(T) { Fighters = new List<Fighter>() };
            Flame.Phase(world, 1.0 / 60);
            Physics.Artillery.Phase(world, 1.0 / 60);
            Assert.That(world.Artillery, Is.Null);
            Assert.That(Flame.FlameOf(world), Is.Null);
        }
    }
}
