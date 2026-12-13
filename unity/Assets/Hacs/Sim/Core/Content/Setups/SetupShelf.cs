// src/savedsetups.js's store (savedSetups, saveSetup, loadSavedSetup, deleteSetup, savedFighters, saveFighter), as the store's text in and out: the
// browser's `{ [name]: { code, faction, allies?, men, saved, fighter? } }` as JSON, in the web's own shape, so a store copied from the web game reads
// here. Named side setups and "My fighters" share it: a fighter is an entry marked `fighter`, so the setup list leaves him out and the fighter list
// shows only him. The shelf keeps no clock and no storage: the caller hands the time (Date.now(), ms) and writes the text (ToJson) where it keeps it
// (Menu/Setup/SavedSetupStore: Prefs).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>One kept entry as a list shows it.</summary>
    public sealed class SetupEntry
    {
        public string Name;
        public string Code;
        public string Faction;
        public List<string> Allies = new List<string>();
        /// <summary>How many men it holds.</summary>
        public int Men;
        /// <summary>When it was kept (ms since 1970), 0 for none.</summary>
        public double Saved;
        public bool Fighter;
    }

    /// <summary>A kept fighter of the "My fighters" list.</summary>
    public sealed class KeptFighter
    {
        public string Name;
        public double Saved;
        public SavedFighter Fighter;
    }

    public sealed class SetupShelf
    {
        private readonly Func<string, string> _polityKey;
        private readonly Func<string, bool> _isStyle;
        private SetupValue _kept = SetupValue.NewObject();

        /// <param name="polityKey">factions.js polityKey (null: keys as they are).</param>
        /// <param name="isStyle">Whether a key is a fighting style of moves.js STYLES (a fighter's code is read only where it is).</param>
        public SetupShelf(Func<string, string> polityKey, Func<string, bool> isStyle)
        {
            _polityKey = polityKey;
            _isStyle = isStyle;
        }

        /// <summary>savedSetups: reads the store's text (null, empty or unreadable text is an empty shelf, never an error).</summary>
        public void Read(string text)
        {
            _kept = SetupValue.NewObject();
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                SetupValue kept = SetupValue.Parse(text);
                if (kept.IsPlain) _kept = kept;
            }
            catch (FormatException)
            {
            }
        }

        /// <summary>The store's text as it is kept now (JSON.stringify of the store).</summary>
        public string ToJson() => _kept.Stringify();

        private static SetupEntry EntryOf(string name, SetupValue raw)
        {
            var entry = new SetupEntry { Name = name, Code = raw.TextOf("code"), Faction = raw.TextOf("faction") };
            SetupValue allies = raw.Get("allies");
            if (allies != null && allies.IsArray)
                for (int i = 0; i < allies.Items.Count; i++) if (allies.Items[i].IsText) entry.Allies.Add(allies.Items[i].Str);
            SetupValue men = raw.Get("men");
            entry.Men = men != null && men.IsNumber && men.Num >= 0 && men.Num < int.MaxValue ? (int)men.Num : 0;
            SetupValue saved = raw.Get("saved");
            entry.Saved = saved != null && saved.IsNumber && !double.IsNaN(saved.Num) ? saved.Num : 0;
            SetupValue fighter = raw.Get("fighter");
            entry.Fighter = fighter != null && fighter.Truthy;
            return entry;
        }

        /// <summary>The kept entries in the store's order (setups and fighters both).</summary>
        public List<SetupEntry> Entries()
        {
            var list = new List<SetupEntry>();
            foreach (KeyValuePair<string, SetupValue> member in _kept.Members) // js-for-of
                if (member.Value.IsPlain) list.Add(EntryOf(member.Key, member.Value));
            return list;
        }

        /// <summary>The setups kept (not the fighters), newest first (musterpanel.js's list: sorted by `saved`, ties in the store's order).</summary>
        public List<SetupEntry> Setups()
        {
            var list = new List<SetupEntry>();
            List<SetupEntry> all = Entries();
            for (int i = 0; i < all.Count; i++) if (!all[i].Fighter) list.Add(all[i]);
            Js.StableSort(list, (a, b) => b.Saved - a.Saved);
            return list;
        }

        /// <summary>saveSetup: keep a side's setup under `name` (one already of that name is replaced); false for a blank name.</summary>
        public bool Save(string name, SetupSide side, double nowMs)
        {
            string key = (name ?? "").Trim();
            if (key.Length == 0 || side == null) return false;
            SetupValue entry = SetupValue.NewObject().Set("code", SavedSetups.SetupCode(side)).Set("faction", SetupValue.Of(side.Faction));
            if (side.Allies != null && side.Allies.Count > 0)
            {
                SetupValue allies = SetupValue.NewArray();
                for (int i = 0; i < side.Allies.Count; i++) allies.Add(SetupValue.Of(side.Allies[i]));
                entry.Set("allies", allies);
            }
            entry.Set("men", side.Men.Count).Set("saved", nowMs);
            _kept.Members[key] = entry;
            return true;
        }

        /// <summary>loadSavedSetup: the setup kept under `name` (trimmed), or null.</summary>
        public SetupSide Load(string name)
        {
            string key = (name ?? "").Trim();
            SetupValue raw = _kept.Get(key);
            string code = raw != null && raw.IsPlain ? raw.TextOf("code") : null;
            return code == null ? null : SavedSetups.SetupFromCode(code, _polityKey);
        }

        /// <summary>deleteSetup: forget the entry kept under `name` (as given); true always, as the web's, even where there was none.</summary>
        public bool Delete(string name)
        {
            if (name != null) _kept.Members.Remove(name);
            return true;
        }

        /// <summary>savedFighters: the fighters kept, newest first.</summary>
        public List<KeptFighter> Fighters()
        {
            var list = new List<KeptFighter>();
            List<SetupEntry> all = Entries();
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].Fighter || all[i].Code == null) continue;
                SavedFighter fighter = SavedSetups.FighterFromCode(all[i].Code, _isStyle, _polityKey);
                if (fighter != null) list.Add(new KeptFighter { Name = all[i].Name, Saved = all[i].Saved, Fighter = fighter });
            }
            Js.StableSort(list, (a, b) => b.Saved - a.Saved);
            return list;
        }

        /// <summary>saveFighter: keep a fighter under his title, or "title 2" and on where it is taken; the name kept.</summary>
        public string SaveFighter(SavedFighter fighter, double nowMs)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            string title = fighter.Title;
            string baseName = (string.IsNullOrEmpty(title) ? fighter.Inputs?.TextOf("name") ?? "" : title).Trim();
            if (baseName.Length == 0) baseName = "Fighter";
            string name = baseName;
            for (int n = 2; _kept.Get(name) != null && _kept.Get(name).Truthy; n++) name = baseName + " " + Js.NumberToString(n);
            _kept.Members[name] = SetupValue.NewObject().Set("code", SavedSetups.FighterCode(fighter)).Set("faction", SetupValue.Of(fighter.Faction))
                .Set("men", 1).Set("saved", nowMs).Set("fighter", true);
            return name;
        }
    }
}
