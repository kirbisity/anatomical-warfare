namespace Hacs.Viewer
{
    /// <summary>What a kit's zones are made of (kit v1's list): a colour, or a slot of the wearer's own with a share of it, how much metal, how rough, and which finish the kit's shader gives it. No UnityEngine here.</summary>
    public struct KitZone
    {
        public const int Metal = 0, Cloth = 1, Hide = 2, Tuft = 3, Lacquer = 4, Mail = 5;
        /// <summary>What the coarse levels have drawn on them in place of the near level's pieces: a brigandine's rivet heads on its cloth, lames laced with pairs of cords (a skirt's, close set, and a shoulder guard's, wider), and small plates with a stitch each. Spaced as the near levels' are, so a man does not change as he comes near.</summary>
        public const int Rivets = 6, Laced = 7, Stitched = 8, LacedWide = 9;
        /// <summary>A brigandine's inside: its iron plates, on faces of their own.</summary>
        public const int Plates = 10;
        /// <summary>A soldier's coarse cloth: hemp, its threads thick and uneven.</summary>
        public const int Hemp = 11;
        /// <summary>A brigandine's heads as they draw its plates (the owner, 12-25): in full rows and half rows, straight under each other.</summary>
        public const int Boxed = 13;
        /// <summary>Heads 42 mm apart, every row half a step on from the last.</summary>
        public const int Apart = 14;
        /// <summary>Iron lamellar: long plates laced in rows of 62 mm, the cord in the wearer's fourth colour; its uv metres across, and down from a row's top.</summary>
        public const int Lamellar = 15;
        /// <summary>A lacquered lame's edge, where the black thins on the iron and takes the light; and a barrel of such lames on the coarse levels, their edges drawn.</summary>
        public const int LacquerEdge = 16, Lamed = 17;
        /// <summary>Printed leather, the wearer's own (his third colour) under a pale stencil: the face of a great armour.</summary>
        public const int Printed = 18;
        /// <summary>A soldier's iron: black from the forge, rubbed bright on its rims, rusted in patches where rain stands.</summary>
        public const int OldIron = 12;
        /// <summary>Poor cloth after a fire: hemp, black in patches with soot (its broad smears are in the kit's own points, <see cref="KitFile.Soot"/>), its threads rubbed pale, limp folds in it.</summary>
        public const int Sooted = 18;
        /// <summary>The colour a stud takes: gilt, or white metal by the man.</summary>
        public const int StudTint = 4;
        /// <summary>The red of a soldier's lacquered hat: vermilion or a deep red, by the man; worn to the iron at its brim (its uv.y: metres from the edge).</summary>
        public const int RedTint = 5;
        /// <summary>A harness's steel in its wearer's finish, and its borders and rivets (<see cref="KitRecipe.Finished"/>; HacsKitVert.hlsl).</summary>
        public const int SteelTint = 6, EdgeTint = 7;

        /// <summary>The zone on a harness whose steel is its wearer's: steel and gilt take his finish, all else is as it was.</summary>
        public static KitZone OfHarness(KitZone zone, string name)
        {
            if (name == "steel" || name == "steel_white") zone.Tint = SteelTint;
            else if (name == "gilt") zone.Tint = EdgeTint;
            return zone;
        }
        /// <summary>How much closer than its finish has it a pattern is set (0: as it has it).</summary>
        public float Closer;

        /// <summary>The wearer's colour it takes (0-3; 4, a stud's metal), or -1: its own.</summary>
        public int Tint;
        /// <summary>Linear; over a tint, a share of it.</summary>
        public float R, G, B;
        public float Metallic, Roughness;
        public int Finish;

        private static KitZone Of(int tint, float r, float g, float b, float metallic, float roughness, int finish) =>
            new KitZone { Tint = tint, R = r, G = g, B = b, Metallic = metallic, Roughness = roughness, Finish = finish };

        /// <summary>
        /// The zone on a coarse level, where what the near level models is drawn: the kits made before the zones "riveted", "laced" and "stitched" say it by their parts.
        /// </summary>
        public static KitZone Coarse(string kit, string part, string zone)
        {
            if ((kit == "SamuraiTosei" || kit == "NightPatrol") && (zone == "cloth" || zone == "lacquer"))
            {
                if (part == "lThighGuard" || part == "rThighGuard") return Named("stitched");
                if (part == "lShoulder" || part == "rShoulder") return Named("laced_wide");
                if (part.StartsWith("skirt.", System.StringComparison.Ordinal)) return Named("laced");
            }
            return Of(kit, zone);
        }

        /// <summary>The zone as a kit has it: the night patrol's fittings and helmet lining are blackened, where another's are gilt and pale.</summary>
        public static KitZone Of(string kit, string zone)
        {
            if (kit == "NightPatrol")
                switch (zone)
                {
                    case "gilt": return Of(-1, 0.011f, 0.011f, 0.015f, 0.9f, 0.35f, Metal);
                    case "felt": return Of(-1, 0.020f, 0.020f, 0.021f, 0, 0.95f, Cloth);
                    case "leather": return Of(-1, 0.020f, 0.012f, 0.008f, 0, 0.55f, Hide);
                    case "sash": return Of(-1, 0.008f, 0.008f, 0.009f, 0, 0.75f, Cloth);
                }
            return Named(zone);
        }

        /// <summary>The zone of a name; one not known is the kit's main cloth.</summary>
        public static KitZone Named(string zone)
        {
            switch (zone)
            {
                case "steel": return Of(-1, 0.42f, 0.42f, 0.43f, 0.9f, 0.32f, Metal);
                // (a white harness, polished as the common soldier's plate is not)
                case "steel_white": return Of(-1, 0.55f, 0.555f, 0.57f, 0.92f, 0.30f, Metal);
                case "copper": return Of(-1, 0.46f, 0.175f, 0.085f, 0.92f, 0.36f, Metal);
                case "steel_dark": return Of(-1, 0.10f, 0.10f, 0.105f, 0.85f, 0.42f, Metal);
                case "gilt": return Of(-1, 0.67f, 0.39f, 0.056f, 0.95f, 0.3f, Metal);
                case "stud": return Of(StudTint, 0.67f, 0.39f, 0.056f, 0.95f, 0.3f, Metal);
                case "plates": return Of(-1, 0.2f, 0.223f, 0.252f, 0.82f, 0.48f, Plates);
                case "lacquer": return Of(3, 1, 1, 1, 0.1f, 0.3f, Lacquer);
                case "cloth_light": return Of(1, 1, 1, 1, 0, 0.88f, Cloth);
                case "cloth_dark": return Of(0, 0.45f, 0.45f, 0.45f, 0, 0.93f, Cloth);
                case "sleeve": return Of(1, 1, 1, 1, 0, 0.9f, Cloth);
                case "sash": return Of(2, 1, 1, 1, 0, 0.75f, Cloth);
                case "tuft": return Of(2, 1, 1, 1, 0, 0.8f, Tuft);
                case "riveted": return Of(0, 1, 1, 1, 0, 0.9f, Rivets);
                // (a full row, a half row under it: one plate, one box; the family's uv counts the steps, Tools~ mingline/lattice.py)
                case "riveted_boxed": return Of(0, 1, 1, 1, 0, 0.9f, Boxed);
                // (the soldiers' ochre coats: every row alike, each half a step on from the last)
                case "riveted_apart": return Of(0, 1, 1, 1, 0, 0.93f, Apart);
                case "laced": return Of(3, 1, 1, 1, 0.1f, 0.3f, Laced);
                case "laced_wide": return Of(3, 1, 1, 1, 0.1f, 0.3f, LacedWide);
                case "stitched": return Of(3, 1, 1, 1, 0.1f, 0.3f, Stitched);
                case "mail": return Of(-1, 0.30f, 0.30f, 0.31f, 0.85f, 0.42f, Mail);
                // (scoured mail, beside a white harness: in the shade under an arm the dark iron was a hole)
                case "mail_white": return Of(-1, 0.56f, 0.56f, 0.575f, 0.85f, 0.42f, Mail);
                case "leather": return Of(-1, 0.075f, 0.035f, 0.018f, 0, 0.55f, Hide);
                case "boot": return Of(-1, 0.012f, 0.011f, 0.011f, 0, 0.7f, Hide);
                // ---- the brigandine family's (KitRecipes)
                case "hemp": return Of(0, 1, 1, 1, 0, 0.95f, Hemp);
                case "trim": return Of(3, 1, 1, 1, 0, 0.93f, Cloth);
                case "iron": return Of(-1, 0.20f, 0.193f, 0.176f, 0.88f, 0.40f, OldIron);
                case "gilt_dull": return Of(-1, 0.42f, 0.27f, 0.075f, 0.9f, 0.45f, Metal);
                case "lacquer_brown": return Of(-1, 0.048f, 0.016f, 0.011f, 0.1f, 0.3f, Lacquer);
                case "lamellar": return Of(-1, 0.150f, 0.156f, 0.160f, 0.75f, 0.42f, Lamellar);
                case "lacquer_red": return Of(RedTint, 0.40f, 0.020f, 0.011f, 0.1f, 0.3f, Lacquer);
                // (gold painted on it with a brush: more colour than mirror, so the character reads in any light)
                case "gold_leaf": return Of(-1, 0.60f, 0.385f, 0.115f, 0.35f, 0.36f, Lacquer);
                case "cord_red": return Of(-1, 0.21f, 0.016f, 0.014f, 0, 0.9f, Cloth);
                case "lacquer_black": return Of(-1, 0.012f, 0.012f, 0.014f, 0.1f, 0.26f, Lacquer);
                case "black": return Of(-1, 0.014f, 0.013f, 0.014f, 0, 0.93f, Cloth);
                case "wrap": return Of(-1, 0.135f, 0.185f, 0.262f, 0, 0.93f, Hemp);
                case "patch": return Of(-1, 0.50f, 0.39f, 0.245f, 0, 0.93f, Hemp);
                case "ink": return Of(-1, 0.012f, 0.011f, 0.010f, 0, 0.9f, Cloth);
                case "wood": return Of(-1, 0.11f, 0.050f, 0.024f, 0, 0.6f, Hide);
                case "gourd": return Of(-1, 0.50f, 0.235f, 0.050f, 0, 0.42f, Hide);
                case "tuft_red": return Of(-1, 0.33f, 0.014f, 0.012f, 0, 0.8f, Tuft);
                case "hair_black": return Of(-1, 0.010f, 0.009f, 0.009f, 0, 0.7f, Tuft);
                // ---- the fugitives' (Tools~ poor/hanbok.py): charcoal, the collar, ribbons and bands two steps lighter
                case "sooted": return Of(-1, 0.062f, 0.060f, 0.056f, 0, 0.95f, Sooted);
                case "sooted_light": return Of(-1, 0.200f, 0.194f, 0.176f, 0, 0.95f, Sooted);
                case "sooted_under": return Of(-1, 0.130f, 0.126f, 0.115f, 0, 0.95f, Sooted);
                case "worn": return Of(-1, 0.210f, 0.200f, 0.185f, 0, 0.95f, Sooted);
                case "charred": return Of(-1, 0.0075f, 0.0068f, 0.0060f, 0, 1f, Hemp);
                case "hair_grey": return Of(-1, 0.115f, 0.115f, 0.120f, 0, 0.7f, Tuft);
                case "horn": return Of(-1, 0.012f, 0.010f, 0.009f, 0, 0.28f, Hide);
                case "teeth": return Of(-1, 0.22f, 0.17f, 0.10f, 0, 0.45f, Hide);
                // ---- the samurai family's: plaited straw; a bare foot in it, tanned and dusty, one tone for all of them
                case "straw": return Of(-1, 0.42f, 0.29f, 0.12f, 0, 0.92f, Hemp);
                case "leather_print": return Of(2, 1, 1, 1, 0, 0.6f, Printed);
                case "lacquer_edge": return Of(3, 1, 1, 1, 0.1f, 0.26f, LacquerEdge);
                case "lamed": return Of(3, 1, 1, 1, 0.1f, 0.3f, Lamed);
                case "foot": return Of(-1, 0.33f, 0.185f, 0.112f, 0, 0.62f, Hide);
                case "felt": return Of(-1, 0.6f, 0.57f, 0.5f, 0, 0.95f, Cloth);
                default: return Of(0, 1, 1, 1, 0, 0.9f, Cloth);
            }
        }
    }
}
