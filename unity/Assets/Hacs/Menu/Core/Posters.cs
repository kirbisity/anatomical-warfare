using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>The backdrop's pace in seconds (menubackdrop.js MENU_BACKDROP_PACE): a poster held Hold, crossfaded over Fade, drifting Drift; Embers is a count.</summary>
    public readonly struct BackdropPace
    {
        public BackdropPace(float hold, float fade, float drift, int embers)
        {
            Hold = hold;
            Fade = fade;
            Drift = drift;
            Embers = embers;
        }

        public float Hold { get; }
        public float Fade { get; }
        public float Drift { get; }
        public int Embers { get; }
    }

    /// <summary>posters.json: the poster files by battle key, the posters each screen draws from (MENU_POSTERS) and the pace.</summary>
    public sealed class Posters
    {
        private readonly Dictionary<string, string> _files;
        private readonly Dictionary<string, IReadOnlyList<string>> _groups;

        private Posters(Dictionary<string, string> files, Dictionary<string, IReadOnlyList<string>> groups, BackdropPace pace)
        {
            _files = files;
            _groups = groups;
            Pace = pace;
        }

        public BackdropPace Pace { get; }

        /// <summary>The poster's file name (e.g. "agincourt.png"); null when the key has none.</summary>
        public string File(string key) => key != null && _files.TryGetValue(key, out string file) ? file : null;

        /// <summary>The poster keys of a screen's group; a group not listed takes "home", as menuPostersFor does.</summary>
        public IReadOnlyList<string> Group(string name) => _groups.TryGetValue(name ?? "", out IReadOnlyList<string> keys) ? keys : _groups["home"];

        public static Posters FromJson(string postersJson)
        {
            var root = Json.Object(Json.Parse(postersJson), "posters.json");
            var files = new Dictionary<string, string>();
            foreach (var pair in Json.Object(root["files"], "files")) files[pair.Key] = Json.String(pair.Value, "file " + pair.Key);

            var groups = new Dictionary<string, IReadOnlyList<string>>();
            foreach (var pair in Json.Object(root["menuPosters"], "menuPosters"))
            {
                var keys = new List<string>();
                foreach (object key in Json.Array(pair.Value, "menuPosters " + pair.Key)) keys.Add(Json.String(key, "poster key"));
                groups[pair.Key] = keys;
            }
            if (!groups.ContainsKey("home")) throw new FormatException("menuPosters has no home group");

            var pace = Json.Object(root["backdropPace"], "backdropPace");
            return new Posters(files, groups, new BackdropPace(Number(pace, "hold"), Number(pace, "fade"), Number(pace, "drift"), (int)Number(pace, "embers")));
        }

        private static float Number(Dictionary<string, object> o, string key) =>
            o.TryGetValue(key, out object v) && v is double d ? (float)d : throw new FormatException("backdropPace." + key + " is not a number");
    }
}
