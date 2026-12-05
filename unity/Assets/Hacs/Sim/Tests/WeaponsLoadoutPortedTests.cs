using System;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using static Hacs.Sim.Tests.WeaponsFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The cases of test/weapons.test.js and test/loadout.test.js that reach weapons.js and loadout.js alone, ported with their assertions
    /// (C6b.1). A preset's inputs are normaliseInputs(structuredClone(PRESETS[name])) as the JS made them (the golden's presetInputs: the fields
    /// loadout.js reads), since body.js's normaliseInputs is C6b.3's. Deferred: the rest of weapons.test.js (createWorld, throwPunch, the AI);
    /// loadout.test.js's first test (buildBody's gear.sidearm, outfits.js gearTraits: C6b.2), its fourth and the createWorld half of its fifth.
    /// </summary>
    public class WeaponsLoadoutPortedTests
    {
        private static readonly DataNode PresetInputs = SimFiles.Golden("weapons-fns")["presetInputs"];

        private static LoadoutInputs Preset(string name)
        {
            for (int i = 0; i < PresetInputs.Count; i++) if (PresetInputs[i]["preset"].Text() == name) return LoadoutInputs.From(PresetInputs[i]["inputs"]);
            throw new ArgumentException("no preset " + name);
        }

        private static LoadoutInputs With(LoadoutInputs inputs, Action<LoadoutInputs> change)
        {
            var copy = (LoadoutInputs)inputs.Riding(inputs.Style, inputs.FootStyle);
            change(copy);
            return copy;
        }

        /// <summary>`{ ...inputs, arms: { second, third } }`: the arms replaced whole (a slot the new object leaves out is undefined, not the old one's).</summary>
        private static LoadoutInputs WithArms(LoadoutInputs inputs, string second, string third, bool? mounted = null) =>
            With(inputs, x =>
            {
                if (mounted.HasValue) x.Mounted = mounted.Value;
                x.ArmsSecond = second;
                x.ArmsThird = third;
            });

        private static HarmMixResult HarmMix(string kind, string mode, double along, double at) => Weapons.HarmMix(T, T.Weapons.Weapons[kind], mode, along, at);

        // test/weapons.test.js:51
        [Test]
        public void AnEdgeAcrossCutsAPointDrivenInPierces_TheKatanaCutsMoreAndStabsLessThanTheLongSword()
        {
            HarmMixResult swing = HarmMix("longsword", "swing", 0.1, 0.6);
            Assert.That(swing.Cut > 0.9 && swing.Blunt == 0.5 && swing.Pierce == 0, Is.True);
            HarmMixResult thrust = HarmMix("longsword", "thrust", 0.98, 1);
            Assert.That(thrust.Pierce > 0.9 && thrust.Cut < 0.05 && thrust.Blunt == 0.15, Is.True);
            // Point not first (the flat of a thrust): no piercing.
            Assert.That(HarmMix("longsword", "thrust", 0.2, 0.5).Pierce, Is.EqualTo(0));
            Assert.That(HarmMix("katana", "swing", 0.1, 0.6).Cut > swing.Cut, Is.True);
            Assert.That(HarmMix("katana", "thrust", 0.98, 1).Pierce < thrust.Pierce, Is.True);
            Assert.That(HarmMix("knife", "thrust", 0.98, 1).Pierce > 0.4, Is.True);
            Assert.That(HarmMix("baton", "swing", 0.1, 0.6).Cut, Is.EqualTo(0));
        }

        // test/loadout.test.js:25 (the one assertion of the first test that is loadout.js's alone)
        [Test]
        public void TheAshigaruCarriesNoKatana()
        {
            Assert.That(Array.IndexOf(Loadout.SecondOptions(T, M, Preset("yari")), "katana"), Is.LessThan(0));
        }

        // test/loadout.test.js:31
        [Test]
        public void OnlyWhatTheKitCarried_EveryChoiceARealWeaponCarriedAtTheBeltOrTheSaddle_HisFirstNeverAmongThem()
        {
            TableMap<KitArms> kits = T.Loadout.KitArms;
            for (int i = 0; i < kits.Count; i++)
            {
                string kind = kits.KeyAt(i);
                KitArms arms = kits.ValueAt(i);
                Assert.That(T.Outfits.Outfits[kind], Is.Not.Null, kind + " is a kit");
                string[] third = arms.Third ?? Array.Empty<string>();
                var weapons = new string[arms.Second.Length + third.Length];
                arms.Second.CopyTo(weapons, 0);
                third.CopyTo(weapons, arms.Second.Length);
                for (int w = 0; w < weapons.Length; w++)
                {
                    string weapon = weapons[w];
                    Assert.That(T.Weapons.Weapons[weapon], Is.Not.Null, kind + ": " + weapon);
                    Assert.That(Loadout.CarriedAs(T, weapon), Is.Not.Null.And.Not.Empty, kind + ": " + weapon + " is carried");
                    Assert.That(Loadout.DrawnStyle(M, weapon), Is.Not.Null.And.Not.Empty, kind + ": " + weapon + " has a style to fight in");
                }
            }
            LoadoutInputs samurai = Preset("samurai");
            Assert.That(Array.IndexOf(Loadout.SecondOptions(T, M, samurai), "flangedMace"), Is.LessThan(0), "no mace for a samurai");
            Assert.That(Array.IndexOf(Loadout.SecondOptions(T, M, samurai), "katana"), Is.LessThan(0), "not his own first again");
            Assert.That(Loadout.ThirdOptions(T, M, samurai), Is.Empty, "no saddle weapon on foot");
            Assert.That(Array.IndexOf(Loadout.ThirdOptions(T, M, With(Preset("knight"), x => x.Mounted = true)), "flangedMace"), Is.GreaterThanOrEqualTo(0));
            // No style drawn from the belt brings a shield.
            foreach (string weapon in new[] { "armingSword", "sayf", "flangedMace", "saber" })
                Assert.That(string.IsNullOrEmpty(M.Styles[Loadout.DrawnStyle(M, weapon)].Shield) || weapon == "armingSword" || weapon == "sayf", Is.True, weapon);
        }

        // test/loadout.test.js:49
        [Test]
        public void HisOwnChoiceStandsWhereTheKitAllowsIt_NoneIsAChoice_AWeaponTheKitNeverCarriedIsNot()
        {
            LoadoutInputs knight = Preset("warhammer");
            Assert.That(Loadout.ResolveArms(T, M, WithArms(knight, "dagger", null)).Second, Is.EqualTo("dagger"));
            Assert.That(Loadout.ResolveArms(T, M, WithArms(knight, "none", null)).Second, Is.Null);
            Assert.That(Loadout.ResolveArms(T, M, WithArms(knight, "katana", null)).Second, Is.EqualTo("longsword"));
            Assert.That(Loadout.ResolveArms(T, M, WithArms(knight, null, "flangedMace", mounted: true)).Third, Is.EqualTo("flangedMace"));
        }

        // test/loadout.test.js:86-89 (the ridingInputs half of the fifth test; its createWorld half waits for C7)
        [Test]
        public void ABowOrASpearRidesAsItIs_AManMayRideWithHisOwn()
        {
            Assert.That(Loadout.RidingInputs(T, M, Preset("knight")).Style, Is.EqualTo("lance"));
            Assert.That(Loadout.RidingInputs(T, M, With(Preset("knight"), x => x.RideWith = "own")).Style, Is.EqualTo("longsword"));
            Assert.That(Loadout.RidingInputs(T, M, Preset("longbow")).Style, Is.EqualTo("longbow"));
        }
    }
}
