// structuredClone (the platform's structured clone, as Node has it) over a man's inputs (slice C9a). roster.js:36 warrior clones the
// spread of a preset and its changes before normaliseInputs; whoever hands a setup's men to createSim clones a roster entry's inputs
// (tools/livesim.mjs NAMED, main.js newBoutSteps). What the copy shares with the original: nothing. Every record, array and dictionary (`makes`) is new, with
// the original's keys in their order (a key holding undefined keeps it); an object met twice in the original is one new object met twice
// in the copy (the clone's own memo, by identity); strings, numbers and booleans are values. A JsValue key (look.faceShape, inputs.pistol:
// no table or cast gives either one an object, only a name or null) holding a plain object or an array (as JSON.parse makes them, a saved
// man read back) is copied as the platform copies one, deep, by the same memo (B-CEN); one holding any other object is refused
// (NotPortedException naming the key), never a shared reference.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    public static class BodyInputsClone
    {
        /// <summary>`structuredClone(inputs)`: a deep copy; null for null.</summary>
        public static BodyInputs Of(BodyInputs inputs) => new Cloner().Inputs(inputs);

        /// <summary>One structuredClone call: its memo of the objects already copied, by identity.</summary>
        private sealed class Cloner
        {
            private readonly OrderedMap<object, object> _made = new OrderedMap<object, object>(new ReferenceComparer());

            private bool Seen<T>(T from, out T copy) where T : class
            {
                copy = null;
                if (from == null) return true;
                if (!_made.TryGetValue(from, out object made)) return false;
                copy = (T)made;
                return true;
            }

            private T Keep<T>(object from, T copy)
            {
                _made[from] = copy;
                return copy;
            }

            public BodyInputs Inputs(BodyInputs a)
            {
                if (Seen(a, out BodyInputs seen)) return seen;
                BodyInputs c = Keep(a, BodyInputs.JsWith(a));
                c.Pistol = Value(a.Pistol, "inputs.pistol");
                c.Look = Look(a.Look);
                c.Outfit = Outfit(a.Outfit);
                c.Accessories = Strings(a.Accessories);
                c.Build = Build(a.Build);
                c.Arms = Seen(a.Arms, out BodyInputsArms arms) ? arms : Keep(a.Arms, BodyInputsArms.JsWith(a.Arms));
                c.Temperament = Seen(a.Temperament, out BodyInputsTemperament temperament) ? temperament : Keep(a.Temperament, BodyInputsTemperament.JsWith(a.Temperament));
                c.Makes = Makes(a.Makes);
                return c;
            }

            /// <summary>`inputs.makes` (weapon kind to make key, a TableMap): a new plain object, its keys and values in their order.</summary>
            private TableMap<string> Makes(TableMap<string> a)
            {
                if (Seen(a, out TableMap<string> seen)) return seen;
                var keys = new string[a.Count];
                var values = new string[a.Count];
                for (int i = 0; i < a.Count; i++) { keys[i] = a.KeyAt(i); values[i] = a.ValueAt(i); }
                return Keep(a, new TableMap<string>(keys, values, null));
            }

            private BodyLook Look(BodyLook a)
            {
                if (Seen(a, out BodyLook seen)) return seen;
                // (BodyLook's fields are readonly: the copy is made with its faceShape's copy, the object a look never holds itself.)
                bool shaped = a.FaceShape.Kind == JsKind.Object, made = a.FaceCustom.Kind == JsKind.Object;
                if (!shaped && !made) return Keep(a, BodyLook.JsWith(a));
                if (!made) return Keep(a, BodyLook.JsWith(a, ("faceShape", Value(a.FaceShape, "look.faceShape"))));
                if (!shaped) return Keep(a, BodyLook.JsWith(a, ("faceCustom", Value(a.FaceCustom, "look.faceCustom"))));
                return Keep(a, BodyLook.JsWith(a, ("faceShape", Value(a.FaceShape, "look.faceShape")), ("faceCustom", Value(a.FaceCustom, "look.faceCustom"))));
            }

            /// <summary>
            /// structuredClone of a JsValue: a string, number, boolean, null or undefined as it is; a plain object (an
            /// OrderedMap&lt;string, JsValue&gt;) or an array (a List&lt;JsValue&gt;) a new one, its entries cloned in their order, one met twice
            /// one copy. Any other object (a class the inputs' keys never hold) is refused, naming the key.
            /// </summary>
            private JsValue Value(JsValue a, string key)
            {
                if (a.Kind != JsKind.Object) return a;
                if (_made.TryGetValue(a.Object, out object made)) return JsValue.OfObject(made);
                switch (a.Object)
                {
                    case OrderedMap<string, JsValue> map:
                    {
                        OrderedMap<string, JsValue> c = Keep(map, new OrderedMap<string, JsValue>(true));
                        var keys = new List<string>();
                        map.KeysInto(keys);
                        foreach (string at in keys) c[at] = Value(map[at], key); // js-for-of (structuredClone's walk: read only)
                        return JsValue.OfObject(c);
                    }
                    case List<JsValue> list:
                    {
                        List<JsValue> c = Keep(list, new List<JsValue>(list.Count));
                        foreach (JsValue item in list) c.Add(Value(item, key)); // js-for-of (structuredClone's walk: read only)
                        return JsValue.OfObject(c);
                    }
                    default:
                        throw new NotPortedException("structuredClone of " + key + " holding a " + a.Object.GetType().Name + ", which no key of the inputs holds (BodyInputsClone)");
                }
            }

            private BodyOutfit Outfit(BodyOutfit a)
            {
                if (Seen(a, out BodyOutfit seen)) return seen;
                BodyOutfit c = Keep(a, BodyOutfit.JsWith(a));
                c.Tear = Seen(a.Tear, out RagsPlain tear) ? tear : Keep(a.Tear, RagsPlain.JsWith(a.Tear));
                c.Badge = Seen(a.Badge, out BodyOutfitBadge badge) ? badge : Keep(a.Badge, BodyOutfitBadge.JsWith(a.Badge));
                c.Paint = Paint(a.Paint);
                c.Colors = Seen(a.Colors, out BodyOutfitColors colors) ? colors : Keep(a.Colors, BodyOutfitColors.JsWith(a.Colors));
                c.Tint = Seen(a.Tint, out BodyOutfitTint tint) ? tint : Keep(a.Tint, BodyOutfitTint.JsWith(a.Tint));
                c.Crest = Seen(a.Crest, out BodyOutfitCrest crest) ? crest : Keep(a.Crest, BodyOutfitCrest.JsWith(a.Crest));
                c.Helm = Kit(a.Helm);
                c.Arms = Kit(a.Arms);
                return c;
            }

            private BodyOutfitKit Kit(BodyOutfitKit a) => Seen(a, out BodyOutfitKit seen) ? seen : Keep(a, BodyOutfitKit.JsWith(a));

            private TableMap<string> Paint(TableMap<string> a)
            {
                if (Seen(a, out TableMap<string> seen)) return seen;
                var keys = new string[a.Count];
                var values = new string[a.Count];
                int undefinedCount = 0;
                for (int i = 0; i < a.Count; i++)
                {
                    keys[i] = a.KeyAt(i);
                    values[i] = a.ValueAt(i);
                    if (a.IsUndefined(keys[i])) undefinedCount++;
                }
                string[] undefinedKeys = null;
                if (undefinedCount > 0)
                {
                    undefinedKeys = new string[undefinedCount];
                    int n = 0;
                    for (int i = 0; i < keys.Length; i++) if (a.IsUndefined(keys[i])) undefinedKeys[n++] = keys[i];
                }
                return Keep(a, new TableMap<string>(keys, values, undefinedKeys));
            }

            private BodyBuild Build(BodyBuild a)
            {
                if (Seen(a, out BodyBuild seen)) return seen;
                // (Immutable records: the copies of the nested ones are given as changes, only at the keys the build has, so its keys stay as they were.)
                var changes = new (string Key, object Value)[4];
                int n = 0;
                if (a.Bite != null) changes[n++] = ("bite", Seen(a.Bite, out BodyBuildBite bite) ? bite : Keep(a.Bite, BodyBuildBite.JsWith(a.Bite)));
                if (a.Lengths != null) changes[n++] = ("lengths", Seen(a.Lengths, out BodyBuildLengths lengths) ? lengths : Keep(a.Lengths, BodyBuildLengths.JsWith(a.Lengths)));
                if (a.Muscle != null) changes[n++] = ("muscle", Seen(a.Muscle, out BodyBuildMuscle muscle) ? muscle : Keep(a.Muscle, BodyBuildMuscle.JsWith(a.Muscle)));
                if (a.Shoulder != null) changes[n++] = ("shoulder", Seen(a.Shoulder, out BuildShoulder shoulder) ? shoulder : Keep(a.Shoulder, BuildShoulder.JsWith(a.Shoulder)));
                Array.Resize(ref changes, n);
                return Keep(a, BodyBuild.JsWith(a, changes));
            }

            private string[] Strings(string[] a)
            {
                if (Seen(a, out string[] seen)) return seen;
                return Keep(a, (string[])a.Clone());
            }
        }
    }
}
