// B-CEN: JSON.stringify of a man's inputs (Body/BodyInputsJson.cs), as savedsetups.js and custombattle.js:548 writeCustomBattle write a man made in
// code. Mechanism tests of JSON.stringify's own rules (ECMA-262 SerializeJSONObject, SerializeJSONProperty): a key holding undefined is left out
// and one holding null written, at every depth (cast.js:361 an outfit's `banner`: undefined for a side with no banner key, null for
// `banner: null`); keys in their order; an array's null item `null`; -0 as `0`, NaN as `null`; strings escaped. And the round trip the saved
// setups rest on: every preset of the body's tables written and read back (BodyInputs.Read) is the same man, key for key.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class BodyInputsJsonTests
    {
        private static Tables T => BodyFixture.T;

        private static BodyInputs Read(string json) => BodyInputs.Read(Data.ParseJson(json, "inputs"), new TableLinks());

        [Test]
        public void AKeyHoldingUndefinedIsLeftOut_OneHoldingNullIsWritten_InTheirOrder()
        {
            BodyInputs man = BodyInputs.JsLiteral(("name", "Hob"), ("pistol", JsValue.Undefined), ("sidearm", null), ("hero", true), ("style", JsValue.Undefined),
                ("pod", "beta"), ("doctrine", "pods"), ("saved", true), ("skill", (double?)0.5));
            Assert.That(man.Has("pistol") && man.IsUndefined("pistol"), "the key is there, holding undefined");
            Assert.That(BodyInputsJson.Of(man), Is.EqualTo("{\"name\":\"Hob\",\"sidearm\":null,\"hero\":true,\"pod\":\"beta\",\"doctrine\":\"pods\",\"saved\":true,\"skill\":0.5}"));
            // A JsValue holding null is null; holding a string, the string.
            Assert.That(BodyInputsJson.Of(BodyInputs.JsLiteral(("pistol", JsValue.Null))), Is.EqualTo("{\"pistol\":null}"));
            Assert.That(BodyInputsJson.Of(BodyInputs.JsLiteral(("pistol", JsValue.Of("wheellockPistol")))), Is.EqualTo("{\"pistol\":\"wheellockPistol\"}"));
            Assert.That(BodyInputsJson.Of(null), Is.EqualTo("null"));
        }

        /// <summary>cast.js:361's case: an outfit with no banner key, a banner holding undefined, and `banner: null` are three, and JSON keeps two apart.</summary>
        [Test]
        public void AnOutfitsBannerUndefinedIsLeftOut_AndNullIsWritten()
        {
            string Outfit(params (string, object)[] keys) => BodyInputsJson.Of(BodyInputs.JsLiteral(("outfit", BodyOutfit.JsLiteral(keys))));
            Assert.That(Outfit(("kind", "knight")), Is.EqualTo("{\"outfit\":{\"kind\":\"knight\"}}"));
            Assert.That(Outfit(("kind", "knight"), ("banner", JsValue.Undefined)), Is.EqualTo("{\"outfit\":{\"kind\":\"knight\"}}"));
            Assert.That(Outfit(("kind", "knight"), ("banner", null)), Is.EqualTo("{\"outfit\":{\"kind\":\"knight\",\"banner\":null}}"));
            Assert.That(Read(Outfit(("kind", "knight"), ("banner", null))).Outfit.Has("banner"), Is.True, "read back, the null banner is a key");
            Assert.That(Read(Outfit(("kind", "knight"), ("banner", JsValue.Undefined))).Outfit.Has("banner"), Is.False, "read back, the undefined banner is none");
        }

        [Test]
        public void NumbersAsJsPrintsThem_StringsEscaped_ArraysAndDictionariesInOrder()
        {
            var makes = TableMap<string>.Read(Data.ParseJson("{\"matchlock\":\"plumbLine\",\"flintlock\":\"imperialArmy\"}", "makes"), new TableLinks(), (e, l) => e.IsNull ? null : e.Text());
            BodyInputs man = BodyInputs.JsLiteral(("name", "Jo \"the\" \\ \n"), ("heightCm", -0.0), ("age", (double?)double.NaN), ("calories", (double?)1e21),
                ("accessories", new[] { "belt", null, "hood" }), ("makes", makes));
            Assert.That(BodyInputsJson.Of(man), Is.EqualTo(
                "{\"name\":\"Jo \\\"the\\\" \\\\ \\n\",\"heightCm\":0,\"age\":null,\"calories\":1e+21,\"accessories\":[\"belt\",null,\"hood\"],\"makes\":{\"matchlock\":\"plumbLine\",\"flintlock\":\"imperialArmy\"}}"));
        }

        /// <summary>Every preset of body.js's PRESETS, written and read back, is the same man: his keys in order and every value (JsPlain).</summary>
        [Test]
        public void EveryPresetWrittenAndReadBackIsTheSameMan()
        {
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                BodyInputs back = Read(BodyInputsJson.Of(presets.ValueAt(i)));
                Assert.That(JsPlain.Of(back), Is.EqualTo(JsPlain.Of(presets.ValueAt(i))), presets.KeyAt(i));
            }
            Assert.That(presets.Count, Is.GreaterThan(10));
        }

        /// <summary>A value no key of the inputs holds (an object of no record's kind in a JsValue) is refused, named, never written as something else.</summary>
        [Test]
        public void AValueOfAKindTheInputsNeverHoldIsRefused()
        {
            BodyInputs man = BodyInputs.JsLiteral(("pistol", JsValue.OfObject(new object())));
            Assert.That(Assert.Throws<NotPortedException>(() => BodyInputsJson.Of(man)).Message, Does.Contain("savedsetups.js:115"));
        }

        /// <summary>
        /// B-CEN, BodyInputsClone's stop turned into structuredClone's rule: look.faceShape and inputs.pistol (JsValue keys; the source gives
        /// them a name or null) holding a plain object or an array are copied deep, an object met twice one copy, and written as JSON.stringify
        /// writes them (a key holding undefined left out); an object of any other kind is refused, naming the key.
        /// </summary>
        [Test]
        public void AFaceShapeOrAPistolHoldingAPlainObjectIsCopiedDeepAndWritten_AnyOtherObjectRefused()
        {
            var shape = new OrderedMap<string, JsValue>(true);
            shape["jaw"] = JsValue.Of(0.4);
            shape["gone"] = JsValue.Undefined;
            var both = new List<JsValue> { JsValue.Of("wheellockPistol"), JsValue.OfObject(shape) };
            BodyInputs man = BodyInputsClone.Of(T.Body.Presets["heavy"]);
            man.Look = BodyLook.JsWith(man.Look, ("faceShape", JsValue.OfObject(shape)));
            man = BodyInputs.JsWith(man, ("pistol", JsValue.OfObject(both)));
            BodyInputs copy = BodyInputsClone.Of(man);
            var shapeCopy = copy.Look.FaceShape.Object as OrderedMap<string, JsValue>;
            var bothCopy = copy.Pistol.Object as List<JsValue>;
            Assert.That(shapeCopy, Is.Not.Null.And.Not.SameAs(shape), "a new plain object");
            Assert.That(bothCopy, Is.Not.Null.And.Not.SameAs(both), "a new array");
            Assert.That(bothCopy[1].Object, Is.SameAs(shapeCopy), "the object met twice is one copy");
            Assert.That((shapeCopy["jaw"], shapeCopy.ContainsKey("gone"), bothCopy[0]), Is.EqualTo((JsValue.Of(0.4), true, JsValue.Of("wheellockPistol"))));
            string text = BodyInputsJson.Of(man);
            Assert.That(text, Does.Contain("\"faceShape\":{\"jaw\":0.4}").And.Contain("\"pistol\":[\"wheellockPistol\",{\"jaw\":0.4}]"));
            Assert.That(BodyInputsJson.Of(copy), Is.EqualTo(text), "the copy is the same man");
            man.Look = BodyLook.JsWith(man.Look, ("faceShape", JsValue.OfObject(new object())));
            Assert.That(Assert.Throws<NotPortedException>(() => BodyInputsClone.Of(man)).Message, Does.Contain("look.faceShape"));
        }
    }
}
