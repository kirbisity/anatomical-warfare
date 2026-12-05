using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>What an armour piece is made of, from its paint (src/armourkinds.js pieceMaterial :659-683; the build's tablePiece reads it too).</summary>
    public static class PaintPieces
    {
        private static bool In(string s, params string[] set)
        {
            for (int i = 0; i < set.Length; i++) if (set[i] == s) return true;
            return false;
        }

        /// <summary>
        /// 'steel', 'mail', 'armor', 'pad', 'kozane', 'lamellae', 'scales', 'studded', 'boned', or null. <paramref name="paint"/> is a role name (a
        /// string) or the kit's paint object (ARMOR_KINDS: `mail`, `lamellae`, `rows`, `base`, ...).
        /// </summary>
        public static string PieceMaterial(DressValue paint)
        {
            if (paint.IsNull || paint.Kind == DressKind.False) return null;
            if (paint.IsString) return In(paint.Text, "steel", "steel2", "gold") ? "steel" : In(paint.Text, "mail", "armor", "pad") ? paint.Text : null;
            if (!paint.IsObject) return null;
            if (PaintRoles.Truthy(paint.Get("mail"))) return "mail";
            if (PaintRoles.Truthy(paint.Get("lamellae"))) return PaintRoles.Truthy(paint.Get("pointDown")) ? "scales" : "lamellae";
            if (PaintRoles.Truthy(paint.Get("scales"))) return "scales";
            if (PaintRoles.Truthy(paint.Get("kozane"))) return "kozane";
            if (PaintRoles.Truthy(paint.Get("studded")) || (PaintRoles.Truthy(paint.Get("rivets")) && paint.Get("base").IsString && paint.Get("base").Text == "cloth")) return "studded";
            if (PaintRoles.Truthy(paint.Get("lames"))) return "steel";
            // Cloth over bones (a corset: whalebone or steel in stitched channels).
            if (PaintRoles.Truthy(paint.Get("boning"))) return "boned";
            var roles = new List<string>();
            DressValue rows = paint.Get("rows");
            for (int i = 0; i < rows.Count; i++) roles.Add(rows[i].IsString ? rows[i].Text : null);
            if (PaintRoles.Truthy(paint.Get("base"))) roles.Add(paint.Get("base").IsString ? paint.Get("base").Text : null);
            if (PaintRoles.Truthy(paint.Get("mon"))) roles.Add(paint.Get("mon").Count > 2 && paint.Get("mon")[2].IsString ? paint.Get("mon")[2].Text : null);
            if (roles.Count == 0) return null;
            // (Plates set in mail, rows of each, are steel: the mail and plate tile has both.)
            bool allMetal = true, anyNotMail = false, allArmorOrGold = true;
            foreach (string role in roles)
            {
                if (!In(role, "steel", "steel2", "gold", "mail")) allMetal = false;
                if (role != "mail") anyNotMail = true;
                if (!In(role, "armor", "gold")) allArmorOrGold = false;
            }
            if (allMetal && anyNotMail) return "steel";
            if (allArmorOrGold) return "armor";
            return null;
        }
    }
}
