using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The shared settings someone borrows for as long as he plays (a story: the hour, the weather, a place's night, the camera's stand), and what each of them was before. A setting is changed through
    /// here and no other way, so that whatever was changed is known, and <see cref="GiveBack"/> puts back all of it at once, the last lent first: nothing of it has to be remembered a second time
    /// where it ends. Pure (no UnityEngine).
    /// </summary>
    public sealed class Lent
    {
        private readonly List<Action> _back = new List<Action>();

        /// <summary>How many settings are lent now.</summary>
        public int Count => _back.Count;

        /// <summary>A setting to <paramref name="value"/> until all is given back.</summary>
        public void Put<T>(Func<T> now, Action<T> set, T value)
        {
            T was = now();
            _back.Add(() => set(was));
            set(value);
        }

        /// <summary>A table's row to <paramref name="value"/>: given back as the row that was there, or to none where there was none.</summary>
        public void Row<TKey, TValue>(IDictionary<TKey, TValue> table, TKey key, TValue value)
        {
            bool had = table.TryGetValue(key, out TValue was);
            _back.Add(() => { if (had) table[key] = was; else table.Remove(key); });
            table[key] = value;
        }

        /// <summary>What is switched on now and off when all is given back (a shader's setting, which nobody reads back).</summary>
        public void Switch(Action on, Action off)
        {
            _back.Add(off);
            on();
        }

        /// <summary>Everything as it was before. Called again, or with nothing lent, it does nothing.</summary>
        public void GiveBack()
        {
            for (int i = _back.Count - 1; i >= 0; i--) _back[i]();
            _back.Clear();
        }
    }
}
