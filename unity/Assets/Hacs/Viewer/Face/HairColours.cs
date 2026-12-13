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

        /// <summary>Make a bannerman's hair (his painted scalp's and his hair cards' colour) Jurchen black. True if it was changed.</summary>
        public static bool Apply(FighterInfo info)
        {
            FaceCast cast = info?.Body?.Face?.Cast;
            if (cast == null || !Bannerman(info)) return false;
            bool changed = !cast.Paint.Equals(Jurchen);
            cast.Paint = Jurchen;
            cast.Hair = Jurchen;
            return changed;
        }
    }
}
