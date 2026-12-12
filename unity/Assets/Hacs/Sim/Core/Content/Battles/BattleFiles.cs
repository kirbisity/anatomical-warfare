// Battle files (C-CUT, PARITY D57; unity/Docs~/lead/CONTENT-PACK.md section 4): a battle the content pack offers as one data file and no
// code. A battle file is a custom battle as the custom battle screen keeps it (custombattle.js writeCustomBattle, CustomBattles.
// WriteCustomBattle): its map, factions and two sides, each side savedsetups.js's setup (its men by unit id or by their full inputs, where
// each stands, its leader, its units' edits), in an envelope `{ "version": 1, "kind": "battle", "battle": {...} }`. Its key is its file name.
// Loading settles it (SettleBattle); fighting it is CustomSetup and the world any custom battle makes.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class BattleFiles
    {
        /// <summary>The pack's folder of battle files.</summary>
        public const string Folder = "battles";

        /// <summary>A battle file's `kind`.</summary>
        public const string Kind = "battle";

        private readonly DataFolder[] _folders;

        /// <summary>The battle files of <paramref name="folders"/>, in that order (the pack's, then a player's own saved ones).</summary>
        public BattleFiles(params DataFolder[] folders)
        {
            if (folders == null || folders.Length == 0) throw new ArgumentException("battle files come from at least one folder");
            _folders = new DataFolder[folders.Length];
            for (int i = 0; i < folders.Length; i++) _folders[i] = folders[i] ?? throw new ArgumentNullException(nameof(folders));
        }

        /// <summary>The game's content pack's battle files.</summary>
        public static BattleFiles Load() => new BattleFiles(DataFolder.Content());

        /// <summary>The battles' keys: each folder's files sorted ordinal by name, the folders in their order. A key in two folders is refused.</summary>
        public List<string> Keys()
        {
            var keys = new List<string>();
            for (int f = 0; f < _folders.Length; f++)
            {
                List<string> names = _folders[f].List(Folder);
                for (int i = 0; i < names.Count; i++)
                {
                    string key = names[i].Substring(0, names[i].Length - ".json".Length);
                    PathOf(key); // (a file named otherwise is refused by its name)
                    if (keys.Contains(key)) throw new FormatException("the battle " + key + " is in two folders");
                    keys.Add(key);
                }
            }
            return keys;
        }

        /// <summary>The battles the game offers: SCENARIOS' levels in the module's order, then the battle files in theirs; a file named as a level is refused.</summary>
        public List<string> List(Scenarios scenarios)
        {
            List<string> all = scenarios.Keys();
            List<string> files = Keys();
            for (int i = 0; i < files.Count; i++)
            {
                if (all.Contains(files[i])) throw new FormatException("the battle file " + files[i] + " is named as a scenario level");
                all.Add(files[i]);
            }
            return all;
        }

        /// <summary>The file's `battle` node, its version and kind checked.</summary>
        public DataNode Node(string key)
        {
            string path = PathOf(key);
            for (int f = 0; f < _folders.Length; f++)
            {
                if (!_folders[f].Has(path)) continue;
                DataNode root = _folders[f].Parse(path);
                if (!root.Has("kind") || !root["kind"].IsString || root["kind"].Text() != Kind) throw new FormatException(path + ": kind is not \"" + Kind + "\"");
                if (!root.Has("battle") || !root["battle"].IsObject) throw new FormatException(path + ": no battle object");
                return root["battle"];
            }
            throw new ArgumentException("no battle file " + key);
        }

        /// <summary>The battle <paramref name="key"/>, settled as the custom battle screen reads a kept one (readCustomBattle).</summary>
        public LevelPlain Read(string key, CustomBattles custom) => custom.SettleBattle(LevelPlain.From(Node(key)));

        /// <summary>A battle file's text: <paramref name="battleJson"/> (a custom battle's JSON, as WriteCustomBattle writes it) in the envelope, in the pack's layout.</summary>
        public static string Text(string battleJson) =>
            DataWrite.Pretty(Data.Parse("{\"version\":1,\"kind\":\"" + Kind + "\",\"battle\":" + battleJson + "}", "battle"));

        /// <summary>Writes <paramref name="battle"/> to <paramref name="folder"/> as the battle <paramref name="key"/> (settled, as the screen keeps it).</summary>
        public static void Write(DataFolder folder, string key, LevelPlain battle, CustomBattles custom)
        {
            if (!custom.WriteCustomBattle(battle, Storage(folder, key))) throw new InvalidOperationException("the battle " + key + " could not be written");
        }

        /// <summary>
        /// The custom battle screen's store as one battle file (ICustomStorage): `WriteCustomBattle(battle, Storage(folder, key))` saves the
        /// battle as that file, `ReadCustomBattle(Storage(folder, key))` reads it back (or a first visit's battle where there is none).
        /// </summary>
        public static ICustomStorage Storage(DataFolder folder, string key) => new FileStorage(folder, PathOf(key));

        private static string PathOf(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("a battle's key is its file name: small letters, digits, '-' and '_' (no capitals: two names one case apart are one file on NTFS, two elsewhere)");
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool plain = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!plain) throw new ArgumentException("a battle's key is its file name: small letters, digits, '-' and '_' (no capitals: two names one case apart are one file on NTFS, two elsewhere): " + key);
            }
            return Folder + "/" + key + ".json";
        }

        private sealed class FileStorage : ICustomStorage
        {
            private readonly DataFolder _folder;
            private readonly string _path;

            public FileStorage(DataFolder folder, string path)
            {
                _folder = folder ?? throw new ArgumentNullException(nameof(folder));
                _path = path;
            }

            public string GetItem(string key) => _folder.Has(_path) ? DataWrite.Pretty(_folder.Parse(_path)["battle"]) : null;

            public void SetItem(string key, string value) => _folder.Write(_path, Text(value));
        }
    }
}
