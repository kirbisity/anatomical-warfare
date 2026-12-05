// Interface stub (unity/ENGINE-DESIGN.md section 4). Source: src/simsnapshot.js (format :34-39, write :40-70, restore :77-131).
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>What a row of the snapshot is (simsnapshot.js:36).</summary>
    public enum SnapshotRowKind
    {
        /// <summary>`{ o: { key: value } }`, keys in the object's own order.</summary>
        Object,
        /// <summary>`{ a: [...] }`.</summary>
        Array,
        /// <summary>`{ t: 'Float64Array', v: [...] }` (the nine kinds of simsnapshot.js:21).</summary>
        Typed,
        /// <summary>`{ s: [...] }`, in insertion order.</summary>
        Set,
        /// <summary>`{ m: [[k, v] ...] }`, in insertion order.</summary>
        Map,
    }

    /// <summary>What a value is (simsnapshot.js:36-38).</summary>
    public enum SnapshotValueKind
    {
        Null,
        /// <summary>`{ u: 1 }`.</summary>
        Undefined,
        Bool,
        /// <summary>A JSON number, or `{ n: 'NaN' | 'Inf' | '-Inf' | '-0' }` (:24-32).</summary>
        Number,
        String,
        /// <summary>`{ r: row }`.</summary>
        Ref,
        /// <summary>`{ f: 1 }`: code, left to the fresh world.</summary>
        Function,
    }

    public readonly struct SnapshotValue
    {
        public readonly SnapshotValueKind Kind;
        public readonly double Number;
        public readonly string Text;
        /// <summary>The row referred to (Ref), or the boolean as 0 / 1.</summary>
        public readonly int Row;

        public SnapshotValue(SnapshotValueKind kind, double number, string text, int row)
        {
            Kind = kind;
            Number = number;
            Text = text;
            Row = row;
        }
    }

    public sealed class SnapshotRow
    {
        public SnapshotRowKind Kind;
        /// <summary>Typed: the array's class name, as written (`Float64Array`, `Float32Array`, `Uint8Array` ...).</summary>
        public string TypedName;
        /// <summary>Object: the keys, in order. Null otherwise.</summary>
        public List<string> Keys;
        /// <summary>Object: the values by key order. Array, Typed, Set: the entries. Map: key, value, key, value ...</summary>
        public List<SnapshotValue> Values;
    }

    /// <summary>`{ version, root, rows }` (simsnapshot.js:69), version 1 (:19).</summary>
    public sealed class SnapshotDoc
    {
        public int Version;
        public int Root;
        public List<SnapshotRow> Rows;

        /// <summary>From the JSON text snapshotWorld's result serialises to. Numbers keep their bits.</summary>
        public static SnapshotDoc Parse(string json) => throw new System.NotImplementedException();
        /// <summary>The same JSON back: `Parse(doc.ToJson())` is `doc`, and JS `restoreWorld` reads it.</summary>
        public string ToJson() => throw new System.NotImplementedException();
    }

    /// <summary>Snapshot rows to typed objects and back, by field name. An instance, so its reflection cache is no static.</summary>
    public sealed class SnapshotCodec
    {
        /// <summary>
        /// A World from the snapshot: one C# object per row, shared rows shared. Throws, naming the path, on a key no field binds,
        /// a value a field's type cannot hold, or a function on a type that cannot remake it (IRemadeAfterLoad).
        /// </summary>
        public World Load(SnapshotDoc doc) => throw new System.NotImplementedException();

        /// <summary>
        /// The world as a snapshot, every value read from the typed fields now. What the codec remembers of a loaded object is
        /// only its row's key order and which absent fields were `undefined` and which `null`; a new object writes its fields
        /// in declaration order. (Tested: changing any bound field changes the output.)
        /// </summary>
        public SnapshotDoc Save(World world) => throw new System.NotImplementedException();

        /// <summary>
        /// A probe record: the root row is `{ world, engine, memo }`, all three in the one row table, so what they share stays
        /// shared (`engine.physics.bodies` holds the men of `world.fighters`; a memo's keys are the spec objects the men hold).
        /// Returns the world with its Engine and Memo set from the record. Module values a record does not carry stay fresh.
        /// </summary>
        public World LoadProbe(SnapshotDoc doc) => throw new System.NotImplementedException();

        /// <summary>The world with its Engine and identity memos, as a probe record: fields by their Lifetime at least `from`.</summary>
        public SnapshotDoc SaveProbe(World world, Lifetime from) => throw new System.NotImplementedException();
    }

    /// <summary>A type whose source object holds functions (a terrain's lookups: simsnapshot.js:12): remade from its data once loaded.</summary>
    public interface IRemadeAfterLoad
    {
        void AfterLoad(World world);
    }

    /// <summary>One difference between an expected snapshot and a world.</summary>
    public readonly struct SnapshotDifference
    {
        /// <summary>As restoreWorld names paths (simsnapshot.js:110-126): `world.fighters[1].x[24]`.</summary>
        public readonly string Path;
        public readonly string Expected;
        public readonly string Actual;

        public SnapshotDifference(string path, string expected, string actual)
        {
            Path = path;
            Expected = expected;
            Actual = actual;
        }
    }

    /// <summary>The one-step and phase parity comparison (CORE-SEAMS "One-step parity"; design 4.4).</summary>
    public sealed class SnapshotDiff
    {
        /// <summary>Relative tolerance for float64 values (CORE-SEAMS: 1e-9). Integers, strings, booleans, kinds, order, sharing and `rng.state` are always exact.</summary>
        public double Relative = 1e-9;
        /// <summary>The first `limit` differences, walking both from the root in the expected snapshot's order.</summary>
        public List<SnapshotDifference> Compare(SnapshotDoc expected, SnapshotDoc actual, int limit = 20) => throw new System.NotImplementedException();
    }

    /// <summary>The source's key, where it is not the field's name with a small first letter.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class JsAttribute : System.Attribute
    {
        public readonly string Key;
        public JsAttribute(string key) { Key = key; }
    }

    /// <summary>A `double[]` that is a Float64Array in the source (a typed row), not a plain array.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class F64Attribute : System.Attribute { }

    /// <summary>A `float[]` that is a Float32Array in the source. The field's name ends `F32` (CORE-SEAMS); the key does not.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class F32Attribute : System.Attribute { }

    /// <summary>A field the source's world does not have: neither read from a snapshot nor written to one.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class NotInSnapshotAttribute : System.Attribute { }
}
