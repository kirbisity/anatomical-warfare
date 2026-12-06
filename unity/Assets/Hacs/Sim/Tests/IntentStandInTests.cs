// Slice C7.3b's tripwire: the keys its code reads or writes that the field census never saw (needs/c7-3b.md). deflect.js:96 breakOpen sets
// `event.big = true` on the deflect event; SimEvent has no field, so IntentDeflect.cs BreakOpen throws CensusGap there. physics.js:3861
// onKnees reads `fighter.kneel` (a scene's); Fighter has no field, so Intent.Poses.cs OnKnees reads it as absent (D19). When the census
// gains a key, a generated field binds it (the codec's rule: [Js] key, else the field's name in lower camel case) and this fails, naming
// the stand-in to swap.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class IntentStandInTests
    {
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

        [Test]
        public void TheCensusHasNoneOfTheKeysThisSliceStandsInFor()
        {
            HashSet<string> events = KeysOf(typeof(SimEvent));
            Assert.That(events, Does.Contain("kind"), "SimEvent no longer binds world.events[].kind: point this test at the type that does");
            Assert.That(events, Does.Not.Contain("big"), "world.events[].big is now SimEvent's: set it in IntentDeflect.cs BreakOpen (deflect.js:96) in place of the CensusGap throw, and drop this key here");
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("state"), "Fighter no longer binds world.fighters[].state: point this test at the type that does");
            Assert.That(fighters, Does.Not.Contain("kneel"), "world.fighters[].kneel is now Fighter's: read it in Intent.Poses.cs OnKnees (physics.js:3861) and drop this key here");
        }

        /// <summary>physics.js:3861 onKnees: the finisher's kneel truthy past 0 (NaN falsy); kneel read as absent; an absent lowStrike false.</summary>
        [Test]
        public void OnKneesReadsTheFinishersKneelAndAnAbsentLowStrike()
        {
            Assert.That(IntentFns.OnKnees(new Fighter()), Is.False, "no finisher, no lowStrike");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = 0 } }), Is.False, "kneeling 0");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = 0.4 } }), Is.True, "kneeling 0.4");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = double.NaN } }), Is.False, "kneeling NaN");
            Assert.That(() => IntentFns.OnKnees(new Fighter { LowStrike = JsValue.OfObject(new object()) }), Throws.TypeOf<NotPortedException>(), "a present lowStrike is not readable yet");
        }
    }
}
