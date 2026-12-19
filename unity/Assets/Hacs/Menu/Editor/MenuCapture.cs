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
    /// Renders the Menu scene's home screen and then Battle Mode to PNGs (home-WxH.png, levels-WxH.png), for review without a Game view:
    /// Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Menu.Editor.MenuCapture.Capture -captureOut DIR -quit
    /// Camera-free: the panel draws into PanelSettings.targetTexture. The backdrop is seeked to a fixed time with a fixed seed, so
    /// the same build gives the same pixels. Needs a graphics device (do not pass -nographics).
    /// Written for Unity 6000.6.12f1. It calls internals of UIElements by reflection (UIElementsRuntimeUtility, PanelSettings.ApplyPanelSettings,
    /// the panel's Repaint), because the runtime draws panels only from the player loop; each is looked up by name and the capture fails,
    /// naming it, when an editor version has none. A capture that comes out one colour (nothing was drawn) fails too.
    /// </summary>
    public static class MenuCapture
    {
        private const float BackdropSeconds = 4f;
        private const int BackdropSeed = 1;
        private const int Rounds = 3;
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly (int Width, int Height)[] Sizes = { (1600, 900), (700, 900), (1000, 400) };

        public static void Capture()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            Directory.CreateDirectory(outDir);
            Type utility = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility")
                ?? throw new MissingMemberException("UnityEngine.UIElements.UIElementsRuntimeUtility (not in this Unity version)");
            MethodInfo updatePanels = Method(utility, "UpdatePanels", Type.EmptyTypes);
            MethodInfo repaintPanels = Method(utility, "RepaintPanels", null);
            MethodInfo renderPanel = Method(utility, "RenderPanel", null);
            MethodInfo apply = Method(typeof(PanelSettings), "ApplyPanelSettings", Type.EmptyTypes);

            foreach (var (width, height) in Sizes)
            {
                // a fresh scene per size: a panel keeps the render texture it was first drawn into
                EditorSceneManager.OpenScene(MenuSceneBuilder.ScenePath);
                var router = UnityEngine.Object.FindAnyObjectByType<UI.MenuRouter>() ?? throw new InvalidOperationException("no MenuRouter in " + MenuSceneBuilder.ScenePath);
                var document = router.GetComponent<UIDocument>();
                PanelSettings settings = document.panelSettings;
                var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                settings.targetTexture = target;
                apply.Invoke(settings, null);
                router.Open(BackdropSeed);
                router.Backdrop.Seek(BackdropSeconds);

                IPanel panel = document.rootVisualElement.panel;
                MethodInfo repaint = Method(panel.GetType(), "Repaint", Type.EmptyTypes);
                void Shoot(string screen)
                {
                    for (int i = 0; i < Rounds; i++)
                    {
                        updatePanels.Invoke(null, null);
                        repaintPanels.Invoke(null, new object[] { false });
                        repaintPanels.Invoke(null, new object[] { true });
                        renderPanel.Invoke(null, new object[] { panel, true });
                        renderPanel.Invoke(null, new object[] { panel, false });
                        repaint.Invoke(panel, null);
                    }
                    var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = null;
                    if (IsOneColour(shot)) throw new InvalidOperationException("the " + screen + " " + width + "x" + height + " capture is one colour: the panel was not drawn");
                    string path = Path.Combine(outDir, screen + "-" + width + "x" + height + ".png");
                    File.WriteAllBytes(path, shot.EncodeToPNG());
                    Debug.Log("[capture] " + path);
                    UnityEngine.Object.DestroyImmediate(shot);
                }

                Shoot("home");
                router.OnHomeChosen(UI.HomeAction.Battle);
                router.Backdrop.Seek(BackdropSeconds);
                Shoot("levels");

                settings.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static MethodInfo Method(Type type, string name, Type[] parameters) =>
            (parameters == null ? type.GetMethod(name, Any) : type.GetMethod(name, Any, null, parameters, null))
            ?? throw new MissingMethodException(type.FullName, name);

        private static bool IsOneColour(Texture2D texture)
        {
            Color32[] pixels = texture.GetPixels32();
            for (int i = 1; i < pixels.Length; i++)
                if (!pixels[i].Equals(pixels[0])) return false;
            return true;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
