// Slice B6d: test/unitedit.test.js (515af919) ported, each test under its own name with its cases, assertions and tolerances: a Ming side of
// twelve garrison spearmen and four of another of its ranks (custombattle.js customUnitsOf), edited by unitedit.js applyUnitEdit.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class UnitEditTests
    {
        private static SetupsKit.Kit K => SetupsKit.Get();
        private static UnitEditor E => K.Editor;

        private static List<SetupUnit> _units;
        private static SetupUnit _spear, _other;

        // `const units = customUnitsOf('ming')`, `spear` (the garrison spearmen, else the first rank on foot), `other` (another rank on foot).
        private static List<SetupUnit> Units => _units ??= K.Custom.CustomUnitsOf("ming");

        private static SetupUnit Spear => _spear ??= Units.Find(unit => unit.Id == "ming.garrison.spear") ?? Units.Find(unit => unit.Army != null && !unit.Mounted);

        private static SetupUnit Other => _other ??= Units.Find(unit => unit.Army != null && unit.Id != Spear.Id && !unit.Mounted);

        /// <summary>`side()`: twelve of `spear`, then four of `other`.</summary>
        private static List<BodyInputs> Side()
        {
            var men = new List<BodyInputs>();
            for (int index = 0; index < 12; index++) men.Add(Spear.MakeAt(index));
            for (int index = 0; index < 4; index++) men.Add(Other.MakeAt(index));
            return men;
        }

        private static double ArmyCostOf(List<BodyInputs> men) => K.Cost.ArmyCostOf(K.Memo, men);

        private static BodyModel BuildBody(BodyInputs inputs) => Bodies.BuildBody(K.T, K.T.Moves, K.Memo, inputs);

        private static List<BodyInputs> Edit(List<BodyInputs> men, double? fed = null, double? women = null, ArmourSet armour = null) =>
            E.ApplyUnitEdit(men, Spear.Id, new UnitEditChange { Fed = fed, Women = women, Armour = armour });

        /// <summary>assert/strict's equal on numbers: Object.is.</summary>
        private static bool Same(double a, double b) => a.Equals(b) && double.IsNegative(a) == double.IsNegative(b);

        [Test]
        public void AMansUnitKeyIsHisUnitsIdInTheCustomBattle()
        {
            for (int i = 0; i < Units.Count && i < 40; i++) Assert.That(E.ManUnitKeyOf(Units[i].MakeAt(0)), Is.EqualTo(Units[i].Id));
        }

        [Test]
        public void AnEditChangesOnlyThatUnitsMen_TheOthersAreTheVerySameMen()
        {
            List<BodyInputs> men = Side();
            List<BodyInputs> edited = Edit(men, fed: 1, women: 0.5);
            for (int index = 12; index < 16; index += 1) Assert.That(edited[index], Is.SameAs(men[index]));
            for (int index = 0; index < 12; index += 1) Assert.That(edited[index], Is.Not.SameAs(men[index]));
            // (The list handed in is not changed.)
            Assert.That(men[0].Sex, Is.EqualTo("male"));
        }

        [Test]
        public void FedMovesTheCostTheRightWay_AStarvedUnitIsCheaper_AWellFedOneDearer()
        {
            List<BodyInputs> men = Side();
            double starved = ArmyCostOf(Edit(men, fed: 0));
            double fed = ArmyCostOf(Edit(men, fed: 1));
            Assert.That(starved < ArmyCostOf(men) && ArmyCostOf(men) < fed, starved + " < " + ArmyCostOf(men) + " < " + fed);
            BodyInputs man = Edit(men, fed: 0)[0];
            Assert.That(Math.Abs(E.FedOf(man)) < 0.02, "a starved man reads starved (" + E.FedOf(man) + ")");
            Assert.That(E.FedCalories(men[0], 0) < E.FedCalories(men[0], 1));
        }

        [Test]
        public void FedRunsPastStarvedAndWellFed_FromStarvingToFat_AndBodyAndCostFollowTheWholeWay()
        {
            double[] range = E.FedRange();
            double least = range[0], most = range[1];
            Assert.That(least < 0 && most > 1, least + ".." + most);
            BodyInputs man = Side()[0];
            double heightM = Bodies.NormaliseInputs(K.T, BodyInputsClone.Of(man)).HeightCm / 100;
            (double Weight, double Cost)? last = null;
            foreach (double fed in new[] { least, 0, 0.5, 1, most }) // js-for-of (a literal)
            {
                BodyInputs one = E.ApplyUnitEdit(new List<BodyInputs> { man }, Spear.Id, new UnitEditChange { Fed = fed })[0];
                BodyModel body = BuildBody(one);
                double cost = K.Cost.ManCostOf(K.Memo, one).Food;
                double massKg = body.MassKg ?? double.NaN;
                if (last.HasValue) Assert.That(massKg > last.Value.Weight && cost > last.Value.Cost, "fed " + fed + ": " + massKg + " kg, " + cost + " oz");
                last = (massKg, cost);
                Assert.That(Math.Abs(E.FedOf(one) - fed) < 0.02, "fed " + fed + " reads back " + E.FedOf(one));
            }
            double BmiOf(double fed) => (BuildBody(E.ApplyUnitEdit(new List<BodyInputs> { man }, Spear.Id, new UnitEditChange { Fed = fed })[0]).MassKg ?? double.NaN) / (heightM * heightM);
            Assert.That(BmiOf(least) < 15 && BmiOf(most) > 30, "BMI " + BmiOf(least) + ".." + BmiOf(most));
            // (Past the ends, held at them.)
            Assert.That(Same(E.FedCalories(man, least - 1), E.FedCalories(man, least)));
            Assert.That(Same(E.FedCalories(man, most + 1), E.FedCalories(man, most)));
        }

        [Test]
        public void Armour_TheFactionsKitsComeCheapestFirst_AndTheBestCostsTheArmyMore()
        {
            BodyInputs sample = Spear.MakeAt(0);
            List<ArmourSet> kits = E.ArmourChoices("chinese", sample);
            Assert.That(kits.Count > 3);
            for (int index = 1; index < kits.Count; index += 1) Assert.That(kits[index].Kit >= kits[index - 1].Kit);
            ArmourSet best = kits[kits.Count - 1];
            List<BodyInputs> men = Side();
            List<BodyInputs> dressed = Edit(men, armour: new ArmourSet(best.Kind, best.Key));
            ArmourSet worn = E.KitArmourOf(dressed[0]);
            Assert.That((worn.Kind, worn.Key), Is.EqualTo((best.Kind, best.Key)));
            Assert.That(ArmyCostOf(dressed) > ArmyCostOf(men));
            Assert.That(K.Cost.ManCostOf(K.Memo, dressed[0]).Kit > K.Cost.ManCostOf(K.Memo, men[0]).Kit);
        }

        [Test]
        public void Women_ThatShareOfTheUnit_TheSameMenEachTime_AndABiggerShareKeepsTheWomenOfASmaller()
        {
            List<BodyInputs> men = Side();
            List<BodyInputs> half = Edit(men, women: 0.5);
            Assert.That(Same(UnitEditor.WomenOf(half.GetRange(0, 12)), 0.5));
            Assert.That(Same(UnitEditor.WomenOf(half.GetRange(12, half.Count - 12)), 0));
            Assert.That(Edit(men, women: 0.5).ConvertAll(man => man.Sex), Is.EqualTo(half.ConvertAll(man => man.Sex)));
            List<BodyInputs> most = Edit(men, women: 0.75);
            for (int index = 0; index < half.Count; index++) if (half[index].Sex == "female") Assert.That(most[index].Sex, Is.EqualTo("female"));
            Assert.That(Same(UnitEditor.WomenOf(E.ApplyUnitEdit(half, Spear.Id, new UnitEditChange { Women = 0 }).GetRange(0, 12)), 0));
            // A woman wears no beard.
            Assert.That(half.FindAll(man => man.Sex == "female").TrueForAll(man => man.Look == null || !man.Look.Has("facialHair") || man.Look.IsUndefined("facialHair") || man.Look.FacialHair == "none"));
        }

        [Test]
        public void TheSameEditAppliedTwiceGivesTheSameMen()
        {
            List<BodyInputs> men = Side();
            List<BodyInputs> once = Edit(men, fed: 0.3, women: 0.25, armour: E.KitArmourOf(Other.MakeAt(0)));
            List<BodyInputs> twice = E.ApplyUnitEdit(once, Spear.Id, new UnitEditChange { Fed = 0.3, Women = 0.25, Armour = E.KitArmourOf(Other.MakeAt(0)) });
            Assert.That(twice.ConvertAll(RandomArmyTests.Man), Is.EqualTo(once.ConvertAll(RandomArmyTests.Man)));
        }

        [Test]
        public void EachArmHasItsIcon()
        {
            BodyInputs Style(string key) => BodyInputs.JsLiteral(("style", key));
            Assert.That(E.ArmOf(Style("longbow")), Is.EqualTo("bow"));
            Assert.That(E.ArmOf(Style("matchlock")), Is.EqualTo("gun"));
            Assert.That(E.ArmOf(Style("pike")), Is.EqualTo("spear"));
            Assert.That(E.ArmOf(Style("katana")), Is.EqualTo("blade"));
            Assert.That(E.ArmOf(Style("boxing")), Is.EqualTo("glove"));
        }
    }
}
