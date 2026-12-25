// The sandbox's opening, as data the port owns (U-SANDBOX2, content pack tables/sandbox.json): the places the sandbox offers, how many men a side
// may have, and the setup it opens with (place, each side's men by roster warrior and count, Mounted, Stand still, who plays). A screen reads
// these from here, never from constants of its own. Hand-owned; no generator.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class SandboxDefaults
    {
        /// <summary>The content pack's file of the sandbox's opening.</summary>
        public const string File = "tables/sandbox.json";

        /// <summary>The places the sandbox offers, in the file's order, and Unity's own after them (inside Pyongyang).</summary>
        public readonly IReadOnlyList<string> Places;
        /// <summary>The most men a side may have.</summary>
        public readonly int MaxPerSide;
        /// <summary>The opening: the place, Mounted, Stand still ("", "red", "blue", "crawl:red", "crawl:blue"), the side played (0 red, 1 blue, -1 watched).</summary>
        public readonly string Place;
        public readonly bool Mounted;
        public readonly string Still;
        public readonly int PlayAs;
        /// <summary>Each side's opening men: (roster warrior key, count), in the file's order.</summary>
        public readonly IReadOnlyList<KeyValuePair<string, int>> Red, Blue;

        private SandboxDefaults(DataNode table, RosterCards roster)
        {
            var places = new List<string>();
            DataNode list = table["places"];
            for (int i = 0; i < list.Count; i++) places.Add(list[i].Text());
            if (places.Count == 0) throw new FormatException(list.Path + ": the sandbox offers no place");
            // (Unity's own ground, which the page's list has not)
            if (!places.Contains(CustomBattles.TownInside)) places.Add(CustomBattles.TownInside);
            Places = places;
            MaxPerSide = table["caps"]["side"].Int();
            if (MaxPerSide < 1) throw new FormatException(table["caps"]["side"].Path + ": a side may have at least one man");
            DataNode open = table["default"];
            Place = open["place"].Text();
            if (places.IndexOf(Place) < 0) throw new FormatException(open["place"].Path + ": \"" + Place + "\" is not one of the places");
            Mounted = open["mounted"].Bool();
            Still = open["still"].Text();
            PlayAs = open["playAs"].Int();
            if (PlayAs < -1 || PlayAs > 1) throw new FormatException(open["playAs"].Path + ": -1 (watch), 0 (red) or 1 (blue)");
            Red = Side(open["red"], roster);
            Blue = Side(open["blue"], roster);
        }

        private List<KeyValuePair<string, int>> Side(DataNode rows, RosterCards roster)
        {
            var side = new List<KeyValuePair<string, int>>();
            int total = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                string unit = rows[i]["unit"].Text();
                int count = rows[i]["count"].Int();
                bool known = false;
                for (int w = 0; w < roster.Warriors.Count; w++) if (roster.Warriors[w].Key == unit) known = true;
                if (!known) throw new FormatException(rows[i]["unit"].Path + ": \"" + unit + "\" is not a roster warrior");
                if (count < 1) throw new FormatException(rows[i]["count"].Path + ": a row has at least one man");
                total += count;
                side.Add(new KeyValuePair<string, int>(unit, count));
            }
            if (total < 1 || total > MaxPerSide) throw new FormatException(rows.Path + ": a side opens with 1 to " + MaxPerSide + " men");
            return side;
        }

        /// <summary>The opening from the game's content pack (DataFolder.Content()); the roster names the warriors it may hold.</summary>
        public static SandboxDefaults Load(RosterCards roster) => From(DataFolder.Content(), roster);

        /// <summary>The opening from <paramref name="content"/>'s tables/sandbox.json.</summary>
        public static SandboxDefaults From(DataFolder content, RosterCards roster)
        {
            DataNode root = content.Parse(File);
            if (root["version"].Int() != 1) throw new FormatException(root.Path + ": version " + root["version"].Int() + ", this reads 1");
            if (root["kind"].Text() != "sandbox-defaults") throw new FormatException(root.Path + ".kind is \"" + root["kind"].Text() + "\"");
            return new SandboxDefaults(root["tables"]["SANDBOX"], roster);
        }
    }
}
