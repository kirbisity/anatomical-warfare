// A level's plain data as scenarios.js makes it (slice B6a): an arena, a formation, a camera, read from the module's own tables (DataNode,
// ScenariosTables) and made over by the level's code (`{ ...level.arena, halfX }`, battleOf's formation by corner) before createWorld takes it.
// Keys in the JS object's order; a spread's keys as the source's spread gives them; JSON as JSON.stringify writes it (a key holding undefined
// left out, numbers as Number::toString). Immutable: a change is a new object, as each of the source's spreads is. A man's inputs held in plain
// data made in code (custombattle.js: a man loaded from a saved setup, `inputs`) are the very BodyInputs (Kinds.Record), as the source's object,
// written by Body's BodyInputsJson. An arena's works made in code (custombattle.js customPyongyang) are held the same way (no writer: NotPorted).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class LevelPlain
    {
        public enum Kinds { Undefined, Null, Bool, Number, String, Array, Object, Record }

        public readonly Kinds Kind;
        private readonly double _number;
        private readonly string _text;
        private readonly bool _bool;
        private readonly List<LevelPlain> _items;
        private readonly List<string> _keys;
        private readonly List<LevelPlain> _values;
        private readonly Hacs.Sim.Body.BodyInputs _inputs;
        private readonly Works _works;

        private LevelPlain(Hacs.Sim.Body.BodyInputs inputs)
        {
            Kind = Kinds.Record;
            _inputs = inputs;
        }

        private LevelPlain(Works works)
        {
            Kind = Kinds.Record;
            _works = works;
        }

        private LevelPlain(Kinds kind, double number = 0, string text = null, bool flag = false, List<LevelPlain> items = null, List<string> keys = null, List<LevelPlain> values = null)
        {
            Kind = kind;
            _number = number;
            _text = text;
            _bool = flag;
            _items = items;
            _keys = keys;
            _values = values;
        }

        public static LevelPlain Undefined => new LevelPlain(Kinds.Undefined);
        public static LevelPlain Null => new LevelPlain(Kinds.Null);
        public static LevelPlain Of(double number) => new LevelPlain(Kinds.Number, number);
        public static LevelPlain Of(string text) => text == null ? Null : new LevelPlain(Kinds.String, text: text);
        public static LevelPlain Of(bool flag) => new LevelPlain(Kinds.Bool, flag: flag);
        public static LevelPlain Array(List<LevelPlain> items) => new LevelPlain(Kinds.Array, items: items);

        /// <summary>A man's inputs, the object itself (null: null).</summary>
        public static LevelPlain OfInputs(Hacs.Sim.Body.BodyInputs inputs) => inputs == null ? Null : new LevelPlain(inputs);

        /// <summary>The inputs a Record holds.</summary>
        public Hacs.Sim.Body.BodyInputs Inputs => Kind == Kinds.Record && _inputs != null ? _inputs : throw new InvalidCastException("LevelPlain: not a man's inputs (" + Kind + ")");

        /// <summary>An arena's works made in code (custombattle.js:203 customPyongyang's `works`), the object itself (null: null).</summary>
        public static LevelPlain OfWorks(Works works) => works == null ? Null : new LevelPlain(works);

        /// <summary>The works a Record holds, null where it holds none (a plain value, or a man's inputs).</summary>
        public Works HeldWorks => Kind == Kinds.Record ? _works : null;

        /// <summary>An object literal `{ k: v, ... }`, its keys in the order given.</summary>
        public static LevelPlain Object(params (string Key, LevelPlain Value)[] entries)
        {
            var keys = new List<string>();
            var values = new List<LevelPlain>();
            for (int i = 0; i < entries.Length; i++) Put(keys, values, entries[i].Key, entries[i].Value);
            return new LevelPlain(Kinds.Object, keys: keys, values: values);
        }

        /// <summary>The module's own data (DataNode, a generated table), in its key order.</summary>
        public static LevelPlain From(DataNode n)
        {
            if (n == null) return Undefined;
            if (n.IsNull) return Null;
            if (n.IsNumber) return Of(n.Number());
            if (n.IsString) return Of(n.Text());
            if (n.IsBool) return Of(n.Bool());
            if (n.IsArray)
            {
                var items = new List<LevelPlain>(n.Count);
                for (int i = 0; i < n.Count; i++) items.Add(From(n[i]));
                return Array(items);
            }
            if (!n.IsObject) throw new FormatException(n.Path + ": not plain data (a Set)");
            var keys = new List<string>();
            var values = new List<LevelPlain>();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of (a table's object)
            {
                keys.Add(member.Key);
                values.Add(From(member.Value));
            }
            return new LevelPlain(Kinds.Object, keys: keys, values: values);
        }

        private static void Put(List<string> keys, List<LevelPlain> values, string key, LevelPlain value)
        {
            int at = keys.IndexOf(key);
            if (at >= 0) values[at] = value;
            else
            {
                keys.Add(key);
                values.Add(value);
            }
        }

        /// <summary>Whether a value is there (not undefined, absent or null): `x !== undefined`-style tests use IsUndefined.</summary>
        public bool IsNullish => Kind == Kinds.Undefined || Kind == Kinds.Null;
        public bool IsUndefined => Kind == Kinds.Undefined;
        public bool IsNull => Kind == Kinds.Null;

        /// <summary>`o[key]`: Undefined where absent (or where this is not an object: `o?.[key]`).</summary>
        public LevelPlain this[string key]
        {
            get
            {
                if (Kind != Kinds.Object) return Undefined;
                int at = _keys.IndexOf(key);
                return at >= 0 ? _values[at] : Undefined;
            }
        }

        public LevelPlain this[int index] => Kind == Kinds.Array && index >= 0 && index < _items.Count ? _items[index] : Undefined;

        public bool Has(string key) => Kind == Kinds.Object && _keys.IndexOf(key) >= 0;
        public IReadOnlyList<string> Keys => _keys ?? (IReadOnlyList<string>)System.Array.Empty<string>();
        public IReadOnlyList<LevelPlain> Items => _items ?? (IReadOnlyList<LevelPlain>)System.Array.Empty<LevelPlain>();
        public int Count => Kind == Kinds.Array ? _items.Count : Kind == Kinds.Object ? _keys.Count : 0;

        public double Number() => Kind == Kinds.Number ? _number : throw new InvalidCastException("LevelPlain: not a number (" + Kind + ")");
        public string Text() => Kind == Kinds.String ? _text : throw new InvalidCastException("LevelPlain: not a string (" + Kind + ")");
        public bool Bool() => Kind == Kinds.Bool ? _bool : throw new InvalidCastException("LevelPlain: not a boolean (" + Kind + ")");

        /// <summary>A number, or null where it is undefined or null (`?? default` in the caller).</summary>
        public double? NumberOrNull => Kind == Kinds.Number ? _number : (double?)null;

        /// <summary>JS truthiness.</summary>
        public bool Truthy => Kind switch
        {
            Kinds.Bool => _bool,
            Kinds.Number => _number != 0 && !double.IsNaN(_number),
            Kinds.String => _text.Length > 0,
            Kinds.Array => true,
            Kinds.Object => true,
            Kinds.Record => true,
            _ => false,
        };

        /// <summary>`{ ...this, k: v, ... }`.</summary>
        public LevelPlain With(params (string Key, LevelPlain Value)[] changes)
        {
            var keys = new List<string>(Keys);
            var values = new List<LevelPlain>(_values ?? new List<LevelPlain>());
            for (int i = 0; i < changes.Length; i++) Put(keys, values, changes[i].Key, changes[i].Value);
            return new LevelPlain(Kinds.Object, keys: keys, values: values);
        }

        /// <summary>`{ ...a, ...b }` (a spread of undefined or null spreads nothing).</summary>
        public static LevelPlain Spread(LevelPlain a, LevelPlain b)
        {
            var keys = new List<string>();
            var values = new List<LevelPlain>();
            foreach (LevelPlain part in new[] { a, b }) // js-for-of (the two spreads, in order)
            {
                if (part == null || part.Kind != Kinds.Object) continue;
                for (int i = 0; i < part._keys.Count; i++) Put(keys, values, part._keys[i], part._values[i]);
            }
            return new LevelPlain(Kinds.Object, keys: keys, values: values);
        }

        /// <summary>JSON.stringify(this): an undefined key left out (an undefined item in an array as null), NaN and the infinities as null.</summary>
        public string Json()
        {
            var sb = new TextSink(256);
            Write(sb, this);
            return sb.Text();
        }

        private static void Write(TextSink sb, LevelPlain v)
        {
            switch (v.Kind)
            {
                case Kinds.Undefined:
                case Kinds.Null: sb.Append("null"); return;
                case Kinds.Bool: sb.Append(v._bool ? "true" : "false"); return;
                case Kinds.Number: sb.Append(JsJson.NumberText(v._number)); return;
                case Kinds.String: sb.Append(JsJson.Quoted(v._text)); return;
                case Kinds.Record:
                    if (v._works != null) throw new NotPortedException("JSON.stringify of an arena's works made in code (custombattle.js:203 customPyongyang: no writer in the port)");
                    // (A man's inputs made in code: JSON.stringify of the object, as savedsetups.js and writeCustomBattle write it.)
                    sb.Append(Hacs.Sim.Body.BodyInputsJson.Of(v._inputs));
                    return;
                case Kinds.Array:
                    sb.Append('[');
                    for (int i = 0; i < v._items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, v._items[i]);
                    }
                    sb.Append(']');
                    return;
                default:
                    sb.Append('{');
                    bool first = true;
                    for (int i = 0; i < v._keys.Count; i++)
                    {
                        if (v._values[i].Kind == Kinds.Undefined) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append(JsJson.Quoted(v._keys[i])).Append(':');
                        Write(sb, v._values[i]);
                    }
                    sb.Append('}');
                    return;
            }
        }
    }
}
