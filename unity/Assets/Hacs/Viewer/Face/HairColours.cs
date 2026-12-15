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

        /// <summary>
        /// (w4l) The hair customs (haircustoms.js, <see cref="Hacs.Game.Frames.HrplHair"/>) of the peoples whose men were dark-haired: Japan, Korea and
        /// China (the Korean kits are of the 'chinese' faction), the Jurchen, the steppe and the Americas. A soldier made on the spot (cast.js
        /// varyCharacter, `look.hairDealt`) is recorded with a hair colour drawn from every people's (CAST.looks.hairColor: blond and red among
        /// them), as the web draws it too; the viewer draws his hair dark as a named man of his kit is authored (roster.js, cast.js: '#120d0a').
        /// </summary>
        private static readonly System.Collections.Generic.HashSet<string> DarkCustoms = new System.Collections.Generic.HashSet<string>
        {
            "japanese", "ashigaru", "ronin", "han", "manchu", "wokou", "republicChina", "wuxia", "steppe", "hunnic", "mexica", "mexicaElite", "inca",
        };

        /// <summary>The dark colours a dealt man's hair is drawn in, his own kept where it is one of them (cast.js's authored blacks and dark browns).</summary>
        private static readonly Color32[] Darks = { new Color32(0x12, 0x0d, 0x0a, 255), new Color32(0x1a, 0x12, 0x0c, 255), new Color32(0x2a, 0x1a, 0x10, 255) };

        /// <summary>A man dealt his look on the spot (`look.hairDealt`) whose kit's or faction's people wore dark hair: the dark colour he is drawn in, else null.</summary>
        public static Color32? PeoplesDark(FighterInfo info, Color32 recorded)
        {
            DressInputs dress = info?.Dress;
            if (dress == null || !Js2.Truthy(dress.Inputs.Get("look").Get("hairDealt"))) return null;
            string custom = Hacs.Game.Frames.HrplHair.KitHair(dress.Kind) ?? Hacs.Game.Frames.HrplHair.FactionHair(dress.Faction);
            if (custom == null || !DarkCustoms.Contains(custom)) return null;
            foreach (Color32 dark in Darks) if (dark.Equals(recorded)) return dark;
            // (his own pick among them, by the recorded colour: the same man the same dark every time)
            int seed = recorded.r * 31 + recorded.g * 7 + recorded.b;
            return Darks[seed % Darks.Length];
        }

        /// <summary>Make a bannerman's hair (his painted scalp's and his hair cards' colour) Jurchen black, a dealt man of a dark-haired people's dark,
        /// and draw a styled man's style. True if any changed.</summary>
        public static bool Apply(FighterInfo info)
        {
            bool styled = ApplyStyle(info);
            FaceCast cast = info?.Body?.Face?.Cast;
            if (cast == null) return styled;
            Color32? dark = Bannerman(info) ? Jurchen : PeoplesDark(info, cast.Paint);
            if (dark == null) return styled;
            bool changed = !cast.Paint.Equals(dark.Value) || !cast.Hair.Equals(dark.Value);
            cast.Paint = dark.Value;
            cast.Hair = dark.Value;
            return changed || styled;
        }
    }
}
