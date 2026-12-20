using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>The silhouette family a style is drawn as (lane hair): what the owner's brief names, one each.</summary>
    public enum HairFamily
    {
        /// <summary>No hair on the scalp (the painted skin alone).</summary>
        Bald,
        /// <summary>A shell cap alone: cropped and short cuts, fades, rows.</summary>
        Cropped,
        /// <summary>A shell cap and hanging cards: a fringe, a bob, hair to the collar, the shoulders or the back.</summary>
        Loose,
        /// <summary>A shell cap and a knot at the back (a bun) or a tail (a ponytail): tied back.</summary>
        TiedBack,
        /// <summary>A shell cap and a knot on the crown (the Han topknot, the sangtu, the chonmage on a sakayaki).</summary>
        Topknot,
        /// <summary>The front shaved to stubble and one plait down the back (the Jurchen and Manchu queue).</summary>
        Queue,
        /// <summary>A shell cap and plaits (two before the shoulders, one down the back, the kegul's loops).</summary>
        Braids,
        /// <summary>A thick, rounded shell of curls or coils (an afro, Renaissance curls).</summary>
        Curls,
        /// <summary>A shell cap and ropes (locs, a moran's braids).</summary>
        Locs,
    }

    /// <summary>One part of a style that is not the cap or the hang (hairmass.js HAIR_SHAPES `parts`, the kinds drawn here).</summary>
    public sealed class HairPart
    {
        public enum Kinds { Knot, Plait, Ropes, Chonmage, Ribbon }
        public Kinds Kind;
        /// <summary>Where it is rooted: polar angle from the crown, azimuth from the face (+ the head's left), radians.</summary>
        public double Polar, Azimuth;
        /// <summary>A knot's size (front, up, side; of the head's radius) and how far it stands off the cap.</summary>
        public double SizeX, SizeY, SizeZ, Lift;
        /// <summary>A plait's or a rope's length (of r), its share of the head's hair, whether it is plaited, how far it arcs out, where it falls.</summary>
        public double Length, Share, Arc;
        public bool Braid, Mirror, Loop, Band;
        public string Fall = "back";
        public int Count;
        /// <summary>A tie's or a ribbon's colour (#rrggbb), or null.</summary>
        public string Tie;
    }

    /// <summary>
    /// A hair style's shape, the numbers of hairmass.js HAIR_SHAPES (the web's measure of each real cut: lengths of the head's radius r, heights from the
    /// head's centre, polar angles from the crown, azimuths from the face) read into the Unity hair cards' own builder (<see cref="HairCards"/>), which
    /// is not a port of the web's builders: a shell cap, hanging cards, knots, plaits and ropes.
    /// </summary>
    public sealed class HairShape
    {
        public string Key;
        public HairFamily Family;
        /// <summary>The painted scalp's class ('crop', 'short', 'medium', 'long', 'tied', 'bald'), what is shaved ('pate', 'front', 'band', ''), the stubble's density (-1: none).</summary>
        public string Length = "short", Scalp = "";
        public double Stubble = -1;
        /// <summary>'straight', 'wavy', 'curly', 'coily'.</summary>
        public string Texture = "straight";
        /// <summary>The cap (none: painted only): thickness over the crown and at the edge (of r), more in front, the lowest polar it reaches (0: all the scalp).</summary>
        public bool Cap;
        public double Crown, Edge, Front, Top;
        /// <summary>A rounded volume the cap is blown out to (front, back, up, side, lift), or null.</summary>
        public double[] Round;
        /// <summary>
        /// A shaved crown (hairmass.js cap.shaved): where the cap's hair begins (polar, rad from the crown) over the ears and behind; in front of the
        /// ears it begins nowhere, the crown and brow bare. Null: the cap from the crown down.
        /// </summary>
        public double ShavedSide = double.NaN, ShavedBack = double.NaN;
        /// <summary>The hang (none: no hanging cards): the fringe's height (NaN: the face open), the sides' and the back's (NaN: none there), drape, flare.</summary>
        public bool Hang;
        public double Fringe = double.NaN, Sides = double.NaN, Back = double.NaN, Drape, Flare;
        public bool Blunt;
        public HairPart[] Parts = Array.Empty<HairPart>();
        public bool Curly => Texture == "curly" || Texture == "coily";
    }

    /// <summary>The styles (hairmass.js HAIR_SHAPES's keys and aliases) as <see cref="HairShape"/>s, and the facial hair's kinds.</summary>
    public static class HairStyles
    {
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string> { { "midLong", "pageboy" }, { "ringletUpdo", "victorianUpdo" }, { "cavalierCurls", "ringlets" } };
        private static Dictionary<string, HairShape> _shapes;

        public static IEnumerable<string> Keys => Shapes.Keys;

        /// <summary>A style's shape (an alias resolved); an unknown style, a plain short cut of the recorded length class (<paramref name="length"/>).</summary>
        public static HairShape Of(string style, string length = null)
        {
            if (style != null && Aliases.TryGetValue(style, out string alias)) style = alias;
            if (style != null && Shapes.TryGetValue(style, out HairShape shape)) return shape;
            switch (length)
            {
                case "bald": return Shapes["bald"];
                case "crop": return Shapes["buzz"];
                case "long": return Shapes["long"];
                case "medium": return Shapes["pageboy"];
                case "tied": return Shapes["bun"];
                default: return Shapes["cleanShort"];
            }
        }

        private static Dictionary<string, HairShape> Shapes => _shapes ??= Make();

        private static HairShape S(string key, HairFamily family, string length, double crown = double.NaN, double edge = 0, double front = 0, double top = 0)
        {
            var s = new HairShape { Key = key, Family = family, Length = length };
            if (!double.IsNaN(crown)) { s.Cap = true; s.Crown = crown; s.Edge = edge; s.Front = front; s.Top = top; }
            return s;
        }

        private static HairShape H(this HairShape s, double fringe, double sides, double back, bool blunt = false, double drape = 0, double flare = 0)
        {
            s.Hang = true; s.Fringe = fringe; s.Sides = sides; s.Back = back; s.Blunt = blunt; s.Drape = drape; s.Flare = flare;
            return s;
        }

        private static HairShape P(this HairShape s, params HairPart[] parts) { s.Parts = parts; return s; }
        private static HairShape T(this HairShape s, string texture) { s.Texture = texture; return s; }

        private static HairPart Knot(double polar, double azimuth, double x, double y, double z, double lift = 0, bool band = false, bool mirror = false) =>
            new HairPart { Kind = HairPart.Kinds.Knot, Polar = polar, Azimuth = azimuth, SizeX = x, SizeY = y, SizeZ = z, Lift = lift, Band = band, Mirror = mirror };

        private static HairPart Plait(double polar, double azimuth, double length, double share, bool braid, double arc = 0, string fall = "back", bool mirror = false, bool loop = false, string tie = null) =>
            new HairPart { Kind = HairPart.Kinds.Plait, Polar = polar, Azimuth = azimuth, Length = length, Share = share, Braid = braid, Arc = arc, Fall = fall, Mirror = mirror, Loop = loop, Tie = tie };

        private static Dictionary<string, HairShape> Make()
        {
            const double Pi = Math.PI;
            var list = new List<HairShape>
            {
                S("buzz", HairFamily.Cropped, "crop"),
                S("caesar", HairFamily.Cropped, "short", 0.07, 0.025, 0.04).H(0.48, double.NaN, double.NaN),
                S("cleanShort", HairFamily.Cropped, "short", 0.08, 0.018, 0.2),
                S("sidePart", HairFamily.Cropped, "medium", 0.12, 0.03, 0.13),
                S("spiky", HairFamily.Cropped, "short", 0.12, 0.02),
                S("fade", HairFamily.Cropped, "crop", 0.18, 0.02, 0, 1.05),
                S("twoBlock", HairFamily.Cropped, "crop", 0.14, 0.08, 0.05, 1.15).H(0.36, double.NaN, double.NaN),
                S("cornrows", HairFamily.Cropped, "crop"),
                S("bald", HairFamily.Bald, "bald"),
                S("pageboy", HairFamily.Loose, "medium", 0.09, 0.05).H(0.3, -0.82, -0.95, blunt: true),
                S("mopTop", HairFamily.Loose, "medium", 0.13, 0.07).H(0.33, -0.45, -0.9, flare: 0.04),
                S("modBob", HairFamily.Loose, "medium", 0.1, 0.06).H(0.27, -1.08, -1.12, blunt: true),
                S("precisionBob", HairFamily.Loose, "medium", 0.09, 0.05).H(double.NaN, -1.05, -0.85, blunt: true),
                S("mullet", HairFamily.Loose, "medium", 0.11, 0.04, 0.05).H(0.45, -0.25, -2.1).T("wavy"),
                S("sweptBack", HairFamily.Loose, "medium", 0.12, 0.05, 0.24).H(double.NaN, -0.45, -1.45).T("wavy"),
                S("renaissanceCurls", HairFamily.Curls, "medium", 0.16, 0.09).H(0.52, -0.95, -1.35, flare: 0.1).T("curly"),
                S("fingerWave", HairFamily.Loose, "medium", 0.06, 0.04).H(double.NaN, -0.62, -0.55, blunt: true).T("wavy"),
                S("long", HairFamily.Loose, "long", 0.09, 0.05).H(double.NaN, -2.5, -3.7, drape: 0.55),
                S("longWaves", HairFamily.Loose, "long", 0.1, 0.06).H(double.NaN, -2.3, -3.2, drape: 0.5, flare: 0.05).T("wavy"),
                S("hime", HairFamily.Loose, "long", 0.075, 0.05).H(0.2, -1.05, -3.8, blunt: true, drape: 0.4),
                S("afro", HairFamily.Curls, "short", 0.36, 0.18).T("coily"),
                S("bun", HairFamily.TiedBack, "tied", 0.045, 0.025).P(Knot(0.62, Pi, 0.3, 0.28, 0.32, band: true)),
                S("topknot", HairFamily.Topknot, "tied", 0.05, 0.03).P(Knot(0.18, Pi, 0.24, 0.3, 0.24, 0.05, band: true),
                    new HairPart { Kind = HairPart.Kinds.Ribbon, Polar = 0.42, Azimuth = Pi, Count = 2, Length = 1.9, Tie = "#2a3a5c" }),
                S("sangtuLoose", HairFamily.Topknot, "tied", 0.06, 0.035).P(Knot(0.32, Pi, 0.24, 0.26, 0.24, 0.03, band: true),
                    Plait(1.25, 1.35, 1.1, 0.05, false, fall: "side", mirror: true)),
                S("daenggi", HairFamily.Braids, "tied", 0.055, 0.035).P(Plait(1.5, Pi, 4.4, 0.6, true, 0.12, tie: "#5a2220")),
                S("topKnotFade", HairFamily.Topknot, "crop", 0.06, 0.03, 0, 1.0).P(Knot(0.42, Pi, 0.22, 0.2, 0.22, band: true)),
                S("ponytail", HairFamily.TiedBack, "tied", 0.04, 0.02).P(Plait(1.2, Pi, 2.6, 0.95, false, 0.28)),
                S("sakayaki", HairFamily.Topknot, "tied", 0.045, 0.03).P(new HairPart { Kind = HairPart.Kinds.Chonmage, Polar = 0.62, Azimuth = Pi }),
                S("queue", HairFamily.Queue, "tied", 0.04, 0.025).P(Plait(0.95, Pi, 5.2, 0.6, true, 0.1, tie: "#141212")),
                S("mongolBraid", HairFamily.Braids, "crop").P(Plait(1.95, Pi, 3.2, 0.55, true, 0.05)),
                S("kegul", HairFamily.Braids, "tied", 0.035, 0.025).P(Plait(0.62, 0, 0.55, 0.08, false, fall: "side"),
                    Plait(1.55, 2.0, 1.5, 0.35, true, fall: "side", mirror: true, loop: true)),
                S("vikingUndercut", HairFamily.Braids, "crop", 0.05, 0.03, 0, 0.95).P(Plait(1.7, Pi, 2.6, 0.55, true, 0.12)),
                S("nativeBraids", HairFamily.Braids, "tied", 0.06, 0.04).P(Plait(1.75, 1.85, 4.2, 0.5, true, fall: "front", mirror: true, tie: "#7a4a24")),
                S("shieldmaiden", HairFamily.Braids, "tied", 0.04, 0.03).P(Plait(1.6, 1.6, 3.0, 0.1, true, fall: "front", mirror: true)),
                S("maasaiBraids", HairFamily.Locs, "tied", 0.03, 0.02).P(new HairPart { Kind = HairPart.Kinds.Ropes, Count = 30, Length = 2.9, Share = 0.025, Braid = true }),
                S("dreads", HairFamily.Locs, "medium", 0.035, 0.02).P(new HairPart { Kind = HairPart.Kinds.Ropes, Count = 20, Length = 1.9, Share = 0.04 }),
                S("ringletPigtails", HairFamily.Braids, "tied", 0.05, 0.03).T("curly").P(Plait(1.6, 1.9, 1.9, 0.4, false, fall: "side", mirror: true)),
                S("ringlets", HairFamily.Curls, "long", 0.1, 0.06).H(double.NaN, -1.9, -2.2, flare: 0.08).T("curly"),
                S("powderedWig", HairFamily.TiedBack, "long", 0.1, 0.06).P(Plait(1.85, Pi, 1.2, 0.4, false, 0.05, tie: "#0e0e10")),
                S("matronUpdo", HairFamily.TiedBack, "tied", 0.08, 0.05).T("wavy").P(Knot(0.75, Pi, 0.34, 0.3, 0.36, 0.04)),
                S("braidedUpdo", HairFamily.TiedBack, "tied", 0.06, 0.04).P(Knot(1.1, Pi, 0.3, 0.26, 0.4, band: false)),
                S("victorianUpdo", HairFamily.TiedBack, "tied", 0.08, 0.05).P(Knot(0.7, Pi, 0.3, 0.3, 0.32)),
                S("gibson", HairFamily.TiedBack, "tied", 0.16, 0.1).P(Knot(0.3, Pi, 0.3, 0.4, 0.44, 0.1)),
                S("edoPinned", HairFamily.TiedBack, "tied", 0.1, 0.06).P(Knot(0.5, Pi, 0.34, 0.3, 0.4, 0.05)),
            };
            var shapes = new Dictionary<string, HairShape>();
            foreach (HairShape s in list) shapes[s.Key] = s;
            // what the web's table holds that these numbers take from it: the painted scalp's shaved pate and stubble (hairmass.js `scalp`, `stubble`)
            shapes["sakayaki"].Scalp = "pate";
            shapes["queue"].Scalp = "front";
            shapes["kegul"].Scalp = "band";
            shapes["kegul"].ShavedSide = 1.3;
            shapes["kegul"].ShavedBack = 1.25;
            shapes["fade"].Stubble = 0.45;
            shapes["twoBlock"].Stubble = 0.55;
            shapes["topKnotFade"].Stubble = 0.4;
            shapes["mongolBraid"].Stubble = 0.35;
            shapes["vikingUndercut"].Stubble = 0.35;
            // (lane hair 2: the lead's review, the web's afro read far too large in the Unity look; about 60% of its hair's reach beyond the skull)
            shapes["afro"].Round = new[] { 1.25, 1.52, 1.45, 1.52, 0.22 };
            shapes["renaissanceCurls"].Round = new[] { 1.15, 1.25, 1.25, 1.25, 0.04 };
            shapes["mopTop"].Round = new[] { 1.18, 1.2, 1.22, 1.22, 0.06 };
            return shapes;
        }

        /// <summary>The facial hair (face.js FACE_LOOK.facialHair: none, mustache, handlebar, beard, longBeard; 'stubble' is recorded as none).</summary>
        public static bool Beard(string facialHair) => facialHair == "beard" || facialHair == "longBeard";
        public static bool Mustache(string facialHair) => Beard(facialHair) || facialHair == "mustache" || facialHair == "handlebar" || facialHair == "goatee";
    }
}
