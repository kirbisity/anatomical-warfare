using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The material each part of a split body is drawn in (src/render.js skinParts :3047-3112, detailtex.js armourDetailMaterial and clothDetailMaterial,
    /// wardrobe.js steelMaterial): <c>Hacs/Armour</c> in a mode, the tile's textures from Resources/Armour (unity/Tools~/gen-armourtex.mjs), the
    /// kit's lace and gilt as the laced tiles' cords. Look differences from the page: the page's steel reflects a painted gradient sky
    /// (steelEnvironment), Unity's reflects its own; the armour decoration over a plate harness (armourDecorMaterial) is not drawn.
    /// </summary>
    public static class SplitMaterials
    {
        /// <summary>detailmaps.js DETAIL_MAPS.polish: what a metal tile's baked roughness is multiplied by.</summary>
        public const double Polish = 0.55;
        public const double SteelMetalness = 0.9, SteelRoughness = 0.26;
        public const double LacquerMetalness = 0.45, LacquerRoughness = 0.3;
        public const double FoilMetalness = 0.85, FoilRoughness = 0.3;
        public const double ClothRoughness = 0.85;

        private static readonly int Mode = Shader.PropertyToID("_Mode"), Metallic = Shader.PropertyToID("_Metallic"), Roughness = Shader.PropertyToID("_Roughness"),
            MainTex = Shader.PropertyToID("_MainTex"), BumpMap = Shader.PropertyToID("_BumpMap"), OrmTex = Shader.PropertyToID("_OrmTex"),
            CordA = Shader.PropertyToID("_CordA"), CordB = Shader.PropertyToID("_CordB"), Plates = Shader.PropertyToID("_Plates"),
            Atlas = Shader.PropertyToID("_Atlas"), AtlasInfo = Shader.PropertyToID("_AtlasInfo"), Fabric = Shader.PropertyToID("_Fabric"),
            ClothFloor = Shader.PropertyToID("_ClothFloor");

        /// <summary>
        /// (Unity) The least roughness of each cloth family's weave (CLOTH_FAMILIES), by what it is woven of. Taken at the atlas's own roughness, a wool robe
        /// lit from behind by a low sun glazed near white at a grazing angle (the Ming garrison's vent, the sepoy's armpit); wool, linen, cotton, hemp and felt
        /// are matte. Silk's weaves (damask, cloud damask, brocade) and the flat cell (satin) keep their gloss; leather lies between. Families not named: none.
        /// </summary>
        public static readonly Dictionary<string, float> ClothFloorOf = new Dictionary<string, float>
        {
            { "plain", 0.9f }, { "twill", 0.9f }, { "denim", 0.9f }, { "quilt", 0.92f }, { "diamondQuilt", 0.92f }, { "felt", 0.92f }, { "jack", 0.92f },
            { "tapestry", 0.88f }, { "knit", 0.9f }, { "straw", 0.9f }, { "camo", 0.88f }, { "cordura", 0.8f }, { "ripstop", 0.8f }, { "fur", 0.85f },
            { "feathers", 0.7f }, { "leather", 0.6f },
        };

        private static float[] _clothFloors;

        /// <summary>Each atlas cell's least roughness (<see cref="ClothFloorOf"/> by the family drawn in it; 0 where none is set).</summary>
        public static float[] ClothFloors()
        {
            if (_clothFloors != null) return _clothFloors;
            var floors = new float[64];
            DressValue families = PaintTables.Table("CLOTH_FAMILIES");
            for (int i = 0; i < families.Count; i++)
            {
                int cell = (int)families.Items[i].Get("cell").AsNumber();
                if (cell >= 0 && cell < floors.Length && ClothFloorOf.TryGetValue(families.Keys[i], out float floor)) floors[cell] = floor;
            }
            return _clothFloors = floors;
        }

        /// <summary>
        /// The tiles of cloth over riveted plates (the Ming dingjia's wool, the European brigandine's velvet): their metal is the rivet heads alone. The
        /// shader draws the rest as matte quilted cloth with a grazing sheen, never as polished metal or lacquer (the owner, 12-19: the brigandine read as
        /// shiny leather: its cloth took the tile's metal roughness, 0.55, and the finish's lacquer); the heads in the kit's stud colour (role <c>stud</c>).
        /// </summary>
        public static bool FabricShell(string kind) => kind == "brigandine" || kind == "euroBrigandine";

        /// <summary>The numbers a tile's material takes, apart from Unity (so a test can check them against the page's).</summary>
        public struct Look
        {
            public int Mode;
            public double Metalness, Roughness;
            /// <summary>A laced tile's plates across and rows up (0: none).</summary>
            public double PlatesAcross, PlatesRows;
            /// <summary>Cloth over plates (<see cref="FabricShell"/>): matte cloth, the metal its rivet heads alone.</summary>
            public bool Fabric;
            public string CordA, CordB;
        }

        /// <summary>
        /// The look of a part: <paramref name="matte"/> `armor.matte` (leather or horn: the tiles as cloth, no metal), <paramref name="lacquer"/> a lamellar
        /// or okegawa kit's (render.js :2713: less of a mirror), <paramref name="cord"/> the armour's own lace cord, else its people's (null: the lace role).
        /// </summary>
        public static Look LookOf(SplitRole role, string kind, bool matte, bool lacquer)
        {
            switch (role)
            {
                case SplitRole.Steel:
                    return new Look { Mode = 1, Metalness = lacquer ? LacquerMetalness : SteelMetalness, Roughness = lacquer ? LacquerRoughness : SteelRoughness };
                case SplitRole.Tile:
                {
                    DressValue spec = PaintTables.Table("DETAIL_ARMOUR").Get(kind);
                    bool fabric = spec.Get("fabric").AsBool();
                    string masks = spec.Get("masks").AsString();
                    double metalness = fabric ? 1 : lacquer ? LacquerMetalness : kind == "kozane" ? 0.5 : 1;
                    bool laced = masks == "lace" && !spec.Get("columns").IsNull;
                    var look = new Look
                    {
                        Mode = 2,
                        // armourDetailMaterial: roughness `polish` (matte: 1), metalness (matte: 0); a fabric tile's roughness is then 1
                        Metalness = matte && !fabric ? 0 : metalness,
                        Roughness = matte || fabric ? 1 : Polish,
                        PlatesAcross = laced ? spec.Get("columns").AsNumber() : 0,
                        PlatesRows = laced ? spec.Get("rows").AsNumber() : 0,
                    };
                    switch (masks)
                    {
                        case "gold": look.CordA = look.CordB = "gold"; break;
                        case "lace": look.CordA = look.CordB = "lace"; break;
                        case "fittings": look.CordA = "gold"; look.CordB = "lace"; break;
                    }
                    if (FabricShell(kind)) { look.Fabric = true; look.CordA = look.CordB = "stud"; }
                    if (kind == "lamellae") look.CordA = look.CordB = "cord";
                    if (kind == "kozane") look.CordA = look.CordB = "lace";
                    return look;
                }
                case SplitRole.Cloth: return new Look { Mode = 3, Metalness = 0, Roughness = ClothRoughness };
                case SplitRole.Foil: return new Look { Mode = 4, Metalness = FoilMetalness, Roughness = FoilRoughness };
                default: return new Look { Mode = 0, Metalness = 0, Roughness = 1 };
            }
        }

        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static Texture2D Load(string name)
        {
            if (!Textures.TryGetValue(name, out Texture2D t)) Textures[name] = t = Resources.Load<Texture2D>("Armour/" + name);
            return t;
        }

        /// <summary>
        /// A material for a part (null where its textures are not in Resources/Armour: the part then wears steel's). <paramref name="palette"/>: the dress's
        /// role colours (the lace and gilt of the cords); <paramref name="cord"/>: a lamellar kit's cord colour (a hex number; render.js :3066), or NaN.
        /// </summary>
        public static Material Make(Shader shader, SplitRole role, string kind, RolePalette palette, bool matte, bool lacquer, double cord = double.NaN)
        {
            Look look = LookOf(role, kind, matte, lacquer);
            var material = new Material(shader) { name = "Armour " + role + (kind != null ? " " + kind : "") };
            material.SetFloat(Mode, look.Mode);
            material.SetFloat(Metallic, (float)look.Metalness);
            material.SetFloat(Roughness, (float)look.Roughness);
            if (role == SplitRole.Tile)
            {
                Texture2D albedo = Load("tile-" + kind + "-albedo");
                if (albedo == null) return Make(shader, SplitRole.Steel, null, palette, matte, lacquer);
                material.SetTexture(MainTex, albedo);
                material.SetTexture(BumpMap, Load("tile-" + kind + "-normal"));
                material.SetTexture(OrmTex, Load("tile-" + kind + "-orm"));
                material.SetColor(CordA, CordColor(look.CordA, palette, cord));
                material.SetColor(CordB, CordColor(look.CordB, palette, cord));
                material.SetVector(Plates, new Vector4((float)look.PlatesAcross, (float)look.PlatesRows, 0, 0));
                material.SetFloat(Fabric, look.Fabric ? 1f : 0f);
            }
            else if (role == SplitRole.Cloth || role == SplitRole.Foil)
            {
                material.SetTexture(Atlas, Load("cloth-atlas"));
                material.SetVector(AtlasInfo, new Vector4(8, 256, 16, 2048));
                // (one table for every cloth, set for all shaders: a material's own array did not reach the sheets' draw; set with each cloth material,
                // so it is there after the editor reloads its scripts too)
                Shader.SetGlobalFloatArray(ClothFloor, ClothFloors());
            }
            return material;
        }

        private static Color CordColor(string which, RolePalette palette, double cord)
        {
            if (which == null || palette == null) return Color.white;
            if (which == "cord" && !double.IsNaN(cord)) { var c = new R128Color(cord); return new Color((float)c.R, (float)c.G, (float)c.B); }
            R128Color role = palette.Get(which == "cord" ? "lace" : which);
            return role == null ? Color.white : new Color((float)role.R, (float)role.G, (float)role.B);
        }
    }
}
