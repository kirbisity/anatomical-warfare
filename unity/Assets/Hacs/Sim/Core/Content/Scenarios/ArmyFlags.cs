// The flags of the armies (the game's own, 2026-12-25): the content pack's tables/armyflags.json, which says whose each is and what it rests on.
// The simulation knows a flag only as the weapon a man bears and the colour of its cloth; what is on the cloth is the viewer's (Viewer/Render/ArmyFlagCloths.cs).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>One flag: its picture's name, the weapon it is as carried, the colour of its cloth (`#rrggbb`, nobody else's).</summary>
    public sealed class ArmyFlag
    {
        public readonly string Name, Kind, Ground;
        /// <summary>What its cloth is made of (silk, linen, wool, painted): the viewer's, for how it flies.</summary>
        public readonly string Stuff;

        internal ArmyFlag(DataNode row)
        {
            Name = row["name"].Text();
            Kind = row["kind"].Text();
            Ground = row["ground"].Text();
            Stuff = row.Has("stuff") ? row["stuff"].Text() : "linen";
        }
    }

    public sealed class ArmyFlags
    {
        /// <summary>The content pack's file of them.</summary>
        public const string File = "tables/armyflags.json";

        /// <summary>Every flag, in the file's order.</summary>
        public readonly IReadOnlyList<ArmyFlag> Flags;
        private readonly DataNode _tables;

        private ArmyFlags(DataNode root)
        {
            _tables = root["tables"];
            var flags = new ArmyFlag[_tables["FLAGS"].Count];
            for (int i = 0; i < flags.Length; i++) flags[i] = new ArmyFlag(_tables["FLAGS"][i]);
            Flags = Array.AsReadOnly(flags);
        }

        public static ArmyFlags Load() => Load(DataFolder.Content());

        public static ArmyFlags Load(DataFolder content) => new ArmyFlags(content.Parse(File));

        private ArmyFlag Named(string table, string key)
        {
            if (key == null || !_tables[table].Has(key)) return null;
            string name = _tables[table][key].Text();
            for (int i = 0; i < Flags.Count; i++) if (Flags[i].Name == name) return Flags[i];
            throw new ArgumentException(File + ": " + table + "." + key + " names " + name + ", no flag");
        }

        /// <summary>The flag of a set battle's side: that battle's, else its first army's; null: none here (the faction's own standard, or no flag drawn).</summary>
        public ArmyFlag OfBattle(string battle, string corner, string army) => Named("battles", battle + "." + corner) ?? Named("armies", army);

        /// <summary>A rolled army's: its faction's; null: none here.</summary>
        public ArmyFlag OfFaction(string polity) => Named("factions", polity);

        /// <summary>The flag whose cloth is this colour, or null.</summary>
        public ArmyFlag Of(string ground)
        {
            for (int i = 0; i < Flags.Count; i++) if (Flags[i].Ground == ground) return Flags[i];
            return null;
        }
    }
}
