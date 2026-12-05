using System.Collections;
using System.Collections.Generic;

namespace Hacs.Sim.Foundation
{
    /// <summary>A JS Set: insertion order, adding a present value keeps its place, live enumeration as <see cref="OrderedMap{K,V}"/>.</summary>
    public sealed class OrderedSet<T> : IEnumerable<T>
    {
        private readonly OrderedMap<T, bool> _map = new OrderedMap<T, bool>();

        public int Count => _map.Count;

        public bool Contains(T value) => _map.ContainsKey(value);

        /// <summary>Set.prototype.add; true if it was not there.</summary>
        public bool Add(T value)
        {
            bool added = !_map.ContainsKey(value);
            _map[value] = true;
            return added;
        }

        public bool Remove(T value) => _map.Remove(value);

        public void Clear() => _map.Clear();

        public IEnumerator<T> GetEnumerator()
        {
            foreach (var pair in _map) yield return pair.Key;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
