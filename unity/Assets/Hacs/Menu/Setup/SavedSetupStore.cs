using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The player's named side setups and "My fighters" (savedsetups.js's store), kept in Prefs under <see cref="StorageKey"/> (the game's prefix, as Hacs.Prefs.PrefKeys; a new key, nothing old to copy) as the web keeps them in the
    /// browser: one JSON text of every entry (Hacs.Content.SetupShelf). The store is two delegates (the UI hands PlayerPrefs in, a test a string), so this
    /// stays pure; each call reads the text anew and writes it back, so what another screen kept is seen. Also the codes, read as the content reads them
    /// (an old faction key made current, a fighter only with a style the game knows): <see cref="SetupCode"/>, <see cref="SetupFromCode"/>,
    /// <see cref="FighterCode"/>, <see cref="FighterFromCode"/>; a code that will not read back is null, never an error.
    /// </summary>
    public sealed class SavedSetupStore
    {
        /// <summary>savedsetups.js SAVED_SETUPS.storageKey.</summary>
        public const string StorageKey = "anatomical-warfare.setups.v1";

        private readonly GameContent _content;
        private readonly Func<string> _read;
        private readonly Action<string> _write;
        private readonly Func<double> _clock;

        /// <param name="read">The stored text, or null/empty for none.</param>
        /// <param name="write">Stores the text.</param>
        /// <param name="clock">Now in ms since 1970 (Date.now()); null: the system's.</param>
        public SavedSetupStore(GameContent content, Func<string> read, Action<string> write, Func<double> clock = null)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _write = write ?? throw new ArgumentNullException(nameof(write));
            _clock = clock ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        }

        private SetupShelf Shelf()
        {
            var shelf = new SetupShelf(_content.PolityKey, _content.IsStyle);
            string text = null;
            try { text = _read(); } catch (Exception) { /* an unreadable store is an empty one */ }
            shelf.Read(text);
            return shelf;
        }

        private bool Keep(SetupShelf shelf)
        {
            try { _write(shelf.ToJson()); return true; } catch (Exception) { return false; }
        }

        // ---- named side setups ----

        /// <summary>The setups kept (not the fighters), newest first.</summary>
        public IReadOnlyList<SetupEntry> List() => Shelf().Setups();

        /// <summary>Keep a side's setup under <paramref name="name"/> (one of that name is replaced); false for a blank name or where the store will not keep it.</summary>
        public bool Save(string name, SetupSide side)
        {
            SetupShelf shelf = Shelf();
            return shelf.Save(name, side, _clock()) && Keep(shelf);
        }

        /// <summary>The setup kept under <paramref name="name"/>, or null.</summary>
        public SetupSide Load(string name) => Shelf().Load(name);

        /// <summary>Forget the setup (or fighter) kept under <paramref name="name"/>.</summary>
        public bool Delete(string name)
        {
            SetupShelf shelf = Shelf();
            shelf.Delete(name);
            return Keep(shelf);
        }

        // ---- my fighters ----

        /// <summary>The fighters kept, newest first.</summary>
        public IReadOnlyList<KeptFighter> Fighters() => Shelf().Fighters();

        /// <summary>Keep a fighter under his title (or "title 2" and on where it is taken); the name kept, or null where the store will not keep it.</summary>
        public string SaveFighter(SavedFighter fighter)
        {
            SetupShelf shelf = Shelf();
            string name = shelf.SaveFighter(fighter, _clock());
            return Keep(shelf) ? name : null;
        }

        // ---- the codes ----

        /// <summary>A setup's code (savedsetups.js setupCode): the text the web game reads too.</summary>
        public static string SetupCode(SetupSide side) => SavedSetups.SetupCode(side);

        /// <summary>The setup a code holds (setupFromCode), or null for a code that is not one.</summary>
        public static SetupSide SetupFromCode(GameContent content, string code) =>
            SavedSetups.SetupFromCode(code, (content ?? throw new ArgumentNullException(nameof(content))).PolityKey);

        /// <summary>A lone fighter's code (fighterCode).</summary>
        public static string FighterCode(SavedFighter fighter) => SavedSetups.FighterCode(fighter);

        /// <summary>The fighter a code holds (fighterFromCode), or null for a code that is not one (a whole side's code gives its general).</summary>
        public static SavedFighter FighterFromCode(GameContent content, string code)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            return SavedSetups.FighterFromCode(code, content.IsStyle, content.PolityKey);
        }
    }
}
