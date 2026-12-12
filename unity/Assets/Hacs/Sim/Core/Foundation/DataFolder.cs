// A folder of data files, the content pack's reader (C-CUT, PARITY D57; unity/Docs~/lead/CONTENT-PACK.md section 3). Files are named by
// paths with '/' under the folder's root. A folder's listing is sorted ordinal by name, so the load order is the same on every machine and
// file system (NTFS lists case-insensitively, others in no order). No static state: Content() finds the pack each time it is asked.
using System;
using System.Collections.Generic;
using System.IO;

namespace Hacs.Sim.Foundation
{
    public sealed class DataFolder
    {
        /// <summary>The environment variable naming the content pack's folder (the player's start-up hook sets it to StreamingAssets/Content).</summary>
        public const string Variable = "HACS_CONTENT";

        /// <summary>The pack's folder under a Unity project.</summary>
        public const string ProjectPath = "Assets/StreamingAssets/Content";

        private readonly string _root;
        private readonly OrderedMap<string, string> _texts;

        private DataFolder(string root, OrderedMap<string, string> texts)
        {
            _root = root;
            _texts = texts;
        }

        /// <summary>The folder's full path; null for texts held in memory.</summary>
        public string Root => _root;

        /// <summary>The folder at <paramref name="root"/>, which must exist.</summary>
        public static DataFolder At(string root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException("no data folder at " + root);
            return new DataFolder(Path.GetFullPath(root), null);
        }

        /// <summary>A folder of texts held in memory, by path (a copy of <paramref name="texts"/>): a test's, or a pack made in code.</summary>
        public static DataFolder OfTexts(OrderedMap<string, string> texts)
        {
            var copy = new OrderedMap<string, string>();
            foreach (KeyValuePair<string, string> text in texts) copy[Clean(text.Key)] = text.Value; // js-for-of
            return new DataFolder(null, copy);
        }

        /// <summary>
        /// The game's content pack: the folder <see cref="Variable"/> names if it is set; else Assets/StreamingAssets/Content of the first Unity
        /// project (a folder holding Assets/Hacs/Sim, or unity/ beside it) above the working directory or above this assembly's (the editor's
        /// project, dotnet-sim's output). A project without the folder fails by its name; a project further up is never read in its place.
        /// </summary>
        public static DataFolder Content()
        {
            string given = Environment.GetEnvironmentVariable(Variable);
            if (!string.IsNullOrEmpty(given)) return At(given);
            string[] starts = { Environment.CurrentDirectory, AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                for (DirectoryInfo dir = new DirectoryInfo(starts[s]); dir != null; dir = dir.Parent)
                {
                    string[] roots = { dir.FullName, Path.Combine(dir.FullName, "unity") };
                    for (int r = 0; r < roots.Length; r++)
                    {
                        if (!Directory.Exists(Path.Combine(roots[r], "Assets", "Hacs", "Sim"))) continue;
                        string pack = Path.Combine(roots[r], "Assets", "StreamingAssets", "Content");
                        if (!Directory.Exists(pack)) throw new DirectoryNotFoundException("the Unity project " + roots[r] + " has no content pack (" + ProjectPath + ")");
                        return At(pack);
                    }
                }
            }
            throw new DirectoryNotFoundException("no content pack: " + Variable + " is not set and no Unity project is above " + Environment.CurrentDirectory);
        }

        /// <summary>Whether the folder holds the file <paramref name="path"/>.</summary>
        public bool Has(string path) => _texts != null ? _texts.ContainsKey(Clean(path)) : File.Exists(FullPath(path));

        /// <summary>The text of the file <paramref name="path"/> (UTF-8); a missing file throws FileNotFoundException naming it.</summary>
        public string Read(string path)
        {
            if (_texts == null) return File.ReadAllText(FullPath(path));
            if (_texts.TryGetValue(Clean(path), out string text)) return text;
            throw new FileNotFoundException("the data folder holds no " + path, path);
        }

        /// <summary>The file <paramref name="path"/> read as a data file (Data.Parse: version 1), its nodes' paths starting with its path.</summary>
        public DataNode Parse(string path) => Data.Parse(Read(path), path);

        /// <summary>The names of the folder's <c>*.json</c> files directly under <paramref name="folder"/> ("" the root), sorted ordinal; none if it is missing.</summary>
        public List<string> List(string folder)
        {
            string head = Clean(folder);
            var names = new List<string>();
            if (_texts == null)
            {
                string dir = head.Length == 0 ? _root : FullPath(head);
                if (Directory.Exists(dir))
                {
                    string[] files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < files.Length; i++) names.Add(Path.GetFileName(files[i]));
                }
            }
            else
            {
                string prefix = head.Length == 0 ? "" : head + "/";
                foreach (KeyValuePair<string, string> text in _texts) // js-for-of
                {
                    string key = text.Key;
                    if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string name = key.Substring(prefix.Length);
                    if (name.IndexOf('/') < 0 && name.EndsWith(".json", StringComparison.Ordinal)) names.Add(name);
                }
            }
            SortOrdinal(names);
            return names;
        }

        /// <summary>Writes <paramref name="text"/> to the file <paramref name="path"/> (its folder made if missing); texts held in memory are replaced.</summary>
        public void Write(string path, string text)
        {
            if (_texts != null)
            {
                _texts[Clean(path)] = text;
                return;
            }
            string full = FullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, text);
        }

        /// <summary>Sorts names by their UTF-16 code units (string.CompareOrdinal), stably.</summary>
        public static void SortOrdinal(List<string> names) => Js.StableSort(names, new Comparison<string>((a, b) => string.CompareOrdinal(a, b)));

        private string FullPath(string path)
        {
            string clean = Clean(path);
            string[] parts = clean.Split('/');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0 || parts[i] == "." || parts[i] == "..") throw new ArgumentException("a data file's path is plain names under the folder: " + path);
            return Path.Combine(_root, Path.Combine(parts));
        }

        private static string Clean(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            return path.Replace('\\', '/').Trim('/');
        }
    }
}
