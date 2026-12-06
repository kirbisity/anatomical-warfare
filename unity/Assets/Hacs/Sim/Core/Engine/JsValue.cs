// The few shapes the census cannot give one C# type (unity/ENGINE-DESIGN.md 5.2, 5.3): a field that held values of more than one
// kind (a number or an object or `false`), one never seen holding anything but undefined or null, and a function the world holds.
namespace Hacs.Sim.Engine
{
    public enum JsKind
    {
        Undefined,
        Null,
        Bool,
        Number,
        String,
        /// <summary>An object, array, typed array, Set or Map: <see cref="JsValue.Object"/>, with its identity.</summary>
        Object,
        /// <summary>A function (code, not data: `{ f: 1 }` in a snapshot).</summary>
        Function,
    }

    /// <summary>
    /// Any JS value, tagged: for the fields shape.json lists as mixed (more than one kind seen) or undecided (never seen holding a
    /// value). An object it holds keeps its identity (the snapshot codec makes one C# object per row); one whose class the census
    /// did not see is held untyped: a record as <c>OrderedMap&lt;string, JsValue&gt;</c> (JS object key order), an array as
    /// <c>List&lt;JsValue&gt;</c>, a Set as <c>OrderedSet&lt;JsValue&gt;</c>, a Map as <c>OrderedMap&lt;JsValue, JsValue&gt;</c>.
    /// Equality is a JS Set's and Map's key equality, SameValueZero (E4a): one kind only (1 is not "1" nor true); numbers by value with
    /// NaN equal to NaN and +0 to -0; strings by their code units; objects by reference; undefined, null, each the one value. The hash
    /// agrees with it, so an <c>OrderedSet&lt;JsValue&gt;</c> (a punch's `hits`: ids and horse keys) keys as the source's Set does,
    /// without the reflective ValueType.Equals.
    /// </summary>
    public readonly struct JsValue : System.IEquatable<JsValue>
    {
        public readonly JsKind Kind;
        public readonly double Number;
        public readonly string Text;
        public readonly object Object;

        private JsValue(JsKind kind, double number, string text, object value)
        {
            Kind = kind;
            Number = number;
            Text = text;
            Object = value;
        }

        public static readonly JsValue Undefined = new JsValue(JsKind.Undefined, 0, null, null);
        public static readonly JsValue Null = new JsValue(JsKind.Null, 0, null, null);
        public static readonly JsValue True = new JsValue(JsKind.Bool, 1, null, null);
        public static readonly JsValue False = new JsValue(JsKind.Bool, 0, null, null);
        public static readonly JsValue Function = new JsValue(JsKind.Function, 0, null, null);

        public static JsValue Of(double number) => new JsValue(JsKind.Number, number, null, null);
        public static JsValue Of(bool value) => value ? True : False;
        public static JsValue Of(string text) => text == null ? Null : new JsValue(JsKind.String, 0, text, null);
        public static JsValue OfObject(object value) => value == null ? Null : new JsValue(JsKind.Object, 0, null, value);

        public bool IsNullish => Kind == JsKind.Undefined || Kind == JsKind.Null;
        public bool Bool => Kind == JsKind.Bool ? Number != 0 : throw new System.InvalidOperationException("not a boolean: " + Kind);

        /// <summary>
        /// SameValueZero (a JS Map's and Set's key equality). A function is code, held as one value (<see cref="Function"/>): all are equal
        /// here, where JS compares two functions by reference; no state keys a collection by a function.
        /// </summary>
        public bool Equals(JsValue other)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case JsKind.Number: return Number == other.Number || (double.IsNaN(Number) && double.IsNaN(other.Number));
                case JsKind.Bool: return Number == other.Number;
                case JsKind.String: return string.Equals(Text, other.Text, System.StringComparison.Ordinal);
                case JsKind.Object: return ReferenceEquals(Object, other.Object);
                default: return true;
            }
        }

        public override bool Equals(object obj) => obj is JsValue other && Equals(other);

        /// <summary>
        /// Agrees with <see cref="Equals(JsValue)"/>, and the same in every run (no runtime hash is read: ArchitectureTests): -0 hashes as 0,
        /// every NaN alike, a string by its code units (FNV-1a). Every object hashes alike: equal only to itself, so one bucket is right, and
        /// no state keys a collection by an object through a JsValue (a Map keyed by objects is an OrderedMap with Foundation's ReferenceComparer).
        /// </summary>
        public override int GetHashCode()
        {
            switch (Kind)
            {
                case JsKind.Number:
                    if (double.IsNaN(Number)) return 0x7ff80000;
                    long bits = System.BitConverter.DoubleToInt64Bits(Number == 0 ? 0.0 : Number);
                    return (int)bits ^ (int)(bits >> 32);
                case JsKind.Bool: return Number != 0 ? 0x10001 : 0x10000;
                case JsKind.String:
                    uint hash = 2166136261;
                    for (int i = 0; i < Text.Length; i++) hash = (hash ^ Text[i]) * 16777619;
                    return (int)hash;
                case JsKind.Object: return 0x0b1ec7;
                default: return (int)Kind;
            }
        }

        public static bool operator ==(JsValue a, JsValue b) => a.Equals(b);
        public static bool operator !=(JsValue a, JsValue b) => !a.Equals(b);
    }

    /// <summary>
    /// A function held as data by the source's world (`world.random`, a terrain's lookups): written back as `{ f: 1 }`, never called.
    /// A type that holds one remakes it after a load (IRemadeAfterLoad) when the slice that needs it ports that code.
    /// </summary>
    public sealed class JsFunction
    {
        public static readonly JsFunction Held = new JsFunction();
        private JsFunction() { }
    }

    /// <summary>An object whose keys are exactly `l` and `r` (`fighter.feet`, `legDamage`: physics.js:181): enumerates l then r, as `Object.values` does.</summary>
    public sealed class Sided<T>
    {
        [Js("l")] public T L;
        [Js("r")] public T R;
    }
}
