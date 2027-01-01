using System;
using System.Collections.Generic;
using Hacs.Content;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// What a Deadliest Warrior corner does with saved fighters (savedsetups.js My fighters): list the ones kept, pick one, keep the one shown, forget one,
    /// copy a fighter as a code and read a pasted code. Everything the screen holds is a <see cref="FighterPick"/> (opaque to it), a name or a code, so
    /// the screen names no sim type. A refused call returns null or false and changes nothing.
    /// </summary>
    public sealed class MyFighters
    {
        private readonly VersusFighters _fighters;
        private readonly SavedSetupStore _store;

        public MyFighters(VersusFighters fighters, SavedSetupStore store)
        {
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>The names of the fighters kept, newest first.</summary>
        public IReadOnlyList<string> Names()
        {
            var names = new List<string>();
            foreach (KeptFighter kept in _store.Fighters()) names.Add(kept.Name); // js-for-of
            return names;
        }

        /// <summary>The fighters kept, by the people each is of.</summary>
        public PickList Picks()
        {
            var kept = new List<(string, string)>();
            foreach (KeptFighter each in _store.Fighters()) kept.Add((each.Name, each.Fighter.Faction)); // js-for-of
            return _fighters.Picks.Kept(kept);
        }

        /// <summary>The fighter kept under <paramref name="name"/> as a pick, or null.</summary>
        public FighterPick Kept(string name)
        {
            foreach (KeptFighter kept in _store.Fighters()) if (kept.Name == name) return FighterPick.Kept(kept.Fighter); // js-for-of
            return null;
        }

        /// <summary>The fighter's title (a roster fighter's name).</summary>
        public string TitleOf(FighterPick pick) => pick.IsSaved ? pick.Saved.Title : _fighters.Fighters[pick.Index].Name;

        /// <summary>Keeps the fighter under his title ("title 2" and on where it is taken); the name kept, or null where the store will not keep it.</summary>
        public string Save(FighterPick pick) => pick == null ? null : _store.SaveFighter(SavedOf(pick));

        /// <summary>Forgets the fighter kept under <paramref name="name"/>.</summary>
        public bool Delete(string name) => name != null && _store.Delete(name);

        /// <summary>The fighter's code to copy.</summary>
        public string Code(FighterPick pick) => pick == null ? null : _fighters.Code(SavedOf(pick));

        /// <summary>The fighter a code holds as a pick, or null for text that is not a fighter's code.</summary>
        public FighterPick FromCode(string code)
        {
            SavedFighter fighter = _fighters.FromCode(code);
            return fighter == null ? null : FighterPick.Kept(fighter);
        }

        // (what was chosen for him, riding and armour, is part of the fighter kept or copied)
        private SavedFighter SavedOf(FighterPick pick) => pick.Kit != null ? _fighters.Kits.Baked(pick) : pick.IsSaved ? pick.Saved : _fighters.Saved(pick.Index);
    }
}
