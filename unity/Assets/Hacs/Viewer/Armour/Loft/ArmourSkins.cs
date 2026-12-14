using System;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>A man's lofted armour painted and split (render.js paintBody and skinParts), before any of it is made a Unity mesh.</summary>
    public sealed class ArmourPaint
    {
        public FitFinal Final;
        /// <summary>wardrobe.js dressFor(inputs, corner) and roleColors of it; the vertex colours (the role's, then the garment worn: clothwear.js wearCloth).</summary>
        public DressValue Dress;
        public RolePalette Palette;
        public float[] Colors;
        /// <summary>`armor.matte` (leather or horn: no metal), a lamellar or okegawa kit's lacquer (render.js :2713), the laced lamellar's cord (render.js :3066; NaN: the lace).</summary>
        public bool Matte, Lacquer;
        public double Cord = double.NaN;
        /// <summary>The look's <c>armor.kind</c> ("riot", "segmentata", ...; empty: none).</summary>
        public string Kind = "";
        public bool[] SteelMask, SkinMask;
        public SplitParts Parts;
    }

    /// <summary>A man's lofted armour made ready to draw: one Unity mesh (a submesh a part) and a material a part (<c>Hacs/Armour</c>).</summary>
    public sealed class ArmourSkin
    {
        public ArmourPaint Paint;
        public SplitMesh Split;
        public Material[] Materials;
        public int Vertices => Paint.Final.Vertices;
    }

    /// <summary>
    /// The lofted armour of a man drawn in full, from his record alone: <see cref="ArmourPipeline"/> (build, fit, finish), then the page's paint
    /// (render.js paintBody: wardrobe.js dressFor and roleColors, each vertex its role's colour, clothwear.js wearCloth) and split (render.js skinParts:
    /// <see cref="SplitParts"/>), made into a mesh for <c>Hacs/Armour</c> (<see cref="SplitMeshes"/>, <see cref="SplitMaterials"/>; slice W1c).
    /// A man the pipeline does not draw yet throws <see cref="NotSupportedException"/>: the renderer keeps his bare body.
    /// </summary>
    public static class ArmourSkins
    {
        private static readonly int Cull = Shader.PropertyToID("_Cull"), Mode = Shader.PropertyToID("_Mode"), OfficialRoughness = Shader.PropertyToID("_OfficialRoughness");

        /// <summary>
        /// probe-lite.js steel(): `roughness = clamp(options.roughness ?? 0.24, 0.1, 1)` where render.js :2713 hands it the lacquer's {metalness 0.45, roughness 0.3} or nothing,
        /// and metalness 0.9 (the classic look's wardrobe.js steelMaterial: WARDROBE.steel, roughness 0.26, the number <see cref="SplitMaterials.SteelRoughness"/> holds).
        /// </summary>
        public static double OfficialSteelRoughness(bool lacquer) => Math.Min(1, Math.Max(0.1, lacquer ? SplitMaterials.LacquerRoughness : 0.24));

        /// <summary>What a part's material takes of the page's drawing beyond <see cref="SplitMaterials"/>' numbers: its sides, and a steel part's roughness in the official look.</summary>
        public static void DrawState(Material material, SplitRole role, bool lacquer)
        {
            // render.js skinParts: everything but the body's skin part is doubleSided (toon.js); the skin's is three's default FrontSide
            material.SetFloat(Cull, role == SplitRole.Body ? (float)UnityEngine.Rendering.CullMode.Back : (float)UnityEngine.Rendering.CullMode.Off);
            // steel (mode 1): the official look's (probe-lite.js steel) roughness, where the material carries the classic look's WARDROBE.steel
            // (the official look's steel env, the probe-lite look's 1.15 against the toon look's 1.1, is HACS_STEEL_ENV's, in the cginc)
            if (material.GetFloat(Mode) == 1f) material.SetFloat(OfficialRoughness, (float)OfficialSteelRoughness(lacquer));
        }

        /// <summary>
        /// Paint and split the man's armour. <paramref name="skinHex"/> his skin (lookSkinHex), <paramref name="cornerHex"/> his side's colour.
        /// Null where the Sim's tables are not loaded. <paramref name="built"/>: the man's <see cref="ArmourPipeline.Build"/>, when it was made ahead.
        /// </summary>
        public static ArmourPaint Paint(BodyRecord body, DressInputs record, BaseRig rig, int skinHex, int cornerHex, FitFinal built = null)
        {
            if (body?.Base == null) throw new NotSupportedException("the lofted armour is built on the base body: the man has no BASE record");
            if (record == null) throw new NotSupportedException("the man has no dress record");
            ArmourDress dress = ArmourPipeline.DressOf(record);
            if (dress == null || !DressTables.Get(out Tables t, out MemoTables memo)) return null;
            // (<paramref name="built"/>: the same build made ahead on a worker thread, BodyRenderer.Build; the arrays are the pipeline's either way)
            FitFinal final = built ?? ArmourPipeline.Build(body, dress, rig);
            var paint = new ArmourPaint { Final = final };
            // render.js paintBody: dressFor(inputs, corner), roleColors(dress, skin), each vertex its role's colour (else the skin's)
            paint.Dress = HandsFeetDress.DressFor(record, dress.Look);
            var skin = new R128Color(skinHex);
            paint.Palette = PaintRoles.RoleColors(paint.Dress, cornerHex, skin);
            paint.Colors = PaintRoles.Colors(final.Regions, paint.Palette, skin);
            // clothwear.js wearCloth(colors, built, clothWearOf(inputs.outfit), P): over the bind pose's joints
            D3[] bindPoints = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
            ClothWear.Wear(paint.Colors, final.Positions, final.Normals, final.Regions, bindPoints, ClothWear.AmountOf(record.Outfit));
            // render.js skinParts: the steel mask (none of a matte armour's steel), the skin, and the triangles split by it and by the tiles
            DressValue armor = paint.Dress.Get("armor");
            paint.Matte = PaintRoles.Truthy(armor.Get("matte"));
            string kind = dress.Look.Get("armor").Get("kind").AsString("");
            paint.Kind = kind;
            paint.Lacquer = kind == "lamellar" || kind == "okegawa";
            // (`dress.armor?.cord ?? FACTIONS[factionOf(inputs)]?.lamellarCord`, a falsy one the lace)
            DressValue cord = armor.Get("cord");
            if (!cord.IsNull)
                paint.Cord = !PaintRoles.Truthy(cord) ? double.NaN : cord.IsNumber ? cord.Number : new R128Color().SetStyle(cord.Text).GetHex();
            else
            {
                string factionCord = JsObj.At(t.Outfits.Factions, dress.Faction)?.LamellarCord;
                paint.Cord = string.IsNullOrEmpty(factionCord) ? double.NaN : new R128Color().SetStyle(factionCord).GetHex();
            }
            paint.SteelMask = PaintRoles.SteelMask(final.Regions, paint.Matte);
            paint.SkinMask = PaintRoles.SkinMask(final.Regions);
            paint.Parts = SplitParts.Of(final.Indices, final.Uvs, paint.SteelMask, paint.SkinMask);
            // (the Unity look: the riot kits' matt black, the gear the loft does not make; ArmourFinish, KitGear)
            ArmourFinish.Darken(paint);
            KitGear.Add(paint, (float)body.HeightM);
            return paint;
        }

        private static readonly int Metallic = Shader.PropertyToID("_Metallic"), Roughness = Shader.PropertyToID("_Roughness"), SkinInUv1 = Shader.PropertyToID("_SkinInUv1");

        /// <summary>The Unity look's finish on a part's material (<see cref="ArmourFinish"/>: polymer pads, lacquered tiles).</summary>
        public static void Finish(Material material, SplitRole role, string tile, ArmourPaint paint)
        {
            SplitMaterials.Look look = SplitMaterials.LookOf(role, tile, paint.Matte, paint.Lacquer);
            SplitMaterials.Look done = ArmourFinish.Finish(look, role, paint.Kind, paint.Lacquer, out double steelRoughness, tile);
            if (done.Metalness != look.Metalness) material.SetFloat(Metallic, (float)done.Metalness);
            if (done.Roughness != look.Roughness) material.SetFloat(Roughness, (float)done.Roughness);
            if (!double.IsNaN(steelRoughness)) material.SetFloat(OfficialRoughness, (float)steelRoughness);
        }

        /// <summary>The painted armour as a Unity mesh with its sway (Kit/SWAY-HOOK.md) and a material a part; <paramref name="shader"/>: <c>Hacs/Armour</c>.</summary>
        public static ArmourSkin Make(ArmourPaint paint, Shader shader, string name)
        {
            FitFinal f = paint.Final;
            // (the Unity look's occlusion where one layer lies over another: ArmourFinish.Overlap, on what is worn, the skin left open)
            bool[] worn = new bool[f.Vertices];
            for (int v = 0; v < worn.Length; v++) worn[v] = paint.SkinMask == null || !paint.SkinMask[v];
            float[] occlusion = ArmourFinish.Overlap(f.Positions, f.Normals, worn);
            SplitMesh split = SplitMeshes.Build(name, f.Vertices, f.Positions, f.Normals, f.SkinIndex, f.SkinWeight, paint.Colors, f.Uvs, paint.Parts,
                new SwayAttributes { Sway = f.Sway, Air = f.Air, FallOff = f.FallOff, FallWay = f.FallWay }, occlusion, paint.SkinMask);
            var materials = new Material[split.Parts.Length];
            for (int p = 0; p < materials.Length; p++)
            {
                SplitPart part = split.Parts[p];
                materials[p] = SplitMaterials.Make(shader, part.Role, part.Kind, paint.Palette, paint.Matte, paint.Lacquer, paint.Cord);
                materials[p].enableInstancing = true;
                DrawState(materials[p], part.Role, paint.Lacquer);
                Finish(materials[p], part.Role, part.Kind, paint);
                // (round 15, review B#9: the bare skin in the body's part lit as the face and a bare body are, not as the toon cloth beside it)
                if (part.Role == SplitRole.Body) materials[p].SetFloat(SkinInUv1, 1f);
            }
            return new ArmourSkin { Paint = paint, Split = split, Materials = materials };
        }
    }
}
