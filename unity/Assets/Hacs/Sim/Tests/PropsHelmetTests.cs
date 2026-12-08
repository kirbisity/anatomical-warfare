using System;
using System.Reflection;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OutfitsFixture;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// CORE-FIX-1: knockHelmetOff's spread of the gear (physics.js:7829 `{ ...body.gear, protection, helmet, helmetHold: null, sight, headBulk,
    /// helmFace, gaps }`), written out field by field in Props.BareHeadedGear. The whole of knockHelmetOff is held by the oracle's jobs (the nine
    /// that knock a helmet off, OracleJobsTests) and by ORC's record of matrix/katana/footman/24 at its step 55.
    /// </summary>
    public class PropsHelmetTests
    {
        private static readonly string[] Seven = { "Protection", "Helmet", "HelmetHold", "Sight", "HeadBulk", "HelmFace", "Gaps" };

        private static OutfitInputs Wearing(string kind, bool bareHead)
        {
            BodyOutfit outfit = bareHead ? BodyOutfit.JsLiteral(("kind", kind), ("design", 0.0), ("bareHead", (bool?)true)) : BodyOutfit.JsLiteral(("kind", kind), ("design", 0.0));
            return new OutfitInputs { Outfit = outfit };
        }

        /// <summary>
        /// Every key of the census' GearTraits ([JsKeys]) is a field the copy writes: the seven the bare-headed kit's (HelmetHold null), every other
        /// the old gear's value, its objects the same objects. A field gen-shape adds that BareHeadedGear does not copy fails here.
        /// </summary>
        [TestCase("footman")]
        [TestCase("samurai")]
        public void TheBareHeadedGearKeepsEveryOtherKey(string kind)
        {
            GearTraits worn = Outfits.GearTraits(T, M, Memo, Wearing(kind, false));
            GearTraits bare = Outfits.GearTraits(T, M, Memo, Wearing(kind, true));
            Assert.That(worn.HelmetHold, Is.Not.Null, kind + ": a helmet that can come off");
            GearTraits copy = Props.BareHeadedGear(worn, bare);
            Assert.That(copy, Is.Not.SameAs(worn).And.Not.SameAs(bare), "a new object");

            string[] keys = typeof(GearTraits).GetCustomAttribute<JsKeysAttribute>().Keys.Split(',');
            FieldInfo[] fields = typeof(GearTraits).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(fields.Length, Is.EqualTo(keys.Length), "GearTraits' public fields are its census keys");
            int changed = 0;
            foreach (FieldInfo field in fields)
            {
                bool replaced = Array.IndexOf(Seven, field.Name) >= 0;
                object expected = field.Name == "HelmetHold" ? null : field.GetValue(replaced ? bare : worn);
                object got = field.GetValue(copy);
                if (field.FieldType.IsValueType || Nullable.GetUnderlyingType(field.FieldType) != null) Assert.That(got, Is.EqualTo(expected), field.Name);
                else Assert.That(got, Is.SameAs(expected), field.Name);
                if (replaced && !Equals(field.GetValue(worn), got)) changed += 1;
            }
            // (Not vacuous: the bare-headed kit's head traits differ from the worn kit's: its helmet, hold and protection at least.)
            Assert.That(changed, Is.GreaterThanOrEqualTo(3), kind + ": the seven differ from the worn kit's");
        }
    }
}
