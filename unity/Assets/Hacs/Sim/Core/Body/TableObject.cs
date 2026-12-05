// The common face of the generated tables of the leaf body modules (LeafTables.g.cs): the typed fields are the normal way in
// (`t.LeafBody.Physiology.RmrPerLeanKg`); these lookups are for the source's reads by a runtime key (`PHYSIOLOGY.ffmi[inputs.sex]`,
// `Object.keys`) and for the tests' walk of every leaf. An absent key, or a key holding another kind of value, is null (as `undefined` is).

namespace Hacs.Sim.Body
{
    /// <summary>
    /// One object of a generated table. Immutable: its members are readonly. The arrays it hands out, and LeafBodyTables.ArmCuts / LegCuts (OrderedSets: Foundation has no
    /// read-only view of one), are the table's own: never write into them. A caller that needs a changed table writes only on a copy of its own (the rule of Config.Clone,
    /// Tables.With: the shared tables of a run are never written; an edit is made on a Clone and the run given the new Tables).
    /// </summary>
    public abstract class TableObject
    {
        /// <summary>Object.keys order of this node (the source's key order).</summary>
        public abstract string[] Keys();

        public abstract double? Num(string key);

        public abstract string Str(string key);

        public abstract bool? Bool(string key);

        public abstract double[] Arr(string key);

        public abstract double[][] Arr2(string key);

        public abstract string[] StrArr(string key);

        public abstract TableObject Obj(string key);

        public abstract TableObject[] Objs(string key);

        /// <summary>The number under a runtime key as JS reads it in arithmetic: an absent key is `undefined`, which is NaN.</summary>
        public double NumOrNaN(string key) => Num(key) ?? double.NaN;
    }
}
