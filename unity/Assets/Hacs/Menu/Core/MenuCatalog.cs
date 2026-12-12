using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>The battles and the wars they are grouped into (src/battlebranches.js battleBranches()).</summary>
    public sealed class MenuCatalog
    {
        private readonly List<string> _battleKeys = new List<string>();
        private readonly Dictionary<string, Battle> _battles = new Dictionary<string, Battle>();
        private readonly List<WarData> _wars = new List<WarData>();
        private readonly WarData _other;

        private MenuCatalog(WarData other) { _other = other; }

        public IReadOnlyDictionary<string, Battle> Battles => _battles;

        /// <summary>The title of the Last Stand mode as the source names it (src/lastgate.js LAST_GATE.title); null if not exported.</summary>
        public string LastGateTitle { get; private set; }

        /// <summary>The custom battle's card (src/custombattle.js CUSTOM_BATTLE: its key, which names its poster, and its title); null if not exported.</summary>
        public CustomBattle Custom { get; private set; }

        public static MenuCatalog FromJson(string catalogJson)
        {
            var root = Json.Object(Json.Parse(catalogJson), "catalog");
            var catalog = new MenuCatalog(ReadWar(Json.Object(Get(root, "other"), "catalog.other")));
            catalog.LastGateTitle = root.TryGetValue("lastGateTitle", out object title) ? title as string : null;
            if (root.TryGetValue("custom", out object custom))
            {
                var c = Json.Object(custom, "catalog.custom");
                catalog.Custom = new CustomBattle(Json.String(Get(c, "key"), "custom.key"), Json.String(Get(c, "title"), "custom.title"));
            }

            foreach (var pair in Json.Object(Get(root, "battles"), "catalog.battles"))
            {
                var b = Json.Object(pair.Value, "battle " + pair.Key);
                catalog._battleKeys.Add(pair.Key);
                catalog._battles[pair.Key] = new Battle(
                    pair.Key,
                    Json.String(Get(b, "title"), pair.Key + ".title"),
                    Json.String(Get(b, "place"), pair.Key + ".place"),
                    Get(b, "hasCast") is bool cast && cast,
                    b.TryGetValue("blurb", out object blurb) ? ReadLocalized(blurb, pair.Key + ".blurb") : default,
                    b.TryGetValue("roster", out object roster) ? ReadLocalized(roster, pair.Key + ".roster") : default);
            }

            foreach (object war in Json.Array(Get(root, "wars"), "catalog.wars"))
                catalog._wars.Add(ReadWar(Json.Object(war, "war")));
            return catalog;
        }

        /// <summary>
        /// The wars as shown: each with only the battles the catalog has, the empty ones left out, and "Other battles" last
        /// if any battle is in no war (battleBranches()).
        /// </summary>
        public IReadOnlyList<War> Wars()
        {
            var placed = new HashSet<string>();
            foreach (var war in _wars) foreach (string key in war.Battles) placed.Add(key);

            var shown = new List<War>();
            foreach (var war in _wars)
            {
                var kept = new List<string>();
                foreach (string key in war.Battles) if (_battles.ContainsKey(key)) kept.Add(key);
                if (kept.Count > 0) shown.Add(Build(war, kept));
            }

            var left = new List<string>();
            foreach (string key in _battleKeys) if (!placed.Contains(key)) left.Add(key);
            if (left.Count > 0) shown.Add(Build(_other, left));
            return shown;
        }

        private static War Build(WarData data, List<string> battleKeys) =>
            new War(data.Key, data.Title, data.Years, data.Blurb, battleKeys.AsReadOnly(), data.Emblems, data.Poster);

        private static object Get(Dictionary<string, object> map, string key) =>
            map.TryGetValue(key, out object value) ? value : throw new FormatException("catalog: missing '" + key + "'");

        private static Localized ReadLocalized(object value, string what)
        {
            if (value == null) return new Localized("", ""); // years: null on "Other battles"
            var map = Json.Object(value, what);
            map.TryGetValue("en", out object en);
            map.TryGetValue("zh", out object zh);
            return new Localized(en as string, zh as string);
        }

        private static WarData ReadWar(Dictionary<string, object> map)
        {
            var battles = new List<string>();
            foreach (object key in Json.Array(Get(map, "battles"), "war.battles")) battles.Add(Json.String(key, "war.battles[]"));
            var emblems = new List<string>();
            foreach (object key in Json.Array(Get(map, "emblems"), "war.emblems")) emblems.Add(Json.String(key, "war.emblems[]"));
            return new WarData
            {
                Key = Json.String(Get(map, "key"), "war.key"),
                Title = ReadLocalized(Get(map, "title"), "war.title"),
                Years = ReadLocalized(Get(map, "years"), "war.years"),
                Blurb = ReadLocalized(Get(map, "blurb"), "war.blurb"),
                Battles = battles,
                Emblems = emblems.AsReadOnly(),
                Poster = map.TryGetValue("poster", out object poster) ? poster as string : null,
            };
        }

        private sealed class WarData
        {
            public string Key;
            public Localized Title, Years, Blurb;
            public List<string> Battles;
            public IReadOnlyList<string> Emblems;
            public string Poster;
        }
    }
}
