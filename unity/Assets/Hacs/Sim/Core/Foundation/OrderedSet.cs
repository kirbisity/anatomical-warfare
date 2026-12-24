using System.Collections;
using System.Collections.Generic;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// A JS Set: insertion order, adding a present value keeps its place, live enumeration as <see cref="OrderedMap{K,V}"/>. Null is a value
    /// like any other, as in a JS Set (a stroke's null target in ai.js:1122 perceptionOf's `engaged`).
    /// </summary>
    public sealed class OrderedSet<T> : IEnumerable<T>
    {
        private readonly OrderedMap<T, bool> _map = new OrderedMap<T, bool>();

        public int Count => _map.Count;

        public bool Contains(T value) => _map.ContainsKey(value);

        /// <summary>The set's slots walked in insertion order without an enumerator, as <see cref="OrderedMap{K,V}.Slots"/>.</summary>
        public int Slots => _map.Slots;

        /// <summary>The value in <paramref name="slot"/>, false for a removed value's hole. See <see cref="OrderedMap{K,V}.TryAt"/>.</summary>
        public bool TryAt(int slot, out T value) => _map.TryAt(slot, out value, out bool _);

        /// <summary>Set.prototype.add; true if it was not there.</summary>
        public bool Add(T value)
        {
            bool added = !_map.ContainsKey(value);
            _map[value] = true;
            return added;
        }

        public bool Remove(T value) => _map.Remove(value);

        public void Clear() => _map.Clear();

        public Enumerator GetEnumerator() => new Enumerator(_map.GetEnumerator());

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<T>
        {
            private OrderedMap<T, bool>.Enumerator _of;

            internal Enumerator(OrderedMap<T, bool>.Enumerator of) { _of = of; }

            public T Current => _of.Current.Key;

            object IEnumerator.Current => Current;

            public bool MoveNext() => _of.MoveNext();

            public void Dispose() => _of.Dispose();

            void IEnumerator.Reset() => throw new System.NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
