// Slice B2 part 2: the hair tables the frame producer reads (the crowd's keys, bodyrecord.mjs crowdTemplates and crowdColourings, through
// crowdview.js crowdHairLook and haircustoms.js hairPaintKey; the FACE record's hair after them), held typed: hairmass.js HAIR_SHAPES (each
// style's length, shaved scalp and stubble: what a painted scalp is drawn by) and HAIR_ALIASES, haircustoms.js HAIR_CUSTOMS, KIT_HAIR and
// FACTION_HAIR. Transcribed from the source (B2's scratchpad hairgen.mjs); the harness (Tools~/golden/frames.mjs) carries the JS's own tables
// beside every fight and Sim/Tests/Frames compares them, so a change in the source fails there.

namespace Hacs.Game.Frames
{
    /// <summary>A hair style's shape as the painted scalp reads it (hairmass.js HAIR_SHAPES): its length class, its shaved pate, its stubble (null: none).</summary>
    public sealed class HrplHairShape
    {
        public readonly string Length;
        public readonly string Scalp;
        public readonly double? Stubble;

        public HrplHairShape(string length, string scalp, double? stubble)
        {
            Length = length;
            Scalp = scalp;
            Stubble = stubble;
        }
    }

    public static class HrplHair
    {
        /// <summary>hairmass.js HAIR_SHAPES' keys, in its order.</summary>
        public static string[] ShapeKeys() => new[] { "buzz", "caesar", "cleanShort", "sidePart", "spiky", "fade", "twoBlock", "cornrows", "bald", "pageboy", "mopTop", "modBob", "precisionBob", "mullet", "sweptBack", "renaissanceCurls", "fingerWave", "long", "longWaves", "hime", "afro", "bun", "topknot", "sangtuLoose", "daenggi", "topKnotFade", "ponytail", "sakayaki", "queue", "mongolBraid", "kegul", "vikingUndercut", "nativeBraids", "shieldmaiden", "maasaiBraids", "dreads", "ringletPigtails", "ringlets", "powderedWig", "matronUpdo", "braidedUpdo", "victorianUpdo", "gibson", "edoPinned" };

        /// <summary>hairmass.js HAIR_SHAPES[style] (length, scalp, stubble), or null for no such style.</summary>
        public static HrplHairShape Shape(string style)
        {
            switch (style)
            {
                case "buzz": return new HrplHairShape("crop", null, null);
                case "caesar": return new HrplHairShape("short", null, null);
                case "cleanShort": return new HrplHairShape("short", null, null);
                case "sidePart": return new HrplHairShape("medium", null, null);
                case "spiky": return new HrplHairShape("short", null, null);
                case "fade": return new HrplHairShape("crop", null, 0.45);
                case "twoBlock": return new HrplHairShape("crop", null, 0.55);
                case "cornrows": return new HrplHairShape("crop", null, null);
                case "bald": return new HrplHairShape("bald", null, null);
                case "pageboy": return new HrplHairShape("medium", null, null);
                case "mopTop": return new HrplHairShape("medium", null, null);
                case "modBob": return new HrplHairShape("medium", null, null);
                case "precisionBob": return new HrplHairShape("medium", null, null);
                case "mullet": return new HrplHairShape("medium", null, null);
                case "sweptBack": return new HrplHairShape("medium", null, null);
                case "renaissanceCurls": return new HrplHairShape("medium", null, null);
                case "fingerWave": return new HrplHairShape("medium", null, null);
                case "long": return new HrplHairShape("long", null, null);
                case "longWaves": return new HrplHairShape("long", null, null);
                case "hime": return new HrplHairShape("long", null, null);
                case "afro": return new HrplHairShape("short", null, null);
                case "bun": return new HrplHairShape("tied", null, null);
                case "topknot": return new HrplHairShape("tied", null, null);
                case "sangtuLoose": return new HrplHairShape("tied", null, null);
                case "daenggi": return new HrplHairShape("tied", null, null);
                case "topKnotFade": return new HrplHairShape("crop", null, 0.4);
                case "ponytail": return new HrplHairShape("tied", null, null);
                case "sakayaki": return new HrplHairShape("tied", "pate", null);
                case "queue": return new HrplHairShape("tied", "front", null);
                case "mongolBraid": return new HrplHairShape("crop", null, 0.35);
                case "kegul": return new HrplHairShape("tied", "band", null);
                case "vikingUndercut": return new HrplHairShape("crop", null, 0.35);
                case "nativeBraids": return new HrplHairShape("tied", null, null);
                case "shieldmaiden": return new HrplHairShape("tied", null, null);
                case "maasaiBraids": return new HrplHairShape("tied", null, null);
                case "dreads": return new HrplHairShape("medium", null, null);
                case "ringletPigtails": return new HrplHairShape("tied", null, null);
                case "ringlets": return new HrplHairShape("long", null, null);
                case "powderedWig": return new HrplHairShape("long", null, null);
                case "matronUpdo": return new HrplHairShape("tied", null, null);
                case "braidedUpdo": return new HrplHairShape("tied", null, null);
                case "victorianUpdo": return new HrplHairShape("tied", null, null);
                case "gibson": return new HrplHairShape("tied", null, null);
                case "edoPinned": return new HrplHairShape("tied", null, null);
                default: return null;
            }
        }

        /// <summary>hairmass.js HAIR_ALIASES' keys.</summary>
        public static string[] AliasKeys() => new[] { "midLong", "ringletUpdo", "cavalierCurls" };

        /// <summary>hairmass.js HAIR_ALIASES[style], or null.</summary>
        public static string Alias(string style)
        {
            switch (style)
            {
                case "midLong": return "pageboy";
                case "ringletUpdo": return "victorianUpdo";
                case "cavalierCurls": return "ringlets";
                default: return null;
            }
        }

        /// <summary>haircustoms.js HAIR_CUSTOMS' keys.</summary>
        public static string[] CustomKeys() => new[] { "rome", "lateRome", "gladiators", "goths", "parthians", "steppe", "hunnic", "cumans", "medieval", "orders", "courtly1500", "early1500s", "japanese", "ashigaru", "ronin", "han", "manchu", "wokou", "republicChina", "wuxia", "ottomans", "mexica", "mexicaElite", "inca", "napoleonic", "victorian", "palaeolithic", "modern", "ring", "law" };

        /// <summary>haircustoms.js HAIR_CUSTOMS[custom][female ? 'female' : 'male']: the styles and their shares, in the source's order; null for no such custom.</summary>
        public static (string Style, double Share)[] Custom(string custom, bool female)
        {
            switch (custom)
            {
                case "rome": return female ? new (string, double)[] { ("matronUpdo", 0.75), ("bun", 0.25) } : new (string, double)[] { ("caesar", 0.7), ("cleanShort", 0.2), ("buzz", 0.1) };
                case "lateRome": return female ? new (string, double)[] { ("matronUpdo", 0.5), ("bun", 0.5) } : new (string, double)[] { ("pageboy", 0.45), ("caesar", 0.3), ("cleanShort", 0.15), ("long", 0.1) };
                case "gladiators": return female ? new (string, double)[] { ("bun", 1.0) } : new (string, double)[] { ("caesar", 0.5), ("buzz", 0.3), ("cleanShort", 0.2) };
                case "goths": return female ? new (string, double)[] { ("braidedUpdo", 0.4), ("long", 0.3), ("bun", 0.3) } : new (string, double)[] { ("long", 0.35), ("longWaves", 0.25), ("pageboy", 0.2), ("bun", 0.1), ("ponytail", 0.1) };
                case "parthians": return female ? new (string, double)[] { ("long", 0.5), ("braidedUpdo", 0.5) } : new (string, double)[] { ("renaissanceCurls", 0.5), ("longWaves", 0.3), ("bun", 0.2) };
                case "steppe": return female ? new (string, double)[] { ("nativeBraids", 0.7), ("long", 0.3) } : new (string, double)[] { ("kegul", 0.85), ("long", 0.15) };
                case "hunnic": return female ? new (string, double)[] { ("nativeBraids", 0.6), ("long", 0.4) } : new (string, double)[] { ("long", 0.45), ("ponytail", 0.3), ("kegul", 0.25) };
                case "cumans": return female ? new (string, double)[] { ("nativeBraids", 0.7), ("long", 0.3) } : new (string, double)[] { ("kegul", 0.55), ("ponytail", 0.25), ("long", 0.2) };
                case "medieval": return female ? new (string, double)[] { ("braidedUpdo", 0.55), ("long", 0.25), ("bun", 0.2) } : new (string, double)[] { ("pageboy", 0.45), ("cleanShort", 0.25), ("longWaves", 0.15), ("caesar", 0.15) };
                case "orders": return female ? new (string, double)[] { ("braidedUpdo", 1.0) } : new (string, double)[] { ("cleanShort", 0.6), ("caesar", 0.3), ("buzz", 0.1) };
                case "courtly1500": return female ? new (string, double)[] { ("braidedUpdo", 0.6), ("long", 0.4) } : new (string, double)[] { ("longWaves", 0.45), ("pageboy", 0.45), ("renaissanceCurls", 0.1) };
                case "early1500s": return female ? new (string, double)[] { ("braidedUpdo", 0.6), ("bun", 0.4) } : new (string, double)[] { ("cleanShort", 0.5), ("caesar", 0.3), ("pageboy", 0.2) };
                case "japanese": return female ? new (string, double)[] { ("ponytail", 0.5), ("long", 0.3), ("hime", 0.2) } : new (string, double)[] { ("sakayaki", 0.8), ("topknot", 0.1), ("ponytail", 0.1) };
                case "ashigaru": return female ? new (string, double)[] { ("ponytail", 0.7), ("long", 0.3) } : new (string, double)[] { ("sakayaki", 0.55), ("topknot", 0.25), ("ponytail", 0.2) };
                case "ronin": return female ? new (string, double)[] { ("ponytail", 1.0) } : new (string, double)[] { ("topknot", 0.5), ("sakayaki", 0.3), ("ponytail", 0.2) };
                case "han": return female ? new (string, double)[] { ("bun", 0.6), ("braidedUpdo", 0.2), ("long", 0.2) } : new (string, double)[] { ("topknot", 0.9), ("bun", 0.1) };
                case "manchu": return female ? new (string, double)[] { ("bun", 0.6), ("braidedUpdo", 0.4) } : new (string, double)[] { ("queue", 1.0) };
                case "wokou": return female ? new (string, double)[] { ("ponytail", 1.0) } : new (string, double)[] { ("sakayaki", 0.45), ("topknot", 0.45), ("ponytail", 0.1) };
                case "republicChina": return female ? new (string, double)[] { ("bun", 0.5), ("fingerWave", 0.5) } : new (string, double)[] { ("cleanShort", 0.5), ("sidePart", 0.3), ("buzz", 0.2) };
                case "wuxia": return female ? new (string, double)[] { ("long", 0.5), ("bun", 0.5) } : new (string, double)[] { ("topknot", 0.6), ("long", 0.4) };
                case "ottomans": return female ? new (string, double)[] { ("long", 0.5), ("braidedUpdo", 0.5) } : new (string, double)[] { ("buzz", 0.65), ("cleanShort", 0.25), ("bald", 0.1) };
                case "mexica": return female ? new (string, double)[] { ("nativeBraids", 0.6), ("long", 0.4) } : new (string, double)[] { ("pageboy", 0.55), ("topknot", 0.25), ("long", 0.2) };
                case "mexicaElite": return female ? new (string, double)[] { ("nativeBraids", 1.0) } : new (string, double)[] { ("topknot", 0.55), ("pageboy", 0.3), ("long", 0.15) };
                case "inca": return female ? new (string, double)[] { ("long", 0.6), ("nativeBraids", 0.4) } : new (string, double)[] { ("cleanShort", 0.5), ("pageboy", 0.5) };
                case "napoleonic": return female ? new (string, double)[] { ("victorianUpdo", 0.6), ("braidedUpdo", 0.4) } : new (string, double)[] { ("cleanShort", 0.45), ("sidePart", 0.25), ("caesar", 0.2), ("powderedWig", 0.1) };
                case "victorian": return female ? new (string, double)[] { ("victorianUpdo", 0.55), ("gibson", 0.3), ("braidedUpdo", 0.15) } : new (string, double)[] { ("sidePart", 0.75), ("cleanShort", 0.25) };
                case "palaeolithic": return female ? new (string, double)[] { ("long", 0.5), ("dreads", 0.5) } : new (string, double)[] { ("long", 0.4), ("dreads", 0.3), ("longWaves", 0.3) };
                case "modern": return female ? new (string, double)[] { ("ponytail", 0.18), ("long", 0.14), ("bun", 0.12), ("longWaves", 0.1), ("precisionBob", 0.1), ("modBob", 0.05), ("pageboy", 0.04), ("hime", 0.04), ("cornrows", 0.05), ("dreads", 0.04), ("afro", 0.04), ("fingerWave", 0.02), ("gibson", 0.02), ("maasaiBraids", 0.02), ("cleanShort", 0.04) } : new (string, double)[] { ("cleanShort", 0.18), ("fade", 0.12), ("buzz", 0.12), ("sidePart", 0.06), ("caesar", 0.05), ("twoBlock", 0.05), ("sweptBack", 0.05), ("topKnotFade", 0.05), ("bun", 0.04), ("spiky", 0.04), ("dreads", 0.04), ("cornrows", 0.04), ("afro", 0.03), ("mullet", 0.03), ("mopTop", 0.03), ("long", 0.03), ("bald", 0.04) };
                case "ring": return female ? new (string, double)[] { ("ponytail", 0.4), ("bun", 0.25), ("cornrows", 0.1), ("long", 0.1), ("precisionBob", 0.05), ("dreads", 0.05), ("shieldmaiden", 0.05) } : new (string, double)[] { ("buzz", 0.25), ("fade", 0.2), ("cleanShort", 0.2), ("cornrows", 0.08), ("dreads", 0.05), ("topKnotFade", 0.05), ("spiky", 0.05), ("twoBlock", 0.04), ("bun", 0.04), ("mullet", 0.02), ("afro", 0.02) };
                case "law": return female ? new (string, double)[] { ("bun", 0.7), ("ponytail", 0.3) } : new (string, double)[] { ("buzz", 0.35), ("fade", 0.25), ("cleanShort", 0.35), ("sidePart", 0.05) };
                default: return null;
            }
        }

        /// <summary>haircustoms.js KIT_HAIR' keys.</summary>
        public static string[] KitKeys() => new[] { "lateRoman", "ashigaru", "ronin", "templar", "tournament", "landsknecht", "conquistadorPlate", "conquistadorQuilted", "ironPagoda", "imperialArmy", "wokou", "wokouArmoured", "kungfu", "wuxia", "victorianGent", "victorianLady", "mexicaElite", "cumanHeavy", "xiongnu", "hun", "hunNoble", "hides", "scotsFolk", "scotsGarrison", "scotsBuff", "scotsPike", "scotsHarness", "scotsBranks" };

        /// <summary>haircustoms.js KIT_HAIR[kind], or null.</summary>
        public static string KitHair(string kind)
        {
            switch (kind)
            {
                case "lateRoman": return "lateRome";
                case "ashigaru": return "ashigaru";
                case "ronin": return "ronin";
                case "templar": return "orders";
                case "tournament": return "courtly1500";
                case "landsknecht": return "early1500s";
                case "conquistadorPlate": return "early1500s";
                case "conquistadorQuilted": return "early1500s";
                case "scotsFolk": case "scotsGarrison": case "scotsBuff": case "scotsPike": case "scotsHarness": case "scotsBranks": return "early1500s";
                case "ironPagoda": return "manchu";
                case "imperialArmy": return "napoleonic";
                case "wokou": return "wokou";
                case "wokouArmoured": return "wokou";
                case "kungfu": return "republicChina";
                case "wuxia": return "wuxia";
                case "victorianGent": return "victorian";
                case "victorianLady": return "victorian";
                case "mexicaElite": return "mexicaElite";
                case "cumanHeavy": return "cumans";
                case "xiongnu": return "hunnic";
                case "hun": return "hunnic";
                case "hunNoble": return "hunnic";
                case "hides": return "palaeolithic";
                default: return null;
            }
        }

        /// <summary>haircustoms.js FACTION_HAIR' keys.</summary>
        public static string[] FactionKeys() => new[] { "romans", "gladiators", "goths", "parthians", "steppe", "knights", "japanese", "chinese", "manchu", "ottomans", "mexica", "inca", "napoleonic", "street", "ring", "law", "primates", "machines" };

        /// <summary>haircustoms.js FACTION_HAIR[faction], or null.</summary>
        public static string FactionHair(string faction)
        {
            switch (faction)
            {
                case "romans": return "rome";
                case "gladiators": return "gladiators";
                case "goths": return "goths";
                case "parthians": return "parthians";
                case "steppe": return "steppe";
                case "knights": return "medieval";
                case "japanese": return "japanese";
                case "chinese": return "han";
                case "manchu": return "manchu";
                case "ottomans": return "ottomans";
                case "mexica": return "mexica";
                case "inca": return "inca";
                case "napoleonic": return "napoleonic";
                case "street": return "modern";
                case "ring": return "ring";
                case "law": return "law";
                case "primates": return "palaeolithic";
                case "machines": return "law";
                default: return null;
            }
        }
    }
}
