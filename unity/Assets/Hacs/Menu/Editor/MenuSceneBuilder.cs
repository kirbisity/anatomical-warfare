using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Hacs.Menu.Editor
{
    /// <summary>
    /// Builds Scenes/Menu.unity and the PanelSettings it uses, and lists the scene in the build settings. The scene is made by
    /// this script, not by hand, so what the router references (the data, the posters, the sheets) can be rebuilt from the files:
    /// run it from the menu (Hacs / Menu / Build Scene) or with -executeMethod Hacs.Menu.Editor.MenuSceneBuilder.Build.
    /// </summary>
    public static class MenuSceneBuilder
    {
        public const string ScenePath = "Assets/Hacs/Menu/Scenes/Menu.unity";
        private const string PanelSettingsPath = "Assets/Hacs/Menu/UI/MenuPanelSettings.asset";
        private const string Menu = "Assets/Hacs/Menu/";

        [MenuItem("Hacs/Menu/Build Scene")]
        public static void Build()
        {
            PanelSettings panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                // one UI unit is one CSS pixel of the source's page
                panel.scaleMode = PanelScaleMode.ConstantPixelSize;
                panel.scale = 1f;
                AssetDatabase.CreateAsset(panel, PanelSettingsPath);
            }
            // the runtime's default theme under our own sheets (the screens style what they use; the theme is the floor)
            panel.themeStyleSheet = AssetDatabase.FindAssets("t:ThemeStyleSheet")
                .Select(AssetDatabase.GUIDToAssetPath).Where(path => path.Contains("UnityDefaultRuntimeTheme"))
                .Select(AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>).FirstOrDefault();
            EditorUtility.SetDirty(panel);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var menu = new GameObject("Menu");
            var document = menu.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var router = menu.AddComponent<UI.MenuRouter>();

            var so = new SerializedObject(router);
            so.FindProperty("document").objectReferenceValue = document;
            so.FindProperty("theme").objectReferenceValue = Load<StyleSheet>("UI/Theme.uss");
            so.FindProperty("homeLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Home/HomeScreen.uxml");
            so.FindProperty("levelsLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Levels/LevelsScreen.uxml");
            so.FindProperty("duelLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Levels/DuelScreen.uxml");
            so.FindProperty("sandboxLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Sandbox/SandboxScreen.uxml");
            so.FindProperty("warLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Levels/WarScreen.uxml");
            so.FindProperty("settingsLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Levels/SettingsScreen.uxml");
            so.FindProperty("emblemSheet").objectReferenceValue = Load<Texture2D>("Emblems/emblems.png");
            // (lane U-S1: the roster pages: their layout, the notes, and the portrait sheets of the game assets with their index)
            so.FindProperty("rostersLayout").objectReferenceValue = Load<VisualTreeAsset>("UI/Rosters/RostersScreen.uxml");
            so.FindProperty("rosterNotes").objectReferenceValue = Load<TextAsset>("Data/roster-notes.json");
            so.FindProperty("portraitIndex").objectReferenceValue = LoadAsset<TextAsset>("Assets/Hacs/GameAssets/portraits/index.json");
            so.FindProperty("portraitSmall").objectReferenceValue = LoadAsset<Texture2D>("Assets/Hacs/GameAssets/portraits/small.png");
            so.FindProperty("portraitCard").objectReferenceValue = LoadAsset<Texture2D>("Assets/Hacs/GameAssets/portraits/card.png");
            so.FindProperty("portraitSetsIndex").objectReferenceValue = LoadAsset<TextAsset>("Assets/Hacs/GameAssets/portraits/sets.json");
            so.FindProperty("portraitSets").objectReferenceValue = LoadAsset<Texture2D>("Assets/Hacs/GameAssets/portraits/sets.png");
            so.FindProperty("weaponPicturesIndex").objectReferenceValue = LoadAsset<TextAsset>("Assets/Hacs/GameAssets/portraits/weapons.json");
            so.FindProperty("weaponPictures").objectReferenceValue = LoadAsset<Texture2D>("Assets/Hacs/GameAssets/portraits/weapons.png");
            foreach (string field in new[] { "uiStrings:ui-strings", "names:names", "catalog:catalog", "icons:icons", "posters:posters", "emblems:emblems" })
                so.FindProperty(field.Split(':')[0]).objectReferenceValue = Load<TextAsset>("Data/" + field.Split(':')[1] + ".json");
            // every poster image; the backdrop picks the ones its groups name
            Object[] images = AssetDatabase.FindAssets("t:Texture2D", new[] { Menu + "Posters" })
                .Select(guid => (Object)AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            SerializedProperty list = so.FindProperty("posterImages");
            list.arraySize = images.Length;
            for (int i = 0; i < images.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = images[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            // the menu scene is added to the build's list, or replaced in it; the other scenes stay
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).Append(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        private static T LoadAsset<T>(string assetPath) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(assetPath) ?? throw new System.IO.FileNotFoundException(assetPath);

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(Menu + path) ?? throw new System.IO.FileNotFoundException(Menu + path);
    }
}
