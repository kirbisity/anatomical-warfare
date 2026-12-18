using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// (round 31) <see cref="HudPanelScale"/>: a copy of the HUD's panel asset made ConstantPixelSize draws at the scale UI Toolkit's own
    /// ConstantPhysicalSize gives the asset (PanelSettingsUtility.ResolveScale, at the editor's screen dpi), and the rule at chosen dpi values.
    /// </summary>
    public class HudPanelScaleTests
    {
        private static float Resolve(PanelSettings settings)
        {
            Type utility = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.PanelSettingsUtility");
            MethodInfo resolve = utility?.GetMethod("ResolveScale", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(resolve, "PanelSettingsUtility.ResolveScale (UI Toolkit's own)");
            return (float)resolve.Invoke(null, new object[] { settings, new Vector2(1600, 900) });
        }

        [Test]
        public void PixelPanelScalesAsThePhysicalOne()
        {
            PanelSettings asset = Resources.Load<PanelSettings>("LiveHud/LiveHudPanel");
            Assert.AreEqual(PanelScaleMode.ConstantPhysicalSize, asset.scaleMode, "the HUD's asset is drawn at a constant physical size");
            var host = new GameObject("hud panel scale test");
            try
            {
                PanelSettings made = HudPanelScale.Load(host);
                Assert.AreEqual(PanelScaleMode.ConstantPixelSize, made.scaleMode);
                // (the dpi's part as UI Toolkit's own ConstantPhysicalSize, then the screen's size on top: mac/ui-fit)
                PanelSettings dpiOnly = UnityEngine.Object.Instantiate(made);
                float dpiScale = HudPanelScale.PixelScale(Screen.dpi, asset.fallbackDpi, asset.referenceDpi, asset.scale);
                dpiOnly.scale = dpiScale;
                Assert.AreEqual(Resolve(asset), Resolve(dpiOnly), 1e-6f, $"the dpi's scale at the editor's dpi ({Screen.dpi})");
                Assert.AreEqual(HudPanelScale.Fitted(dpiScale, asset.scale, Screen.width, Screen.height), made.scale, 1e-6f, $"fitted to the screen ({Screen.width}x{Screen.height})");
                UnityEngine.Object.DestroyImmediate(dpiOnly);
                UnityEngine.Object.DestroyImmediate(made);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [TestCase(96f), TestCase(72f), TestCase(144f), TestCase(220f), TestCase(326f), TestCase(460f)]
        public void RuleAtADpi(float dpi)
        {
            // (ConstantPhysicalSize: the reference dpi over the dpi, divided by the scale; ConstantPixelSize: one over the scale)
            float physical = 96f / dpi / 1.25f;
            float pixel = 1f / HudPanelScale.PixelScale(dpi, 96f, 96f, 1.25f);
            Assert.AreEqual(physical, pixel, physical * 1e-6f);
            Assert.AreEqual(1.25f, HudPanelScale.PixelScale(0f, 96f, 96f, 1.25f), 1e-6f, "no dpi reported: the fallback's (96 over 96)");
        }

        // (mac/ui-fit) the screen's height on top of the dpi, capped at the room of 1080p at 150%
        [TestCase(1920, 1080, 96f, 1f)]
        [TestCase(2560, 1440, 96f, 1.3333333f)]
        [TestCase(3840, 2160, 96f, 2f)]
        [TestCase(1920, 1080, 120f, 1.25f)]
        [TestCase(1920, 1080, 144f, 1.5f)]
        [TestCase(2560, 1440, 120f, 1.6666666f)]
        [TestCase(2560, 1440, 144f, 2f)]
        [TestCase(3840, 2160, 144f, 3f)]
        [TestCase(1920, 1080, 192f, 1.5f)]
        [TestCase(1280, 720, 96f, 1f)]
        [TestCase(1280, 720, 144f, 1f)]
        [TestCase(1600, 900, 96f, 1f)]
        [TestCase(3440, 1440, 96f, 1.3333333f)]
        [TestCase(1440, 1080, 144f, 1.125f)]
        public void FittedToTheScreen(int width, int height, float dpi, float expected)
        {
            float scale = HudPanelScale.Fitted(HudPanelScale.PixelScale(dpi, 96f, 96f, 1f), 1f, width, height);
            Assert.AreEqual(expected, scale, 1e-5f);
        }

        [Test]
        public void NeverLessRoomThan1080pAt150()
        {
            foreach (int height in new[] { 480, 720, 900, 1080, 1200, 1440, 1600, 2160, 2880, 4320 })
                foreach (float aspect in new[] { 4f / 3f, 16f / 10f, 16f / 9f, 21f / 9f, 32f / 9f })
                    foreach (float dpi in new[] { 72f, 96f, 120f, 144f, 168f, 192f, 220f, 460f })
                    {
                        float width = Mathf.Round(height * aspect);
                        float dpiScale = HudPanelScale.PixelScale(dpi, 96f, 96f, 1f);
                        float scale = HudPanelScale.Fitted(dpiScale, 1f, width, height);
                        string at = $"{width}x{height} at {dpi} dpi";
                        Assert.GreaterOrEqual(width / scale, HudPanelScale.LeastWidth - 1e-3f, at);
                        Assert.GreaterOrEqual(height / scale, HudPanelScale.LeastHeight - 1e-3f, at);
                        Assert.GreaterOrEqual(scale, Mathf.Min(dpiScale, Mathf.Min(width / HudPanelScale.LeastWidth, height / HudPanelScale.LeastHeight)) - 1e-5f, at + ": not below the dpi's scale but for the cap");
                    }
        }

        // (mac/ui-fit, the hub's call) the touch controls are finger targets: whatever the screen-height rule does to the HUD, each at least Apple's
        // 44 pt. A point is the device's native scale in pixels (3 on these iPhones, 2 on the iPad); the rule itself knows only the dpi.
        [TestCase(1179, 2556, 460f, 3f, TestName = "TouchTargets_iPhone15_portrait")]
        [TestCase(2556, 1179, 460f, 3f, TestName = "TouchTargets_iPhone15_landscape")]
        [TestCase(1290, 2796, 460f, 3f, TestName = "TouchTargets_iPhone15ProMax_portrait")]
        [TestCase(2796, 1290, 460f, 3f, TestName = "TouchTargets_iPhone15ProMax_landscape")]
        [TestCase(2048, 2732, 264f, 2f, TestName = "TouchTargets_iPadPro12_portrait")]
        [TestCase(2732, 2048, 264f, 2f, TestName = "TouchTargets_iPadPro12_landscape")]
        public void TouchTargetsAtLeast44Points(int width, int height, float dpi, float pixelsPerPoint)
        {
            PanelSettings asset = Resources.Load<PanelSettings>("LiveHud/LiveHudPanel");
            float scale = HudPanelScale.ScaleFor(dpi, asset.fallbackDpi, asset.referenceDpi, asset.scale, width, height, LiveTouch.LeastTarget);
            float hud = HudPanelScale.ScaleFor(dpi, asset.fallbackDpi, asset.referenceDpi, asset.scale, width, height);
            Assert.GreaterOrEqual(scale, hud - 1e-6f, "never smaller than the HUD around them");

            // every control as drawn (the buttons scheme: all of them), its smallest side in the panel's units
            var go = new GameObject("touch targets test");
            try
            {
                LiveTouch touch = go.AddComponent<LiveTouch>();
                var host = new VisualElement();
                touch.HostIn(host);
                touch.Build(TouchControls.Buttons);
                float least = float.MaxValue;
                int controls = 0;
                touch.Root.Query<VisualElement>().ForEach(e =>
                {
                    bool target = e.name == "touch-stick" || (e is Label && e.name != null && e.name.StartsWith("touch-"));
                    if (!target) return;
                    controls++;
                    least = Mathf.Min(least, e.style.width.value.value, e.style.height.value.value);
                });
                Assert.Greater(controls, 4, "the stick and the buttons were found");
                Assert.AreEqual(LiveTouch.LeastTarget, least, 1e-4f, "LeastTarget is the smallest control side");
                float points = least * scale / pixelsPerPoint;
                Assert.GreaterOrEqual(points, 44f - 1e-3f, $"{width}x{height} at {dpi} dpi: the smallest control is {points:0.#} pt");

                // (the screen-height rule alone would not hold them on the phones: the floor does)
                TestContext.WriteLine($"{width}x{height} at {dpi}: {points:0.#} pt; at the HUD's own scale {least * hud / pixelsPerPoint:0.#} pt");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
