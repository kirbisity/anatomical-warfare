using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// Keys by object identity, as a JS Map keys objects, whatever a type's Equals says. For OrderedMap(comparer). The hash is a
    /// number given to each object the first time it is asked for (held weakly), so no object's own hash is read.
    /// </summary>
    public sealed class ReferenceComparer : IEqualityComparer<object>
    {
        private sealed class Number
        {
            public int Value;
        }

        private readonly ConditionalWeakTable<object, Number> _numbers = new ConditionalWeakTable<object, Number>();
        private int _next;

        public new bool Equals(object a, object b) => ReferenceEquals(a, b);

        public int GetHashCode(object value)
        {
            if (value == null) return 0;
            if (_numbers.TryGetValue(value, out Number number)) return number.Value;
            number = new Number { Value = ++_next };
            _numbers.Add(value, number);
            return number.Value;
        }
    }
}
