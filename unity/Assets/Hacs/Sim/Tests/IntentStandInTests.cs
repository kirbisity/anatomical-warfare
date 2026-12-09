// Slice C7.3b's tripwire, flipped by E4c (A6): the keys its code reads or writes that E4a's field census never saw (needs/c7-3b.md).
// deflect.js:96 breakOpen sets `event.big = true` on the deflect event, and physics.js:3861 onKnees reads `fighter.kneel` (a scene's) and
// `fighter.lowStrike` (a low blow's). E4c's census binds all three (SimEvent.Big, Fighter.Kneel, Fighter.LowStrike's LowStrikeState), so
// IntentDeflect.cs BreakOpen writes the event's field and Intent.Poses.cs OnKnees reads the man's: these tests hold the fields and the reads.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class IntentStandInTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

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

        /// <summary>The keys this slice stood in for are the census's now (E4c): the readers below read them.</summary>
        [Test]
        public void TheCensusHasTheKeysThisSliceStoodInFor()
        {
            HashSet<string> events = KeysOf(typeof(SimEvent));
            Assert.That(events, Does.Contain("kind"), "SimEvent no longer binds world.events[].kind: point this test at the type that does");
            Assert.That(events, Does.Contain("big"), "world.events[].big: SimEvent binds it (E4c), IntentDeflect.cs BreakOpen writes it");
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("state"), "Fighter no longer binds world.fighters[].state: point this test at the type that does");
            Assert.That(fighters, Does.Contain("kneel"), "world.fighters[].kneel: Fighter binds it (E4c), Intent.Poses.cs OnKnees reads it");
            Assert.That(typeof(Fighter).GetProperty("Kneel").PropertyType, Is.EqualTo(typeof(KneelState)));
            var any = (JsAnyAttribute)typeof(Fighter).GetField("LowStrike").GetCustomAttribute(typeof(JsAnyAttribute), false);
            Assert.That(any?.Types, Is.EqualTo(new[] { typeof(LowStrikeState) }), "fighter.lowStrike's object is a LowStrikeState");
        }

        /// <summary>physics.js:3861 onKnees: the finisher's kneel truthy past 0 (NaN falsy), a scene's kneel, a low blow's kneel once stooped.</summary>
        [Test]
        public void OnKneesReadsTheFinishersKneelTheKneelAndTheLowStrike()
        {
            Assert.That(IntentFns.OnKnees(new Fighter()), Is.False, "no finisher, no kneel, no lowStrike");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = 0 } }), Is.False, "kneeling 0");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = 0.4 } }), Is.True, "kneeling 0.4");
            Assert.That(IntentFns.OnKnees(new Fighter { Finisher = new Finisher { Kneeling = double.NaN } }), Is.False, "kneeling NaN");
            // `fighter.kneel`: an object is truthy whatever its share (ending.js:393 `{ share: 0 }` too).
            Assert.That(IntentFns.OnKnees(new Fighter { Kneel = new KneelState { Share = 0 } }), Is.True, "kneel { share: 0 }");
            // `fighter.lowStrike?.kneels && fighter.lowStrike.stoop > 0`; null (lowstrike.js:212) is none.
            Assert.That(IntentFns.OnKnees(new Fighter { LowStrike = JsValue.Null }), Is.False, "lowStrike null");
            Assert.That(IntentFns.OnKnees(new Fighter { LowStrike = JsValue.OfObject(new LowStrikeState { Kneels = true, Stoop = 0.3 }) }), Is.True, "kneels, stooped");
            Assert.That(IntentFns.OnKnees(new Fighter { LowStrike = JsValue.OfObject(new LowStrikeState { Kneels = true, Stoop = 0 }) }), Is.False, "kneels, not yet stooped");
            Assert.That(IntentFns.OnKnees(new Fighter { LowStrike = JsValue.OfObject(new LowStrikeState { Kneels = false, Stoop = 0.3 }) }), Is.False, "stooped, on his feet");
        }

        /// <summary>deflect.js:87 breakOpen: the striker broken open; the event marked big (a key set last), its effects told.</summary>
        [Test]
        public void BreakOpenMarksTheEventBig()
        {
            var world = new World(T) { Time = 3 };
            var striker = new Fighter { State = FighterStates.Up };
            var simEvent = new SimEvent { Time = 3, Kind = "deflect", Effects = new List<string>() };
            Deflect.BreakOpen(world, striker, simEvent);
            double open = T.Config.World.Deflect.Big.Open;
            Assert.That(simEvent.Big, Is.True);
            Assert.That(simEvent.Effects, Is.EqualTo(new[] { "broken open (" + Js.ToFixed(open, 0) + " s)" }));
            Assert.That(striker.BrokenOpen, Is.EqualTo(open));
            var down = new SimEvent { Time = 3, Kind = "deflect", Effects = new List<string>() };
            Deflect.BreakOpen(world, new Fighter { State = FighterStates.Down }, down);
            Assert.That(down.Big, Is.Null, "a man not up is not broken open: the event is left as it was");
            Assert.That(down.Effects, Is.Empty);
        }
    }
}
