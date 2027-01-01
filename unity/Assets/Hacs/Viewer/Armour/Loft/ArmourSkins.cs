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
        /// <summary>What his bare skin shows of muscle and bone, and which sex's maps it is drawn with.</summary>
        public SkinBuild Skin;
        public bool Female;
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
            if (dress == null || !DressTables.Get(out Tables _, out MemoTables _)) return null;
            // (<paramref name="built"/>: the same build made ahead on a worker thread, BodyRenderer.Build; the arrays are the pipeline's either way)
            FitFinal final = built ?? ArmourPipeline.Build(body, dress, rig);
            return Paint(body, rig, Plan(record, dress, skinHex, cornerHex), final);
        }

        /// <summary>
        /// (mac/crowdlooks) What the paint reads of the man's dress and the Sim's tables, read on the main thread (the memo tables are for one thread): his
        /// dress (dressFor), its role colours, his cloth's wear, the armour's kind, matte, lacquer and cord. Null without the tables.
        /// </summary>
        public sealed class PaintPlan
        {
            public DressInputs Record;
            public DressValue Dress;
            public RolePalette Palette;
            public int SkinHex;
            public double Wear;
            public bool Matte, Lacquer;
            public double Cord = double.NaN;
            public string Kind = "";
            public double MuscleKg, StatureM, Exercise;
        }

        /// <summary>The plan of <see cref="Paint(BodyRecord, BaseRig, PaintPlan, FitFinal)"/> (main thread), from the man's <see cref="ArmourPipeline.DressOf(DressInputs)"/>.</summary>
        /// <summary>
        /// (crowd dress) <paramref name="first"/>'s build painted to another plan of the same dress: only the colours made again (the roles, the wear, the
        /// polymer darkening); the masks and parts are the regions', the same, and shared. The same as <see cref="Paint(BodyRecord, BaseRig, PaintPlan, FitFinal)"/>
        /// over first's build would give. Null where that is not so: a kit that grows gear onto the build, or a matte that differs.
        /// </summary>
        /// <param name="marks">The wear's marks of the build, kept for its next paint: made here when it holds none of this plan's amount.</param>
        public static ArmourPaint Repaint(ArmourPaint first, BodyRecord body, BaseRig rig, PaintPlan plan, ref ClothWear.WearMarks marks)
        {
            if (first == null || KitGear.Carries(plan.Kind) || KitGear.Carries(first.Kind) || plan.Matte != first.Matte) return null;
            FitFinal final = first.Final;
            var paint = new ArmourPaint
            {
                Final = final, Dress = plan.Dress, Palette = plan.Palette, Matte = plan.Matte, Kind = plan.Kind, Lacquer = plan.Lacquer, Cord = plan.Cord,
                SteelMask = first.SteelMask, SkinMask = first.SkinMask, Parts = first.Parts, Skin = first.Skin, Female = first.Female,
            };
            paint.Colors = PaintRoles.Colors(final.Regions, paint.Palette, new R128Color(plan.SkinHex));
            if (!(plan.Wear > 0)) { ArmourFinish.Darken(paint); return paint; }
            if (marks == null || marks.Amount != plan.Wear)
            {
                D3[] bindPoints = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
                marks = ClothWear.MarksOf(final.Positions, final.Normals, final.Regions, bindPoints, plan.Wear);
            }
            ClothWear.Apply(paint.Colors, marks);
            ArmourFinish.Darken(paint);
            return paint;
        }

        public static PaintPlan Plan(DressInputs record, ArmourDress dress, int skinHex, int cornerHex)
        {
            if (dress == null || !DressTables.Get(out Tables t, out MemoTables memo)) return null;
            var plan = new PaintPlan { Record = record, SkinHex = skinHex, MuscleKg = dress.MuscleKg, StatureM = dress.StatureM, Exercise = dress.Exercise };
            // render.js paintBody: dressFor(inputs, corner), roleColors(dress, skin)
            plan.Dress = HandsFeetDress.DressFor(record, dress.Look);
            plan.Palette = PaintRoles.RoleColors(plan.Dress, cornerHex, new R128Color(skinHex));
            if (dress.Kit != null) KitShelf.Dye(plan.Palette, dress, record, cornerHex, skinHex);
            plan.Wear = ClothWear.AmountOf(record.Outfit);
            // render.js skinParts: the steel mask (none of a matte armour's steel)
            DressValue armor = plan.Dress.Get("armor");
            plan.Matte = PaintRoles.Truthy(armor.Get("matte"));
            string kind = dress.Look.Get("armor").Get("kind").AsString("");
            plan.Kind = kind;
            plan.Lacquer = kind == "lamellar" || kind == "okegawa";
            // (`dress.armor?.cord ?? FACTIONS[factionOf(inputs)]?.lamellarCord`, a falsy one the lace)
            DressValue cord = armor.Get("cord");
            if (!cord.IsNull)
                plan.Cord = !PaintRoles.Truthy(cord) ? double.NaN : cord.IsNumber ? cord.Number : new R128Color().SetStyle(cord.Text).GetHex();
            else
            {
                string factionCord = JsObj.At(t.Outfits.Factions, dress.Faction)?.LamellarCord;
                plan.Cord = string.IsNullOrEmpty(factionCord) ? double.NaN : new R128Color().SetStyle(factionCord).GetHex();
            }
            // (what the paint's steps below read lazily, made on this thread first)
            _ = ClothWear.PageSpec;
            _ = LoftData.Shared;
            return plan;
        }

        /// <summary>
        /// The paint over the build <paramref name="final"/> (each vertex its role's colour, the cloth's wear, the masks and the split, the Unity look's
        /// darkening and gear) from a <see cref="Plan"/>: plain arrays, no table read, so a worker thread may run it.
        /// </summary>
        public static ArmourPaint Paint(BodyRecord body, BaseRig rig, PaintPlan plan, FitFinal final)
        {
            var paint = new ArmourPaint { Final = final, Dress = plan.Dress, Palette = plan.Palette };
            paint.Skin = SkinBuild.Of(ArmourSculpt.SculptTraits(body, plan.MuscleKg, plan.StatureM, plan.Exercise), body.Base.Starve);
            paint.Female = body.Has(BodyRecord.Female);
            _ = SkinRelief.Of(paint.Female);
            var skin = new R128Color(plan.SkinHex);
            paint.Colors = PaintRoles.Colors(final.Regions, paint.Palette, skin);
            // clothwear.js wearCloth(colors, built, clothWearOf(inputs.outfit), P): over the bind pose's joints
            D3[] bindPoints = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
            ClothWear.Wear(paint.Colors, final.Positions, final.Normals, final.Regions, bindPoints, plan.Wear);
            // render.js skinParts: the steel mask (none of a matte armour's steel), the skin, and the triangles split by it and by the tiles
            paint.Matte = plan.Matte;
            paint.Kind = plan.Kind;
            paint.Lacquer = plan.Lacquer;
            paint.Cord = plan.Cord;
            paint.SteelMask = PaintRoles.SteelMask(final.Regions, paint.Matte);
            paint.SkinMask = PaintRoles.SkinMask(final.Regions);
            paint.Parts = SplitParts.Of(final.Indices, final.Uvs, paint.SteelMask, paint.SkinMask);
            // (the Unity look: the riot kits' matt black, the gear the loft does not make; ArmourFinish, KitGear)
            ArmourFinish.Darken(paint);
            KitGear.Add(paint, (float)body.HeightM);
            return paint;
        }

        /// <summary>(mac/crowdlooks) The occlusion <see cref="Make(ArmourPaint, Shader, string)"/> gives the paint (<see cref="ArmourFinish.Overlap"/>): plain arrays, a worker may make it.</summary>
        public static float[] OcclusionOf(ArmourPaint paint)
        {
            FitFinal f = paint.Final;
            // (the Unity look's occlusion where one layer lies over another: ArmourFinish.Overlap, on what is worn, the skin left open)
            bool[] worn = new bool[f.Vertices];
            for (int v = 0; v < worn.Length; v++) worn[v] = paint.SkinMask == null || !paint.SkinMask[v];
            return ArmourFinish.Overlap(f.Positions, f.Normals, worn);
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
        public static ArmourSkin Make(ArmourPaint paint, Shader shader, string name) => Make(paint, shader, name, OcclusionOf(paint));

        /// <summary>As <see cref="Make(ArmourPaint, Shader, string)"/> with its occlusion made already (<see cref="OcclusionOf"/>).</summary>
        public static ArmourSkin Make(ArmourPaint paint, Shader shader, string name, float[] occlusion) =>
            Make(paint, shader, SplitMeshes.Upload(Prepare(paint, name, occlusion, null)));

        /// <summary>(mac/crowdlooks) The paint's split mesh as arrays (<see cref="SplitMeshes.Prepare"/>): a worker may make it, with its own sRGB curve <paramref name="linear"/>.</summary>
        public static SplitMeshes.SplitData Prepare(ArmourPaint paint, string name, float[] occlusion, Func<float, float> linear)
        {
            FitFinal f = paint.Final;
            float[] uvs = f.Uvs, lies = null;
            if (uvs != null && paint.SkinMask != null && paint.Skin != null)
            {
                uvs = (float[])uvs.Clone();
                lies = SkinCoords.Even(f.Vertices, f.Positions, f.Normals, f.Indices, paint.SkinMask, uvs);
            }
            SplitMeshes.SplitData data = SplitMeshes.Prepare(name, f.Vertices, f.Positions, f.Normals, f.SkinIndex, f.SkinWeight, paint.Colors, uvs, paint.Parts,
                new SwayAttributes { Sway = f.Sway, Air = f.Air, FallOff = f.FallOff, FallWay = f.FallWay }, occlusion, paint.SkinMask, linear, f.Cloth?.Shade);
            // (bare skin's tangent is how its map lies on it, not a unit way: HacsSkinRelief)
            for (int v = 0; lies != null && v < f.Vertices; v++)
                if (paint.SkinMask[v]) data.Tangents[v] = new Vector4(lies[v * 4], lies[v * 4 + 1], SimDrawn.Z(lies[v * 4 + 2]), lies[v * 4 + 3] * SimDrawn.Hand);
            return data;
        }

        /// <summary>The armour's materials over its made <paramref name="split"/> mesh (the main thread).</summary>
        public static ArmourSkin Make(ArmourPaint paint, Shader shader, SplitMesh split)
        {
            var materials = new Material[split.Parts.Length];
            for (int p = 0; p < materials.Length; p++)
            {
                SplitPart part = split.Parts[p];
                materials[p] = SplitMaterials.Make(shader, part.Role, part.Kind, paint.Palette, paint.Matte, paint.Lacquer, paint.Cord);
                materials[p].enableInstancing = true;
                DrawState(materials[p], part.Role, paint.Lacquer);
                Finish(materials[p], part.Role, part.Kind, paint);
                // (round 15, review B#9: the bare skin in the body's part lit as the face and a bare body are, not as the toon cloth beside it)
                if (part.Role != SplitRole.Body) continue;
                materials[p].SetFloat(SkinInUv1, 1f);
                SkinMaps.Set(materials[p], paint.Skin, paint.Female);
            }
            return new ArmourSkin { Paint = paint, Split = split, Materials = materials };
        }
    }
}
