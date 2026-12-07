using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A6b: the body's input keys the world-0 corpus carries (scratchpad needs/c7-1-world0-body-keys.md) where the C# reads them, against the
    /// JS on the frozen source. `makes` (physics.js:390-394 weaponMakeFor, `inputs.makes?.[kind]`: Arms.MakesOf) through createFighter's
    /// arming: a JS plain object of weapon kind to make key, any kind, its keys in insertion order (an OrderedMap made with jsObjectKeys),
    /// kept by normaliseInputs's spread by reference, and a fresh object in structuredClone's copy (BodyInputsClone).
    /// The JS's values are written beside each case, as `node` gave them on the source (`createFighter(raw, { id: 0, corner: 'red', x: 0,
    /// facing: 0, random: () =&gt; 0.5 }).weapon`).
    /// </summary>
    public class BodyInputKeysTests
    {
        private static Tables T => BodyFixture.T;

        private static BodyInputs With(BodyInputs a, params (string Key, object Value)[] changes) => BodyInputs.JsWith(a, changes);

        /// <summary>A JS plain object of weapon kind to make key, its keys in the order given (`{ matchlock: 'manchu', ... }`).</summary>
        private static OrderedMap<string, string> Makes(params (string Kind, string Make)[] entries)
        {
            var makes = new OrderedMap<string, string>(jsObjectKeys: true);
            for (int i = 0; i < entries.Length; i++) makes[entries[i].Kind] = entries[i].Make;
            return makes;
        }

        /// <summary>`Object.keys(o)` of a JS plain object held as an OrderedMap.</summary>
        private static string KeysOf(OrderedMap<string, string> map)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, string> entry in map) keys.Add(entry.Key + ":" + entry.Value); // js-for-of
            return string.Join(",", keys);
        }

        // ---- makes (physics.js:390 weaponMakeFor) --------------------------------------------------------------------------------------------

        /// <summary>
        /// A man's own make by weapon kind before his kit's and his people's (cast.js:1149 orderMan's Plumb Line arquebus): PRESETS.matchlock (an
        /// ashigaru gunner) with `makes` of one kind, of two kinds (the other's make his for the other weapon), of the other kind only, of a make
        /// the weapon has no entry for. A make key the weapon lists is his; any other leaves the kit's and his people's, none here (the JS: null).
        /// </summary>
        [TestCase("none", "matchlock", null, null)]
        [TestCase("manchu", "matchlock", "matchlock:manchu", "manchu")]
        [TestCase("twoKinds", "matchlock", "flintlock:imperialArmy,matchlock:plumbLine", "plumbLine")]
        [TestCase("otherKindOnly", "matchlock", "flintlock:imperialArmy", null)]
        [TestCase("unknownMake", "matchlock", "matchlock:nope", null)]
        [TestCase("flintlockMan", "flintlock", "matchlock:manchu,flintlock:imperialArmy", "imperialArmy")]
        [TestCase("flintlockNone", "flintlock", null, null)]
        public void AMansOwnMakeIsHisByWeaponKind(string name, string style, string makes, string wantMake)
        {
            BodyInputs raw = With(T.Body.Presets["matchlock"], ("style", style));
            OrderedMap<string, string> given = null;
            if (makes != null)
            {
                var entries = new List<(string, string)>();
                foreach (string pair in makes.Split(',')) entries.Add((pair.Split(':')[0], pair.Split(':')[1])); // js-for-of
                given = Makes(entries.ToArray());
                // (Given as the object it is: the generated JsWith casts it to the field's type.)
                raw = With(raw, ("makes", (object)given));
            }
            var memo = new MemoTables();
            Fighter fighter = Fighters.CreateFighter(T, memo, raw, 0, "red", 0, 0, new Rng(1));
            Assert.That(fighter.Weapon?.Kind, Is.EqualTo(style), name + ": his weapon");
            Assert.That(fighter.Weapon.Make, Is.EqualTo(wantMake), name + ": weapon.make (the JS's)");
            if (wantMake != null) Assert.That(fighter.Weapon.Spec, Is.SameAs(memo.MadeSpecs[style + "/" + wantMake]), name + ": his weapon as that make (madeSpec)");
            // normaliseInputs's `{ ...DEFAULT_INPUTS, ...raw }`: `makes` is the raw's object itself, its keys in their order.
            object kept = fighter.Body.Inputs.Get("makes");
            if (given == null)
            {
                Assert.That(fighter.Body.Inputs.Has("makes"), Is.False, name + ": no makes key");
                return;
            }
            Assert.That(kept, Is.SameAs(given), name + ": body.inputs.makes is the raw's object (the spread keeps it by reference)");
            Assert.That(((OrderedMap<string, string>)kept).JsObjectKeys, Is.True, name + ": a JS plain object (saved as an object row)");
            Assert.That(KeysOf((OrderedMap<string, string>)kept), Is.EqualTo(makes), name + ": its keys in insertion order");
        }

        /// <summary>structuredClone of inputs with `makes`: a fresh object, its keys and values the same in the same order.</summary>
        [Test]
        public void StructuredCloneCopiesMakesAsAFreshObject()
        {
            OrderedMap<string, string> makes = Makes(("flintlock", "imperialArmy"), ("matchlock", "plumbLine"));
            BodyInputs raw = With(T.Body.Presets["matchlock"], ("makes", (object)makes));
            BodyInputs copy = BodyInputsClone.Of(raw);
            object copied = copy.Get("makes");
            Assert.That(copied, Is.Not.Null.And.Not.SameAs(makes), "a fresh object");
            Assert.That(((OrderedMap<string, string>)copied).JsObjectKeys, Is.True, "a JS plain object");
            Assert.That(KeysOf((OrderedMap<string, string>)copied), Is.EqualTo("flintlock:imperialArmy,matchlock:plumbLine"), "its keys and values in order");
            Assert.That(string.Join(",", copy.Keys), Is.EqualTo(string.Join(",", raw.Keys)), "the inputs' keys in order");
        }
    }
}
