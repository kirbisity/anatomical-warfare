using System;
using System.Collections.Generic;
using Hacs.Content;

namespace Hacs.Menu.Setup
{
    /// <summary>One saved side as the battle setup lists it: its name, how many men it has, its faction.</summary>
    public sealed class SavedSide
    {
        public readonly string Name, Faction;
        public readonly int Men;

        public SavedSide(string name, int men, string faction)
        {
            Name = name;
            Men = men;
            Faction = faction;
        }
    }

    /// <summary>
    /// What the battle setup does with saved sides (savedsetups.js on the muster screen): keep the side being edited under a name, load a kept side into
    /// it, forget one, copy the side as a code, put a code's side in. Plain calls over a <see cref="MusterSheet"/> and a <see cref="SavedSetupStore"/>; the
    /// screen only shows the answers. A refused call (a blank name, a code that is not one) returns false or null and changes nothing.
    /// </summary>
    public sealed class SideSaves
    {
        private readonly MusterSheet _sheet;
        private readonly SavedSetupStore _store;

        public SideSaves(MusterSheet sheet, SavedSetupStore store)
        {
            _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>The sides kept, newest first.</summary>
        public IReadOnlyList<SavedSide> List()
        {
            var list = new List<SavedSide>();
            foreach (SetupEntry entry in _store.List()) if (!entry.Fighter) list.Add(new SavedSide(entry.Name, entry.Men, entry.Faction)); // js-for-of
            return list;
        }

        /// <summary>Keeps the side under <paramref name="name"/> (one of that name is replaced); false for a blank name, a side with no men, or a store that will not keep it.</summary>
        public bool Save(string corner, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || _sheet.Count(corner) == 0) return false;
            return _store.Save(name.Trim(), _sheet.SideSetup(corner));
        }

        /// <summary>Puts the side kept under <paramref name="name"/> in place of the side's men; how many men it has now, or -1 where none is kept by that name.</summary>
        public int Load(string corner, string name)
        {
            SetupSide kept = _store.Load(name);
            return kept == null ? -1 : _sheet.LoadSide(corner, kept);
        }

        /// <summary>Forgets the side kept under <paramref name="name"/>.</summary>
        public bool Delete(string name) => _store.Delete(name);

        /// <summary>The side as a code to copy.</summary>
        public string Code(string corner) => SavedSetupStore.SetupCode(_sheet.SideSetup(corner));

        /// <summary>Puts the side a code holds in place of the side's men; how many men it has now, or -1 for text that is not a code.</summary>
        public int LoadCode(string corner, string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return -1;
            SetupSide side = _sheet.ReadCode(code.Trim());
            return side == null ? -1 : _sheet.LoadSide(corner, side);
        }
    }
}
