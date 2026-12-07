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
        /// <paramref name="shape"/> (slice P1d, a kit a look): the paint of another colouring of this man's shape (crowdview.js crowdShapeKey), built on
        /// <paramref name="body"/>: its build is this man's too (render.js shareShape: a shape's vertices, bones and triangles, each colouring only its own
        /// colours), and its masks and split where the armour's `matte` is the same; only the colours are made here, from this man's own dress.
        /// </summary>
        public static ArmourPaint Paint(BodyRecord body, DressInputs record, BaseRig rig, int skinHex, int cornerHex, FitFinal built = null, ArmourPaint shape = null)
        {
            if (body?.Base == null) throw new NotSupportedException("the lofted armour is built on the base body: the man has no BASE record");
            if (record == null) throw new NotSupportedException("the man has no dress record");
            ArmourDress dress = ArmourPipeline.DressOf(record);
            if (dress == null || !DressTables.Get(out Tables t, out MemoTables memo)) return null;
            // (<paramref name="built"/>: the same build made ahead on a worker thread, BodyRenderer.Build; the arrays are the pipeline's either way)
            FitFinal final = shape?.Final ?? built ?? ArmourPipeline.Build(body, dress, rig);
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
            if (shape != null && shape.Matte == paint.Matte)
            {
                paint.SteelMask = shape.SteelMask;
                paint.SkinMask = shape.SkinMask;
                paint.Parts = shape.Parts;
                return paint;
            }
            paint.SteelMask = PaintRoles.SteelMask(final.Regions, paint.Matte);
            paint.SkinMask = PaintRoles.SkinMask(final.Regions);
            paint.Parts = SplitParts.Of(final.Indices, final.Uvs, paint.SteelMask, paint.SkinMask);
            return paint;
        }

        /// <summary>The painted armour as a Unity mesh with its sway (Kit/SWAY-HOOK.md) and a material a part; <paramref name="shader"/>: <c>Hacs/Armour</c>.</summary>
        public static ArmourSkin Make(ArmourPaint paint, Shader shader, string name)
        {
            FitFinal f = paint.Final;
            SplitMesh split = SplitMeshes.Build(name, f.Vertices, f.Positions, f.Normals, f.SkinIndex, f.SkinWeight, paint.Colors, f.Uvs, paint.Parts,
                new SwayAttributes { Sway = f.Sway, Air = f.Air, FallOff = f.FallOff, FallWay = f.FallWay });
            return new ArmourSkin { Paint = paint, Split = split, Materials = Materials(paint, split, shader) };
        }

        /// <summary>
        /// Slice P1d, a kit a look: another colouring of a shape's kit. <paramref name="shape"/>'s mesh (its vertices, bones and triangles) with this
        /// colouring's own materials (its palette, lacquer and cord) and its own vertex colours (<see cref="ArmourPaint.Colors"/>, which the renderer
        /// hands the shader a colouring at a time: the mesh's own colours are the shape's first colouring's). <paramref name="paint"/>: made with
        /// <see cref="Paint"/>'s `shape`, on the same split (<see cref="SharesSplit"/>).
        /// </summary>
        public static ArmourSkin Recoloured(ArmourSkin shape, ArmourPaint paint, Shader shader) =>
            new ArmourSkin { Paint = paint, Split = shape.Split, Materials = Materials(paint, shape.Split, shader) };

        /// <summary>Whether <paramref name="paint"/> is drawn on <paramref name="shape"/>'s mesh as it is: the same build and the same split of its triangles.</summary>
        public static bool SharesSplit(ArmourSkin shape, ArmourPaint paint) => ReferenceEquals(paint.Final, shape.Paint.Final) && ReferenceEquals(paint.Parts, shape.Paint.Parts);

        private static Material[] Materials(ArmourPaint paint, SplitMesh split, Shader shader)
        {
            var materials = new Material[split.Parts.Length];
            for (int p = 0; p < materials.Length; p++)
            {
                SplitPart part = split.Parts[p];
                materials[p] = SplitMaterials.Make(shader, part.Role, part.Kind, paint.Palette, paint.Matte, paint.Lacquer, paint.Cord);
                materials[p].enableInstancing = true;
                DrawState(materials[p], part.Role, paint.Lacquer);
            }
            return materials;
        }
    }
}
