using Hacs.Prefs;
using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// The war open last, kept so Battle Mode opens on it again after a battle (src/menu.js keepBranch / openBranch): for the session, and as the page does
    /// ("as a nicety, in this browser") in the player's own store, under <see cref="StorageKey"/>. The store is two delegates (the UI hands PlayerPrefs in,
    /// a test a dictionary), so this stays pure.
    /// </summary>
    public sealed class BranchMemory
    {
        /// <summary>menu.js BRANCH_KEY.</summary>
        public const string StorageKey = PrefKeys.BattleBranch;

        private readonly Action<string> _write;

        /// <param name="read">The stored key, or null/empty for none.</param>
        /// <param name="write">Stores a key; null removes it.</param>
        public BranchMemory(Func<string> read, Action<string> write)
        {
            _write = write;
            string kept = null;
            try { kept = read?.Invoke(); } catch (Exception) { /* kept for the session only */ }
            Open = string.IsNullOrEmpty(kept) ? null : kept;
        }

        /// <summary>The war open (menu.js `openBranch`), or null for the list of wars.</summary>
        public string Open { get; private set; }

        /// <summary>menu.js keepBranch(key): null clears it.</summary>
        public void Keep(string key)
        {
            Open = string.IsNullOrEmpty(key) ? null : key;
            try { _write?.Invoke(Open); } catch (Exception) { /* kept for the session only */ }
        }

        /// <summary>
        /// menu.js levels()'s first lines: the war to open on, if the one kept still exists; otherwise the kept one is forgotten (`keepBranch(null)`) and null
        /// is returned, for the list of wars.
        /// </summary>
        public War Resolve(IReadOnlyList<War> wars)
        {
            foreach (War war in wars) if (war.Key == Open) return war;
            Keep(null);
            return null;
        }
    }

    /// <summary>Where a press on a battle's card goes (menu.js branchScreen's `game.level(key)`), as far as this port has a screen for it.</summary>
    public enum BattleRoute
    {
        /// <summary>No screen of this port plays it: the live path runs only the duels of <see cref="Duels"/> (the battle itself is a later slice).</summary>
        None,
        /// <summary>A live duel of the menu stands for it.</summary>
        LiveDuel,
        /// <summary>A card of <see cref="Duels"/> stands for it but says it is not live yet.</summary>
        NotLive,
    }

    /// <summary>The war screen's pure rules: where a battle goes, which glyph its card has, its kicker.</summary>
    public static class BattleRoutes
    {
        public static BattleRoute For(string battleKey)
        {
            Duel duel = Duels.Find(battleKey);
            if (duel == null) return BattleRoute.None;
            return duel.Live ? BattleRoute.LiveDuel : BattleRoute.NotLive;
        }

        /// <summary>The glyph of a battle's card (menu.js branchScreen's table), 'banner' for a battle not in it.</summary>
        public static string Glyph(string battleKey)
        {
            switch (battleKey)
            {
                case "rebellion": return "wheat";
                case "pride": return "glove";
                case "port": return "ship";
                case "agincourt": return "bow";
                case "cerignola": case "pavia": case "canton": return "flame";
                case "otumba": case "cajamarca": case "hattin": return "sun";
                case "sanyuanli": return "rain";
                case "mohi": case "tumu": case "byeokjegwan": return "horse";
                case "ainJalut": case "rhodes": return "moon";
                case "nagashino": return "gun";
                case "sekigahara": return "torii";
                case "pyongyang": case "nanjing": return "pagoda";
                case "ronin47": return "snowflake";
                case "shiroyama": return "blade";
                case "zeelandia": return "anchor";
                case "wokou": return "pennon";
                case "qiJiguang": return "shield";
                case "thirty": return "swords";
                case "malta": return "castle";
                default: return "banner";
            }
        }

        /// <summary>The card's kicker: the date alone, the last part of the place (`tname(pick(level.place)).split(' · ').pop()`).</summary>
        public static string Kicker(string translatedPlace)
        {
            int at = translatedPlace.LastIndexOf(" · ", StringComparison.Ordinal);
            return at < 0 ? translatedPlace : translatedPlace.Substring(at + 3);
        }
    }
}
