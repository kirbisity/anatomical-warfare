using System;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The custom battle kept last (custombattle.js readCustomBattle / writeCustomBattle): the battle file (ground, factions, each side's men) as
    /// <see cref="MusterSheet.Save"/> wrote it, in Prefs under <see cref="StorageKey"/>. Two delegates, as <see cref="SavedSetupStore"/> (the router hands
    /// PlayerPrefs in). It is its own text beside the saved sides, since a side's setup holds no ground. An unreadable or missing entry is no memory.
    /// </summary>
    public sealed class LastCustomBattle
    {
        public const string StorageKey = "anatomical-warfare.custom.last.v1";

        private readonly Func<string> _read;
        private readonly Action<string> _write;

        public LastCustomBattle(Func<string> read, Action<string> write)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _write = write ?? throw new ArgumentNullException(nameof(write));
        }

        /// <summary>The battle file kept (JSON text), or null for none.</summary>
        public string Read()
        {
            try
            {
                string text = _read();
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public bool Exists => Read() != null;

        /// <summary>Keeps the battle file; false where the store will not.</summary>
        public bool Keep(string battleJson)
        {
            if (string.IsNullOrWhiteSpace(battleJson)) return false;
            try { _write(battleJson); return true; } catch (Exception) { return false; }
        }
    }
}
