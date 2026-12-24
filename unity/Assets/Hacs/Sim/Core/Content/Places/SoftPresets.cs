// The sim-owned soft-ground presets (P-WIRE, BAKED-PLACE.md section 4): a name for a kind of soft ground (mud, a ford) and the numbers a foot
// meets in it, as the levels hold them today (scenarios.js works.soft: Sarhu's mud, Agincourt's ploughed mud, Nagashino's ford). A designer
// picks a name and an area; the numbers are the sim's (content pack `tables/softground.json`), never the baker's. No tuning value is new here:
// every preset is a copy of a level's own soft area, and a test holds each to its level's number.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class SoftPresets
    {
        /// <summary>The content pack's file of the presets.</summary>
        public const string File = "tables/softground.json";

        private readonly DataNode _presets;

        private SoftPresets(DataNode presets)
        {
            _presets = presets;
        }

        /// <summary>The presets from the game's content pack (DataFolder.Content()).</summary>
        public static SoftPresets Load() => From(DataFolder.Content());

        /// <summary>The presets from <paramref name="content"/>'s tables/softground.json.</summary>
        public static SoftPresets From(DataFolder content)
        {
            DataNode root = content.Parse(File);
            if (root["version"].Int() != 1) throw new FormatException(root.Path + ": version " + root["version"].Int() + ", this reads 1");
            if (root["kind"].Text() != "soft-ground-presets") throw new FormatException(root.Path + ".kind is \"" + root["kind"].Text() + "\"");
            return new SoftPresets(root["presets"]);
        }

        /// <summary>The names of the presets, in the file's order.</summary>
        public List<string> Names()
        {
            var names = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in _presets.Members) names.Add(member.Key); // js-for-of
            return names;
        }

        public bool Has(string name) => _presets.Has(name);

        /// <summary>The preset whose numbers <paramref name="area"/> carries (every number, surface, shape, murk and bare the same); "" where it is none (an area with numbers of its own).</summary>
        public string NameOf(Soft area)
        {
            foreach (KeyValuePair<string, DataNode> member in _presets.Members) // js-for-of
            {
                Soft preset = Of(member.Key, area.X, area.Z);
                if (preset.Depth == area.Depth && preset.Firm == area.Firm && preset.Viscosity == area.Viscosity && preset.Footing == area.Footing
                    && preset.Surface == area.Surface && preset.Edge == area.Edge && preset.Water == area.Water && preset.Shape == area.Shape
                    && preset.Murk == area.Murk && preset.Bare == area.Bare && preset.Worked == area.Worked) return member.Key;
            }
            return "";
        }

        /// <summary>The soft area of preset <paramref name="name"/> over <paramref name="x"/> and <paramref name="z"/> (each [min, max]): the preset's numbers, the area's extent.</summary>
        public Soft Of(string name, double[] x, double[] z)
        {
            if (!_presets.Has(name)) throw new ArgumentException("no soft-ground preset \"" + name + "\" (" + File + ")");
            if (x == null || x.Length != 2 || z == null || z.Length != 2) throw new ArgumentException("a soft area's x and z are each [min, max]");
            DataNode p = _presets[name];
            return BakedPlace.SoftAt(BakedPlace.Copy(x), BakedPlace.Copy(z), p["depth"].Number(), p["firm"].Number(), p["viscosity"].Number(), p["footing"].Number(),
                p["surface"].Text(), p["edge"].Number(), p["water"].Number(), p.Has("shape") ? p["shape"].Text() : null, p.Has("murk") ? p["murk"].Text() : null,
                p.Has("bare") ? p["bare"].Bool() : (bool?)null, p.Has("worked") ? p["worked"].Number() : (double?)null);
        }
    }
}
