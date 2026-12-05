using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.Editor
{
    /// <summary>
    /// Renders the Menu scene's home screen to PNGs, for review without a Game view:
    /// Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Menu.Editor.MenuCapture.Capture -captureOut DIR -quit
    /// Camera-free: the panel draws into PanelSettings.targetTexture. The backdrop is seeked to a fixed time with a fixed seed, so
    /// the same build gives the same pixels. Needs a graphics device (do not pass -nographics).
    /// </summary>
    public static class MenuCapture
    {
        private const float BackdropSeconds = 4f;
        private const int BackdropSeed = 1;
        private const int Rounds = 3;
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly (int Width, int Height)[] Sizes = { (700, 900), (1600, 900) };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            // The runtime keeps panels in edit mode only until told to draw; these are the player loop's own steps.
            Type utility = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility");
            MethodInfo updatePanels = utility.GetMethod("UpdatePanels", Any, null, Type.EmptyTypes, null);
            MethodInfo repaintPanels = utility.GetMethod("RepaintPanels", Any);
            MethodInfo renderPanel =utility.GetMethod("RenderPanel", Any);

            foreach (var (width, height) in Sizes)
            {
                // a fresh scene per size: a panel keeps the render texture it was first drawn into
                EditorSceneManager.OpenScene(MenuSceneBuilder.ScenePath);
                var router = UnityEngine.Object.FindAnyObjectByType<UI.MenuRouter>();
                PanelSettings settings = router.GetComponent<UIDocument>().panelSettings;
                var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                settings.targetTexture = target;
                typeof(PanelSettings).GetMethod("ApplyPanelSettings", Any).Invoke(settings, null);
                router.Open(BackdropSeed);
                router.Backdrop.Seek(BackdropSeconds);
                for (int i = 0; i < Rounds; i++)
                {
                    IPanel panel = router.GetComponent<UIDocument>().rootVisualElement.panel;
                    updatePanels.Invoke(null, null);
                    repaintPanels.Invoke(null, new object[] { false });
                    repaintPanels.Invoke(null, new object[] { true });
                    renderPanel.Invoke(null, new object[] { panel, true });
                    renderPanel.Invoke(null, new object[] { panel, false });
                    panel.GetType().GetMethod("Repaint", Any, null, Type.EmptyTypes, null).Invoke(panel, null);
                }

                var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, "home-" + width + "x" + height + ".png");
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Debug.Log("[capture] " + path);
                UnityEngine.Object.DestroyImmediate(shot);
                settings.targetTexture = null;
            }
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
