// What a module's tables hold that JSON cannot: which objects are one object reached by two paths (WEAPONS.adams.shot is ADAMS; the knight's,
// Joan's and the tournament's `finishes` are one object), and which keys hold `undefined` (TURRET_RIFLE.automatic), with their place in the key
// order. Both are found by the module's generator in the live JS (unity/Tools~/gen-tables-lib.mjs) and written into its generated file as data
// paths (DataNode.Path) in the order the tables are built: the first path an object is met at is its canonical one, built once; every later path
// takes that object. Used while a module's tables load, then dropped.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public sealed class TableLinks
    {
        private readonly OrderedMap<string, string> _alias = new OrderedMap<string, string>();
        private readonly OrderedMap<string, object> _made = new OrderedMap<string, object>();
        private readonly OrderedMap<string, List<KeyValuePair<string, int>>> _undefined = new OrderedMap<string, List<KeyValuePair<string, int>>>();

        /// <summary>No links: every object its own, no key undefined (a record read on its own, as a test does).</summary>
        public TableLinks() { }

        /// <summary>From the generated file's `links` node: `{ "shared": [[path, canonicalPath], ...], "undefined": [[objectPath, key, index], ...] }`.</summary>
        public TableLinks(DataNode links)
        {
            DataNode shared = links["shared"];
            for (int i = 0; i < shared.Count; i++)
            {
                _alias[shared[i][0].Text()] = shared[i][1].Text();
                _made[shared[i][1].Text()] = null;
            }
            DataNode undefinedKeys = links["undefined"];
            for (int i = 0; i < undefinedKeys.Count; i++)
            {
                string path = undefinedKeys[i][0].Text();
                if (!_undefined.TryGetValue(path, out List<KeyValuePair<string, int>> list)) _undefined[path] = list = new List<KeyValuePair<string, int>>();
                list.Add(new KeyValuePair<string, int>(undefinedKeys[i][1].Text(), undefinedKeys[i][2].Int()));
            }
        }

        /// <summary>The object already built for the canonical path of <paramref name="n"/>, if n is a later path of it.</summary>
        public bool TryShared<T>(DataNode n, out T value) where T : class
        {
            value = null;
            if (!_alias.TryGetValue(n.Path, out string canonical)) return false;
            object made = _made[canonical];
            value = made as T ?? throw new FormatException(n.Path + ": its object (" + canonical + ") is not built yet, or is not a " + typeof(T).Name);
            return true;
        }

        /// <summary>Keeps <paramref name="value"/> when <paramref name="n"/> is the canonical path of an object met again later; returns it.</summary>
        public T Made<T>(DataNode n, T value) where T : class
        {
            if (_made.ContainsKey(n.Path)) _made[n.Path] = value;
            return value;
        }

        /// <summary>Object.keys of the object at <paramref name="n"/>: the keys the data holds, with those holding undefined put back in their places.</summary>
        public string[] KeysOf(DataNode n, string[] present, out string[] undefinedKeys)
        {
            undefinedKeys = null;
            if (!_undefined.TryGetValue(n.Path, out List<KeyValuePair<string, int>> list)) return present;
            var keys = new List<string>(present);
            undefinedKeys = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                keys.Insert(list[i].Value, list[i].Key);
                undefinedKeys[i] = list[i].Key;
            }
            return keys.ToArray();
        }
    }
}
