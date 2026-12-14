using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The viewer's hair-colour overrides of a recorded man. Jurchen bannermen (cast.js Bannerman) are recorded with a random hair colour
    /// (sarhu60: blond #c9a25e, Nurhaci #6b4a2a), and the sim keeps it (fixing it there changes the world hashes), so the viewer draws them
    /// near-black #120d0a, as the faces manifest gives the roster's Jurchen. Full heads, crowd heads and the hair cards all read
    /// <see cref="FaceCast.Paint"/>, so this is applied to the record before any head is built.
    /// </summary>
    public static class HairColours
    {
        public static readonly Color32 Jurchen = new Color32(0x12, 0x0d, 0x0a, 255);

        /// <summary>A Jurchen bannerman: a banner outfit (bannerArmour, bayara), a Jurchen, Later Jin or Manchu faction, or Nurhaci.</summary>
        public static bool Bannerman(FighterInfo info)
        {
            if (info == null) return false;
            if (info.Name == "Nurhaci") return true;
            DressInputs dress = info.Dress;
            if (dress == null) return false;
            string kind = dress.Kind;
            if (kind == "bannerArmour" || kind == "bayara") return true;
            string faction = (dress.Faction ?? "").ToLowerInvariant();
            return faction.Contains("jurchen") || faction.Contains("laterjin") || faction.Contains("later jin") || faction.Contains("manchu");
        }

        /// <summary>
        /// (mac-hair pass 5) The viewer's hair-style overrides, by the recorded man's name: the roster's style stays in the sim (hair feeds the world hash),
        /// the viewer draws this one. The Colosseum flagship's retiarius is recorded with a pageboy; a Roman arena fighter wore a short crop, close at
        /// the sides with a short fringe (<see cref="HairStyles"/> "caesar").
        /// </summary>
        public static readonly System.Collections.Generic.Dictionary<string, string> Styles = new System.Collections.Generic.Dictionary<string, string>
        {
            { "Retiarius", "caesar" },
        };

        /// <summary>Give a man in <see cref="Styles"/> his drawn style, and its painted scalp, length and stubble. True if it was changed.</summary>
        public static bool ApplyStyle(FighterInfo info)
        {
            FaceCast cast = info?.Body?.Face?.Cast;
            if (cast == null || info.Name == null || !Styles.TryGetValue(info.Name, out string style) || cast.HairStyle == style) return false;
            HairShape shape = HairStyles.Of(style);
            cast.HairStyle = style;
            cast.HairLength = shape.Length;
            cast.HairScalp = shape.Scalp;
            cast.HairStubble = shape.Stubble;
            return true;
        }

        /// <summary>Make a bannerman's hair (his painted scalp's and his hair cards' colour) Jurchen black, and draw a styled man's style. True if either changed.</summary>
        public static bool Apply(FighterInfo info)
        {
            bool styled = ApplyStyle(info);
            FaceCast cast = info?.Body?.Face?.Cast;
            if (cast == null || !Bannerman(info)) return styled;
            bool changed = !cast.Paint.Equals(Jurchen);
            cast.Paint = Jurchen;
            cast.Hair = Jurchen;
            return changed;
        }
    }
}
