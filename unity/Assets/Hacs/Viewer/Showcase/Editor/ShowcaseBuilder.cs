using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// Builds the showcase look's assets and scene (slice S1): the URP asset and its renderer (screen space ambient occlusion on), the three looks' Volume
    /// profiles and skyboxes, the URP materials, the "Showcase" quality level whose render pipeline is that asset, and Assets/Hacs/Viewer/Showcase/Showcase.unity
    /// (the Battle scene's viewer given the URP materials, a sun, a reflection probe, a Volume, the director). The built-in pipeline stays the project's default:
    /// nothing here sets GraphicsSettings' default render pipeline, and no other quality level gets one.
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.ShowcaseBuilder.Build -quit
    /// </summary>
    public static class ShowcaseBuilder
    {
        public const string Root = "Assets/Hacs/Viewer/Showcase";
        public const string ScenePath = Root + "/Showcase.unity";
        public const string PipelinePath = Root + "/Pipeline/ShowcaseURP.asset";
        public const string RendererPath = Root + "/Pipeline/ShowcaseRenderer.asset";
        public const string QualityName = "Showcase";

        [MenuItem("Hacs/Viewer/Build Showcase")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            UniversalRenderPipelineAsset pipeline = MakePipeline();
            MakeQualityLevel(pipeline);

            var profiles = new VolumeProfile[ShowcaseLooks.Count];
            var skies = new Material[ShowcaseLooks.Count];
            for (int i = 0; i < profiles.Length; i++)
            {
                profiles[i] = MakeProfile(i);
                skies[i] = MakeSkybox(i);
            }

            Material M(string name, string shader) => MaterialAt(Root + "/Materials/" + name + ".mat", shader);
            Material instanced = M("ShowcaseInstanced", "Hacs/Showcase/Instanced"), skin = M("ShowcaseSkinned", "Hacs/Showcase/Skinned"), props = M("ShowcaseProps", "Hacs/Showcase/Props");
            Material ground = M("ShowcaseGround", "Hacs/Showcase/Ground"), overlay = M("ShowcaseOverlay", "Hacs/Showcase/Overlay"), sky = M("ShowcaseSkyHidden", "Hacs/Showcase/SkyHidden");
            Material horse = M("ShowcaseHorse", "Hacs/Showcase/Horse");
            Material face = M("ShowcaseFace", "Hacs/Showcase/Face"), paintedFace = M("ShowcaseFacePainted", "Hacs/Showcase/Face");
            face.DisableKeyword("_PAINTED");
            paintedFace.EnableKeyword("_PAINTED");
            EditorUtility.SetDirty(face);
            EditorUtility.SetDirty(paintedFace);
            Shader S(string name) => Shader.Find(name) ?? throw new FileNotFoundException("shader " + name + " is not imported");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = OrbitRig.FieldOfView;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 4000f;
            cameraObject.AddComponent<AudioListener>();
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.None;
            cameraData.requiresDepthTexture = true;

            var sunObject = new GameObject("Sun");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sunObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;

            var probeObject = new GameObject("Reflection probe");
            probeObject.transform.position = new Vector3(0, 3, 0);
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.resolution = 256;
            probe.hdr = true;
            probe.size = new Vector3(400, 120, 400);
            probe.boxProjection = false;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.farClipPlane = 600f;

            var volumeObject = new GameObject("Look volume");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0;
            volume.sharedProfile = profiles[0];

            var viewerObject = new GameObject("Battle Viewer");
            var viewer = viewerObject.AddComponent<BattleViewer>();
            // (lane 5, round 2: and the showcase's own records beside the pilots: Fx/Replays/sarhu60-shots, the C#'s v14 record with its shots)
            TextAsset[] replays = Directory.GetFiles("Assets/Hacs/Viewer/Replays", "*.bytes")
                .Concat(Directory.Exists("Assets/Hacs/Viewer/Showcase/Fx/Replays") ? Directory.GetFiles("Assets/Hacs/Viewer/Showcase/Fx/Replays", "*.bytes") : new string[0])
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => Order(Path.GetFileNameWithoutExtension(path)))
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>).ToArray();
            viewer.Configure(replays, instanced, skin, camera, props, AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Weapons/weaponmeshes.bytes"));
            viewer.ConfigurePlaces(ground, overlay, sky);
            viewer.ConfigureHorses(horse);
            viewer.ConfigureArmour(S("Hacs/Showcase/Armour"));
            viewer.ConfigureFaces(face, paintedFace);
            EditorUtility.SetDirty(viewer);

            var directorObject = new GameObject("Showcase");
            var director = directorObject.AddComponent<ShowcaseDirector>();
            director.Configure(viewer, sun, probe, volume, profiles, skies);
            director.ConfigurePipeline(pipeline);
            director.ConfigureRenderer(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath));
            director.ConfigureShaders(S("Hacs/Showcase/Helm"), S("Hacs/Showcase/Armour"), null, S("Hacs/Showcase/SkyHidden"));
            director.ConfigureOpenAir(S("Hacs/Showcase/Land"), S("Hacs/Showcase/Grass"), S("Hacs/Showcase/Crowns"), S("Hacs/Showcase/Trunks"), S("Hacs/Showcase/Rocks"));
            director.ConfigureAir(S("Hacs/Showcase/Volumetric"), S("Hacs/Showcase/Leaf"));
            EditorUtility.SetDirty(director);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(s => s.path != ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[showcase] built " + ScenePath + " with " + replays.Length + " replays, " + profiles.Length + " looks");
        }

        // ---- the pipeline

        private static UniversalRenderPipelineAsset MakePipeline()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PipelinePath));
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            // (without its PostProcessData the renderer draws no post effects at all: UniversalRenderer.postProcessEnabled is `postProcessData != null`)
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset")
                ?? throw new InvalidOperationException("URP's PostProcessData asset is not where it was");
            ResourceReloader.TryReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            ResourceReloader.TryReloadAllNullIn(pipeline, UniversalRenderPipelineAsset.packagePath);

            var po = new SerializedObject(pipeline);
            Set(po, "m_SupportsHDR", true);
            Set(po, "m_MSAA", 4);                                    // 4x MSAA
            Set(po, "m_ColorGradingMode", 1);                        // high dynamic range grading (for ACES)
            Set(po, "m_MainLightShadowsSupported", true);
            Set(po, "m_MainLightShadowmapResolution", 4096);
            Set(po, "m_ShadowDistance", 110f);
            Set(po, "m_ShadowCascadeCount", 4);                      // 4 cascades: 3.3 m, 11 m, 33 m, 110 m: the duel ring close, the 60 m sarhu field far
            po.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.03f, 0.1f, 0.3f);
            Set(po, "m_SoftShadowsSupported", true);
            Set(po, "m_SoftShadowQuality", 3);                       // high
            Set(po, "m_ShadowDepthBias", 1.6f);
            Set(po, "m_ShadowNormalBias", 2.0f);
            Set(po, "m_ReflectionProbeBlending", true);
            Set(po, "m_RequireDepthTexture", true);
            Set(po, "m_AdditionalLightsRenderingMode", 1);           // per pixel (the night look's torches)
            Set(po, "m_AdditionalLightsPerObjectLimit", 8);
            Set(po, "m_AdditionalLightShadowsSupported", true);
            Set(po, "m_AdditionalLightsShadowmapResolution", 4096);
            po.ApplyModifiedPropertiesWithoutUndo();

            // screen space ambient occlusion
            if (!renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Any())
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "Screen Space Ambient Occlusion";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                var ro = new SerializedObject(renderer);
                SerializedProperty features = ro.FindProperty("m_RendererFeatures"), map = ro.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long id);
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                ro.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var ssao in renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>())
            {
                var so = new SerializedObject(ssao);
                Set(so, "m_Settings.Source", 1);                     // depth normals (the showcase shaders have the pass)
                Set(so, "m_Settings.Intensity", 1.1f);
                Set(so, "m_Settings.Radius", 0.22f);
                Set(so, "m_Settings.DirectLightingStrength", 0.35f);
                Set(so, "m_Settings.Falloff", 100f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ssao);
            }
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
                case int i: p.intValue = i; break;   // (an enum goes by its value: MsaaQuality._4x is 4, ShadowResolution._4096 is 4096)
                case float f: p.floatValue = f; break;
                default: throw new ArgumentException(name);
            }
        }

        /// <summary>The quality level "Showcase", whose render pipeline is the URP asset (the other levels keep none).</summary>
        private static void MakeQualityLevel(UniversalRenderPipelineAsset pipeline)
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            int at = -1;
            for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == QualityName) at = i;
            if (at < 0)
            {
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);
                at = levels.arraySize;
                at = levels.arraySize - 1;
                var fresh = levels.GetArrayElementAtIndex(at);
                fresh.FindPropertyRelative("name").stringValue = QualityName;
            }
            levels.GetArrayElementAtIndex(at).FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
            for (int i = 0; i < levels.arraySize; i++)
                if (i != at && levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline").objectReferenceValue != null)
                    levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- looks

        private static VolumeProfile MakeProfile(int look)
        {
            string path = Root + "/Looks/Look" + look + "-" + ShowcaseLooks.Spec(look).Name.Replace(' ', '-') + ".asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            ShowcaseLooks.Fill(profile, look);
            foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        }

        private static Material MakeSkybox(int look)
        {
            ShowcaseLook l = ShowcaseLooks.Spec(look);
            if (l.MistSky)
            {
                // (F3: the mist's own sky; its colours are globals the director sets from the look)
                Material mist = MaterialAt(Root + "/Looks/Sky" + look + ".mat", "Hacs/Showcase/MistSky");
                EditorUtility.SetDirty(mist);
                return mist;
            }
            Material m = MaterialAt(Root + "/Looks/Sky" + look + ".mat", "Skybox/Procedural");
            m.SetFloat("_SunSize", l.SunSize);
            m.SetFloat("_SunSizeConvergence", 5f);
            m.SetFloat("_AtmosphereThickness", l.Atmosphere);
            m.SetColor("_SkyTint", l.SkyTint);
            m.SetColor("_GroundColor", l.SkyGround);
            m.SetFloat("_Exposure", l.Exposure);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MaterialAt(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName) ?? throw new FileNotFoundException("shader " + shaderName + " is not imported");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static int Order(string key)
        {
            int at = Array.IndexOf(new[] { "duel", "staff", "2v2", "mounted", "sarhu60" }, key);
            return at < 0 ? 99 : at;
        }
    }
}
