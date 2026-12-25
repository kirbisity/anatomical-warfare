// The flags of the armies (Unity's own; owner's coordinator, 12-25): an army carries its own flag, not a sheet of its side's colour (the sides' red and blue stay in the interface).
// Before, every European standard was the page's one banner, a pale cross on the side's colour: the English, the Spaniards and the British of 1841 all carried blue with a white cross.
// A flag is known by its cloth's ground colour, which is its own and nobody else's here: the colour already goes with the standard from hand to hand, onto the ground and into the
// frames, so the picture on it needs no field of its own. The picture is drawn by Viewer/Render/StandardCloths.cs.
// A `Source` ending in "(unchecked)" is general knowledge, not looked up.
using System;
using System.Collections.Generic;

namespace Hacs.Sim
{
    public static class ArmyFlags
    {
        public sealed class Flag
        {
            public Flag(string name, string kind, string ground, string source) { Name = name; Kind = kind; Ground = ground; Source = source; }
            /// <summary>The picture on it (StandardCloths); "plain": the cloth alone.</summary>
            public string Name { get; }
            /// <summary>The weapon it is as carried: banner (a square cloth), nobori (a tall one), lingQi (a triangle), sancak, vexillum, tug.</summary>
            public string Kind { get; }
            /// <summary>The cloth's ground, `#rrggbb`: no two flags' the same.</summary>
            public string Ground { get; }
            public string Source { get; }
            public bool Plain => Name.StartsWith("plain", StringComparison.Ordinal);
        }

        private static readonly Flag[] All =
        {
            new Flag("stGeorge", "banner", "#f1ede2", "the red cross on white: the band of St George the English host wore by Henry V's ordinances of war (unchecked)"),
            new Flag("lilies", "banner", "#24398a", "France: three gold fleurs-de-lis on blue, the king's arms from the later fourteenth century (unchecked)"),
            new Flag("ermine", "banner", "#f4f1ea", "Brittany: ermine, the duke's arms, whose marshal Beaumanoir was (unchecked)"),
            new Flag("burgundy", "banner", "#efe9d8", "the ragged red cross of Burgundy on white, the field sign of Charles V's soldiers; Spain's from 1506 (Wikipedia, List of flags of Spain)"),
            new Flag("castile", "banner", "#a8202a", "Castile and Leon quarterly, the Crown's arms. What Gonzalo's foot carried at Cerignola was not found: the Catholic Monarchs' infantry flag of 1475-1506 is listed as unclear"),
            new Flag("cortes", "banner", "#e9e6df", "Cortes's: a red cross among white and blue flames, by Bernal Diaz (unchecked: a search did not find the passage)"),
            new Flag("union", "banner", "#1d2f6f", "the Union flag as it is since 1801, a British or Company regiment's first colour (unchecked)"),
            new Flag("order", "banner", "#a81c1c", "the Order of St John's flag: a white cross on red (unchecked)"),
            new Flag("baucent", "banner", "#f0ece0", "the Templars' baucent: white with a black chief (Jacques de Vitry; Matthew Paris; Wikipedia, Baucent)"),
            new Flag("plainSaladin", "banner", "#d8a928", "Saladin's flags are told of as yellow (unchecked); no sign on them is sure, so a plain cloth"),
            new Flag("voc", "banner", "#f3efe6", "the Company's: orange, white and blue with its V, O and C (the monogram on its flags: Wikipedia, Flag of the Dutch East India Company; the orange unchecked)"),
            new Flag("plainGreen", "banner", "#2f6b3d", "the Green Standard, named for its green flags (unchecked); plain"),
            new Flag("threeStars", "lingQi", "#17171a", "Sanyuanli: the old temple's black three-cornered flag with three white stars, taken up as the signal (Flags of the World, First Opium War)"),
            new Flag("plainYellow", "banner", "#dba520", "Nurhaci's own banner, the plain yellow (unchecked); the garrison of Nanjing's was not found and has the same"),
            new Flag("doubleCross", "banner", "#a3221f", "Hungary under Bela IV: the white double cross on red (unchecked)"),
            new Flag("plainSaffron", "banner", "#d99a2e", "the Mamluk sultan's yellow banners (unchecked); plain"),
            new Flag("hollyhock", "nobori", "#f0ebdd", "Tokugawa: the three hollyhock leaves on white (unchecked)"),
            new Flag("ishida", "nobori", "#f3eee0", "Ishida Mitsunari: dai-ichi dai-man dai-kichi in black on white (unchecked)"),
            new Flag("takeda", "nobori", "#a2241b", "Takeda: the four diamonds on red (unchecked)"),
            new Flag("eiraku", "nobori", "#d6b02c", "Oda Nobunaga: Eiraku coins on yellow (unchecked)"),
            new Flag("plainKonishi", "nobori", "#ece5d4", "Konishi Yukinaga's flag was not found: plain white, the colour his men's back flags have here"),
            new Flag("tomoe", "nobori", "#ebe6d6", "Kobayakawa: the three commas (unchecked)"),
            new Flag("risingSun", "banner", "#f5f1e8", "the Imperial Army's regimental colour: the red sun with sixteen rays, from 1870 (Wikipedia, Rising Sun Flag)"),
            new Flag("swiss", "banner", "#b01e1e", "the Confederates' white cross on red (unchecked)"),
            new Flag("plainEmpire", "banner", "#d9b032", "the Empire's gold; its black eagle is not drawn"),
            new Flag("commandFlag", "lingQi", "#c0392b", "the Ming command flag as it was here already, now in red whichever side they fight on"),
            new Flag("sancak", "sancak", "#2e6b3a", "the Ottoman sancak as it was here already, in its own green"),
            new Flag("vexillum", "vexillum", "#9a1a1a", "the Roman vexillum as it was here already, in its own red"),
            new Flag("tug", "tug", "#6b5238", "the steppe's horsetail standard as it was here already: no cloth"),
            new Flag("plainHan", "banner", "#8f1d1d", "Han: a plain red cloth, the dynasty's red here; no flag of the frontier army was looked for"),
            new Flag("tricolore", "banner", "#f2f0ea", "France of the Empire: blue, white and red (unchecked)"),
        };

        // (By battle first, where an army's flag is that day's; then by the army, whose key holds its date; then, for a rolled army, by its faction.)
        private static readonly Dictionary<string, string> Battles = new Dictionary<string, string>
        {
            ["sanyuanli.blue"] = "threeStars", ["byeokjegwan.blue"] = "tomoe",
        };

        private static readonly Dictionary<string, string> Armies = new Dictionary<string, string>
        {
            ["crusaders1187"] = "baucent", ["ayyubids1187"] = "plainSaladin", ["bretons1351"] = "ermine", ["bemborough1351"] = "stGeorge",
            ["france1415"] = "lilies", ["england"] = "stGeorge", ["france1503"] = "lilies", ["gonzalo"] = "castile", ["france1525"] = "lilies", ["imperial1525"] = "burgundy",
            ["spanish"] = "cortes", ["british1841"] = "union", ["qing1841"] = "plainGreen", ["east"] = "hollyhock", ["west"] = "ishida", ["takeda"] = "takeda", ["oda"] = "eiraku",
            ["imperial1877"] = "risingSun", ["banners"] = "plainYellow", ["dutch"] = "voc", ["hungary1241"] = "doubleCross", ["mamluks"] = "plainSaffron",
            ["hospitallers"] = "order", ["malta1565"] = "order",
            ["ming"] = "commandFlag", ["ming1449"] = "commandFlag", ["koxinga"] = "commandFlag", ["coast"] = "commandFlag", ["qi"] = "commandFlag", ["ottomans"] = "sancak",
            ["legion"] = "vexillum", ["crassus"] = "vexillum", ["lateRome"] = "vexillum", ["han"] = "plainHan",
            ["mongols"] = "tug", ["oirats"] = "tug", ["xiongnu"] = "tug", ["huns"] = "tug", ["parthians"] = "tug",
        };

        // (West's men stand for Konishi's and Kobayakawa's in Korea; Pizarro's are the king's, not Cortes's.)
        private static readonly Dictionary<string, string> BattleArmies = new Dictionary<string, string> { ["pyongyang.blue"] = "plainKonishi", ["cajamarca.red"] = "castile" };

        private static readonly Dictionary<string, string> Factions = new Dictionary<string, string>
        {
            ["england"] = "stGeorge", ["france"] = "lilies", ["empire"] = "plainEmpire", ["swiss"] = "swiss", ["spain"] = "burgundy", ["dutch"] = "voc", ["orders"] = "order",
            ["britain"] = "union", ["frenchEmpire"] = "tricolore", ["jurchen"] = "plainYellow",
        };

        public static IReadOnlyList<Flag> Flags => All;

        private static Flag Named(string name)
        {
            foreach (Flag flag in All) if (flag.Name == name) return flag;
            throw new ArgumentException("no flag " + name);
        }

        /// <summary>The flag of a set battle's side: that battle's, else its first army's; null: none here (the faction's own standard, or no flag drawn).</summary>
        public static Flag OfBattle(string battle, string corner, string army)
        {
            string side = battle + "." + corner;
            if (Battles.TryGetValue(side, out string name) || BattleArmies.TryGetValue(side, out name) || (army != null && Armies.TryGetValue(army, out name))) return Named(name);
            return null;
        }

        /// <summary>A rolled army's: its faction's; null: none here.</summary>
        public static Flag OfFaction(string polity) => polity != null && Factions.TryGetValue(polity, out string name) ? Named(name) : null;

        /// <summary>The flag whose ground this colour is, or null.</summary>
        public static Flag Of(string ground)
        {
            if (ground == null) return null;
            foreach (Flag flag in All) if (flag.Ground == ground) return flag;
            return null;
        }

        /// <summary>The same by the colour as a number (0xRRGGBB).</summary>
        public static Flag Of(int rgb)
        {
            foreach (Flag flag in All) if (Convert.ToInt32(flag.Ground.Substring(1), 16) == rgb) return flag;
            return null;
        }
    }
}
