using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Viewer.Showcase.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// Makes the look preset system's assets (slice L0): the Dust, Mist and Field families from today's flagship values, numbers only (ShowcaseLooks.Untuned and PostOf of
    /// the roots' looks, their skies' and cookies' numbers, the kept look files; nothing of ShowcaseBuilder's is read or written), the place table (Places/Resources/PlaceLookTable.asset, PlaceTableData.Default),
    /// and the iPhone tier's URP asset (Pipeline/ShowcasePhoneURP.asset: 4096 shadows, two cascades, STP in place of MSAA, a Forward renderer with SSAO at half size).
    /// Batch: Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Places.Editor.PlaceLookBuilder.Build -quit (UNITY-RUN.md).
    /// Idempotent: an asset that is there is updated in place (its GUID kept).
    /// </summary>
    public static class PlaceLookBuilder
    {
        public const string Root = ShowcaseBuilder.Root + "/Places";
        public const string FamiliesPath = Root + "/Families";
        public const string TablePath = Root + "/Resources/" + PlaceLookApplier.TableResource + ".asset";
        public const string PhonePipelinePath = ShowcaseBuilder.Root + "/Pipeline/ShowcasePhoneURP.asset";
        public const string PhoneRendererPath = ShowcaseBuilder.Root + "/Pipeline/ShowcasePhoneRenderer.asset";

        public const string ShojiPath = Root + "/Resources/" + PlaceKit.ShojiResource + ".mat";

        /// <summary>
        /// The lit paper screens' material (round 9): URP Lit, amber, _EMISSION on with the emission the colour times <see cref="PlaceKit.ShojiGlow"/>, instanced, under
        /// Places/Resources so a player build holds it and keeps its variant. Batch: -executeMethod Hacs.Viewer.Showcase.Places.Editor.PlaceLookBuilder.BuildShoji -quit.
        /// </summary>
        public static void BuildShoji()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(ShojiPath);
            bool made = m == null;
            if (made) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", PlaceKit.ShojiColour);
            m.SetFloat("_Smoothness", 0f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", PlaceKit.ShojiColour * PlaceKit.ShojiGlow);
            // (URP sets _EMISSION from these flags when it validates a material on import: None reads as no emission and the keyword is dropped)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.enableInstancing = true;
            if (made) AssetDatabase.CreateAsset(m, ShojiPath); else EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[places] shoji material " + (made ? "made" : "updated") + " at " + ShojiPath);
        }

        public const string TerrainPath = Root + "/Resources/" + PlaceStage.TerrainResource + ".mat";

        /// <summary>
        /// The places' ground material (round 11): URP Terrain/Lit with the instanced per-pixel normal and the normal maps on, saved under Places/Resources so a
        /// player build keeps those shader_feature variants (the iPhone's ground lost its ambient without the per-pixel normal). Batch:
        /// -executeMethod Hacs.Viewer.Showcase.Places.Editor.PlaceLookBuilder.BuildTerrain -quit.
        /// </summary>
        public static void BuildTerrain()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(TerrainPath);
            bool made = m == null;
            if (made) m = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            PlaceStage.Keywords(m);
            m.enableInstancing = true;
            if (made) AssetDatabase.CreateAsset(m, TerrainPath); else EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[places] terrain material " + (made ? "made" : "updated") + " at " + TerrainPath);
        }

        [MenuItem("Hacs/Viewer/Build Place Looks")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(FamiliesPath);
            Directory.CreateDirectory(Path.GetDirectoryName(TablePath));
            var families = new List<PlaceFamily>();
            foreach (string id in PlaceFamilies.Built) families.Add(MakeFamily(id));
            UniversalRenderPipelineAsset phone = MakePhonePipeline();
            MakeTable(families, phone);
            AssetDatabase.SaveAssets();
            PlaceLookApplier.Reload();
            Debug.Log("[places] built " + families.Count + " families, the table of " + PlaceTableData.Default().Rows.Count + " places and the iPhone tier's pipeline");
        }

        private static T At<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>The Volume profile ShowcaseBuilder made for a look (Looks/Look{index}-{name}.asset).</summary>
        public static VolumeProfile ProfileOf(int look)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:VolumeProfile Look" + look + "-", new[] { ShowcaseBuilder.Root + "/Looks" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path).StartsWith("Look" + look + "-", StringComparison.Ordinal)) return AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            }
            return null;
        }

        private static PlaceFamily MakeFamily(string id)
        {
            PlaceFamily code = PlaceFamily.FromRoot(id);
            try
            {
                PlaceFamily family = At<PlaceFamily>(FamiliesPath + "/" + id + ".asset");
                family.Id = code.Id;
                family.Root = code.Root;
                family.RootLook = code.RootLook;
                family.Look = code.Look;
                family.KeptLook = code.KeptLook;
                family.HazeFollow = 1f;
                family.PhoneCaps = PlaceCaps.For(PlaceTier.Phone);
                // (numbers only: the post's (ShowcaseLooks.PostOf), the sky's and the cookie's; no profile or material of ShowcaseBuilder's is needed or touched)
                family.Post = code.Post;
                family.Sky = code.Sky;
                family.Gobo = code.Gobo;
                EditorUtility.SetDirty(family);
                return family;
            }
            finally { UnityEngine.Object.DestroyImmediate(code); }
        }

        private static void MakeTable(List<PlaceFamily> families, RenderPipelineAsset phone)
        {
            PlaceLookTable table = At<PlaceLookTable>(TablePath);
            table.Families = families.ToArray();
            var rows = new List<PlaceLookTable.Row>();
            // (a place's own override asset (the ring's sun lift) is the family slices' work: kept as the table had it)
            var kept = new Dictionary<string, PlaceLookOverride>();
            foreach (PlaceLookTable.Row old in table.Rows ?? Array.Empty<PlaceLookTable.Row>()) if (old != null && old.Override != null) kept[old.Key] = old.Override;
            foreach (string key in PlaceLevels.Keys)
            {
                PlaceTableRow plan = PlaceTableData.Default().Row(key);
                rows.Add(new PlaceLookTable.Row { Key = key, Planned = plan.Planned, Family = families.Find(f => f.Id == plan.Family), Override = kept.TryGetValue(key, out PlaceLookOverride o) ? o : null });
            }
            table.Rows = rows.ToArray();
            table.PhonePipeline = phone;
            EditorUtility.SetDirty(table);
        }

        /// <summary>The iPhone tier (PLAN-PLACES section 5): the PC's settings but the 4096 shadow map over two cascades, STP at 0.8 of the screen in place of MSAA; its SSAO is the renderer asset's own (half size, from the depth, after the opaques).</summary>
        private static UniversalRenderPipelineAsset MakePhonePipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PhoneRendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, PhoneRendererPath);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PhonePipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PhonePipelinePath);
            }
            // (Forward, as the PC's. Under Forward+ URP hands an object no light data, and a shader without the _CLUSTER_LIGHT_LOOP variant (the men's, their helmets', the
            // grass's, the trees'; in a PC build every one, the ground's too) reads the sun as culled: no sunlight and no shadow on anything they drew)
            renderer.renderingMode = RenderingMode.Forward;
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset")
                ?? throw new InvalidOperationException("URP's PostProcessData asset is not where it was");
            ResourceReloader.TryReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            ResourceReloader.TryReloadAllNullIn(pipeline, UniversalRenderPipelineAsset.packagePath);

            var po = new SerializedObject(pipeline);
            Set(po, "m_SupportsHDR", true);
            Set(po, "m_MSAA", 1);                                    // no MSAA: STP resolves the edges
            Set(po, "m_RenderScale", 0.8f);
            Set(po, "m_UpscalingFilter", (int)UpscalingFilterSelection.STP);
            Set(po, "m_ColorGradingMode", 1);                        // high dynamic range grading (for ACES), as the PC's
            Set(po, "m_MainLightShadowsSupported", true);
            Set(po, "m_MainLightShadowmapResolution", 4096);        // (two 2048 cascades: at 1024 a texel of the far one was wider than a leg)
            Set(po, "m_ShadowDistance", 110f);
            Set(po, "m_ShadowCascadeCount", 2);
            Set(po, "m_Cascade2Split", 0.25f);
            Set(po, "m_SoftShadowsSupported", true);
            Set(po, "m_SoftShadowQuality", 2);                       // medium
            Set(po, "m_ShadowDepthBias", 1.6f);
            Set(po, "m_ShadowNormalBias", 0.6f);                    // (in texels: at the PC's 2 the far cascade shrank a man's limbs away)
            Set(po, "m_ReflectionProbeBlending", true);
            Set(po, "m_RequireDepthTexture", true);
            Set(po, "m_AdditionalLightsRenderingMode", 1);           // per pixel (the night look's torches)
            Set(po, "m_AdditionalLightsPerObjectLimit", 8);         // (the PC's: the ground is one object under every torch)
            // (lane 6: no additional-light shadows on the phone: the showcase's own shaders light by the sun and the sky alone, so the torches' shadow
            // maps would be drawn for URP's Lit props only)
            Set(po, "m_AdditionalLightShadowsSupported", false);
            Set(po, "m_AdditionalLightsShadowmapResolution", 1024);
            // (lane 6, iPhone: the mobile trims that change no look. No lens flare is drawn anywhere; the gobo's cookie is 1024 on the phone, a quarter of the
            // PC's atlas memory)
            Set(po, "m_SupportDataDrivenLensFlare", false);
            Set(po, "m_SupportScreenSpaceLensFlare", false);
            Set(po, "m_AdditionalLightsCookieResolution", 1024);
            po.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            return pipeline;
        }

        private static void Set(SerializedObject o, string name, object value)
        {
            SerializedProperty p = o.FindProperty(name) ?? throw new InvalidOperationException("no property " + name + " on " + o.targetObject.GetType().Name);
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                default: throw new ArgumentException(name);
            }
        }
    }
}
