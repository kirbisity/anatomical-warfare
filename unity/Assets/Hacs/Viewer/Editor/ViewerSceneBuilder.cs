using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Builds Scenes: Assets/Hacs/Viewer/Battle.unity (a camera, a sun, the viewer with every replay in Replays/) and the materials it draws with (the
    /// pieces' Hacs/Instanced, the lofted skins' Hacs/Skinned: the scene's own, so a player build has their shaders), and lists the scene in the build
    /// settings. Menu Hacs / Viewer / Build Scene, or Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerSceneBuilder.Build -quit
    /// </summary>
    public static class ViewerSceneBuilder
    {
        public const string ScenePath = "Assets/Hacs/Viewer/Battle.unity";
        public const string MaterialPath = "Assets/Hacs/Viewer/Materials/HacsInstanced.mat";
        public const string SkinMaterialPath = "Assets/Hacs/Viewer/Materials/HacsSkinned.mat";
        public const string PropMaterialPath = "Assets/Hacs/Viewer/Materials/HacsProps.mat";
        public const string WeaponMeshPath = "Assets/Hacs/Viewer/Weapons/weaponmeshes.bytes";
        public const string GroundMaterialPath = "Assets/Hacs/Viewer/Materials/HacsGround.mat";
        public const string OverlayMaterialPath = "Assets/Hacs/Viewer/Materials/HacsOverlay.mat";
        public const string SkyMaterialPath = "Assets/Hacs/Viewer/Materials/HacsSky.mat";
        public const string HorseMaterialPath = "Assets/Hacs/Viewer/Materials/HacsHorse.mat";
        public const string FaceMaterialPath = "Assets/Hacs/Viewer/Materials/HacsFace.mat";
        public const string PaintedFaceMaterialPath = "Assets/Hacs/Viewer/Materials/HacsFacePainted.mat";
        public const string ReplayDirectory = "Assets/Hacs/Viewer/Replays";

        [MenuItem("Hacs/Viewer/Build Scene")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            Material material = MaterialAt(MaterialPath, BattleViewer.InstancedShader);
            Material skinMaterial = MaterialAt(SkinMaterialPath, BattleViewer.SkinnedShader);
            Material propMaterial = MaterialAt(PropMaterialPath, BattleViewer.PropShader);
            TextAsset weaponMeshes = AssetDatabase.LoadAssetAtPath<TextAsset>(WeaponMeshPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = OrbitRig.FieldOfView;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 4000f;
            cameraObject.AddComponent<AudioListener>();

            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            // (no default skybox in the reflections: the place's ambient or its steel's cube is put in when a place is lit, Env.AmbientReflection)
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;

            var viewerObject = new GameObject("Battle Viewer");
            var viewer = viewerObject.AddComponent<BattleViewer>();
            TextAsset[] replays = Directory.GetFiles(ReplayDirectory, "*.bytes")
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => Order(Path.GetFileNameWithoutExtension(path)))
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>).ToArray();
            viewer.Configure(replays, material, skinMaterial, camera, propMaterial, weaponMeshes);
            viewer.ConfigurePlaces(MaterialAt(GroundMaterialPath, "Hacs/Ground"), MaterialAt(OverlayMaterialPath, "Hacs/Overlay"), MaterialAt(SkyMaterialPath, "Hacs/Sky"));
            viewer.ConfigureEnv(new[] { Shader.Find("Hacs/SkyEnv"), Shader.Find("Hacs/EnvPost"), Shader.Find("Hacs/SteelCube") });
            viewer.ConfigureHorses(MaterialAt(HorseMaterialPath, BattleViewer.HorseShader));
            viewer.ConfigureArmour(Shader.Find(BattleViewer.ArmourShader));
            // (slice G5a: the photo heads' materials; the crowd's painted one is the same shader with _PAINTED)
            Material faceMaterial = MaterialAt(FaceMaterialPath, BattleViewer.FaceShader);
            faceMaterial.DisableKeyword("_PAINTED");
            Material paintedFaceMaterial = MaterialAt(PaintedFaceMaterialPath, BattleViewer.FaceShader);
            paintedFaceMaterial.EnableKeyword("_PAINTED");
            EditorUtility.SetDirty(faceMaterial);
            EditorUtility.SetDirty(paintedFaceMaterial);
            viewer.ConfigureFaces(faceMaterial, paintedFaceMaterial);
            EditorUtility.SetDirty(viewer);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(s => s.path != ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[viewer] built " + ScenePath + " with " + replays.Length + " replays");
        }

        /// <summary>The material asset at <paramref name="path"/> (made if missing) on the shader <paramref name="shaderName"/>, instanced.</summary>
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

        /// <summary>The picker's order: the small fights first, the battle last.</summary>
        private static int Order(string key)
        {
            int at = System.Array.IndexOf(new[] { "duel", "staff", "2v2", "mounted", "sarhu60" }, key);
            return at < 0 ? 99 : at;
        }
    }
}
